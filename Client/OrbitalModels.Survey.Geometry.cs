using Godot;
using System;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        // Bake a fixed subassembly into the current rigid body. Only the
        // independently moving joints need separate nodes and draw calls.
        private void Mount(Vector3 origin, Basis axes, float scale, Action build)
        {
            int first = _positions.Count;
            build();
            for (int i = first; i < _positions.Count; ++i)
            {
                _positions[i] = origin + axes * (_positions[i] * scale);
                _normals[i] = axes * _normals[i];
            }
        }

        private static Color Stripe(int style) => style switch { 1 => Teal, 2 => Orange, _ => Foil };

        internal void SurveyFrame(SurveyKind kind, int style)
        {
            switch (kind)
            {
                case SurveyKind.Weather:
                    Mount(Vector3.Zero, Basis.Identity, .54f, Spacecraft);
                    // The original bus includes two always-on status lights.
                    // Keep their dark housings here, switch the lenses separately.
                    for (int i = 0; i < _colors.Count; i++)
                        if (_colors[i].A < .3f) _colors[i] = Dark;
                    if (style > 0)
                        for (int s = -1; s <= 1; s += 2)
                            Mast(new(0, .04f, s*.1f), new(0, .12f*style, s*(.16f+.06f*style)), .01f);
                    break;
                case SurveyKind.Communication: CommunicationBus(style); break;
                case SurveyKind.Mapping: MappingBus(style); break;
                case SurveyKind.Probe: FlybyBus(style); break;
                case SurveyKind.Scout: ScoutBus(style); break;
                case SurveyKind.Cleaner: CleanerBus(style); break;
                case SurveyKind.Relay: RelayBus(style); break;
                case SurveyKind.Ship: PassageBus(style); break;
                case SurveyKind.Wreck: BrokenBus(style); break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        internal void SurveyLamps(SurveyKind kind)
        {
            var seat = kind switch
            {
                SurveyKind.Weather => new Vector3(0, .053f, .13f),
                SurveyKind.Communication => new Vector3(0, .117f, .208f),
                SurveyKind.Mapping => new Vector3(0, .345f, .216f),
                SurveyKind.Scout => new Vector3(0, .329f, .208f),
                SurveyKind.Probe => new Vector3(0, .063f, .255f),
                SurveyKind.Cleaner => new Vector3(0, -.055f, .259f),
                SurveyKind.Ship => new Vector3(0, .692f, .21f),
                SurveyKind.Relay => new Vector3(0, .089f, .226f),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            float size = kind == SurveyKind.Weather ? .48f : 1f;
            for (int s = -1; s <= 1; s += 2)
                Box(new(0, seat.Y, s*seat.Z), new Vector3(.088f,.029f,.02f)*size, s > 0 ? Ice : Amber);
        }

        // Two-sided framed tiles with separate glazing, bus bars and back braces.
        private void Panel(Vector3 centre, float length, float width, Basis axes, Color glass)
        {
            var x = axes.X;
            var y = axes.Y;
            var z = axes.Z;
            Box(centre, new(length,.022f,width), Mid ? Alloy : glass, axes);
            if (!Mid) return;
            Box(centre + y*.012f, new(length-.017f,.006f,width-.022f), glass, axes);
            Box(centre - y*.012f, new(length-.016f,.006f,width-.022f), Slate, axes);
            Box(centre + y*.016f, new(.008f,.004f,width-.018f), Foil, axes);
            Box(centre - y*.017f, new(length,.007f,.017f), Copper, axes);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(centre + z*(s*(width*.5f-.005f)), new(length,.03f,.012f), Ivory, axes);
                Beam(centre - y*.018f - x*(length*.45f) + z*(s*width*.42f),
                     centre - y*.018f + x*(length*.45f) - z*(s*width*.42f), .007f, Rib);
            }
            if (!Fine) return;
            for (int k = -3; k <= 3; k++)
                Box(centre + y*.016f + z*(width*k/8), new(length-.014f,.002f,.004f), Grid, axes);
            for (int s = -1; s <= 1; s += 2)
                Box(centre + y*.016f + x*(s*length*.25f), new(.003f,.002f,width-.02f), Grid, axes);
        }

        internal void SurveyWings(SurveyKind kind, int style)
        {
            if (kind == SurveyKind.Weather && style == 0)
            {
                Mount(Vector3.Zero, Basis.Identity, .54f, () =>
                {
                    Drives();
                    for (int s = -1; s <= 1; s += 2)
                        for (int j = 0; j < 4; j++)
                        {
                            var leaf = new Vector3(s*(WingRoot + (j+.5f)*LeafSpan), PinOffset, 0);
                            Mount(leaf, Basis.Identity, 1, () => ArrayLeaf(s, j%2 == 0 ? 1 : -1));
                        }
                });
                return;
            }
            (float start, float chord, int count) = kind switch
            {
                SurveyKind.Weather => (.17f, .25f, 3),
                SurveyKind.Communication => (.32f, .55f, 2),
                SurveyKind.Mapping => (.34f, .34f, 2),
                SurveyKind.Scout => (.38f, .39f, 2),
                SurveyKind.Cleaner => (.39f, .31f, 2),
                SurveyKind.Ship => (.35f, .39f, 3),
                SurveyKind.Relay => (.48f, .91f, 2),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            // The three series have straight, split and stepped arrays.
            if (style == 2) ++count;
            float length = (1f-start)/count;
            for (int s = -1; s <= 1; s += 2)
            {
                float pin = start - .027f;
                Drum(-.032f, .032f, .052f, .052f, Stripe(style), new(s*pin,0,0), AlongX, 8);
                Box(new(s*.51f,0,0), new(.947f,.027f,.036f), Rib);
                for (int k = 0; k < count; ++k)
                {
                    float x = s*(start+length*(k+.5f));
                    if (style == 1)
                    {
                        for (int sign = -1; sign <= 1; sign += 2)
                            Panel(new(x,0,sign*chord*.332f), length-.007f, chord*.52f,
                                Basis.Identity, sign>0 ? SolarB : Solar);
                        Box(new(x,0,0), new(.02f,.019f,chord*.27f), Alloy);
                    }
                    else
                    {
                        float width = style == 2 ? chord*(1.31f-.57f*k/(count-1)) : chord;
                        Panel(new(x,0,0), length-.007f, width, Basis.Identity, k%2 == 0 ? Solar : SolarB);
                    }
                }
            }
        }

        private void Mast(Vector3 foot, Vector3 tip, float width)
        {
            Beam(foot, tip, width, Alloy);
            Box(tip, Vector3.One*width*2.35f, Foil);
            if (Mid) Beam(foot, foot.Lerp(tip,.24f), width*2f, Slate);
        }

        // Radial equipment bays on a polygonal pressure body. Exterior panels
        // are inset from the two end flanges and show ribs on their dark faces.
        private void Bays(float from, float to, float radius, int count, Color trim)
        {
            var frame = new Basis(Vector3.Up, Mathf.Pi/count);
            float h = to-from, w = 1.85f*radius*Mathf.Sin(Mathf.Pi/count);
            float depth = radius*Mathf.Cos(Mathf.Pi/count);
            Drum(from, to, radius, radius, Slate, frame: frame, count: count);
            for (int i = 0; i < count; ++i)
            {
                var b = new Basis(Vector3.Up, i*Mathf.Tau/count);
                var o = b.Z*depth + b.Y*((from+to)*.5f);
                Box(o, new(w,h*.87f,.022f), i%2==0 ? Enamel : trim, b);
                if (!Mid) continue;
                if (i%2==1)
                {
                    Box(o+b.Z*.012f, new(w*.85f,h*.56f,.009f), Dark, b);
                    if (Fine)
                        for (int k = -2; k <= 2; ++k)
                            Box(o+b.Z*.018f+b.Y*(k*h*.105f), new(w*.76f,h*.038f,.008f), Alloy, b);
                }
                else Box(o+b.Z*.012f-b.Y*(h*.28f), new(w*.95f,h*.095f,.005f), trim, b);
            }
        }
    }
}
