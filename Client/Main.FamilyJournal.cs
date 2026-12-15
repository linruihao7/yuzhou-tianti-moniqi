using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private int _kinSelection,_kinFocusPlace;
    private bool _followKin,_onlyMarked;
    private FamilyAlbum? _album;
    private (int Person,int Count,MemoryEntry[] Events) _memoIndex;

    private void ResetFamilyView()
    {
        _kinSelection=_kinFocusPlace=0;
        _followKin=_onlyMarked=_kinAtWork=false;
        _memoIndex=default;
        _album=null;
        if(!_world.HasFamilies)return;
        try
        {
            _album=new(_archivePath,_world);
            _kinSelection=_album.Marked(_world).FirstOrDefault()?.Id??0;
        }
        catch(Exception e) when(DiskProblem(e)){_notice="收藏簿无法打开，原文件已保留。";}
    }

    private Resident? KinPerson=>_world.Person(_kinSelection)??
        _world.People.FirstOrDefault(p=>p.Planet==Planet && p.Region==Area && p.Alive)??
        _world.People.FirstOrDefault(p=>p.Planet==Planet && p.Alive)??_world.Person(1);
    private string KinTown(Resident who)=>_world.Regions(who.Planet)[who.Region].Name;
    private string KinStatus(Resident who)
    {
        if(!who.Alive)return $"第 {who.Died} 年离世";
        if(who.Kind<0 || who.Journey>0 || who.Retired)return _world.Occupation(who);
        // A biography records the last settled year. Use today's roster for
        // leave and openings so the caption agrees with the visible worker.
        var roster=_world.Industry(who.Office,who.Region,who.Kind)?.Workers;
        if(roster!=null)foreach(var shift in roster)
            if(shift.Id==who.Worker)return shift.Sick?"休养中":_world.Occupation(who);
        return "等候开工";
    }
    private void MarkKin(Resident p,bool value)
    {
        if(_album==null){Tell("收藏簿暂时无法写入。仍可从人物名册查找。");return;}
        try{_album.Set(_world,p.Id,value);}
        catch(Exception e) when(DiskProblem(e)){Tell("没有保存这次收藏，原有记录不变。");}
    }

    private Vector2 KinPoint(Resident p)
    {
        if(_kinFocusPlace>0 && TrailPlace(_kinFocusPlace) is {} former)
        {
            if(former.Id==p.LastWorkplace && _kinAtWork && p.LastTrade>=0 &&
               _towns.FieldAt(former.CivId,former.RegionId,p.LastTrade) is {} office && former.Active)return office.Center;
            return _towns.FrontierPoint(former.Id)??VistaLand.Site(former.RegionId);
        }
        if(p.Alive && _towns.Worker(p.Worker) is {} active)return active.Position;
        return _towns.FrontierPoint(p.Journey>0?-p.Journey:p.Home)??VistaLand.Site(p.Region);
    }
    private bool _kinAtWork;
    private void TrackFamily()
    {
        if(KinPerson is not {} p || p.Planet!=Planet || _kinFocusPlace>0)return;
        SelectSite(p.Region);
        _where=ClampLook(KinPoint(p)+new Vector2(166/_targetLand,-3));
    }
    private void SelectMember(Resident p,bool relations=false)
    {
        if(!relations && p.Home==0 && _world.Haven?.Person(p.Id) is {} rider)
        {
            _followKin=false;OpenHaven();WatchHavenPerson(rider.Id);RefreshScene();return;
        }
        if(p.Planet!=Planet){_body=_seenBody=p.Planet;SelectSite(p.Region);RefreshScene();}
        ShowJournal(4);
        _kinSelection=p.Id;_kinFocusPlace=0;_kinAtWork=false;
        _journalPage=relations?1:0;_journalScroll=0;
        _followKin=true;
        _targetLand=_towns.Worker(p.Worker)!=null?5.25f:p.Journey!=0?3.1f:1.9f;
        TrackFamily();
    }
    private void VisitFamilySite(int id,bool workplace)
    {
        if(TrailPlace(id) is not {} home)return;
        _followKin=false;_kinFocusPlace=id;_kinAtWork=workplace;
        if(home.PlanetId!=Planet){_body=_seenBody=home.PlanetId;SelectSite(home.RegionId);RefreshScene();}
        CentreStory(home.RegionId,workplace?3.35f:2.21f);
        if(KinPerson is {} p)_where=ClampLook(KinPoint(p)+new Vector2(166/_targetLand,-9));
    }

    private void FamilyAction(string key)
    {
        if(key.StartsWith("show") || key.StartsWith("origin"))
        {
            bool past=key.StartsWith("origin");
            if(_world.Person(int.Parse(key[(past?6:4)..])) is {} member)
            {
                SelectMember(member,past);
                if(past)VisitFamilySite(member.FirstHome,false);
            }
            return;
        }
        if(KinPerson is not {} p)return;
        switch(key)
        {
            case "track":if(_followKin)_followKin=false;else SelectMember(p);break;
            case "pin":MarkKin(p,_album?.Contains(p)!=true);break;
            case "home":VisitFamilySite(p.FirstHome,false);break;
            case "last":VisitFamilySite(p.LastWorkplace,true);break;
            case "filter":_onlyMarked=!_onlyMarked;_journalScroll=0;break;
            case "family":_journalPage=1;_journalScroll=0;break;
        }
    }

    private void DrawFamily()
    {
        JPages("一生","家谱","名册");
        if(KinPerson is not {} p)
        {
            JParagraph("这里还没有登记家庭。等第一座聚落分派岗位，再来了解他们。",170,VPale,19);
            return;
        }
        _kinSelection=p.Id;
        if(_journalPage==2){DrawFamilyIndex();return;}
        int age=p.Age(_world.ElapsedYears);
        JLine(p.Name,161,VPaper,21,0,108);
        JLine($"第 {p.Generation} 代  ·  {age} 岁",162,VMist,14,110,123);
        bool pinned=_album?.Contains(p)==true;
        JChip("family:pin",pinned?"已收藏":"收藏",237,145,73,pinned?VActive:VMuted,14,32);
        string place=p.Journey>0?"前往"+KinTown(p):KinTown(p);
        string choice=_world.PersonPath(p.Id) switch
        {
            null=>World.Inclination(p),PathKind.Common=>"保留原身",{} path=>Paths.Name(path)+"飞升"
        };
        JLine(place+"  ·  "+KinStatus(p)+"  ·  "+choice,198,VSea,15);
        if(_journalPage==1){DrawKinTree(p);return;}
        JChip("family:track",_followKin?"放开镜头":p.Alive?"跟随本人":"去最后住处",0,219,151,_followKin?VActive:VLight);
        JChip("family:family",p.Alive?"认识家人":p.Children>0?"追踪后人":"查阅家谱",158,219,152,VMuted);
        string work=p.Service==0?"本年结束后核对出勤":$"出勤 {p.Service} 天  ·  熟练 {p.Skill} 级";
        JLine(work,280,VPale,14);
        JLine("工号 "+p.Worker+(p.Delivered>0?$"  ·  送达 {p.Delivered} 单位":""),304,VMist,14);
        var history=_world.Biographies;
        if(_memoIndex.Person!=p.Id || _memoIndex.Count!=history.Count)
            _memoIndex=(p.Id,history.Count,history.Where(m=>m.Person==p.Id).Reverse().ToArray());
        var entries=_memoIndex.Events;
        _journalScroll=Math.Clamp(_journalScroll,0,Math.Max(0,(entries.Length-1)/2));
        int line=0;
        foreach(var item in entries.Skip(2*_journalScroll).Take(2))
        {
            string when=item.Year<=0?"初见":$"{item.Year} 年";
            string detail=item.Text.Split("，工号 ")[0].Split("，沿用工号 ")[0];
            JParagraph(when+"  "+detail,331+line++*49,line==1?VGold:VPale,18);
        }
        JPager(entries.Length,2,"经历");
    }

    private void DrawKinTree(Resident p)
    {
        var list=new List<(string Title,Resident Who)>();
        void Add(int id,string title)
        {
            if(_world.Person(id) is {} k)list.Add((title,k));
        }
        foreach(var k in _world.ChildrenOf(p.Id))Add(k.Id,"子女");
        Add(p.Partner,"伴侣");
        foreach(var k in _world.Descendants(p.Id).Where(c=>c.Generation>p.Generation+1))
            Add(k.Id,k.Generation==p.Generation+2?"孙辈":$"第{k.Generation}代");
        Add(p.Father,"父亲");Add(p.Mother,"母亲");
        _journalScroll=Math.Clamp(_journalScroll,0,Math.Max(0,(list.Count-1)/3));
        int i=0;
        if(list.Count==0)JParagraph("没有已登记的亲属。可以回看本人的经历、故居与工作地点。",246,VMist,18);
        foreach(var (title,who) in list.Skip(3*_journalScroll).Take(3))
            JChip("family:show"+who.Id,title+" · "+who.Name+"   "+KinTown(who)+" "+(who.Alive?_world.Occupation(who):"已故")+"  ›",0,217+i++*40,310,VMuted,14,35);
        JPager(list.Count,3,p.Children==0?"尚无后人":"点名字接着看",340,true);
        JChip("family:home","回看故居",0,385,150,_kinFocusPlace==p.FirstHome&&!_kinAtWork?VActive:VMuted);
        if(p.LastWorkplace>0)JChip("family:last","最后的岗位",158,385,152,_kinAtWork?VActive:VMuted);
        if(TrailPlace(p.FirstHome) is {} old)
        {
            string addr=_world.Regions(old.PlanetId)[old.RegionId].Name;
            JLine(old.Active?$"故居在{addr} · 聚落 {old.Id}":$"{addr}旧址 · 第 {old.Ended} 年废弃",445,old.Active?VMist:VGold,14);
        }
    }
    private void DrawFamilyIndex()
    {
        var list=(_onlyMarked?_album?.Marked(_world)??[]:_world.People).OrderByDescending(p=>p.Id).ToArray();
        _journalScroll=Math.Clamp(_journalScroll,0,Math.Max(0,(list.Length-1)/5));
        JLine(_onlyMarked?$"我的收藏 · {list.Length} 人":$"有记录的居民 · {list.Length} 人",163,VPaper,15,0,189);
        JChip("family:filter",_onlyMarked?"看全部":"只看收藏",198,146,112,_onlyMarked?VActive:VMuted);
        int i=0;
        foreach(var p in list.Skip(5*_journalScroll).Take(5))
        {
            string title=p.Name+"  ·  "+KinTown(p)+"  ·  "+KinStatus(p);
            JChip("family:show"+p.Id,title,0,197+i++*44,310,p.Id==_kinSelection?VActive:VMuted,15,39);
        }
        if(list.Length==0)JParagraph("进入一位居民的「一生」，点收藏就能把他记在这里。",223,VMist,18);
        JPager(list.Length,5,"本条历史",423,true);
    }

    private void DrawKinMarker(float w,float h)
    {
        if(KinPerson is not {} who || who.Planet!=Planet)return;
        string text;
        if(_kinFocusPlace>0 && TrailPlace(_kinFocusPlace) is {} past)
            text=_kinAtWork?"最后的岗位":past.Active?"故居":"故居遗址";
        else text=_towns.Worker(who.Worker)!=null || who.Journey!=0?who.Name:who.Name+(who.Alive?" · 住处":" · 故居");
        var p=MapPoint(KinPoint(who));
        var chip=new Rect2(new Vector2(p.X-72,p.Y-90),new(144,30));
        if(p.X<81 || p.X>w-460 || p.Y>h-78 || p.Y<167 || Episode!=null && chip.Intersects(new(20,76,337,100)))return;
        var c=who.Alive?VSea:VGold;
        Stroke(chip.GetCenter()+new Vector2(0,15),p-Vector2.Down*17,new(c,.79f),1.5f);
        float r=Math.Clamp(_scaleLand*4.7f,14,30);
        _hud.DrawArc(p,r,-2.6f,-.54f,21,c,2.2f,true);
        _hud.DrawArc(p,r,.54f,2.6f,21,c,2.2f,true);
        Plate(chip,new("071924ed"),new(c,.65f),8);
        Caption(text,chip.GetCenter().X,chip.GetCenter().Y,14,c,134,true);
    }
}
