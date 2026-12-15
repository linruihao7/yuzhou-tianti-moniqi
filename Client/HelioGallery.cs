using Godot;
using System;

/// <summary>Isolated art exhibit. No world, inventory, energy account or save handle.</summary>
internal partial class HelioGallery : Control
{
    internal Action? Closed;
    internal int Stage { get; private set; } = -1;
    internal int Instances { get; private set; }
    internal int Batches => _sectors.Count;
    internal int Lod => _subject.Detail;
    internal string Stats => FormattableString.Invariant(
        $"stage={Stage} zoom={_zoom:F2} instances={Instances} gaps={_vacancies} batches={Batches} orbits={_orbits.Count} lod={Lod} far={_counts[0]} mid={_counts[1]} near={_counts[2]} native={_view.Size.X}x{_view.Size.Y}");

    private readonly SubViewport _view = new() {
        OwnWorld3D = true, TransparentBg = false, Msaa3D = Viewport.Msaa.Msaa2X,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Always
    };
    private readonly Camera3D _camera = new() {
        Fov = 41, KeepAspect = Camera3D.KeepAspectEnum.Height, Near = .06f, Far = 440, Current = true
    };
    private float _clock, _yaw, _tilt, _zoom = 1;
    private bool _drag, _paused, _exit, _dirty = true;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        AddChild(_view);
        _view.Size = GetWindow().Size;
        var screen = new TextureRect {
            Texture = _view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _view.AddChild(_assembly);
        Lighting();
        MakeHud();
        Resized += Layout;
        Select(4);
    }

    internal void Select(int stage, float zoom = 1)
    {
        stage = Math.Clamp(stage, 0, 5);
        if (Stage != stage)
        {
            Stage = stage;
            Arrange();
        }
        _yaw = _tilt = _clock = 0;
        _zoom = Math.Clamp(zoom, .5f, 5);
        _drag = false;
        PositionScene();
        Layout();
    }

    internal void Inspect(bool sunward)
    {
        _zoom = Stage == 0 ? 1 : 3;
        _tilt = 0;
        _yaw = sunward ? Mathf.Pi : 0;
        PositionScene();
        Layout();
    }

    private void PositionScene()
    {
        foreach (var orbit in _orbits)
        {
            var attitude = orbit.Plane * new Basis(Vector3.Up, _clock * orbit.Speed);
            orbit.Frame = new Transform3D(attitude, Vector3.Zero);
            orbit.Node.Transform = orbit.Frame;
        }
        Transform3D subject = _lead.Frame * _mount;
        // Zoom follows the outer, fully built service unit. Ease into its
        // moving reference frame before approaching its two working faces.
        float near = Stage == 0 ? 1 : Mathf.SmoothStep(1.48f, 3, _zoom);
        float whole = _extent * 3.86f / _zoom;
        float close = Stage == 5 ? 7.16f : 3.02f;
        if (Stage == 0) close /= MathF.Sqrt(_zoom);
        else close *= 3 / _zoom;
        float range = Mathf.Lerp(whole, close, near);
        var baseFrame = Basis.Identity.Slerp(subject.Basis, near).Orthonormalized();
        var aim = baseFrame * new Basis(Vector3.Up, _yaw + near * .54f)
            * new Basis(Vector3.Right, -_tilt - near * .23f);
        var pivot = subject.Origin * near;
        Vector3 eye = pivot + aim.Z * range - aim.Y * (.029f * range);
        if (eye.LengthSquared() < 9.1f * 9.1f) eye = eye.Normalized() * 9.1f;
        _camera.Transform = new Transform3D(aim, eye);
        _camera.Near = Math.Clamp(range * .0014f, .02f, .5f);
        _sky.Position = eye;
        _star.SetShaderParameter("age", _clock);
        _halo.SetShaderParameter("age", _clock);
        _halo.SetShaderParameter("eye", eye);
        _plasma.Visible = eye.LengthSquared() > 13.5f * 13.5f;
        Detail(eye);
        _dirty = false;
        if (_paused) _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    public override void _Process(double delta)
    {
        if (_exit || !IsVisibleInTree()) return;
        var size = GetWindow().Size;
        if (size.X > 1 && size.Y > 1 && _view.Size != size)
        {
            _view.Size = size;
            _dirty = true;
        }
        if (!_paused) _clock += (float)Math.Min(delta, .075);
        if (!_paused || _dirty) PositionScene();
    }

    private void PauseMotion()
    {
        _paused = !_paused;
        _view.RenderTargetUpdateMode = _paused ? SubViewport.UpdateMode.Once : SubViewport.UpdateMode.Always;
        Layout();
    }

    private void ChangeZoom(float factor)
    {
        _zoom = Math.Clamp(_zoom * factor, .5f, 5);
        _dirty = true;
        Layout();
    }

    private void ReturnToGame()
    {
        if (_exit) return;
        _exit = true;
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        Closed?.Invoke();
    }

    public override void _Input(InputEvent input)
    {
        if (_exit || !IsVisibleInTree() || input is not InputEventKey key) return;
        if (key.Keycode is Key.F6 or Key.F11) return;
        GetViewport().SetInputAsHandled();
        if (!key.Pressed || key.Echo) return;
        switch (key.Keycode)
        {
            case Key.Escape: ReturnToGame(); break;
            case Key.Space: PauseMotion(); break;
            case Key.Home: Select(Stage); break;
            case Key.H: _hud.Visible = !_hud.Visible; break;
            case Key.F: Inspect(true); break;
            case Key.B: Inspect(false); break;
            case Key.Key1: case Key.Key2: case Key.Key3:
            case Key.Key4: case Key.Key5: case Key.Key6:
                Select((int)(key.Keycode - Key.Key1)); break;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (_exit) return;
        AcceptEvent();
        if (input is InputEventMouseButton m)
        {
            if (m.ButtonIndex == MouseButton.Left) _drag = m.Pressed;
            if (!m.Pressed) return;
            if (m.ButtonIndex == MouseButton.WheelUp) ChangeZoom(1.135f);
            if (m.ButtonIndex == MouseButton.WheelDown) ChangeZoom(1/1.135f);
        }
        else if (input is InputEventMouseMotion move && _drag)
        {
            if ((move.ButtonMask & MouseButtonMask.Left) == 0) { _drag = false; return; }
            _yaw -= move.Relative.X * 4.8f / Math.Max(1, Size.Y);
            _tilt = Math.Clamp(_tilt + move.Relative.Y * 4.8f / Math.Max(1, Size.Y), -1.8f, 1.55f);
            _dirty = true;
        }
    }
}
