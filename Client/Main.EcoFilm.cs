using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private float _filmSecond=-1;
    private const int EcoFps=12;

    // Captions are drawn in the game viewport, and only for the movie export.
    // Counts, cargo, and timings are always read from the worlds on screen.
    private void FilmCaption()
    {
        if(_filmSecond<0)return;
        int sec=(int)_filmSecond;
        var branch=_trial;
        var now=branch?.Display??_world;
        var wood=now.Resources(2,0);
        var yard=now.Industry(0,0,0)!;
        string title=sec switch
        {
            <12=>"林场的两种结局",
            <60=>"01    /    林缘的第一班工人",
            <106=>"02    /    跟着一车木材进城",
            <144=>"03    /    记住这片树林",
            <180=>"04    /    沿河到海边",
            <240=>"05    /    如果封上这条路",
            _=>"06    /    同一天，两条历史"
        };
        string note=sec switch
        {
            <10=>"白湾双城  ·  种子 20261212  ·  地表实机",
            <18=>"点行星降落。白湾正经历最初两年的寒潮。",
            <30=>"打开城外设施。寒潮压低了农田收成，林场暂时停工。",
            <38=>"快进到第三年，观察寒潮过去后的白湾。",
            <46=>"跟随伐木工。右侧能看到工号、岗位和出勤。",
            <54=>yard.BatchNumber==0?"先观察第一批。工人上岗后，要等完工才扣树。":
                $"本年完工 {yard.BatchNumber} 批，林中可采 {wood.Forest} 份。完工才扣树。",
            <63=>$"林场有 {yard.Stock} 份木材，等车来装。此时还没有进城。",
            <73=>$"点跟随运输。车上有 {yard.Load} 份木材，场存同步减少。",
            <86=>"装上车的木材属于在途货物，卸车之前不计入城镇。",
            <95=>$"货车抵达收货点。本年进城 {yard.Delivered} 份，车载 {yard.Load} 份。",
            <106=>"送达的材料用于文明发展。空车沿来路返回。",
            <116=>"收藏这片林地，离开后还能回到同一个机位。",
            <125=>$"伐木点沿林缘移动。本年采下 {wood.Felled} 份，林中还剩 {wood.Forest} 份。",
            <134=>$"看树桩周围。幼林 {wood.Saplings} 份，长成前不能再次砍伐。",
            <144=>$"水分影响生长。这里累计已有 {wood.TotalRegrown} 份幼林长成。",
            <152=>$"地下的矿石无法再生。白湾矿层还剩 {wood.Ore} 份。",
            <160=>$"河水先分给上、下游，白湾草场覆盖率为 {wood.Pasture}%。",
            <164=>"白湾港与石脊共用渔场。两条船都从白湾出海。",
            <171=>$"白湾船上有 {wood.AtSea} 份渔获，尚未计入粮仓。",
            <175=>$"靠岸卸货才计粮。今年白湾已经卸下 {wood.LocalLanded} 份鱼。",
            <180=>"回到收藏的林地。用白湾示例回看第三年的同一起点。",
            <189=>"复制同一时刻的白湾。实况保留，两条历史独立推进。",
            <197=>"先看 A。道路保持通行，木材正常装车、进城。",
            <206=>"再看 B。第三年第一天封路，林场仍可以生产。",
            <215=>$"首个货物差异出现在第 {branch!.Split} 天。对照场存和车载。",
            <224=>$"运输暂停，库存正在积压。场内 {yard.Stock} / {yard.Capacity} 份。",
            <233=>$"第 {branch!.Full} 天，场内装满。伐木工要等库存腾出空间。",
            <240=>"在 B 中再等 90 天。道路恢复通行后，车辆重新出发。",
            <250=>$"先清运场内旧货。复通后第 {branch!.Arrival-branch.Release} 天首次卸车。",
            <260=>"两条历史都走到复通一年后的同一天，镜头位置保持一致。",
            <271=>$"A 始终通行，累计送达 {branch!.Record[^1].A.Received} 份木材。",
            <281=>$"B 累计满仓 {branch!.Record[^1].B.FullDays} 天，送达 {branch.Record[^1].B.Received} 份。",
            <290=>"停工时森林继续生长。比较上方可采林木与累计进城。",
            <296=>"可以分开存下起点和两条结局，接着观察其中任一条历史。",
            _=>"返回实况。收藏的林地仍在原来的时间。"
        };
        float y=Size.Y-171;
        var rect=new Rect2(22,y,652,80);
        Plate(rect,new Color("071b29f4"),VBorder,13);
        _hud.DrawRect(new(22,y+16,3,48),VGold);
        Caption(title,42,y+24,18,VGold,442);
        Caption($"{sec/60:00}:{sec%60:00}    /    05:00",581,y+24,14,VSea,151,true);
        Caption(note,42,y+54,16,VPale,611);
        _hud.DrawRect(new(39,y+77,614*_filmSecond/300f,2),VSea);
    }

    private async Task EcologyFilm(string folder)
    {
        bool proof=OS.GetCmdlineUserArgs().Contains("--proof");
        Check(_world.Ecological && _world.Settings.Cooperation,"film preset");
        for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        _pointer=new(-1,-1);
        int shots=0;
        const float dt=1f/EcoFps;
        // Variable playback speed is presentation only. Never edit resources
        // or force a haul, a completed batch, regrowth, or a full yard.
        for(int frame=0;frame<300*EcoFps;frame++)
        {
            float t=_filmSecond=frame/(float)EcoFps;
            int sec=(int)t;
            bool cut=frame%EcoFps==0;
            static double From(float t,int begin,int end,int dayA,int dayB)
                =>dayA+(dayB-dayA)*Math.Clamp((t-begin)/(double)(end-begin),0,1);
            if(cut)switch(sec)
            {
                case 10:VistaAct("land");break;
                case 15:VistaAct("fields");break;
                case 19:VistaAct("field0");break;
                case 38:VistaAct("watchWorker");Check(_watchWorker>=0,"film cutter");break;
                case 54:VistaAct("watchWorker");break;
                case 63:VistaAct("ride");Check(_ride && SelectedField!.Value.Work.Load>0,"film real load");break;
                case 103:VistaAct("ride");break;
                case 106:VistaAct("ecoField");break;
                case 111:VistaAct("ecoPin");break;
                case 144:VistaAct("eco1");break;
                case 152:VistaAct("eco2");break;
                case 160:VistaAct("eco3");break;
                case 175:VistaAct("ecoReturn");break;
                case 180:
                    VistaAct("ecoSample");
                    Check(_trial is { Full:>=0, Release:>=0, Split:>0 },"film experiment");
                    break;
                case 189:TrialAction("ecoA");break;
                case 197:TrialAction("ecoBegin");TrialAction("ecoB");break;
                case 206:TrialAction("ecoSplit");break;
                case 224:TrialAction("ecoFull");break;
                case 237:TrialAction("ecoRelease");break;
                case 257:TrialAction("ecoEnd");break;
                case 260:TrialAction("ecoA");break;
                case 271:TrialAction("ecoB");break;
                case 281:TrialAction("ecoA");break;
                case 286:TrialAction("ecoB");break;
                case 296:TrialAction("close");break;
            }
            if(_trial is {} trial)
            {
                int index=sec switch
                {
                    >=189 and <197=>(int)From(t,189,197,0,145),
                    >=197 and <206=>(int)From(t,197,206,0,trial.Split),
                    >=211 and <224=>(int)From(t,211,224,trial.Split,trial.Full),
                    >=228 and <237=>(int)From(t,228,237,trial.Full,trial.Release),
                    >=237 and <248=>(int)From(t,237,248,trial.Release,trial.Arrival+22),
                    >=248 and <257=>(int)From(t,248,257,trial.Arrival+22,trial.End),
                    _=>trial.Day
                };
                trial.Seek(index,trial.OnB);
            }
            else if(Landed)
            {
                _world.Paused=true;
                double days=sec switch
                {
                    <30=>From(t,12,30,0,250),
                    <38=>From(t,30,38,250,730),
                    <54=>From(t,38,54,730,750),
                    <63=>From(t,54,63,750,759),
                    <86=>From(t,63,86,759,790),
                    <106=>From(t,86,106,790,822),
                    <125=>From(t,106,125,822,1086),
                    <134=>From(t,125,134,1086,1460),
                    <144=>From(t,134,144,1460,1520),
                    <152=>From(t,144,152,1520,1560),
                    <160=>From(t,152,160,1560,1825),
                    <175=>From(t,160,175,1825,1900),
                    <180=>From(t,175,180,1900,1940),
                    _=>From(t,296,300,1940,1950)
                };
                long at=(long)(days*World.DaySeconds);
                _world.Step(Math.Max(0,at-_world.Seconds));
                _lastYear=_world.Reports.Count;
                _simTime=2+t*.81f;
                _bulletinLife=0;_newHere=false;
            }
            AdvanceVista(dt);
            if(cut && sec%15==0)
            {
                var w=_trial?.Display??_world;
                GD.Print($"ECO_FILM second={sec} year={w.Year} day={w.Day} scene={_lens} forest={w.Resources(2,0).Forest} cargo={w.Industry(0,0,0)?.Load}");
            }
            if(proof && (!cut || sec%3!=0))continue;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            Check(image.SaveJpg(Path.Combine(folder,$"eco-{frame:0000}.jpg"),.96f)==Error.Ok,"eco movie write");
            shots++;
        }
        _filmSecond=-1;
        GD.Print($"ECO_FILM_OK frames={shots} fps={EcoFps} seconds=300 proof={proof}");
    }
}
