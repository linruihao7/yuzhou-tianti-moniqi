using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string EnvironmentResponse()
    {
        foreach(var map in new[]{StoryMap.Floodplain,StoryMap.Forest})
        {
            var story=Story(map);var a=story.Create(false);var b=story.Create(true);var weather=story.Create(false);
            bool fire=map==StoryMap.Forest;
            Equal(a.Seed,b.Seed,"防护分支同一起点");
            Equal(a.RiskAt(2,0),b.RiskAt(2,0),"天气一致");
            Check(a.Capital(0)-b.Capital(0)==6 && a.FreeHands(1)-b.FreeHands(1)==4,"防护实际扣物资和人手");
            b.Step(36*Day-1);Check(!b.Protection(1)!.Ready,"施工中不计防护");
            b.Step(1);Check(b.Protection(1)!.Ready,"完成时刻");
            int at=fire?120:264;
            weather.RunTo(at*Day);
            string before=weather.Digest();
            var rain=weather.PreviewRain(2,0,fire?36:-36)!;
            Check(weather.Digest()==before && weather.Confirm(rain) && !weather.Confirm(rain),"局地干涉一次");
            Equal(0,weather.LocalRain(1,0),"跨星球不串天气");
            weather.Step(90*Day);
            Check(weather.LocalRain(2,0)==0 && weather.Disasters.All(c=>c.Place!=1),"改变环境在第一季抑灾");
            Check(Timeline.Copy(weather).Digest()==weather.Digest(),"天气指令可重演");
            a.RunTo(2*Year);b.RunTo(2*Year);
            var u=a.Disasters.First(c=>c.Place==1);var v=b.Disasters.First(c=>c.Place==1);
            Equal(fire?Danger.Fire:Danger.Flood,u.Kind,"环境起灾");
            Check(u.Maximum>v.Maximum && u.Evacuated>v.Evacuated && u.Injured>v.Injured && u.LostStock>=v.LostStock,"防护有效");
            Check(u.Clear>u.Start && u.Finish>u.Clear && !u.Active && u.Cells==0 && !v.Active,"场灾消退、复兴分时");
            Check(a.GroundHeight(2,0,1,7)>a.GroundHeight(2,0,21,7),"河岸向外倾斜");
            if(fire)Check(u.FireLoss>v.FireLoss && u.FireLoss>0 && a.Impacts.Any(t=>t.What=="林木损失"),"林木损失已入生态账");
        }
        return "相同水位、林量和天气下比较河堤与隔离带。临时降水改变首季灾情，到期自动恢复。";
    }

    private static string RealRescue()
    {
        var w=Story(StoryMap.Floodplain).Create(false);
        w.RunTo(294*Day);
        var c=w.CrisisAt(1)!;
        var home=w.Places[0];var people=w.LocateResidents(1);
        Check(people.Walking==c.People && people.Camp==0 && people.Total==home.Population && c.Rescuers>0,"撤离者未重复入城");
        w.RunTo(312*Day);
        people=w.LocateResidents(1);
        Check(people.Walking==0 && people.Camp==c.People && people.Total==home.Population,"临时营地人口");
        Check(c.InTransit>0 && c.Donor==2 && c.Received==0 && c.Physician!=0 && c.TreatmentKits>0,"诊疗和救援已出发");
        Check(w.Industry(0,0,6)!.Workers.Any(p=>p.Id==c.Physician && !p.Sick),"真实医疗岗");
        double transit=c.Cart(w.Seconds);
        Check(w.SetRoadClosed(1,1,3,true),"中途截停");
        w.Step(20*Day);
        Check(c.InTransit>0 && c.Received==0 && Math.Abs(c.Cart(w.Seconds)-transit)<1e-9,"在途口粮原地保留");
        Check(w.SetRoadClosed(1,1,3,false),"司机可继续");
        w.Step(12*Day);
        Check(c.InTransit==0 && c.Received==c.Supplied && c.AidDelay==20*Day,"延误后整车卸货一次");
        Check(w.StormClosed(0,0,4) && !w.RoadClosed(0,0,4) && w.SetRoadClosed(0,0,4,true),"两种管制同时存在");
        w.RunTo(Year);
        Check(c.Active && w.LocateResidents(1).Total==w.Places[0].Population,"安置跨年");
        w.RunTo(500*Day);
        Check(!w.StormClosed(0,0,4) && w.RoadClosed(0,0,4) && w.Industry(0,0,4) is {Closed:true},"灾后保留人工封路");
        Check(w.SetRoadClosed(0,0,4,false) && !w.PassageClosed(0,0,4),"手动放行");
        Check(c.Received==c.Eaten+c.SentBack && c.Treated==c.Injured && c.Treated<=4*c.TreatmentKits,"诊疗、余粮核对");
        Check(w.Impacts.Count(t=>t.Crisis==c.Id && t.What=="口粮到营")==1 && w.LocateResidents(1).Home==w.Places[0].Population,"无重复交付或重复返乡");
        ProveStores(w);
        Equal(w.Digest(),Timeline.Copy(w).Digest(),"救援受阻重演");
        return $"白湾撤离 {c.Evacuated}，石脊送出 {c.Supplied} 口粮，受阻 20 天后整批签收。手动封路跨年保留。";
    }

    private static string RebuildAfterDamage()
    {
        var w=Story(StoryMap.Floodplain).Create(false);
        int original=w.Civilizations.Sum(c=>c.Population);
        for(int i=0;i<4;i++)
        {
            var report=w.FinishYear();
            original+=report.Rows.Sum(r=>r.Births-r.Deaths);
            Equal(original,w.Settlements.Sum(s=>s.Population)+w.PioneerPopulation,"分年人口守恒");
            Check(report.Rows.All(r=>r.Outgoing<=r.Population*3/10),"迁出受安置上限约束");
        }
        var c=w.Disasters.First(d=>d.Place==1);
        Check(c.Action==Adaptation.Levee && c.Construction>0 && c.Paid>0 && c.WorkDays>c.Construction,"修堤有实物与工时");
        Equal(c.Paid,-w.GoodsBook.Where(e=>e.Reason==Crisis.Name(c.Action)).Sum(e=>e.Delta),"修堤出库一次");
        var again=w.Disasters.First(d=>d.Place==1 && d.Incident==2);
        Check(again.Breached && again.Action==Adaptation.Move && again.Displaced>0 && again.Destination>=0,"重灾后迁址");
        Equal(again.Displaced,w.Reports[3].Rows.Single(r=>r.CivId==0 && r.RegionId==0).Outgoing,"新址安置数量");
        Check(w.Reports[3].Rows.Any(r=>r.CivId==0 && r.RegionId==again.Destination && r.Incoming>=again.Displaced),"有人实际抵达新址");
        ProveStores(w);
        return $"首次复建支出 {c.Paid}，施工 {c.Construction} 人日。再度受灾后 {again.Displaced} 人按年末名额异地安置。";
    }
    private static string RescueReads()
    {
        using var disk=new DiskCase();
        foreach(var map in new[]{StoryMap.Floodplain,StoryMap.Forest})
        foreach(bool safe in new[]{false,true})
        {
            var s=Story(map);var w=s.Create(safe);var expected=s.Create(safe);
            expected.RunTo(2*Year);
            foreach(int d in new[]{24,36,156,160,192,252,288,296,300,312,324,365,406,449,461})
            {
                w.RunTo(d*Day);
                var read=disk.Store.Load(disk.Store.Save(w,"救援途中"));
                Check(w.Digest()==read.Digest() && w.Impacts.SequenceEqual(read.Impacts) &&
                    w.LocateResidents(1)==read.LocateResidents(1),"灾情断点");
                read.RunTo(2*Year);
                Check(read.Digest()==expected.Digest() && read.GoodsBook.SequenceEqual(expected.GoodsBook),"送达和重建只花一次");
            }
        }
        return "两地两种防护选择各 15 个磁盘时间点，读回后各自推进两年，人员去向、灾情、救援和库存相同。";
    }
}
