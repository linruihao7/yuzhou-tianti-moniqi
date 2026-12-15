using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IP=IceKit.Part;
using IV=IceKit.View;

public partial class Main
{
    private void IceDay(double day)=>_world.RunTo(Mission.Start+(long)Math.Round(day*World.DaySeconds));
    private async Task CheckIce(string folder,bool film,bool speed)
    {
        _archivePath=Path.Combine(_archivePath,"ice",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;
        string previous=_world.Digest();
        async Task Shot(string name)
        {
            await DockFrame();await DockFrame();
            if(IceOpen)
            {
                GD.Print($"ICE_VIEW {name} t={_world.Seconds} phase={Mission.Phase} focus={_iceFocus} "+_iceKit!.Check());
                foreach(var zone in _zones.Where(z=>z.Id.StartsWith("ice:")))
                    Check(zone.Rect.End.X<=Size.X&&zone.Rect.End.Y<=Size.Y&&VistaHit(zone.Rect.GetCenter())==zone.Id,"ice UI "+zone.Id);
            }
            await Capture(Path.Combine(folder,name+".png"));
        }
        await Shot("00-入口");await DockHit("ice:start");
        while(_icePreparing is {IsCompleted:false})await DockFrame();
        ReadyIce();await DockFrame();
        Check(IceOpen&&_iceViewport!.Size==size&&IceSide==0,"open "+_bulletin);
        if(speed){await IcePerformance(folder);return;}
        Check(Mission.Phase==IcePhase.Planned,"before proposal");
        await Shot("01-启程");
        string hash=_world.Digest();
        await DockHit("ice:ground");await Shot("02-先看地形");
        await DockHit("ice:atlas");await DockHit("ice:reader1");
        ChangeAccessSize(true);await Shot("03-尚未调查");ChangeAccessSize(false);
        Check(_world.Digest()==hash&&Mission.Reports.Count==0&&Mission.Decision(Mission.Owner).Site==0,"observer granted evidence");
        await DockHit("ice:follow");await DockHit("ice:next");
        Check(Mission.Phase==IcePhase.Reserved,"next event");
        IceDay(4);await Shot("04-装载");
        IceDay(39);await Shot("05-巡航");await DockHit("ice:system");await Shot("06-星系");
        Check(!IceOpen&&_sky.ChartVisible,"fleet on chart");
        await DockHit("ice:open");
        IceDay(80.4);await Shot("07-捕获");
        var kit=_iceKit!;
        kit.Sync(Mission,_world.Seconds,IceKit.View.Orbit,IP.Mother,zoom:3);
        await CheckOrbitFrame(_iceViewport!,Path.Combine(folder,"orbit-ice.png"));
        await DockFrame();
        if(size.X==1280)GD.Print("ICE_CHALLENGE "+kit.Challenge());
        IceDay(81.025);await DockFrame();
        Check(Mission.Separated&&kit.Has(IP.Probe)&&kit.Has(IP.Mother),"split");
        await DockHit("ice:part1");await Shot("08-分离");
        IceDay(81.15);await DockHit("ice:part2");await Shot("09-探测器");
        Vector2 pick=kit.HitPixel(IP.Probe)*Size/(Vector2)size;
        Check(pick.X>0&&VistaHit(pick)=="","probe visible "+pick);
        Click(pick);await DockFrame();
        Check(_iceFocus==IP.Probe&&kit.Pick(pick*(Vector2)size/Size)==IP.Probe,"probe triangle");
        IceDay(82.3);await DockHit("ice:orbit");await Shot("10-第一圈");
        IceDay(84.5);await DockHit("ice:mail");await Shot("11-传输");
        await DockHit("ice:atlas");await DockHit("ice:reader1");await Shot("12-未送达");
        Check(Mission.Reports.Any(r=>r.InTransit)&&Mission.Known(Mission.Owner,1,_world.Seconds)==null,"premature report");
        await DockHit("ice:flight");await DockHit("ice:part2");await DockHit("save");await DockHit("quick");await DockHit("close");
        var saved=_world.Digest();var serial=Mission.Probe;
        IceDay(90.75);await DockHit("ice:orbit");await Shot("13-覆盖");
        IceDay(91.45);await DockHit("ice:follow");await Shot("14-着陆器");
        IceDay(93.6);await Shot("15-下降");IceDay(94.5);await Shot("16-落点");
        Check(Mission.Landed>0&&Mission.Site==1,"no touchdown");
        IceDay(95.7);await Shot("17-出舱");
        IceDay(98.4);await Shot("18-绕坡");
        Check(_iceFocus==IP.Rover&&kit.Has(IP.Rover),"follow rover");
        await DockHit("ice:ground");await DockHit("ice:follow");
        IceDay(102.1);await Shot("19-取样");
        ChangeAccessSize(true);await Shot("19b-大字");ChangeAccessSize(false);
        IceDay(105.6);await Shot("20-折返");
        Check(Mission.OnRover>0&&Mission.Laboratory==0,"sample not in laboratory");
        await DockHit("ice:atlas");await DockHit("ice:reader1");await Shot("21-调查方");
        Check(Mission.Decision(Mission.Owner).Site==1,"normal choice "+Mission.Decision(Mission.Owner));
        await DockHit("ice:reader2");await Shot("22-合作方");
        Check(Mission.Decision(Mission.Ally).Site==0,"partner knowledge");
        await DockHit("ice:go1");IceDay(105.6);await DockHit("ice:atlas");await DockHit("ice:reader1");await Shot("23-断联");
        Check(Mission.Decision(Mission.Owner).Site==0&&Mission.Reports.All(r=>r.Decoded==0),"delayed choice");
        await DockHit("ice:mail");await DockHit("ice:reader0");await Shot("24-缓存");
        await DockHit("ice:relay");IceDay(118);await Shot("25-补发");
        Check(Mission.Decision(Mission.Owner).Site==1,"recovery");
        await DockHit("ice:routes");await Shot("26-航次");
        await DockHit("ice:go2");IceDay(95);await Shot("27-陡坡");
        Check(Mission.Phase==IcePhase.Wreck&&!Mission.Deployed,"wreck");
        await DockHit("ice:routes");await DockHit("ice:go3");
        for(int i=0;Mission.Phase!=IcePhase.Sampling&&!Mission.Finished&&i<400;i++)IceStep(_world,false);
        Check(Mission.Phase==IcePhase.Sampling&&Mission.Target==5,"asteroid");
        _world.RunTo(Mission.Since+(Mission.Due-Mission.Since)/2);await Shot("28-灰帆");
        await DockHit("ice:routes");await DockHit("ice:go4");IceDay(105);await DockHit("ice:mission");await Shot("29-考察员");
        IceDay(210);await Shot("30-返乡");Check(Mission.Crew is {Returned:>0},"crew home");
        await DockHit("ice:go0");IceDay(108.5);await Shot("31-卸样");
        IceDay(110);await Shot("32-升空");
        IceDay(121);await DockHit("ice:mission");await Shot("33-返航");
        IceDay(196);await Shot("34-交接");Check(Mission.Laboratory==0,"early assay");
        IceDay(198);await Shot("35-入库");
        Check(Mission.Laboratory==4&&Mission.Researched>0,"no returned sample");
        await DockHit("ice:home");await Shot("36-母城");
        Check(Landed&&_iceTown,"wrong location");await DockHit("ice:open");
        await DockHit("ice:exit");Check(_world.Digest()==previous&&_choosingStart,"restore original");
        await DockHit("save");await DockHit("read0");await DockHit("loadConfirmed");await Shot("37-读档");
        Check(IceOpen&&_iceFocus==IP.Probe&&Mission.Probe==serial&&_world.Digest()==saved,"restore probe");
        IceDay(198);Check(Mission.Laboratory==4,"restore outcome");
        if(size.X==1280)
        {
            var control=Timeline.Copy(_world);
            control.Step(100*World.YearSeconds);
            for(int i=0;i<100;i++)
            {
                _world.Step(World.YearSeconds);
                if(i%2==0)LeaveIce(false,true);else OpenIce();
                await DockFrame();
            }
            Check(control.Digest()==_world.Digest()&&control.AnnualDigests.SequenceEqual(_world.AnnualDigests),"observer affected world");
            GD.Print("ICE_CENTURY_OK cameras=100 digest="+control.Digest());
            await IceModelViews(folder);
        }
        GD.Print($"ICE_OK version={World.BuildVersion} pixels={size} fonts=100,125 slot=probe mouse=True split=True lab=4");
        if(film)await IceFilm(folder);
    }
    private async Task IceModelViews(string folder)
    {
        _iceTracks=IceHistories();SwitchIce(0,true);_hideHud=true;
        var k=_iceKit!;
        k.Turntable=true;
        foreach(var (day,part) in new[]{(79d,IP.Mother),(85d,IP.Probe),(93.95,IP.Lander),(102.1,IP.Rover),(110d,IP.Capsule)})
        {
            IceDay(day);SelectIce(part);
            for(int a=0;a<13;a++)
            {
                _iceTurn=new(a<8?a*Mathf.Tau/8:0,a==8?1.27f:a==9?-1.62f:0);
                k.Diagnostics(a==10?1:a==11?2:a==12?3:0);
                await DockFrame();await DockFrame();
                await Capture(Path.Combine(folder,$"结构-{(int)part}-{a:00}.png"));
            }
            k.Diagnostics(0);
        }
        k.Turntable=false;
        _hideHud=false;
    }
}
