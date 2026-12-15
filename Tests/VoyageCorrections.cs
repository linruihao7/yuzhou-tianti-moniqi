using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string RevisedLaunchWindows()
    {
        using var disk=new DiskCase();
        var w=Story(StoryMap.Passage).Create(false);
        w.RunTo(32*Day);
        var ship=w.Mission(1)!;
        Check(w.HasCorrections && ship.Due==52*Day,"新航程预设或开局窗口不符");
        int notes=w.Logbook.Count;
        var pad=w.Spaceport;
        var home=w.ResolvePort(ship.From)!;
        int stock=w.Capital(0);
        var preview=w.PreviewOrbit(3,1.8);
        Check(w.CanConfirm(preview) && ship.Due==52*Day && w.Logbook.Count==notes,"预览不能改航班");
        Check(w.Confirm(w.PreviewOrbit(1,.6)) && ship.Due==52*Day && w.Logbook.Count==notes,
            "无关行星不参与发射");
        Check(w.Confirm(w.PreviewOrbit(2,1.01)) && ship.Due!=52*Day &&
            ship.Due==w.NextWindow(2,3,w.Seconds+Day),"发射星调轨");
        Check(w.Confirm(w.PreviewOrbit(2,1)) && ship.Due==52*Day,"恢复起点后可提前发射");
        Check(w.Confirm(w.PreviewOrbit(3,1.8)),"目的星调轨");
        long due=w.NextWindow(2,3,w.Seconds+Day);
        Check(due>652*Day && due<653*Day && ship.Due==due && w.NextFlightEvent==due &&
            ship.GroundCrew==4 && ship.PortParts==8 && ship.Missed==0 && w.Spaceport==pad &&
            home==w.ResolvePort(ship.From) && stock==w.Capital(0),"重排期间沿用原班组和发射场，未扣人货");
        Equal(52*Day,Timeline.ReplayAt(w,w.Seconds,w.NextCommandId-2).Mission(1)!.Due,"同秒调轨前回放");
        w.RunTo(52*Day);
        Check(ship.Stage==FlightStage.Window && ship.Departed==0 && w.InFlightPopulation==0,"旧窗口未起飞");
        w.RunTo(due-1);
        Check(ship.LoadedFood==0 && ship.LoadedParts==0 && ship.Passengers==0 &&
            !w.GoodsBook.Any(e=>e.Reason.StartsWith(ship.CallSign,StringComparison.Ordinal)),"不能提前装船");
        var reload=disk.Store.Load(disk.Store.Save(w,"调轨后发射前一秒"));
        Equal(due,reload.NextFlightEvent,"读档恢复新窗口");
        foreach(var branch in new[]{w,reload})
        {
            var f=branch.Mission(1)!;
            var origin=branch.ResolvePort(f.From)!;
            int materials=branch.Capital(f.Leader);
            branch.Step(1);
            var after=branch.ResolvePort(f.From)!;
            Check(f.Departed==due && f.Stage==FlightStage.Ascent && origin.Population-after.Population==160 &&
                origin.Stock-after.Stock==39 && materials-branch.Capital(f.Leader)==25,"新窗口仅扣一次");
            Check(branch.Confirm(branch.PreviewOrbit(3,1.55)),"升空当秒调轨");
        }
        var airborne=disk.Store.Load(disk.Store.Save(w,"飞船升空后"));
        long duration=(long)Math.Round(365*.5*Math.Pow(1.4,1.5))*Day;
        foreach(var branch in new[]{w,reload,airborne})
        {
            var f=branch.Mission(1)!;
            branch.RunTo(due+3*Day);
            Check(f.Stage==FlightStage.Survey && f.CruiseSeconds==duration &&
                f.CoastEnd-f.CoastAt==duration,"离站时沿用升空当秒的航程");
            long coastEnd=f.CoastEnd;
            Check(branch.Confirm(branch.PreviewOrbit(3,1.56)) && f.CoastEnd==coastEnd,"巡航中不改抵达边界");
            branch.RunTo(3*Year);
            Check(f.Deliveries==1 && f.DeliveredPeople==160 && f.OnBoard==0 &&
                branch.Logbook.Count(e=>e.Task==f.Id && e.Stage==FlightStage.Ascent)==1,"单次升空及入籍");
            ProveFlights(branch);
            Equal(w.Digest(),branch.Digest(),"重排、升空与着陆跨档一致");
        }
        var supply=Story(StoryMap.Passage).Create(false);
        supply.RunTo(575*Day);
        var freighter=supply.Mission(2)!;
        long firstDue=freighter.Due;
        Check(freighter.Kind==FlightKind.Supply && freighter.Stage==FlightStage.Window &&
            supply.Confirm(supply.PreviewOrbit(3,1.8)) && freighter.Due!=firstDue &&
            freighter.Due==supply.NextWindow(2,3,supply.Seconds+Day) && freighter.LoadedFood==0 &&
            supply.Mission(1)!.Deliveries==1,"只重排待发补给船，不改首次移民登记");
        foreach(int phase in new[]{7,8})
        {
            var old=new World(Seed,CivSettings.Passage.Extend(phase,StoryMap.Passage));
            old.RunTo(32*Day);
            Check(old.Confirm(old.PreviewOrbit(3,1.8)),"旧规则调轨");
            old.RunTo(52*Day);
            var original=old.Mission(1)!;
            Check(original.Departed==52*Day && original.CruiseSeconds==0,"旧版沿用历史窗口");
            var saved=disk.Store.Save(old,"旧航程");
            Equal(old.Digest(),disk.Store.Load(saved).Digest(),"旧航程仍可读");
        }
        return $"起点和终点调轨后重排，第 {due/(double)Day:F4} 天发射。升空前后读回，160 人、39 粮和 25 份材料只装船一次。";
    }

    private static string UniqueDockReports()
    {
        using var disk=new DiskCase();
        var w=Story(StoryMap.Crossing).Create(false);
        w.RunTo(9*Year);
        var first=w.Transmissions.Single(x=>x.Kind==BeaconKind.DockReport);
        var lost=Timeline.Copy(w);
        var normal=Timeline.Copy(w);
        Check(first.InTransit && w.HeardAbout(0,1)?.Trust==8,"回执还在途中");
        Check(w.Confirm(w.PreviewPort(PortControl.Receiver,false)!) &&
            w.Confirm(w.PreviewPort(PortControl.Receiver,true)!),"同秒关闭再恢复");
        w.RunTo(first.Due);
        Equal(16,w.HeardAbout(0,1)!.Trust,"首封回执生效");
        var read=disk.Store.Load(disk.Store.Save(w,"首封已收，补信尚未到达"));
        normal.RunTo(12*Year);
        foreach(var branch in new[]{w,read})
        {
            branch.RunTo(12*Year);
            var letters=branch.Transmissions.Where(x=>x.Kind==BeaconKind.DockReport && x.Task==first.Task).ToArray();
            Check(letters.Length==2 && letters.All(x=>x.Heard) && branch.HeardAbout(0,1)?.Message==letters[1].Id &&
                branch.HeardAbout(0,1)?.Trust==normal.HeardAbout(0,1)?.Trust && branch.HeardAbout(0,1)?.Trust==16,
                "补信可以送达，同一航次只增加一次信任");
            Check(branch.Mission(1) is {Deliveries:1,DeliveredPeople:32},"补信不能重复登记旅客");
            ProveFlights(branch);
        }
        Equal(w.Digest(),read.Digest(),"回执重演");
        Check(lost.Confirm(lost.PreviewPort(PortControl.Receiver,false)!),"首封漏收");
        lost.RunTo(first.Due);
        Check(lost.HeardAbout(0,1)?.Trust==8 && lost.Confirm(lost.PreviewPort(PortControl.Receiver,true)!),
            "漏信不能提前奖励");
        lost.Step(2*lost.SignalTime(0,1));
        Check(lost.HeardAbout(0,1)?.Trust==16 && lost.Transmissions.Count(s=>s.Kind==BeaconKind.DockReport &&
            s.Heard)==1,"漏信后首次收到补信仍增加信任");

        var legacy=new World(Seed,CivSettings.Crossing.Extend(7,StoryMap.Crossing));
        legacy.RunTo(9*Year);
        Check(legacy.Confirm(legacy.PreviewPort(PortControl.Receiver,false)!) &&
            legacy.Confirm(legacy.PreviewPort(PortControl.Receiver,true)!),"旧版重联");
        legacy.RunTo(12*Year);
        var original=disk.Store.Save(legacy,"旧两星故事");
        var copy=disk.Store.Load(disk.Store.ImportNamed(disk.Store,original,"接续旧两星故事"));
        Check(copy.Sectors.All(s=>s.Phase==7) && copy.HeardAbout(0,1)?.Trust==24 &&
            copy.Digest()==legacy.Digest(),"旧回执和两个恒星系都按原规则复演");
        return "同一航次收到两封回执仍为 16 信任。漏收后的第一封补信正常计入，32 人只登记一次。旧两星故事保留原记录。";
    }

    private static string ReadOnlySectors()
    {
        using var disk=new DiskCase();
        var root=Story(StoryMap.Constellation).Create(false);
        root.RunTo(35*Day);
        var prior=disk.Store.Save(root,"访问前");
        string before=root.Digest();
        var local=root.PreviewLight(1.1);
        foreach(var remote in root.Sectors.Skip(1))
        {
            var foreign=remote.PreviewLight(1.1);
            Check(remote.Phase==root.Phase && foreign.Id==local.Id && foreign.TargetId==local.TargetId &&
                !remote.CanConfirm(foreign) && !remote.Confirm(foreign) && !root.Confirm(foreign) &&
                !remote.Confirm(local) && !remote.Confirm(remote.PreviewAid(0,0,5)) &&
                !remote.SetRoadClosed(0,0,4,true),"同一秒、同一目标号不能跨星写入");
            Throws<InvalidOperationException>(()=>remote.Step(1),"访客单步");
            Throws<InvalidOperationException>(()=>remote.Advance(1),"访客加速");
            Throws<InvalidOperationException>(()=>remote.RunTo(remote.Seconds+1),"访客跳时");
            Throws<InvalidOperationException>(()=>remote.FinishYear(),"访客年结");
            Throws<InvalidOperationException>(()=>remote.Paused=false,"访客停表");
            Throws<InvalidOperationException>(()=>remote.OpeningRadius=1.1,"访客重开参数");
            Throws<InvalidOperationException>(()=>Timeline.Copy(remote),"子世界不能单独重放");
            Throws<InvalidOperationException>(()=>disk.Store.Save(remote,"访客另存"),"子世界不能单独存档");
            Check(remote.NextCommandId==1 && remote.Seconds==root.Seconds && root.Digest()==before,
                "拒绝访客操作后无历史副作用");
        }
        Check(root.Confirm(local) && root.Sectors.Skip(1).All(s=>s.Luminosity==1),"母星命令仍可提交");
        Equal(before,Timeline.ReplayAt(root,root.Seconds,0).Digest(),"同秒根指令前重演");
        var saved=disk.Store.Save(root,"访问后",prior.Id,prior.RevisionId);
        var store=new SaveStore(disk.Root);
        Equal(before,store.Load(saved.Id,true).Digest(),"上次有效备份");
        var read=store.Load(saved);
        Equal(root.Digest(),read.Digest(),"根历史读回");
        foreach(var world in new[]{root,read})
        {
            world.RunTo(16*Year);
            Check(world.Sectors.All(s=>s.Seconds==world.Seconds) && world.Fleet.Count==2 &&
                world.Fleet.All(f=>f.Deliveries==1 && f.DeliveredPeople==32) &&
                world.HeardAbout(0,1)?.Trust==16 && world.HeardAbout(0,2)?.Trust==16,
                "根时钟仍推进两地，移民和两处回执独立入账");
            ProveFlights(world);
        }
        Equal(root.Digest(),read.Digest(),"访客模式续跑一致");
        Equal(root.Digest(),Timeline.Copy(root).Digest(),"三恒星根重演");
        return "两处同号目标不能单独提交、推进、重演或存档。主档与上次备份分别读回，根时钟正常完成两次移民交接。";
    }
}
