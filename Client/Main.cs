using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

/// <summary>Presentation state only. Every edit goes through a validated core preview.</summary>
public partial class Main : Control
{
    private World _world = new();
    private readonly Atlas _atlas = new();
    private readonly HSlider _slider = new();
    private readonly Dictionary<string, ConsoleKeypad> _keys = new();
    private readonly int[] _region = new int[4];
    private int _body = 2, _speed;
    private bool _surface = true, _resources, _restart, _wasPaused;
    private double _fraction;
    private Preview? _preview;
    private long _returnTrace;
    private string? _cancelEntry;
    private string _notice = "";
    private double _remaining;
    private bool _testing;
    private static readonly long[] Rates = { World.DaySeconds, World.YearSeconds, 10 * World.YearSeconds };
    private int Planet => _body is >= 1 and <= 3 ? _body : 2;
    private int Area => _region[Planet];
    private bool Editing => _preview != null;
    private bool IsPlanet => _body is >= 1 and <= 3;
    private bool Locked => Editing || _restart || _board != Board.None;
    private float End => Size.Y - 78;
    private float Inspector => Size.X - 318;
    private const float Left = 198, Top = 70;

    private Task? _primeRules;
    // Warm up Core while the opening scene is loading. There is no Godot
    // object, player world, persistent state or game RNG shared with this job.
    private static void PrimeCivilizations()
    {
        var sample=new World(7,CivSettings.Partnership.Extend());
        _=sample.Forecast();
        sample.Step(World.YearSeconds);
        _=sample.Digest();
        var contacts=new World(8,CivSettings.Constellation);
        contacts.Step(3*World.YearSeconds);
    }
    public override void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        // Let the same terrain job overlap font, shader and audio setup.
        var args = OS.GetCmdlineUserArgs();
        if(!args.Contains("--check-close") && (!args.Contains("--frames") || args.Contains("--vista")))
        {
            VistaLand.PrimeFirstLanding();
            if(DisplayServer.GetName()!="headless" && !args.Contains("--verify"))
                _primeRules=Task.Run(PrimeCivilizations);
        }
        GetWindow().MinSize = new Vector2I(960, 540);
        var font = new SystemFont { FontNames = ["Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans SC", "SimHei"] };
        font.Fallbacks.Add(GD.Load<FontFile>("res://NotoSansSC-VF.ttf"));
        Theme = new Theme { DefaultFont = font, DefaultFontSize = 15 };
        AddChild(_atlas);
        _atlas.BodyPicked += Pick;
        _atlas.RelayPicked += SelectStation;
        _atlas.RegionPicked += ChooseRegion;
        _atlas.EventPicked += FocusDecision;
        _atlas.FollowingChanged += _ => Refresh();

        AddChild(_slider);
        _slider.Step = .01;
        _slider.FocusMode = FocusModeEnum.None;
        _slider.MouseDefaultCursorShape = CursorShape.PointingHand;
        _slider.AddThemeStyleboxOverride("slider", Track(new Color("29445b")));
        _slider.AddThemeStyleboxOverride("grabber_area", Track(Aqua));
        _slider.AddThemeStyleboxOverride("grabber_area_highlight", Track(Aqua));
        _slider.ValueChanged += UpdatePreview;
        MakeKeys();
        SetupArchive();
        SetupAccess();
        SetupScreen();
        SetupFeedback();
        Resized += Refresh;
        Refresh();
        GD.Print($"COSMOS_READY {World.BuildVersion}   opening={Chapter.Rules(World.ReleaseChapter)}   resources={World.EcologyRules}   legacy={World.RuleVersion}   seed={_world.Seed}   display={DisplayServer.GetName()}");
        if (!args.Contains("--verify") && !args.Contains("--frames")) StartVista();
        if (args.Contains("--check-close") && AudioServer.GetDriverName() == "Dummy" && DisplayServer.GetName() == "headless")
        {
            // Exercise the same close signal and mixer teardown used by the native window.
            GetTree().CreateTimer(.6).Timeout += () => GetWindow().EmitSignal(Window.SignalName.CloseRequested);
        }
        else if (args.Contains("--verify") || args.Contains("--frames"))
        {
            _testing = true;
            Verify(args);
        }
        else if (args.Contains("--audit-display") && _playerWindow && AudioServer.GetDriverName() == "Dummy")
            CheckDisplayStartup();
    }

    private static StyleBoxFlat Track(Color color) => new()
    {
        BgColor = color, ContentMarginTop = 3, ContentMarginBottom = 3,
        CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
        CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
    };

    public override void _Process(double delta)
    {
        if(_primeRules is {IsCompleted:true} job)
        {
            _primeRules=null;
            if(job.IsFaulted)GD.PushError("规则预热失败  "+job.Exception?.GetBaseException().Message);
        }
        if (_testing || _closing) return;
        if(_helio!=null){FollowScreen(delta);return;}
        FollowScreen(delta);
        if (InVista) { AdvanceVista(Math.Min(delta, .25)); return; }
        if (_remaining > 0 && (_remaining -= delta) <= 0) { _notice = ""; ClearToolMark(); QueueRedraw(); }
        if (_board == Board.Archive && _shelf == Shelf.Replay && _playing) AdvanceReplay(delta);
        if (_world.Paused || Locked) return;
        Tick(Math.Min(delta, .5));
    }

    private void Tick(double delta)
    {
        _fraction += (_world.Geological ? GeoRates[_speed] : Rates[_speed]) * delta;
        long elapsed = (long)_fraction;
        if (elapsed == 0) return;
        _fraction -= elapsed;
        bool before = _world.Geological;
        _world.Advance(SafeDuration(elapsed));
        if (before && !_world.Geological) DiscoverCity();
        else if (!before && _world.Geological) LastCityLost();
        Refresh();
    }

    private long SafeDuration(long seconds)
    {
        long remaining = (long)int.MaxValue * World.YearSeconds - 1 - _world.Seconds;
        if (remaining == 0) { _world.Paused = true; Note("模拟已达时间上限"); }
        return Math.Min(remaining, seconds);
    }

    private void SetRun(int speed)
    {
        if (Locked) return;
        if (speed < 0) _world.Paused = !_world.Paused;
        else { _speed = speed; _world.Paused = false; }
        if (!_world.Paused) LiveYear();
        Refresh();
    }

    private void Step(long duration)
    {
        if (Locked) return;
        _world.Paused = true;
        bool before = _world.Geological;
        _world.Step(SafeDuration(duration));
        if (before && !_world.Geological) DiscoverCity();
        else if (!before && _world.Geological) LastCityLost();
        LiveYear();
        if (Council && duration == World.YearSeconds) _yearView = _world.Year - 1;
        Refresh();
    }

    private void Pick(int body)
    {
        if (Locked) return;
        _returnEntry = null;
        _stationSelected = false;
        _body = body;
        if (body != 2) _people = false;
        if (MultiWorld && IsPlanet)
        {
            _focus = _world.Settlements.FirstOrDefault(s => s.PlanetId == body)?.CivId ?? _focus;
            if (_surface) _lifeView = true;
        }
        if (!IsPlanet) _surface = false;
        Refresh();
    }

    private void ChooseRegion(int id)
    {
        if (_restart || LocalEdit) return;
        _returnEntry = null;
        _region[Planet] = id;
        _trace = 0;
        if (LifeView && Residents.FirstOrDefault() is {} site) _focus = site.CivId;
        if (Council)
        {
            var present = Shown.Rows.Where(r => r.RegionId == id).ToArray();
            if (present.Length != 0 && !present.Any(r => r.CivId == _focus)) _focus = present[0].CivId;
        }
        Refresh();
    }

    private void View(bool surface)
    {
        if (_restart || LocalEdit) return;
        if (surface && !IsPlanet) _body = 2;
        _surface = surface;
        _lifeView = surface && _world.Settings.Interstellar;
        _people = false;
        Refresh();
    }

    private void Begin(bool light)
    {
        if (Locked || (!light && !IsPlanet)) return;
        _notice = "";
        FreezeForEdit();
        _slider.Step = .01;
        _slider.MinValue = light ? .60 : .45;
        _slider.MaxValue = light ? 1.40 : 2.00;
        double current = light ? _world.Luminosity : _world.Bodies[_body].Radius;
        _preview = light ? _world.PreviewLight(current) : _world.PreviewOrbit(_body, current);
        _slider.SetValueNoSignal(current);
        Refresh();
    }

    private void FreezeForEdit()
    {
        _returnYear = _yearView;
        _returnTrace = _trace;
        _cancelEntry = _returnEntry;
        _wasPaused = _world.Paused;
        _world.Paused = true;
        LiveYear();
    }

    private void UpdatePreview(double requested)
    {
        if (_preview == null) return;
        if (_preview.IsSignal || _preview.IsSeed || _preview.IsInspire) return;
        if (_preview.IsAid)
        {
            _preview = _world.PreviewAid(_preview.CivId, _preview.RegionId, (int)requested);
            Refresh();
            return;
        }
        double v = Math.Round(requested, 2);
        _preview = _preview.IsLight ? _world.PreviewLight(v) : _world.PreviewOrbit(_preview.TargetId, v);
        Refresh();
    }

    private void ApplyEdit(bool accept, bool skipSnapshot = false)
    {
        if (_preview == null) return;
        var command = _preview;
        if (accept && _world.CanConfirm(command) && !skipSnapshot && !SnapshotBefore(command)) return;
        if (accept && !_world.Confirm(command))
        {
            if (command.IsRoad || command.IsSeed || command.IsInspire || command.Kind=="Influence")
            {
                Note("条件有变，请重新预览");
                accept = false;
            }
            else if (command.IsAid && !Residents.Any(s => s.CivId == command.CivId))
            {
                Note("该聚落已迁出，请重新选区");
                accept = false;
            }
            else
            {
                _preview = command.Kind switch
                {
                    "Aid" => _world.PreviewAid(command.CivId, command.RegionId, command.Amount),
                    "Signal" => _world.PreviewSignal(command.TargetId, command.RegionId, command.Pattern),
                    "Light" => _world.PreviewLight(command.Requested),
                    _ => _world.PreviewOrbit(command.TargetId, command.Requested)
                };
                Note("条件有变，预览已重算，请重新确认");
                Refresh();
                return;
            }
        }
        _preview = null;
        if (!accept)
        {
            _yearView = _returnYear;
            _trace = _returnTrace;
            _returnEntry = _cancelEntry;
        }
        _world.Paused = _wasPaused;
        if (accept)
        {
            _returnEntry = null;
            if (command.IsSeed || command.IsInspire)
            {
                _lifeView = _surface = true;
                _people = false;
                _body = command.TargetId;
                if (command.RegionId >= 0) _region[Planet] = command.RegionId;
                if (command.CivId >= 0) _focus = command.CivId;
            }
            Note(command.Kind=="Influence"?World.InfluenceText(command):command.IsRoad ? command.Value>0 ? "道路已封闭" : "道路恢复通行" : command.IsSeed ? "已播种 · 微生物出现" : command.IsInspire ? $"已启迪 · +{command.Amount} 研究" : command.IsAid ? $"已入库 {command.Amount} 粮" :
                command.IsSignal ? command.WitnessCount > 0 ? "光序已送达" : "这里已经没有目击者" :
                $"{ToolName(command.Kind)}  {command.OldValue:0.00} → {command.Value:0.00}");
        }
        Refresh();
        if (accept) PlayFeedback(command);
    }

    private void Note(string text)
    {
        _notice = text;
        _remaining = 3;
        QueueRedraw();
    }

    private void Restart(bool accept)
    {
        if (!_restart)
        {
            if (Editing) return;
            _wasPaused = _world.Paused;
            _world.Paused = true;
            _restart = true;
        }
        else
        {
            _restart = false;
            if (accept)
            {
                if (_world.Settings.Interstellar) StartTide(_world.Seed, _world.Settings);
                else if (_world.Primordial) StartOrigin(true, _world.Seed);
                else BeginWinter(_opening);
                Note(_world.Primordial ? "已回到原初星海" : "已回到第 1 年");
            }
            else _world.Paused = _wasPaused;
        }
        Refresh();
    }

    public override void _UnhandledKeyInput(InputEvent evt)
    {
        if (evt is not InputEventKey { Pressed: true, Echo: false } key) return;
        if(_helio!=null)
        {
            if(key.Keycode is Key.Escape or Key.F6)CloseHelio();
            else if(key.Keycode==Key.F11)SwitchScreen();
            GetViewport().SetInputAsHandled();return;
        }
        if(key.Keycode==Key.F6&&InVista&&PathOpening){OpenHelio();GetViewport().SetInputAsHandled();return;}
        if(key.Keycode==Key.F11){SwitchScreen();GetViewport().SetInputAsHandled();return;}
        if (InVista)
        {
            VistaKey(key);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode == Key.F2 && !Locked && _stage != null) { ReturnToVista(); GetViewport().SetInputAsHandled(); return; }
        if (key.Keycode == Key.F1 && (_board == Board.Access || !Locked))
        {
            if (_board == Board.Access) CloseBoard();
            else OpenAccess();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_board != Board.None)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_board == Board.SnapshotError) ResolveSnapshotError(false);
                else if (_board == Board.Archive && _pendingAction != "") { ClearPending(); Refresh(); }
                else BackOrClose();
            }
            else if (_board == Board.Access) AdjustAccess(key.Keycode);
            else if (_board == Board.Radio && key.CtrlPressed && key.Keycode == Key.S) SaveRadio();
            else if (_board == Board.Archive && _shelf == Shelf.Replay && _steps.Count > 0)
            {
                if (key.Keycode == Key.Space) PlayToggle();
                else if (key.Keycode == Key.Left) GoReplay(_cursor - 1);
                else if (key.Keycode == Key.Right) GoReplay(_cursor + 1);
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        switch (key.Keycode)
        {
            case Key.Escape:
                if (Editing) ApplyEdit(false);
                else if (_restart) Restart(false);
                else if (_trace != 0) { _trace = 0; Refresh(); }
                else if (_stationSelected) { _stationSelected = false; Refresh(); }
                else if (Council) View(true);
                else if (_surface) View(false);
                else _atlas.ResetView();
                break;
            case Key.Space: SetRun(-1); break;
            case Key.S when key.CtrlPressed: EnterArchive(Shelf.Saves); break;
            case Key.J: OpenJump(); break;
            case Key.Key1: SetRun(0); break;
            case Key.Key2: SetRun(1); break;
            case Key.Key3: SetRun(2); break;
            case Key.F when !_surface && !_restart: _atlas.SetFollowing(!_atlas.Following); break;
            case Key.Left when Editing: Nudge(-1); break;
            case Key.Right when Editing: Nudge(1); break;
            case Key.Enter when Editing && !_keys["apply"].Disabled: ApplyEdit(true); break;
            case Key.Tab: View(!_surface); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private void Refresh()
    {
        if (_keys.Count == 0) return;
        if (_stage != null)
        {
            _stage.Visible = InVista;
            if (InVista)
            {
                SyncVista();
                return;
            }
        }
        if (_surface || !IsPlanet || !_world.Station(Planet).Visible) _stationSelected = false;
        _atlas.SelectedRelay = _stationSelected ? Planet : -1;
        _atlas.Position = new Vector2(Left, Top + 48);
        _atlas.Size = new Vector2(Inspector - Left, End - Top - 48);
        _atlas.Visible = _board == Board.None;
        _atlas.Refresh(_world, _body, _surface, Area, _resources, _preview,
            Council, Council ? Shown : null, _yearView > 0, _focus, LifeView || _preview is { IsSeed: true } or { IsInspire: true });
        LayoutKeys();
        SyncFeedback();
        QueueRedraw();
    }
}
