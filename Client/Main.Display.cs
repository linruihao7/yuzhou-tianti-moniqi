using System;
using Godot;

public partial class Main
{
    // 0 uses the current screen. With VSync the actual swap cadence, including
    // fractional modes such as 119.88 Hz, is a better clock than an integer cap.
    private static readonly int[] FrameCaps=[0,60,90,120,144,160,165,180,240,360];
    private bool _screenPage,_playerWindow;
    private int _screenLine;
    private float _hertz=-1;
    private double _pollDisplay;
    private Vector2I _restoreSize,_restorePosition;

    private void SetupScreen()
    {
        var flags=OS.GetCmdlineUserArgs();
        _playerWindow=DisplayServer.GetName()!="headless" && Array.IndexOf(flags,"--frames")<0 &&
            Array.IndexOf(flags,"--verify")<0 && Array.IndexOf(flags,"--check-close")<0;
        if(DisplayServer.GetName()!="headless")_hertz=DisplayServer.ScreenGetRefreshRate(GetWindow().CurrentScreen);
        if(!_playerWindow)return;
        var window=GetWindow();
        // Scale the ordinary first window on dense desktops. Honour a specific
        // launch size and leave resizing or moving an existing window alone.
        if(window.Mode==Window.ModeEnum.Windowed && window.Size==new Vector2I(1280,720) &&
            Array.IndexOf(OS.GetCmdlineArgs(),"--resolution")<0)
        {
            var area=DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
            var opening=OpeningWindow(area.Size);
            if(opening!=window.Size)
            {
                window.Size=opening;
                window.Position=area.GetCenter()-opening/2;
            }
        }
        ApplyScreen();
    }

    private static Vector2I OpeningWindow(Vector2I usable)
    {
        if(usable.X>=3200 && usable.Y>=1728)return new(2560,1440);
        if(usable.X>=2304 && usable.Y>=1280)return new(1920,1080);
        return new(1280,720);
    }

    private void FollowScreen(double dt)
    {
        if(!_playerWindow || (_pollDisplay-=dt)>0)return;
        _pollDisplay=1;
        var rate=DisplayServer.ScreenGetRefreshRate(GetWindow().CurrentScreen);
        if(Math.Abs(_hertz-rate)>.03f)
        {
            _hertz=rate;
            ApplyTiming();
        }
        if(_board==Board.Access && _screenPage)QueueRedraw();
    }
    private static int FrameCeiling(int cap,bool sync,float hertz)
        =>cap>0?cap:sync?0:hertz>=24?Math.Clamp((int)MathF.Round(hertz),24,1000):144;

    private void ApplyTiming()
    {
        var desired=_access.VSync?DisplayServer.VSyncMode.Enabled:DisplayServer.VSyncMode.Disabled;
        if(DisplayServer.WindowGetVsyncMode()!=desired)DisplayServer.WindowSetVsyncMode(desired);
        Engine.MaxFps=FrameCeiling(_access.FrameLimit,_access.VSync,_hertz);
    }
    private void ApplyScreen()
    {
        if(!_playerWindow)return;
        var window=GetWindow();
        bool full=window.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;
        if(full!=_access.FullWindow)
        {
            if(!full)
            {
                _restoreSize=window.Size;_restorePosition=window.Position;
                window.Mode=Window.ModeEnum.Fullscreen;
            }
            else
            {
                window.Mode=Window.ModeEnum.Windowed;
                var usable=DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
                var size=_restoreSize.X>=960?_restoreSize:new Vector2I(1280,720);
                var origin=_restoreSize.X>=960?_restorePosition:usable.GetCenter()-size/2;
                var rect=new Rect2I(origin,size);
                if(!usable.Encloses(rect))
                {
                    size=new(Math.Min(size.X,Math.Max(960,usable.Size.X-48)),Math.Min(size.Y,Math.Max(540,usable.Size.Y-88)));
                    origin=usable.GetCenter()-size/2;
                }
                window.Size=size;
                window.Position=origin;
            }
        }
        ApplyTiming();
        _pollDisplay=0;
    }
    private void SwitchScreen()=>SetAccess(_access with{FullWindow=!_access.FullWindow});

    private void AddScreenButtons(Action<string,Action,string> add)
    {
        add("screenPage",()=>{_screenPage=!_screenPage;_screenLine=0;Refresh();},"画面与帧率、窗口、垂直同步");
        add("screenWin",()=>SetAccess(_access with{FullWindow=false}),"回到可调整大小的窗口");
        add("screenFull",()=>SetAccess(_access with{FullWindow=true}),"按显示器当前分辨率铺满，不切换系统显示模式");
        add("screenSync",()=>SetAccess(_access with{VSync=true}),"垂直同步，减少撕裂");
        add("screenFree",()=>SetAccess(_access with{VSync=false}),"允许立即提交画面");
        foreach(int limit in FrameCaps)
            add("screenHz"+limit,()=>SetAccess(_access with{FrameLimit=limit}),limit>0?$"每秒最多绘制 {limit} 帧":"跟随当前显示器");
        add("screenReset",()=>SetAccess(_access with{FullWindow=false,FrameLimit=0,VSync=true}),"恢复窗口模式、跟随屏幕、垂直同步");
    }

    private void AdjustScreen(Key key)
    {
        if(key is Key.Up or Key.Down){_screenLine=(_screenLine+(key==Key.Up?2:1))%3;QueueRedraw();return;}
        if(key is not (Key.Left or Key.Right or Key.Enter))return;
        bool on=key==Key.Right;
        if(_screenLine==0){if(key==Key.Enter)SwitchScreen();else SetAccess(_access with{FullWindow=on});}
        else if(_screenLine==2)SetAccess(_access with{VSync=key==Key.Enter?!_access.VSync:on});
        else
        {
            int i=Array.IndexOf(FrameCaps,_access.FrameLimit);
            SetAccess(_access with{FrameLimit=FrameCaps[(i+FrameCaps.Length+(key==Key.Left?-1:1))%FrameCaps.Length]});
        }
    }

    private void ScreenKeys(float x,float y)
    {
        KeyAt("screenWin","窗口",x+278,y+198,176,48,_access.FullWindow?3:2);
        KeyAt("screenFull","无边框全屏",x+465,y+198,197,48,_access.FullWindow?2:3);
        float a=x+31;
        foreach(int cap in FrameCaps)
        {
            float width=cap==0?165:89;
            KeyAt("screenHz"+cap,cap==0?"跟随屏幕":cap.ToString(),a,y+351,width,46,cap==_access.FrameLimit?2:3);
            a+=width+11;
        }
        KeyAt("screenFree","关闭",x+278,y+461,176,48,_access.VSync?3:2);
        KeyAt("screenSync","开启",x+465,y+461,197,48,_access.VSync?2:3);
        KeyAt("screenReset","恢复画面默认值",x+896,y+566,206,43,3);
    }

    private void DrawScreen(float x,float y)
    {
        var size=GetWindow().Size;
        string rate=_hertz>=24?$"{_hertz:0.##} Hz":"系统未报告刷新率";
        Words("画面与帧率",x+21,y+54,26,White);
        Words(_accessWarning.Length>0?_accessWarning:"已暂停。画面设置不会改变世界时间。",x+254,y+55,15,_accessWarning.Length>0?Gold:Faint);
        DrawRect(new(x,y+102,1140,531),Panel);
        DrawRect(new(x,y+(_screenLine switch{0=>197,1=>351,_=>461}),4,46),Gold);
        Words($"游戏画面    {size.X} × {size.Y}       屏幕    {rate}",x+33,y+142,20,Aqua);
        Words(_testing?"画面测试中":$"当前约 {Engine.GetFramesPerSecond():0} 帧 / 秒",x+837,y+141,17,White);
        Rule(x+30,y+174,x+1102);
        Words("显示模式",x+32,y+222,19,White);
        Words("F11   切换全屏或窗口",x+707,y+222,16,Faint);
        Words("帧率上限",x+32,y+306,19,White);
        Words("每秒帧数取决于画面复杂度、硬件和显示器。",x+277,y+306,16,Faint);
        Words("垂直同步",x+32,y+485,19,White);
        Words(_access.VSync?"跟随屏幕刷新，减少画面撕裂。":"关闭后可能出现画面撕裂。",x+707,y+485,16,Faint);
        Rule(x+30,y+545,x+1102);
        Words("↑ ↓ 选择    ← → 调节    画面选项仅保存在这台电脑上。",x+33,y+587,15,Faint);
        Words("全屏采用显示器当前分辨率。文字大小可以在「操作与声音」里调整。",x,y+669,15,White);
    }
}
