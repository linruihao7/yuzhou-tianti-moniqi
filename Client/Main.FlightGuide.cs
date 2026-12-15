using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private static readonly Color VSignal=new("b7cdff");
    private string VoyageStep(long at,string fallback)
    {
        if(_world.IsDistant && _world.Transmissions.Any(b=>b.InTransit && b.Due==at))return "下一幕 · 收信";
        var f=_world.Fleet.FirstOrDefault(s=>s.Active && s.Due==at);
        if(f!=null)
        {
            string act=f.Stage switch
            {
                FlightStage.Building=>"竣工",FlightStage.Window=>"发射窗口",FlightStage.Ascent=>"入轨",
                FlightStage.Orbit=>"交会",FlightStage.Docked=>"放出探测器",FlightStage.Survey=>"探测结果",
                FlightStage.Cruise=>"接近目的地",FlightStage.Approach=>"下降",FlightStage.Descent=>"着陆",
                FlightStage.Camp=>"设施启用",FlightStage.Unloading=>f.Kind==FlightKind.Founding?"建城":"卸货",
                _=>"航程"
            };
            return "下一幕 · "+act;
        }
        if(TrackedShip is {} ship && ship.Since<at && ship.Due>at && ship.Active)
        {
            string? part=ship.Stage switch
            {
                FlightStage.Ascent=>"升空",FlightStage.Descent=>"降落",FlightStage.Orbit=>"靠近中继",
                FlightStage.Building=>"施工",FlightStage.Camp=>"营地",_=>null
            };
            if(part!=null)return "下一幕 · "+part;
        }
        if(_world.Scene==StoryMap.Passage && at==485*World.DaySeconds)return "下一幕 · 补给";
        if(at%World.YearSeconds!=0)return "到第 "+(at/World.DaySeconds+1)+" 天";
        return fallback;
    }

    private void VoyageCover(Observation card,Rect2 box)
    {
        Plate(box,new("09192f"),new("32586e"),15);
        float w=box.Size.X,h=box.Size.Y,s=h/210f;
        Vector2 At(float x,float y)=>box.Position+new Vector2(w*x,h*y);
        bool colony=card.Map==StoryMap.Passage;
        for(int i=0;i<136;i++)
        {
            var at=At(.02f+.962f*((371*i+39)%607)/607,.048f+.904f*((159*i+377)%797)/797);
            _hud.DrawCircle(at,(i%17==2?1.7f:.82f)*s,new(VSignal,.22f+i%5*.108f),true,-1,true);
        }
        void Sun(Vector2 centre,float radius,Color col)
        {
            for(int i=9;i>0;i--)_hud.DrawCircle(centre,radius*(1+i*.16f),new(col,.033f),true,-1,true);
            _hud.DrawCircle(centre,radius,col,true,-1,true);
            _hud.DrawCircle(centre-new Vector2(.18f,.21f)*radius,radius*.69f,new(VPaper,.59f),true,-1,true);
        }
        var port=At(.242f,.61f);var dest=At(.828f,.44f);var third=At(.64f,.77f);
        Vector2 Point(float t)=>port.Lerp(dest,t)+new Vector2(0,-Mathf.Sin(t*Mathf.Pi)*h*.238f);
        for(int n=0;n<78;n++)
        {
            if(colony || n%3!=1)Stroke(Point(n/78f),Point((n+1)/78f),new(VSea,.71f),1.7f);
            if(card.Map==StoryMap.Constellation && n%3!=1)
                Stroke(port.Lerp(third,n/78f),port.Lerp(third,(n+1)/78f),new(VGold,.56f),1.5f);
        }
        if(colony)
        {
            float r=52*s;
            _hud.DrawCircle(port,r+3*s,new(VSea,.38f),true,-1,true);
            _hud.DrawCircle(port,r,new Color("2a6384"),true,-1,true);
            for(int i=0;i<14;i++)
            {
                float a=(i-6.5f)*.118f;
                float p=MathF.Sqrt(1-a*a);
                var t=port+new Vector2(-.47f*a,a*1.004f)*r;
                var diff=new Vector2(p*.55f,-.239f*p)*r;
                Stroke(t-diff*.68f,t+diff*.54f,new Color(i%3==0?"4b969b":"3f818d"),3.8f*s);
            }
            _hud.DrawCircle(port+new Vector2(-.216f,.125f)*r,r*.77f,new Color("173557"),true,-1,true);
            _hud.DrawArc(port,r,-2.2f,-.1f,45,VSea,2*s,true);
            Sun(dest,24*s,VSignal);
            _hud.DrawCircle(dest+new Vector2(3,2)*s,21*s,new Color("417195"),true,-1,true);
            _hud.DrawCircle(dest+new Vector2(8,3)*s,17*s,new Color("17345d"),true,-1,true);
            var plane=Point(.492f);
            Vector2 P(float x,float y)=>plane+new Vector2(x,y).Rotated(-.093f)*s;
            _hud.DrawColoredPolygon([P(-44,0),P(-16,-4),P(-16,4)],VSea);
            for(int i=-1;i<=1;i+=2)
            {
                _hud.DrawColoredPolygon([P(-13,0),P(-8,32*i),P(3,30*i),P(-1,0)],new Color("5c92bd"));
                for(int j=1;j<4;j++)Stroke(P(-13+j,8*j*i),P(1+j*.43f,8*j*i),VSignal,1);
            }
            _hud.DrawColoredPolygon([P(-18,-7),P(14,-7),P(27,-1),P(14,7),P(-18,7)],VPale);
            Stroke(P(-12,-7),P(-12,7),VGold,4*s);Stroke(P(10,-1),P(19,-1),VText,3*s);
        }
        else
        {
            Sun(port,24*s,VGold);Sun(dest,18*s,VSignal);
            if(card.Map==StoryMap.Constellation)
            {
                Sun(third,14*s,new Color("ec8466"));
                Caption("长炬",third.X+49,third.Y,16,VPale,52,true,true);
            }
            var signal=Point(.46f);
            _hud.DrawCircle(signal,5*s,VSea,true,-1,true);
            for(int i=0;i<3;i++)_hud.DrawArc(signal,(10+i*6)*s,-.92f,.47f,28,new(VSea,1-.19f*i),1.7f,true);
        }
        Caption("远航    /    "+card.Subject,box.Position.X+23,box.Position.Y+26,16,VPale,w*.57f,false,true);
        Caption(colony?"岬海":"岁灯",port.X,port.Y+h*.311f,16,VPale,90,true,true);
        Caption(colony?"远汐":"流萤",dest.X,dest.Y+h*.206f,16,VPale,90,true,true);
    }

    private void FlightGuide(float w,float h)
    {
        var ship=TrackedShip;
        var place=_voyagePlace;
        string title=_voyageLens switch
        {
            OrbitLens.Flight=>ship?.CallSign??"飞行",
            OrbitLens.Signals=>$"星际通信  ·  {_world.SystemCount} 颗恒星",
            OrbitLens.Night=>_world.PortName(place)+"  /  夜面",
            _=>_world.PortName(place)
        };
        Shade(new(0,0,w,119),false);
        if(!WaitingForChoice)
        {
            Chip("jour:flight:panel",_lens==Lens.Journal?"收起航程":"查看航程",new(22,22,137,42),
                _lens==Lens.Journal?VActive:VPlain,"past",15);
            Caption(title,177,43,17,VPale,Math.Min(244,w/2-389),false,true);
        }
        ClockBar(w);Nav(w);
        if(WaitingForChoice)return;
        if(Episode==null && _world.IsDeparture && Observation.Library.FirstOrDefault(a=>a.Map==_world.Scene) is {} story)
        {
            long at=story.NextStop(_world);
            string titleAt=VoyageStep(at,$"到第 {at/World.YearSeconds} 年末");
            Chip("jour:step",titleAt,new(22,80,160,40),VLight,"",14);
            Caption("已读档   ·   单条历史",195,100,14,VMist,181,false,true);
        }
        float rail=w-(_lens==Lens.Journal?395:20);
        if(_voyageLens==OrbitLens.Signals)DrawStellarChart(w,h,rail);
        if(_voyageLens==OrbitLens.Night && _sky.HarbourPixel(place,out var site))
        {
            bool lit=_world.ResolvePort(place) is {Active:true,Population:>0};
            TagLanding(site,lit?"点灯光回到"+_world.Sector(place.System).Regions(place.Planet)[place.Region].Name:"查看原址",
                "jour:flight:harbour",lit?VGold:VMist,rail,h,16);
        }
        if(ship!=null && _voyageLens==OrbitLens.Flight && ship.Stage==FlightStage.Survey)
            TagLanding(_sky.ProbePoint,"探测器","jour:flight:probe",VSea,rail,h,18);
        if(ship!=null && Landed && _voyagePlace==ship.From &&
            ship.Stage is FlightStage.Building or FlightStage.Window or FlightStage.Ascent)
        {
            var here=MapPoint(_towns.LaunchPoint(ship));
            string caption=ship.Stage==FlightStage.Building?"发射场施工":ship.CallSign;
            TagLanding(here,caption,"jour:flight:track",VGold,rail,h,36);
        }
        if(ship!=null && Landed && _towns.ArrivalPoint(ship) is {} cargo)
        {
            string tag=cargo.Waiting?"道路中断 · 等待接收":ship.OnBoard>0?$"转送 {ship.OnBoard} 人":$"送进仓库 · {ship.Food} 份粮";
            TagLanding(MapPoint(cargo.Vehicle),tag,"jour:flight:track",VGold,rail,h,30);
        }
        if(FlightFilm){VoyageSubtitle(w,h);return;}
        float y=h-66;
        Chip("jour:flight:home","回母城",new(22,y,114,43),VMuted,"center",15);
        if(_world.IsDistant)
            Chip("jour:flight:mail","星际信号",new(145,y,126,43),_voyageLens==OrbitLens.Signals?VActive:VMuted,"",15);
        else
            Chip("jour:flight:coast","看着陆点",new(145,y,126,43),VMuted,"",15);
        if(ship!=null)
        {
            string choice=_followFlight?"停止跟随":ship.Active?"跟随飞船":"回到落点";
            Chip(_followFlight?"jour:flight:stop":"jour:flight:track",choice,new(280,y,134,43),
                _followFlight?VActive:VLight,"",15);
            if(ship.Active)Chip("jour:flight:slow",_slowDocking?"慢看起降 · 开":"慢看起降 · 关",
                new(423,y,149,43),_slowDocking?VActive:VPlain,"",14);
        }
        if(_voyageLens==OrbitLens.Signals || InSpaceTour)
        {
            string help=_voyageLens==OrbitLens.Signals?"点恒星切换航线  ·  距离按光程比例":"拖动环视  ·  滚轮缩放  ·  H 隐藏界面";
            Caption(help,w-189,y+22,14,VMist,345,true,true);
            if(_lens!=Lens.Journal)Chip("jour:flight:reset","重置镜头",new(w-473,y,114,43),VMuted,"",15);
        }
        else if(VisitingStar)
        {
            string note="点当地居民可跟随";
            if(_towns.Inspect(_farResident) is {} person)
            {
                var point=MapPoint(person.Position);
                _hud.DrawArc(point,16,0,Mathf.Tau,45,VText,4.1f,true);
                _hud.DrawArc(point,16,0,Mathf.Tau,45,VGold,1.6f,true);
                note=person.Name+"    "+person.Activity;
                var box=new Rect2(22,h-127,Math.Min(490,rail-100),43);
                Plate(box,VGlass,VBorder,10);
                Caption(note,39,box.GetCenter().Y,15,VPale,box.Size.X-32);
            }
            else Caption(note,w-304,y+22,14,VMist,230,true,true);
            if(_towns.Count>0)Chip("jour:flight:watch",_farResident>=0?"不再跟随":"跟随居民",
                new(w-175,y,151,43),_farResident>=0?VActive:VMuted,"watch",15);
        }
        else Chip("jour:flight:visit","在地表自由观察",new(w-211,y,189,43),VMuted,"",15);
    }

    private void TagLanding(Vector2 point,string text,string id,Color color,float right,float height,float ring)
    {
        if(point.X<40 || point.X>right-30 || point.Y<105 || point.Y>height-115)return;
        if(point.X<370 && point.Y<192 && Episode!=null)return;
        if(_voyageLens==OrbitLens.Night || id=="jour:flight:probe")
        {
            var r=new Rect2(point-Vector2.One*20,Vector2.One*40);
            _zones.Add((r,id));
        }
        for(int k=0;k<4;k++)_hud.DrawArc(point,ring,Mathf.Pi*.5f*k+.11f,Mathf.Pi*.5f*k+.79f,16,new(color,.84f),1.6f,true);
        float sign=point.X>right-216?-1:1;
        float dy=point.Y<231?1:-1;
        var bend=point+new Vector2(sign*(ring+26),dy*(ring+31));
        float length=Math.Min(192,32+text.Length*17);
        var pos=bend+new Vector2(sign<0?-length:0,-18);
        Rect2 tag=new(pos,new(length,36));
        if(tag.End.X>right || tag.Position.X<12 || tag.End.Y>height-82 || tag.Position.Y<70 ||
            Episode!=null && tag.Intersects(new(20,76,339,100)))return;
        Stroke(point+new Vector2(.707f*sign,.707f*dy)*ring,bend,new(color,.92f),1.55f);
        Plate(tag,VGlass,new(color,.59f),10);
        Caption(text,tag.GetCenter().X,tag.GetCenter().Y,14,color,length-10,true);
        _zones.Add((tag,id));
    }

    private void DrawStellarChart(float w,float h,float rail)
    {
        int count=_world.SystemCount;
        var origin=_sky.StellarPoint(0);
        for(int i=1;i<count;i++)
        {
            var dest=_sky.StellarPoint(i);
            var dir=(dest-origin).Normalized();
            var a=origin+dir*53;var b=dest-dir*44;
            bool chosen=i==_route;
            Color ink=chosen?VSea:VSignal;
            if(a.DistanceTo(b)>34)
            {
                _hud.DrawDashedLine(a,b,new(ink,chosen?.65f:.31f),1.43f,6);
                var other=dir.Orthogonal();
                string span=(_world.SignalTime(0,i)/(double)World.YearSeconds).ToString("0.00")+" 光年";
                var mid=a.Lerp(b,.51f)+other*25;
                Caption(span,mid.X,mid.Y,14,ink,140,true,true);
                var s=_world.Transmissions.LastOrDefault(x=>x.From.System==i || x.To.System==i);
                if(s is {InTransit:true})
                {
                    float u=(float)s.Progress(_world.Seconds);
                    if(s.From.System!=0)u=1-u;
                    var pos=a.Lerp(b,u);
                    var vector=s.From.System==0?dir:-dir;
                    for(int k=0;k<17;k++)Stroke(pos-vector*k*2,pos-vector*(k+1)*2,new(ink,.88f-k*.05f),2.8f);
                    _hud.DrawCircle(pos,14,new(ink,.21f),true,-1,true);
                    _hud.DrawCircle(pos,5.5f,VPaper,true,-1,true);
                    if(pos.X>32 && pos.X<rail-24 && pos.Y>195 && pos.Y<h-110 &&
                       pos.DistanceTo(origin)>62 && pos.DistanceTo(dest)>62)
                        _zones.Add((new(pos-Vector2.One*17,Vector2.One*34),"jour:flight:star"+i));
                }
                var boat=_world.Fleet.FirstOrDefault(f=>f.To.System==i && f.Airborne);
                if(boat!=null)
                {
                    var pos=a.Lerp(b,(float)boat.PassageAt(_world.Seconds));
                    _hud.DrawColoredPolygon([pos+dir*9,pos-dir*8+other*5,pos-dir*4,pos-dir*8-other*5],VGold);
                }
            }
        }
        for(int i=0;i<count;i++)
        {
            var point=_sky.StellarPoint(i);
            if(point.X<71 || point.X>rail-60 || point.Y<119 || point.Y>h-123)continue;
            if(Episode!=null && point.X<402 && point.Y<224)continue;
            var ink=i==_route?VSea:i==0?VGold:VPale;
            var rect=new Rect2(point-new Vector2(45,43),new(90,86));
            _zones.Add((rect,"jour:flight:star"+i));
            if(rect.HasPoint(_pointer) || i==_route)_hud.DrawArc(point,43,0,Mathf.Tau,64,new(ink,.73f),1.4f,true);
            string label=_world.Sector(i).SunName+(i==0?"  ·  母星系":"");
            Caption(label,point.X,point.Y+61,17,ink,170,true,true);
        }
    }
}
