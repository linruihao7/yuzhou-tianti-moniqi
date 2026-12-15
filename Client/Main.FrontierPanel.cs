using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private string FrontierHeading()
    {
        if(SelectedTrip is {} t)return $"拓荒队 {t.Id}   ·   {t.Stage.Label()}";
        if(TrailOrigin is {} p)return Place(p.RegionId)+"   ·   "+(p.Active?p.Trade.Label():"旧址");
        return "拓荒观察";
    }

    private void FrontierLines(string body,float x,float y,int rows,Color tint,int size=14,float width=300)
    {
        var font=GetThemeDefaultFont();
        // Keep one consistent size for the paragraph at 125% and don't leave
        // a comma dangling at the beginning of the next line.
        int px=AccessSize(size);
        var lines=new string[rows];
        int used;
        while(true)
        {
            string remaining=body;
            used=0;
            while(used<rows && remaining.Length>0)
            {
                int n=remaining.Length;
                while(n>1 && font.GetStringSize(remaining[..n],fontSize:px).X>width)n--;
                if(n<remaining.Length && n>1 && "。，、；？）".Contains(remaining[n]))n--;
                lines[used++]=remaining[..n];
                remaining=remaining[n..].TrimStart();
            }
            if(remaining.Length==0)break;
            if(px>size){px--;continue;}
            string tail=lines[used-1];
            while(tail.Length>1 && font.GetStringSize(tail+"…",fontSize:px).X>width)tail=tail[..^1];
            lines[used-1]=tail+"…";break;
        }
        for(int i=0;i<used;i++)
            _hud.DrawString(font,new Vector2(x,y+i*23+(font.GetAscent(px)-font.GetDescent(px))*.5f).Round(),
                lines[i],HorizontalAlignment.Left,-1,px,tint);
    }

    private void FrontierSheet(float x,float y)
    {
        var p=TrailOrigin;
        var trip=SelectedTrip;
        void Text(string msg,int top,Color tint,int px=14)=>Caption(msg,x+22,y+top,px,tint,301);
        void Body(string s,int top,int rows,Color tint)=>FrontierLines(s,x+22,y+top,rows,tint);
        void Half(string key,string name,int n,int top,int look=VMuted)=>
            Chip(key,name,new(x+18+158*n,y+top,150,37),look,"",14);
        void Tab(string id,string label,int n)=>Chip(id,label,new(x+18+n*105,y+60,98,35),_frontierTab==n?VActive:VMuted);
        Tab("frontStatus","动向",0);Tab("frontSurvey","勘察",1);Tab("frontHistory","沿革",2);
        if(p==null)
        {
            Text("这一带尚无人定居。",135,VSea,16);
            Body("点下方示例，回到白湾的矿层将尽时。看同一群居民怎样决定去留。",176,3,VPale);
        }
        else if(_frontierTab==1)
        {
            var sites=p.Active?TrailOptions(p):Array.Empty<FrontierSite>();
            if(sites.Length==0)
            {
                Text(p.Active?"暂无可勘察的地点。":"这里的居民已迁走。",133,VGold,16);
                Body(p.Active?"居民先解决粮食和出行条件，等条件合适再出发。":"切换到沿革可回看这处聚落的记录。",172,3,VPale);
            }
            else
            {
                int selected=_surveyIndex%sites.Length;
                var s=sites[selected];
                var best=sites.FirstOrDefault(a=>a.Available);
                Text(best==null?"暂时留守   ·   没有可用落点":$"{Place(p.RegionId)}首选   →   {Place(best.RegionId)}",125,VSea,17);
                Text("出发前要先留足母城的过冬粮。",152,VMist);
                Stroke(new(x+22,y+175),new(x+322,y+175),VBorder);
                Text($"{selected+1}/{sites.Length}　{Place(s.RegionId)}  ·  "+(s.Available?$"评估 {s.Score}":"暂未选用"),200,VGold,16);
                Text($"余水 {s.Water}　木矿 {s.Resources}　可接纳 {s.Capacity} 人",231,VPale);
                Text($"路程 {s.Distance} 天　风险 {s.Risk} / 100",258,VPale);
                string note=!s.Available?s.Reason:s==best?"水、原料、路程和风险综合得分最高。":
                    best?.Score==s.Score?"与首选得分相同，按地区编号候补。":
                    $"比首选低 {best!.Score-s.Score} 分，列为备选。";
                Body(note,286,2,VMist);
                Half("frontCandidate","下个落点",0,333,VActive);
                Half("frontStatus","回到当前地点",1,333);
            }
        }
        else if(_frontierTab==2)
        {
            var all=_world.Places.Where(a=>a.RegionId==p.RegionId && a.PlanetId==p.PlanetId).ToArray();
            var events=_world.FrontierLog.Where(n=>n.PlaceId==p.Id && n.PlanetId==p.PlanetId).Reverse().ToArray();
            string span=p.Active?"至今":$"至第 {p.Ended} 年";
            Text($"聚落 {p.Id}　·　第 {p.Founded} 年{span}",122,VGold,16);
            Text((p.Active?"现有":"末年")+ $" {p.Population:N0} 人　·　{p.Trade.Label()}　·　存粮 {p.Stock}",151,VPale);
            string origin=TrailPlace(p.ParentId) is {} old?$"来自{Place(old.RegionId)}的聚落 {old.Id}":
                p.Founded<=_world.Settings.FrontierYears+1?"最早登记的聚落":"在原有土地上定居";
            Text(origin,182,VMist);
            Text($"这一带共登记过 {all.Length} 处聚落。",204,VMist);
            Stroke(new(x+22,y+223),new(x+322,y+223),VBorder);
            if(events.Length>0)
            {
                int page=_newsIndex%events.Length;
                Text($"第 {events[page].Year} 年   /   记录 {page+1} · {events.Length}",246,VSea);
                Body(events[page].Text,272,3,VPaper);
            }
            else Text("尚未发生迁居或转业。",253,VMist);
            if(events.Length>1)Half("frontEvent","下一条记录",0,333,VActive);
            if(all.Length>1)Half("frontOld",$"同址聚落 · {all.Length} 处",1,333);
        }
        else if(trip!=null)
        {
            string from=Place(trip.Origin),to=Place(trip.Target);
            bool returning=trip.Stage==TrailStage.Return;
            bool riding=returning || trip.Stage==TrailStage.Travel;
            Text(returning?$"{to}   →   {from}":$"{from}   →   {to}",123,VSea,18);
            Text($"同行 {trip.People} 人　口粮 {trip.Food}　工具 {trip.Tools}",156,VPaper,15);
            int passed=(int)((_world.Seconds-trip.Departed)/World.DaySeconds);
            float fill=riding?(float)Math.Clamp(trip.Progress,0,1):(int)trip.Stage/5f;
            Text((riding?$"路程 {fill:P0}":$"营地第 {(int)trip.Stage} 阶段")+"　·　已出发 "+passed+" 天",188,VGold);
            Plate(new(x+22,y+208,300,6),VBorder,Colors.Transparent,3);
            if(fill>0)Plate(new(x+22,y+208,300*fill,6),VSea,Colors.Transparent,3);
            Body(trip.Reason,237,2,VPale);
            Text(p.Active?$"母城余 {p.Population:N0} 人，存粮 {p.Stock} 份":"出发时的母城已经废弃。",289,VMist);
            Text(riding?"队员暂不在两地上工。":"正式定居后，下一年才收获粮食。",313,VMist,13);
            Half("frontFollow",_trailLock?"停止跟随":"跟随队伍",0,335,VActive);
            Half("frontParent","查看母城",1,335);
        }
        else
        {
            var active=_world.Expeditions.FirstOrDefault(t=>t.ParentId==p.Id);
            var land=_world.Resources(Planet,p.RegionId);
            Text(p.Active?$"{p.Population:N0} 人   ·   存粮 {p.Stock} 份":$"第 {p.Ended} 年停止定居",125,VSea,18);
            Text($"第 {p.Founded} 年建立   ·   聚落 {p.Id}",155,VMist);
            Text($"可采矿 {land.Ore}　林木 {land.Forest}　水源 {land.Water}",185,VPale);
            Stroke(new(x+22,y+206),new(x+322,y+206),VBorder);
            var last=_world.FrontierLog.LastOrDefault(n=>n.PlaceId==p.Id && n.PlanetId==Planet);
            Text(active!=null?$"{active.People} 人前往{Place(active.Target)}":!p.Active?"旧址仍保留土地余量":
                last==null?"城镇近况":$"第 {last.Year} 年  ·  最新动向",231,VGold,16);
            Body(_trailNotice!=""?_trailNotice:last?.Text??p.Reason,259,3,VPale);
            if(active!=null)Half("frontTeam","跟随拓荒队",0,333,VActive);
            else if(p.ParentId>0)Half("frontParent","回看母城",0,333,VActive);
            else Half("frontHistory","查看沿革",0,333,VActive);
            Half("frontFollow",_trailLock?"放开镜头":"回到这里",1,333);
        }
        Stroke(new(x+18,y+386),new(x+326,y+386),VBorder);
        Half("frontOther","下一处",0,398);
        if(p!=null)Half("frontFast",trip!=null?"快进到下一步":"快进至变化",1,398,VLight);
        Text(trip!=null?"快进会推进实况，最多两年。":"快进会推进实况，最多十年。",453,VMist,13);
        if(p!=null && _world.HasFamilies && _world.People.FirstOrDefault(r=>r.FirstHome==p.Id) is {} resident)
        {
            Half("jour:family:origin"+resident.Id,"从故居查家人",0,478,VActive);
            Half("frontStory","矿镇示例",1,478);
        }
        else Chip("frontStory","示例  ·  矿镇的第二次选择",new(x+18,y+478,308,40),VActive,"trail",15);
    }
}
