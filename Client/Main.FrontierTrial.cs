using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;

public partial class Main
{
    private ForkHistory? _forks;
    private Vector2 _forkLook;
    private float _forkZoom;
    private bool _forkLock;

    // Only the B copy receives the road closure. The same year-end decision
    // that sends an actual team is also what supplies the chapter markers.
    private sealed class ForkHistory
    {
        public readonly World Origin,Open,Closed;
        public World A {get;private set;}
        public World B {get;private set;}
        public World Display=>OnB?B:A;
        public readonly int Mother,Planet=FrontierStory.Planet,Civ=FrontierStory.Civ,Region=FrontierStory.Region;
        public readonly int Split=-1,Departure=-1,Arrival=-1,Founded=-1,Target=-1,Team=-1;
        public const int End=6*365;
        public int Day {get;private set;}
        public bool Playing,OnB,Archived,Home;
        public string Note="";
        private double _rest;
        private int _focusDate=-1;
        private (Vector2 Focus,float Zoom) _anchor;

        public ForkHistory()
        {
            Origin=FrontierStory.Start();Origin.Paused=true;
            Mother=Origin.Place(Civ,Region)?.Id??throw new InvalidOperationException("没有母城。");
            A=Timeline.Copy(Origin);B=Timeline.Copy(Origin);
            if(!FrontierStory.Change(B))throw new InvalidOperationException("道路状态无法修改。");
            Open=Timeline.Copy(A);Closed=Timeline.Copy(B);
            for(int d=365;d<=End;d+=365)
            {
                Open.Step(World.YearSeconds);Closed.Step(World.YearSeconds);
                if(Split<0 && Decision(Open)!=Decision(Closed))Split=d;
                if(Team<0 && (Trip(Open)??Trip(Closed)) is {} t)
                {
                    Team=t.Id;Target=t.Target;
                    Departure=(int)((t.Departed-Origin.Seconds)/World.DaySeconds);
                    Arrival=(int)((t.Arrival-Origin.Seconds+World.DaySeconds-1)/World.DaySeconds);
                }
                if(Team>0 && Founded<0 && (Destination(Open)??Destination(Closed))!=null)Founded=d;
            }
        }

        private (string Kind,int Target) Decision(World w)
        {
            var r=w.Reports[^1].Rows.FirstOrDefault(r=>r.CivId==Civ && r.RegionId==Region && r.PlanetId==Planet);
            return (r?.Choice.Kind??"",r?.TargetId??-1);
        }

        public FrontierTrip? Trip(World w)=>w.Expeditions.FirstOrDefault(e=>e.ParentId==Mother);
        public FrontierPlace? Destination(World w)=>Target<0?null:w.Places.LastOrDefault(p=>p.Active && p.ParentId==Mother &&
            p.RegionId==Target && p.PlanetId==Planet);
        public FrontierPlace? Source(World w)=>w.Places.FirstOrDefault(p=>p.Id==Mother && p.Active);
        public bool AtHome=>Home || Departure<0 || Day<Departure;
        public long Focus=>AtHome?Mother:Trip(Display) is {} car?-car.Id:Destination(Display)?.Id??0;
        public float Clock=>1+(Day+(float)_rest)*12/365;

        public (Vector2 Focus,float Zoom) Anchor(VistaVillage towns)
        {
            // Cache the actual anchor, so an A/B switch cannot move the camera
            // when its corresponding settlement does not exist in one branch.
            if(_focusDate==Day)return _anchor;
            _focusDate=Day;
            if(AtHome)
            {
                if(towns.FieldAt(Civ,Region,2) is {} mine)
                    return _anchor=(mine.Plot.Center,2.55f);
                return _anchor=(VistaLand.Site(Region),1.96f);
            }
            var travelling=Trip(A)??Trip(B);
            var scale=travelling==null?2.04f:travelling.Stage==TrailStage.Travel?3.15f:3.9f;
            if(Focus!=0 && towns.FrontierPoint(Focus) is {} pt)return _anchor=(pt,scale);
            var point=VistaLand.Site(Target);
            if(travelling is {Stage:TrailStage.Travel})
                point=VistaLand.Site(Region).Lerp(point,(float)travelling.Progress);
            return _anchor=(point,scale);
        }
        public void SwitchCamera(){Home=!Home;_focusDate=-1;}

        public void Jump(int when)
        {
            Playing=false;_rest=0;
            Seek(when);
        }

        public void Seek(int when)
        {
            int to=Math.Clamp(when,0,End);
            if(to==Day)return;
            long at=Origin.Seconds+to*World.DaySeconds;
            if(to<Day)
            {
                A=Timeline.ReplayAt(Open,at);
                B=Timeline.ReplayAt(Closed,at);
            }
            else
            {
                A.Step(at-A.Seconds);
                B.Step(at-B.Seconds);
            }
            Day=to;
            if(Day==End){Playing=false;_rest=0;}
        }

        public void Play(float dt)
        {
            if(!Playing)return;
            _rest+=dt*(Day<Departure?80:Day<Founded?16:88);
            int days=(int)_rest;
            if(days<1)return;
            _rest-=days;
            Seek(Day+days);
        }

        public void Archive(SaveStore store)
        {
            if(Archived)return;
            var parent=store.Save(Origin,"矿镇 · 共同起点");
            foreach(bool blocked in new[]{false,true})
            {
                string label=blocked?"矿镇 B · 矿路封闭":"矿镇 A · 自然发展";
                var fork=store.Fork(parent,label);
                var w=store.Load(fork);
                if(blocked && !FrontierStory.Change(w))throw new InvalidDataException();
                w.Step(End*World.DaySeconds);
                if(w.Digest()!=(blocked?Closed:Open).Digest())throw new InvalidDataException("拓荒历史重演有差异。");
                store.Save(w,label,fork.Id,fork.RevisionId);
            }
            Archived=true;Note="已保存。可从存档接着观察。";
        }
    }

    private void BeginForks()
    {
        try
        {
            _forkLook=_where;_forkZoom=_targetLand;_forkLock=_trailLock;
            _forks=new ForkHistory();
            _lens=Lens.Forks;
            _pointer=new(-1,-1);_bulletinLife=0;
            RefreshScene();
        }
        catch(Exception ex) when(DiskProblem(ex))
        {
            if(_forks!=null)EndForks();
            _trailNotice="这次对照没有成功，原世界已保留。";
            _trailNoticeAt=_world.Seconds;
            if(_testing)throw;
        }
    }

    private void EndForks()
    {
        _forks=null;
        _lens=Lens.Frontier;_where=_forkLook;_targetLand=_forkZoom;_trailLock=_forkLock;
        _pointer=new(-1,-1);
        RefreshScene();
    }

    private void ForkAction(string key)
    {
        if(_forks is not {} t)return;
        switch(key)
        {
            case "close":EndForks();return;
            case "forkA":t.OnB=false;break;
            case "forkB":t.OnB=true;break;
            case "forkHome":t.SwitchCamera();break;
            case "forkStart":t.Jump(0);break;
            case "forkSplit":t.Jump(t.Split);break;
            case "forkArrival":t.Jump(t.Arrival);break;
            case "forkFound":t.Jump(t.Founded);break;
            case "forkEnd":t.Jump(ForkHistory.End);break;
            case "forkPlay":
                if(t.Day==ForkHistory.End)t.Jump(0);
                t.Playing=!t.Playing;
                break;
            case "forkArchive":
                try{t.Archive(Store);}
                catch(Exception ex) when(DiskProblem(ex))
                {
                    t.Note="存档未完成，实况不受影响。";
                    if(_testing)throw;
                }
                break;
        }
        RefreshScene();
    }

    private void DrawForks(ForkHistory t,float w,float h)
    {
        var a=t.A;var b=t.B;
        var homeA=t.Source(a);var homeB=t.Source(b);
        var destA=t.Destination(a);var destB=t.Destination(b);
        var teamA=t.Trip(a);var teamB=t.Trip(b);
        string place=t.Origin.Regions(t.Planet)[t.Region].Name;
        string other=t.Target<0?"未定":t.Origin.Regions(t.Planet)[t.Target].Name;
        Shade(new(0,0,w,106),false);
        Caption("矿镇的第二次选择",24,42,23,VPaper,246,false,true);
        Caption(When(t.Display),290,43,18,VPale,236,false,true);
        Chip("close","返回实况",new(w-154,22,132,42),VMuted,"close");
        float x=w-366,y=80;
        var frame=new Rect2(x,y,344,536);
        Plate(frame,VGlass,VBorder,16);_zones.Add((frame,"hold"));
        void Text(string msg,int top,Color tint,int px=14)=>Caption(msg,x+22,y+top,px,tint,300);
        Text($"同日对照   ·   {place}",30,VGold,18);
        Text("从第 "+t.Origin.Year+" 年起，B 只"+FrontierStory.Condition+"。",57,VMist);
        Chip("forkA","A   自然发展",new(x+18,y+78,150,37),!t.OnB?VActive:VMuted);
        Chip("forkB","B   封闭矿路",new(x+176,y+78,150,37),t.OnB?VActive:VMuted);
        void Row(int n,string label,string left,string right)
        {
            int r=138+n*30;
            Caption(label,x+22,y+r,14,VMist,120);
            Caption(left,x+176,y+r,15,t.OnB?VPale:VSea,88,true);
            Caption(right,x+274,y+r,15,t.OnB?VGold:VPale,88,true);
        }
        string Local(FrontierPlace? p)=>p?.Trade.Label()??"—";
        string Count(FrontierPlace? p)=>p?.Population.ToString()??"—";
        string Stock(FrontierPlace? p)=>p?.Stock.ToString()??"—";
        string Path(FrontierTrip? q,FrontierPlace? p)=>q?.Stage.Label()??(p!=null?"定居":"—");
        Row(0,"母城人口",Count(homeA),Count(homeB));
        Row(1,"母城存粮",Stock(homeA),Stock(homeB));
        Row(2,"母城产业",Local(homeA),Local(homeB));
        Row(3,"可采矿料",a.Resources(t.Planet,t.Region).Ore.ToString(),b.Resources(t.Planet,t.Region).Ore.ToString());
        Row(4,"拓荒队人数",(teamA?.People??0).ToString(),(teamB?.People??0).ToString());
        Row(5,"去向",Path(teamA,destA),Path(teamB,destB));
        string dest=t.Day<t.Departure?"落点":other;
        Row(6,dest+"人口",Count(destA),Count(destB));
        Row(7,dest+"存粮",Stock(destA),Stock(destB));
        Row(8,dest+"产业",Local(destA),Local(destB));
        Stroke(new(x+18,y+398),new(x+326,y+398),VBorder);
        var car=t.Trip(t.Display);
        var occupant=t.Destination(t.Display);
        var news=t.Display.FrontierLog.LastOrDefault(n=>n.Seconds>t.Origin.Seconds &&
            (n.PlaceId==t.Mother || n.PlaceId==occupant?.Id) && n.Kind is "Depart" or "Found" or "Survey" or "Trade" or "Return");
        string note=t.Note!=""?t.Note:t.Day<t.Split||t.Split<0?"在副本中观察。按左右键切换同一天的两条历史。":
            t.Day==t.Split?$"A {(teamA==null?"留守":"出发")}，B {(teamB==null?"留守":"出发")}。"+(teamA!=null && teamB==null?"矿路封闭后，工具无法运出。":"") :
            car!=null?$"{car.People} 人{car.Stage.Label()}，余粮 {car.Food} 份、工具 {car.Tools} 份。":
            !t.AtHome && occupant==null && t.Day>=t.Arrival?$"{other}没有这批定居者。切换另一条历史，对照同一处落点。":
            t.Day==ForkHistory.End && occupant!=null?$"{other}已成为{occupant.Trade.Label()}。母城现有 {t.Source(t.Display)?.Population??0} 人。":
            news?.Text??t.Source(t.Display)?.Reason??"母城已经没有居民。";
        FrontierLines(note,x+22,y+423,2,VPaper);
        Chip("forkArchive",t.Archived?"已分别保存":"保存起点与两条结局",new(x+18,y+477,308,40),t.Archived?VActive:VMuted,"save",15);
        string label=t.AtHome?place+"  ·  母城":car!=null?$"拓荒队 {car.Id}  ·  {car.Stage.Label()}":
            occupant!=null?other+"  ·  新城":other+"  ·  未在此建城";
        Plate(new(22,81,282,44),VGlass,VBorder);
        Caption((t.OnB?"B":"A")+"   /   "+label,39,103,15,t.OnB?VGold:VSea,248);
        if(t.Day>=t.Departure && t.Departure>=0)
            Chip("forkHome",t.Home?"跟去落点":"看母城",new(313,81,117,44),VMuted);
        float left=(w-892)/2,bar=h-69;
        void Go(string id,string text,int n,int day)
        {
            var rect=new Rect2(left+n*149,bar,139,44);
            if(day<0)Caption(text+"未发生",rect.GetCenter().X,rect.GetCenter().Y,14,VMist,133,true,true);
            else Chip(id,text,rect,day==t.Day?VActive:0);
        }
        Go("forkStart","起点",0,0);
        Go("forkSplit","首次分歧",1,t.Split);
        Go("forkArrival","扎营",2,t.Arrival);
        Go("forkFound","建城",3,t.Founded);
        Go("forkEnd","六年后",4,ForkHistory.End);
        Chip("forkPlay",t.Playing?"暂停":t.Day==ForkHistory.End?"重放":"播放",new(left+745,bar,139,44),VLight);
        _hud.DrawRect(new(left,bar-13,884,3),VGlass);
        _hud.DrawRect(new(left,bar-13,884*t.Day/(float)ForkHistory.End,3),t.OnB?VGold:VSea);
    }
}
