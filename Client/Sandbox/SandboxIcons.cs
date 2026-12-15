using System;
using System.Collections.Generic;
using System.IO;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Hand-crafted procedural 16x16 crisp pixel-art icons, plus optional external PNG override
/// support (drop Aseprite-exported PNGs into Art/Sandbox/icons/ to customize any icon).
/// </summary>
public static class SandboxIcons
{
    private const int Sz = 16;
    private static readonly Dictionary<string, ImageTexture> Cache = new();

    public static ImageTexture ForPower(GodPower power) =>
        Get("p_" + (int)power, $"power_{power.ToString().ToLowerInvariant()}.png", g => DrawPower(g, power));
    public static ImageTexture ForCategory(int cat) =>
        Get("c_" + cat, $"cat_{cat}.png", g => DrawCategory(g, cat));
    public static ImageTexture ForAction(string key) =>
        Get("a_" + key, $"act_{key}.png", g => DrawAction(g, key));
    public static ImageTexture ForSpacePower(SpacePower power) =>
        Get("sp_" + (int)power, $"space_{power.ToString().ToLowerInvariant()}.png", g => DrawSpacePower(g, power));
    public static ImageTexture ForSpaceCategory(int cat) =>
        Get("sc_" + cat, $"space_cat_{cat}.png", g => DrawSpaceCategory(g, cat));

    private static ImageTexture Get(string key, string overrideFile, Action<Px> paint)
    {
        if (Cache.TryGetValue(key, out var tex)) return tex;
        if (TryLoadCustomPng(overrideFile) is { } custom)
        {
            Cache[key] = custom;
            return custom;
        }
        var px = new Px(Sz, Sz);
        paint(px);
        tex = px.ToTexture();
        Cache[key] = tex;
        return tex;
    }

    private static ImageTexture? TryLoadCustomPng(string fileName)
    {
        string[] candidates =
        [
            Path.Combine(OS.GetExecutablePath().GetBaseDir(), "Art", "Sandbox", "icons", fileName),
            ProjectSettings.GlobalizePath("res://../Art/Sandbox/icons/" + fileName),
            ProjectSettings.GlobalizePath("res://Sandbox/icons/" + fileName)
        ];
        foreach (string path in candidates)
        {
            if (!File.Exists(path)) continue;
            var img = new Image();
            if (img.Load(path) == Error.Ok) return ImageTexture.CreateFromImage(img);
        }
        return null;
    }

    private sealed class Px(int w, int h)
    {
        private readonly byte[] _buf = new byte[w * h * 4];

        public void Set(int x, int y, uint rgba)
        {
            if ((uint)x >= (uint)w || (uint)y >= (uint)h) return;
            int i = (y * w + x) * 4;
            _buf[i] = (byte)(rgba >> 24);
            _buf[i + 1] = (byte)(rgba >> 16);
            _buf[i + 2] = (byte)(rgba >> 8);
            _buf[i + 3] = (byte)(rgba & 0xFF);
        }

        public void Rect(int x, int y, int rw, int rh, uint rgba)
        {
            for (int j = y; j < y + rh; j++)
            for (int i = x; i < x + rw; i++)
                Set(i, j, rgba);
        }

        public void Disc(float cx, float cy, float r, uint rgba)
        {
            float r2 = r * r;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                if (dx * dx + dy * dy <= r2) Set(x, y, rgba);
            }
        }

        public void Line(int x0, int y0, int x1, int y1, uint rgba)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            while (true)
            {
                Set(x0, y0, rgba);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        public void Outline(uint edgeRgba)
        {
            var copy = (byte[])_buf.Clone();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (copy[(y * w + x) * 4 + 3] > 0) continue;
                bool adj = false;
                if (x > 0 && copy[(y * w + x - 1) * 4 + 3] > 0) adj = true;
                else if (x + 1 < w && copy[(y * w + x + 1) * 4 + 3] > 0) adj = true;
                else if (y > 0 && copy[((y - 1) * w + x) * 4 + 3] > 0) adj = true;
                else if (y + 1 < h && copy[((y + 1) * w + x) * 4 + 3] > 0) adj = true;
                if (adj) Set(x, y, edgeRgba);
            }
        }

        public ImageTexture ToTexture()
        {
            using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, _buf);
            return ImageTexture.CreateFromImage(img);
        }
    }

    private const uint Ink = 0x26170DFF;

    private static void DrawCategory(Px g, int cat)
    {
        switch (cat)
        {
            case 0: DrawPower(g, GodPower.RaiseLand); break;
            case 1: DrawPower(g, GodPower.PlantForest); break;
            case 2: DrawPower(g, GodPower.SpawnTribe); break;
            case 3: DrawPower(g, GodPower.RainCloud); break;
            case 4: DrawPower(g, GodPower.Meteor); break;
            default: DrawPower(g, GodPower.InspireSpark); break;
        }
    }

    private static void DrawAction(Px g, string key)
    {
        switch (key)
        {
            case "inspect":
                g.Disc(6.5f, 6.5f, 4.5f, 0xFFE394FF);
                g.Disc(6.5f, 6.5f, 2.7f, 0x7CE5FFFF);
                g.Set(5, 5, 0xFFFFFFFF);
                g.Line(10, 10, 14, 14, 0xC88042FF);
                g.Line(10, 11, 13, 14, 0x8F5326FF);
                g.Outline(Ink);
                break;
            case "pause":
                g.Rect(4, 3, 3, 10, 0xFFE49EFF);
                g.Rect(9, 3, 3, 10, 0xFFE49EFF);
                g.Outline(Ink);
                break;
            case "play":
                for (int y = 0; y < 10; y++)
                {
                    int w = y < 5 ? y * 2 + 2 : (9 - y) * 2 + 2;
                    g.Rect(4, 3 + y, Math.Min(w, 9), 1, 0x8EF57BFF);
                }
                g.Outline(Ink);
                break;
            case "random":
                g.Rect(3, 3, 10, 10, 0xFFF2D6FF);
                g.Rect(3, 11, 10, 2, 0xD9BC8FFF);
                g.Set(5, 5, 0x4A2B18FF); g.Set(10, 5, 0x4A2B18FF);
                g.Set(8, 8, 0xE04F3EFF);
                g.Set(5, 10, 0x4A2B18FF); g.Set(10, 10, 0x4A2B18FF);
                g.Outline(Ink);
                break;
            case "space":
                g.Disc(8f, 8f, 4.3f, 0x4DA6FFFF);
                g.Rect(6, 5, 4, 3, 0x62C95EFF);
                g.Rect(9, 8, 3, 2, 0x52B555FF);
                g.Line(2, 11, 13, 5, 0xFFD978FF);
                g.Line(2, 12, 13, 6, 0xF5B542FF);
                g.Set(3, 3, 0xFFFFFFFF); g.Set(13, 12, 0x88E8FFFF);
                g.Outline(0x0E1B33FF);
                break;
            case "day":
                g.Disc(8f, 8f, 4f, 0xFFD84DFF);
                g.Disc(7.2f, 7.2f, 2.2f, 0xFFF7B5FF);
                g.Line(8, 1, 8, 3, 0xFFAE33FF); g.Line(8, 13, 8, 15, 0xFFAE33FF);
                g.Line(1, 8, 3, 8, 0xFFAE33FF); g.Line(13, 8, 15, 8, 0xFFAE33FF);
                g.Outline(Ink);
                break;
            case "crown":
                g.Rect(3, 9, 10, 4, 0xFFCA3DFF);
                g.Rect(3, 5, 2, 5, 0xFFCA3DFF);
                g.Rect(7, 4, 2, 6, 0xFFE87BFF);
                g.Rect(11, 5, 2, 5, 0xFFCA3DFF);
                g.Set(4, 10, 0xE84848FF); g.Set(8, 10, 0x57E0FFFF); g.Set(12, 10, 0xE84848FF);
                g.Outline(Ink);
                break;
            case "ledger":
                // Warm scroll with kingdom flag bars
                g.Rect(3, 2, 10, 12, 0xF5E3BDFF);
                g.Rect(2, 2, 12, 2, 0xCFA468FF);
                g.Rect(2, 12, 12, 2, 0xCFA468FF);
                g.Rect(5, 5, 2, 2, 0xE8483EFF); g.Rect(8, 5, 4, 1, 0x6E482BFF);
                g.Rect(5, 8, 2, 2, 0x3B8EF5FF); g.Rect(8, 8, 4, 1, 0x6E482BFF);
                g.Rect(5, 10, 6, 1, 0x8A623DFF);
                g.Outline(Ink);
                break;
            case "swords":
                DrawPower(g, GodPower.TriggerWar);
                break;
            case "surface":
                g.Disc(8f, 8f, 5.4f, 0x2F8EE0FF);
                g.Rect(5, 5, 4, 3, 0x6AD652FF);
                g.Rect(8, 8, 4, 3, 0x7EE660FF);
                g.Rect(4, 9, 2, 2, 0xE8C872FF);
                g.Set(6, 3, 0xEBF8FFFF);
                g.Outline(0x18261EFF);
                break;
            default:
                g.Disc(8f, 8f, 5f, 0xFFD57AFF);
                g.Outline(Ink);
                break;
        }
    }

    private static void DrawPower(Px g, GodPower power)
    {
        switch (power)
        {
            case GodPower.RaiseLand:
                g.Rect(2, 11, 12, 3, 0x2B7EC9FF);
                g.Rect(3, 8, 10, 4, 0xE5C67EFF);
                g.Rect(4, 6, 8, 4, 0x5EB848FF);
                g.Rect(5, 5, 6, 2, 0x84D95AFF);
                // Up arrow
                g.Line(8, 2, 8, 7, 0xFFF3A8FF);
                g.Set(7, 3, 0xFFF3A8FF); g.Set(9, 3, 0xFFF3A8FF);
                g.Outline(Ink);
                break;

            case GodPower.LowerLand:
                g.Rect(2, 9, 12, 5, 0x1E65B0FF);
                g.Rect(2, 8, 12, 2, 0x45A8E8FF);
                g.Set(4, 9, 0xB8F0FFFF); g.Set(10, 10, 0xB8F0FFFF);
                // Down arrow
                g.Line(8, 2, 8, 7, 0xFFF3A8FF);
                g.Set(7, 6, 0xFFF3A8FF); g.Set(9, 6, 0xFFF3A8FF);
                g.Outline(Ink);
                break;

            case GodPower.RaiseMountain:
                for (int r = 0; r < 10; r++)
                {
                    int w = r + 1;
                    g.Rect(8 - w / 2, 3 + r, w, 1, r < 3 ? 0xF2F7FFFF : r < 6 ? 0x8E97A8FF : 0x69707FFF);
                    if (r >= 3) g.Rect(8, 3 + r, (w + 1) / 2, 1, 0x515766FF);
                }
                g.Outline(Ink);
                break;

            case GodPower.PaintGrass:
                g.Rect(2, 7, 12, 7, 0x55AD42FF);
                g.Rect(3, 6, 10, 3, 0x7ED455FF);
                g.Line(5, 6, 4, 3, 0x9BE868FF);
                g.Line(8, 6, 8, 2, 0x7ED455FF);
                g.Line(11, 6, 12, 3, 0x9BE868FF);
                g.Set(6, 10, 0xFFE35CFF); g.Set(10, 9, 0xFF7FA8FF);
                g.Outline(Ink);
                break;

            case GodPower.PaintDesert:
                g.Rect(2, 8, 12, 6, 0xE3B75EFF);
                g.Rect(3, 6, 6, 3, 0xF5D27DFF);
                g.Rect(9, 7, 4, 2, 0xF5D27DFF);
                g.Rect(10, 4, 2, 5, 0x4CA64BFF);
                g.Set(9, 5, 0x4CA64BFF); g.Set(12, 6, 0x4CA64BFF);
                g.Outline(Ink);
                break;

            case GodPower.PaintSnow:
                g.Line(8, 2, 8, 13, 0xB8F0FFFF);
                g.Line(2, 8, 13, 8, 0xB8F0FFFF);
                g.Line(4, 4, 12, 12, 0x7ED8F7FF);
                g.Line(12, 4, 4, 12, 0x7ED8F7FF);
                g.Rect(7, 7, 2, 2, 0xFFFFFFFF);
                g.Outline(0x1C3A54FF);
                break;

            case GodPower.PaintLava:
                g.Disc(8f, 9.5f, 4.8f, 0xE8441CFF);
                g.Disc(8f, 9.5f, 3.0f, 0xFF9326FF);
                g.Disc(7.5f, 9f, 1.5f, 0xFFF275FF);
                g.Disc(8f, 4.2f, 1.8f, 0xFF7B24FF);
                g.Set(12, 5, 0xFFD24CFF);
                g.Outline(Ink);
                break;

            case GodPower.Demolish:
                g.Line(3, 3, 12, 12, 0xE64B3CFF);
                g.Line(4, 3, 12, 11, 0xFF7666FF);
                g.Line(12, 3, 3, 12, 0xE64B3CFF);
                g.Line(11, 3, 3, 11, 0xFF7666FF);
                g.Outline(Ink);
                break;

            case GodPower.PlantForest:
                g.Rect(7, 10, 2, 4, 0x7A4B2AFF);
                for (int r = 0; r < 5; r++) g.Rect(8 - r, 2 + r, r * 2 + 1, 1, r < 2 ? 0x7DE058FFu : 0x3D9941FFu);
                for (int r = 0; r < 5; r++) g.Rect(8 - r - 1, 6 + r, r * 2 + 3, 1, 0x2F803AFF);
                g.Outline(Ink);
                break;

            case GodPower.SprinkleOre:
                g.Disc(8f, 9f, 5f, 0x757D8CFF);
                g.Rect(5, 6, 3, 3, 0xFFD94AFF);
                g.Rect(9, 8, 3, 3, 0x5CE8FFFF);
                g.Set(6, 7, 0xFFFBE0FF); g.Set(10, 9, 0xE8FFFFFF);
                g.Outline(Ink);
                break;

            case GodPower.SpawnHerbivore:
                g.Rect(4, 8, 7, 4, 0xBA7B45FF);
                g.Rect(9, 5, 3, 4, 0xD19156FF);
                g.Rect(5, 12, 1, 2, 0x7D4C27FF); g.Rect(9, 12, 1, 2, 0x7D4C27FF);
                g.Line(10, 4, 9, 2, 0xE8C894FF); g.Line(11, 4, 13, 2, 0xE8C894FF);
                g.Set(11, 6, 0x22150DFF);
                g.Outline(Ink);
                break;

            case GodPower.SpawnPredator:
                g.Rect(4, 8, 7, 4, 0x8C95A3FF);
                g.Rect(9, 6, 4, 3, 0xA8B1BFFF);
                g.Set(9, 5, 0x737B8AFF); g.Set(11, 5, 0x737B8AFF);
                g.Set(11, 7, 0xFFAE33FF); // amber eye
                g.Rect(5, 12, 1, 2, 0x5E6673FF); g.Rect(9, 12, 1, 2, 0x5E6673FF);
                g.Line(4, 9, 2, 7, 0x737B8AFF);
                g.Outline(Ink);
                break;

            case GodPower.SpawnTribe:
                // Warm tribe campfire + banner
                g.Rect(4, 11, 8, 2, 0x7C4A26FF);
                g.Rect(5, 10, 6, 2, 0x995F34FF);
                g.Disc(8f, 8.2f, 3.2f, 0xFF681FFF);
                g.Disc(8f, 8.8f, 1.8f, 0xFFE65EFF);
                g.Set(8, 4, 0xFFE65EFF);
                g.Line(12, 3, 12, 12, 0xCFA870FF);
                g.Rect(12, 3, 3, 3, 0xE84B3EFF);
                g.Outline(Ink);
                break;

            case GodPower.BlessUnit:
                g.Disc(8f, 8f, 5.2f, 0xFFD94AFF);
                g.Disc(8f, 8f, 3.0f, 0xFFF8BDFF);
                g.Line(8, 1, 8, 14, 0xFFFDF0FF);
                g.Line(1, 8, 14, 8, 0xFFFDF0FF);
                g.Outline(Ink);
                break;

            case GodPower.SpawnSettlers:
                // Cute pixel villager head + tunic
                g.Rect(6, 3, 4, 4, 0xFFD4A6FF);
                g.Rect(6, 3, 4, 1, 0x6B3E22FF);
                g.Set(7, 5, 0x26170DFF); g.Set(9, 5, 0x26170DFF);
                g.Rect(5, 7, 6, 5, 0x45A6E8FF);
                g.Rect(6, 12, 2, 2, 0x5E3E26FF); g.Rect(8, 12, 2, 2, 0x5E3E26FF);
                g.Outline(Ink);
                break;

            case GodPower.RainCloud:
                g.Disc(6f, 6.5f, 3.2f, 0xD8EEFFFF);
                g.Disc(10f, 6.5f, 3.2f, 0xB8DCFAFF);
                g.Disc(8f, 5f, 3.2f, 0xF0F9FFFF);
                g.Line(5, 11, 4, 13, 0x4EB8FFFF);
                g.Line(8, 11, 7, 14, 0x4EB8FFFF);
                g.Line(11, 11, 10, 13, 0x4EB8FFFF);
                g.Outline(0x1E3852FF);
                break;

            case GodPower.HeatWave:
                g.Disc(8f, 8f, 4.2f, 0xFF6A2BFF);
                g.Disc(8f, 8f, 2.4f, 0xFFE35CFF);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.PI / 4f;
                    g.Set((int)MathF.Round(8 + MathF.Cos(a) * 6), (int)MathF.Round(8 + MathF.Sin(a) * 6), 0xFF9E33FF);
                }
                g.Outline(Ink);
                break;

            case GodPower.ColdSnap:
                g.Disc(8f, 8f, 5f, 0x52C8FFFF);
                g.Line(8, 2, 8, 13, 0xE8FFFFFF);
                g.Line(3, 8, 13, 8, 0xE8FFFFFF);
                g.Line(4, 4, 12, 12, 0xB3EEFFFF);
                g.Line(12, 4, 4, 12, 0xB3EEFFFF);
                g.Outline(0x16344DFF);
                break;

            case GodPower.FertileBloom:
                g.Line(8, 8, 8, 14, 0x46B84AFF);
                g.Rect(6, 11, 2, 1, 0x62D45EFF);
                g.Rect(9, 10, 2, 1, 0x62D45EFF);
                g.Disc(8f, 6f, 3.6f, 0xFF73B5FF);
                g.Disc(8f, 6f, 1.6f, 0xFFE859FF);
                g.Outline(Ink);
                break;

            case GodPower.Lightning:
                g.Line(10, 2, 6, 7, 0xFFF266FF);
                g.Line(11, 2, 7, 7, 0xFFFFFFFF);
                g.Line(6, 7, 10, 7, 0xFFF266FF);
                g.Line(10, 7, 5, 14, 0xFFD038FF);
                g.Line(9, 7, 5, 13, 0xFFFFFFFF);
                g.Outline(0x2B240AFF);
                break;

            case GodPower.Meteor:
                g.Line(13, 2, 7, 8, 0xFF5522FF);
                g.Line(11, 2, 6, 7, 0xFFB030FF);
                g.Line(13, 4, 8, 9, 0xFFE866FF);
                g.Disc(6f, 10f, 3.8f, 0x6E483BFF);
                g.Disc(5.5f, 9.5f, 2.2f, 0xFF8329FF);
                g.Set(5, 9, 0xFFF48CFF);
                g.Outline(Ink);
                break;

            case GodPower.Volcano:
                for (int r = 0; r < 8; r++)
                    g.Rect(6 - r / 2, 6 + r, 4 + r, 1, r < 2 ? 0x59443DFFu : 0x453530FFu);
                g.Rect(6, 5, 4, 2, 0xFF5E1FFF);
                g.Set(7, 4, 0xFFE052FF); g.Set(9, 3, 0xFF8826FF);
                g.Set(6, 3, 0xB8B8C2FF); g.Set(8, 2, 0xD9D9E3FF);
                g.Outline(Ink);
                break;

            case GodPower.Wildfire:
                g.Disc(8f, 10f, 4.4f, 0xE83D1AFF);
                g.Disc(8f, 9.5f, 3.0f, 0xFF8C24FF);
                g.Disc(8f, 10.5f, 1.7f, 0xFFF275FF);
                g.Line(8, 2, 7, 6, 0xFF8C24FF);
                g.Line(9, 4, 10, 7, 0xE83D1AFF);
                g.Outline(Ink);
                break;

            case GodPower.Plague:
                g.Rect(6, 2, 4, 3, 0xA9E868FF);
                g.Disc(8f, 10f, 4.5f, 0x9B42E8FF);
                g.Disc(7f, 9f, 2.2f, 0xC878FFFF);
                g.Set(9, 10, 0x7CFF6BFF); g.Set(6, 11, 0x7CFF6BFF);
                g.Outline(0x210D33FF);
                break;

            case GodPower.InspireSpark:
                // Glowing sci-fi astral crystal star
                g.Disc(8f, 8f, 4.5f, 0x3EC4FFFF);
                g.Line(8, 1, 8, 14, 0xE0FFFFFF);
                g.Line(1, 8, 14, 8, 0xE0FFFFFF);
                g.Line(4, 4, 12, 12, 0xB07CFFff);
                g.Line(12, 4, 4, 12, 0xB07CFFFF);
                g.Disc(8f, 8f, 1.8f, 0xFFFFFFFF);
                g.Outline(0x142045FF);
                break;

            case GodPower.TimeQuake:
                g.Disc(8f, 8f, 6.2f, 0x4ED4FFFF);
                g.Disc(8f, 8f, 4.4f, 0x243D59FF);
                g.Disc(8f, 8f, 3.0f, 0x8CF2FFFF);
                g.Disc(8f, 8f, 1.5f, 0xFFFFFFFF);
                g.Outline(0x102238FF);
                break;

            case GodPower.TriggerWar:
                // Crossed steel swords with fiery crimson aura
                g.Line(3, 3, 12, 12, 0xE2EAF2FF);
                g.Line(4, 3, 12, 11, 0xFFFFFFFF);
                g.Line(12, 3, 3, 12, 0xC8D4E0FF);
                g.Line(11, 3, 3, 11, 0xF5FAFFFF);
                g.Rect(3, 10, 3, 2, 0xE8A838FF);
                g.Rect(10, 10, 3, 2, 0xE8A838FF);
                g.Set(2, 13, 0xE8483EFF); g.Set(13, 13, 0xE8483EFF);
                g.Outline(Ink);
                break;

            case GodPower.EnforcePeace:
                // Radiant white peace dove & emerald olive branch
                g.Disc(7.5f, 8.5f, 3.6f, 0xFFFFFFFF);
                g.Rect(4, 5, 5, 3, 0xE6F4FFFF);
                g.Rect(9, 4, 4, 3, 0xFFFFFFFF);
                g.Set(13, 5, 0xFFB838FF); // beak
                g.Line(4, 12, 12, 11, 0x4CD964FF);
                g.Set(6, 11, 0x7CF58EFF); g.Set(10, 10, 0x7CF58EFF);
                g.Outline(0x1B364FFF);
                break;

            case GodPower.InciteRebellion:
                // Burning rebel banner torn in crimson & gold
                g.Line(4, 2, 4, 14, 0xD9B37AFF);
                g.Rect(5, 3, 8, 6, 0xE83B3BFF);
                g.Rect(6, 4, 6, 4, 0xFF6B35FF);
                g.Set(12, 5, 0x26170DFF); // jagged tear
                g.Line(7, 4, 9, 7, 0xFFE65EFF); // lightning emblem
                g.Set(11, 2, 0xFFE65EFF); g.Set(13, 3, 0xFF8C26FF);
                g.Outline(Ink);
                break;

            case GodPower.RageCurse:
                // Furious glowing crimson skull/wrath mask
                g.Disc(8f, 7.5f, 4.8f, 0xD92B2BFF);
                g.Rect(5, 10, 6, 3, 0xB81D1DFF);
                g.Line(5, 6, 7, 7, 0xFFF266FF);
                g.Line(11, 6, 9, 7, 0xFFF266FF);
                g.Set(6, 11, 0xFFE6D4FF); g.Set(8, 11, 0xFFE6D4FF); g.Set(10, 11, 0xFFE6D4FF);
                g.Outline(0x2B0909FF);
                break;

            case GodPower.SpawnArmy:
                // Plumed knight helm + shield
                g.Rect(5, 5, 6, 7, 0xB4C0CEFF);
                g.Rect(6, 6, 4, 5, 0xDDE6F0FF);
                g.Rect(6, 8, 4, 1, 0x26170DFF); // visor slit
                g.Rect(6, 2, 4, 3, 0xE8483EFF); // red crest plume
                g.Rect(10, 8, 4, 5, 0xF0BA38FF); // gold shield
                g.Outline(Ink);
                break;

            case GodPower.SeedMechanical:
                // Glowing steel & amber cybernetic gear
                g.Disc(8f, 8f, 5.2f, 0x9AA6B8FF);
                g.Rect(7, 1, 2, 14, 0xB8C4D4FF);
                g.Rect(1, 7, 14, 2, 0xB8C4D4FF);
                g.Disc(8f, 8f, 3.2f, 0x3A4554FF);
                g.Disc(8f, 8f, 1.8f, 0xFF9C2BFF);
                g.Set(8, 8, 0xFFF49CFF);
                g.Outline(0x1B222EFF);
                break;

            case GodPower.SeedPsionic:
                // Levitating radiant violet psi-crystal
                g.Line(8, 2, 8, 13, 0xE6A8FFFF);
                g.Rect(6, 4, 4, 8, 0xB85CFFFF);
                g.Rect(5, 6, 6, 4, 0x9938F0FF);
                g.Rect(7, 5, 2, 6, 0xF8DBFFFF);
                g.Set(3, 4, 0xD982FFFF); g.Set(13, 11, 0xD982FFFF);
                g.Outline(0x220D3BFF);
                break;

            case GodPower.SeedGenetic:
                // Glowing emerald & magenta DNA double helix
                g.Line(4, 3, 11, 13, 0x4CE86BFF);
                g.Line(11, 3, 4, 13, 0xFF5CA8FF);
                g.Line(5, 5, 10, 5, 0xA8FFB8FF);
                g.Line(5, 10, 10, 10, 0xFFA8D6FF);
                g.Set(7, 8, 0xFFFFFFFF); g.Set(8, 8, 0xFFFFFFFF);
                g.Outline(0x132E1CFF);
                break;

            case GodPower.SeedDigital:
                // Neon cyan neural microchip
                g.Rect(4, 4, 8, 8, 0x1D3654FF);
                g.Rect(5, 5, 6, 6, 0x3CE0FFFF);
                g.Rect(6, 6, 4, 4, 0x0E1F38FF);
                g.Rect(7, 7, 2, 2, 0xF0FFFFFF);
                g.Line(6, 2, 6, 4, 0x5CE8FFFF); g.Line(10, 2, 10, 4, 0x5CE8FFFF);
                g.Line(6, 12, 6, 14, 0x5CE8FFFF); g.Line(10, 12, 10, 14, 0x5CE8FFFF);
                g.Line(2, 6, 4, 6, 0x5CE8FFFF); g.Line(12, 10, 14, 10, 0x5CE8FFFF);
                g.Outline(0x0B1526FF);
                break;

            case GodPower.SeedEcological:
                // Radiant emerald world-tree leaf emblem
                g.Disc(8f, 7f, 4.6f, 0x34C759FF);
                g.Disc(7.2f, 6.2f, 2.5f, 0x8CF576FF);
                g.Line(8, 4, 8, 14, 0xFFF2A6FF);
                g.Line(8, 8, 5, 6, 0xD4FFB8FF);
                g.Line(8, 9, 11, 7, 0xD4FFB8FF);
                g.Outline(0x13331CFF);
                break;
        }
    }

    private static void DrawSpaceCategory(Px g, int cat)
    {
        switch (cat)
        {
            case 0: DrawSpacePower(g, SpacePower.SpawnGasGiant); break;
            case 1: DrawSpacePower(g, SpacePower.SpawnSpaceFleet); break;
            case 2: DrawSpacePower(g, SpacePower.OrbitalStrike); break;
            default: DrawSpacePower(g, SpacePower.BuildDysonRing); break;
        }
    }

    private static void DrawSpacePower(Px g, SpacePower power)
    {
        const uint SInk = 0x101829FF;
        switch (power)
        {
            case SpacePower.SpawnStar:
                g.Disc(8f, 8f, 4.4f, 0xFFAA2BFF);
                g.Disc(7.5f, 7.5f, 2.8f, 0xFFF28AFF);
                g.Line(8, 1, 8, 14, 0xFFD952FF);
                g.Line(1, 8, 14, 8, 0xFFD952FF);
                g.Disc(8f, 8f, 3.1f, 0xFFF6B0FF);
                g.Outline(0x3B1D08FF);
                break;
            case SpacePower.SpawnRockyPlanet:
                g.Disc(8f, 8f, 5f, 0xC46F48FF);
                g.Disc(6.5f, 6.5f, 2.6f, 0xE6956BFF);
                g.Rect(9, 9, 3, 2, 0x8A472BFF);
                g.Outline(SInk);
                break;
            case SpacePower.SpawnGasGiant:
                g.Disc(8f, 8f, 4.3f, 0xE0A264FF);
                g.Rect(4, 6, 8, 1, 0xF5D2A4FF);
                g.Rect(4, 9, 8, 1, 0xB87240FF);
                g.Line(1, 11, 14, 5, 0xFFE6A8FF);
                g.Line(2, 12, 15, 6, 0xD9A96CFF);
                g.Outline(SInk);
                break;
            case SpacePower.SpawnIceWorld:
                g.Disc(8f, 8f, 5f, 0x7AE4FFFF);
                g.Disc(6.6f, 6.4f, 2.8f, 0xD4FAFFFF);
                g.Line(5, 10, 11, 7, 0x4BB6E6FF);
                g.Outline(SInk);
                break;
            case SpacePower.SpawnBlackHole:
                g.Line(1, 10, 14, 6, 0xB85CFFFF);
                g.Line(2, 9, 13, 7, 0xFF8C2BFF);
                g.Disc(8f, 8f, 3.6f, 0xFF7B26FF);
                g.Disc(8f, 8f, 2.6f, 0x0A0812FF);
                g.Set(3, 8, 0xFFF29CFF); g.Set(12, 7, 0xFFF29CFF);
                g.Outline(0x280E3BFF);
                break;
            case SpacePower.SpawnAsteroidBelt:
                g.Disc(5f, 5f, 2.1f, 0x9CA4B2FF);
                g.Disc(11f, 6f, 1.7f, 0xB8C0CEFF);
                g.Disc(8f, 11f, 2.3f, 0x808896FF);
                g.Set(4, 4, 0xDCE4F0FF); g.Set(7, 10, 0xB8C0CEFF);
                g.Outline(SInk);
                break;
            case SpacePower.SpawnSpaceStation:
                g.Disc(8f, 8f, 5.2f, 0xB8C6D9FF);
                g.Disc(8f, 8f, 3.1f, 0x00000000);
                g.Rect(7, 2, 2, 12, 0x90A0B8FF);
                g.Rect(2, 7, 12, 2, 0x90A0B8FF);
                g.Disc(8f, 8f, 1.8f, 0x5CE8FFFF);
                g.Outline(SInk);
                break;
            case SpacePower.SpawnSpaceFleet:
                g.Line(8, 2, 8, 13, 0xDCE6F5FF);
                g.Rect(6, 5, 4, 6, 0x9EB2CCFF);
                g.Line(3, 10, 8, 5, 0xC6D4E8FF);
                g.Line(13, 10, 8, 5, 0xC6D4E8FF);
                g.Rect(7, 12, 2, 2, 0x5CE8FFFF);
                g.Set(8, 7, 0xFF5E4DFF);
                g.Outline(SInk);
                break;
            case SpacePower.LaunchColonyArk:
                g.Rect(6, 3, 4, 8, 0xEFF5FFFF);
                g.Rect(7, 2, 2, 2, 0x7EF266FF);
                g.Rect(4, 8, 2, 3, 0x7EF266FF);
                g.Rect(10, 8, 2, 3, 0x7EF266FF);
                g.Rect(7, 11, 2, 3, 0xFF9C2BFF);
                g.Outline(SInk);
                break;
            case SpacePower.ThrowAsteroid:
                g.Line(2, 3, 9, 10, 0xFF7C26FF);
                g.Line(4, 2, 10, 8, 0xFFE66BFF);
                g.Disc(10.5f, 10.5f, 3.1f, 0x8F6A5AFF);
                g.Set(10, 10, 0xC99E8AFF);
                g.Outline(0x2E140AFF);
                break;
            case SpacePower.SolarFlare:
                g.Disc(5f, 11f, 4.2f, 0xFF9C26FF);
                g.Disc(4.5f, 11.5f, 2.5f, 0xFFF282FF);
                g.Line(7, 9, 13, 3, 0xFFE463FF);
                g.Line(8, 11, 14, 6, 0xFF6B24FF);
                g.Outline(0x361608FF);
                break;
            case SpacePower.OrbitalStrike:
                g.Rect(6, 1, 4, 9, 0x5CE8FFFF);
                g.Rect(7, 1, 2, 10, 0xF0FFFFFF);
                g.Disc(8f, 11.5f, 3.2f, 0xFF7B26FF);
                g.Disc(8f, 11.5f, 1.8f, 0xFFF49CFF);
                g.Outline(SInk);
                break;
            case SpacePower.TriggerSupernova:
                g.Disc(8f, 8f, 5.2f, 0x5CE8FFFF);
                g.Disc(8f, 8f, 3.6f, 0xFF7CE0FF);
                g.Line(2, 2, 14, 14, 0xFFF49CFF);
                g.Line(14, 2, 2, 14, 0xFFF49CFF);
                g.Disc(8f, 8f, 2.1f, 0xFFFFFFFF);
                g.Outline(0x1F0F38FF);
                break;
            case SpacePower.GravityPulse:
                g.Disc(8f, 8f, 5.6f, 0x6E82FFFF);
                g.Disc(8f, 8f, 4.1f, 0x1A244DFF);
                g.Disc(8f, 8f, 2.6f, 0x9EB4FFFF);
                g.Disc(8f, 8f, 1.2f, 0xFFFFFFFF);
                g.Outline(SInk);
                break;
            case SpacePower.BuildDysonRing:
                g.Disc(8f, 8f, 3.2f, 0xFFBA38FF);
                g.Line(1, 10, 14, 6, 0x5CE8FFFF);
                g.Line(2, 9, 13, 7, 0xFFE15CFF);
                g.Line(6, 2, 10, 14, 0xFFE15CFF);
                g.Disc(8f, 8f, 2.0f, 0xFFF4A8FF);
                g.Outline(SInk);
                break;
            case SpacePower.OrbitalSupply:
                g.Rect(5, 5, 6, 6, 0xFFE15CFF);
                g.Rect(6, 6, 4, 4, 0x5CE8FFFF);
                g.Line(8, 1, 8, 5, 0x86F7A8FF);
                g.Line(5, 3, 8, 5, 0x86F7A8FF);
                g.Line(11, 3, 8, 5, 0x86F7A8FF);
                g.Outline(SInk);
                break;
        }
    }
}
