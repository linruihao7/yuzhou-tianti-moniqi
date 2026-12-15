using System;
using System.Buffers.Binary;
using Godot;

namespace Cosmos.Client.Sandbox;

public enum SandboxSfx
{
    UiClick,
    UiPop,
    EarthBrush,
    WaterSplash,
    LavaSizzle,
    Lightning,
    MeteorLaunch,
    MeteorBoom,
    Volcano,
    Bless,
    TribeFounded,
    Plague,
    Spark,
    Quake,
    WarHorn,
    PeaceChime,
    RebellionDrum,
    AscensionFanfare,
    ShipBell,
    BattleClash,
    OrbitalLaser,
    SupernovaBoom,
    WarpLaunch,
    SpaceImpact,
    DysonChime
}

/// <summary>
/// Synthesizes tactile, punchy retro-modern sandbox game SFX completely in memory
/// with automatic rate-limiting so continuous brushing feels great without clipping.
/// </summary>
public sealed partial class SandboxAudio : Node
{
    private const int Rate = 22050;
    private const int VoiceCount = 6;
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[VoiceCount];
    private readonly AudioStreamWav[] _clips = new AudioStreamWav[Enum.GetValues<SandboxSfx>().Length];
    private readonly double[] _lastPlayed = new double[Enum.GetValues<SandboxSfx>().Length];
    private int _nextVoice;
    public bool Enabled { get; set; } = true;
    public float VolumeDb { get; set; } = -6f;

    public override void _Ready()
    {
        var uargs = OS.GetCmdlineUserArgs();
        bool demoMode = Array.IndexOf(uargs, "--sandbox-demo") >= 0;
        bool silentRun = !demoMode && (AudioServer.GetDriverName() == "Dummy" || uargs.Length > 0);
        Enabled = !silentRun;

        for (int i = 0; i < VoiceCount; i++)
        {
            _voices[i] = new AudioStreamPlayer();
            AddChild(_voices[i]);
        }
        var all = Enum.GetValues<SandboxSfx>();
        for (int i = 0; i < all.Length; i++)
            _clips[i] = BuildClip(all[i]);
    }

    public void Play(SandboxSfx sfx, float pitchJitter = 0.08f, double minInterval = 0.055)
    {
        if (!Enabled) return;
        double now = Time.GetTicksMsec() / 1000.0;
        int idx = (int)sfx;
        if (now - _lastPlayed[idx] < minInterval) return;
        _lastPlayed[idx] = now;

        var player = _voices[_nextVoice];
        _nextVoice = (_nextVoice + 1) % VoiceCount;
        player.Stream = _clips[idx];
        player.VolumeDb = VolumeDb;
        float jitter = pitchJitter > 0 ? (float)((GD.Randf() * 2.0 - 1.0) * pitchJitter) : 0f;
        player.PitchScale = Math.Clamp(1f + jitter, 0.7f, 1.45f);
        player.Play();
    }

    private static AudioStreamWav BuildClip(SandboxSfx sfx)
    {
        double dur = sfx switch
        {
            SandboxSfx.UiClick => 0.055,
            SandboxSfx.UiPop => 0.09,
            SandboxSfx.EarthBrush => 0.07,
            SandboxSfx.WaterSplash => 0.14,
            SandboxSfx.LavaSizzle => 0.22,
            SandboxSfx.Lightning => 0.36,
            SandboxSfx.MeteorLaunch => 0.42,
            SandboxSfx.MeteorBoom => 0.58,
            SandboxSfx.Volcano => 0.38,
            SandboxSfx.Bless => 0.42,
            SandboxSfx.TribeFounded => 0.52,
            SandboxSfx.Plague => 0.28,
            SandboxSfx.Spark => 0.36,
            SandboxSfx.WarHorn => 0.62,
            SandboxSfx.PeaceChime => 0.48,
            SandboxSfx.RebellionDrum => 0.45,
            SandboxSfx.AscensionFanfare => 0.68,
            SandboxSfx.ShipBell => 0.34,
            SandboxSfx.BattleClash => 0.14,
            SandboxSfx.OrbitalLaser => 0.42,
            SandboxSfx.SupernovaBoom => 0.75,
            SandboxSfx.WarpLaunch => 0.36,
            SandboxSfx.SpaceImpact => 0.48,
            SandboxSfx.DysonChime => 0.50,
            _ => 0.35
        };

        int n = Math.Max(64, (int)(dur * Rate));
        var buf = new double[n];
        uint rng = (uint)(0x9E3779B9u ^ ((int)sfx * 7919));
        double NextNoise()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return ((rng & 0xFFFF) / 32767.5) - 1.0;
        }

        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Rate;
            double u = (double)i / n;
            double env = Math.Min(1.0, t / 0.008) * Math.Pow(1.0 - u, 1.8);
            double sample = 0;

            switch (sfx)
            {
                case SandboxSfx.UiClick:
                    sample = 0.36 * env * Math.Sin(Math.Tau * (520 - 180 * u) * t);
                    break;
                case SandboxSfx.UiPop:
                    sample = 0.38 * env * Math.Sin(Math.Tau * (380 + 280 * u) * t);
                    break;
                case SandboxSfx.EarthBrush:
                    sample = env * (0.28 * Math.Sin(Math.Tau * (145 - 60 * u) * t) + 0.16 * NextNoise());
                    break;
                case SandboxSfx.WaterSplash:
                    sample = env * (0.18 * Math.Sin(Math.Tau * (320 + 220 * u) * t) + 0.24 * NextNoise());
                    break;
                case SandboxSfx.LavaSizzle:
                    sample = Math.Pow(1 - u, 1.2) * (0.24 * NextNoise() + 0.14 * Math.Sin(Math.Tau * (120 + 60 * Math.Sin(t * 24)) * t));
                    break;
                case SandboxSfx.Lightning:
                    sample = Math.Pow(1 - u, 1.1) * (0.55 * NextNoise() * (u < 0.18 ? 1.0 : 0.45) + 0.34 * Math.Sin(Math.Tau * (90 - 45 * u) * t));
                    break;
                case SandboxSfx.MeteorLaunch:
                    sample = env * (0.26 * Math.Sin(Math.Tau * (760 - 520 * u) * t) + 0.16 * NextNoise());
                    break;
                case SandboxSfx.MeteorBoom:
                    sample = Math.Pow(1 - u, 1.3) * (0.62 * Math.Sin(Math.Tau * (85 - 52 * u) * t) + 0.45 * NextNoise());
                    break;
                case SandboxSfx.Volcano:
                    sample = Math.Pow(1 - u, 1.3) * (0.42 * Math.Sin(Math.Tau * (72 + 25 * Math.Sin(t * 16)) * t) + 0.28 * NextNoise());
                    break;
                case SandboxSfx.Bless:
                    sample = env * (0.24 * Math.Sin(Math.Tau * 523.25 * t) + 0.20 * Math.Sin(Math.Tau * 659.25 * t) + 0.18 * Math.Sin(Math.Tau * 783.99 * t));
                    break;
                case SandboxSfx.TribeFounded:
                    double note = u < 0.33 ? 392.0 : u < 0.66 ? 493.88 : 587.33;
                    sample = env * (0.34 * Math.Sin(Math.Tau * note * t) + 0.12 * Math.Sin(Math.Tau * note * 2 * t));
                    break;
                case SandboxSfx.Plague:
                    sample = env * (0.28 * Math.Sin(Math.Tau * (220 + 70 * Math.Sin(t * 36)) * t) + 0.1 * NextNoise());
                    break;
                case SandboxSfx.Spark:
                    sample = env * (0.26 * Math.Sin(Math.Tau * (640 + 520 * u) * t) + 0.18 * Math.Sin(Math.Tau * (960 + 240 * u) * t));
                    break;
                case SandboxSfx.Quake:
                    sample = env * (0.48 * Math.Sin(Math.Tau * (110 - 65 * u) * t) + 0.18 * Math.Sin(Math.Tau * 220 * t));
                    break;
                case SandboxSfx.WarHorn:
                    sample = env * (0.36 * Math.Sin(Math.Tau * (196 - 18 * u) * t) + 0.20 * Math.Sin(Math.Tau * 293.66 * t) + 0.10 * Math.Sin(Math.Tau * 392 * t));
                    break;
                case SandboxSfx.PeaceChime:
                    sample = env * (0.24 * Math.Sin(Math.Tau * 587.33 * t) + 0.22 * Math.Sin(Math.Tau * 880 * t) + 0.16 * Math.Sin(Math.Tau * 1174.66 * t));
                    break;
                case SandboxSfx.RebellionDrum:
                    double beat = Math.Sin(Math.Tau * 3 * u) > 0 ? 1.0 : 0.35;
                    sample = env * beat * (0.44 * Math.Sin(Math.Tau * (135 - 55 * u) * t) + 0.24 * NextNoise());
                    break;
                case SandboxSfx.AscensionFanfare:
                    double chord = u < 0.35 ? 440 : u < 0.7 ? 554.37 : 659.25;
                    sample = env * (0.28 * Math.Sin(Math.Tau * chord * t) + 0.20 * Math.Sin(Math.Tau * chord * 1.5 * t) + 0.12 * Math.Sin(Math.Tau * chord * 2 * t));
                    break;
                case SandboxSfx.ShipBell:
                    sample = env * (0.28 * Math.Sin(Math.Tau * 784 * t) + 0.18 * Math.Sin(Math.Tau * 1568 * t));
                    break;
                case SandboxSfx.BattleClash:
                    sample = env * (0.26 * NextNoise() + 0.20 * Math.Sin(Math.Tau * (920 - 400 * u) * t));
                    break;
                case SandboxSfx.OrbitalLaser:
                    sample = Math.Pow(1 - u, 0.7) * (0.34 * Math.Sin(Math.Tau * (1120 - 680 * u) * t) + 0.22 * Math.Sin(Math.Tau * (220 + 60 * Math.Sin(t * 48)) * t) + 0.14 * NextNoise());
                    break;
                case SandboxSfx.SupernovaBoom:
                    sample = Math.Pow(1 - u, 1.1) * (0.58 * Math.Sin(Math.Tau * (95 - 62 * u) * t) + 0.44 * NextNoise() + 0.16 * Math.Sin(Math.Tau * (310 - 180 * u) * t));
                    break;
                case SandboxSfx.WarpLaunch:
                    sample = env * (0.30 * Math.Sin(Math.Tau * (240 + 780 * u * u) * t) + 0.16 * Math.Sin(Math.Tau * (480 + 520 * u) * t));
                    break;
                case SandboxSfx.SpaceImpact:
                    sample = Math.Pow(1 - u, 1.35) * (0.54 * Math.Sin(Math.Tau * (115 - 70 * u) * t) + 0.38 * NextNoise());
                    break;
                case SandboxSfx.DysonChime:
                    double dNote = u < 0.35 ? 523.25 : u < 0.7 ? 659.25 : 783.99;
                    sample = env * (0.26 * Math.Sin(Math.Tau * dNote * t) + 0.20 * Math.Sin(Math.Tau * dNote * 1.5 * t) + 0.14 * Math.Sin(Math.Tau * dNote * 2.0 * t));
                    break;
            }
            buf[i] = Math.Clamp(sample, -0.95, 0.95);
        }

        var pcm = new byte[n * 2];
        for (int i = 0; i < n; i++)
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2), (short)Math.Round(buf[i] * short.MaxValue));

        return new AudioStreamWav
        {
            MixRate = Rate,
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            Stereo = false,
            Data = pcm,
            LoopMode = AudioStreamWav.LoopModeEnum.Disabled
        };
    }
}
