using Cosmos.Core;
using Godot;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Symbol = ConsoleKeypad.EventSymbol;

public partial class Main
{
    // The same marks label the main chronology and the cause/effect links on its right.
    private static Symbol SymbolOf(Chronicle.Entry e) => e switch
    {
        { Input.CommandId: not null } => Symbol.Action,
        { Radio: not null } or { Sky: not null } or { Oral: not null } or { Record: not null } => Symbol.Communication,
        { Orbit: not null } => Symbol.Orbital,
        { Exchange: not null } => Symbol.Exchange,
        { Life: not null } or { Study: not null } => Symbol.Growth,
        { Kind: "Cold" or "Natural" or "Thaw" } => Symbol.Climate,
        { Kind: "Arrive" or "Migrate" } => Symbol.Movement,
        _ => Symbol.Livelihood
    };

    private static (string Key, Cue Sound) ToolCue(string kind, int pattern) => kind switch
    {
        "Orbit" => ("orbit", Cue.Orbit),
        "Light" => ("light", Cue.Light),
        "Aid" => ("aid", Cue.Aid),
        "Signal" => ("signal", pattern switch { 0 => Cue.Pulse111, 1 => Cue.Pulse113, _ => Cue.Pulse313 }),
        "Seed" => ("seed", Cue.Seed),
        "Inspire" => ("inspire", Cue.Inspire),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private ConsoleKeypad? _markedTool;
    private bool _markIsPreview;
    private readonly HashSet<string> _verifiedTools = [];
    private void ClearToolMark()
    {
        _markedTool?.MarkTool(false, false);
        _markedTool = null;
        _markIsPreview = false;
    }

    private void PlayFeedback(Preview command)
    {
        if(command.IsRoad || command.Kind=="Influence"){ClearToolMark();return;}
        var (key, cue) = ToolCue(command.Kind, command.Pattern);
        ClearToolMark();
        _markedTool = _keys[key];
        _markedTool.MarkTool(false, true);
        if (command.IsAid || command.IsSignal) _atlas.PlayIntervention(command);
        PlayTone(_effect, cue);
        if (_testing && ReferenceEquals(_effect.Stream, _sounds[(int)cue])) _verifiedTools.Add(key);
    }

    // Observe only newly committed rows. A loaded world starts at its own tail, so opening
    // a file, inspecting a branch or replaying a report cannot sound its old alerts.
    private sealed class Alerts
    {
        private World? _observed;
        private int _years, _orbit, _radio;
        private ulong _nextAllowed;

        public Cue? Poll(World world, ulong now)
        {
            bool sameWorld = ReferenceEquals(_observed, world);
            Cue? next = null;
            if (sameWorld && now >= _nextAllowed)
            {
                for (int i = _years; i < world.Reports.Count; i++)
                    if (world.Reports[i].Rows.Any(row => row.Outgoing > 0)) { next = Cue.Migration; break; }
                for (int i = _orbit; i < world.OrbitHistory.Count; i++)
                    if (world.OrbitHistory[i].Kind == "Launch") { next = Cue.Launch; break; }
                for (int i = _radio; i < world.RadioHistory.Count; i++)
                    if (world.RadioHistory[i].Kind is "Deliver" or "Receive") { next = Cue.Contact; break; }
                if (next != null) _nextAllowed = now + 1000;
            }
            _observed = world;
            _years = world.Reports.Count;
            _orbit = world.OrbitHistory.Count;
            _radio = world.RadioHistory.Count;
            return next;
        }
    }

    private readonly Alerts _alerts = new();
    private void SyncFeedback()
    {
        if (_sounds.Length == 0) return;
        if (_board != Board.None || _restart || _preview == null && (_markIsPreview || _notice.Length == 0))
            ClearToolMark();
        else if (_preview is {} preview)
        {
            var button = _keys[ToolCue(preview.Kind, preview.Pattern).Key];
            if (_markedTool != button) ClearToolMark();
            _markedTool = button;
            _markIsPreview = true;
            button.MarkTool(true, false);
        }
        UpdateAmbience();
        if (_alerts.Poll(_world, Time.GetTicksMsec()) is {} cue) PlayTone(_alert, cue);
    }

    // Run after the scripted playthrough. Tool coverage comes from real commits to the
    // Dummy audio driver. Waveform checks operate on bytes read back from Godot streams.
    private void VerifyFeedback()
    {
        Check(_testing && AudioServer.GetDriverName() == "Dummy", "silent background sound check");
        Check(_verifiedTools.SetEquals(["orbit", "light", "aid", "signal", "seed", "inspire"]), "all six tool sounds reached the mixer");
        var unique = new HashSet<string>();
        using var summary = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int loops = 0;
        foreach (var sound in _sounds)
        {
            var bytes = sound.Data;
            Check(sound.MixRate == MixRate && !sound.Stereo &&
                sound.Format == AudioStreamWav.FormatEnum.Format16Bits && bytes.Length > MixRate / 2, "PCM format");
            int peak = 0;
            for (int i = 0; i < bytes.Length; i += 2)
                peak = Math.Max(peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(i))));
            Check(peak is > 1000 and < short.MaxValue && unique.Add(Convert.ToHexString(SHA256.HashData(bytes))), "distinct non-silent, unclipped PCM");
            if (sound.LoopMode == AudioStreamWav.LoopModeEnum.Forward)
            {
                loops++;
                Check(sound.LoopBegin == 0 && sound.LoopEnd * 2 == bytes.Length &&
                    Math.Abs(BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(bytes.Length - 2)) -
                        BinaryPrimitives.ReadInt16LittleEndian(bytes)) < 500, "ambient loop seam");
            }
            summary.AppendData(bytes);
        }
        Check(loops == 2 && unique.Count == 13 &&
            _sounds[(int)Cue.Pulse111].GetLength() < _sounds[(int)Cue.Pulse113].GetLength() &&
            _sounds[(int)Cue.Pulse113].GetLength() < _sounds[(int)Cue.Pulse313].GetLength(), "three signal durations");
        var alerts = new Alerts();
        var bay = new World();
        Check(alerts.Poll(bay, 0) == null && bay.Confirm(bay.PreviewOrbit(2, 1.08)), "fresh feedback");
        bay.FinishYear();
        Check(alerts.Poll(bay, 10) == Cue.Migration && alerts.Poll(bay, 1100) == null, "migration sounds once");
        var joint = new World(settings: CivSettings.Partnership);
        Check(alerts.Poll(joint, 1200) == null, "new world silent");
        joint.Step(13 * World.YearSeconds);
        Check(alerts.Poll(joint, 1300) == Cue.Launch, "station launch");
        var tide = new World(settings: CivSettings.FarTide);
        Check(alerts.Poll(tide, 1310) == null, "old transmissions ignored");
        tide.Step(275);
        Check(alerts.Poll(tide, 2299) == null && alerts.Poll(tide, 2300) == null, "coalesced event never leaks into later frames");
        tide.Step(World.YearSeconds + 1274 - 275);
        Check(alerts.Poll(tide, 2301) == Cue.Contact && alerts.Poll(bay, 4500) == null, "contact and reloading");
        var symbols = new[] { bay, joint, tide }.SelectMany(w => new Chronicle(w).Entries).Select(SymbolOf).ToHashSet();
        Check(symbols.Count == 8 && !symbols.Contains(Symbol.None), "eight archived event symbols");
        GD.Print($"M8_FEEDBACK_OK   driver=Dummy   tools={_verifiedTools.Count}   symbols={symbols.Count}   patterns=3   loops={loops}   alerts=3   interval=1000ms   pcm_sha256={Convert.ToHexString(summary.GetHashAndReset())}");
    }
}
