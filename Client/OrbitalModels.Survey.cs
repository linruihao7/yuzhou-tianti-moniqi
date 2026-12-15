using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class OrbitalModels
{
    internal enum SurveyKind { Weather, Communication, Mapping, Scout, Probe, Cleaner, Relay, Ship, Wreck, Outpost }
    internal const float ProbeScale = .24f, ProbeSeat = .76f;
    private enum Joint { Frame, Array, Instrument, Lamps, Load, StowedDish, PortArm, StarboardArm }
    private sealed record SurveyRig(SurveyKind Kind, (Joint Joint, LevelSet Levels)[] Parts);
    private readonly Dictionary<(SurveyKind, int), SurveyRig> _designs = new();
    private readonly Dictionary<int,LevelSet> _probeDishes = new();
    private readonly Dictionary<Node3D, SurveyRig> _surveys = new();

    // The owner supplies the permanent object's pose and lifetime. Siblings
    // share all geometry, but have independent joints, diagnostics and picks.
    internal Node3D CreateSurvey(Node3D parent, SurveyKind kind, int variant = 0)
    {
        int style = (int)((uint)variant % 3u);
        if (!_designs.TryGetValue((kind, style), out var rig))
        {
            var parts = new List<(Joint, LevelSet)>();
            void Add(Joint joint, Action<Geometry> shape) => parts.Add((joint, Bake(shape)));
            void Frame(Joint joint, SurveyKind type) =>
                parts.Add((joint, new LevelSet(lod => SpaceArt.Get($"F{type}_{style}",lod))));
            if (kind is SurveyKind.Weather or SurveyKind.Wreck)
                Add(Joint.Frame, m => m.SurveyFrame(kind, style));
            else Frame(Joint.Frame,kind);
            if (kind != SurveyKind.Wreck)
            {
                Add(Joint.Lamps, m => m.SurveyLamps(kind));
                if (kind != SurveyKind.Probe)
                    Add(Joint.Array, m => m.SurveyWings(kind, style));
                if (kind is SurveyKind.Weather or SurveyKind.Communication or SurveyKind.Mapping)
                    Add(Joint.Instrument, m => m.SurveyInstrument(kind, style));
                if (kind is SurveyKind.Probe or SurveyKind.Scout)
                {
                    // A stowed probe and the released craft share both meshes.
                    // Only the free antenna slews. The launch cup stays behind.
                    if (!_probeDishes.TryGetValue(style,out var dish))
                        _probeDishes.Add(style,dish=Bake(m => m.SurveyInstrument(SurveyKind.Probe,style)));
                    if (kind==SurveyKind.Scout) Frame(Joint.Load,SurveyKind.Probe);
                    parts.Add((kind==SurveyKind.Scout ? Joint.StowedDish : Joint.Instrument,dish));
                }
                if (kind is SurveyKind.Ship or SurveyKind.Cleaner)
                    Add(Joint.Load, m => m.SurveyLoad(kind, style));
                if (kind == SurveyKind.Cleaner)
                {
                    Add(Joint.PortArm, m => m.Claw(-1, style));
                    Add(Joint.StarboardArm, m => m.Claw(1, style));
                }
            }
            rig = new(kind, parts.ToArray());
            _designs.Add((kind, style), rig);
        }
        var root = new Node3D { Name = $"Survey{kind}" };
        _assemblies.Add(root, new() { Level = 0 });
        _surveys.Add(root, rig);
        foreach (var (joint, levels) in rig.Parts)
        {
            var part = Part(root, joint.ToString(), levels);
            if (kind == SurveyKind.Scout && joint is Joint.Load or Joint.StowedDish)
            {
                float y = ProbeSeat + (joint == Joint.StowedDish ? .175f*ProbeScale : 0);
                part.Transform = new(Basis.FromScale(Vector3.One*ProbeScale),Vector3.Up*y);
            }
        }
        if (_inspection != 0) ApplyMeshes(_assemblies[root]);
        PoseSurvey(root, 0, 0, false);
        parent.AddChild(root);
        return root;
    }

    internal void RemoveSurvey(Node3D root)
    {
        if (!_surveys.Remove(root)) return;
        _assemblies.Remove(root);
        root.Visible = false;
        root.QueueFree();
    }

    private static float WingHeight(SurveyKind kind) => kind switch
    {
        SurveyKind.Communication => .2f, SurveyKind.Mapping => .31f, SurveyKind.Scout => -.34f,
        SurveyKind.Ship => -.38f, SurveyKind.Cleaner => -.36f, _ => 0
    };

    // Never accumulate angles. Reduce the double-precision epoch before
    // conversion to float, even when the world is many millennia old.
    internal void PoseSurvey(Node3D root, double seconds, float solarAngle, bool powered,
        bool retired = false, bool carrying = false, float work = 0f)
    {
        var rig = _surveys[root];
        var parts = _assemblies[root].Parts;
        bool online = powered && !retired;
        float scan = online ? (float)Math.Sin((seconds % 172800.0) * (Math.Tau / 172800.0)) : 0;
        for (int i = 0; i < rig.Parts.Length; ++i)
        {
            var part = parts[i].Part;
            var joint = rig.Parts[i].Joint;
            switch (joint)
            {
                case Joint.Lamps:
                    part.Visible = online;
                    break;
                case Joint.Load:
                case Joint.StowedDish:
                    part.Visible = carrying;
                    break;
                case Joint.Array:
                    // Solar cells face +Y before slewing around the drive axle.
                    float pitch = online ? solarAngle : retired ? -1.16f : 0f;
                    part.Transform = new(new Basis(Vector3.Right, pitch), Vector3.Up * WingHeight(rig.Kind));
                    break;
                case Joint.Instrument:
                    part.Transform = rig.Kind switch
                    {
                        SurveyKind.Communication => new(new Basis(Vector3.Right, .23f * scan), new(0, -.145f, 0)),
                        SurveyKind.Mapping => new(new Basis(Vector3.Back, .16f * scan), new(0, -.13f, 0)),
                        SurveyKind.Probe => new(new Basis(Vector3.Back, .2f * scan), new(0, .175f, 0)),
                        _ => new(new Basis(Vector3.Up, online ? .74f + .32f * scan : 0), Vector3.Zero)
                    };
                    break;
                case Joint.PortArm:
                case Joint.StarboardArm:
                    int sign = joint == Joint.PortArm ? -1 : 1;
                    // A captured fragment stays mechanically latched even without power.
                    float grip = carrying ? 1f : online ? Mathf.Clamp(work, 0, 1) : 0;
                    part.Transform = new(new Basis(Vector3.Back, sign * (-.33f + .49f * grip)),
                        new(sign * .31f, .15f, 0));
                    break;
            }
        }
    }
}
