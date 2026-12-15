using Cosmos.Core;
using Godot;
using System.IO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HP=HavenKit.Part;
using HV=HavenKit.View;

public partial class Main
{
    private void HavenDay(double d)=>_world.RunTo(CityLife.Start+(long)Math.Round(d*World.DaySeconds));
    private async Task CheckHaven(string folder,bool film,bool speed)
    {
        _archivePath=Path.Combine(_archivePath,"haven",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;string previous=_world.Digest();
        string[] labels=["入口","第一代","船票","登船","航行","星图","进港","到站","老站","安装","接通","碎银","远汐","试转","四级","舷窗","温室","大字","五级","换班","回岗","二代","出生","六级","供需","议会","七路","航班","星港","三代","祖居","生平","移居","矿湾","断件","求援","收信","停建","自治","缺修","候补","撤离","分居","恢复","重联","清欠","复窗","原线","读档","停机"];
        async Task Shot(int n)
        {
            string label=$"{n:00}-"+labels[n];
            await DockFrame();await DockFrame();
            if(HavenOpen)
            {
                var a=CityLife;
                GD.Print($"HAVEN_VIEW {label} t={_world.Seconds} side={HavenSide} person={_havenPerson} trip={_havenFlight} focus={_havenFocus} addr={_havenIndex} route={a.Route} births={a.Births} deaths={a.Deaths} aboard={a.InTransit} "+_havenKit!.Check());
                foreach(var zone in _zones.Where(z=>z.Id.StartsWith("hv:")))
                    Check(zone.Rect.Position.X>=0&&zone.Rect.Position.Y>=0&&zone.Rect.End.X<=Size.X&&zone.Rect.End.Y<=Size.Y&&VistaHit(zone.Rect.GetCenter())==zone.Id,"haven UI "+zone.Id);
            }
            await Capture(Path.Combine(folder,label+".png"));
        }
        async Task Hit(string action)=>await DockHit("hv:"+action);
        await Shot(0);await Hit("start");
        while(_havenPreparing is {IsCompleted:false})await DockFrame();
        ReadyHaven();await DockFrame();
        Check(HavenOpen&&HavenSide==0&&_havenViewport!.Size==size&&CityLife.Level==3,"open "+_bulletin);
        if(speed){await HavenPerformance(folder);return;}
        var k=_havenKit!;var a=CityLife;var id=a.Founder;
        await Shot(1);
        await Hit("ticket");await Shot(2);
        Check(Booking is {Id:1,Leg:HavenLeg.Reserved}&&Booking.Person==id,"first ticket");
        await Hit("next");await Shot(3);
        Check(Booking?.Leg==HavenLeg.Loading,"first boarding");
        HavenDay(3.2);await Shot(4);
        Check(a.InTransit==1&&a.Person(id)?.Location==-1&&k.Has(HP.Ship,0)&&!k.Has(HP.Person,0),"passenger duplicated");
        if(size.X==1280)GD.Print("HAVEN_CHALLENGE "+k.Challenge());
        await DockFrame();
        Vector2 click=k.HitPixel(HP.Ship,0)*Size/(Vector2)size;
        Check(click.X>0&&VistaHit(click)=="","triangle "+click+" "+VistaHit(click));
        Click(click);await DockFrame();
        Check(_havenFocus==HP.Ship&&_havenPage==HavenPage.Ticket&&Booking?.Id==1,"ship -> household");
        await DockHit("save");await DockHit("quick");await DockHit("close");
        string saved=_world.Digest();
        await Hit("chart");await Shot(5);
        Check(!HavenOpen&&_world.Digest()==saved,"chart changed family");
        Check(_sky.HavenShipPixel is {} pos&&pos.X>0&&pos.Y>0&&pos.X<Size.X&&pos.Y<Size.Y&&_sky.PickHaven(pos)==HP.Ship&&_sky.HavenIndex==0,"chart picking "+_sky.HavenShipPixel);
        GD.Print($"HAVEN_MAP t={_world.Seconds} serial={a.Flights[0].Vessel.Code} pixel={_sky.HavenShipPixel} passenger={id}");
        await Hit("open");HavenDay(5.8);await Shot(6);HavenDay(8.1);await Shot(7);
        Check(a.InTransit==0&&a.Person(id)?.Location==1&&a.Flights[0].Arrived>0,"arrival");
        await Hit("structure");await Shot(8);
        HavenDay(30.3);await Shot(9);HavenDay(60.3);await Shot(10);
        await Hit("port");await Hit("site/2");await Shot(11);
        HavenDay(90);await Hit("site/3");await Shot(12);
        await Hit("structure");await Shot(13);HavenDay(120);await Shot(14);
        Check(a.Level==4&&a.Capacity>0,"L4");
        await Hit("window");await Shot(15);
        await Hit("follow");await Shot(16);
        Check(k.Has(HP.Person,0)&&_havenPerson==id,"named resident");
        ChangeAccessSize(true);await Shot(17);ChangeAccessSize(false);
        await Hit("structure");HavenDay(240);await Shot(18);
        Check(a.Level==5,"L5");
        HavenDay(245);var commute=a.Traffic.First(t=>t.Type==HavenTrip.Commute&&t.Loaded);
        WatchHavenTicket(commute.Id);await Shot(19);
        int home=a.Person(commute.Person)!.Home;
        HavenDay(254);await Shot(20);
        Check(a.Person(commute.Person)!.Home==home&&a.Person(commute.Person)!.Location!=home,"commute changed home");
        HavenDay(365);await Hit("family");await Hit("who/"+a.Child);await Shot(21);
        await Hit("log");await Shot(22);
        Check(Relative is {Birthplace:1}&&a.Births==1,"orbit birth");
        HavenDay(390.6);await Hit("structure");await Shot(23);
        Check(a.Level==6&&a.Modules.Count==3,"L6");
        await Hit("port");await Shot(24);await Hit("council");await Shot(25);await Hit("route");await Shot(26);
        await Hit("dispatch");await Shot(27);await Hit("wide");await Shot(28);
        HavenDay(1095);string before=_world.Digest();
        await Hit("branch1");var b=CityLife;
        Check(!b.SpareSupply&&a.SpareSupply&&a.Id==b.Id&&_havenTracks![0].Digest()==before,"fork");
        await Hit("intervene");await Shot(34);
        HavenDay(1202);await Hit("council");await Shot(35);
        Check(b.Letters[^1] is {Adopted:0,Received:0},"instant pact");
        HavenDay(1207.5);await Shot(36);
        Check(b.Letters[^1] is {Adopted:0,Received:>0},"early vote");
        HavenDay(1381);await Hit("port");await Shot(37);
        Check(b.ExpansionPaused&&!b.MaintenanceDue,"shortage order");
        HavenDay(1390);await Hit("council");await Shot(38);Check(b.Autonomous,"missing council");
        HavenDay(1562);await Hit("structure");await Hit("window");await Shot(39);
        Check(b.MaintenanceDue&&b.Waiting>0,"missing maintenance");
        await Hit("trip/"+b.SuspendedFlight);
        Check(Booking is {Leg:HavenLeg.Cancelled,Parts:>0,Loaded:false}&&Booking.Id==b.SuspendedFlight,"sealed module to suspended parts flight");
        GD.Print($"HAVEN_WINDOW ticket={b.SuspendedFlight} cargo=cancelled loaded=False");
        await Hit("family");await Hit("who/"+b.Mate);await Shot(40);
        HavenDay(1660);await Hit("ticket");await Shot(41);
        Check(Booking is {Type:HavenTrip.Evacuate,Loaded:true}&&Booking.Person==b.Mate,"escape");
        HavenDay(1701);await Hit("family");await Shot(42);
        Check(Relative?.Location==3&&b.Person(id)?.Location==1,"family not split");
        HavenDay(3285);int debt=b.Unrepaired;
        await Hit("intervene");await Hit("set/Parts");await Shot(43);
        Check(b.Unrepaired==debt&&b.SpareSupply,"free repair");
        HavenDay(3370);await Hit("council");await Shot(44);
        Check(b.Cooperation&&!b.Autonomous,"reconnect");
        HavenDay(3730);await Hit("port");await Shot(45);HavenDay(5900);await Hit("structure");await Shot(46);
        long then=_world.Seconds;
        await Hit("branch0");await Shot(47);
        Check(_world.Seconds==then&&CityLife==a&&a.SpareSupply,"same day");
        HavenDay(8760);await Hit("family");await Hit("who/"+a.Grandchild);await Shot(29);
        Check(Relative?.Birthplace==1&&a.Births==2,"third generation");
        await Hit("home");await Shot(30);await Hit("kin");await DockFrame();
        Check(HavenOpen&&Relative?.Id==a.Grandchild,"return");
        HavenDay(15700);await Hit("who/"+id);await Hit("log");await Shot(31);
        Check(Relative is {Alive:false}&&_havenPerson==id,"dead founder changed");
        await Hit("family");await Hit("who/"+a.Grandchild);
        for(int j=0;j<1400&&_world.Seconds<a.Start+48*World.YearSeconds&&Relative?.Location!=-1;j++)
            _world.RunTo(NextHavenBoundary());
        await Hit("ticket");await Shot(32);
        Check(Booking is {Person:>0,To:2,Active:true}&&Booking.Person==a.Grandchild,"new home");
        _world.Step(20*World.DaySeconds);await Hit("family");await Shot(33);
        Check(Relative is {Home:2,Location:2}&&Relative.Id==a.Grandchild,"third generation moved");
        await Hit("exit");
        Check(_world.Digest()==previous&&_choosingStart,"original lost");
        await DockHit("save");await DockHit("read0");await DockHit("loadConfirmed");await Shot(48);
        Check(HavenOpen&&_havenFocus==HP.Ship&&_havenPerson==id&&Booking?.Id==1&&_world.Digest()==saved,"ticket restore");
        HavenDay(510);await Hit("intervene");await Hit("set/Life");HavenDay(600);await Shot(49);
        Check(!CityLife.Life&&CityLife.Capacity<a.Capacity,"life support");
        if(size.X==1280)
        {
            await Hit("set/Life");
            var compare=Timeline.Copy(_world);compare.Step(100*World.YearSeconds);
            for(int i=0;i<100;i++)
            {
                _world.Step(World.YearSeconds);
                if(i%2==0)LeaveHaven(false,true);else OpenHaven();
                await DockFrame();
            }
            Check(compare.Digest()==_world.Digest()&&compare.AnnualDigests.SequenceEqual(_world.AnnualDigests),"camera changed history");
            GD.Print("HAVEN_CENTURY_OK cameras=100 digest="+compare.Digest());
            await HavenViews(folder);
            if(film)await HavenFilm(folder);
        }
        GD.Print($"HAVEN_OK version={World.BuildVersion} pixels={size} fonts=100,125 slot=passenger mouse=True generations=3 sides=2");
    }
    private async Task HavenViews(string folder)
    {
        var k=_havenKit!;
        _havenPark=Park();_havenTracks=HavenHistories();SwitchHaven(0,true);
        k.Turntable=true;_hideHud=true;
        int plate=0;
        foreach(var (day,p,index) in new (double,HP,int)[]{
            (3,HP.Ship,0),(94,HP.Ship,8),(121,HP.City,0),(241,HP.City,0),(413,HP.City,0),
            (413,HP.Module,0),(413,HP.Module,1),(413,HP.Module,2),(413,HP.Window,0),(413,HP.Person,0),
            (413,HP.Berth,0),(413,HP.Site,2),(413,HP.Store,2),(413,HP.Landmark,2),
            (413,HP.Site,3),(413,HP.Store,3),(413,HP.Landmark,3)})
        {
            plate++;HavenDay(day);HavenCamera(p,index);await DockFrame();
            for(int angle=0;angle<13;angle++)
            {
                _havenTurn=new(angle<8?angle*Mathf.Tau/8:0,angle==8?1.4f:angle==9?-1.49f:0);
                k.Diagnostics(angle==10?1:angle==11?2:angle==12?3:0);
                await DockFrame();await DockFrame();
                Check(k.Has(p,index),"missing model "+p+index+" day "+day);
                await Capture(Path.Combine(folder,$"结构-{plate}-{angle:00}.png"));
            }
            k.Diagnostics(0);
            if(plate==5)
            {
                for(int style=0;style<6;style++)
                {
                    k.StylePreview=style;_havenTurn=new(.25f,.18f);
                    for(int half=0;half<2;half++)
                    {
                        k.Diagnostics(half*3);
                        await DockFrame();await DockFrame();
                        await Capture(Path.Combine(folder,$"造型-{style}-{half}.png"));
                    }
                }
                k.StylePreview=-1;k.Diagnostics(0);
            }
        }
        k.Turntable=false;_hideHud=false;
    }
}
