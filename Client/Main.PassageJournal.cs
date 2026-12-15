using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private string FlightDate(long t)=>SocialDate(t,true);
    private static string LeftFor(long left)
    {
        left=Math.Max(0,left);
        return left switch
        {
            >2*World.YearSeconds=>(left/(double)World.YearSeconds).ToString("0.00")+" 年",
            >=2*World.DaySeconds=>(left/World.DaySeconds)+" 天",
            >=3600=>$"{left/3600} 小时 {left/60%60} 分",
            >=60=>$"{left/60} 分 {left%60} 秒",_=>$"{left} 秒"
        };
    }
    private void FlightButton(string key,string label,int slot,float y,int theme=VMuted)
        =>JChip("flight:"+key,label,slot*159,y,152,theme,14);
    private void LegMeter(double amount,float y,Color tint)
    {
        var corner=new Vector2(_jx,_jy+y);
        float width=309;
        _hud.DrawRect(new(corner,new Vector2(width,4)),VBorder);
        float right=(float)Math.Clamp(amount,0,1)*width;
        _hud.DrawRect(new(corner,new Vector2(right,4)),tint);
        _hud.DrawCircle(corner+new Vector2(right,2),4,tint,true,-1,true);
    }
    private void DrawPassage()
    {
        JPages("航程","货舱","落点",_world.IsDistant?"来信":"补给");
        if(_world.Fleet.Count==0 && !_world.IsDistant)
        {
            JLine("还没有出发的船",166,VPaper,19);
            JParagraph("城市要先建成中继站，攒够粮食和材料，才能派出第一批移民。",208);
            JParagraph("想看完整的发射过程，可以打开文明故事，选择「第一艘移民船」。",293,VSea);
            JChip("firstship","选看第一艘移民船",0,394,310,VActive,15);
            return;
        }
        if(_shipId==0 && !_world.IsDistant)_shipId=1;
        var f=TrackedShip;
        if(_journalPage==3)
        {
            if(_world.IsDistant)DrawStellarMail();
            else SupplyPanel();
            return;
        }
        if(_journalPage==2){ColonyPanel(f);return;}
        if(f==null)
        {
            string remote=_world.Sector(_route).SunName;
            var sent=_world.Transmissions.LastOrDefault(b=>b.From.System==_route || b.To.System==_route);
            JLine($"岁灯   →   {remote}",165,VPaper,19);
            JLine("白湾还没有收到靠岸许可",205,VGold,16);
            JParagraph("收到当地议会的答复后，工程队才会动工。等回信的日子里，两地仍在各自发展。",248);
            if(sent!=null)
            {
                JLine(sent.InTransit?$"信号还要飞 {LeftFor(sent.Due-_world.Seconds)}":
                    sent.Missed?"母城错过了答复":"这封信已送达",333,VSea);
                LegMeter(sent.Progress(_world.Seconds),361,VSignal);
            }
            FlightButton("mail","看在途信号",0,416,VLight);
            FlightButton("home","回母城",1,416);
            return;
        }
        JLine(f.CallSign,162,VPaper,20,0,180);
        JLine(f.Leg,163,VSea,16,187,124);
        string source=_world.PortName(f.From),destination=_world.PortName(f.To);
        JLine(source+"    →    "+destination,198,VMist,15);
        if(_journalPage==1)
        {
            if(f.Departed==0)
            {
                JLine($"发射场已用 {f.PortParts} 材料",243,VGold,16);
                JParagraph("乘客和物资仍在母城。只有人手、道路和发射窗口同时就绪，才会扣账。",284);
                JLine($"错过窗口  {f.Missed} 次",366,VMist);
            }
            else
            {
                JLine($"登船 {f.Passengers} 人    已安置 {f.DeliveredPeople} 人",231,VGold);
                JLine($"口粮   装船 {f.LoadedFood}    已吃 {f.SpentFood}    交付 {f.DeliveredFood}",262);
                JLine($"材料   装船 {f.LoadedParts}    使用 {f.UsedParts+f.SurveyParts+f.StationParts+f.BuiltParts}    交付 {f.DeliveredParts}",291);
                JLine($"发射 {f.UsedParts}   中继站 {f.StationParts}   探测 {f.SurveyParts}   营地 {f.BuiltParts}",320,VMist,14);
                JLine($"船上还有 {f.OnBoard} 人  ·  {f.Food} 粮  ·  {f.Parts} 材料",354,VSea);
                JLine(f.ProbeAt>0?$"探测时当地收成   {f.LocalYield} 份":
                    f.CoastAt>0?"探测器已出发，等待实测数据。":"探测器尚未离船。",383,VMist,14);
            }
        }
        else
        {
            string time=f.Active?$"还需 {LeftFor(f.Due-_world.Seconds)}":FlightDate(f.End);
            JLine(time,231,VGold,15,0,157);
            JLine(f.Active?$"本段 {f.Progress(_world.Seconds):P0}":f.Deliveries==1?"交付一次":"未交付",231,VSea,14,195,116);
            LegMeter(f.Active?f.Progress(_world.Seconds):1,252,VSea);
            JParagraph(f.Why,282,VPale,20);
            JLine(f.Stage switch
            {
                FlightStage.Building or FlightStage.Window=>$"港口班组  {f.GroundCrew} 人   ·   错过窗口 {f.Missed} 次",
                FlightStage.Received=>$"安置 {f.DeliveredPeople} 人  ·  收到 {f.DeliveredFood} 粮  {f.DeliveredParts} 材料",
                _=>$"随船 {f.OnBoard} 人  ·  {f.Food} 粮  ·  {f.Parts} 材料"
            },337,VSignal,15);
            string hint=f.Stage switch
            {
                FlightStage.Building=>"点左上角「下一幕」看船坞建成。",
                FlightStage.Window=>"点飞船跟随，按空格继续。",
                FlightStage.Ascent or FlightStage.Descent=>"开启慢看起降，留意船身和地面。",
                FlightStage.Orbit or FlightStage.Docked=>"拖动镜头，可以看清对接口。",
                FlightStage.Camp=>"留意温室、供电和水站的变化。",
                FlightStage.Received=>"切到「落点」可从轨道看城镇。",
                FlightStage.Survey=>"点探测器，查看随船物资。",
                _=>"按空格继续。随时可返回母城。"
            };
            if(FlightFilm)hint=$"第 {f.Id} 航次   ·   "+FlightDate(_world.Seconds);
            JLine(hint,374,VMist,14);
        }
        if(_world.Fleet.Count>1)FlightButton("ship",$"换船  {f.Id} / {_world.Fleet.Count}",0,416);
        else FlightButton(_world.IsDistant?"mail":"home",_world.IsDistant?"看信号":"母城近况",0,416);
        if(f.Touched>0)FlightButton("coast","去落点",1,416,VLight);
        else if(_followFlight && f.Active)JChip(_journalPage==1?"page0":"page1",_journalPage==1?"回到航程":"清点货舱",159,416,152,VActive);
        else FlightButton("track","跟随这艘船",1,416,VLight);
    }
    private void ColonyPanel(Flight? f)
    {
        var a=OtherPort;
        var sector=_world.Sector(a.System);
        var p=_world.ResolvePort(a);
        var first=_world.Colony is {} col?_world.Mission(col.FirstShip):f;
        JLine(_world.PortName(a),163,VPaper,20);
        JLine($"{sector.SunName}星系    {a.Code}",196,VMist,14);
        if(p is {Active:true})
        {
            JLine($"{p.Population} 位居民    粮仓 {p.Stock} 份",238,VSea,17);
            if(_world.IsDistant)
            {
                JLine(f?.Deliveries==1?$"已安置 {f.DeliveredPeople} 位新居民":"当地议会独立运作",274,VGold);
                JParagraph("这里显示当地实况。母星系只能从已经收到的回信中获知情况。",312,VMist);
            }
            else
            {
                JLine(_world.Colony?.Independent==true?"长时间断供，已由当地议会自治":"新城与母城共同治理",275,VGold,15);
                if(_world.Colony is {} town)
                {
                    JLine("建城    "+FlightDate(town.Founded),307);
                    JLine($"后续补给 {town.Supplies} 次    {town.Food} 粮  {town.Parts} 材料",338);
                }
            }
            JLine("点「看灯光」，再点星球上的亮处。",378,VMist,14);
        }
        else if(first is {Touched:>0,Active:true})
        {
            JLine($"首批着陆  {first.OnBoard} 人",238,VSea,17);
            JLine($"临时库存    {first.Food} 粮    {first.Parts} 材料",276,VGold,15);
            JParagraph("居住舱暂作营房。温室、供水和太阳能板在同一片空地上逐步搭好。",316);
        }
        else
        {
            JLine(p!=null?"聚落已撤离":"还没有人在这里定居",235,VGold,16);
            JParagraph(first?.ProbeAt>0?$"探测器实测收成 {first.LocalYield} 份，等待登陆。":"可提前查看实际落点。船和居民到达后，这片地表才会开始变化。",278);
        }
        FlightButton("coast","去地表",0,416,VActive);
        if(p is {Active:true})FlightButton("lights","看灯光",1,416,VLight);
        else if(f!=null)FlightButton("track","回飞船",1,416,VLight);
        else FlightButton("mail","看回信",1,416,VLight);
    }
    private void SupplyPanel()
    {
        JLine("从白湾来的补给",162,VPaper,18);
        JLine(_world.Resupply?"允许安排下一班":"已暂停新班次",203,_world.Resupply?VSea:VGold);
        if(_world.Colony is {} town)
        {
            JLine($"距上次到货 {(_world.Seconds-town.LastDelivery)/World.DaySeconds} 天",237);
            JLine($"补给 {town.Supplies} 次    收到 {town.Food} 粮  {town.Parts} 材料",269);
            JLine(town.Independent?"当地议会已自治":"仍与母城共同治理",302,VSignal,15);
        }
        else JParagraph("等营地建成，母城才会筹备下一艘补给船。已经离港的船会继续飞。",239);
        JParagraph("断供后，冰缘的收成会决定新城能养活多少人。",346,VMist);
        FlightButton("supply",_world.Resupply?"暂停补给":"恢复补给",0,416,VActive);
        FlightButton("receiver",_world.Receiving?"停止接收":"恢复接收",1,416);
    }
    private void DrawStellarMail()
    {
        int star=_route;var sector=_world.Sector(star);
        var sent=_world.Transmissions.LastOrDefault(b=>b.From.System==star || b.To.System==star);
        var heard=_world.HeardAbout(0,star);
        JLine("岁灯   ↔   "+sector.SunName,164,VPaper,18,0,168);
        if(_world.SystemCount>2)JChip("flight:star"+(3-star),"换到"+_world.Sector(3-star).SunName,181,145,129);
        if(sent!=null)
        {
            string action=sent.Kind switch {BeaconKind.Invitation=>"靠岸请求",BeaconKind.Clearance=>"许可",
                BeaconKind.DockReport=>"抵达回执",BeaconKind.Inquiry=>"靠岸查询",_=>"拒绝"};
            string when=sent.InTransit?"还要 "+LeftFor(sent.Due-_world.Seconds):sent.Missed?"漏收":"已收到";
            JLine($"{_world.Sector(sent.From.System).SunName}发来的{action}    {when}",207,VGold,15);
            LegMeter(sent.Progress(_world.Seconds),231,VSignal);
        }
        JLine("母城现在知道的事",263,VSea,15);
        JParagraph(heard?.Decision??(!_world.Receiving?"母城接收机关闭，无法听到远方回信。":"还没收到答复，白湾不会提前派船。"),296);
        if(heard!=null)
            JLine($"来信说当时有 {heard.Population} 人，存粮 {heard.Supplies}。",357,VMist,14);
        else JLine("信号单程 "+LeftFor(_world.SignalTime(0,star)),357,VMist,14);
        JLine($"当地独立生活   ·   {sector.Civilizations.Count} 个文明",387,VSignal,14);
        FlightButton("receiver",_world.Receiving?"停止接收":"恢复接收",0,416,VMuted);
        if(TrackedShip!=null)FlightButton(TrackedShip.Active?"track":"coast",TrackedShip.Active?"跟随这艘船":"去落点",1,416,VLight);
        else FlightButton("coast","看对岸地表",1,416,VActive);
    }
}
