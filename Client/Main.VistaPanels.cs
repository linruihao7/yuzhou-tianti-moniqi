using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private void GroundGuide(float w,float h)
    {
        if(_lens is not (Lens.Fields or Lens.Outpost or Lens.Ecology or Lens.Frontier or Lens.Journal) && _scaleLand<=2.65f)
            MapLabels(w,h,false);
        if (_lens==Lens.Town && _property is {} selected &&
            _towns.InspectBuilding(selected.Civ,selected.Region,selected.Lot) is {} target)
        {
            var at=MapPoint(target.Foot);
            var width=Math.Clamp(_scaleLand*11,12,38);
            Stroke(at+new Vector2(-width,5),at+new Vector2(width,5),new Color("1e2419"),5);
            Stroke(at+new Vector2(-width,5),at+new Vector2(width,5),VGold,2);
            _hud.DrawCircle(at+new Vector2(0,5),4,VGold);
        }
        if (_effectLife>0)
        {
            var at = MapPoint(VistaLand.Site(Area));
            _hud.DrawArc(at,(ReduceFlash ? 116 : 36+136*(2-_effectLife))*_scaleLand,0,Mathf.Tau,100,new Color(VGold,_effectLife*.43f),2,true);
        }
        int person = _pickedPerson >= 0 ? _pickedPerson : VistaHit(_pointer)=="" ? _towns.Hit(Unproject(_pointer),14/_scaleLand) : -1;
        if (_towns.Inspect(person) is {} actor)
        {
            var at = MapPoint(actor.Position);
            float r = 12 * _scaleLand + 3;
            _hud.DrawArc(at,r,0,Mathf.Tau,48,new Color("162832a8"),4,true);
            _hud.DrawArc(at,r,0,Mathf.Tau,48,VGold,1.8f,true);
        }
        FieldGuide(w,h);
        if(_lens==Lens.Journal)DrawStoryMap(w,h);
        Shade(new Rect2(0,0,w,100),false);
        Chip("up","返回太空",new(22,22,128,42),0,"up");
        if(_world.HasCouncil && !WaitingForChoice)
            Chip("jour:journal","文明观察",new(w>=1240?260:157,22,124,42),_lens==Lens.Journal?VActive:0,"past",15);
        if(w>=1240 || !_world.HasCouncil)Caption(_world.Bodies[Planet].Name,166,43,18,VPaper,92,false,true);
        Nav(w);
        ClockBar(w);
        float y = h-70;
        bool populated = _towns.Count > 0;
        float left = w/2-(populated?301:225);
        if(EcologyVisible)
        {
            Chip("eco","资源观察",new(22,y,137,46),_lens==Lens.Ecology?VActive:0,"mark",16);
            if(FrontierVisible)
                Chip("front","拓荒观察",new(168,y,140,46),_lens==Lens.Frontier?VActive:0,"trail",16);
            if (_pinned is {} pin && _lens==Lens.None)
                Chip("ecoReturn","回到"+_world.Regions(pin.Planet)[pin.Region].Name+EcoNames[pin.Tab],new(22,y-50,156,42),VActive,"",14);
        }
        if(populated)Chip("fields","城外设施",new(left+459,y,144,46),_lens is Lens.Fields or Lens.Outpost?VActive:0,"fields",16);
        Chip(populated ? "watch":_world.Geological ? "life":"home",populated ? "跟随居民":_world.Geological ? "等待建城":"寻找居民",new(left,y,144,46),_lens==Lens.Journey?VActive:0,"watch",16);
        Chip("past","最近发生",new(left+153,y,144,46),_lens==Lens.Story?VActive:0,"past",16);
        if(_world.HasPaths && !_world.Geological && _lens==Lens.None)
            Chip("path:tab0","科技与飞升  K",new(w-223,y-52,199,40),VActive,"past",15);
        Chip(_world.HasPaths && !_world.Geological?"path:tab1":"nature",_world.HasPaths?"改变这里":"改变自然",new(left+306,y,144,46),_lens is Lens.Change or Lens.Tools?VActive:0,"nature",16);
        Chip("far","",new(w-159,y+2,42,42),0,"far");
        Chip("near","",new(w-112,y+2,42,42),0,"near");
        Chip("center","",new(w-65,y+2,42,42),0,"center");
        if (_newHere && _lens==Lens.None && _bulletinLife==0)
        {
            string tip = _world.Geological ? "继续时间，或点「等待建城」" :
                populated && FrontierVisible ? "点居民跟随，按 T 看拓荒" :
                populated && EcologyVisible ? "点居民跟随，按 E 看资源" :
                populated ? "点居民跟着走，点城镇看近况" : "点地面看环境，滚轮拉近观察";
            Plate(new(22,78,285,42),VGlass,VBorder);
            Caption(tip,38,99,15,VPale,228);
            Chip("dismiss","",new(266,80,38,38),VPlain,"close");
        }
        if (_bulletinLife>0 && _lens is not (Lens.Frontier or Lens.Journal) && (!WaitingForChoice || _lens is Lens.Change or Lens.Tools))
        {
            bool party=FrontierVisible && _lens==Lens.None && _world.Expeditions.Any(e=>e.PlanetId==Planet);
            bool travel = (party || _towns.PickCourier() >= 0 || _towns.PickMigrant() >= 0) && !WaitingForChoice && _lens!=Lens.Journey;
            float x = w/2 - (travel?232:187);
            Plate(new(x,y-54,travel?464:374,42),VGlass,VBorder);
            Caption(_bulletin,x+16,y-33,15,VPaper,316);
            if(travel) Chip(party?"frontTeam":"journey",party?"看拓荒队":"跟上去",new(x+337,y-50,83,34),VLight);
            Chip("dismiss","",new(x+(travel?422:332),y-52,38,38),VPlain,"close");
        }
    }

    private void DrawSheet(float w,float h)
    {
        if(_lens==Lens.Journal){DrawJournal(w,h);return;}
        float x=w-366, y=80;
        void Sheet(string title, float height)
        {
            var rect = new Rect2(x,y,344,height);
            Plate(rect,VGlass,VBorder,16);
            _zones.Add((rect,"hold"));
            Caption(title,x+22,y+33,21,VPaper,260);
            Chip("close","",new(x+294,y+13,38,38),VPlain,"close");
        }
        void Line(string text, float top, Color color, int px=15) => Caption(text,x+22,y+top,px,color,302);
        void Half(string id,string text,int col,float top,int style=VMuted) => Chip(id,text,new(x+18+158*col,y+top,150,40),style);
        void Wide(string id,string text,float top,int style=VMuted) => Chip(id,text,new(x+18,y+top,308,40),style);
        if (_lens==Lens.Frontier && FrontierVisible)
        {
            Sheet(FrontierHeading(),536);
            FrontierSheet(x,y);
        }
        else if (_lens==Lens.Ecology && EcologyVisible)
        {
            Sheet(Place(Area)+"   ·   资源观察",536);
            EcologySheet(x,y);
        }
        else if(_lens==Lens.Fields)
        {
            Sheet(Place(Area)+"   ·   城外设施",536);
            FieldList(x,y);
        }
        else if(_lens==Lens.Outpost && SelectedField is {} field)
        {
            Sheet(Place(Area)+"   ·   "+field.State.Name,536);
            FieldDetails(x,y,field);
        }
        else if (_lens==Lens.Journey && _towns.Inspect(_pickedPerson) is {} a)
        {
            Sheet(a.Name,236);
            Line(a.Activity,77,VSea,17);
            Line(a.Detail,112,VPale);
            Line($"代表{Place(a.Region)}的 {_towns.HouseholdPopulation(_pickedPerson)} 位居民",144,VMist,14);
            Half(_follow>=0?"stop":"follow",_follow>=0?"停止跟随":"跟随",0,176,VLight);
            Half("local","查看"+Place(a.Region),1,176);
        }

        else if (_lens==Lens.Town && _property is {} key && key.Region==Area &&
            _towns.InspectBuilding(key.Civ,key.Region,key.Lot) is {} item)
        {
            var b=item.State;
            Sheet(Place(Area)+"   ·   "+item.Caption,366);
            Line(CityAges.Title(_world,b.Age)+"   /   "+(item.Craft??b.Tradition),78,VSea,17);
            string[] levels={"初建","扩建","鼎盛"};
            for(int i=1;i<=3;i++)
            {
                float lx=x+22+102*(i-1);
                Color fill=b.Level>=i ? (b.Level==i ? VGold:VSea) : VBorder;
                Plate(new(lx,y+107,94,5),fill,Colors.Transparent,2);
                Caption($"{i} 级  "+levels[i-1],lx+47,y+134,14,
                    b.Level==i?VGold:b.Level>i?VSea:VMist,94,true);
            }
            Stroke(new(x+22,y+164),new(x+322,y+164),VBorder,1);
            string progress=b.Protected?"历史保留建筑":b.Waiting?"等待本轮翻建":
                b.Working?$"建造 {b.Target} 级   ·   {b.Phase}":
                b.Level==3?"本时代已达到最高等级":$"准备升到 {b.Target} 级";
            Line(progress,194,VGold,17);
            bool bar=!b.Protected && !b.Waiting && (b.Working || b.Level<3);
            if(bar)
            {
                Plate(new(x+22,y+217,245,5),VBorder,Colors.Transparent,2);
                if(b.Progress>.01f) Plate(new(x+22,y+217,245*b.Progress,5),VSea,Colors.Transparent,2);
                Caption($"{(int)(100*b.Progress)}%",x+296,y+219,14,VPale,52,true);
            }
            Line(b.Protected?"这栋房子保留了当年的外观。":
                !bar ? "每栋建筑有自己的翻建时间。" :
                b.Rate<.5f ? "上年缺粮，施工速度降至 25%。" :
                b.Rate<1 ? "上年收成没有盈余，施工速度为 70%。":"粮食充足，居民按计划施工。",253,VPale,14);
            Line($"全城可查看 {item.Count} 栋    ·    种子 {_world.Seed}",280,VMist,14);
            Half("local","查看城镇",0,307);
            Half("nextLot","下一栋",1,307,VLight);
        }
        else if (_lens==Lens.Town)
        {
            var local = _world.Climate(Planet,Area);
            var site = Town(Area);
            var tag = local.Cold ? "寒潮中" : local.Temperature>30 ? "炎热" : local.Habitable ? "宜居" : "不宜居";
            var registry=FrontierVisible?_world.Places.LastOrDefault(p=>p.RegionId==Area && p.PlanetId==Planet &&
                (site==null || site.CivId==p.CivId)):null;
            Sheet(Place(Area)+"   ·   "+(site==null ? tag : CityAges.Name(_world,site.CivId)),(site!=null ? 441 : 231)+(registry==null?0:48));
            if(registry!=null)Wide("frontHome",registry.Active?$"{registry.Trade.Label()}　·　勘察与沿革   ›":"查看这里的旧址   ›",site==null?219:427,VActive);
            if(site!=null)
            {
                var dev = _world.Development(site.CivId);
                Line($"{_towns.ResidentPopulation(Area):N0} 位居民    ·    存粮 {LocalStock()} 份",76,VSea,17);
                Line($"今年需要 {LocalNeeds()} 份粮，预计收获 {LocalHarvest()} 份",113,VPale);
                var relay = _world.Station(Planet);
                string title = dev.ProjectId<0 ? _world.CanTransmit(site.CivId)?"中继站正在运行":
                    relay.Visible ? "中继站暂不可用" : relay.Status=="Building" ? $"中继站施工中   {relay.Invested} / 100" : "正在筹划星际通信" :
                    $"想学会{dev.Project}    {dev.Progress} / {dev.Required}";
                Line(title,165,VGold,17);
                Line(CityAges.Next(_world,site.CivId),199,VPale);
                string branch = dev.ProjectId>=0 && dev.Missing.Length>0 ? dev.Missing :
                    _towns.RenovationNote(site.CivId,Area);
                Line(branch,232,VSea,14);
                Stroke(new(x+22,y+139),new(x+322,y+139),VBorder,1);
                Line($"{tag}   ·   温度 {local.Temperature:0.#}   ·   水分 {_world.Regions(Planet)[Area].Water:P0}",278,VMist);
                if (_towns.InspectBuilding(site.CivId,Area,-1) is {} landmark)
                {
                    var main=landmark.State;
                    string phase=main.Working?"施工中":main.Phase;
                    Wide("landmark",$"地标   {landmark.Caption}   ·   {phase}   ›",308,VActive);
                }
                Half("watch","跟随居民",0,378,VLight);
                Half("research","八个时代",1,378);
            }
            else
            {
                Line($"温度 {local.Temperature:0.#}    ·    水分 {_world.Regions(Planet)[Area].Water:P0}",75,VSea,17);
                Line($"这里没有城镇。土地每年可产 {local.Harvest} 份粮。",111,VPale);
                Line($"星球上的生命    {Stages[(int)_world.Life(Planet).Stage]}",143,VMist);
                Wide("nature","改变自然",171);
            }
        }
        else if (_lens==Lens.Story)
        {
            Sheet("最近发生",400);
            var years = _world.Reports.Reverse().Where(r=>r.Rows.Any(a=>a.PlanetId==Planet)).Take(4).ToArray();
            if (years.Length==0)
            {
                Line("现在",85,VGold);
                bool bay = Planet==2 && _world.Settings.Cooperation && Town(0)!=null;
                Line(bay ? "白湾人正为过冬准备粮食。" : "这颗行星上还没有完整的年报。",117,VPale,16);
                Line(bay ? _world.Ecological ? "点资源观察，看看两城如何捕鱼。" : "石脊有余粮，他们愿意帮忙吗？" : "点继续，让时间往前走。",151,VPale,16);
                Line("每年入冬后，这里会留下新的故事。",215,VMist);
            }
            for (int i=0;i<years.Length;i++)
            {
                Line($"第 {years[i].Year} 年",80+i*66,VGold,14);
                Line(News(years[i]),109+i*66,VPale);
            }
            if (_towns.PickCourier()>=0 || _towns.PickMigrant()>=0)
            {
                Half("journey","跟上队伍",0,340,VLight);
                Half("history","完整历史",1,340);
            }
            else Wide("history","查看完整历史",340);
        }
        else if (_lens==Lens.Saves)
        {
            Sheet("存档",390);
            Wide("quick","保存到新位置",67,VLight);
            Line(_quickMessage,134,_quickWarning ? VGold : VSea,14);
            for(int i=0;i<_recent.Length;i++)
            {
                var save = _recent[i];
                string label = save.SavedAt.ToLocalTime().ToString("MM-dd  HH:mm")+"    "+save.Name;
                Wide("read"+i,label,159+51*i);
            }
            Wide("library","全部存档、备份与回放",330);
        }
        else if (_lens==Lens.Load)
        {
            Sheet("继续这个世界？",212);
            Line(_recent[_loadIndex].Name,79,VSea);
            Line("当前世界未保存的进度会丢失。",116,VGold);
            Half("close","取消",0,153);
            Half("loadConfirmed","读取存档",1,153,VLight);
        }
        else if (_lens==Lens.Menu)
        {
            Sheet("更多",357);
            Wide("scenes","换一个开局",65,VActive);
            Half("skip","快进到事件",0,115);
            Half("history","完整历史",1,115);
            Half("research","文明发展",0,165);
            Half("relay","合作与航天",1,165);
            Half("radio","星际来信",0,215);
            Half("hide","隐藏界面   H",1,215);
            Wide("desk","进入详细模式     F2",293);
        }
        else if (_lens==Lens.Starts)
        {
            Sheet("选一个故事",390);
            for(int i=0;i<Openings.Length;i++) Wide("start"+i, OpeningName(i),68+i*51,i==0?VActive:VMuted);
        }
        else if (_lens==Lens.ConfirmStart)
        {
            bool tribe = _nextStart == 5;
            Sheet("重新开始？",tribe ? 310 : 214);
            Line(OpeningName(_nextStart),77,VSea);
            if (tribe)
            {
                Line($"{TribeStyle}    ·    种子 {TribeSeed}",114,VPale,17);
                Half("tribeRoll","换个世界",0,139,VActive);
                Half("tribeReset","还原默认种子",1,139);
            }
            int shift = tribe ? 96 : 0;
            Line("当前世界未保存的进度会丢失。",116+shift,VGold);
            Half("close","返回",0,153+shift);
            Half("startConfirmed","开始新世界",1,153+shift,VLight);
        }
        else if (_lens==Lens.Tools)
        {
            Sheet("改变自然",367);
            Line($"当前地点    {Place(Area)}    ·    时间已停下",72,VMist);
            Half("changeLight","调整阳光",0,104,VActive);
            Half("changeOrbit","改变星球距离",1,104,VActive);
            Line("先看看收成如何变化，再决定。",173,VPale);
            Line("其他帮助",225,VGold);
            if(!_world.HasPaths)Half("changeAid","送粮",0,249);
            else Half("path:land","落到地表",0,249);
            Half("changeSignal","向天空发光",1,249);
            if(!_world.HasPaths)Half("changeInspire","启发研究",0,299);
            bool locate = !CanPlant && AvailableHabitat()!=null;
            Half(locate?"habitat":"changeSeed",locate?"寻找播种地":"播下生命",1,299);
        }
        else if (_lens==Lens.Change && _chosenTool is {} p)
        {
            var now = _world.Climate(Planet,Area);
            var after = _world.Climate(Planet,Area,p);
            string title = p.Kind switch
            {
                "Light"=>"调整阳光", "Orbit"=>"调整与恒星的距离", "Aid"=>"送粮", "Signal"=>"向天空发光",
                "Seed"=>"播下生命", _=>"启发研究"
            };
            Sheet(title,350);
            bool single = p.IsSeed || p.IsInspire;
            string setting = p.Kind switch
            {
                "Light"=>$"亮度   {p.Value:P0}", "Orbit"=>$"距离   {p.Value:0.00} 倍",
                "Signal"=>World.SignalPatterns[p.Pattern], "Aid"=>$"{p.Amount} 份粮食",
                "Inspire"=>_world.Development(p.CivId).Project+"   +"+p.Amount+" 点",
                _=>"让微生物出现在"+Place(Area)
            };
            if (!single)
            {
                Chip("weaker","",new(x+18,y+71,46,42),VMuted,"far");
                Chip("stronger","",new(x+280,y+71,46,42),VMuted,"near");
            }
            Caption(setting,x+172,y+92,18,VSea,single?295:199,true);
            if (p.IsLight || p.IsOrbit)
            {
                Line($"{Place(Area)}温度      {now.Temperature:0.#}   →   {after.Temperature:0.#}",155,VPale,16);
                Line($"预计收成      {LocalHarvest()}   →   {LocalHarvest(p)} 份",192,VPale,16);
                Line(p.IsLight?"会改变所有行星的日照":"越靠近恒星，地面通常越暖",230,VGold);
            }
            else
            {
                Line(p.IsAid?$"{Place(Area)}存粮    {p.OldValue}   →   {p.Value} 份" :
                    p.IsSignal ? p.WitnessCount>0?"这里的居民能看到天空闪光":"这里没有居民看到闪光" :
                    p.IsInspire ? "研究能更早完成，年末才会生效" : "环境适宜时，生命会慢慢演化",158,VPale,16);
                Line("确认后会留下一份改变前的存档。",201,VMist);
            }
            if(!single) Chip("resetChange","重置",new(x+241,y+247,80,32),VPlain);
            Half("close","返回",0,291);
            Half("applyChange","确认改变",1,291,VLight);
        }
    }

    private string OpeningName(int i) => i==0 && UseEcology ? "双城合作    ·    共享一片渔场" : Openings[i];
    private static readonly string[] Openings = [
        "双城合作    ·    一袋粮食的旅程",
        "白湾寒潮    ·    谁会离开故乡",
        "原初星海    ·    等待生命诞生",
        "远汐来信    ·    好奇的文明",
        "远汐来信    ·    谨慎的文明",
        "从部落开始    ·    观察八个时代"
    ];
    private int LocalStock() => _world.Settlements.Where(s=>s.PlanetId==Planet && s.RegionId==Area).Sum(s=>s.Stock);
    private int LocalNeeds() => _world.Settlements.Where(s=>s.PlanetId==Planet && s.RegionId==Area).Sum(s=>(s.Population+9)/10);
    private (World? World,int Year,int Events,int Planet,int Area,Preview? Edit,int Harvest) _harvest;
    private int LocalHarvest(Preview? p = null)
    {
        if (_harvest.World==_world && _harvest.Year==_world.Year && _harvest.Events==_world.Events.Count &&
            _harvest.Planet==Planet && _harvest.Area==Area && _harvest.Edit==p) return _harvest.Harvest;
        int amount = _world.Climate(Planet,Area,p).Harvest;
        if (Town(Area)!=null)
            amount = _world.Forecast(p).Rows.Where(r=>r.PlanetId==Planet && r.RegionId==Area).Sum(r=>r.Harvest);
        _harvest = (_world,_world.Year,_world.Events.Count,Planet,Area,p,amount);
        return amount;
    }
}
