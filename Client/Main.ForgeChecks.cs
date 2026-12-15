using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FP=ForgeKit.Part;
using FV=ForgeKit.View;

public partial class Main
{
    private void ForgeDay(double day)=>_world.RunTo(Works.Start+(long)Math.Round(World.DaySeconds*day));
    private async Task CheckForge(string folder,bool film,bool speed)
    {
        _archivePath=Path.Combine(_archivePath,"forge",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;
        string previous=_world.Digest();
        async Task Shot(string label)
        {
            await DockFrame();await DockFrame();
            if(ForgeOpen)
            {
                GD.Print($"FORGE_VIEW {label} t={_world.Seconds} phase={Works.Phase} focus={_forgeFocus} index={_forgeIndex} "+_forgeKit!.Check());
                foreach(var zone in _zones.Where(z=>z.Id.StartsWith("fg:")))
                    Check(zone.Rect.Position.X>=0&&zone.Rect.Position.Y>=0&&zone.Rect.End.X<=Size.X&&zone.Rect.End.Y<=Size.Y&&VistaHit(zone.Rect.GetCenter())==zone.Id,"forge UI "+zone.Id);
            }
            await Capture(Path.Combine(folder,label+".png"));
        }
        await Shot("00-入口");await DockHit("fg:start");
        while(_forgePreparing is {IsCompleted:false})await DockFrame();
        ReadyForge();await DockFrame();
        Check(ForgeOpen&&ForgeSide==0&&_forgeViewport!.Size==size&&Works.Phase==ForgePhase.Planned,"open "+_bulletin);
        if(speed){await ForgePerformance(folder);return;}
        var k=_forgeKit!;
        var first=Works.Hull;
        await Shot("01-矿源");string initial=_world.Digest();
        await DockHit("fg:trace");await Shot("02-立项");
        await DockHit("fg:mine");await Shot("03-矿脊");
        Check(_world.Digest()==initial,"looking changed mine");
        await DockHit("fg:follow");await DockHit("fg:next");
        Check(Works.Phase==ForgePhase.Reserved,"first allocation");
        ForgeDay(8.2);await Shot("04-扎根");
        ForgeDay(16.2);await Shot("05-开采");
        ChangeAccessSize(true);await Shot("06-大字");ChangeAccessSize(false);
        Check(Works.Extracted>0&&Works.Mining&&k.Has(FP.Mine),"extraction");
        await DockHit("fg:energy");await DockHit("fg:focusSolar");await Shot("07-集光");
        ForgeDay(20);await DockHit("fg:focusFuel");await Shot("08-加注站");
        await DockHit("fg:follow");ForgeDay(21.6);await Shot("09-装货");
        ForgeDay(28.8);await Shot("10-航行");
        Check(Works.Transit==10&&k.Has(FP.Ferry)&&k.Has(FP.Depot),"real loaded ship");
        k.Sync(_world,ForgeKit.View.Orbit,FP.Ferry,zoom:3.2f);
        await CheckOrbitFrame(_forgeViewport!,Path.Combine(folder,"orbit-forge.png"));
        await DockFrame();
        if(size.X==1280)GD.Print("FORGE_CHALLENGE "+k.Challenge());
        await DockFrame();
        Vector2 pick=k.HitPixel(FP.Ferry)*Size/(Vector2)size;
        Check(pick.X>0&&VistaHit(pick)=="","click visible hull "+pick);
        Click(pick);await DockFrame();
        Check(_forgeFocus==FP.Ferry&&_forgePage==ForgePage.Fleet&&k.Pick(pick*(Vector2)size/Size)==FP.Ferry,"triangle hit");
        await Shot("11-运单");
        await DockHit("save");await DockHit("quick");await DockHit("close");
        string saved=_world.Digest();
        await DockHit("fg:system");await Shot("12-星系");
        Check(_sky.ForgeShipPixel is {} pos&&pos.X>0&&pos.Y>0&&_sky.PickForge(pos)==FP.Ferry,"galaxy picking");
        Check(!ForgeOpen&&_world.Digest()==saved,"chart changed world");
        GD.Print($"FORGE_MAP time={_world.Seconds} serial={Works.Ships[0].Vessel.Code} screen={_sky.ForgeShipPixel}");
        await DockHit("fg:open");ForgeDay(36);await Shot("13-接近");
        ForgeDay(37.6);await Shot("14-锁定");ForgeDay(39);await Shot("15-卸货");
        ForgeDay(40.15);await Shot("16-入仓");
        Check(Works.Stored==10&&Works.Transit==0,"missing unload");
        ForgeDay(42);await Shot("17-分离炉");
        await DockHit("fg:trace");ForgeDay(44);await Shot("18-金属");
        Check(Works.Metal==6&&Works.Tailings==4&&Works.Extracted==10,"metals");
        await DockHit("fg:follow");
        int n=19;
        foreach(var (day,name) in new[]{(45.2,"坯料"),(46.4,"龙骨"),(47.3,"船身"),(48.5,"动力"),(49.75,"货舱"),(50.7,"舾装"),(53.4,"试航")})
        {
            ForgeDay(day);await Shot($"{n++:00}-"+name);
        }
        ForgeDay(55.1);Check(Works.Hull==first&&Works.Build==6,"changed registry");
        await DockHit("fg:focusHull");await DockHit("fg:piece");await Shot("26-反查");
        Check(ForgeLot?.Mine==Works.Mine&&ForgeLot?.Id==Works.Pieces[1].Batch,"hull provenance");
        await DockHit("fg:mine");await Shot("27-回矿场");
        await DockHit("fg:branch1");await Shot("28-余矿耗尽");
        Check(Works.Evacuated&&Works.Extracted==10&&Works.Batches.Sum(b=>b.Requested)==16,"limited reserve");
        ForgeDay(97);await Shot("29-封矿");await DockHit("fg:from");await Shot("30-未完工");
        Check(Works.Build<6&&Works.Phase==ForgePhase.Exhausted,"empty mine launched vessel");
        await DockHit("fg:branch0");await Shot("31-交付");
        Check(Works.Ground==3&&Works.Hull==first&&Works.Phase==ForgePhase.Complete,"workshop tools");
        await DockHit("fg:home");await Shot("32-母城");Check(Landed,"back to workshop");
        await DockHit("fg:open");await DockHit("fg:stories");await Shot("33-场景");
        await DockHit("fg:story2");ForgeDay(17.4);await Shot("34-碎银");
        ForgeDay(24.6);await Shot("35-离表");ForgeDay(26.35);await Shot("36-转运");
        Check(Works.Platform>0,"empty relay");
        ForgeDay(90);await DockHit("fg:from");await Shot("37-碎银造船");
        await DockHit("fg:stories");await DockHit("fg:story3");
        ForgeDay(21);await DockHit("fg:focusLift");await Shot("38-电梯");
        SelectForge(FP.Climber);await Shot("39-爬升器");
        var position=Works.LiftSteps;var cargo=Works.LiftCargo;
        await DockHit("fg:services");await DockHit("fg:togglePower");
        ForgeDay(28);await Shot("40-停电");
        Check(!Works.Powered&&Works.LiftSteps==position&&cargo==10&&Works.LiftCargo==cargo,"elevator drift");
        await DockHit("fg:togglePower");ForgeDay(31);await Shot("41-复电");
        Check(Works.LiftCargo==0&&Works.LiftSteps!=position,"elevator hold");
        await DockHit("fg:stories");await DockHit("fg:story4");
        ForgeDay(36.6);ForgeCamera(FP.Port);await Shot("42-排队");
        Check(Works is {Queue:24,Active:32,Berths:8}&&Works.Modules.Count==128,"wrong traffic");
        Check(Enumerable.Range(0,32).All(i=>k.Has(FP.Ship,i))&&Enumerable.Range(0,128).All(i=>k.Has(FP.Module,i)),"missing vehicles");
        await DockHit("fg:fleet");await DockHit("fg:more");await DockHit("fg:ship9");await Shot("43-跟船");
        Check(_forgeIndex==9&&_forgeFocus==FP.Ship,"index");
        ForgeDay(45.5);await DockHit("fg:watch");ForgeCamera(FP.Port);await Shot("44-八泊位");
        await DockHit("fg:wide");await Shot("45-货港全景");
        ForgeDay(125);await DockHit("fg:near");await Shot("46-歇港");
        Check(Works.Active==0&&Works.Queue==0,"decorative loops");
        await DockHit("fg:exit");
        Check(_world.Digest()==previous&&_choosingStart,"original lost");
        await DockHit("save");await DockHit("read0");await DockHit("loadConfirmed");await Shot("47-读档");
        Check(ForgeOpen&&_forgeFocus==FP.Ferry&&Works.Hull==first&&_world.Digest()==saved,"restore shipment");
        await DockHit("fg:services");await DockHit("fg:toggleEngine");
        ForgeDay(56);ForgeCamera(FP.Yard);await Shot("48-缺件");
        Check(Works.Build==2&&Works.TrialAt==0,"engine missing");
        await DockHit("fg:toggleEngine");ForgeDay(120);await Shot("49-复工");
        Check(Works.Build==6&&Works.Hull==first,"resume construction");
        if(size.X==1280)
        {
            var compare=Timeline.Copy(_world);compare.Step(100*World.YearSeconds);
            for(int i=0;i<100;i++)
            {
                _world.Step(World.YearSeconds);
                if(i%2==0)LeaveForge(false,true);else OpenForge();
                await DockFrame();
            }
            Check(compare.Digest()==_world.Digest()&&compare.AnnualDigests.SequenceEqual(_world.AnnualDigests),"camera changed history");
            GD.Print("FORGE_CENTURY_OK cameras=100 digest="+compare.Digest());
            await ForgeViews(folder);
            if(film)await ForgeFilm(folder);
        }
        GD.Print($"FORGE_OK version={World.BuildVersion} pixels={size} fonts=100,125 slot=ferry mouse=True chain=True ships=32 modules=128");
    }
    private async Task ForgeViews(string folder)
    {
        var kit=_forgeKit!;kit.Turntable=true;
        _forgePark=Park();_forgeTracks=ForgeHistories();
        foreach(var (scenario,day,parts) in new (int,double,FP[])[]{
            (0,17.5,[FP.Rock,FP.Mine,FP.Depot,FP.Refinery,FP.Solar,FP.Fuel,FP.Yard]),
            (0,30,[FP.Ferry]),(0,50,[FP.Hull]),(3,21,[FP.Silver,FP.Base,FP.Lift,FP.Climber]),
            (4,45,[FP.Port,FP.Ship,FP.Module,FP.Berth])})
        {
            SwitchForge(scenario,true);ForgeDay(day);_hideHud=true;
            foreach(var p in parts)
            {
                ForgeCamera(p);
                for(int a=0;a<13;a++)
                {
                    _forgeTurn=new(a<8?a*Mathf.Tau/8:0,a==8?1.44f:a==9?-1.44f:0);
                    kit.Diagnostics(a==10?1:a==11?2:a==12?3:0);
                    await DockFrame();await DockFrame();
                    Check(kit.Has(p),"missing model "+p);
                    await Capture(Path.Combine(folder,$"结构-{(int)p}-{a:00}.png"));
                }
                if(p is FP.Hull or FP.Ferry or FP.Solar or FP.Refinery)
                {
                    for(int style=0;style<3;style++)
                    {
                        kit.StylePreview=style;_forgeTurn=new(1.92f,.39f);
                        await DockFrame();await DockFrame();
                        await Capture(Path.Combine(folder,$"造型-{(int)p}-{style}.png"));
                    }
                    kit.StylePreview=-1;
                }
                kit.Diagnostics(0);
            }
        }
        kit.Turntable=false;_hideHud=false;
    }
}
