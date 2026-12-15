using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    // Camera zoom, orbit playback and pausing may change the sky HUD before
    // a player has chosen a campaign. Only an actual choice ends the offer.
    private bool _choosingStart;
    private bool PathOpening=>_choosingStart && _body==2 && _lens==Lens.None && _filmSecond<0;
    private bool _pathBrush,_pauseEra,_slowMilestones;
    private int _pathTab,_pathRange=1,_pathDose=2,_pathOffset;
    private Influence _power;
    private static readonly string[] PathTabs=["文明进展","水土","生灵","天象","援助","知识线索","地方记事"];
    private static readonly Influence[][] Palette=[
        [],[Influence.Rain,Influence.Dry,Influence.Spring,Influence.Channel,Influence.Marsh,Influence.Vein,Influence.Pass],
        [Influence.Woods,Influence.Fish,Influence.Crop],[Influence.Warm,Influence.Frost,Influence.Storm,Influence.Clear],
        [Influence.Crates,Influence.Hold],
        [Influence.Echo,Influence.Joint,Influence.Bloom,Influence.Archive,Influence.Grove,Influence.Charter],[]];
    private FrontierPlace? PathTown=>Town(Area) is {} t?_world.Place(t.CivId,Area):null;
    private Preview? SelectedPower()=>_world.PreviewInfluence(Planet,Area,_power,
        World.IsWeather(_power)||_power==Influence.Crates?_pathDose:1,_pathRange,Town(Area)?.CivId??-1);
    private string ActionTitle(Influence k)=>k==Influence.Hold && PathTown is {} p && _world.FrozenEra(p.CivId)?
        "恢复发展":World.IsClue(k)?Paths.Name(k==Influence.Charter?PathKind.Common:(PathKind)(1+(int)k-(int)Influence.Echo))
            +" · "+InfluenceInfo.Label(k):InfluenceInfo.Label(k);
    private string BlockedPower()=>_power==Influence.Clear?"此处没有需要结束的天气":
        _world.LandscapeLimitReached(Planet,Area,_power,_pathRange)?
            $"范围内已有地区今年用过「{InfluenceInfo.Label(_power)}」，请缩小范围或明年再试":
        PathTown==null?"请点一处有人居住的城镇":
        _power==Influence.Crates?"上一次的粮箱还在路上":"本镇已有这条线索，重复赠予无效";
    private bool PathMessage(YearReport report,Settlement place,int era)
    {
        var d=_world.Development(place.CivId);
        if(_pauseEra && !_world.FrozenEra(place.CivId) &&
            (d.ProjectId!=3 && d.Required>0 && d.Required-d.Progress<=10 &&
              _world.DevelopmentHistory.LastOrDefault(e=>e.CivId==place.CivId && e.Year==report.Year && e.Kind=="Research")
                is {} job && job.OldProgress<d.Required-10 ||
              era==6 && _world.Station(Planet).ReadyYear==report.Year))
        {
            _world.Paused=true;Tell("临近时代突破，已暂停 · 按空格继续");return true;
        }
        if(era>0 && CityAges.ChangedAt(_world,place.CivId,era)==report.EndSeconds)
        {
            if(_slowMilestones)_lensSpeed=0;
            Tell(_world.Civilizations[place.CivId].Name+"进入"+CityAges.Title(_world,era)+(era<7?" · 各城逐步采用":" · 中继入轨"));return true;
        }
        var entry=_world.PathLog.Reverse().TakeWhile(x=>x.Year==report.Year)
            .FirstOrDefault(x=>x.Planet==Planet && x.Region==Area && x.Kind is "飞升" or "选路" or "融合" or "试点" or "表决" or "送达" or "应用");
        if(entry==null)return false;
        if(_slowMilestones && entry.Kind is "飞升" or "试点" or "融合")_lensSpeed=0;
        Tell(Place(Area)+" · "+entry.Text);return true;
    }

    private void PathAction(string key)
    {
        if(key=="land"){_lens=Lens.None;Descend();return;}
        if(!_world.HasPaths || _world.Geological)return;
        if(!Landed)return;
        if(key.StartsWith("tab"))
        {
            _pathTab=key[^1]-'0';_pathBrush=false;_pathOffset=0;
            _lens=Lens.Paths;_hideHud=false;_chosenTool=null;
            if(Palette[_pathTab].Length>0)_power=Palette[_pathTab][0];
            return;
        }
        if(_lens!=Lens.Paths)return;
        if(key.StartsWith("tool")){_power=(Influence)int.Parse(key[4..]);return;}
        if(key.StartsWith("range")){_pathRange=key[^1]-'0';return;}
        if(key.StartsWith("dose")){_pathDose=key[^1]-'0';return;}
        if(key.StartsWith("person"))
        {
            int id=int.Parse(key[6..]);if(_world.Person(id)==null)return;
            ShowJournal(4);_kinSelection=id;_followKin=true;_kinFocusPlace=0;return;
        }
        if(key.StartsWith("town"))
        {
            var choices=_world.Settlements.Where(t=>t.PlanetId==Planet && t.Population>0)
                .OrderBy(t=>t.RegionId).ThenBy(t=>t.CivId).ToArray();
            if(choices.Length==0)return;
            int now=Array.FindIndex(choices,t=>t.RegionId==Area && t.CivId==Town(Area)?.CivId);
            var target=choices[(now+(key=="townNext"||now<0?1:-1)+choices.Length)%choices.Length];
            _focus=target.CivId;SelectSite(target.RegionId);_pathOffset=0;
            _look=_where=VistaLand.Site(Area);return;
        }
        switch(key)
        {
            case "close":VistaBack();break;
            case "aim":_pathBrush=true;break;
            case "back":_pathBrush=false;break;
            case "accept":
                if(SelectedPower() is {} preview){_chosenTool=preview;_pathBrush=false;CommitChange();}
                break;
            case "slow":_slowMilestones=!_slowMilestones;break;
            case "pause":_pauseEra=!_pauseEra;break;
            case "older":_pathOffset+=7;break;
            case "newer":_pathOffset=Math.Max(0,_pathOffset-7);break;
            case "compare":CompareNature();break;
            case "signal":ChooseChange("Signal");break;
            case "freeze":_pathTab=4;_power=Influence.Hold;break;
            case "weather":_refugeWatch=PathTown?.Id??0;_followAid=false;ShowJournal(6);break;
            case "cargo":ShowJournal(5);break;
        }
    }
    private Task<string>? _compareTask;
    private (World Earth,long At,int Planet,int Area,long Command) _compareKey;
    private long LastLocalAction()
    {
        // PathLog also receives delayed harvest and delivery notes. Only a
        // confirmed command can be the point at which a new branch starts.
        long inherited=0;
        for(var era=_world.Settings.History;era!=null;era=era.Previous)
            inherited=Math.Max(inherited,era.AfterCommand);
        for(int i=_world.Events.Count-1;i>=0;i--)
        {
            var e=_world.Events[i];
            if(e.CommandId is not long id)continue;
            // Replaying a migrated campaign requires its entire inherited
            // command prefix, including old orders at the migration second.
            if(id<=inherited)break;
            if(e.TargetId!=Planet || e.RegionId<0)continue;
            if(e.Kind is not ("Influence" or "Rain" or "Road" or "Guard" or "Aid" or "Signal" or "Seed"))continue;
            if(e.RegionId==Area || e.Kind=="Influence" && e.Pattern>1 &&
                _world.AffectedRegions(Planet,e.RegionId,e.Pattern).Contains(Area))return id;
        }
        return 0;
    }
    private void CompareNature()
    {
        if(_compareTask is {IsCompleted:false})return;
        int planet=Planet,area=Area,seed=_world.Seed;
        long id=LastLocalAction(),at=_world.Seconds;if(id==0)return;
        _compareKey=(_world,at,planet,area,id);
        var settings=_world.Settings;
        var inputs=_world.Events.Where(e=>e.CommandId is long n && n<id).ToArray();
        string Read(World w)
        {
            var local=w.Settlements.Where(s=>s.PlanetId==planet && s.RegionId==area);
            return $"人口 {local.Sum(x=>x.Population)}   粮 {local.Sum(x=>x.Stock)}   水 {w.Resources(planet,area).Water}";
        }
        string actual=Read(_world);
        _compareTask=Task.Run(()=>
        {
            try
            {
                var other=Timeline.ReplayCommands(seed,settings,inputs,at);
                return $"自然   {Read(other)}       本局   {actual}";
            }
            catch(Exception){return "对照未能重放，可从存档中的事前快照另开分支。";}
        });
    }

    private void DrawPaths(float w,float h)
    {
        if(_pathBrush){DrawBrush(w,h);return;}
        float x=(w-1000)/2,y=(h-604)/2;
        _hud.DrawRect(new(0,0,w,h),new Color("03111d99"));
        Plate(new(x,y,1000,604),VGlass,VBorder,19);
        Caption(Place(Area),x+30,y+40,26,VPaper,178);
        Caption($"第 {_world.Year} 年  ·  {((_world.Day-1)/91) switch {0=>"春",1=>"夏",2=>"秋",_=>"冬"}}   /   暂停预览",x+220,y+41,16,VMist,336);
        void Btn(string key,string label,float a,float b,float len,int style=0)=>
            Chip("path:"+key,label,new(x+a,y+b,len,40),style,"",15);
        Btn("townPrev","上一座",706,20,98);Btn("townNext","下一座",812,20,98);
        Chip("path:close","",new(x+930,y+20,42,40),VMuted,"close");
        for(int i=0;i<PathTabs.Length;i++)Btn("tab"+i,PathTabs[i],28+136*i,79,128,i==_pathTab?VActive:VMuted);
        var t=PathTown;
        var s=t==null?null:_world.SchoolAt(t.Id);
        void TextAt(string msg,float a,float b,Color ink,int px=16,float limit=410)=>
            Caption(msg,x+a,y+b,px,ink,limit);
        if(_pathTab==0)
        {
            if(t==null){TextAt("这里尚无城镇。用右上方的「下一座」找到居民。",32,177,VPale,18,870);return;}
            var d=_world.Development(t.CivId);
            var port=_world.Station(Planet);
            int age=CityAges.At(_world,t.CivId);
            bool orbit=age>=6;
            Plate(new(x+28,y+142,457,358),VClear,VBorder);
            Plate(new(x+500,y+142,472,358),VClear,VBorder);
            TextAt(_world.Civilizations[t.CivId].Name+"   /   "+CityAges.Title(_world,age),50,177,VGold,21);
            TextAt($"本地  {CityAges.Title(_world,_world.TownAge(t.CivId,Area))}    ·    居民 {t.Population:N0}",50,215,VMist);
            TextAt(orbit?age==7?_world.SpaceMilestone(t.CivId):"筹备中继站":d.Project,50,266,VPaper,19);
            int done=orbit?port.Invested:d.Progress,max=orbit?100:d.Required;
            TextAt($"{done} / {max}",354,266,VSea,15,107);
            _hud.DrawRect(new(x+50,y+293,410,6),VBorder);
            _hud.DrawRect(new(x+50,y+293,410*Math.Clamp((float)done/Math.Max(1,max),0,1),6),VSea);
            TextAt(orbit?port.Reason:d.Next,50,335,VPale);
            TextAt(orbit?"供电、科研交货和运力决定装配量":_world.PracticeReason(t.CivId),50,374,VSea,15);
            string status=_world.FrozenEra(t.CivId)?"时代保持中 · 可在援助页恢复":
                orbit?port.Active?"中继在线":"正在观察发射条件":
                string.IsNullOrEmpty(d.Missing)?$"近五年达标 {_world.PracticeYears(t.CivId)} 次，需至少 3 次":d.Missing;
            if(!_world.FrozenEra(t.CivId) && _world.Ice is {} ice && (ice.Owner==t.CivId || ice.Ally==t.CivId))
                status=_world.Ember!=null?"关闭面板后按 F8 看星际码头，F7 看行星工程":
                    _world.Lake!=null?"关闭面板后按 F7 看行星工程，M 看旋转城":
                    _world.Haven!=null?"关闭面板后按 M 看旋转城，L 看太空工业":
                    _world.Forge!=null?"关闭面板后按 L 看太空工业，P 看考察":"关闭面板后按 P 看探冰任务，按 I 看空间站";
            else if(!_world.FrozenEra(t.CivId) && _world.Outpost is {} station && (station.Owner==t.CivId || station.Ally==t.CivId))
                status=(station.Abandoned?"空间站封存留轨":$"空间站 · {station.OnDuty} 人在岗")+"    关闭面板后按 I 查看";
            else if(_world.HasOrbital && !_world.FrozenEra(t.CivId) && _world.WeatherSatellite is {} mission && mission.Order.BuilderCiv==t.CivId && age<7)
                status="气象星 · "+mission.Status+"    关闭面板后按 O 跟随";
            TextAt(status,50,411,VGold,15);
            Btn("freeze",_world.FrozenEra(t.CivId)?"恢复发展":"保持本时代",50,443,161);
            Btn("cargo","查看供应",231,443,153);
            TextAt(s?.Title??"师徒还未登记",522,177,VSea,21);
            var mentor=_world.Person(s?.Mentor??0);
            TextAt(mentor!=null?$"带头人  {mentor.Name}   ·   {_world.Occupation(mentor)}":"等待居民接班",522,216,VMist);
            TextAt(s?.Reason??"居民会从本地生活中发现研究方向",522,258,VPaper,17);
            if(s is {Level:>0})
            {
                TextAt(Paths.Technique(s.Focus,s.Line)+"   /   "+(s.Operating?"运转中":s.Level==1?"调查中":"停运中"),522,298,VGold);
                TextAt(Paths.Effect(s.Focus,s.Line),522,334,VPale,15,433);
                TextAt(s.Level==4?$"已登记居民   参与 {s.Participants} 人  ·  保留原身 {s.Holdouts} 人":
                    "调查    ›    试点    ›    民用    ›    居民表决",522,377,VMist,15);
                if(s.Second!=PathKind.Common)TextAt($"联合工坊  ·  {Paths.Name(s.Second)}   /   需要额外维护",522,409,VSea,14);
            }
            else TextAt("不干涉也能自主研究，飞升由居民决定。",522,317,VMist,16);
            Btn("tab5","留下线索",522,443,126,VActive);
            if(mentor!=null)Btn("person"+mentor.Id,"跟随师傅",658,443,130);
            Btn("tab6","追踪变化",798,443,138);
            Btn("pause",(_pauseEra?"✓  ":"")+"突破前暂停",28,531,183,_pauseEra?VActive:0);
            Btn("slow",(_slowMilestones?"✓  ":"")+"大事回到 1×",221,531,196,_slowMilestones?VActive:0);
            TextAt("生产与救灾照常推进。可在援助页长期保持本时代。",454,552,VMist,15,510);
            return;
        }
        if(_pathTab==6)
        {
            var notes=_world.PathLog.Reverse().Where(e=>e.Planet==Planet && e.Region==Area).Skip(_pathOffset).Take(8).ToArray();
            if(notes.Length==0)TextAt("本地还没有记录。让时间走一会儿，或尝试一次干涉。",38,181,VMist,16,900);
            for(int i=0;i<Math.Min(notes.Length,7);i++)
            {
                var n=notes[i];float row=161+i*44;
                TextAt($"第 {n.Year} 年",38,row,VMist,15,108);
                TextAt(n.Kind,155,row,VSea,16,80);TextAt(n.Text,245,row,VPale,16,604);
                if(n.Person>0)Btn("person"+n.Person,"查人物",858,row-20,104,VMuted);
            }
            if(notes.Length>7)Btn("older","更早",28,461,103);
            if(_pathOffset>0)Btn("newer","较新",140,461,103);
            long command=LastLocalAction();
            if(command>0)
            {
                Btn("compare","与自然发展对照",764,461,206,VActive);
                TextAt($"从行动 #{command} 前分支，不再干涉，比较同一天的结果。",288,482,VMist,15,465);
                if(_compareTask!=null && _compareKey==(_world,_world.Seconds,Planet,Area,command))
                    TextAt(_compareTask.IsCompletedSuccessfully?_compareTask.Result:"正在后台推演自然分支…",38,551,VGold,16,920);
            }
            return;
        }
        var tools=Palette[_pathTab];
        for(int i=0;i<tools.Length;i++)Btn("tool"+(int)tools[i],ActionTitle(tools[i]),28+(i%2)*170,151+(i/2)*57,160,
            tools[i]==_power?VActive:0);
        if(_pathTab==4){Btn("signal","向天空发光",28,216,160);Btn("weather","堤坝与救灾",198,216,160);}
        Plate(new(x+380,y+142,592,352),VClear,VBorder);
        TextAt(ActionTitle(_power),406,180,VGold,21);
        TextAt(InfluenceInfo.Detail(_power),406,222,VPale,16,540);
        var resources=_world.Resources(Planet,Area);
        var risk=_world.RiskAt(Planet,Area);
        if(World.IsClue(_power))
        {
            TextAt("当地师徒自行评议，可拒绝，也可与其他技艺融合。",406,270,VSea,16,534);
            TextAt("不增加研究点，也无法跳过施工和居民表决。",406,305,VMist,16,536);
            TextAt(s?.Title??"等待本镇的学派成立",406,365,VGold,17);
        }
        else
        {
            TextAt($"共用水系 {resources.Water}/{resources.WaterMax}     洪险 {risk.Flood}     火险 {risk.Fire}    ·    风险分值",406,264,VSea,16,540);
            if(!World.IsLocal(_power))
                for(int i=1;i<=3;i++)Btn("range"+i,i==1?"本区":$"相邻 {i} 区",406+(i-1)*178,298,163,i==_pathRange?VActive:0);
            if(World.IsWeather(_power)||_power==Influence.Crates)
                for(int i=1;i<=3;i++)Btn("dose"+i,_power==Influence.Crates?$"{i*30} 份粮":World.WeatherDays(i)+" 天",406+(i-1)*178,353,163,i==_pathDose?VActive:0);
            if(_power==Influence.Hold)TextAt("再次使用可解除限制，已完成的工程会保留。",406,334,VGold,16,530);
        }
        var act=SelectedPower();
        TextAt(act==null?BlockedPower():Place(Area)+" · "+World.InfluenceText(act),406,445,act==null?VGold:VSea,16,531);
        TextAt("先在地图上选区，确认前不改变世界。Esc 取消。",30,544,VMist,16,580);
        Btn("aim","到地图上预览",612,526,168,VActive);
        if(act!=null)Btn("accept","确认 · "+Place(Area),792,526,180,VLight);
    }
}
