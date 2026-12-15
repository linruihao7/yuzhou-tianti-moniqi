using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

public partial class Main
{
    // Follow the ordinary opening, including refusal and mixing. No forced
    // levels, synthetic sprites, simulated equipment or extra inhabitants.
    private async Task CheckLineages(string folder)
    {
        Check(_testing && !_playerWindow && AudioServer.GetDriverName()=="Dummy","isolated art check");
        var names=new HashSet<string>();
        int yards=0,cabs=0,workers=0,people=0,choices=0,declined=0,styles=0,mixed=0;
        async Task View(string name,Vector2 at,float zoom)
        {
            _look=_where=at;_scaleLand=_targetLand=zoom;
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await Capture(Path.Combine(folder,name+".png"));
        }
        foreach(var (seed,clue,kind) in new (int,Influence?,PathKind)[]
        {
            (20261212,Influence.Echo,PathKind.Mind),(20261212,Influence.Joint,PathKind.Machine),
            (20261212,Influence.Bloom,PathKind.Living),(20261212,Influence.Archive,PathKind.Digital),
            (20261212,null,PathKind.Habitat),(8888,Influence.Charter,PathKind.Common)
        })
        {
            TribeSeed=seed;
            NewJourney(5);_world.Paused=true;_hideHud=true;
            if(clue.HasValue)Check(_world.Confirm(_world.PreviewInfluence(2,0,clue.Value)!),"art clue");
            string name=Paths.Name(kind);
            int year=kind==PathKind.Living?401:446;
            var focus=VistaLand.Site(0);
            foreach(int y in new[]{110,365,year})
            {
                _world.RunTo(_world.SocialEpoch+y*World.YearSeconds);
                _simTime=y*42+3;
                Flow(y==110?24:5);
                string seal=_world.Digest();
                var village=_world.Place(0,0)!;
                var s=_world.SchoolAt(village.Id)!;
                Check(s.Focus==kind,"route "+kind+" at "+y+" got "+s.Focus);
                await View($"{name}-{y}",focus+new Vector2(0,-24),2.35f);
                Check(_world.Digest()==seal,"camera changed history "+kind);
                if(y==110)continue;
                var hall=_towns.InspectBuilding(0,0,-1)!.Value;
                Check(hall.Craft!=null && _towns.BuildingAt(hall.Foot+Vector2.Up*11) is {Lot:-1},"landmark "+name+" "+y+" "+hall.Name);
                if(y!=year)continue;
                Check(kind==PathKind.Common?s.Level==3:s.Level==4,"choice "+name);
                Check(_towns.InspectBuilding(0,0,0)?.Craft==null,"old street "+name);
                if(s.Second!=PathKind.Common)mixed++;
                names.Add(hall.Name);
                var fields=_towns.Fields.Where(f=>f.Civ==0 && f.Region==0).ToArray();
                int prefer=kind switch
                {
                    PathKind.Mind=>7,PathKind.Machine=>2,PathKind.Living=>1,
                    PathKind.Digital=>5,PathKind.Habitat=>0,_=>4
                };
                var site=fields.Where(f=>f.State.Level>0).OrderByDescending(f=>f.State.Kind==prefer)
                    .ThenByDescending(f=>f.State.Kind!=3).ThenByDescending(f=>f.Work.Workers.Count(p=>!p.Driver && !p.Sick)).First();
                await View(name+"-工场",site.Center+Vector2.Up*10,7.3f);
                var post=fields.Where(f=>f.State.Level>0 && f.State.Kind!=3)
                    .OrderByDescending(f=>f.Work.Workers.Count(p=>!p.Driver && !p.Sick)).First();
                await View(name+"-班组",post.Center+Vector2.Down*8,9.6f);
                yards++;
                foreach(var f in fields)
                {
                    foreach(var person in f.Work.Workers)
                    {
                        if(_towns.Worker(person.Id) is not {} worker)continue;
                        workers++;
                        if(_world.PersonAtWork(person.Id) is {} member && _world.PersonPath(member.Id) is {} choice)
                        {
                            if(choice==PathKind.Common)declined++;else choices++;
                            Check(_towns.WorkerChoice(worker)==(choice==PathKind.Common?null:choice),"worker choice");
                        }
                        if(_towns.WorkerAt(worker.Position,1)?.Worker.Id==person.Id && person.Driver)cabs++;
                    }
                }
                int pick=_towns.PickResident(0);
                if(_towns.Inspect(pick) is {} resident && _towns.Hit(resident.Position,7)==pick)people++;

                await View(name+"-街道",hall.Foot+new Vector2(0,26),5.45f);
                if(kind==PathKind.Mind)
                {
                    _simTime=year*42+21;
                    await View(name+"-夜色",focus+Vector2.Up*24,2.35f);
                    _simTime=year*42+3;
                    _world=Timeline.Copy(_world);_world.Paused=true;
                    Flow(4);
                    await View(name+"-重读",focus+Vector2.Up*24,2.35f);
                    Check(_world.Digest()==seal && _towns.InspectBuilding(0,0,-1) is {} copy &&
                        copy.Name==hall.Name && copy.State==hall.State && copy.Craft==hall.Craft,"replay");
                }
                Check(_world.Digest()==seal,"detail changed history "+kind);
                // Wait for a genuine departure, not a stationary vehicle on the apron.
                for(int day=0;day<=90;day+=2)
                {
                    var loaded=_towns.Fields.Where(f=>f.Civ==0 && f.Region==0 && f.HasCarrier)
                        .OrderByDescending(f=>f.Moving && !f.Hold.HasValue && f.Trip is >.12f and <.87f)
                        .ThenByDescending(f=>f.Work.Load).FirstOrDefault();
                    if(loaded.Work!=null && (day==90 || loaded.Moving && loaded.Work.Load>0 && !loaded.Hold.HasValue && loaded.Trip is >.12f and <.87f))
                    {
                        await View(name+"-货运",loaded.Vehicle+Vector2.Up*5,10);
                        Check(_towns.CarrierAt(loaded.Vehicle)!=null,"vehicle identity "+kind);
                        GD.Print($"FREIGHT kind={kind} day={day} from={loaded.State.Name} cargo={loaded.Work.Load} moving={loaded.Moving} pin={loaded.Driver?.Id}");
                        styles++;break;
                    }
                    _world.Step(2*World.DaySeconds);_simTime+=.1f;RefreshScene();
                }
                GD.Print($"STYLE seed={seed} clue={clue} kind={kind} year={year} title={s.Title} hall={hall.Name} work={site.State.Name} active={s.Operating} vote={s.Participants}/{s.Holdouts} digest={seal}");
            }
        }
        GD.Print($"ART_CHECK halls={names.Count} yards={yards} fleets={styles} residents={people} workers={workers} cabs={cabs} votes={choices}/{declined} mixed={mixed}");
        Check(names.Count==6 && people>0 && cabs>0 && styles==6 && mixed>0 && workers>0 && choices>0 && declined>0,"art coverage");
        TribeSeed=DefaultTribeSeed;_hideHud=false;
    }
}
