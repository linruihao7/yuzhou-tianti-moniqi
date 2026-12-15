using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Follow QA05's original seed, wheel frequency and pause cadence. Use normal
    // observation-mode _Process for every simulated second and annual settlement.
    private async Task PaceBenchmark(string folder, bool smoke, bool bay,bool mature=false,bool uhd=false,bool expanded=false)
    {
        var pixels=uhd?new Vector2I(3840,2160):new Vector2I(1920,1080);
        string size=$"{pixels.X}x{pixels.Y}";
        Check(GetWindow().Size==pixels,"pace requires "+size);
        if(expanded)
        {
            Check(!bay && !mature,"separate expanded preset");
            var options=CivSettings.Constellation.Extend(15,StoryMap.Constellation);
            SetChapterWorld(new World(20261212,options),new Opening("三颗恒星",1,options),null,null);
            _body=2;_surface=false;_episode=null;
            SyncVista();
            Check(_world.SystemCount==3 && _world.TotalDistricts==108 &&
                _world.Sectors.Sum(s=>s.Civilizations.Count(c=>c.Alive))==6,"three suns, six civilizations");
        }
        else if (!bay)
        {
            StartTide(20261212,CivSettings.FarTide);
            CloseBoard();
        }
        Check(_world.Seed==20261212 && _world.Seconds==0 && ActiveCivs==2 &&
            _world.Frontier && _world.Settings==(expanded?CivSettings.Constellation.Extend(15,StoryMap.Constellation):(bay ? CivSettings.Partnership : CivSettings.FarTide).Extend()),"pace preset "+Chapter.Rules(World.ReleaseChapter));
        if(mature)
        {
            _world.Step(150L*World.YearSeconds);
            _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
            SyncFeedback();LiveYear();
        }
        ulong landing=Time.GetTicksUsec();
        VistaAct("home");
        _look = _where = VistaLand.Site(Area);
        RefreshScene();
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        double landingMs=(Time.GetTicksUsec()-landing)*.001,firstYearMs=0;
        Check(InVista && Landed && _towns.Count>0 && _land.Terrain!=null,"pace landing");

        int seconds = smoke ? 30 : 600;
        var frames = new List<double>(seconds*60);
        var speeds = Pace.Select(_ => new List<double>(seconds*20)).ToArray();
        var advanced = new long[Pace.Length];
        var pauses = new List<double>();
        int zooms = 0, progress = 10;
        double elapsed = 0;
        var center = Size/2;
        using var data = new StreamWriter(new FileStream(Path.Combine(folder,"frames.csv"),
            FileMode.CreateNew,System.IO.FileAccess.Write,FileShare.Read));
        data.WriteLine("frame,elapsed_ms,frame_ms,zoom_steps,pause_ms,speed,scale,sim_seconds,years,residents");
        GD.Print($"PACE_BEGIN preset={(expanded?"Constellation":bay?"Partnership":"FarTide")} seed={_world.Seed} seconds={seconds} size={size}");

        bool drewPause = false;
        var paint = _hud.Paint!;
        _hud.Paint = () =>
        {
            paint();
            drewPause = _world.Paused && !_hideHud && !WaitingForChoice && _fading==0 && _zones.Exists(z=>z.Id=="pause");
        };
        _testing = false;
        try
        {
            ulong start = Time.GetTicksUsec(), last = start;
            while (elapsed < seconds)
            {
                int index = (int)(elapsed/10) % Pace.Length;
                if (frames.Count==0 || index!=_lensSpeed) Click(Spot("rate"+index));
                if (elapsed >= zooms*.25)
                {
                    // Oscillate between three stops below home and seven above, without lifting off.
                    bool up = zooms%20 is >=3 and <13;
                    var before = _targetLand;
                    foreach (bool down in new[]{true,false})
                        GetViewport().PushInput(new InputEventMouseButton {
                            Position = center, GlobalPosition = center, Pressed = down,
                            ButtonIndex = up ? MouseButton.WheelUp : MouseButton.WheelDown
                        },true);
                    Check(up ? _targetLand>before : _targetLand<before,"pace wheel");
                    zooms++;
                }
                Check(InVista && Landed && !WaitingForChoice && !_world.Geological &&
                    !_world.Paused && _lensSpeed==index,"pace running");
                int yearAtFrame=_world.Reports.Count;
                long beforeSeconds = _world.Seconds;
                ulong pauseStart = 0;
                if (elapsed >= 2 + 10*pauses.Count)
                {
                    drewPause = false;
                    pauseStart = Time.GetTicksUsec();
                    Shortcut(Key.Space);
                    Check(_world.Paused,"pace pause input");
                }
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                double ms = (now-last)*.001;
                elapsed = (now-start)*.000001;
                last = now;
                if(firstYearMs==0 && _world.Reports.Count>yearAtFrame)firstYearMs=ms;
                double pauseMs = 0;
                if (pauseStart!=0)
                {
                    Check(drewPause && _world.Paused && _world.Seconds==beforeSeconds,"pace pause redraw and freeze");
                    pauseMs = (now-pauseStart)*.001;
                    pauses.Add(pauseMs);
                    Shortcut(Key.Space);
                    Check(!_world.Paused,"pace resume");
                }
                frames.Add(ms);
                speeds[index].Add(ms);
                advanced[index] += _world.Seconds-beforeSeconds;
                data.WriteLine($"{frames.Count},{elapsed*1000:F3},{ms:F3},{zooms},{pauseMs:F3},{Pace[index]},{_scaleLand:F5},{_world.Seconds},{_world.Reports.Count},{_towns.Count}");
                if (elapsed>=progress)
                {
                    data.Flush();
                    GD.Print($"PACE_PROGRESS seconds={elapsed:F2} frames={frames.Count} zoom={zooms} years={_world.Reports.Count} civs={_world.Sectors.Sum(s=>s.Civilizations.Count(c=>c.Alive))} residents={_towns.Count}");
                    progress += 10;
                }
            }
        }
        finally
        {
            _testing = true;
            _hud.Paint = paint;
        }
        data.Flush();
        static double Percentile(List<double> sorted, double p) => sorted[(int)Math.Ceiling(sorted.Count*p)-1];
        for (int i=0; i<Pace.Length; i++)
        {
            var group = speeds[i];
            Check(group.Count>0 && advanced[i]>0,"pace advanced at each speed");
            group.Sort();
            GD.Print($"PACE_RATE speed={Pace[i]}x frames={group.Count} seconds={group.Sum()*.001:F3} sim_seconds={advanced[i]} mean_ms={group.Average():F3} fps={1000/group.Average():F2} p95_ms={Percentile(group,.95):F3} p99_ms={Percentile(group,.99):F3} max_ms={group[^1]:F3} over33={group.Count(v=>v>33)}");
        }
        frames.Sort();
        double p95 = Percentile(frames,.95);
        // Do the second simulation outside the measured interval.
        var replay = new World(_world.Seed,_world.Settings);
        replay.Step(_world.Seconds);
        string digest = _world.Digest();
        bool same = digest==replay.Digest() && _world.AnnualDigests.SequenceEqual(replay.AnnualDigests);
        if(expanded)
        {
            foreach(var sector in _world.Sectors)
            {
                int id=sector.SystemNumber;
                var copy=replay.Sector(id);
                bool agree=sector.Seconds==_world.Seconds && sector.Digest()==copy.Digest() &&
                    sector.AnnualDigests.SequenceEqual(copy.AnnualDigests);
                same &= agree;
                GD.Print($"PACE_SECTOR id={id} years={sector.Reports.Count} active={sector.Civilizations.Count(c=>c.Alive)} replay={agree} digest={sector.Digest()}");
            }
            GD.Print($"PACE_EXPANDED stars={_world.SystemCount} districts={_world.TotalDistricts} ships={_world.Fleet.Count} receipts={_world.Fleet.Sum(f=>f.Deliveries)} signals={_world.Embassy.Count}");
        }
        bool valid = same && zooms>=seconds*4-1 && pauses.Count>=seconds/10 && _world.Reports.Count>0;
        bool budget = p95<=33 && pauses.Count>0 && pauses.Max()<200;
        string result = smoke ? "SMOKE" : valid && budget ? "OK" : "FAIL";
        GD.Print($"PACE_FIRST landing_ms={landingMs:F3} first_close_frame_ms={firstYearMs:F3} mature={mature}");
        GD.Print($"PACE_{result} seconds={elapsed:F3} size={size} frames={frames.Count} zoom={zooms} pauses={pauses.Count} p95_ms={p95:F3} worst_pause_ms={pauses.DefaultIfEmpty().Max():F3} p99_ms={Percentile(frames,.99):F3} max_ms={frames[^1]:F3} mean_ms={frames.Average():F3} over33={frames.Count(v=>v>33)} years={_world.Reports.Count} replay_equal={same} digest={digest} budget={budget}");
        Check(valid && (smoke || budget),"pace time, controls, replay or frame budget");
    }
}
