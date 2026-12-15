using Godot;
using System;

// One input plane above the moving camera. Its coordinates always match the game viewport.
public partial class VistaHud : Control
{
    public Action? Paint;
    public Action<InputEvent>? InputAt;

    public override void _Draw() => Paint?.Invoke();
    public override void _GuiInput(InputEvent e)
    {
        InputAt?.Invoke(e);
        AcceptEvent();
    }
}
