using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static FieldNetwork FieldsAt(World w,int civ=0,int region=0)
    {
        var site=w.Settlements.Single(s=>s.CivId==civ && s.RegionId==region);
        return new(w,site,new CityArchitecture(w,site),w.Forecast());
    }

    private static string FieldGrowth()
    {
        var w=NewCity();
        var control=NewCity();
        int[] gates=[0,1,2,3,4,4,3,5,6];
        Equal(gates.Length,FieldNetwork.Count,"城外设施种类");
        var seen=new int[gates.Length];
        var phases=new int[gates.Length,3];
        var last=Enumerable.Repeat(-1,gates.Length).ToArray();
        var batches=new HashSet<LocalSupply>();
        var seasons=new HashSet<string>();
        bool waiting=false,launch=false;
        for(int year=0;year<35;year++)
        {
            var fields=FieldsAt(w);
            var opening=w.Development(0);
            var first=w.Seconds;
            bool launched=fields.Age==7 && CityAges.ChangedAt(w,0,7)==first;
            for(int day=0;day<365;day++)
            {
                long now=first+day*Day;
                for(int k=0;k<gates.Length;k++)
                {
                    if(fields.At(k,now) is not {} f)
                    {
                        Equal(-1,last[k],"已出现的设施不得消失");
                        continue;
                    }
                    if(last[k]==-1)
                    {
                        Equal(gates[k],fields.Age,"首次施工时代");
                        Check(f is { Level:0, Working:true, Progress:0, Target:1 },"首期开工从空地开始");
                    }
                    Check(f.Level>=last[k] && f.Level<=last[k]+1 && f.Level<=3,"设施逐级成长");
                    last[k]=f.Level;
                    Equal(f.Level,fields.Level(k,now),"施工界面与等级一致");
                    Check(f.Progress is >=0 and <=1 && f.Target==(f.Working?f.Level+1:f.Level),"施工目标与进度");
                    Check(f.Active ? f.Runs>0 && f.Level>0 : f.Runs==0,"停工时没有运输班次");
                    if(f.Working)
                    {
                        ref int mask=ref phases[k,f.Level];
                        int bit=f.Phase switch { "整平场地"=>1,"搭建主体"=>2,"安装设备"=>4,_=>0 };
                        Check(bit>0 && bit<=mask+1 && bit*2>mask,"工程按次序经历三个工序");
                        mask|=bit;
                    }
                    else seen[k]|=1<<f.Level;
                    if(day>0 && f.Active && fields.At(k,now-Day) is {Active:true} yesterday)
                    {
                        double delta=fields.Cycles(f,now)-fields.Cycles(yesterday,now-Day);
                        Check(delta>0 && delta<=(f.Runs+1e-6)/365,"升级后沿运输线连续运行");
                    }
                    if(k==1 && f.Active) seasons.Add(f.Task);
                    if(k!=8) continue;
                    if(fields.Age<7)
                    {
                        Check(!f.Active && f.Target<3,"入轨前星际港不能运行或提前建成三级");
                        waiting|=f.Level==2;
                    }
                    else if(launched && day==0)
                    {
                        Check(f is { Active:true, Level:2, Target:3, Working:true, Progress:0 },
                            "中继上线当天开放客运，三级从当天动工");
                        launch=true;
                    }
                }
            }
            // Compare the final forecast against the actual local entry. Opening technology
            // determines production even in the year the workshop itself is completed.
            var supply=fields.Supply(first+Year-1);
            batches.Add(supply);
            Equal(control.Digest(),w.Digest(),"逐日查看设施不能改变模拟");
            var report=w.FinishYear();
            control.FinishYear();
            Equal(control.Digest(),w.Digest(),"年结与从未查看设施的世界一致");
            var row=Row(report,0,0);
            int expected=row.Harvest<=row.Demand ? 0 : opening.Workshop ? 20 : 5;
            Equal(expected,supply.Total,"本地产材总量");
            var entries=w.DevelopmentHistory.Where(e=>e.Seconds==report.EndSeconds && e.CivId==0 &&
                e.RegionId==0 && e.Kind=="Material").ToArray();
            Equal(expected>0?1:0,entries.Length,"每地每年只记一次材料");
            Equal(supply.Total,entries.Sum(e=>e.Produced),"木材和矿料合计等于实际年结产材");
        }
        for(int k=0;k<gates.Length;k++)
        {
            Equal(14,seen[k],FieldNetwork.Names[k]+" 一至三级完工");
            for(int i=0;i<3;i++) Equal(7,phases[k,i],FieldNetwork.Names[k]+" 三道工序");
        }
        Check(batches.IsSupersetOf([new(5,0),new(3,2),new(6,14)]),"林场独供、矿场分摊、工业增产");
        Check(seasons.SetEquals(["春耕","灌溉","收割","冬储"]),"农庄四季轮作");
        Check(waiting && launch,"星际港从等待中继到实际开港");
        return "原初聚落逐日核对 35 个社会年。9 类设施均自然解锁并完成三级建设，27 次工程分别走完三道工序。年产材料由 5 份增至 20 份，木材与矿料之和逐年匹配实际账本，反复查看未改变世界摘要。";
    }

    private static string FieldDispatch()
    {
        using var disk=new DiskCase();
        void Compare(World a,World b)
        {
            Equal(a.Digest(),b.Digest(),"设施重载后模拟摘要一致");
            foreach(var s in a.Settlements)
            {
                var x=FieldsAt(a,s.CivId,s.RegionId);
                var y=FieldsAt(b,s.CivId,s.RegionId);
                Equal(x.Supply(a.Seconds),y.Supply(b.Seconds),"重载当地材料拆分");
                for(int k=0;k<FieldNetwork.Count;k++)
                {
                    Equal(x.At(k,a.Seconds),y.At(k,b.Seconds),"重载施工、作业和班次");
                    if(x.At(k,a.Seconds) is {} f)
                        Equal(x.Cycles(f,a.Seconds),y.Cycles(f,b.Seconds),"重载运输进度");
                }
            }
        }
        void CrossYear(World w,string label)
        {
            var restored=disk.Store.Load(disk.Store.Snapshot(w,label));
            Compare(w,restored);
            long remaining=w.Forecast().EndSeconds-w.Seconds;
            w.Step(remaining-1); restored.Step(remaining-1);
            Compare(w,restored);
            w.Step(1); restored.Step(1);
            Compare(w,restored);
        }
        var first=NewCity();
        first.Step(25*Day);
        Check(FieldsAt(first).At(0,first.Seconds) is { Working:true, Level:0 },"首期施工存档");
        CrossYear(first,"林场建设");

        var tide=new World(Seed,CivSettings.FarTide);
        foreach(var s in tide.Settlements)
            Check(tide.Station(s.PlanetId).Active && FieldsAt(tide,s.CivId,s.RegionId).At(8,tide.Seconds) is { Active:true },
                "远汐开局已有在线中继，两个星际港可接驳");
        tide.Step(3*Year);
        foreach(var s in tide.Settlements)
            Check(FieldsAt(tide,s.CivId,s.RegionId).At(8,tide.Seconds) is { Active:true,Level:3 },
                "预建中继关联的两个港口均能扩建到三级");

        var w=new World(Seed,CivSettings.FarTide with { BayStock=0, RidgeStock=0 });
        var normal=FieldsAt(w);
        Check(!normal.Emergency && normal.At(2,w.Seconds) is { Active:true },"常年采矿");
        Submit(w,w.PreviewLight(.6));
        var hungry=FieldsAt(w);
        Check(hungry.Emergency && hungry.Supply(w.Seconds)==default,"绝收无库存时不产材");
        foreach(int kind in new[]{0,1,2,7})
            Check(hungry.At(kind,w.Seconds) is { Active:false, Runs:0 },"绝收时林场、农庄、矿场、科研均停工");
        foreach(int kind in new[]{3,6})
        {
            var before=normal.At(kind,w.Seconds)!.Value;
            var after=hungry.At(kind,w.Seconds)!.Value;
            Equal(before.Runs+2,after.Runs,"救援与巡诊增派两班");
            Equal(kind==3?"出勤救援":"紧急巡诊",after.Task,"缺粮调度");
        }
        Check(hungry.At(4,w.Seconds) is { Active:true, Cargo:"救济品" },"货运改送救济品");
        var relief=disk.Store.Load(disk.Store.Snapshot(w,"当年救济"));
        Submit(relief,relief.PreviewAid(0,0,100));
        var fed=FieldsAt(relief);
        Check(!fed.Emergency && fed.At(3,relief.Seconds) is { Task:"驻营训练" } &&
            fed.At(2,relief.Seconds) is { Active:false } && fed.Supply(relief.Seconds)==default,
            "救济补足粮食后恢复训练，但外来援粮不生成本地产材盈余");
        CrossYear(w,"缺粮调度");
        Check(w.DevelopmentHistory.All(e=>e.Kind!="Material"),"绝收年度不能追加产材");

        var limited=LimitedStation();
        RestoreFunds(limited);
        limited.Step(2*Year);
        Check(FieldsAt(limited).At(8,limited.Seconds) is { Active:true },"首次欠维护费仍可接驳");
        CrossYear(limited,"接驳停运前");
        Check(FieldsAt(limited).At(8,limited.Seconds) is { Active:false,Runs:0,Level:3 },"中继离线保留港口");
        Submit(limited,limited.PreviewLight(1));
        limited.FinishYear();
        Check(FieldsAt(limited).At(8,limited.Seconds) is { Active:true,Level:3 },"恢复供料后重新开港");
        return "绝收后林场、农庄、矿场与科研停工，基地和医疗中心各增派两班，枢纽改送救济品。分别从施工、救援和欠费状态重载，跨年界逐秒核对，验证预设中继、离线停运和复机接驳。";
    }
}
