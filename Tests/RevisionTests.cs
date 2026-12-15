using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string CheckWeatherSettlement()
    {
        using var disk=new DiskCase();
        int cases=0;
        foreach(var (tribe,years,day) in new[]{(true,2,341),(true,12,341),(true,330,341),
            (false,3,100),(false,3,341),(false,3,335)})
        {
            var source=tribe?EarlyTown():new World(Seed,CivSettings.Partnership.Extend());
            source.Step(years*Year+day*Day+(day==335?0:7));
            Change(source,Influence.Frost);
            source.Step(30*Day-1);
            if(day==100)Check(source.Confirm(source.PreviewSignal(2,0,0)),"到期前信号");
            string? hash=null,after=null;
            for(int view=0;view<4;view++)
            {
                var w=Timeline.Copy(source);
                if(view==1 || view==3)_=w.Industry(0,0,1);
                if(view==2 || view==3)_=w.Forecast();
                w.Step(1);
                hash??=w.Digest();
                Check(w.Digest()==hash,$"排班受查询影响 {years} {day} {view}");
                if(years<300 || view==3)
                {
                    var slot=disk.Store.Save(w,"到期复核");
                    Check(disk.Store.Load(slot).Digest()==hash,"到期重演");
                }
                w.Step(Year);
                after??=w.Digest();
                Check(w.Digest()==after,"次年摘要");
                if(view==3)Check(disk.Store.Load(disk.Store.Save(w,"续跑复核")).Digest()==after,"次年存档");
                cases++;
            }
        }
        return $"部落和双城共 {cases} 路，不查、查工位、查预测、两者均查。含 330 年、年内信号、跨年、整年界到期及次年回读。";
    }

    private static string CompareFacilityInputs()
    {
        foreach(var (a,b) in new[]{(Influence.Rain,Influence.Dry),(Influence.Echo,Influence.Joint),(Influence.Rain,Influence.Rain)})
        {
            var left=EarlyTown();var right=Timeline.Copy(left);
            Change(left,a);Change(right,b);
            var diff=Comparison.Compare(left,right);
            Check(diff.Aligned && (a==b)==(diff.Differences.Count==0),$"{a} / {b}");
        }
        var one=new World(Seed,CivSettings.River);var two=Timeline.Copy(one);
        var sites=Enumerable.Range(0,9).Where(i=>one.PreviewRoad(0,0,i,true)!=null).ToArray();
        Check(sites.Length>1 && one.SetRoadClosed(0,0,sites[0],true) && two.SetRoadClosed(0,0,sites[1],true)
            && Comparison.Compare(one,two).Differences.Count>0,"两处设施的封路必须可区分");
        return "同秒同区不同天气、线索及封路设施均显示差异。完全相同的降雨没有差异。";
    }

    private static string MigrateCommandBoundary()
    {
        using var old=new DiskCase();using var dest=new DiskCase();
        foreach(int n in new[]{0,1})
        {
            var w=new World(Seed,CivSettings.Partnership.Extend(7));w.Step(n*Year);
            var start=w.Digest();
            Check(w.Confirm(w.PreviewInspire(0)),"旧启迪");
            var one=w.Digest();
            Check(w.Confirm(w.PreviewSignal(2,0,0)),"同秒追加信号");
            var source=old.Store.Save(w,"旧档");
            var slot=dest.Store.ImportChapter(old.Store,source,"接续");
            var fork=dest.Store.Load(slot);
            Check(fork.HasCorrections && fork.AnnualDigests.SequenceEqual(w.AnnualDigests) &&
                fork.NextCommandId==3 && old.Store.Load(source).Digest()==w.Digest(),"旧档或历史变动");
            Change(fork,Influence.Hold);
            Check(Timeline.ReplayAt(fork,w.Seconds,0).Digest()==start &&
                Timeline.ReplayAt(fork,w.Seconds,1).Digest()==one &&
                Timeline.ReplayAt(fork,w.Seconds,2).Digest()==dest.Store.Load(slot).Digest(),"接续秒分段回退");
            fork.Step(Year);
            Check(dest.Store.Load(dest.Store.Save(fork,"新存档")).Digest()==fork.Digest(),"含新旧同秒指令的年结");
        }
        return "第 0 秒及满一年处先执行旧启迪和信号再接续，同秒追加保持时代。可回到三处边界，续跑一年原件未变。";
    }

    private static string FindLocalWeather()
    {
        var w=new World(Seed,CivSettings.Partnership.Extend());
        w.Step(2*Year+1);
        Change(w,Influence.Frost,1,2);
        var at=w.Seconds;
        Check(!Timeline.Jump(w,"Cold",1,1,0).Found,"错误文明不命中");
        var cold=Timeline.Jump(w,"Cold",1,0,0);
        var thaw=Timeline.Jump(w,"Thaw",1,0,0);
        Check(cold.Found && cold.State.Seconds==at && thaw.Found && thaw.State.Seconds==at+30*Day &&
            Timeline.Jump(thaw.State,"Thaw",1,0,0).Found && Timeline.ReplayAt(thaw.State,thaw.Point!).Digest()==thaw.State.Digest(),
            "霜冻开始和自然到期");
        w.Step(5*Day);Change(w,Influence.Clear);Change(w,Influence.Frost,2);
        Check(Timeline.Jump(w,"Cold",1,0,0).State.Seconds==w.Seconds &&
              Timeline.Jump(w,"Thaw",1,0,0).State.Seconds==w.Seconds+90*Day,"替换天气不命中旧过期点");
        w.Step(Day);Change(w,Influence.Clear);
        var early=Timeline.Jump(w,"Thaw",1,0,0);
        Check(early.Found && early.State.Seconds==w.Seconds && !Timeline.Jump(w,"Cold",1,0,0).Found,"提前解除");
        return "跨区霜冻、筛选、30 天自然到期、同秒替换 90 天及提前撤销均在正确秒数暂停。";
    }
}
