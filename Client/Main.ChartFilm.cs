using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Scripted inputs are delivered to this test viewport only. The same take can
    // run on the previous release for the side-by-side comparison.
    private async Task ChartFilm(string folder,bool proof)
    {
        const int frames=576;
        const int fps=24;
        void KeyStroke(Key key)
        {
            foreach(bool pressed in new[]{true,false})
                GetViewport().PushInput(new InputEventKey { Keycode=key,Pressed=pressed },true);
        }
        void Drag(int tick,int from,int to,Vector2 start,Vector2 delta)
        {
            if(tick<from || tick>to) return;
            Vector2 at=start+delta*Mathf.SmoothStep(from,to,tick);
            if(tick==from)
                GetViewport().PushInput(new InputEventMouseButton {Position=at,GlobalPosition=at,
                    ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left},true);
            else GetViewport().PushInput(new InputEventMouseMotion {Position=at,GlobalPosition=at,
                Relative=delta*(Mathf.SmoothStep(from,to,tick)-Mathf.SmoothStep(from,to,tick-1)),
                ButtonMask=MouseButtonMask.Left},true);
            if(tick==to)
                GetViewport().PushInput(new InputEventMouseButton {Position=at,GlobalPosition=at,
                    ButtonIndex=MouseButton.Left,Pressed=false},true);
        }
        Flow(10);
        VistaAct("system");
        Flow(60);
        for(int j=0;j<3;j++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        for(int i=0;i<frames;i++)
        {
            switch(i)
            {
                case 24: KeyStroke(Key.Space); break;
                case 178: KeyStroke(Key.H); break;
                case 293: KeyStroke(Key.H); break;
                case 316: KeyStroke(Key.Space); break;
                case 360: Check(!Landed && _world.Paused && _world.Seconds>0,"live star chart");
                    Click(_sky.Center(3)); break;
                case 424: Check(_body==3 && !Landed,"visit outer planet"); Click(Spot("system")); break;
                case 472: case 486:
                    GetViewport().PushInput(new InputEventMouseButton { Position=Size/2, GlobalPosition=Size/2,
                        ButtonIndex=MouseButton.WheelUp,Pressed=true },true);
                    break;
                case 527: KeyStroke(Key.Space); break;
                case 543: KeyStroke(Key.Home); break;
            }
            Drag(i,69,162,new(284,368),new(232,-53));
            Drag(i,193,286,new(824,360),new(-386,109));
            Drag(i,460,554,new(350,330),new(184,-58));
            AdvanceVista(1f/fps);
            bool shot=i is 0 or 62 or 160 or 219 or 280 or 351 or 391 or 416 or 445 or 570;
            if (proof && !shot && i is not (23 or 292 or 315 or 359 or 423 or 526)) continue;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var frame=GetViewport().GetTexture().GetImage();
            if (shot) {
                GD.Print($"SYSTEM_SHOT {i} clock={_world.Seconds} camera={_chartTilt} body={_body} sky={_zoomSky}");
                Check(frame.SavePng(Path.Combine(folder,$"key-{i:000}.png"))==Error.Ok,"system keyframe");
            }
            if(!proof) Check(frame.SaveJpg(Path.Combine(folder,$"chart-{i:000}.jpg"),.99f)==Error.Ok,"system frame");
            if(i==287 && OS.GetCmdlineUserArgs().Contains("--comparison")) {
                GD.Print("COMPARISON_OK 288"); return;
            }
        }
        Check(!Landed && _targetSky==0 && !_world.Paused,"return to running star chart");
        GD.Print("SYSTEM_FILM_OK  576 frames  24 fps  viewport only");
    }
}
