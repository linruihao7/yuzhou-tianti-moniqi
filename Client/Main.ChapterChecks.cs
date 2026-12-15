using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // No system input. The view receives the same button press/release pair as play.
    private async Task CheckChapters(string folder,bool movie)
    {
        Check(_testing && _world.Phase==World.ReleaseChapter && !_world.Geological && AudioServer.GetDriverName()=="Dummy","chapter launch");
        _archivePath=Path.Combine(_archivePath,World.EditionName,Guid.NewGuid().ToString("N"));_store=null;
        ChangeAccessSize(false);
        string origin=_world.Digest();
        async Task Paint()
        {
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Hit(string id)
        {
            await Paint();
            Check(_zones.Any(z=>z.Id==id),"missing "+id+" at "+_lens);
            var point=Spot(id);
            Check(VistaHit(point)==id,"covered "+id+" by "+VistaHit(point));
            Click(point);
            _pointer=new(-1,-1);
            Flow(37);
        }
        async Task Shot(string name)
        {
            _pointer=new(-1,-1);
            await Paint();
            await Capture(Path.Combine(folder,name+".png"));
            foreach(var z in _zones.Where(z=>z.Id.StartsWith("jour:") && z.Id!="jour:back"))
            {
                Check(z.Rect.Position.X>=0 && z.Rect.Position.Y>=0 && z.Rect.End.X<=Size.X &&
                      z.Rect.End.Y<=Size.Y,"bounds "+z.Id+" at "+name);
                Check(VistaHit(z.Rect.GetCenter())==z.Id,"covered "+z.Id+" at "+name);
            }
        }
        async Task Both(string name)
        {
            ChangeAccessSize(false);await Shot(name+"-100");
            ChangeAccessSize(true);await Shot(name+"-125");
            ChangeAccessSize(false);
        }
        Flow(8);
        await Both("00-从太空进入");
        Check(_sky.GlobePixels==GetWindow().Size,"globes at native resolution");
        GD.Print($"GLOBE_PIXEL_OK native={_sky.GlobePixels} logical={Size}");
        await Hit("jour:gallery");
        Check(_lens==Lens.Chapters,"gallery opens");
        foreach(var (story,card) in Observation.Library.Select((value,i)=>(value,i)))
        {
            await Hit("jour:card"+card);
            string key=$"{card+1:00}-{story.Name}";
            bool fresh=story.Settings.History?.Number==World.ReleaseChapter;
            if(fresh)await Both(key+"-故事");
            await Hit("jour:enter");
            Check((Landed || _world.IsDistant && _voyageLens==OrbitLens.Signals) && _lens==Lens.Journal && Episode?.A==_world && _journalTopic==story.Chapter &&
                _world.Digest()==story.Create(false).Digest(),"same seed "+story.Name);
            var start=_world.Digest();
            if(fresh)await Both(key+"-起点");
            await Hit("jour:B");
            Check(_world.Digest()==story.Create(true).Digest(),"alternate start");
            await Hit("jour:A");
            Check(start==_world.Digest(),"switch does not change solution");
            if(story.Map==StoryMap.River)
            {
                await Hit("jour:gate");
                Check(!_world.CanPass(0,1),"interactive closure");
                await Hit("jour:gate");
                Check(_world.CanPass(0,1),"re-open");
                await Hit("jour:there");
                Check(_neighbour==2,"select independent neighbour");
                await Hit("jour:step");
                Check(_world.Reports.Count==1 && _world.Reports[0].Rows.Sum(t=>t.FoodSent)==65,"river opening");
                if(fresh)await Both(key+"-援粮");
                await Hit("jour:B");
                Check(_world.Reports.Count==1 && _world.Reports[0].Rows.Sum(t=>t.FoodSent)==0,"blocked counterfactual");
                if(fresh)await Both(key+"-封路");
                await Hit("jour:A");
                for(int i=0;i<3;i++)await Hit("jour:step");
                Check(_world.NationById(4)?.Began==18,"autonomy in UI");
                if(fresh)await Both(key+"-自治");
                await Hit("jour:go10");
                if(fresh)await Both(key+"-故乡近景");
                for(int i=0;i<3;i++)await Hit("jour:step");
                Check(_world.Authority(4)==0 && _world.Reports.Count==25,"reunion");
                _simTime=20.5f;Flow(5);
                if(fresh)await Both(key+"-并回夜景");
                await Hit("jour:earlier");
                if(fresh)await Shot(key+"-回查借款");
            }
            if(story.Map==StoryMap.Household)
            {
                var p=_world.Person(1)!;
                Check(_album?.Contains(p)==true && _followKin,"founder bookmarked in A");
                await Hit("jour:family:track");
                Check(!_followKin && _world.Digest()==start,"free camera");
                await Hit("jour:family:pin");
                Check(!_album!.Contains(p),"remove pin");
                await Hit("jour:family:pin");
                await Hit("jour:family:track");
                await Hit("jour:step");await Hit("jour:step");
                Check(_world.PersonAtWork(p.Worker) is {Service:730} &&
                    _towns.Worker(p.Worker) is {} first && _towns.WorkerAt(first.Position,1)?.Worker.Id==p.Worker,"real worker at lumber yard");
                if(fresh)await Both(key+"-伐木工");
                await Hit("jour:step");
                Check(_world.Person(1)?.Kind==1,"career");
                if(fresh)await Both(key+"-农庄");
                await Hit("jour:step");
                Check(_world.Person(1)?.Region==4 && Area==4,"follow migration");
                if(fresh)await Both(key+"-南谷新居");
                await Hit("jour:step");await Hit("jour:step");await Hit("jour:step");
                Check(_world.ElapsedYears==18,"18 years");
                OpenFrontier(p.FirstHome);Flow(52);
                if(fresh)await Both(key+"-废弃林场");
                await Hit("jour:family:origin1");
                Check(_journalTopic==4 && _journalPage==1 && _kinFocusPlace==p.FirstHome,"reverse search from ruins");
                if(fresh)await Both(key+"-从故居查家人");
                await Hit("jour:family:show"+_world.ChildrenOf(1).First().Id);
                await Hit("jour:step");await Hit("jour:step");
                await Hit("jour:page1");
                var third=_world.Descendants(1).First(t=>t.Generation==3);
                Check(_world.ElapsedYears==40 && third.Kind==7,"next generation begins research");
                if(fresh)await Both(key+"-三代");
                await Hit("jour:family:show"+third.Id);
                _simTime=20;Flow(4);
                Check(_kinSelection==third.Id && _towns.Worker(third.Worker)!=null,"third generation works");
                if(fresh)await Both(key+"-科研园区夜景");
                await Hit("jour:step");
                Check(_towns.Worker(third.Worker)==null && KinStatus(_world.Person(third.Id)!)=="休养中","third generation sick leave");
                if(fresh)await Both(key+"-病休");
                _world.Step(World.YearSeconds);
                Flow(24);
                Check(_towns.Worker(third.Worker)!=null,"third generation back at work");
                await Hit("jour:page2");await Hit("jour:family:filter");
                if(fresh)await Both(key+"-收藏");
                await Hit("jour:family:show1");
                await Hit("jour:step");
                Check(_world.Person(1) is {Alive:false} && _world.ElapsedYears==57,"founder remembered");
                await Hit("jour:family:family");
                await Hit("jour:family:last");
                if(fresh)await Both(key+"-追忆");
                await Hit("jour:family:home");
                if(fresh)await Both(key+"-回乡");
                await Hit("jour:family:show"+third.Id);
                var result=_world.Digest();
                await Hit("jour:B");
                Check(!_followKin && _world.Digest()==result && _album?.Contains(p)==false,"observation separation");
                if(fresh)await Both(key+"-自由发展");
                await Hit("jour:A");
                Check(_world.Digest()==result && _album?.Contains(p)==true,"persistent family");
                var before=Store.Save(_world,"家族三代");
                var restored=Store.Load(before);
                Check(new FamilyAlbum(_archivePath,restored).Contains(restored.Person(p.Id)!) &&
                    _world.Biographies.SequenceEqual(restored.Biographies),"family bookmark on reload");
                GD.Print($"FAMILY_VIEW_OK id={p.Worker} people={_world.People.Count} third={third.Name} history={_world.Biographies.Count} same=True");
            }
            if(story.Map==StoryMap.Junction)
            {
                await Hit("jour:step");
                Check(_world.Freight(1) is {Stage:ContractStage.Reserved,Seller:2,Amount:10} && _world.Held(2,Goods.Ore)==10,"ore held once");
                if(fresh)await Both(key+"-预留");
                await Hit("jour:step");
                Check(_world.Freight(1)?.Stage==ContractStage.Loading,"loading");
                await Hit("jour:step");
                var first=_world.Freight(1)!;
                Check(first is {Stage:ContractStage.Moving,Mode:Vehicle.Rail} && _followFreight,"direct rail");
                if(fresh)await Both(key+"-石脊列车");
                var centre=_towns.DeliveryPoint(first);
                Check(centre.HasValue && _towns.ConvoyAt(centre.Value)?.Id==first.Id,"shipment is selectable");
                await Hit("jour:trade:track");
                await Hit("close");
                await Paint();
                var at=MapPoint(centre!.Value);
                Check(VistaHit(at)=="" && new Rect2(Vector2.Zero,Size).HasPoint(at),"train unobstructed at "+at);
                Click(at);Flow(32);
                Check(_lens==Lens.Journal && _followFreight && TrackedOrder()==first && _tradePlace==1,"cargo click buyer seller purpose");
                await Hit("jour:step");
                Check(_world.Freight(1) is {Stage:ContractStage.Delivered,Freight:5} && _world.Inventory(1)?.Ore==10,"delivery by train");
                if(fresh)await Both(key+"-到港");
                await Hit("jour:B");
                Check(TrackedOrder() is {Seller:3,Freight:15,Mode:Vehicle.Wagon,Stage:ContractStage.Moving},"same-day detour");
                if(fresh)await Both(key+"-南谷商队");
                await Hit("jour:step");
                Check(TrackedOrder() is {Stage:ContractStage.Transfer,Leg:0},"transfer one");
                if(fresh)await Both(key+"-第一次转运");
                await Hit("jour:step");
                Check(TrackedOrder() is {Stage:ContractStage.Moving,Leg:1,Mode:Vehicle.Rail},"rail leg");
                _simTime=20;Flow(5);
                if(fresh)await Both(key+"-夜班货运");
                await Hit("jour:step");
                Check(TrackedOrder() is {Stage:ContractStage.Transfer,Leg:1},"transfer two");
                if(fresh)await Both(key+"-第二次转运");
                await Hit("jour:step");await Hit("jour:step");
                var before=Store.Load(Store.Save(_world,"跨年运单"));
                Check(before.Freight(1)==_world.Freight(1) && before.OnBoard(Goods.Ore)==_world.OnBoard(Goods.Ore),"cross-year reload");
                await Hit("jour:page1");
                Check(_world.Inventory(1) is {UsedTools:0,RepairsDue:true},"delayed repairs");
                if(fresh)await Both(key+"-缺工具");
                await Hit("jour:step");
                Check(TrackedOrder() is {Id:1,Stage:ContractStage.Delivered,Amount:8} && _world.Waybills.Count(t=>t.Order==1 && t.Paid>0)==1,"same order once after two transfers");
                if(fresh)await Both(key+"-跨年送达");
                await Hit("jour:step");await Hit("jour:page2");
                Check(_world.Factories.Any(t=>t.Place==1 && t.Product==Goods.Tools && t.Input==7),"raw ore on production line");
                if(fresh)await Both(key+"-在制品");
                await Hit("jour:step");
                Check(_world.Manufacturing.Any(t=>t.Place==1 && t.Product==Goods.Tools && t.Output==6 && t.Waste==1),"tools made");
                if(fresh)await Both(key+"-工坊批次");
                await Hit("jour:page3");
                if(fresh)await Both(key+"-所有运单");
                await Hit("jour:step");await Hit("jour:step");
                Check(_world.ElapsedYears==3 && _world.RoadClosed(0,1,2),"mine still shut at 3");
                await Hit("jour:trade:gate");
                Check(!_world.RoadClosed(0,1,2),"reopened");
                await Hit("jour:step");await Hit("jour:step");await Hit("jour:step");
                var stock=_world.Inventory(1)!;
                Check(_world.ElapsedYears==6 && stock.RequestedTools==stock.UsedTools && stock.UsedTools==48,"port repairs caught up");
                if(fresh)await Both(key+"-复通");
                await Hit("jour:trade:town");
                Check(_tradePlace==2 && Area==1,"locate mine");
                GD.Print($"TRADE_VIEW_OK order={first.Id} ore=10/8 days=68/384 transfer=2 tool={stock.UsedTools} reload=True");
            }
            if(story.Map is StoryMap.Floodplain or StoryMap.Forest)
            {
                bool fire=story.Map==StoryMap.Forest;
                async Task Reach(int day)
                {
                    while(_world.Seconds<day*World.DaySeconds)await Hit("jour:step");
                    Check(_world.Seconds==day*World.DaySeconds,"missing rescue stop "+day);
                }
                await Reach(36);
                await Hit("jour:B");await Hit("jour:page3");
                Check(_world.Protection(1)?.Ready==true,"defence completed");
                if(fresh)await Both(key+"-提前设防");
                await Hit("jour:A");
                await Reach(fire?162:294);
                var c=_world.CrisisAt(1)!;
                Check(c is {Response:Response.Leaving,Active:true} && _followAid && _aidMode==1,"real evacuees");
                var camp=_towns.RefugePoint(c!);
                Check(camp.DistanceTo(VistaLand.Site(0))>70 && _land.Terrain!.At(camp)==0,"dry site beside road "+camp);
                Check(_towns.ShelterClear(c!,_land),"camp completely clear, evacuation road open");
                Check(_towns.RefugeAt(_towns.RefugeColumn(c!)) is {Mode:1},"residents can be selected");
                if(fresh)await Both(key+"-跟随撤离");
                await Reach(fire?180:312);
                Check(c!.InTransit>0 && _aidMode==2,"aid dispatched");
                var pos=_towns.AidPoint(c);
                Check(_towns.RefugeAt(pos) is {Mode:2},"relief is selectable");
                if(fresh)await Both(key+"-运来口粮");
                await Hit("close");await Paint();
                Click(MapPoint(pos));Flow(32);
                Check(_journalPage==2 && _aidMode==2 && _lens==Lens.Journal,"click support vehicle");
                await Reach(fire?192:324);
                Check(c.Received==c.Supplied && c.InTransit==0 && _aidMode==3,"signed at shelter");
                Check(_towns.RefugeAt(camp) is {Mode:3},"camp can be selected");
                if(fresh)await Both(key+"-营地");
                await Hit("jour:page0");await Hit("jour:aid:home");
                if(fresh)await Both(key+"-灾区");
                string same=_world.Digest();
                await Hit("jour:B");
                Check(_world.CrisisAt(1) is {Protected:true} other && other.People<c.People,"protected fewer residents");
                await Hit("jour:aid:home");
                if(fresh)await Both(key+"-防护对照");
                await Hit("jour:A");
                Check(same==_world.Digest(),"compare without edits");
                await Reach(fire?216:348);
                await Hit("jour:aid:home");
                _simTime=20;Flow(3);
                if(fresh)await Both(key+"-夜间救助");
                await Reach(fire?276:411);
                Check(c.Response==Response.Building && c.Paid>0,"rebuilding");
                if(fresh)await Both(key+"-重建");
                await Reach(fire?312:461);
                Check(!c.Active && _world.LocateResidents(1).Home==_world.Places[0].Population,"return from shelter");
                if(fresh)await Both(key+"-安置完成");
                if(!fire)
                {
                    await Reach(1460);
                    var second=_world.CrisisAt(1)!;
                    Check(second.Displaced>0 && second.Destination>=0 && Area==second.Destination,"repeated disaster relocation");
                    if(fresh)await Both(key+"-迁址");
                }
                await Hit("jour:page0");await Hit("jour:aid:rain");
                Check(_world.LocalRain(2,0)==36,"rainfall input");
                await Hit("jour:aid:stop");
                Check(_world.LocalRain(2,0)==0,"rainfall normal");
                GD.Print($"RESCUE_VIEW_OK scene={story.Map} site={camp} relocated={_world.CrisisAt(1)?.Displaced} shelter={c.Evacuated} delivery={c.Received} treated={c.Treated} expense={c.Paid}");
            }
            if(story.Chapter==7)await CheckVoyage(story,key,Hit,Both,Shot,Paint);
            await Hit("close");
            Check(_lens==Lens.None && _world.Paused,"live world paused after step");
            await Hit("watch");
            Check(_follow>=0 && _towns.Inspect(_follow)!=null,"live resident");
            if(fresh)await Shot(key+"-跟随");
            VistaKey(new InputEventKey{Keycode=Key.N,Pressed=true});
            Flow(7);Check(_lens==Lens.Journal,"return via key");
            var slot=Store.Save(_world,story.Name);
            Check(Store.Load(slot).Digest()==_world.Digest(),"save branch "+story.Name);
            GD.Print($"CHAPTER_VISIT map={story.Map} t={_world.Seconds} digest={_world.Digest()}");
            await Hit("jour:leave");
            Check(_world.Digest()==origin && _openingSky && !_surface && _activeSlot==null && Episode==null,"return to sky");
            if(card<Observation.Library.Count-1)await Hit("jour:gallery");
        }
        await Hit(PathOpening?"quickBay":"land");
        _world.Paused=true;
        await Hit("jour:journal");
        Check(_lens==Lens.Journal,"journal in ordinary game");
        await Both("90-日常世界");
        await Hit("jour:gallery");
        await Hit("jour:back");
        Check(_lens==Lens.Journal,"close gallery into saved lens");
        await CheckSavedPassage(Hit,Both);
        if(movie)await PassageClip(folder);
        GD.Print($"CHAPTER_CHECK_OK edition={World.EditionName} modes=100,125 stories={Observation.Library.Count} viewport={Size.X}x{Size.Y}");
    }

    private async Task ChapterClip(string folder)
    {
        var dir=Path.Combine(folder,"film");
        Directory.CreateDirectory(dir);
        BeginEpisode(Observation.Library.Count-1);
        var s=Episode!;
        const int frames=288;
        for(int i=0;i<frames;i++)
        {
            if(s.Story.Map==StoryMap.River)
            {
                if(i==28){ToNextScene();_journalPage=1;}
                if(i==72)SwitchEpisode(1);
                if(i==116){SwitchEpisode(0);ToNextScene();ToNextScene();}
                if(i==154){ToNextScene();CentreStory(10);}
                if(i==193)ToNextScene();
                if(i==213)ToNextScene();
                if(i==238){ToNextScene();FrameStory();}
            }
            if(s.Story.Map==StoryMap.Household)
            {
                if(i is 24 or 35 or 69 or 105 or 132 or 138 or 144 or 178 or 200 or 222 or 253)ToNextScene();
                if(i==148){_journalPage=1;VisitFamilySite(1,false);}
                if(i==167)SelectMember(_world.ChildrenOf(1).First());
                if(i==181)_journalPage=1;
                if(i==203)SelectMember(_world.Descendants(1).First(p=>p.Generation==3));
                if(i==255){SelectMember(_world.Person(1)!,true);VisitFamilySite(1,false);}
            }
            _world.Paused=true;
            if(s.Story.Map==StoryMap.Junction)
            {
                if(i==16)ToNextScene();
                if(i==21)ToNextScene();
                if(i==77)SwitchEpisode(1);
                if(i==251)_journalPage=1;
                if(i==269){ToNextScene();_journalPage=2;}
                if(i==279)ToNextScene();
                _world.Step(World.DaySeconds*(i<77?1:2));
            }
            else if(s.Story.Map is StoryMap.Floodplain or StoryMap.Forest)
            {
                if(i==12)ToNextScene();
                if(i==30)ToNextScene();
                if(i==47)ToNextScene();
                if(i==66)NextRescue();
                if(i==83)NextRescue();
                if(i==117)NextRescue();
                if(i==140)OpenRefuge(_world.CrisisAt(1)!,0);
                if(i==161){SwitchEpisode(1);OpenRefuge(_world.CrisisAt(1)!,0);}
                if(i==195){SwitchEpisode(0);ToNextScene();}
                if(i is 220 or 246 or 270)ToNextScene();
                _world.Step(World.DaySeconds*(i<47?1:i<140?1:2)/(i<47?9:i<140?2:3));
            }
            else _world.Step(World.DaySeconds*2);
            _simTime=i/18f;
            _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
            _pointer=new(-1,-1);_bulletinLife=0;
            AdvanceVista(1f/12);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            Check(image.SaveJpg(Path.Combine(dir,$"record-{i:000}.jpg"),.97f)==Error.Ok,"save viewport");
        }
        Check(Timeline.Copy(_world).Digest()==_world.Digest(),"film replay");
        GD.Print($"CHAPTER_CLIP_OK map={s.Story.Map} frames={frames} digest={_world.Digest()}");
        LeaveEpisode();
    }
}
