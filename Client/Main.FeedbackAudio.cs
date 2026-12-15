using System;
using System.Buffers.Binary;
using System.Linq;
using Godot;

public partial class Main
{
    private enum Cue
    {
        Sky, Land, Orbit, Light, Aid, Pulse111, Pulse113, Pulse313, Seed, Inspire,
        Migration, Launch, Contact
    }

    // Original mono PCM. No files, network, game RNG or simulation time enter this score.
    private const int MixRate = 22050;
    private static AudioStreamWav Score(Cue cue)
    {
        bool loop = cue is Cue.Sky or Cue.Land;
        double[] samples = new double[loop ? MixRate * 8 : MixRate * 3];
        int used = 0;
        static double Sin(double cycles) => Math.Sin(cycles * Math.Tau);

        // A pitched partial with a soft attack, damped overtone and optional glissando.
        void Note(double start, double hz, double length, double gain, double glide = 0, double partial = 2)
        {
            int offset = (int)(start * MixRate), count = (int)(length * MixRate);
            used = Math.Max(used, offset + count);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / MixRate;
                double phase = t * (hz + glide * t / (2 * length));
                double env = Math.Min(1, t / .016) * Math.Pow(1 - (double)i / count, 2);
                samples[offset + i] += gain * env * (Sin(phase) + .22 * Sin(phase * partial));
            }
        }

        switch (cue)
        {
            case Cue.Sky:
            case Cue.Land:
                // Every partial completes an integer number of periods in eight seconds.
                // Both loops run in phase, so visiting the map does not restart the ambience.
                bool sky = cue == Cue.Sky;
                double root = sky ? 110 : 146.75;
                used = samples.Length;
                for (int i = 0; i < used; i++)
                {
                    double t = (double)i / MixRate;
                    double sweep = Sin(t / 8);
                    samples[i] = (.072 + .028 * sweep) * Sin(root * t)
                        + (.046 - .02 * sweep) * Sin(root * 1.5 * t)
                        + .026 * Sin(root * 2.5 * t + .18 * Sin(t / 4))
                        + .012 * Sin((sky ? 440 : 659.25) * t) * Sin(t / 2);
                }
                break;
            case Cue.Orbit:
                Note(0, 185, .52, .38, 265); Note(.16, 370, .38, .18, -92);
                break;
            case Cue.Light:
                Note(0, 587.33, .6, .26, 0, 2.01); Note(.11, 880, .55, .16); Note(.18, 1174.66, .47, .1);
                break;
            case Cue.Aid:
                for (int i = 0; i < 4; i++) Note(i * .077, 208 + 24 * i, .14, .32, -116, 3.2);
                break;
            case Cue.Pulse111:
            case Cue.Pulse113:
            case Cue.Pulse313:
                double start = 0;
                // The same lengths and rests as the map, including in static low-flash mode.
                foreach (int pulse in Atlas.Pulses((int)cue - (int)Cue.Pulse111))
                {
                    double length = pulse == 1 ? .32 : .73;
                    Note(start, 659.25, length, .24, 0, 1.5);
                    start += length + .29;
                }
                break;
            case Cue.Seed:
                Note(0, 294, .35, .28, 40, 1.5); Note(.14, 392, .54, .27, 65, 1.5);
                break;
            case Cue.Inspire:
                Note(0, 440, .46, .29); Note(.095, 554.37, .51, .24); Note(.19, 659.25, .72, .23);
                break;
            case Cue.Migration:
                Note(0, 329.63, .48, .38); Note(.24, 246.94, .62, .33);
                break;
            case Cue.Launch:
                Note(0, 147, .45, .29, 210); Note(.23, 440, .72, .26); Note(.36, 587.33, .61, .26);
                break;
            case Cue.Contact:
                Note(0, 880, .32, .26, 0, 1.5); Note(.21, 659.25, .27, .25);
                Note(.42, 988, .54, .21); Note(.42, 493.88, .54, .23);
                break;
        }

        var bytes = new byte[used * 2];
        for (int i = 0; i < used; i++)
        {
            short value = checked((short)Math.Round(samples[i] * short.MaxValue));
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(2 * i), value);
        }
        return new AudioStreamWav
        {
            MixRate = MixRate, Format = AudioStreamWav.FormatEnum.Format16Bits, Stereo = false,
            Data = bytes, LoopBegin = 0, LoopEnd = used,
            LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled
        };
    }

    private readonly AudioStreamPlayer _skyBed = new(), _landBed = new(), _effect = new(), _alert = new();
    private AudioStreamWav[] _sounds = [];
    private bool _landActive, _soundEnabled;
    private Tween? _crossFade;

    private void SetupFeedback()
    {
        _sounds = Enum.GetValues<Cue>().Select(Score).ToArray();
        foreach (var player in new[] { _skyBed, _landBed, _effect, _alert }) AddChild(player);
        _skyBed.Stream = _sounds[(int)Cue.Sky];
        _landBed.Stream = _sounds[(int)Cue.Land];
        // Verification commands are silent even if someone forgets the Dummy flag.
        _soundEnabled = AudioServer.GetDriverName() == "Dummy" || OS.GetCmdlineUserArgs().Length == 0;
        ApplyFeedbackSettings();
        // Window closure is asynchronous: the mixer must consume the stop commands before teardown.
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += RequestGameClose;
    }

    private bool _closing;
    private async void RequestGameClose()
    {
        if (_closing) return;
        _closing = true;
        GetWindow().GuiDisableInput = true;
        StopFeedback();
        await ToSignal(GetTree().CreateTimer(.25, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
        if (OS.GetCmdlineUserArgs().Contains("--check-close")) GD.Print("M8_CLOSE_OK  audio=stopped  window=closed");
        GetTree().Quit();
    }

    public override void _ExitTree() => StopFeedback();

    private void StopFeedback()
    {
        if (_sounds.Length == 0) return;
        _soundEnabled = false;
        if (_crossFade?.IsValid() == true) _crossFade.Kill();
        _crossFade = null;
        foreach (var player in new[] { _skyBed, _landBed, _effect, _alert })
        {
            if (!IsInstanceValid(player)) continue;
            player.Stop();
            player.Stream = null;
        }
        foreach (var sound in _sounds) sound.Dispose();
        _sounds = [];
    }

    private void ApplyFeedbackSettings()
    {
        _atlas.ReducedFlash = ReduceFlash;
        if (_sounds.Length == 0) return;
        _effect.VolumeLinear = EffectsVolume / 100f;
        _alert.VolumeLinear = AlertsVolume / 100f;
        if (EffectsVolume == 0) _effect.Stop();
        if (AlertsVolume == 0) _alert.Stop();
        UpdateAmbience(true);
    }

    private void UpdateAmbience(bool immediate = false)
    {
        bool land = _board == Board.Radio ? _skyTab : _surface;
        if (!immediate && _landActive == land) return;
        _landActive = land;
        if (_crossFade?.IsValid() == true) _crossFade.Kill();
        float gain = AmbienceVolume / 100f;
        if (gain == 0 || !_soundEnabled)
        {
            _skyBed.Stop();
            _landBed.Stop();
            return;
        }
        if (immediate || !_skyBed.Playing || !_landBed.Playing)
        {
            _skyBed.VolumeLinear = land ? 0 : gain;
            _landBed.VolumeLinear = land ? gain : 0;
            if (!_skyBed.Playing) _skyBed.Play();
            if (!_landBed.Playing) _landBed.Play();
            return;
        }
        _crossFade = CreateTween().SetParallel();
        _crossFade.TweenProperty(_skyBed, "volume_linear", land ? 0 : gain, .65);
        _crossFade.TweenProperty(_landBed, "volume_linear", land ? gain : 0, .65);
    }

    private void PlayTone(AudioStreamPlayer player, Cue cue)
    {
        if (!_soundEnabled || player.VolumeLinear <= 0) return;
        player.Stream = _sounds[(int)cue];
        player.Play();
    }
}
