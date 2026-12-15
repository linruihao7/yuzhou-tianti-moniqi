using System;
using static System.MathF;

// Linear data, one tile per material. Heights are measured in texels.
internal static class Plating
{
    const int Size = 512;

    internal static byte[] Create(int family)
    {
        int side = family == 0 ? 1024 : Size;
        var pixels = new byte[side * side * 4];
        var heights = new float[side * side];
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            float u = x + .5f, v = y + .5f;
            Surface s = family switch
            {
                0 => Hull(u % Size, v % Size, x / Size + 2 * (y / Size)),
                1 => Metal(u, v),
                2 => Solar(u, v),
                _ => throw new ArgumentOutOfRangeException(nameof(family))
            };
            int i = y * side + x;
            heights[i] = s.Height;
            pixels[4 * i + 2] = Encode(224 + s.Tone);
            pixels[4 * i + 3] = Encode(128 + s.Roughness);
        }

        // Derivatives wrap in both axes. Green encodes normal.Y along increasing V.
        float Height(int x, int y) => heights[(y & (side - 1)) * side + (x & (side - 1))];
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            float nx = (Height(x - 1, y) - Height(x + 1, y)) * .5f;
            float ny = (Height(x, y - 1) - Height(x, y + 1)) * .5f;
            float scale = 127 / Sqrt(1 + nx * nx + ny * ny);
            int i = (y * side + x) * 4;
            pixels[i] = Encode(128 + nx * scale);
            pixels[i + 1] = Encode(128 + ny * scale);
        }
        return pixels;
    }

    static byte Encode(float value) => (byte)Math.Clamp(Round(value), 0, 255);
    static float Smooth(float t) => (3 - 2 * t) * t * t;
    static float Line(float d, float radius) => Math.Clamp(radius + .5f - Abs(d), 0, 1);
    static float Ramp(float x, float start, float length) => Math.Clamp(x - start, 0, length);
    static float Jog(float x, float start, float end, float depth) =>
        Ramp(x, start, depth) - Ramp(x, end, depth);

    // Signed distance to a clipped rectangle, positive inside.
    static float Chamfer(float dx, float dy, float cut) => Min(Min(dx, dy), (dx + dy - cut) * .707107f);

    struct Surface(float height, float tone, float roughness)
    {
        public float Height = height, Tone = tone, Roughness = roughness;

        public void Joint(float distance, float width, float strength = 1)
        {
            float d = Abs(distance) / width;
            float bevel = Smooth(Max(0, 1 - d / 3.6f));
            float gap = Line(d, 1.12f);
            float rim = Line(d - 3.25f, .68f);
            Height -= strength * width * (1.65f * bevel + .33f * gap);
            Tone += strength * (17 * rim - 39 * bevel - 91 * gap);
            Roughness += strength * (41 * bevel - 28 * rim);
        }

        public void Fastener(float x, float y)
        {
            float r = Sqrt(x * x + y * y);
            float recess = Line(r, 4.2f), head = Line(r, 2.9f), slot = Line(r, 1.25f);
            Height += -.95f * recess + .66f * head - .82f * slot;
            Tone += -104 * recess + 119 * head - 98 * slot;
            Roughness += 15 * recess - 48 * head;
        }
    }

    static Surface Hull(float x, float y, int variant)
    {
        // Three staggered courses with interlocking shoulders. The last wraps past V=1.
        float a = 30 + Jog(x, 112, 277, 27);
        float b = 202 - Jog(x, 204, 419, 30);
        float c = 347 + Jog(x, 57, 171, 25) - Jog(x, 330, 450, 21);
        float v = y < a ? y + Size : y;
        float dx, dy, paint;
        if (v < b)
        {
            float split = (variant is 0 or 3 ? 338 : 270) - Ramp(v, 88, 25);
            dx = Min(Abs(x - 54), Abs(x - split));
            dy = Min(v - a, b - v);
            paint = x >= 54 && x < split ? (variant is 0 or 3 ? 6 : -5) : -7;
        }
        else if (v < c)
        {
            float split = 280 + Ramp(v, 250, 25);
            dx = Min(Abs(x - split), Min(Abs(x - 147), Abs(x - 477)));
            dy = Min(v - b, c - v);
            paint = x < 147 || x >= 477 ? 9 : x < split ? -11 : 0;
        }
        else
        {
            dx = Min(Abs(x - 93), Abs(x - 386));
            dy = Min(v - c, a + Size - v);
            paint = x >= 93 && x < 386 ? 1 : -13;
        }

        float coat = Noise(x, y, 8, 8), grain = Noise(x, y, 256, 256);
        var s = new Surface(.036f * grain, paint + 4 * coat + 3 * grain, -paint + 12 * coat + 5 * grain);
        s.Joint(Chamfer(dx, dy, 5), 1.12f);
        if (dx < 19 && dy < 19) s.Fastener(dx - 12, dy - 12);

        // Flush service cover with a narrow inner lip, captive bolts and recessed latch.
        float u = Abs(x - 220), w = Abs(y - 117);
        float cover = Chamfer(47 - u, 33 - w, 10);
        if (variant == 0 && cover > -5)
        {
            s.Joint(cover, .96f);
            s.Joint(cover - 6, .60f, .56f);
            if (cover > 0) { s.Tone -= 14; s.Roughness -= 19; }
            s.Fastener(u - 33, w - 19);
            s.Joint(Max(0, u - 11) + Abs(y - 132), 1.35f, .86f);
        }

        // Other bays carry a recessed round inspection cap or an array of ribs.
        if (variant == 3)
        {
            float r = Sqrt((x - 151)*(x - 151) + (y - 129)*(y - 129));
            s.Joint(r - 28, 1.15f);
            s.Joint(r - 21, .8f, .66f);
            s.Joint(Abs(y - 129) + Max(0, Abs(x - 151) - 12), 1.6f, .74f);
            if (r < 23) { s.Tone -= 29; s.Roughness -= 32; }
        }
        if (variant == 1 && x > 114 && x < 217 && y > 82 && y < 139)
        {
            float g = Abs((x - 114) % 13 - 6.5f);
            s.Joint(g + Max(0, Abs(y - 110) - 19), 1.18f, .68f);
        }
        // Shallow cooling slots and two inset indexing strips.
        if (variant is 0 or 2 && x > 360 && x < 427 && y > 220 && y < 271)
        {
            float slot = Abs((y - 220) % 10 - 5);
            s.Joint(slot + Max(0, Abs(x - 393) - 25), 1.15f, .93f);
        }
        float strip = Max(0, Abs(x - 164) - 41) + Abs(Abs(y - 484) - 5);
        s.Joint(strip, .87f, .69f);
        return s;
    }

    static Surface Metal(float x, float y)
    {
        float brush = Noise(x, y, 16, 512) + .5f * Noise(x, y, 64, 256);
        float roll = Noise(x, y, 4, 32);
        float belt = 78 + Jog(x, 189, 370, 18);
        float joint = 386 - Jog(x, 62, 221, 21);
        float tint = y > belt && y < joint ? 4 : -6;
        var s = new Surface(.068f * brush + .12f * roll, tint + brush * 8 + roll * 5,
            24 * brush + 17 * roll - tint);
        s.Joint(y - belt, .88f, .75f);
        s.Joint(y - joint, 1.05f, .85f);
        float span = Max(0, Abs(x - 147) - 72);
        s.Joint(span + Abs(y - 351), .76f, .63f);
        s.Joint(Max(0, Abs(x - 370) - 48) + Abs(y - 111), .90f, .70f);
        s.Fastener(Abs(x - 146) - 65, y - 378);
        return s;
    }

    static Surface Solar(float x, float y)
    {
        float u = Abs(x % 128 - 64), v = Abs(y % 64 - 32);
        float edge = Chamfer(62 - u, 30 - v, 7);
        float cell = Hash((int)x / 128, (int)y / 64);
        float glass = Smooth(Math.Clamp((edge + 1) * .5f, 0, 1));
        float border = Line(edge - 1.2f, .83f);
        float finger = Line(Abs(y % 8 - 4), .60f);
        float ribbon = Line(u - 32, 1.35f + 1.3f * Line(v - 26, 2.2f));
        float wire = Max(finger * glass * .55f, ribbon);
        float tone = -113 * (1 - glass) + glass * (cell * 14 - 9 + border * 30) + wire * 42;
        return new Surface(.72f * glass + .18f * ribbon + .06f * finger * glass,
            tone, 37 * (1 - glass) + cell * 9 - wire * 31);
    }

    // Value noise on a periodic lattice. Integer hashing avoids process-dependent seeds.
    static float Noise(float x, float y, int columns, int rows)
    {
        float u = x * columns / Size, v = y * rows / Size;
        int i = (int)u, j = (int)v, nextI = (i + 1) % columns, nextJ = (j + 1) % rows;
        float a = Smooth(u - i), b = Smooth(v - j);
        float lo = Hash(i, j) * (1 - a) + Hash(nextI, j) * a;
        float hi = Hash(i, nextJ) * (1 - a) + Hash(nextI, nextJ) * a;
        return lo * (1 - b) + hi * b;
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)x * 0x9e3779b9u + (uint)y * 0x85ebca6bu + 0x7f4a7c15u;
            h = (h ^ (h >> 16)) * 0x7feb352du;
            h = (h ^ (h >> 15)) * 0x846ca68bu;
            return (h ^ (h >> 16)) / 2147483648f - 1;
        }
    }
}
