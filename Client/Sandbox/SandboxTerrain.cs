using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Renders the 256x160 dynamic SandboxWorld grid into a crisp 1024x640 (4x4 sub-pixel)
/// pixel-art ImageTexture with chunked dirty updates, coastal foam, 3D relief shading,
/// shimmering ocean waves, lava glow, and crisp kingdom territory borders.
/// </summary>
public sealed partial class SandboxTerrain : Node2D
{
    public const int Sub = 4; // 4x4 subpixels per tile => 1024x640 crisp pixel canvas

    private int _w, _h;
    private byte[] _terrainBuf = [];
    private byte[] _borderBuf = [];
    private Image? _terrainImg;
    private ImageTexture? _terrainTex;
    private Image? _borderImg;
    private ImageTexture? _borderTex;
    private Sprite2D _terrainSprite = null!;
    private Sprite2D _borderSprite = null!;
    private ShaderMaterial _mat = null!;
    private readonly List<(int Cx, int Cy)> _dirtyChunks = [];
    private readonly Dictionary<ushort, uint> _settlementColors = [];
    private readonly Dictionary<ushort, ushort> _cityKingdoms = [];
    private readonly Dictionary<ushort, uint> _lastCityColors = [];

    public bool ShowTerritory { get; set; } = true;
    public bool DayNightCycle { get; set; } = false; // Default bright daylight like WorldBox; player can toggle
    public ImageTexture? TerrainTexture => _terrainTex;
    public ImageTexture? BorderTexture => _borderTex;

    private const string TerrainShaderCode = """
shader_type canvas_item;
render_mode unshaded;

uniform float clock = 0.0;
uniform float daylight = 1.0;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void fragment() {
    vec4 raw = texture(TEXTURE, UV);
    vec3 col = raw.rgb;
    float tag = raw.a * 255.0;
    vec2 px = floor(UV * vec2(textureSize(TEXTURE, 0)));

    // Water animation (tag 1..100) — organic painterly wave streaks & coastal surf
    if (tag < 105.0) {
        float depth = tag / 100.0;
        float n1 = noise(vec2(px.x * 0.032 + clock * 0.14, px.y * 0.085 - clock * 0.04));
        float n2 = noise(vec2(px.x * 0.065 - clock * 0.11, px.y * 0.16 + clock * 0.06));
        float swell = smoothstep(0.35, 0.78, n1 * 0.65 + n2 * 0.35);
        col += vec3(0.035, 0.075, 0.105) * (swell - 0.45);
        // Subtle organic horizontal wave crest sparkles (no grid dots!)
        float crest = smoothstep(0.76, 0.92, n2) * smoothstep(0.48, 0.75, n1);
        col += vec3(0.24, 0.34, 0.38) * crest * (0.28 + 0.55 * depth);
        // Soft coastal surf foam pulsing along shallow shoreline
        if (tag > 84.0) {
            float foam = smoothstep(0.42, 0.84, sin(clock * 2.4 + n1 * 6.2831));
            col = mix(col, vec3(0.90, 0.97, 1.0), foam * 0.36);
        }
    }
    // Molten lava pulse (tag ~200)
    else if (tag > 185.0 && tag < 212.0) {
        float pulse = 0.5 + 0.5 * sin(clock * 4.5 + px.x * 0.35 + px.y * 0.28);
        col = mix(col, vec3(1.0, 0.88, 0.32), pulse * 0.38);
    }
    // Active fire flicker (tag ~225)
    else if (tag > 212.0 && tag < 240.0) {
        float flick = 0.5 + 0.5 * sin(clock * 14.0 + px.x * 0.9 - px.y * 0.7);
        col = mix(col, vec3(1.0, 0.95, 0.48), flick * 0.42);
    }

    // Gentle drifting cloud shadow across the world
    vec2 cloudUv = px * 0.0055 + vec2(clock * 0.018, clock * 0.006);
    float c1 = noise(cloudUv);
    float c2 = noise(cloudUv * 2.1 + vec2(4.2, 1.7));
    float shadow = smoothstep(0.62, 0.86, c1 * 0.68 + c2 * 0.32);
    col *= (1.0 - shadow * 0.11);

    // Optional cozy daylight/twilight tint (lava/fire stay luminous!)
    bool emissive = tag > 185.0 && tag < 240.0;
    if (!emissive) {
        vec3 nightTint = vec3(0.56, 0.64, 0.84);
        vec3 warmDusk = vec3(1.04, 0.90, 0.78);
        vec3 lightCol = daylight > 0.5
            ? mix(warmDusk, vec3(1.0), (daylight - 0.5) * 2.0)
            : mix(nightTint, warmDusk, daylight * 2.0);
        col *= lightCol;
    }

    COLOR = vec4(col, 1.0);
}
""";

    public void Initialize(SandboxWorld world)
    {
        _w = world.Width;
        _h = world.Height;
        int pw = _w * Sub;
        int ph = _h * Sub;

        _terrainBuf = new byte[pw * ph * 4];
        _borderBuf = new byte[_w * _h * 4];

        _terrainImg = Image.CreateEmpty(pw, ph, false, Image.Format.Rgba8);
        _terrainTex = ImageTexture.CreateFromImage(_terrainImg);

        _borderImg = Image.CreateEmpty(_w, _h, false, Image.Format.Rgba8);
        _borderTex = ImageTexture.CreateFromImage(_borderImg);

        if (_terrainSprite == null)
        {
            _mat = new ShaderMaterial { Shader = new Shader { Code = TerrainShaderCode } };
            _terrainSprite = new Sprite2D
            {
                Centered = false,
                TextureFilter = TextureFilterEnum.Nearest,
                Material = _mat
            };
            AddChild(_terrainSprite);

            _borderSprite = new Sprite2D
            {
                Centered = false,
                TextureFilter = TextureFilterEnum.Nearest,
                Scale = new Vector2(Sub, Sub),
                Modulate = new Color(1, 1, 1, 0.82f)
            };
            AddChild(_borderSprite);
        }

        _terrainSprite.Texture = _terrainTex;
        _borderSprite.Texture = _borderTex;
        _lastCityColors.Clear();
        world.MarkAllChunksDirty();
        Sync(world, 0f);
    }

    public void Sync(SandboxWorld world, float clockSeconds)
    {
        if (_terrainImg == null || _terrainTex == null || _borderImg == null || _borderTex == null) return;

        _mat.SetShaderParameter("clock", clockSeconds);
        float day = DayNightCycle ? 0.5f + 0.5f * MathF.Sin(world.DayTime * MathF.Tau) : 1f;
        _mat.SetShaderParameter("daylight", day);
        _borderSprite.Visible = ShowTerritory;

        _settlementColors.Clear();
        _cityKingdoms.Clear();
        foreach (var s in world.Settlements)
        {
            if (!s.Alive) continue;
            var k = world.GetKingdom(s.KingdomId);
            _settlementColors[s.Id] = k?.ColorRgba ?? s.ColorRgba;
            _cityKingdoms[s.Id] = s.KingdomId;
        }

        bool paletteChanged = _settlementColors.Count != _lastCityColors.Count;
        if (!paletteChanged)
        {
            foreach (var kv in _settlementColors)
            {
                if (!_lastCityColors.TryGetValue(kv.Key, out uint prev) || prev != kv.Value)
                {
                    paletteChanged = true;
                    break;
                }
            }
        }

        _dirtyChunks.Clear();
        int count = world.ConsumeDirtyChunks(_dirtyChunks);
        if (count == 0 && !paletteChanged) return;

        if (count > 0)
        {
            foreach (var (cx, cy) in _dirtyChunks)
            {
                // Expand by 1 tile halo so coastlines, hill shade, and territory borders update seamlessly
                int x0 = Math.Max(0, cx * SandboxWorld.ChunkSize - 1);
                int y0 = Math.Max(0, cy * SandboxWorld.ChunkSize - 1);
                int x1 = Math.Min(_w - 1, (cx + 1) * SandboxWorld.ChunkSize);
                int y1 = Math.Min(_h - 1, (cy + 1) * SandboxWorld.ChunkSize);
                RasterizeRect(world, x0, y0, x1, y1);
            }
            _terrainImg.SetData(_w * Sub, _h * Sub, false, Image.Format.Rgba8, _terrainBuf);
            _terrainTex.Update(_terrainImg);
        }

        if (paletteChanged)
        {
            for (int ty = 0; ty < _h; ty++)
            for (int tx = 0; tx < _w; tx++)
            {
                ref readonly var tile = ref world.GetTile(tx, ty);
                PaintBorderPixel(world, tx, ty, in tile);
            }
            _lastCityColors.Clear();
            foreach (var kv in _settlementColors)
                _lastCityColors[kv.Key] = kv.Value;
        }

        _borderImg.SetData(_w, _h, false, Image.Format.Rgba8, _borderBuf);
        _borderTex.Update(_borderImg);
    }

    private void RasterizeRect(SandboxWorld world, int x0, int y0, int x1, int y1)
    {
        int pw = _w * Sub;
        for (int ty = y0; ty <= y1; ty++)
        for (int tx = x0; tx <= x1; tx++)
        {
            ref readonly var tile = ref world.GetTile(tx, ty);
            PaintTile(world, tx, ty, in tile, pw);
            PaintBorderPixel(world, tx, ty, in tile);
        }
    }

    private ushort KingdomOfTile(SandboxWorld world, int x, int y)
    {
        if (x < 0 || x >= _w || y < 0 || y >= _h) return 0;
        ushort sid = world.GetTile(x, y).SettlementId;
        return sid != 0 && _cityKingdoms.TryGetValue(sid, out ushort kid) ? kid : (ushort)0;
    }

    private void PaintBorderPixel(SandboxWorld world, int tx, int ty, in Tile tile)
    {
        int off = (ty * _w + tx) * 4;
        if (tile.SettlementId == 0 || !_settlementColors.TryGetValue(tile.SettlementId, out uint rgba))
        {
            _borderBuf[off] = 0; _borderBuf[off + 1] = 0; _borderBuf[off + 2] = 0; _borderBuf[off + 3] = 0;
            return;
        }

        ushort kid = _cityKingdoms.GetValueOrDefault(tile.SettlementId);
        bool outerEdge = tx == 0 || tx == _w - 1 || ty == 0 || ty == _h - 1
            || KingdomOfTile(world, tx - 1, ty) != kid
            || KingdomOfTile(world, tx + 1, ty) != kid
            || KingdomOfTile(world, tx, ty - 1) != kid
            || KingdomOfTile(world, tx, ty + 1) != kid;

        bool innerCityEdge = !outerEdge && (
            world.GetTile(tx - 1, ty).SettlementId != tile.SettlementId
            || world.GetTile(tx + 1, ty).SettlementId != tile.SettlementId
            || world.GetTile(tx, ty - 1).SettlementId != tile.SettlementId
            || world.GetTile(tx, ty + 1).SettlementId != tile.SettlementId);

        byte r = (byte)(rgba >> 24);
        byte g = (byte)(rgba >> 16);
        byte b = (byte)(rgba >> 8);
        if (outerEdge)
        {
            _borderBuf[off] = (byte)Math.Min(255, r + 45);
            _borderBuf[off + 1] = (byte)Math.Min(255, g + 45);
            _borderBuf[off + 2] = (byte)Math.Min(255, b + 45);
            _borderBuf[off + 3] = 228;
        }
        else if (innerCityEdge)
        {
            _borderBuf[off] = (byte)Math.Min(255, r + 20);
            _borderBuf[off + 1] = (byte)Math.Min(255, g + 20);
            _borderBuf[off + 2] = (byte)Math.Min(255, b + 20);
            _borderBuf[off + 3] = ((tx + ty) & 1) == 0 ? (byte)124 : (byte)54;
        }
        else
        {
            _borderBuf[off] = r;
            _borderBuf[off + 1] = g;
            _borderBuf[off + 2] = b;
            _borderBuf[off + 3] = 46;
        }
    }

    private void PaintTile(SandboxWorld world, int tx, int ty, in Tile tile, int pw)
    {
        byte r, g, b, tag = 255;
        int v = tile.Variant;
        int shade = 0;

        // Compute directional 3D relief shading from NW neighbor
        if (!tile.IsWater && tx > 0 && ty > 0)
        {
            int hNw = world.GetTile(tx - 1, ty - 1).Height;
            int diff = tile.Height - hNw;
            shade = Math.Clamp(diff * 2, -26, 26);
        }

        if (tile.Terrain == TerrainKind.Lava || tile.LavaHeat > 40)
        {
            r = 242; g = (byte)(76 + (v & 63)); b = 22; tag = 200;
        }
        else if (tile.IsWater)
        {
            bool adjLand = (tx > 0 && !world.GetTile(tx - 1, ty).IsWater)
                || (tx + 1 < _w && !world.GetTile(tx + 1, ty).IsWater)
                || (ty > 0 && !world.GetTile(tx, ty - 1).IsWater)
                || (ty + 1 < _h && !world.GetTile(tx, ty + 1).IsWater);

            float t = Math.Clamp(tile.Height / (float)SandboxWorld.SeaLevel, 0f, 1f);
            if (tile.Terrain == TerrainKind.DeepWater && !adjLand)
            {
                r = (byte)(18 + t * 24);
                g = (byte)(66 + t * 62);
                b = (byte)(132 + t * 56);
                tag = (byte)Math.Clamp((int)(t * 78), 10, 78);
            }
            else
            {
                r = (byte)(40 + t * 38);
                g = (byte)(136 + t * 54);
                b = (byte)(192 + t * 36);
                tag = adjLand ? (byte)96 : (byte)80;
            }
            if (tile.Freeze > 70)
            {
                float f = tile.Freeze / 255f;
                r = LerpB(r, 206, f * 0.85f);
                g = LerpB(g, 238, f * 0.85f);
                b = LerpB(b, 252, f * 0.85f);
                tag = 255; // frozen sea stops rippling
            }
        }
        else
        {
            switch (tile.Terrain)
            {
                case TerrainKind.Sand:
                    r = 232; g = 205; b = 132; break;
                case TerrainKind.Desert:
                    r = 224; g = 182; b = 98; break;
                case TerrainKind.Plains:
                    r = 128; g = 186; b = 78; break;
                case TerrainKind.Grassland:
                    r = 96; g = 172; b = 68; break;
                case TerrainKind.Forest:
                    r = 68; g = 138; b = 60; break;
                case TerrainKind.Tundra:
                    r = 172; g = 198; b = 196; break;
                case TerrainKind.Hills:
                    r = 138; g = 148; b = 112; break;
                case TerrainKind.Mountain:
                    r = 122; g = 126; b = 136; break;
                case TerrainKind.SnowPeak:
                    r = 236; g = 244; b = 252; break;
                case TerrainKind.Scorched:
                    r = 62; g = 54; b = 52; break;
                case TerrainKind.Obsidian:
                    r = 52; g = 42; b = 68; break;
                case TerrainKind.Crater:
                    r = 88; g = 74; b = 68; break;
                case TerrainKind.Farmland:
                    r = 188; g = 152; b = 72; break;
                case TerrainKind.Road:
                    r = 178; g = 152; b = 112; break;
                default:
                    r = 110; g = 175; b = 75; break;
            }

            if (tile.Freeze > 45 && tile.Terrain != TerrainKind.SnowPeak)
            {
                float f = Math.Clamp((tile.Freeze - 45) / 170f, 0f, 1f);
                r = LerpB(r, 232, f * 0.82f);
                g = LerpB(g, 244, f * 0.85f);
                b = LerpB(b, 252, f * 0.90f);
            }

            if (tile.Plague > 35)
            {
                float p = Math.Clamp(tile.Plague / 255f, 0f, 0.72f);
                r = LerpB(r, 152, p);
                g = LerpB(g, 64, p);
                b = LerpB(b, 198, p);
            }

            if (tile.Fire > 0)
            {
                r = 252; g = (byte)Math.Clamp(110 + (tile.Fire >> 1), 95, 225); b = 28;
                tag = 225;
            }
        }

        // Write 4x4 crisp subpixels with rich pixel detail
        int px0 = tx * Sub;
        int py0 = ty * Sub;
        for (int sy = 0; sy < Sub; sy++)
        for (int sx = 0; sx < Sub; sx++)
        {
            int h = ((tx * 37 + sx) * 73856093 ^ (ty * 41 + sy) * 19349663 ^ v) & 255;
            int grain = (h & 15) - 7;
            byte pr = ClampB(r + shade + grain);
            byte pg = ClampB(g + shade + grain);
            byte pb = ClampB(b + shade + grain);
            byte pTag = tag;

            // Farmland golden crop rows
            if (tile.Terrain == TerrainKind.Farmland && tile.Fire == 0)
            {
                if (sy % 2 == 0) { pr = ClampB(pr + 24); pg = ClampB(pg + 22); pb = ClampB(pb - 8); }
                else { pr = ClampB(pr - 28); pg = ClampB(pg - 26); pb = ClampB(pb - 18); }
            }
            // Obsidian purple glassy streaks
            else if (tile.Terrain == TerrainKind.Obsidian && ((sx + sy) & 3) == 1)
            {
                pr = 86; pg = 68; pb = 114;
            }
            // Lava hot core streaks
            else if ((tile.Terrain == TerrainKind.Lava || tile.LavaHeat > 40) && sx is 1 or 2 && sy is 1 or 2)
            {
                pr = 255; pg = 198; pb = 62;
            }
            // Organic craggy mountain ridge shading (no uniform tile dots!)
            else if (tile.Terrain == TerrainKind.Mountain)
            {
                bool ridgeLit = ty > 0 && world.GetTile(tx, ty - 1).Height < tile.Height;
                bool ridgeShadow = ty + 1 < _h && world.GetTile(tx, ty + 1).Height > tile.Height;
                if (ridgeLit && sy == 0) { pr = ClampB(pr + 24); pg = ClampB(pg + 26); pb = ClampB(pb + 30); }
                else if (ridgeShadow && sy == 3) { pr = ClampB(pr - 22); pg = ClampB(pg - 22); pb = ClampB(pb - 18); }
                else if (((h + sx * 13 + sy * 7) & 31) == 0) { pr = ClampB(pr - 16); pg = ClampB(pg - 16); pb = ClampB(pb - 14); }
            }
            // Soft organic hill terrace shading
            else if (tile.Terrain == TerrainKind.Hills)
            {
                if (ty > 0 && world.GetTile(tx, ty - 1).Height + 4 < tile.Height && sy == 0)
                { pr = ClampB(pr + 14); pg = ClampB(pg + 15); pb = ClampB(pb + 10); }
            }

            // Sparkling visible Ore clusters (only on occasional pixels for organic feel)
            if (tile.Ore != OreKind.None && tile.Fire == 0 && !tile.IsWater && ((sx == (1 + (v & 1)) && sy == (1 + ((v >> 1) & 1))) || (sx == 2 && sy == 1 && (v & 4) != 0)))
            {
                switch (tile.Ore)
                {
                    case OreKind.Stone: pr = 198; pg = 202; pb = 210; break;
                    case OreKind.Iron: pr = 216; pg = 164; pb = 128; break;
                    case OreKind.Gold: pr = 255; pg = 216; pb = 64; break;
                    case OreKind.Crystal: pr = 94; pg = 238; pb = 255; break;
                }
            }

            // Crisp miniature pixel trees directly inside forest/tree tiles!
            if (tile.TreeDensity > 35 && tile.Fire == 0 && !tile.IsWater && tile.Terrain != TerrainKind.Lava)
            {
                bool dense = tile.TreeDensity > 130;
                bool isTreeSpot = dense
                    ? (sx is 1 or 2 && sy is 0 or 1 or 2) || (sx == 0 && sy == 1 && (v & 1) == 0)
                    : (sx == 1 + (v & 1) && sy is 1 or 2);
                if (isTreeSpot)
                {
                    bool trunk = sy == 2 && sx == 1 + (v & 1);
                    if (trunk)
                    {
                        pr = 104; pg = 68; pb = 40;
                    }
                    else
                    {
                        bool cold = tile.Temperature < 4 || tile.Freeze > 80;
                        bool warm = tile.Temperature > 26;
                        if (cold) { pr = 46; pg = 112; pb = 88; if (sy == 0) { pr = 215; pg = 238; pb = 246; } }
                        else if (warm) { pr = 72; pg = 158; pb = 54; if (sy == 0) { pr = 132; pg = 204; pb = 78; } }
                        else { pr = 38; pg = 114; pb = 52; if (sy == 0) { pr = 88; pg = 172; pb = 74; } }
                    }
                }
                else if (sy == 3 && sx is 1 or 2) // tiny tree ground shadow
                {
                    pr = ClampB(pr - 22); pg = ClampB(pg - 22); pb = ClampB(pb - 18);
                }
            }

            int idx = ((py0 + sy) * pw + (px0 + sx)) * 4;
            _terrainBuf[idx] = pr;
            _terrainBuf[idx + 1] = pg;
            _terrainBuf[idx + 2] = pb;
            _terrainBuf[idx + 3] = pTag;
        }
    }

    private static byte ClampB(int v) => (byte)Math.Clamp(v, 0, 255);
    private static byte LerpB(byte a, byte b, float t) => (byte)Math.Clamp((int)(a + (b - a) * t), 0, 255);
}
