using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        internal void Spacecraft()
        {
            // Octagonal instrument bus. Lay the foil in individually folded
            // blankets between the two load-bearing bulkheads.
            var octagon = new Basis(Vector3.Up, Mathf.Pi / 8);
            Drum(-.177f, .19f, .218f, .218f, Copper, frame: octagon, count: 8);
            Drum(-.195f, -.16f, .224f, .224f, Slate, frame: octagon, count: 8);
            Drum(.166f, .2f, .225f, .225f, Enamel, frame: octagon, count: 8);
            for (int i = 0; i < 8; ++i)
            {
                var b = new Basis(Vector3.Up, i * Mathf.Pi / 4);
                Box(b.Z * .204f, new(.155f, .303f, .013f), i % 2 == 0 ? Foil : Enamel, b);
                if (!Mid) continue;
                if (i % 2 == 1)
                {
                    Box(b.Z * .215f, new(.12f, .247f, .015f), Slate, b);
                    if (Fine)
                        for (int j = -4; j <= 4; ++j)
                            Box(b.Z * .224f + b.Y * (.025f * j), new(.112f,.011f,.009f), Alloy, b);
                }
                else if (i % 4 == 0)
                {
                    Box(b.Z * .216f - b.Y * .028f, new(.139f, .19f, .018f), Copper, b);
                    Box(b.Z * .227f - b.Y * .028f, new(.126f, .17f, .008f), Foil, b);
                    if (Fine)
                        for (int j = -1; j <= 1; j += 2)
                            Beam(b.Z * .232f + new Vector3(-.056f, -.104f * j - .026f, 0),
                                b.Z * .232f + new Vector3(.056f, .075f * j - .026f, 0), .006f, Copper);
                    Box(b.Z * .219f + b.Y * .098f, new(.137f,.049f,.025f), Dark, b);
                    Box(b.Z * .233f + b.Y * .099f, new(.071f,.022f,.009f), i == 0 ? Ice : Amber, b);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var hub = new Vector3(s * .227f, 0, 0);
                Drum(-.034f, .034f, .067f, .067f, Slate, hub, AlongX);
                Drum(-.011f, .011f, .071f, .071f, Orange, hub, AlongX);
                if (Mid)
                {
                    var mount = new Vector3(.125f*s, .197f, -.117f);
                    Drum(0, .077f, .037f, .029f, Dark, mount);
                    Drum(.076f, .087f, .029f, .028f, Glass, mount);
                }
            }

            // A real concave reflector with return lip, centre hub, back ribs
            // and tripod feed. Its bowl is visible from above, its ribs below.
            Drum(.198f, .246f, .113f, .072f, Alloy);
            Drum(.244f, .308f, .055f, .055f, Slate);
            Dish(new(0, .298f, 0), Basis.Identity, 1);
        }

        private void Dish(Vector3 origin, Basis axes, float scale)
        {
            int n = Fine ? 32 : Mid ? 16 : 10;
            int bands = Fine ? 6 : Mid ? 3 : 2;
            float Height(float u) => .077f * u * u * scale;
            for (int i = 0; i < bands; ++i)
            {
                float a = (float)i / bands, b = (i+1f) / bands;
                float ra = a * .207f * scale, rb = b * .207f * scale;
                Sweep(Height(a), ra, Height(b), rb, Alloy, n, origin, axes);
                Sweep(Height(b)+.011f*scale, rb, Height(a)+.011f*scale, ra, Ivory, n, origin, axes);
            }
            Ring(.076f*scale, .093f*scale, .202f*scale, .213f*scale, Copper, origin, axes, n);
            for (int i = 0; i < 3; i++)
            {
                var radial = axes * Polar(Mathf.Tau * i / 3);
                Beam(origin + (radial * .19f + axes.Y * .075f) * scale,
                    origin + axes.Y * (.19f * scale), .009f * scale, Rib);
                if (Mid)
                    for (int s = -1; s <= 1; s += 2)
                        Beam(origin - axes.Y * (.016f * scale),
                            origin + (radial * (.19f * s) + axes.Y * .06f) * scale, .012f * scale, Slate);
            }
            Drum(.172f*scale, .205f*scale, .027f*scale, .019f*scale, Foil, origin, axes);
        }

        internal void Imager()
        {
            // The baffle is hollow. The recessed glass and secondary sensor
            // look along local -Y, including when the instrument deck turns.
            Drum(-.232f, -.191f, .174f, .178f, Alloy);
            Drum(-.252f, -.23f, .168f, .174f, Teal);
            var p = new Vector3(-.035f, 0, 0);
            Drum(-.325f, -.248f, .113f, .121f, Enamel, p);
            Ring(-.386f, -.316f, .092f, .115f, Dark, p);
            Ring(-.388f, -.375f, .092f, .118f, Foil, p);
            Drum(-.354f, -.32f, .092f, .094f, Glass, p);
            Drum(-.361f, -.353f, .073f, .09f, Lens, p);
            if (!Mid) return;
            Ring(-.355f, -.332f, .114f, .119f, Alloy, p);
            var aux = new Vector3(.11f, 0, .029f);
            Drum(-.34f, -.248f, .041f, .042f, Slate, aux);
            Drum(-.346f, -.338f, .035f, .036f, Lens, aux);
            if (Fine)
                for (int i = 0; i < 10; ++i)
                {
                    var d = Polar(Mathf.Tau * i / 10);
                    Beam(p + .12f*d - .26f*Vector3.Up, p + .113f*d - .319f*Vector3.Up, .009f, Rib);
                }
        }

        internal void Drives()
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var pin = new Vector3(sign * WingRoot, PinOffset, 0);
                Drum(-.205f, .205f, .01f, .01f, Alloy, pin, AlongZ, 8);
                for (int s = -1; s <= 1; s += 2)
                    Beam(new(sign*.23f, 0, s*.036f), pin + Vector3.Back * (s*.15f), .012f, Slate);
            }
        }

        internal void ArrayLeaf(int sign, int zig)
        {
            // Local +Y carries cells. Opposite side has exposed bracing and a
            // copper current collector. Neither side relies on a two-sided card.
            Box(Vector3.Zero, new(.387f,.014f,.478f), Alloy);
            Box(new(0,.008f,0), new(.367f,.005f,.453f), Solar);
            Box(new(0,-.008f,0), new(.366f,.005f,.453f), Slate);
            if (Mid)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(new(0,0,s*.232f), new(.391f,.022f,.014f), Ivory);
                    Box(new(s*.188f,0,0), new(.012f,.022f,.45f), Alloy);
                    Beam(new(-.171f, -.012f, s*.207f), new(.171f, -.012f, -s*.207f), .007f, Rib);
                    var pin = new Vector3(s*sign*.2f, -zig*s*PinOffset, 0);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        var centre = pin + Vector3.Back * (j * (s > 0 ? .145f : .181f));
                        Drum(-.017f, .017f, .013f, .013f, Foil, centre, AlongZ, 8);
                        Beam(centre, new(s*sign*.182f, 0, centre.Z), .012f, Slate);
                    }
                }
                Box(new(0,-.013f,0), new(.38f,.005f,.019f), Copper);
                Box(new(0,.011f,0), new(.009f,.003f,.453f), Foil);
                for (int k = -2; k <= 2; ++k)
                    Box(new(0,.011f,k*.075f), new(.36f,.002f,.005f), Grid);
            }
            if (!Fine) return;
            for (int i = 0; i < 8; ++i)
                for (int j = 0; j < 6; ++j)
                    Box(new((i-3.5f)*.045f,.011f,(j-2.5f)*.075f), new(.041f,.002f,.069f),
                        (i + j) % 3 == 0 ? SolarB : Solar);
            for (int i = -3; i <= 3; i++)
                if (i != 0) Box(new(i*.045f,.011f,0), new(.002f,.002f,.45f), Grid);
        }
    }
}
