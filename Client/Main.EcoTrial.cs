using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;

public partial class Main
{
    private ForestTrial? _trial;
    private Vector2 _ecoLook;
    private float _ecoScale;

    // A daily observation point. The base ledger has a finer clock; cumulative
    // downtime comes from its event times, never the number of sampled days.
    private readonly record struct Timber(int Forest,int Saplings,long Regrown,int Made,int Stock,
        int Load,int Received,int Peak,int FullDays,bool Closed);

    private sealed class TimberBook(World origin,int civ,int area)
    {
        private readonly SiteWork _opening=origin.Industry(civ,area,0)!;
        private readonly long _startingGrowth=origin.Resources(origin.HomePlanet(civ),area).TotalRegrown;
        private int _year=origin.Year,_made,_received,_peak;
        private double _full;
        private readonly bool _whole=origin.Seconds==origin.SocialEpoch+(origin.Year-1)*World.YearSeconds;

        public Timber Read(World world,SiteWork site)
        {
            if(_year!=world.Year)
            {
                _made+=site.LastProduced;_received+=site.LastDelivered;_full+=site.LastFullSeconds;
                if(_whole||_year>origin.Year)_peak=Math.Max(_peak,site.LastPeakStock);
                _year=world.Year;
            }
            _peak=Math.Max(_peak,site.Stock);
            if(_whole||_year>origin.Year)_peak=Math.Max(_peak,site.PeakStock);
            var r=world.Resources(world.HomePlanet(civ),area);
            return new(r.Forest,r.Saplings,r.TotalRegrown-_startingGrowth,
                _made+site.Produced-_opening.Produced,site.Stock,site.Load,_received+site.Delivered-_opening.Delivered,
                _peak,(int)Math.Max(0,(_full+site.FullSeconds-_opening.FullSeconds)/World.DaySeconds),site.Closed);
        }
    }

    private sealed class ForestTrial
    {
        public readonly int Planet,Civ,Area;
        public readonly World Origin,Open,Blocked;
        public World Display {get;private set;}
        public readonly List<(Timber A,Timber B)> Record=[];
        public int Full=-1,Release=-1,Split=-1,Arrival=-1;
        public bool Playing,OnB=true,Archived,Abandoned;
        public string Note="";
        public int Day {get;private set;}
        public int End=>Record.Count-1;
        private double _part;
        // Both versions share lighting and time of day, including on cuts.
        public float Clock=>2+(float)(Day+_part)*18/365;
        public ForestTrial(World origin,int civ,int area)
        {
            Origin=origin;Civ=civ;Area=area;Planet=origin.HomePlanet(civ);
            Open=Timeline.Copy(origin);
            Blocked=Timeline.Copy(origin);
            var a=new TimberBook(origin,civ,area);
            var b=new TimberBook(origin,civ,area);
            if(!Blocked.SetRoadClosed(civ,area,0,true))throw new InvalidOperationException("林场道路当前无法封闭。");
            for(int d=0;d<=5*365+90;d++)
            {
                if(d>0){Open.Step(World.DaySeconds);Blocked.Step(World.DaySeconds);}
                if(Open.Geological||Blocked.Geological||Open.Industry(civ,area,0) is not {} left||
                    Blocked.Industry(civ,area,0) is not {} right||Open.HomePlanet(civ)!=Planet||Blocked.HomePlanet(civ)!=Planet)
                {
                    Abandoned=true;
                    break;
                }
                if(Full<0 && right.Stock>=right.Capacity && right.Capacity>0)Full=d;
                // The only variable is this road. A four-year limit also
                // admits worlds that never have the surplus to fill the yard.
                if(Release<0 && (Full>=0?d>=Full+90:d>=4*365))
                {
                    if(!Blocked.SetRoadClosed(civ,area,0,false))throw new InvalidOperationException("林场道路已失效。");
                    Release=d;
                    right=Blocked.Industry(civ,area,0)!;
                }
                var x=a.Read(Open,left);
                var y=b.Read(Blocked,right);
                Record.Add((x,y));
                if(Split<0 && (x.Stock!=y.Stock||x.Load!=y.Load||x.Received!=y.Received||x.Made!=y.Made))Split=d;
                if(Release>=0 && d>Release && Arrival<0 && y.Received>Record[Release].B.Received)Arrival=d;
                if(Release>=0 && d>=Release+365)break;
            }
            if(Abandoned)
            {
                // Only display and archive the last common, still occupied date.
                long at=origin.Seconds+End*World.DaySeconds;
                Open=Timeline.ReplayAt(Open,at);
                Blocked=Timeline.ReplayAt(Blocked,at);
            }
            Display=Timeline.ReplayAt(Blocked,Origin.Seconds);
        }

        public void Seek(int to,bool chooseB)
        {
            to=Math.Clamp(to,0,End);
            long at=Origin.Seconds+to*World.DaySeconds;
            if(to<Day || chooseB!=OnB)
                Display=Timeline.ReplayAt(chooseB?Blocked:Open,at);
            else if(to>Day)
            {
                if(OnB && Day<Release && to>=Release)
                {
                    Display.Step(Origin.Seconds+Release*World.DaySeconds-Display.Seconds);
                    if(!Display.SetRoadClosed(Civ,Area,0,false))throw new InvalidOperationException("复通重演不一致。");
                }
                Display.Step(at-Display.Seconds);
            }
            OnB=chooseB;Day=to;
            if(to==End){Playing=false;_part=0;}
        }

        public void Play(float dt)
        {
            if(!Playing)return;
            _part+=dt*World.YearSeconds/(18d*World.DaySeconds);
            int days=(int)_part;
            if(days==0)return;
            _part-=days;
            Seek(Day+days,OnB);
        }

        public void Archive(SaveStore store)
        {
            if(Archived)return;
            string place=Origin.Regions(Planet)[Area].Name;
            var parent=store.Save(Origin,place+"林场 · 共同起点");
            void SaveRoute(bool blocked)
            {
                string name=place+(blocked?"林场 B · 曾封路":"林场 A · 通行");
                var fork=store.Fork(parent,name);
                var w=store.Load(fork);
                if(blocked)
                {
                    if(!w.SetRoadClosed(Civ,Area,0,true))throw new InvalidDataException();
                    if(Release>=0)
                    {
                        w.Step(Release*World.DaySeconds);
                        if(!w.SetRoadClosed(Civ,Area,0,false))throw new InvalidDataException();
                    }
                }
                w.Step(Open.Seconds-w.Seconds);
                if(w.Digest()!=(blocked?Blocked:Open).Digest())throw new InvalidDataException("重演与对照结果不符。");
                store.Save(w,name,fork.Id,fork.RevisionId);
            }
            SaveRoute(false);SaveRoute(true);
            Archived=true;
            Note="已保存起点和终局 A、B，可从存档继续。";
        }
    }

    private void BeginTrial(bool sample)
    {
        if(!sample && (Town(Area)==null || EcoSite is not { Work.Closed:false }))return;
        try
        {
            World origin;
            if(sample)
            {
                origin=new World(20261212,CivSettings.Partnership with { Ecological=true });
                origin.Step(2*World.YearSeconds);
            }
            else origin=Timeline.Copy(_world);
            origin.Paused=true;
            var trial=new ForestTrial(origin,sample?0:Town(Area)!.CivId,sample?0:Area);
            _trial=trial;
            _ecoLook=_where;_ecoScale=_targetLand;
            _lens=Lens.Woodland;
            _pointer=new(-1,-1);
            RefreshScene();
            if(_towns.FieldAt(trial.Civ,trial.Area,0) is {} f)
            {
                _targetLand=Math.Clamp((Size.Y-213)/(139*f.Plot.Scale),2.4f,MaxSurfaceZoom);
                _where=ClampLook(_towns.ResourceFocus(f)+new Vector2(176/_targetLand,0));
            }
        }
        catch(Exception e) when(DiskProblem(e))
        {
            if(_trial!=null)EndTrial();
            _ecoNotice="这里暂时无法生成对照。可查看白湾示例。";
            if(_testing)throw;
        }
    }

    private void EndTrial()
    {
        _trial=null;
        _lens=Lens.Ecology;
        _targetLand=_ecoScale;_where=_ecoLook;
        _pointer=new(-1,-1);
        RefreshScene();
    }

    private void TrialAction(string key)
    {
        if(_trial is not {} trial)return;
        void Jump(int day)
        {
            if(day<0)return;
            trial.Playing=false;
            trial.Seek(day,trial.OnB);
        }
        switch(key)
        {
            case "close":EndTrial();return;
            case "ecoA":trial.Seek(trial.Day,false);break;
            case "ecoB":trial.Seek(trial.Day,true);break;
            case "ecoBegin":Jump(0);break;
            case "ecoEnd":Jump(trial.End);break;
            case "ecoFull":Jump(trial.Full);break;
            case "ecoSplit":Jump(trial.Split);break;
            case "ecoRelease":Jump(trial.Release);break;
            case "ecoPlay":
                if(trial.Day==trial.End)Jump(0);
                trial.Playing=!trial.Playing;
                break;
            case "ecoArchive":
                try{trial.Archive(Store);}
                catch(Exception e) when(DiskProblem(e))
                {
                    trial.Note="写入未完成，实况保留。请检查存档目录。";
                    if(_testing)throw;
                }
                break;
        }
        RefreshScene();
    }

    private void DrawTrial(ForestTrial t,float w,float h)
    {
        var (a,b)=t.Record[t.Day];
        var now=t.OnB?b:a;
        string place=t.Origin.Regions(t.Planet)[t.Area].Name;
        Shade(new(0,0,w,112),false);
        Caption("林场的两种结局",24,42,23,VPaper,226,false,true);
        Caption(place+"   /   "+When(t.Display),259,43,16,VPale,294,false,true);
        Chip("close","返回实况",new(w-154,22,132,42),VMuted,"close");
        float x=w-366,y=80;
        var frame=new Rect2(x,y,344,536);
        Plate(frame,VGlass,VBorder,16);
        _zones.Add((frame,"hold"));
        void Text(string text,int top,Color color,int scale=14)=>Caption(text,x+22,y+top,scale,color,301);
        Text("同日对照   /   第 "+t.Day+" 天",30,VGold,17);
        Text("从 "+When(t.Origin)+" 起，只有道路安排不同。",58,VMist,13);
        Chip("ecoA","A   保持通行",new(x+18,y+79,150,37),!t.OnB?VActive:VMuted);
        Chip("ecoB",b.Closed?"B   道路封闭":"B   已复通",new(x+176,y+79,150,37),t.OnB?VActive:VMuted);
        void Row(string label,int av,int bv,int n)
        {
            float row=y+144+n*30;
            Caption(label,x+22,row,14,VMist,120);
            Caption(av.ToString(),x+181,row,16,!t.OnB?VSea:VPale,72,true);
            Caption(bv.ToString(),x+273,row,16,t.OnB?VGold:VPale,72,true);
        }
        // Align the two numeric columns explicitly. Values are cumulative
        // since the first shared frame, except current stocks and the peak.
        Caption("A",x+181,y+137,14,VSea,45,true);
        Caption("B",x+273,y+137,14,VGold,45,true);
        Row("可采林木",a.Forest,b.Forest,1);
        Row("已长成",checked((int)a.Regrown),checked((int)b.Regrown),2);
        Row("场存峰值",a.Peak,b.Peak,3);
        Row("满仓天数",a.FullDays,b.FullDays,4);
        Row("当前场存",a.Stock,b.Stock,5);
        Row("车上木材",a.Load,b.Load,6);
        Row("累计进城",a.Received,b.Received,7);
        Stroke(new(x+21,y+371),new(x+323,y+371),VBorder);
        string summary=t.Abandoned?"聚落迁出前的最后共同记录。":
            t.Split<0?"观察期内未出现货物差异。":t.Day<t.Split?"道路状态不同，货物暂时相同。":
            t.Day==t.Split?"首次货差，比较场存与车载。":
            t.Full<0?"四年内没有满仓，按期限复通。":
            t.Day<t.Full?"B 暂停运输，场内仍可备货。":
            t.Day<t.Release?"B 出现满仓，满仓后再等 90 天复通。":
            t.Arrival>=0&&t.Day>=t.Arrival?$"B 复通后第 {t.Arrival-t.Release} 天首次进城。":"B 已复通，等待下次卸货。";
        Text(summary,396,VPaper,14);
        int gap=a.Received-b.Received;
        Text(t.Note!=""?t.Note:gap==0?"两边进城的木材一样多。":
            $"{(gap>0?"A 比 B":"B 比 A")} 多送达 {Math.Abs(gap)} 份木材。",424,VMist,13);
        Chip("ecoArchive",t.Archived?"已分别存档":"保存起点与两条结局",new(x+18,y+450,308,38),t.Archived?VActive:VMuted,"save",15);
        Text("只在副本中推进，返回即可继续原世界。",509,VMist,13);
        string current=t.OnB?"B":"A";
        Plate(new(22,81,286,44),VGlass,VBorder);
        Caption(current+(now.Closed?"  /  道路封闭":"  /  道路通行")+"    已采 "+now.Made+" 份",38,103,15,t.OnB?VGold:VSea,252);
        float left=(w-892)/2,bar=h-69;
        void Choice(string id,string label,int index,int day)
        {
            var r=new Rect2(left+index*149,bar,139,44);
            if(day<0)Caption(label+"未发生",r.GetCenter().X,r.GetCenter().Y,14,VMist,134,true,true);
            else Chip(id,label,r,day==t.Day?VActive:0,"",15);
        }
        Choice("ecoBegin","起点",0,0);
        Choice("ecoSplit","首次货差",1,t.Split);
        Choice("ecoFull","首次满仓",2,t.Full);
        Choice("ecoRelease","复通",3,t.Release);
        Choice("ecoEnd","结局",4,t.End);
        Chip("ecoPlay",t.Playing?"暂停":t.Day==t.End?"重放":"播放",new(left+745,bar,139,44),VLight);
        _hud.DrawRect(new(left,bar-13,884,3),VGlass);
        _hud.DrawRect(new(left,bar-13,884*t.Day/(float)Math.Max(1,t.End),3),t.OnB?VGold:VSea);
    }
}
