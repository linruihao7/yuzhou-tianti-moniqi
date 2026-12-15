using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;

public partial class Main
{
    private const long DockDay=World.DaySeconds;
    private void ToDay(double day)=>_world.RunTo(Port.ProposedAt+(long)Math.Round(DockDay*day));
    private async Task DockFrame()
    {
        RefreshScene();
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
    }
    private async Task DockHit(string zone)
    {
        await DockFrame();
        Check(_zones.Any(z=>z.Id==zone),"missing "+zone+" "+_lens+" "+_world.Seconds+" "+_bulletin);
        var p=Spot(zone);Check(VistaHit(p)==zone,"overlap "+zone+" "+p);
        Click(p);_pointer=new(-1,-1);await DockFrame();
    }
    private async Task CheckStation(string folder,bool film,bool speed)
    {
        _archivePath=Path.Combine(_archivePath,"dock",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;
        string initial=_world.Digest();
        async Task Shot(string name)
        {
            await DockFrame();await DockFrame();
            if(AtStation)GD.Print($"STATION_VIEW {name} "+_sky.DockModel!.Check());
            await Capture(Path.Combine(folder,name+".png"));
        }
        await Shot("00-入口");
        await DockHit("st:start");
        while(_buildingStation is {IsCompleted:false})await DockFrame();
        ReadyStation();await DockFrame();
        Check(AtStation && _sky.GlobePixels==size,"no station "+_bulletin);
        var home=Port.ProposedAt;
        var identity=Port.Id;
        GD.Print($"STATION_START port={identity.Code} start={home} now={_world.Seconds} style={Port.Style} level={Port.Level}");
        if(speed){await StationPerformance(folder);return;}
        Check(Port.Level==3 && !SelectedModule.Installed && PartFlight?.Missed>0,"missing last cargo");
        var hash=_world.Digest();
        await Shot("01-空接口");
        ChangeAccessSize(true);await Shot("02-大字");
        foreach(var zone in _zones.Where(z=>z.Id.StartsWith("st:")))
            Check(zone.Rect.End.X<=Size.X && zone.Rect.End.Y<=Size.Y && VistaHit(zone.Rect.GetCenter())==zone.Id,"station UI "+zone.Id);
        ChangeAccessSize(false);
        await DockHit("st:book");await Shot("02b-出资");await DockHit("st:book");
        await DockHit("st:part6");
        _telescope=new(1.98f,-.27f);await Shot("03-温室接口");
        var q=_sky.StationPixel(6);
        bool found=false;
        for(int r=0;r<=80 && !found;r+=2)for(int j=0;j<30&&!found;j++)
        {
            var p=q+Vector2.Right.Rotated(j*Mathf.Tau/30)*r;
            if(VistaHit(p)!=""||_sky.PickContact(p)!=DockKey || _sky.StationHit!=6)continue;
            _stationSelection=1;
            Click(p);found=_stationSelection==6;
        }
        Check(found,"empty port picking "+q);
        await DockHit("st:factory");await Shot("04-始发工厂");
        Check(Landed && _groundOrder?.Part==StationPart.Greenhouse && _groundOrder.Source.Region==Area,"factory");
        await DockHit("st:return");
        Check(AtStation && _stationSelection==6 && _world.Digest()==hash,"return to hatch");
        await DockHit("st:tab2");
        var person=Port.Crew[0];
        await DockHit("st:part"+StationKit.WorkerId(person.PersonId));await Shot("05-在岗");
        await DockHit("st:family");await Shot("06-家乡");await DockHit("st:return");
        await DockHit("st:tab0");await DockHit("st:part6");await DockHit("st:frame");
        await DockHit("st:branch0");ToDay(55);await DockFrame();await Shot("07-如期");
        await DockHit("st:branch1");
        Check(Port.Id==identity && !Port.Part(StationPart.Greenhouse).Active,"same-day branches");
        await DockHit("st:jump");
        ToDay(61);await DockHit("st:ship");await Shot("08-补发");
        ToDay(63.25);await Shot("09-接近");
        ToDay(63.75);await Shot("10-对准");
        ToDay(64.2);await Shot("11-锁定");
        Check(PartFlight?.Phase==StationPhase.Locked && PartFlight.Cargo>0,"lock");
        await DockHit("save");await DockHit("quick");await DockHit("close");
        var saved=_world.Digest();
        ToDay(64.8);await Shot("12-卸货");
        await DockHit("st:frame");ToDay(65.9);await Shot("13-伸展");
        ToDay(67.1);await Shot("14-装配");
        ToDay(68.7);await Shot("15-试运");
        ToDay(70);await Shot("16-温室");
        Check(Port.Level==3 && Port.OpenedAt>0 && Port.Part(StationPart.Greenhouse).Active,"open");
        await DockHit("st:part2");await DockHit("st:isolate");await Shot("17-隔离");
        Check(!SelectedModule.Active && Port.Part(StationPart.Telescope).Active,"sealed one zone");
        await DockHit("st:isolate");
        Check(SelectedModule.Active,"repair");
        await DockHit("st:frame");
        if(size.X==1280)await DockBoard(folder);
        await DockHit("st:system");await Shot("18-普通星空");
        Check(!SurveyOpen && _sky.SkyModels>0,"normal map");
        await DockHit("st:return");
        await DockHit("st:branch2");
        ToDay(190);await Shot("19-停供");
        ToDay(368);await Shot("20-封存");
        Check(Port.Abandoned && Port.OnDuty==0 && Port.InTransit==0,"closed "+_world.StationReason);
        await DockHit("st:branch3");ToDay(6.25);await Shot("21-排队");
        Check(Port.Trips.Any(t=>t.Phase==StationPhase.Queued),"two competing ships");
        ToDay(14);await Shot("22-单舱");ToDay(30);await Shot("23-组合");
                ToDay(54);await DockHit("st:part3");await Shot("23b-测距");await DockHit("st:frame");
        ToDay(184);await Shot("24-轮班");Check(Port.Crew[0].Returned>0,"crew returns");
        await DockHit("st:home");
        Check(_world.Digest()==initial&&_choosingStart,"restore origin");
        await DockHit("save");await DockHit("read0");await DockHit("loadConfirmed");
        Check(AtStation && saved==_world.Digest() && PartFlight?.Phase==StationPhase.Locked,"load before delivery");
        ToDay(70);await Shot("25-读档续装");
        Check(Port.OpenedAt>0&&Port.Id==identity,"reload final");
        if(size.X==1280)
        {
            var control=Timeline.Copy(_world);
            control.Step(100*World.YearSeconds);
            for(int i=0;i<100;i++)
            {
                _world.Step(World.YearSeconds);
                if(i%2==0)CloseSurvey(true);else EnterStation(6);
                await DockFrame();
            }
            Check(control.Digest()==_world.Digest() && control.AnnualDigests.SequenceEqual(_world.AnnualDigests),"changed by observing");
            GD.Print("STATION_CENTURY_OK cameras=100 digest="+control.Digest());
        }
        GD.Print($"STATION_OK version={World.BuildVersion} pixels={size} fonts=100,125 slot=6 mouse=True queue=True graduate=3");
        if(film)await StationMovie(folder);
    }

    private async Task DockBoard(string folder)
    {
        var kit=_sky.DockModel!;
        string digest=_world.Digest();
        async Task Save(string label)
        {
            await DockFrame();await DockFrame();_sky.DockModel!.Check();
            await Capture(Path.Combine(folder,label+".png"));
        }
        _hideHud=true;
        for(int i=0;i<10;i++)
        {
            _telescope=i<8?new(i*Mathf.Pi/4,-.24f):new(0,i==8?-1.54f:1.54f);
            await Save($"结构-{i:00}");
        }
        _telescope=new(.67f,-.49f);
        for(int j=1;j<=2;j++){kit.Diagnostics(j);await Save(j==1?"深度":"线框");}
        kit.Diagnostics(0);
        for(int design=0;design<6;design++)
        {
            _stationStyle=design;
            for(int level=1;level<=6;level++)
            {
                _stationModel=level;await Save($"样件-{design}-{level}");
                if(level==3)
                {
                    _sky.DockModel!.Diagnostics(3);await Save($"轮廓-{design}");_sky.DockModel!.Diagnostics(0);
                }
            }
        }
        _stationModel=0;_hideHud=false;await DockFrame();
        Check(digest==_world.Digest(),"preview changed station");
        GD.Print("STATION_MESH_OK turn=10 designs=36 unpainted=6");
    }
}
