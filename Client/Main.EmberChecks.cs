using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private void EmberYear(double year)=>_world.RunTo(Beacon.Start+(long)(year*World.YearSeconds));
    private void EmberAwait(Func<bool> done,double limit)
    {
        var end=Beacon.Start+(long)(World.YearSeconds*limit);
        while(!done()&&_world.Seconds<end)
        {
            long prev=_world.Seconds;
            _world.RunTo(Math.Max(prev+1,Math.Min(end,Math.Min(_world.NextEmberEvent,prev+World.YearSeconds))));
            Check(_world.Seconds>prev,"ember clock stalled");
        }
        Check(done(),"ember event not reached by "+limit);
    }
    private async Task CheckEmber(string folder,string[] args)
    {
        _archivePath=Path.Combine(_archivePath,"ember",Guid.NewGuid().ToString("N"));_store=null;
        Directory.CreateDirectory(folder);
        if(args.Any(x=>x is "--ember-speed" or "--ember-long" or "--ember-stress"))
        {await EmberPerformance(folder,args);return;}
        var size=GetWindow().Size;string previous=_world.Digest();
        async Task Shot(string label)
        {
            await DockFrame();await DockFrame();
            foreach(var z in _zones.Where(z=>z.Id.StartsWith("em:")))
                Check(z.Rect.Position.X>=0&&z.Rect.Position.Y>=0&&z.Rect.End.X<=Size.X&&z.Rect.End.Y<=Size.Y&&VistaHit(z.Rect.GetCenter())==z.Id,"ember UI "+z.Id);
            if(EmberOpen)GD.Print($"EMBER_VIEW {label} t={_world.Seconds} side={EmberSide} eye={_emberLens.Eye}/{_emberLens.Part}/{_emberLens.Index} online={Beacon.Online} output={Beacon.Output} travellers={Beacon.Travellers} "+_emberKit!.Check());
            await Capture(Path.Combine(folder,label+".png"));
        }
        async Task Hit(string action)
        {
            await DockHit("em:"+action);
            for(int i=0;_emberUntil>0&&i<900;i++){RunEmberJump();await DockFrame();}
            Check(_emberUntil==0,"ember jump "+action);
        }
        await Shot("00-入口");await Hit("start");
        while(_emberPreparing is {IsCompleted:false})await DockFrame();
        ReadyEmber();await DockFrame();
        Check(EmberOpen&&EmberSide==3&&_emberPort!.Size==size,"ember start "+_bulletin);
        var k=_emberKit!;var p=Beacon;var reference=Timeline.Copy(_world);
        await Shot("01-初见");await Hit("next");await Hit("tab/4");await Shot("02-议会");
        Check(p.Decision==3,"policy");
        await Hit("more");await Shot("03-备选案");await Hit("tab/1");
        EmberAwait(()=>p.Builders[0].Active,1);
        await Hit("go/Close/Builder/0");
        var legs=new HashSet<EmberLeg>();
        while(p.FirstPower==0&&_world.Seconds<p.Start+World.YearSeconds)
        {
            if(legs.Add(p.Builders[0].Leg))await Shot("04-"+p.Builders[0].Leg);
            _world.RunTo(_world.NextEmberEvent);
        }
        Check(legs.Contains(EmberLeg.Assemble)&&legs.Contains(EmberLeg.Lock)&&p.FirstPower>0,"assembly "+string.Join(',',legs));
        await Hit("go/Close/Collector/0");await Shot("05-并网");await Hit("more");await Shot("06-输电");
        var id=p.Collectors[0].Id;
        await Hit("go/System/Star");EmberYear(1);await Shot("07-轨道弧");
        await Hit("tab/2");await Hit("go/Close/Scout/0");await Shot("08-探路");
        EmberYear(5);await Hit("go/System/Star");await Shot("09-环带");
        await Hit("go/Galaxy/Star");await Hit("guides");await Shot("10-航线");await Hit("guides");
        EmberYear(15);await Hit("go/System/Star");await Shot("11-戴森群");
        _emberLens=_emberLens with{Spin=new(.15f,1.55f)};await Shot("12-极区");
        _emberLens=_emberLens with{Spin=new(.11f,-.24f)};await Shot("13-掠视");
        await Hit("tab/0");await Hit("go/Close/Collector/0");await Shot("14-单板");
        var pos=k.HitPixel(EP.Collector,0);Check(pos.X>=0&&k.Pick(pos)==EP.Collector&&k.LastIndex==0,"collector picking "+pos);
        var fix=k.Anchor(EP.Collector);var close=_emberLens;
        await Hit("go/Orbit/Collector/0");await Shot("15-镜间");await Hit("back");
        Check(_emberLens==close&&fix.DistanceTo(k.Anchor(EP.Collector))<.01f&&p.Collectors[0].Id==id,"collector continuity");
        var levels=new HashSet<int>();
        for(int cycle=0;cycle<2;cycle++)
        {
            foreach(var mode in new[]{EV.Galaxy,EV.System,EV.Orbit,EV.Close,EV.Orbit,EV.System,EV.Galaxy})
            {
                _emberLens=close with{Eye=mode,Range=mode==EV.Galaxy?3f:mode==EV.System?1.3f:1};
                await DockFrame();
                int lod=k.Lod(EP.Collector);
                Check(lod>=0&&p.Collectors[0].Id==id&&fix.DistanceTo(k.Anchor(EP.Collector))<.01f,"LOD continuity");
                levels.Add(lod);
            }
        }
        foreach(float scale in new[]{1f,2f,3.9f,2f,1f})
        {
            _emberLens=close with{Eye=EV.Orbit,Range=scale};await DockFrame();
            levels.Add(k.Lod(EP.Collector));Check(fix.DistanceTo(k.Anchor(EP.Collector))<.01f,"orbit anchor shift");
        }
        foreach(float scale in new[]{1.3f,1f,.62f,.38f,.62f,1f,1.3f})
        {
            _emberLens=close with{Eye=EV.System,Range=scale};await DockFrame();
            levels.Add(k.Lod(EP.Collector));Check(fix.DistanceTo(k.Anchor(EP.Collector))<.01f,"system anchor shift");
        }
        _emberLens=close;await DockFrame();
        Check(levels.SetEquals([0,1,2]),"LOD coverage "+string.Join(',',levels));
        GD.Print($"EMBER_ZOOM changes=26 levels={string.Join(',',levels.Order())} id={id} same=True");
        await Hit("chart");await Shot("16-母星星图");
        var chart=_sky.EmberChartProbe();
        Check(chart.X>=0&&_sky.PickEmber(chart)>=0,"chart probe "+chart);
        Click(chart);await DockFrame();Check(EmberOpen&&_emberLens.Part==EP.Collector,"pick from system "+chart);
        await Hit("go/Orbit/Home");await Shot("17-母星轨道");await Hit("go/Close/Dock/0");await Shot("18-码头");
        await Hit("tab/2");await Hit("go/Close/Ark/0");await Hit("follow");await Shot("19-方舟");
        Check(_emberFollow&&_emberLens.Part==EP.Ark&&p.Ark is {Active:true},"follow ark");
        await Hit("follow");await Hit("more");await Shot("20-家族");
        _emberLens=_emberLens with{Spin=new(.35f,.18f),Range=1.04f,Shift=new(.02f,.01f)};
        var saved=_world.Digest();var title=EmberSaveTitle();
        await DockHit("save");await DockHit("quick");await DockHit("close");
        foreach(int i in new[]{1,2,4,0})
        {
            await Hit("line/"+i);Check(EmberSide==i&&_world.Seconds==p.Start,"other history "+i);
            await Hit("mark/1");await Hit("mark/10");await Hit("plus/10");
            Check(i switch{1=>Beacon.Online>0&&Beacon.Ark==null,2=>Beacon.Collectors.Count==0&&Beacon.Ark!=null,
                4=>Beacon.Ark==null&&Beacon.Collectors.Count==0,_=>Beacon.Choices.Count>0},"independent history "+i);
            if(i==2){await Hit("tab/2");await Hit("go/Close/Ark/0");}
            else if(i==0||i==4)await Hit("tab/4");
            await Shot("21-历史"+i);
            if(i==1)
            {
                await Hit("tab/1");await Hit("more");await Hit("set/Receiver/0");await Hit("plus/1");
                Check(Beacon.Output==0&&Beacon.Collectors.Count>0,"power not disconnected");
                await Shot("22-停收");await Hit("set/Receiver/1");await Hit("plus/1");Check(Beacon.Output>0,"receiver");
                EmberLook(EV.Close,EP.Dock);_hideHud=true;
                bool light=false,night=false;
                for(int day=0;day<365&&!(night&&light);day++)
                {
                    EmberYear(22+day/365d);await DockFrame();
                    if(k.DockEclipse&&!night){night=true;await Shot("22-入影");}
                    if(!k.DockEclipse&&!light){light=true;await Shot("22-日照");}
                }
                _hideHud=false;Check(light&&night,"quay eclipse");
            }
        }
        await Hit("line/3");Check(_world.Digest()==saved&&EmberSaveTitle()==title,"history contamination");
        EmberYear(41);await Hit("tab/1");await Shot("23-停修");
        EmberYear(65);await Hit("tab/5");await Hit("go/Ground/Colony/0");await Shot("24-远方城市");
        Check(p.Offline>0&&p.Reconnected==0,"offline");await Hit("tab/6");await Shot("25-失联");
        await Hit("more");await Shot("26-信箱");
        EmberYear(102);await Hit("tab/5");await Hit("more");await Shot("27-重联");
        Check(p.Reconnected-p.Offline==49*World.YearSeconds&&p.Trades.Count>0,"reconnected");
        if(p.Freighter!=null){await Hit("more");await Hit("go/Close/Freighter/0");await Shot("28-商船");}
        EmberAwait(()=>p.Dock.Dark>0,120);await Hit("tab/3");await Hit("go/Close/Ruin/0");await Shot("29-熄灯");
        Check(p.Extinct>0&&!_world.CanSetEmber(EmberControl.Legacy,1),"legacy too early");
        if(size.X==1280)await EmberViews(folder,true);
        EmberAwait(()=>p.Dock.Found>0,140);await Shot("30-发现");
        await Hit("mark/250");Check(p.Dock.Surveyed>0&&_world.Seconds==p.Dock.Surveyed,"stop at survey");await Shot("31-勘查");
        await Hit("set/Legacy/3");await Hit("next");await Shot("32-重光");
        Check(p.Dock.Relit>0&&p.Dock.Online&&p.Dock.Builder!=p.Dock.Operator,"relight");
        await Hit("go/Close/Dock/0");await Hit("more");await Shot("33-溯源");
        _emberLens=_emberLens with{Spin=new(.71f,.19f)};var dock=_emberLens;
        await Hit("go/Ground/Mine/0");await Shot("34-矿山");await Hit("back");Check(dock==_emberLens,"back to quay");
        await Hit("go/Ground/Home");await Shot("35-旧城");await Hit("tab/7");await Shot("36-年表");
        ChangeAccessSize(true);
        for(int i=0;i<8;i++){await Hit("tab/"+i);await Shot("37-大字"+i);}
        ChangeAccessSize(false);await Hit("tab/0");
        if(size.X==1280)await EmberViews(folder);
        await Hit("exit");Check(_world.Digest()==previous&&_choosingStart,"return to parked world");
        await DockHit("save");await DockHit("read0");await DockHit("loadConfirmed");await Shot("38-续航");
        Check(EmberOpen&&EmberSaveTitle()==title&&_world.Digest()==saved,"archive camera");
        if(size.X==1280)
        {
            await EmberObserver(folder,reference);
            if(args.Contains("--ember-film"))await EmberFilm(folder);
        }
        GD.Print($"EMBER_OK version={World.BuildVersion} pixels={size} fonts=100,125 slot=ark mouse=True scales=5 sides=5");
    }
}
