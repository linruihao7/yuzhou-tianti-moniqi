using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private static Vector3 Engine(int i) => i == 0 ? Vector3.Zero :
            .262f * Polar((i-1) * Mathf.Tau / 6);

        private void Bell(Vector3 p, float r, float h)
        {
            int n = Small;
            Sweep(0, r, h*.52f, r*.52f, Rib, n, p);
            Sweep(h*.52f, r*.52f, h, r*.36f, Slate, n, p);
            Sweep(h, r*.28f, h*.52f, r*.44f, Copper, n, p);
            Sweep(h*.52f, r*.44f, 0, r*.92f, Dark, n, p);
            Ring(0, h*.076f, r*.91f, r*1.03f, Alloy, p);
            Drum(.95f*h, 1.04f*h, r*.37f, r*.41f, Black, p);
            if (Mid) Ring(.52f*h, .64f*h, .43f*r, .59f*r, Copper, p);
            if (Fine)
                for (int i = 0; i < 8; ++i)
                {
                    var radial = Polar(i * Mathf.Tau / 8);
                    Beam(p + radial*r*.53f + Vector3.Up*h*.51f,
                        p + radial*r*.4f + Vector3.Up*h, .055f*r, Alloy);
                }
        }

        internal void Plume(bool upper)
        {
            int n = upper ? 1 : 7;
            for (int i = 0; i < n; ++i)
            {
                float r = upper ? .217f : .097f;
                var p = Engine(i);
                Sweep(-1.58f, .002f, -.31f, r*1.19f, Ivory, Small, p);
                Sweep(-.31f, r*1.19f, .04f, r*.86f, Ivory, Small, p);
            }
        }

        internal void StageOne()
        {
            for (int i = 0; i < 7; ++i) Bell(Engine(i), .114f, .27f);
            Drum(.247f,.49f,.408f,.45f, Slate, count:Sides);
            Ring(.203f,.327f,.4f,.454f, Rib, count:Sides);
            Drum(.476f,.656f,.451f,.451f, Orange, count:Sides);
            Drum(.655f,2.83f,.449f,.449f, Enamel, count:Sides);
            Drum(2.825f,3.106f,.451f,.451f, Teal, count:Sides);
            Drum(3.099f,3.193f,.448f,.448f, Slate, count:Sides);
            // Keep a hollow separation bay with a dished bulkhead.
            Ring(3.18f,3.389f,.411f,.448f, Alloy, count:Sides);
            Ring(3.36f,3.4f,.408f,.456f, Copper, count:Sides);
            Drum(3.18f,3.264f,.38f,.255f, Rib);
            Drum(3.262f,3.294f,.255f,.106f, Alloy);
            for (int i = 0; i < 4; ++i)
            {
                var b = new Basis(Vector3.Up, i * Mathf.Pi / 2);
                var d = b.Z;
                // Raised longitudinal conduit and orange witness stripe.
                Box(d*.449f+b.Y*1.755f, new(.068f,2.487f,.038f), Alloy, b);
                Box(d*.451f+b.Y*2.697f, new(.145f,.252f,.048f), Slate, b);
                Box(d*.48f+b.Y*2.7f, new(.081f,.193f,.016f), Orange, b);
                if (!Mid) continue;
                Box(d*.441f+b.Y*.423f, new(.114f,.433f,.054f), Dark, b);
                Box(d*.469f+b.Y*.483f, new(.046f,.322f,.013f), Yellow, b);
                for (int j = 0; j < 4; ++j)
                    Box(d*.469f+b.Y*(.886f+j*.427f), new(.084f,.035f,.012f), Rib, b);
                if (Fine)
                {
                    var mid = new Basis(Vector3.Up, i * Mathf.Pi / 2 + Mathf.Pi / 4);
                    var centre = mid.Z * .452f + mid.Y * 2.122f;
                    // Three growing strokes form the harbour's wave insignia.
                    for (int j = 0; j < 3; ++j)
                        Beam(centre + mid.X * (-.101f+j*.074f) - mid.Y*.132f,
                            centre + mid.X * (-.047f+j*.074f) + mid.Y*(.012f+j*.065f),
                            .038f, j == 2 ? Orange : Teal);
                }
            }
            if (!Mid) return;
            foreach (float y in new[] { .675f, .823f, 1.55f, 2.467f, 2.803f, 3.139f })
                Ring(y, y+.022f, .443f, .454f, y == .675f ? Copper : Alloy, count:Sides);
            if (Fine)
                for (int i = 0; i < 24; ++i)
                {
                    var b = new Basis(Vector3.Up, i*Mathf.Tau/24);
                    Box(b.Z*.448f+b.Y*3.258f,new(.028f,.164f,.02f), Rib, b);
                }
        }

        internal void StageTwo()
        {
            Bell(Vector3.Zero, .244f, .291f);
            Ring(0,.325f,.405f,.449f, Slate, count:Sides);
            Ring(.032f,.086f,.432f,.458f, Yellow, count:Sides);
            Drum(.283f,.408f,.441f,.443f, Rib, count:Sides);
            Drum(.405f,1.124f,.443f,.443f, Ivory, count:Sides);
            Drum(1.121f,1.29f,.445f,.445f, Teal, count:Sides);
            Drum(1.289f,1.386f,.445f,.539f, Alloy, count:Sides);
            Drum(1.385f,1.4f,.539f,.539f, Dark, count:Sides);

            // Cradle rises inside the fairing. The centre is clear for the lens.
            Ring(1.393f,1.432f,.24f,.345f, Copper, count:Small);
            Ring(1.647f,1.688f,.176f,.219f, Alloy, count:Small);
            for (int i = 0; i < 8; ++i)
            {
                float a = Mathf.Tau * i / 8;
                var b = new Basis(Vector3.Up, a);
                Beam(b.Z*.29f + b.Y*1.417f, Polar(a+.28f)*.199f + b.Y*1.663f, .025f, Rib);
                if (!Mid) continue;
                if (i % 2 == 1)
                    Beam(b.Z*.29f + b.Y*1.417f, Polar(a-.28f)*.199f + b.Y*1.663f, .019f, Enamel);
                Box(b.Z*.441f + b.Y*.213f, new(.074f,.236f,.026f), Alloy, b);
                Box(b.Z*.442f + b.Y*.947f, new(.131f,.226f,.02f), i%2 == 0 ? Teal : Enamel, b);
                if (Fine)
                    for (int j = 0; j < 4; ++j)
                        Box(b.Z*.456f+b.Y*(.899f+j*.034f),new(.092f,.014f,.009f), Slate,b);
            }
            if (Mid)
                Ring(.47f,.536f,.44f,.452f, Orange, count:Sides);
        }

        internal void HalfShell(int sign)
        {
            // Section by section, form the visible inner skin, outer skin and
            // two exposed cut edges. Both pieces close on the X=0 plane.
            int count = Sides / 2;
            void Section(float a, float ra, float b, float rb, Color tint)
            {
                float ia = Mathf.Max(0, ra-.027f);
                float ib = Mathf.Max(0, rb-.027f);
                Sweep(a, ra, b, rb, tint, count, half:sign);
                Sweep(b, ib, a, ia, Slate, count, half:sign);
                for (int s = -1; s <= 1; s += 2)
                    Face(new(0,a,ra*s), new(0,b,rb*s), new(0,b,ib*s), new(0,a,ia*s),
                        Vector3.Left*sign, Copper);
            }
            Sweep(0,.513f,0,.54f, Alloy, count, half:sign);
            Section(0,.54f,.071f,.54f, Orange);
            Section(.071f,.54f,.189f,.54f, Enamel);
            Section(.189f,.54f,.237f,.54f, Teal);
            Section(.237f,.54f,.821f,.54f, Ivory);
            Section(.821f,.54f,.924f,.517f, Ivory);
            Section(.924f,.517f,1.053f,.45f, Ivory);
            Section(1.053f,.45f,1.173f,.335f, Ivory);
            Section(1.173f,.335f,1.252f,.193f, Ivory);
            Section(1.252f,.193f,1.295f,.053f, Orange);
            Sweep(1.295f,.053f,1.3f,.026f, Orange, count, half:sign);
            Sweep(1.3f,.026f,1.3f,0, Orange, count, half:sign);
            Sweep(1.295f,0,1.295f,.026f, Slate, count, half:sign);
            Face(new(0,1.295f,-.053f), new(0,1.3f,-.026f), new(0,1.3f,.026f), new(0,1.295f,.053f),
                Vector3.Left*sign, Copper);
            if (!Mid) return;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(new(.012f*sign,.431f,.54f*s), new(.022f,.757f,.009f), Alloy);
                if (Fine)
                    for (int i = 0; i < 5; ++i)
                        Box(new(.031f*sign,.119f+i*.153f,.542f*s), new(.043f,.037f,.012f), Copper);
            }
            if (Fine)
                for (int i = 0; i < 6; ++i)
                {
                    var b = new Basis(Vector3.Up, sign*(i+.5f)*Mathf.Pi/6);
                    Box(b.Z*.513f+b.Y*.439f,new(.014f,.72f,.01f), Rib,b);
                }
        }
    }
}
