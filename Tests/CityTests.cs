using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string CityGrowth()
    {
        using var disk=new DiskCase();
        var summary=new List<string>();
        foreach (bool storage in new[]{false,true})
        {
            var world=NewCity(storage);
            int civ=world.Settlements.Single().CivId;
            Equal(0,CityAges.At(world,civ),"原初定居");
            int previous=0;
            var years=new List<int>{world.Year};
            for(int i=0;i<100 && previous<7;i++)
            {
                world.FinishYear();
                int age=CityAges.At(world,civ);
                if(age==previous) continue;
                Equal(previous+1,age,"自然发展按顺序进入下一时代");
                years.Add(world.Year);
                var when=CityAges.ChangedAt(world,civ,age);
                Equal(world.Seconds,when,"年末里程碑");
                world.Step(43*Day);
                var saved=disk.Store.Snapshot(world,"施工中的"+CityAges.Names[age]);
                var copy=disk.Store.Load(saved);
                Equal(world.Digest(),copy.Digest(),"分期施工读档");
                Equal(age,CityAges.At(copy,civ),"重载时代");
                Equal(when,CityAges.ChangedAt(copy,civ,age),"重载时间");
                Equal(0,CityAges.FoundingStyle(copy,copy.Settlements.First(s=>s.CivId==civ)),"原始聚落仍可保留旧屋");
                previous=age;
            }
            Equal(7,previous,"星际阶段");
            summary.Add((storage?"仓储":"灌溉")+"开局的进入年份为 "+string.Join("、",years));
        }
        return string.Join("。",summary)+"。14 个施工节点存读档还原一致。";
    }

    private static string CityGates()
    {
        var world=Partnership();
        Equal(4,CityAges.At(world,0),"工业预设");
        Equal(1,CityAges.At(new World(Seed),0),"寒潮预设");
        Equal(6,CityAges.At(new World(Seed,CivSettings.FarTide),0),"远汐预设");
        world.Step(12*Year);
        Equal(6,CityAges.At(world,0),"待发射时仍是未来都市");
        world.Step(Year);
        for(int i=0;i<2;i++)
        {
            Equal(7,CityAges.At(world,i),"联合建站共同达成");
            Equal(world.Seconds,CityAges.ChangedAt(world,i,7),"发射时间");
        }
        var w=NewCity();
        int civ=w.Settlements.Single().CivId;
        for(int i=0;i<20 && !(w.Development(civ) is {ProjectId:2,Progress:>0 and <12,CanInspire:true});i++)
            w.FinishYear();
        w.Step(23*Day);
        Equal(1,CityAges.At(w,civ),"启迪预览前");
        var input=w.PreviewInspire(civ);
        Equal(1,CityAges.At(w,civ),"预览不改变时代");
        Submit(w,input);
        Equal(2,CityAges.At(w,civ),"年中达到古典城邦门槛");
        Equal(w.Seconds,CityAges.ChangedAt(w,civ,2),"年中事件成为施工起点");
        return "白湾、双城、远汐三种起点正确。双方均在联合发射时进入星际阶段。年中启迪按确认的时刻施工。";
    }
}
