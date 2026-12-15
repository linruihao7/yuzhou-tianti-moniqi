using Godot;
using System.IO;
using System.Linq;

public partial class Main
{
    // Run only in the isolated viewport of --verify / --frames. Never inspect or alter a player's profile.
    private void VerifyAccess()
    {
        Check(_testing && _archivePath.Contains("test-runs") &&
            _accessPath == Path.Combine(_archivePath, "settings", "access.json"), "isolated preferences");
        string start = _world.Digest();
        var defaults = new AccessOptions();
        Check(_access == defaults && AccessSize(16) == 16, "default startup options");
        void Reachable(params string[] ids)
        {
            var area = new Rect2(Vector2.Zero, Size);
            foreach (string id in ids)
            {
                var button = _keys[id];
                Check(button.IsVisibleInTree() && !button.Disabled && area.Encloses(button.GetRect()),
                    "unreachable control " + id);
                Check(!_keys.Values.Any(other => other != button && other.IsVisibleInTree()
                    && other.GetRect().Intersects(button.GetRect())), "overlapping control " + id);
            }
        }

        Press("play");
        Press("access");
        Check(_board == Board.Access && _world.Paused, "settings pause simulation");
        Press("option0On");
        Check(AccessSize(16) == 20 && Theme.DefaultFontSize == 19 &&
            _saveName.GetThemeFontSize("font_size") == 19, "large labels and form");
        Reachable("option0Off", "option0On", "option1On", "option2Off", "volume1Mute", "accessReset", "exitBoard");
        Reachable("screenPage","exitBoard");
        Press("screenPage");
        Reachable("screenPage","screenFull","screenWin","screenSync","screenFree","screenReset","exitBoard");
        foreach(int cap in FrameCaps)
        {
            Reachable("screenHz"+cap);
            Press("screenHz"+cap);
            Check(_access.FrameLimit==cap && ReadAccess()==_access,"frame preference "+cap);
            if(cap==0)continue;
            foreach(int pace in Pace)
            {
                double f=0;long elapsed=0;
                for(int k=0;k<18*cap;k++)elapsed+=AccumulateSeconds(ref f,1d/cap,Cosmos.Core.World.YearSeconds/18d,pace);
                Check(elapsed==pace*Cosmos.Core.World.YearSeconds,"refresh-independent clock "+cap+" "+pace);
            }
        }
        Check(OpeningWindow(new(3840,2080))==new Vector2I(2560,1440) &&
            OpeningWindow(new(2560,1360))==new Vector2I(1920,1080) &&
            OpeningWindow(new(3440,1360))==new Vector2I(1920,1080) &&
            OpeningWindow(new(1920,1040))==new Vector2I(1280,720) &&
            OpeningWindow(new(3840,1040))==new Vector2I(1280,720),"opening window fits working area");
        Check(FrameCeiling(0,true,144)==0 && FrameCeiling(0,false,119.88f)==120 &&
            FrameCeiling(0,false,-1)==144 && FrameCeiling(165,false,240)==165,"auto and manual cap");
        Press("screenFree");Press("screenFull");
        Check(!_access.VSync && _access.FullWindow && _access.FrameLimit==360 && ReadAccess()==_access,"local screen preferences");
        Shortcut(Key.F11);
        Check(!_access.FullWindow,"return to window");
        Press("screenReset");Press("screenPage");
        Check(_access==defaults with {LargeType=true} && ReadAccess()==_access,"reset only display");
        GD.Print("SCREEN_CONTROL_OK isolated=true seconds_equal=60,90,120,144,160,165,180,240,360 rates=1,4,12");
        Shortcut(Key.Down); Shortcut(Key.Right);
        Check(ReduceFlash && _atlas.ReducedFlash, "apply reduced flash");
        _atlas.SetFollowing(true);
        Press("option2Off");
        Check(!AutoCamera && !_atlas.Following, "release automatic camera");
        _atlas.ResetView();

        Press("volume0Less"); Press("volume1More"); Press("volume2Mute");
        Check(AmbienceVolume == 20 && EffectsVolume == 60 && AlertsVolume == 0, "independent sound controls");
        Shortcut(Key.Enter);
        Check(AlertsVolume == 55 && ReadAccess() == _access, "restore single volume and persist");
        Shortcut(Key.Escape);
        Check(_board == Board.None && !_world.Paused, "return to running state");
        Shortcut(Key.Space);
        Reachable("access", "play", "vault", "jump", "origins", "resolve", "records", "signal");
        Press("signal"); Press("dim");
        Check(!ReadAccess().ReduceFlash && !_atlas.ReducedFlash, "preview uses the same preference");
        Shortcut(Key.Escape);
        Shortcut(Key.F1);
        Check(_board == Board.Access, "settings shortcut");

        File.WriteAllText(_accessPath, "{");
        Check(ReadAccess() == defaults && _accessWarning.Length > 0, "malformed settings fallback");
        File.WriteAllText(_accessPath, "{\"Alerts\":101}");
        Check(ReadAccess() == defaults && _accessWarning.Length > 0, "invalid volume fallback");
        Press("accessReset");
        Shortcut(Key.F1);
        Check(_board == Board.None && _world.Paused && _world.Digest() == start &&
            _access == defaults && ReadAccess() == defaults && _accessWarning.Length == 0 &&
            AccessSize(16) == 16 && !_atlas.ReducedFlash, "restore options without changing world");
        GD.Print("M8_ACCESS_OK  font=100+125  shortcuts=F1+Esc+arrows+Enter  flash=linked  camera=off  volumes=3  prefs=isolated+roundtrip+invalid  world=unchanged");
    }
}
