using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // A separate process launched on an isolated desktop with its own profile.
    // Exercise the ordinary player path, without --frames, --disable-vsync or
    // a command-line frame limit. Never write preferences from this check.
    private async void CheckDisplayStartup()
    {
        try
        {
            string before=_world.Digest();
            Check(!_testing && _playerWindow && _world.Paused && InVista,"player startup");
            ulong warm=Time.GetTicksUsec();
            do { await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw); }
            while(Time.GetTicksUsec()-warm<1500000);
            var size=GetWindow().Size;
            var times=new List<double>(1600);
            ulong start=Time.GetTicksUsec(), previous=start;
            do
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();
                times.Add((now-previous)*.001);
                previous=now;
            } while(previous-start<4000000);
            var sync=DisplayServer.WindowGetVsyncMode();
            bool full=GetWindow().Mode==Window.ModeEnum.Fullscreen;
            int max=Engine.MaxFps;
            Check(GetWindow().Size==size && _sky.GlobePixels==size && full==_access.FullWindow &&
                size==(full ? DisplayServer.ScreenGetSize(GetWindow().CurrentScreen) :
                    OpeningWindow(DisplayServer.ScreenGetUsableRect(GetWindow().CurrentScreen).Size)),"startup resolution");
            Check(max==FrameCeiling(_access.FrameLimit,_access.VSync,_hertz) &&
                sync==(_access.VSync?DisplayServer.VSyncMode.Enabled:DisplayServer.VSyncMode.Disabled),"startup cadence");
            Check(_world.Paused && _world.Digest()==before && _access==ReadAccess(),"startup state");
            times.Sort();
            GD.Print($"DISPLAY_START_OK pixels={size.X}x{size.Y} full={full} large={_access.LargeType} hz={_hertz:0.##} preference={_access.FrameLimit} cap={max} sync={sync} frames={times.Count} fps={1000/times.Average():F2} p95_ms={times[(int)Math.Ceiling(times.Count*.95)-1]:F3} unchanged=True");
            // Keep the immediate first-landing benchmark separate. This trial
            // clicks the real opening button after the player has looked around.
            times.Clear();
            previous=start=Time.GetTicksUsec();
            Click(Spot(PathOpening?"quickBay":"land"));
            Check(_transit>0,"opening action");
            while(!Landed && previous-start<8_000_000)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();
                times.Add((now-previous)*.001);
                previous=now;
            }
            Check(Landed && _land.Terrain!=null && _towns.Count>0 && !_world.Paused,"opening landing");
            double firstVisible=times[^1];
            double duration=(previous-start)*.001;
            ulong contact=previous;
            do
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now=Time.GetTicksUsec();
                times.Add((now-previous)*.001);
                previous=now;
            } while(previous-contact<1_000_000);
            Check(_world.Seconds>0 && _access==ReadAccess() && GetWindow().Size==size,"play after landing");
            times.Sort();
            GD.Print($"DISPLAY_LAND_OK flight_ms={duration:F3} touch_frame_ms={firstVisible:F3} frames={times.Count} p95_ms={times[(int)Math.Ceiling(times.Count*.95)-1]:F3} max_ms={times[^1]:F3} playing=True");
            await CloseVerification();
        }
        catch(Exception error)
        {
            GD.PrintErr("DISPLAY_START_FAIL "+error);
            await CloseVerification(1);
        }
    }

    // Only entered through --frames on an isolated desktop. All clicks below
    // go into this viewport. No display mode or desktop setting is changed.
    private async Task CheckUhd(string folder,bool longRun)
    {
        var uhd=new Vector2I(3840,2160);
        Check(_testing && !_playerWindow && AudioServer.GetDriverName()=="Dummy" &&
            _archivePath.Contains("test-runs") && GetWindow().Size==uhd,"UHD isolated window");
        string origin=_world.Digest();
        async Task Presented(int count=1)
        {
            for(int i=0;i<count;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Picture(string title)
        {
            await Presented(3);
            Check(GetWindow().Size==uhd,"native size during "+title);
            await Capture(Path.Combine(folder,title+".png"));
        }
        // Check the real display buttons and sync driver. This process has a
        // private profile and a separate window. Reset is local to this process.
        _playerWindow=true;
        await Presented(5);
        Check(_sky.GlobePixels==uhd && _world.HasTrade,"planet native framebuffer and correct rules");
        await Picture("01-原生星球");
        Shortcut(Key.F1);
        await Presented();
        Press("screenPage");
        Press("screenFree");
        foreach(int cap in FrameCaps.Where(h=>h>0))
        {
            Press("screenHz"+cap);
            Check(_access.FrameLimit==cap && Engine.MaxFps==cap && ReadAccess()==_access,"apply "+cap);
        }
        Press("screenHz240");
        Check(DisplayServer.WindowGetVsyncMode()==DisplayServer.VSyncMode.Disabled,"test sync off");
        await Picture("02-画面与帧率");
        Press("screenPage");Press("option0On");Press("screenPage");
        await Picture("03-画面与帧率大字");
        Press("screenPage");Press("option0Off");
        Shortcut(Key.Escape);await Presented(2);
        Check(_world.Digest()==origin && InVista && _world.Paused,"settings leave history alone");
        GD.Print($"UHD_SETTINGS_OK pixels={GetWindow().Size} native={_sky.GlobePixels} reported_hz={_hertz:0.##} cap={Engine.MaxFps} sync={DisplayServer.WindowGetVsyncMode()}");
        async Task Measure(string shot)
        {
            string expected=_world.Digest();
            _testing=false;
            var times=new List<double>();
            try
            {
                await Presented(50);
                ulong start=Time.GetTicksUsec(),last=start;
                while(last-start<4_000_000)
                {
                    await Presented();
                    ulong now=Time.GetTicksUsec();
                    times.Add((now-last)*.001);
                    last=now;
                }
            }
            finally{_testing=true;}
            times.Sort();
            Check(_sky.GlobePixels==uhd && _world.Digest()==expected && _world.Paused,"UHD orbit unchanged");
            GD.Print($"UHD_ORBIT mode={shot} frames={times.Count} mean_ms={times.Average():F3} fps={1000/times.Average():F2} p95_ms={times[(int)Math.Ceiling(times.Count*.95)-1]:F3} max_ms={times[^1]:F3}");
        }
        await Measure("planet");
        FocusPlanet(2,false);Flow(49);
        await Picture("04-原生星系");
        await Measure("system");
        FocusPlanet(2,true);Flow(49);
        CheckFlightTiming();
        BeginEpisode(5);
        while(TrackedShip?.Stage!=FlightStage.Docked && _world.Seconds<100*World.DaySeconds)ToNextScene();
        Check(_shipId==1 && _voyageLens==OrbitLens.Flight && TrackedShip?.Stage==FlightStage.Docked,"UHD rendezvous");
        await Measure("docking");
        while(_world.Colony==null && _world.Seconds<370*World.DaySeconds)ToNextScene();
        FlightAction("lights");
        await Measure("lights");
        Check(_world.Colony!=null && _sky.HarbourPixel(_world.Colony.Port,out var marker) &&
            VistaHit(marker)=="jour:flight:harbour","UHD city in logical space");
        BeginEpisode(7);ToNextScene();Flow(5);
        await Measure("signals");
        Check(VistaHit(_sky.StellarPoint(2))=="jour:flight:star2","UHD stellar picking");
        LeaveEpisode();
        Check(_world.Digest()==origin,"UHD tour returns home");
        await PaceBenchmark(folder,!longRun,false,longRun,true);
        await Picture("05-地表");
        string before=_world.Digest();
        // Exercise F11 after measurement. Fullscreen stays in desktop resolution.
        GetWindow().Size=new(1280,720);
        await Presented(6);
        Shortcut(Key.F11);await Presented(8);
        Check(GetWindow().Mode==Window.ModeEnum.Fullscreen && GetWindow().Size==DisplayServer.ScreenGetSize(GetWindow().CurrentScreen),
            "borderless fullscreen matches screen");
        var full=GetWindow().Size;
        Shortcut(Key.F11);await Presented(7);
        Check(_world.Digest()==before && GetWindow().Mode==Window.ModeEnum.Windowed && GetWindow().Size==new Vector2I(1280,720),
            "fullscreen round trip");
        GD.Print($"UHD_CHECK_OK full={full} restored={GetWindow().Size} unchanged=True");
        _playerWindow=false;
    }
}
