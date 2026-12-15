using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private string OfficeName(int id)=>id>=0 && id<_world.Civilizations.Count?_world.Civilizations[id].Name:"无接收方";
    private static readonly Color StopRed=new("ffab8d");

    private void CouncilAction(string key)
    {
        if(key is "here" or "there")
        {
            int n=_world.Civilizations.Count;
            int start=key=="there"?_neighbour:_embassy;
            for(int i=1;i<=n;i++)
            {
                int next=(start+i)%n;
                if(!_world.Civilizations[next].Alive || key=="there" && next==_embassy)continue;
                if(key=="there")_neighbour=next;
                else
                {
                    _embassy=next;
                    if(_neighbour==next)_neighbour=start;
                }
                break;
            }
        }
        if(key.StartsWith("envoy"))
        {
            int id=int.Parse(key[5..]);
            if(id!=_embassy)_neighbour=id;
            _journalPage=0;
            if(_world.Seat(id) is {} seat)CentreStory(seat.RegionId,1.09f);
        }
        if(key=="gate" && _world.Seat(_embassy) is {} port && port.PlanetId==Planet)
        {
            bool close=!_world.RoadClosed(_embassy,port.RegionId,4);
            if(StoryGate(_embassy,port.RegionId,4,close))
            {
                _world.Paused=true;
                _journalScroll=0;
                RefreshScene();
            }
        }
    }

    private void DrawCouncil()
    {
        JPages("接触与借道","援粮","约定与变迁");
        if(_journalPage==1){DrawOffers();return;}
        if(_journalPage==2){DrawCharters();return;}
        int a=_embassy,b=_neighbour;
        var terms=_world.Mutual(a,b);
        JChip("here",OfficeName(a)+"   ›",0,150,150,VMuted,15);
        JChip("there",OfficeName(b)+"   ›",160,150,150,VMuted,15);
        var link=_world.Borders.FirstOrDefault(p=>p.First==Math.Min(a,b)&&p.Second==Math.Max(a,b));
        bool passage=link?.Passage==true;
        var nameA=OfficeName(a);
        var nameB=OfficeName(b);
        JLine(terms.Contacted?$"第 {terms.ContactYear} 年相遇   ·   信任 {terms.Trust:+0;-0;0}":"尚未相遇，双方不交换库存",213,terms.Contacted?VSea:VMist,16);
        JLine(link?.Why??(_world.HomePlanet(a)!=_world.HomePlanet(b)?"不在同一星球，等待通信":"等待勘察队带回消息"),245,passage?VPaper:StopRed,16);
        JLine($"粮仓   {nameA}  {_world.KnownStock(a,a)?.ToString()??"—"}    {nameB}  {_world.KnownStock(a,b)?.ToString()??"未知"}",283);
        JLine($"两地累计往来   {terms.FoodTotal} 粮   ·   {terms.KnowledgeTotal} 点知识",314);
        JLine(terms.PledgedAmount>0 && terms.PledgeYear>=_world.Year?
            $"第 {terms.PledgeYear} 年，{OfficeName(terms.PledgedBy)}承诺支援至多 {terms.PledgedAmount} 粮":"暂无待履行的援粮约定",345,VMist,14);
        if(_world.Seat(a) is {} seat && seat.PlanetId==Planet)
        {
            JChip("go"+seat.RegionId,"去"+Place(seat.RegionId),0,378,132);
            bool closed=_world.RoadClosed(a,seat.RegionId,4);
            if(_world.Industry(a,seat.RegionId,4)!=null)
                JChip("gate",closed?"恢复转运场通行":"封闭转运场道路",140,378,170,closed?VLight:VMuted);
            JLine("借道影响援粮和交流。点地名切换视角。",443,VMist,14);
        }
        else JLine("在本星球切换到有聚落的一方。",416,VMist,14);
    }

    private void DrawOffers()
    {
        var history=_world.DiplomacyHistory;
        var at=history.Where(e=>e.Requested>0 && e.PlanetId==Planet)
            .GroupBy(e=>(e.Year,e.FromCivId,e.FromRegionId)).Reverse().ToArray();
        _journalScroll=Math.Clamp(_journalScroll,0,Math.Max(0,at.Length-1));
        if(at.Length==0)
        {
            JLine("还没有本地的年末求粮记录",176,VPaper,17);
            JLine("先留够口粮，才会分配余粮。",218);
            JLine("封路会阻断粮车，旧约也可能失信。",250);
            JLine("让时间走到年末，看看谁来求助。",318,VSea);
            return;
        }
        var group=at[_journalScroll];
        var first=group.First();
        JLine($"第 {first.Year} 年   {first.FromName}的粮仓",166,VPaper,18);
        JLine($"保留 {first.Reserve} 粮   ·   可分 {first.Available} 粮   ·   送出 {group.Sum(x=>x.Amount)} 粮",199,VMist,14);
        JLine("求助方",237,VMist,14);
        JLine("所需",237,VMist,14,118);JLine("送达",237,VMist,14,183);JLine("信任",237,VMist,14,254);
        int row=0;
        foreach(var e in group.Take(4))
        {
            float y=272+row++*32;
            JLine(e.ToName,y,Flag(e.ToCivId),15,0,109);
            JLine(e.Requested.ToString(),y,VPale,15,120);
            JLine(e.Amount.ToString(),y,e.Amount>0?VSea:StopRed,15,186);
            JLine(e.TrustAfter.ToString("+0;-0;0"),y,e.TrustAfter>=e.TrustBefore?VSea:StopRed,15,258);
        }
        if(row<4)JLine(group.Any(e=>e.Text.Contains("封路"))?"转运场道路被封，援粮无法送出。":
            group.Any(e=>e.TrustAfter<e.TrustBefore)?"未兑现旧约，彼此信任下降。":"旧约优先，剩下的按缺口分。",397,VMist,14);
        JPager(at.Length,1,"往年分粮");
    }

    private void DrawCharters()
    {
        var log=_world.CouncilLog;
        var changes=log.Reverse().Where(e=>e.Kind is not ("Pass" or "Block")).ToArray();
        _journalScroll=Math.Clamp(_journalScroll,0,Math.Max(0,(changes.Length-1)/2));
        var compact=_world.Compacts.LastOrDefault();
        if(compact==null)
        {
            JLine("聚落何时想自立？",168,VPaper,17);
            JLine("离母城远、有粮可守的老聚落会来信。",201,VMist,14);
        }
        else
        {
            JLine($"约定 {compact.Id}   {OfficeName(compact.PartyA)}与{OfficeName(compact.PartyB)}",167,VPaper,17);
            JLine($"{compact.State}  ·  借 {compact.Principal} 材料，剩 {compact.Balance}",198,VSea,14);
        }
        int line=0;
        foreach(var e in changes.Skip(_journalScroll*2).Take(2))
        {
            float y=240+92*line++;
            JLine($"第 {e.Year} 年    {OfficeName(e.From)}   ·   记录 {e.Id}",y,Flag(e.From),14,0,229);
            JParagraph(e.Text,y+28);
            if(e.PlaceId>0 && e.PlaceId<=_world.Places.Count && _world.Places[e.PlaceId-1] is {} city && city.PlanetId==Planet)
                JChip("go"+city.RegionId,"定位",244,y-16,65,VMuted,13,29);
        }
        if(line==0)
        {
            JLine("还没有自治申请。",265,VMist);
            JLine("时间继续时，可以跟随拓荒队找新家。",300,VMist,14);
        }
        JPager(changes.Length,2,"来信与旧约");
    }

    private void RouteInk(int from,int to,Color color,bool closed=false)
    {
        if(from==to)return;
        int steps=Math.Clamp((int)(VistaLand.RouteLength(from,to)*_scaleLand/13),15,96);
        var last=MapPoint(VistaLand.Site(from));
        for(int i=1;i<=steps;i++)
        {
            var now=MapPoint(VistaLand.Route(from,to,i/(float)steps));
            if(!closed || i%2==1)
            {
                Stroke(last,now,new("0612168d"),5);
                Stroke(last,now,color,2);
            }
            last=now;
        }
        if(!closed)return;
        var p=MapPoint(VistaLand.Route(from,to,.54f));
        _hud.DrawCircle(p,10,new("422522"));
        Stroke(p-new Vector2(5,0),p+new Vector2(5,0),StopRed,3);
    }

    private void DrawCouncilMap(float w,float h)
    {
        var current=_world.Seat(_embassy);
        if(current?.PlanetId!=Planet)return;
        foreach(var pair in _world.Borders)
        {
            if(!pair.Terms.Contacted || pair.First!=_embassy && pair.Second!=_embassy)continue;
            int id=pair.First==_embassy?pair.Second:pair.First;
            if(_world.Seat(id) is not {} other || other.PlanetId!=Planet)continue;
            RouteInk(current.RegionId,other.RegionId,pair.Passage?new(VSea,id==_neighbour?.99f:.59f):StopRed,!pair.Passage);
        }
        foreach(var c in _world.Dispatches.Reverse())
        {
            if(c.Delivered!=0)break;
            if(c.PlaceId==0 || c.PlaceId>_world.Places.Count)continue;
            var site=_world.Places[c.PlaceId-1];
            if(site.PlanetId!=Planet)continue;
            var seat=_world.Seat(_world.Authority(c.Sender))??_world.Seat(_world.Authority(c.Addressee));
            if(seat==null)continue;
            float q=Math.Clamp((_world.Seconds-c.Sent)/(float)(c.Due-c.Sent),0,1);
            bool request=c.Purpose.Contains("自治") && c.Sender==c.Addressee;
            var pos=MapPoint(VistaLand.Route(seat.RegionId,site.RegionId,request?1-q:q));
            _hud.DrawCircle(pos,12,new("1c3643"));_hud.DrawRect(new(pos-new Vector2(7,5),new(14,10)),VGold);
            Stroke(pos-new Vector2(7,5),pos,VText);Stroke(pos+new Vector2(7,-5),pos,VText);
        }
        foreach(var p in _world.Places)
        {
            if(!p.Active || p.PlanetId!=Planet)continue;
            bool seat=_world.Seat(p.CivId)?.Id==p.Id;
            var at=MapPoint(VistaLand.Site(p.RegionId));
            var tone=Flag(p.CivId);
            float offset=Math.Clamp(61*_scaleLand,38,88);
            var rect=new Rect2(at.X-56,Math.Max(74,at.Y-offset-32),112,32);
            if(at.Y<111 || at.Y>h-73)continue;
            if(rect.End.X>w-381 || rect.Position.X<12 || rect.Position.Y<71 || rect.End.Y>h-80 ||
               Episode!=null && rect.Intersects(new(20,76,337,100)))continue;
            if(_zones.Any(z=>z.Rect.Intersects(rect)))continue;
            Stroke(rect.GetCenter()+Vector2.Down*16,at-Vector2.Down*6,new(tone,.83f));
            _hud.DrawCircle(at,5,tone);
            Plate(rect,new("071b2aea"),new(tone,.8f),9);
            Caption(Place(p.RegionId),rect.GetCenter().X,rect.GetCenter().Y,14,tone,100,true);
            _zones.Add((rect,"jour:"+(seat?"envoy"+p.CivId:"go"+p.RegionId)));
        }
    }
}
