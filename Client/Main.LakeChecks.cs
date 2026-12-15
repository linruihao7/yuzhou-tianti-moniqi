using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using LP=LakeKit.Part;
using LV=LakeKit.View;

public partial class Main
{
    private void LakeDay(double day)=>_world.RunTo(Basin.Start+(long)Math.Round(World.DaySeconds*day));
    private async Task CheckLake(string folder,bool film,bool speed)
    {
        _archivePath=Path.Combine(_archivePath,"lake",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;string previous=_world.Digest();
        async Task Shot(string label)
        {
            await DockFrame();await DockFrame();
            if(LakeOpen)
            {
                var r=Basin.Region;
                GD.Print($"LAKE_VIEW {label} t={_world.Seconds} side={LakeSide} eye={_lakeView}/{_lakeFocus}/{_lakeIndex} water={r.Water} edge={r.Shore} revision={r.Revision} old={r.OldResidents} new={r.NewResidents} power={Basin.Power} "+_lakeKit!.Check());
                foreach(var z in _zones.Where(z=>z.Id.StartsWith("lk:")))
                    Check(z.Rect.Position.X>=0&&z.Rect.Position.Y>=0&&z.Rect.End.X<=Size.X&&z.Rect.End.Y<=Size.Y&&VistaHit(z.Rect.GetCenter())==z.Id,"lake UI "+z.Id);
            }
            await Capture(Path.Combine(folder,label+".png"));
        }
        async Task Hit(string action)=>await DockHit("lk:"+action);
        await Shot("00-入口");await Hit("start");
        while(_lakePreparing is {IsCompleted:false})await DockFrame();
        ReadyLake();await DockFrame();
        Check(LakeOpen&&LakeSide==1&&_lakeViewport!.Size==size,"lake start "+_bulletin);
        if(speed){await LakePerformance(folder);return;}
        var k=_lakeKit!;var a=Basin;
        var reference=Timeline.Copy(_world);
        await Shot("01-原貌");await Hit("next");await Hit("tab/4");await Shot("02-决议");
        await Hit("more");await Shot("03-代价");await Hit("tab/2");
        for(int i=0;i<100&&a.Flight is not {Loaded:true};i++)LakeAdvance("step");
        Check(a.Flight is {Loaded:true},"missing freight");
        await Hit("focus/Freighter");await Shot("04-船运");await Hit("follow");await Hit("next");
        Check(_lakeFollow,"follow");await Hit("follow");
        if(size.X==1280)
        {
            var legs=new HashSet<LakeLeg>();
            while(_world.Seconds<a.Start+80*World.DaySeconds&&a.Flight is {Id:1} t)
            {
                if(legs.Add(t.Leg))await Shot("04-"+t.Leg);
                LakeAdvance("step");
            }
            Check(legs.Contains(LakeLeg.Locked)&&legs.Contains(LakeLeg.Unload)&&legs.Contains(LakeLeg.Return),"flight steps "+string.Join(',',legs));
        }
        LakeDay(96);await Hit("orbit");await Hit("tab/1");await Shot("05-在建");
        LakeDay(352);await DockFrame();
        Check(a.Segments==3&&k.Has(LP.Belt,2),"belt count");
        LakeCamera(LV.Orbit,LP.Belt,1);await Shot("06-三段");
        await Hit("set/Grid/1");await Shot("07-暗段");
        Check(!a.Belt[2].Powered&&a.Belt[0].Powered&&a.Belt[1].Powered,"breaker");
        await Hit("set/Grid/0");await Hit("focus/Mirror/0");await Shot("08-镜面");
        var fixedPoint=k.Anchor(LP.Mirror);
        var levels=new HashSet<int>();
        foreach(var zoom in new[]{.55f,1f,2f,3.2f,2f,1f,.55f,1f})
        {
            foreach(var eye in new[]{LV.Close,LV.Orbit})
            {
                LakeCamera(eye,LP.Mirror);_lakeZoom=zoom;await DockFrame();
                Check(k.Has(LP.Mirror)&&k.Anchor(LP.Mirror).DistanceTo(fixedPoint)<.001f,"lod shift");
                levels.Add(k.Lod(LP.Mirror));
            }
        }
        GD.Print("LAKE_LOD anchor="+fixedPoint+" lod="+string.Join(',',levels));
        LakeCamera(LV.Close,LP.Mirror);await DockFrame();
        var pos=k.HitPixel(LP.Mirror);
        Check(pos.X>=0&&k.Pick(pos)==LP.Mirror&&k.LastIndex==0,"mirror ray "+pos);
        Click(pos*Size/(Vector2)size);await DockFrame();
        Check(_lakeFocus==LP.Mirror&&_lakeIndex==0,"mirror address");
        _lakeTurn.Y=-1.45f;await Shot("09-镜背");await Hit("land");await Hit("guides");await Shot("10-落区");
        await Hit("set/Aim/1");await Shot("11-改向");await Hit("set/Aim/2");await Hit("set/Aim/0");await Hit("guides");
        await Hit("focus/Shade/0");await Shot("12-收拢");await Hit("set/Sunshade/1");await Shot("12-遮阳");
        await Hit("land");await Shot("12-阴影");await Hit("set/Sunshade/0");await Hit("focus/Coil/0");await Shot("13-线圈");
        await Hit("shore");await Hit("tab/0");await Hit("mark");
        Check(a.YearsElapsed==1,"anniversary");
        await Shot("14-一年");await Hit("more");await Shot("15-旱谷");
        await Hit("more");await Hit("line/0");await Shot("16-自然");
        Check(Basin.Assets.Count==0&&Basin.YearsElapsed==1&&Basin.Region.Water==0,"control");
        await Hit("line/2");Check(Basin.Sunset&&Basin.YearsElapsed==1,"sunset");
        await Hit("line/1");
        _world.RunTo(a.Start+3*World.YearSeconds+75*World.DaySeconds+127);
        await Hit("tab/1");await Hit("orbit");await Shot("16-磁暴");
        Check(a.Storm&&a.Aurora,"storm");int protectedDose=a.Region.Exposure;
        await Hit("set/Shield/0");await Shot("16-无防护");
        Check(!a.Aurora&&a.Region.Exposure>protectedDose,"shield off");
        await Hit("set/Shield/1");await Hit("shore");LakeDay(1475);await Hit("tab/3");await Shot("17-道路中断");
        Check(a.Region.RoadBlocked&&a.FirstLake>0,"coast");
        await Hit("tab/2");await Shot("18-改道等待");
        LakeDay(1552);await Hit("tab/3");await Hit("focus/OldPort");await Shot("19-旧址");
        await Hit("focus/NewPort");await Shot("20-新港");Check(a.Relocated>0&&a.Region.NewPort&&!a.Region.OldPort,"harbour");
        var saved=_world.Digest();var rev=a.Region.Revision;
        await DockHit("save");await DockHit("quick");await DockHit("close");
        await Hit("tab/5");await Hit("prev");await Shot("21-履历");await Hit("recent");
        await Hit("mark");Check(a.YearsElapsed==10&&a.Region.Lake,"no lake");
        await Hit("tab/0");await Hit("shore");await Shot("22-十年");
        await Hit("land");await Shot("23-飞临");await Hit("orbit");await Shot("24-轨道");
        _lakeZoom=3;await Shot("25-远景");await Hit("shore");
        ChangeAccessSize(true);
        for(int j=0;j<6;j++){await Hit("tab/"+j);await Shot($"26-大字{j}");}
        ChangeAccessSize(false);await Hit("tab/0");
        await Hit("line/0");await Shot("27-十年自然");await Hit("line/2");await Shot("28-断能");
        Check(!Basin.Power&&Basin.Region.Lake,"shutdown timing");
        LakeDay(15*365);await Shot("29-退化");
        Check(Basin.Receded>0&&Basin.Region.OldPort&&!Basin.Region.NewPort,"rollback");
        await Hit("line/1");await Shot("30-维持");
        foreach(int year in new[]{50,100})
        {
            await Hit("mark");
            foreach(int side in new[]{0,2,1})
            {
                await Hit("line/"+side);
                Check(Basin.YearsElapsed==year&&Basin.Region.Lake==(side==1),"comparison "+year+"/"+side);
                await Shot($"{year}年-{LakeLines[side]}");
            }
        }
        await Hit("tab/3");await Shot("31-三代");Check(a.Moves.Any(m=>m.Generation>=3),"descendants");
        await Hit("system");await Shot("32-星图");
        var pixel=_sky.LakeChartProbe();
        var hit=_sky.PickLake(pixel);
        Check(pixel.X>0&&hit!=null,"chart projection "+pixel);
        GD.Print($"LAKE_MAP t={_world.Seconds} point={pixel} address={hit}");
        Click(pixel);await DockFrame();
        Check(LakeOpen&&_lakeFocus==EquipmentPart(hit!.Value.Kind)&&_lakeIndex==hit.Value.Index,"chart pick "+pixel);
        await Shot("32-点击");await Hit("system");await Hit("open");await Shot("33-返回");
        if(size.X==1280)await LakeViews(folder);
        await Hit("tab/4");await Hit("set/Policy/3");await Hit("set/Drought/1");
        await Hit("year");await Shot("35-自主议会");
        Check(Basin.Drought&&Basin.Policy==3,"natural control");
        await Hit("exit");Check(_world.Digest()==previous&&_choosingStart,"lost home");
        await DockHit("save");await DockHit("read0");await DockHit("loadConfirmed");await Shot("34-读档");
        Check(LakeOpen&&_lakeFocus==LP.NewPort&&_world.Digest()==saved&&Basin.Region.Revision==rev,"new quay restore");
        if(size.X==1280)
        {
            var direct=Timeline.Copy(reference);
            SetChapterWorld(reference,new("同址复测",3,reference.Settings),null,null);
            OpenLake();
            var hashes=new List<string>{"工程年,模拟秒,视角,水量,岸线,版本,显示摘要,独立摘要"};
            for(int i=1;i<=100;i++)
            {
                direct.Step(World.YearSeconds);_world.Step(World.YearSeconds);
                _hideHud=i%3==0;_lakeFollow=i%7==0;
                if(!_lakeFollow)LakeCamera((LV)(i%4),i%4==1?LP.Mirror:LP.Lake);
                await DockFrame();
                string x=_world.Digest(),y=direct.Digest();
                Check(x==y,"lake observation "+i);
                hashes.Add($"{i},{_world.Seconds},{_lakeView},{Basin.Region.Water},{Basin.Region.Shore},{Basin.Region.Revision},{x},{y}");
            }
            File.WriteAllLines(Path.Combine(folder,"百次切镜.csv"),hashes);
            GD.Print("LAKE_CENTURY_OK cameras=100 digest="+direct.Digest());
            _hideHud=false;_lakeFollow=false;
            if(film)await LakeFilm(folder);
        }
        GD.Print($"LAKE_OK version={World.BuildVersion} pixels={size} fonts=100,125 slot=newPort mouse=True generations=3 sides=3");
    }
    private async Task LakeViews(string folder)
    {
        var k=_lakeKit!;
        _hideHud=true;
        var digest=_world.Digest();
        foreach(var p in new[]{LP.Mirror,LP.Shade,LP.Coil,LP.Belt,LP.NewPort,LP.OldPort,LP.Freighter})
        {
            if(!k.Has(p))continue;
            LakeCamera(LV.Close,p);k.Turntable=true;
            for(int i=0;i<12;i++)
            {
                _lakeTurn=i<8?new(i*Mathf.Tau/8,0):new(0,i==8?1.5f:i==9?-1.5f:.15f);
                k.Diagnostics(i<10?0:i-9);
                await DockFrame();await DockFrame();
                await Capture(Path.Combine(folder,$"结构-{p}-{i:00}.png"));
            }
            k.Diagnostics(3);await DockFrame();await DockFrame();
            await Capture(Path.Combine(folder,$"结构-{p}-灰模.png"));
            k.Diagnostics(0);
            if(p is LP.Mirror or LP.Belt)
                for(int i=0;i<6;i++)
                {
                    k.StylePreview=i;_lakeTurn=new(.21f,.16f);
                    await DockFrame();await DockFrame();
                    await Capture(Path.Combine(folder,$"风格-{p}-{i}.png"));
                }
            k.StylePreview=-1;k.Turntable=false;
        }
        LakeCamera(LV.Shore,LP.Lake);await DockFrame();
        k.Eclipse(true);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await Capture(Path.Combine(folder,"夜间.png"));
        GD.Print("LAKE_GEOMETRY "+k.Challenge());
        _hideHud=false;Check(_world.Digest()==digest,"camera mutates simulation");
    }
}
