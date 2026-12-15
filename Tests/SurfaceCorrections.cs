using System.Reflection;
using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    // Isolate a town's starting configuration without introducing debug
    // commands into the simulation or teaching the save decoder test rules.
    private static T SurfaceField<T>(World w,string name) where T:class =>
        (T)typeof(World).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(w)!;

    private static string SurfaceTownContinuity()
    {
        // Reuse the exact 0.9.20 history through the winter before transfer.
        // New lessons in an R1.1 start can change which year a union occurs.
        static World Before(int year)
        {
            var settings=new CivSettings(Primordial:true).Extend(8) with {History=new(9,year-1,new(8,0))};
            var world=new World(Seed,settings);
            world.Step(30*World.MillionYears);
            world.Step((year-1)*Year);
            Check(world.HasCorrections && world.Year==year,"移交前切换规则");
            return world;
        }
        static LocalSchool Transfer(World w,int place,string kind)
        {
            var old=w.SchoolAt(place)!;
            int year=w.Year;
            var identities=w.People.Where(p=>p.Alive && p.Home==place && w.PersonPath(p.Id)!=null)
                .ToDictionary(p=>p.Id,p=>w.PersonPath(p.Id));
            w.FinishYear();
            var town=w.Places[place-1];
            var next=w.SchoolAt(place)!;
            Check(town.Active && old.Civic!=town.CivId && next.Civic==town.CivId &&
                w.CouncilLog.Any(e=>e.Year==year && e.Kind==kind && e.From==old.Civic && e.To==next.Civic),
                kind+" 未移交同一城址");
            Check(next.Since==old.Since && next.Level>=old.Level && next.LocalAge>=old.LocalAge &&
                (old.Level==0 || next.Focus==old.Focus && next.Line==old.Line) &&
                next.UsedClues==old.UsedClues && (next.Introduced&old.Introduced)==old.Introduced &&
                (old.Second==PathKind.Common || next.Second==old.Second) && (!old.Declined || next.Declined),
                kind+" 遗失工艺、线索或表决");
            if(w.Person(old.Mentor) is {Alive:true,Retired:false,Sick:false,Journey:0} mentor && mentor.Home==place)
                Equal(old.Mentor,next.Mentor,kind+" 无故更换在岗师傅");
            Check(identities.All(p=>w.PersonPath(p.Key)==p.Value),kind+" 个人选择改变");
            return next;
        }
        var reunion=Before(495);
        var original=reunion.SchoolAt(10)!;
        Check(original is {Civic:2,Level:4,Focus:PathKind.Machine,Participants:6,Holdouts:1},"原盘点的机械飞升前史");
        var after=Transfer(reunion,10,"Union");
        Check(after.Civic==0 && after.Participants>0 && !reunion.PathLog.Any(e=>
            e.Town==10 && e.Year==495 && e.Kind=="选路"),"并回不能重开飞升表决");
        var grant=reunion.CouncilLog.First(e=>e.Kind=="Charter");
        var autonomy=Before(grant.Year);
        Transfer(autonomy,grant.PlaceId,"Charter");

        // A rebuilt settlement has a new permanent ID even when every
        // geographical coordinate (and its government) is identical.
        var fresh=new World(Seed,new CivSettings(Primordial:true).Extend(9));
        var expired=new FrontierPlace(1,0,0,2,0,1,1,0,0,TownTrade.Mixed,"旧址");
        SurfaceField<List<FrontierPlace>>(fresh,"_places").Add(expired);
        SurfaceField<SortedDictionary<int,LocalSchool>>(fresh,"_schools")[expired.Id]=
            original with {Place=expired.Id,Civic=expired.CivId,Region=expired.RegionId,UsedClues=63};
        fresh.Step(30*World.MillionYears);
        var current=fresh.Place(expired.CivId,expired.RegionId)!;
        Check(current.Id>expired.Id && fresh.Inventory(current.Id)!=null,
            $"重建登记失效，旧址 {expired.Id}，新址 {current.Id}，仓库 {fresh.Inventory(current.Id)?.Place}");
        fresh.FinishYear();
        Check(fresh.SchoolAt(expired.Id)==null && fresh.SchoolAt(current.Id) is
            {Level:0,UsedClues:0,Introduced:0,Participants:0,Holdouts:0},
            $"旧址重建继承了废弃学派，旧址 {fresh.SchoolAt(expired.Id)}，新址 {fresh.SchoolAt(current.Id)}");
        return $"自治城址 {grant.PlaceId} 保留传承。第 495 年城址 10 并回，{after.Title}，参与/保留 {after.Participants}/{after.Holdouts}。同址新编号独立。";
    }

    private static string SurfaceTeaching()
    {
        var settings=new CivSettings(BayStock:5000,RidgeStock:5000,BayPreference:0,RidgePreference:0).Extend(9);
        var natural=new World(Seed,settings);
        Change(natural,Influence.Hold);
        natural.Step(8*Year);
        Check(natural.Mutual(0,1).Contacted && natural.CanPass(0,1) && natural.PracticeYears(0)>=3 &&
            natural.Development(0).Progress==0 && natural.Development(1).Progress>0 &&
            natural.DiplomacyHistory.All(e=>e.Kind!="Knowledge" || e.ToCivId!=0),"保持期间错误授课或未积累实绩");
        Change(natural,Influence.Hold);
        Throws<InvalidOperationException>(()=>natural.PreviewInspire(0),"玩家仍不可加点");
        var history=natural.Digest();
        var plan=natural.Forecast();
        Equal(history,natural.Digest(),"授课预演不可写");
        Check(plan.Diplomacy.Any(e=>e.Kind=="Knowledge" && e.ToCivId==0),"恢复后双城没有授课");
        var sample=Timeline.Copy(natural);
        var settled=natural.FinishYear();
        var lecture=settled.Diplomacy.Single(e=>e.Kind=="Knowledge" && e.ToCivId==0);
        Check(lecture.ProjectId==6 && lecture.FromCivId==1 && lecture.Amount is >0 and <=3 &&
            natural.Mutual(0,1).KnowledgeTotal==lecture.Amount,"同项目的真实技术代差");
        sample.FinishYear();
        Equal(natural.Digest(),sample.Digest(),"授课前读档后重演");
        foreach(int project in new[]{6,7})
        {
            var w=new World(Seed,settings);
            w.Step(8*Year);
            // Set the two adjacent project milestones explicitly. The
            // student still needs this year's real production and staffing.
            var tech=SurfaceField<DevelopmentState[]>(w,"_developments");
            tech[0]=tech[0] with {ProjectId=project,Progress=0,Required=project==6?590:660,
                Project=project==6?"市集与商道":"行会与学徒",MaterialCost=project==6?8:10};
            tech[1]=tech[1] with {ProjectId=project==6?7:2,Progress=0};
            var good=tech[0];
            tech[0]=good with {Materials=0};
            Check(w.Forecast().Diplomacy.All(e=>e.Kind!="Knowledge" || e.ToCivId!=0),"无材料授课");
            tech[0]=good with {Progress=good.Required-1};
            Check(w.Forecast().Diplomacy.All(e=>e.Kind!="Knowledge" || e.ToCivId!=0),"本地已可完成仍虚记授课");
            tech[0]=good;
            var report=w.FinishYear();
            var lesson=report.Diplomacy.Single(e=>e.Kind=="Knowledge" && e.ToCivId==0);
            var change=w.DevelopmentHistory.Single(e=>e.DiplomacyEventId==lesson.Id);
            Check(lesson.ProjectId==project && lesson.Amount is >0 and <=3 && lesson.FromCivId==1 &&
                change.Knowledge==lesson.Amount && change.Progress-change.OldProgress<=10 &&
                report.Diplomacy.Count(e=>e.ToCivId==0 && e.Kind=="Knowledge")==1,"工程授课超额或重复入账");
        }
        return $"双城保持八年，解除后市集收到 {lecture.Amount} 点。已掌握市集和行会也可授课，技术账与外交账吻合，合计每年不超过 10 点。";
    }

    private static string SurfaceLivingWater()
    {
        static (ResourceView Water,int Harvest) Trial(PathKind focus,PathKind second,bool active,bool dry=false,int phase=9)
        {
            var w=new World(Seed,new CivSettings(BayStock:5000,RidgeStock:5000).Extend(phase));
            Change(w,dry?Influence.Dry:Influence.Spring,3,3);
            w.Step(Year);
            var place=w.Place(0,0)!;
            var schools=SurfaceField<SortedDictionary<int,LocalSchool>>(w,"_schools");
            bool common=focus==PathKind.Common;
            schools[place.Id]=schools[place.Id] with {Focus=focus,Second=second,Operating=active,
                Level=common?3:4,Participants=common?0:6,Line=common?0:1,Declined=common};
            Change(w,dry?Influence.Dry:Influence.Spring,3,3);
            w.Step(273*Day);
            var water=w.Resources(2,0);
            int harvest=w.Forecast().Rows.Single(r=>r.CivId==0 && r.RegionId==0).Harvest;
            if(!active)
            {
                w.FinishYear();
                Check(w.SchoolAt(place.Id) is {Operating:true,Second:PathKind.Living} &&
                    w.PathLog.Any(e=>e.Town==place.Id && e.Kind=="恢复") &&
                    w.Resources(2,0).SeasonalNeed==13,
                    $"修复联合工坊后未恢复季节用水，季度需水 {w.Resources(2,0).SeasonalNeed}，学派 {w.SchoolAt(place.Id)}");
            }
            return (water,harvest);
        }
        var off=Trial(PathKind.Machine,PathKind.Living,false);
        var plain=Trial(PathKind.Common,PathKind.Common,true);
        var machine=Trial(PathKind.Machine,PathKind.Common,true);
        var main=Trial(PathKind.Living,PathKind.Common,true);
        var mixed=Trial(PathKind.Machine,PathKind.Living,true);
        var dry=Trial(PathKind.Machine,PathKind.Living,true,true);
        var old=Trial(PathKind.Machine,PathKind.Living,true,phase:8);
        static string Data((ResourceView Water,int Harvest) t)=>
            $"取水 {t.Water.LocalDraw}/{t.Water.LocalNeed}，季需 {t.Water.SeasonalNeed}，收成 {t.Harvest}";
        string details=$"常规 {Data(plain)}，机械 {Data(machine)}，基因 {Data(main)}，融合 {Data(mixed)}，停运 {Data(off)}，干旱 {Data(dry)}，旧版 {Data(old)}。";
        Check(main.Water.LocalNeed==mixed.Water.LocalNeed && main.Water.LocalDraw==mixed.Water.LocalDraw &&
            mixed.Water.LocalNeed==plain.Water.LocalNeed+12 && mixed.Water.SeasonalNeed==plain.Water.SeasonalNeed+3 &&
            machine.Water.LocalNeed==plain.Water.LocalNeed && mixed.Water.LocalDraw==mixed.Water.LocalNeed &&
            mixed.Harvest>machine.Harvest && main.Harvest>plain.Harvest,"主副线共生用水或增产不同步。"+details);
        Check(off.Water.LocalNeed==plain.Water.LocalNeed && off.Harvest==plain.Harvest &&
            old.Water.LocalNeed==plain.Water.LocalNeed,"停运或 R1.0 旧账改变。"+details);
        Check(dry.Water.LocalDraw<dry.Water.LocalNeed && dry.Harvest<mixed.Harvest,"欠水未限制共生栽培收成。"+details);
        return details+"停运后由实际年结恢复联合工坊，次年重新增加需水。";
    }

    private static string SurfaceLandscapeLimits()
    {
        using var disk=new DiskCase();
        var w=EarlyTown(Seed,9);
        int[] area=w.AffectedRegions(2,0,3);
        var original=w.Resources(2,0);
        w.Step(Year-1);
        Change(w,Influence.Woods,1,2);
        Change(w,Influence.Vein);
        foreach(var k in new[]{Influence.Woods,Influence.Vein})
        {
            string before=w.Digest();
            int overlapping=Enumerable.Range(1,11).First(i=>w.AffectedRegions(2,i,3).Contains(0));
            Check(w.LandscapeLimitReached(2,0,k,1) && w.PreviewInfluence(2,0,k)==null &&
                w.LandscapeLimitReached(2,overlapping,k,3) && w.PreviewInfluence(2,overlapping,k,1,3)==null &&
                w.PreviewInfluence(2,area[2],k)!=null && w.PreviewInfluence(3,0,k)!=null &&
                w.NextCommandId==3 && before==w.Digest(),"局部重复、跨区重叠或串星球 "+k);
        }
        Check(w.PreviewInfluence(2,area[1],Influence.Woods)==null &&
            w.PreviewInfluence(2,area[1],Influence.Vein)!=null,"异种影响互相占用名额");
        var copy=disk.Store.Load(disk.Store.Save(w,"年末地块限次"));
        Check(copy.LandscapeLimitReached(2,0,Influence.Vein,1) && copy.Digest()==w.Digest(),"年内存读丢失限次");
        foreach(var world in new[]{w,copy})
        {
            world.Step(1);
            var first=world.Resources(2,0);
            Check(first.ForestMax==original.ForestMax+16 && first.OreMax==original.OreMax+32,"首次未兑现");
            Change(world,Influence.Woods,1,3);Change(world,Influence.Vein,1,3);
            world.FinishYear();
            var second=world.Resources(2,0);
            Check(second.ForestMax==original.ForestMax+32 && second.OreMax==original.OreMax+64,"跨年未复开或重复计入");
        }
        Equal(w.Digest(),copy.Digest(),"跨年限次重演");
        var legacy=EarlyTown(Seed,8);
        Change(legacy,Influence.Woods);Change(legacy,Influence.Woods);
        legacy.FinishYear();
        Check(legacy.NextCommandId==3 && legacy.Resources(2,0).ForestMax==original.ForestMax+16 &&
            Timeline.Copy(legacy).Digest()==legacy.Digest(),"旧版同年重复指令不能重演");
        return "造林、露矿同年同区各一次，重叠整笔拒绝，异区和异星不受限。年界相隔 1 秒的两次指令分别兑现，旧规则保留。";
    }
}
