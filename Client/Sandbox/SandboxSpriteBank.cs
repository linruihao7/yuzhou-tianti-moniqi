using System;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Runtime sprite bank for the approved 74-sprite WorldBox-grade 2D pixel art suite
/// (`res://Art/Sandbox2D/`). Loaded once via Godot ResourceLoader so all 74 PNGs pack
/// cleanly into exported Windows `.pck` builds and draw with nearest-neighbor crispness.
/// </summary>
public sealed class SandboxSpriteBank
{
    public enum BuildingSpriteKind : byte
    {
        Hall = 0,
        House = 1,
        Barracks = 2,
        Harbor = 3,
        Monolith = 4,
        Launchpad = 5
    }

    public enum UnitSpriteKind : byte
    {
        Civilian = 0,
        Settler = 1,
        Warrior = 2,
        Mech = 3,
        Psion = 4,
        BioBeast = 5,
        Drone = 6,
        Guardian = 7,
        Deer = 8,
        Wolf = 9
    }

    public enum NatureSpriteKind : byte
    {
        TreeOak = 0,
        TreePine = 1,
        TreePalm = 2,
        TreeSnow = 3,
        TreeEco = 4,
        OreStone = 5,
        OreIron = 6,
        OreGold = 7,
        OreCrystal = 8,
        Volcano = 9,
        Ruins = 10,
        Farmland = 11
    }

    private const string RootRes = "res://Art/Sandbox2D/";

    private static readonly string[] PathPrefixes =
    [
        "conventional",
        "mechanical",
        "psionic",
        "genetic",
        "digital",
        "ecological"
    ];

    private static readonly string[] BuildingSuffixes =
    [
        "hall",
        "house",
        "barracks",
        "harbor",
        "monolith",
        "launchpad"
    ];

    private static readonly string[] UnitNames =
    [
        "civilian",
        "settler",
        "warrior",
        "mech",
        "psion",
        "biobeast",
        "drone",
        "guardian",
        "deer",
        "wolf"
    ];

    private static readonly string[] NatureNames =
    [
        "tree_oak",
        "tree_pine",
        "tree_palm",
        "tree_snow",
        "tree_eco",
        "ore_stone",
        "ore_iron",
        "ore_gold",
        "ore_crystal",
        "volcano",
        "ruins",
        "farmland"
    ];

    private readonly Texture2D?[,] _buildings = new Texture2D?[6, 6];
    private readonly Texture2D?[] _ships = new Texture2D?[6];
    private readonly Texture2D?[,] _units = new Texture2D?[10, 2];
    private readonly Texture2D?[] _nature = new Texture2D?[12];

    public int LoadedCount { get; private set; }
    public const int ExpectedCount = 74;
    public bool Ready => LoadedCount > 0;

    public static SandboxSpriteBank Instance { get; } = new();

    private bool _initialized;

    public void EnsureLoaded()
    {
        if (_initialized) return;
        _initialized = true;

        int loaded = 0;

        for (int p = 0; p < 6; p++)
        {
            for (int b = 0; b < 6; b++)
            {
                var tex = LoadTex($"buildings/{PathPrefixes[p]}_{BuildingSuffixes[b]}.png");
                _buildings[p, b] = tex;
                if (tex != null) loaded++;
            }

            var ship = LoadTex($"ships/ship_{PathPrefixes[p]}.png");
            _ships[p] = ship;
            if (ship != null) loaded++;
        }

        for (int u = 0; u < 10; u++)
        {
            for (int f = 0; f < 2; f++)
            {
                var tex = LoadTex($"units/{UnitNames[u]}_f{f}.png");
                _units[u, f] = tex;
                if (tex != null) loaded++;
            }
        }

        for (int n = 0; n < 12; n++)
        {
            var tex = LoadTex($"nature/{NatureNames[n]}.png");
            _nature[n] = tex;
            if (tex != null) loaded++;
        }

        LoadedCount = loaded;
        GD.Print($"SANDBOX_2D_SPRITES_LOADED {loaded}/{ExpectedCount}");
    }

    private static Texture2D? LoadTex(string relPath)
    {
        string resPath = RootRes + relPath;
        if (ResourceLoader.Exists(resPath))
        {
            var tex = ResourceLoader.Load<Texture2D>(resPath);
            if (tex != null) return tex;
        }

        // Fallback for direct unimported image loading if invoked before `--import`
        string abs = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(abs))
        {
            var img = Image.LoadFromFile(abs);
            if (img != null && !img.IsEmpty())
                return ImageTexture.CreateFromImage(img);
        }

        GD.PushWarning($"SandboxSpriteBank: missing sprite {resPath}");
        return null;
    }

    public Texture2D? Building(AscensionPath path, BuildingSpriteKind kind)
    {
        int p = (int)path;
        if ((uint)p >= 6u) p = 0;
        return _buildings[p, (int)kind];
    }

    public Texture2D? Ship(AscensionPath path)
    {
        int p = (int)path;
        if ((uint)p >= 6u) p = 0;
        return _ships[p];
    }

    public Texture2D? Unit(UnitSpriteKind kind, int frame) =>
        _units[(int)kind, frame & 1];

    public Texture2D? Nature(NatureSpriteKind kind) =>
        _nature[(int)kind];
}
