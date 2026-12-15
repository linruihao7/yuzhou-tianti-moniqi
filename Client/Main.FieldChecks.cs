using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private async Task FieldScreens(string folder)
    {
        Directory.CreateDirectory(folder);
        async Task Shot(string name)
        {
            RefreshScene();
            for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await Capture(Path.Combine(folder,name+".png"));
        }
        void Zoom(VistaVillage.Outpost f)
        {
            var anchor=f.Plot.Anchor??Vector2.Zero;
            float top=Math.Max(VisualTop(f.Plot),8-anchor.Y);
            float bottom=Math.Max(46,anchor.Y+10),left=Math.Min(-78,anchor.X-8);
            _scaleLand=_targetLand=Math.Min(MaxSurfaceZoom,Math.Min(Size.Y/(top+bottom+29),Size.X/(97-left))/f.Plot.Scale);
            _look=_where=f.Center+new Vector2(left+78,bottom-top)*(.5f*f.Plot.Scale);
        }
        void Hit(string id)
        {
            var p=Spot(id);
            Check(VistaHit(p)==id,"visible button "+id);
            Click(p);Flow(44);
        }
        void Profile(VistaLand.Parcel p)
        {
            _scaleLand=_targetLand=Size.Y/338f;
            _look=_where=p.Center+new Vector2(-30,-90);
            _simTime=3.5f;
        }
        int samples=0,checkedWorkers=0,checkedForks=0;
        void CheckWorkers()
        {
            foreach(var f in _towns.Fields)
            {
                if(f.State.Kind==4 && f.State.Level>0)checkedForks++;
                Check(VistaVillage.ForkliftClear(f),"forklift separated from delivery vehicle");
                foreach(var person in f.Work.Workers)
                {
                    if(person.Sick)continue;
                    Check(_towns.Worker(person.Id) is {} w && VistaVillage.WorkstationClear(w),
                        $"worker {person.Id} site={f.State.Kind} level={f.State.Level} center={f.Center} scale={f.Plot.Scale} gate={f.Plot.Gate} loading={f.LoadingBay} van={f.Vehicle} pin={_towns.Worker(person.Id)?.Position}");
                    checkedWorkers++;
                }
            }
        }
        void InspectTerrain(VistaLand.Parcel p)
        {
            var map=_land.Terrain!;
            for(float x=-72*p.Scale;x<=72*p.Scale;x+=1.5f)
            for(float y=-40*p.Scale;y<=40*p.Scale;y+=1.5f)
            {
                Check(map.At(p.Center+new Vector2(x,y))==0,"level building site");
                samples++;
            }
            for(int j=1;j<p.Road.Length;j++)
            {
                var segment=p.Road[j]-p.Road[j-1];
                var side=segment.Normalized().Orthogonal();
                for(int n=0;n<=segment.Length();n++)
                for(int w=-5;w<=5;w+=2)
                {
                    Check(map.At(p.Road[j-1]+segment.Normalized()*n+side*w)==0,"road width avoids water and slopes");
                    samples++;
                }
            }
            if(p.Anchor is {} contact)
            {
                if(p.Habitat.Stream==contact)
                    Check(map.At(p.LocalPoint(contact))==VistaLand.Survey.Freshwater,"inland water intake");
                else
                    Check(p.Habitat.Forest==contact && p.Habitat.TreeId>0 && map.At(p.LocalPoint(contact))==0,"forest trunk");
            }
            if(p.Adit is {} a)
            {
                var at=p.Center+a*p.Scale;
                Check(map.At(at+new Vector2(.5f,.5f))==VistaLand.Survey.Mountain,"mine portal meets rock");
            }
        }
        void VerifySites()
        {
            var fields=_towns.Fields;
            for(int i=0;i<fields.Count;i++)
            {
                var a=fields[i];
                InspectTerrain(a.Plot);
                if(a.State.Kind==2)
                {
                    Check(a.Plot.Adit!=null,"mountain face found");
                    var door=a.Center+(a.Plot.Adit!.Value+Vector2.Up*7)*a.Plot.Scale;
                    Check(_towns.OutpostAt(door)?.State.Kind==2,"click portal");
                }
                if(a.Plot.Anchor is {} anchor)
                {
                    var link=a.Plot.LocalPoint(anchor);
                    Check(_towns.OutpostAt(link)?.State.Kind==a.State.Kind,"click resource link "+a.State.Kind);
                }
                GD.Print($"SITE region={a.Region} kind={a.State.Kind} xy={a.Center} scale={a.Plot.Scale} gate={a.Plot.Gate} anchor={a.Plot.Anchor} mouth={a.Plot.Adit} length={a.Plot.Length:0}");
                float edge=((a.Plot.Along(0)-a.Center)/new Vector2(61*a.Plot.Scale,32*a.Plot.Scale)).Length();
                Check(a.Plot.Road.Length>=2 && a.Plot.Length>0 && edge>.93f && edge<=1.001f,"road to gate");
                Check(_towns.OutpostAt(a.Center)?.State.Kind==a.State.Kind,"pick facility "+i);
                for(int j=0;j<i;j++)
                {
                    var b=fields[j];var d=(a.Center-b.Center).Abs();
                    Check(d.X>=72*(a.Plot.Scale+b.Plot.Scale)||d.Y>=53*(a.Plot.Scale+b.Plot.Scale),"separate sites");
                    for(int n=0;n<=40;n++)
                    {
                        bool Clear(VistaVillage.Outpost road,VistaVillage.Outpost neighbor)
                        {
                            var diff=(road.Plot.Along(n/40f)-neighbor.Center).Abs()/neighbor.Plot.Scale;
                            return diff.X>=60||diff.Y>=30;
                        }
                        Check(Clear(a,b)&&Clear(b,a),"route avoids nearby site "+i+" and "+j);
                    }
                }
            }
        }
        Flow(8);await Shot("星球");Hit("tribe");
        Check(Landed && _world.Primordial && !_world.Geological,"tribal landing");
        _world.Paused=true;_hideHud=true;_lens=Lens.None;_bulletinLife=_fading=0;
        var town=_world.Settlements.First(s=>s.Population>0);
        int civ=town.CivId,region=town.RegionId;
        var captured=new HashSet<(int Kind,int Level)>();
        var positions=new Dictionary<int,Vector2>();
        bool building=false,portalWork=false;
        var homeMine=_land.Terrain!.Allocate([region])[region,2]!;
        var starting=new HashSet<int>();var upgrading=new HashSet<int>();
        int geology=0,adits=0,forests=0,water=0;
        for(int r=0;r<12;r++)
        {
            var survey=_land.Terrain.Allocate([r]);
            for(int k=0;k<9;k++)
            {
                if(survey[r,k] is not {} site)continue;
                InspectTerrain(site);
                if(site.Adit!=null)adits++;
                if(site.Anchor!=null)
                {
                    Check(k==0?site.Anchor==site.Habitat.Forest:k==1 && site.Anchor==site.Habitat.Stream,"resource matches site");
                    if(k==0)forests++;else water++;
                }
                if(r==region && k<2)Check(site.Anchor!=null,"natural supply in White Bay "+k);
                geology++;
            }
        }
        Check(geology==108 && adits>0 && adits<12,"12 independent regions include underground and open mines");
        GD.Print($"SURVEY plots={geology} rock_adits={adits} samples={samples}");
        Check(forests>0 && water>0,"tree and water access");
        for(int d=42;d<35*365;d+=22)
        {
            _world.Step(_world.SocialEpoch+d*World.DaySeconds-_world.Seconds);
            _simTime=2.5f;
            if(d==174){Profile(homeMine);await Shot("开工前");}
            RefreshScene();
            CheckWorkers();
            foreach(var f in _towns.Fields.Where(f=>f.Region==region && f.Civ==civ).ToArray())
            {
                int k=f.State.Kind;
                if(!positions.TryAdd(k,f.Center))Check(positions[k]==f.Center,"fixed site "+k);
                if(f.State.Working)
                {
                    if(f.State.Progress>=.34f)
                    {
                        if(f.State.Level==0 && starting.Add(k)){Zoom(f);await Shot("build-"+k);}
                        if(f.State.Level==1 && upgrading.Add(k)){Zoom(f);await Shot("grow-"+k);}
                    }
                    if(!building){Zoom(f);await Shot("施工");building=true;}
                    if(k==2 && !portalWork && f.State.Level==0)
                    {Profile(f.Plot);await Shot("工地");portalWork=true;}
                    continue;
                }
                if(!captured.Add((k,f.State.Level)))continue;
                Zoom(f);await Shot($"f{k}-l{f.State.Level}");
                GD.Print($"FIELD_FRAME {k} level={f.State.Level} year={_world.Year} center={f.Center}");
            }
        }
        Check(building && portalWork && captured.Count==27,"all 27 facility levels harvested");
        GD.Print($"HABITAT_OK forest_contacts={forests} intakes={water} construction={starting.Count} expansions={upgrading.Count}");
        Check(starting.Count==9 && upgrading.Count==9,"all construction and expansion scenes");
        for(int n=0;n<4;n++)
        {
            _world.Step(_world.SocialEpoch+(35*365+n*91+23)*World.DaySeconds-_world.Seconds);
            RefreshScene();
            var farm=_towns.FieldAt(civ,region,1)!.Value;
            Check(farm.State.Task==new[]{"春耕","灌溉","收割","冬储"}[n],"farm calendar "+n);
            Zoom(farm);await Shot("season-"+n);
        }
        _world.Step(_world.SocialEpoch+(36*365+196)*World.DaySeconds-_world.Seconds);
        RefreshScene();VerifySites();
        string digest=_world.Digest();
        Profile(homeMine);await Shot("山脚全貌");
        Check(homeMine.Center==_towns.FieldAt(civ,region,2)!.Value.Center,"site plan matches development");
        for(int k=0;k<FieldNetwork.Count;k++)
        {
            var f=_towns.FieldAt(civ,region,k)!.Value;
            Zoom(f);_simTime=3.5f;await Shot("field-"+k);
            _simTime=21.5f;await Shot("night-"+k);
            _simTime=3.5f;
            _scaleLand=_targetLand=Size.Y/206f;
            _look=_where=f.Center.Lerp(f.Plot.Along(Math.Min(.65f,120f/f.Plot.Length)),.27f)+Vector2.Up*12;
            await Shot("place-"+k);
        }
        _simTime=3.5f;
        FieldOverview();
        _look=_where=_where-new Vector2(173/_targetLand,0);
        _scaleLand=_targetLand*=1.14f;
        _lens=Lens.None;
        await Shot("全景");
        _hideHud=false;Flow(4);_bulletinLife=0;
        await Shot("地表");
        Hit("fields");await Shot("设施清单");
        await CheckSurfaceGuides(folder);
        Check(_lens==Lens.Fields && _zones.Count(z=>z.Id=="field2")>=1,"facilities list");
        Hit("field0");await Shot("林场详情");
        Check(SelectedField is {State.Kind:0},"focus forest");
        Hit("nextField");await Shot("农庄详情");
        Check(SelectedField is {State.Kind:1},"focus farm");
        // The list registers its clickable entries on the next HUD draw.
        Hit("fields");await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Check(digest==_world.Digest(),"opening views must not change world");
        for(int i=0;i<366 && _world.Industry(civ,region,2) is not
            {Moving:true,Returning:false,Load:>0,Trip:>.10f and <.44f};i++)_world.Step(World.DaySeconds);
        RefreshScene();digest=_world.Digest();
        Hit("field2");await Shot("矿场详情");
        Check(_lens==Lens.Outpost && SelectedField is {State.Kind:2,Moving:true,Work.Load:>0},"loaded mine truck");
        var miner=_towns.FirstWorker(SelectedField!.Value)!.Value;
        Click(MapPoint(miner.Position));Flow(44);await Shot("工人跟随");
        Check(_watchWorker==miner.Worker.Id && _watchWorker>=100000,"click a worker");
        Hit("nextWorker");await Shot("另一位工人");
        Check(_watchWorker>=100000 && _watchWorker!=miner.Worker.Id,"different worker");
        Hit("watchWorker");await Shot("班组");Check(_watchWorker<0,"return from worker");
        Hit("watchWorker");await Shot("巡看工人");Check(_watchWorker>=100000,"watch from roster");
        Hit("ride");Check(_ride && _watchWorker<0,"riding");await Shot("矿车在途");
        var prev=SelectedField!.Value.Vehicle;
        Check(digest==_world.Digest(),"view does not change world");
        _world.Step(5*World.DaySeconds);_simTime+=1.2f;Flow(52);
        await Shot("运输跟随");
        Check(_ride && SelectedField!.Value.Vehicle.DistanceTo(prev)>1 && _where.DistanceTo(_look)<2,"vehicle and camera move");
        var cargo=SelectedField!.Value;
        Hit("blockRoad");await Shot("封路");
        Check(SelectedField is {Work.Closed:true,Moving:false} && _ride,"park the truck");
        _world.Step(97*World.DaySeconds);Flow(45);await Shot("场内积压");
        var stopped=SelectedField!.Value;
        Check(stopped.Vehicle.DistanceTo(cargo.Vehicle)<.01f && stopped.Work.Load==cargo.Work.Load &&
            stopped.Work.Stock>cargo.Work.Stock && stopped.Work.Delivered==cargo.Work.Delivered,"held position and cargo, yard fills");
        Hit("blockRoad");await Shot("复通");Check(SelectedField is {Work.Closed:false,Moving:true},"restart");
        for(int i=0;i<95 && _world.Industry(civ,region,2)!.Delivered==cargo.Work.Delivered;i++)
            _world.Step(World.DaySeconds);
        Flow(55);await Shot("矿料送达");
        var arrived=SelectedField!.Value.Work;
        Check(arrived.Delivered-cargo.Work.Delivered==cargo.Work.Load && arrived.Load==0,"city receives exactly the load");
        GD.Print($"INDUSTRY_OK worker={miner.Worker.Id} cargo={cargo.Work.Load} held_days=97 yard={stopped.Work.Stock} before={cargo.Work.Delivered} after={arrived.Delivered}");
        Hit("ride");await Shot("返回矿场");Check(!_ride,"return to mine");
        Hit("nextField");await Shot("军事基地");
        Check(SelectedField is {State.Kind:3},"next facility");
        VistaBack();await Shot("驻地近景");
        Click(MapPoint(SelectedField!.Value.Plot.LocalPoint(new(0,-19))));Flow(8);
        Check(_lens==Lens.Outpost && SelectedField is {State.Kind:3} && _watchWorker<0 && !_ride,"direct click");
        await Shot("驻地详情");
        Hit("fields");await Shot("聚落周边");Hit("fieldHome");
        Check(_lens==Lens.Town,"back home");
        NewJourney(0);_world.Paused=true;_surface=true;_body=2;SelectSite(0);
        _lens=Lens.None;_simTime=3;_bulletinLife=0;RefreshScene();
        VerifySites();
        Check(_towns.Fields.Count==14,"two starting industrial towns");
        await CheckTwinGuides(folder);
        VistaKey(new InputEventKey {Keycode=Key.B,Pressed=true});Flow(48);
        Check(_lens==Lens.Fields,"B shortcut");
        await Shot("双城");
        _lens=Lens.None;_hideHud=true;
        Zoom(_towns.Fields.First(f=>f.Region==1 && f.State.Kind==2));
        await Shot("石脊矿场");
        _hideHud=false;
        CheckWorkers();
        GD.Print($"WORKSTATIONS_OK observations={checkedWorkers} forks={checkedForks}");
        GD.Print($"TERRAIN_OK plots={geology} mountain_mines={adits} samples={samples}");
        StartTide(_world.Seed,CivSettings.FarTide with { BayStock=0,RidgeStock=0 });
        CloseBoard();_surface=true;_world.Paused=true;SelectSite(0);
        _lens=Lens.None;_simTime=2;_bulletinLife=0;RefreshScene();
        Check(_world.Confirm(_world.PreviewLight(.6)),"dim star");
        RefreshScene();FieldOverview();Flow(48);await Shot("紧急调度");
        Check(_towns.FieldAt(0,0,2) is { Moving:false } && _towns.FieldAt(0,0,6) is { State.Task:"紧急巡诊" },"shortage");
        Hit("field3");await Shot("救援");
        Check(SelectedField is { State.Task:"出勤救援" },"emergency duty");
        Check(_world.Confirm(_world.PreviewAid(0,0,100)),"aid");
        Flow(8);Check(SelectedField is { State.Task:"驻营训练" },"return after aid");
        await Shot("恢复训练");
        GD.Print("OUTPOSTS_OK facilities=9 levels=27 starting=14 routes=OK ride=OK direct=OK seasons=4 relief=OK");
    }
}
