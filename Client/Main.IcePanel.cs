using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using IP=IceKit.Part;
using IV=IceKit.View;

public partial class Main
{
    private static readonly string[] IceNames=["等待立项","预留物资","装载设备","飞向目标","引力捕获","逐圈扫描","释放着陆器","下降","落地检查","驶出舱门","绕坡巡视","采集样品","原路折返","交接样品","升空","轨道交接","等待返航窗口","返回母星","送达实验室","任务完成","着陆损毁","巡视中断","取消出航"];
    private static readonly string[] IceKinds=["近距飞越","环绕观测","冰原着陆","小行星采样","载人考察"];
    private static readonly string[] IceCourses=["正常回传","中继停机","强落陡坡","小行星采样","载人考察"];
    private static readonly string[] IceOrders=["正常巡视","低电返程","模拟失联","等候日照"];
    private static readonly string[] IceInstruments=["飞越","环绕器","中继","着陆器","巡视车","岩芯"];
    private static readonly (IP Id,string Label)[] IceParts=[(IP.Mother,"母船"),(IP.Probe,"探测器"),(IP.Lander,"着陆器"),(IP.Rover,"巡视车"),(IP.Capsule,"采样舱")];
    private int IceCivilization=>_iceReader==2?Mission.Ally:Mission.Owner;
    private string IceWhen(long at)=>at<=0||at==long.MaxValue?"—":$"第 {(at-Mission.Start)/World.DaySeconds+1} 天  {(at-Mission.Start)%World.DaySeconds/3600:00} 时";
    private string IceName=>IceNames[(int)Mission.Phase];
    private string IceTownName(int id)=>_world.Civilizations[id].Name;
    private string IceHeadline()
    {
        var m=Mission;
        if(m.Phase==IcePhase.Planned)return m.Target==5?"从灰帆带回一份岩样":m.Kind==IceKind.Crew?"带着补给去考察，再把居民接回家":"两片冰原，哪一处更适合落脚？";
        if(m.Phase==IcePhase.Complete)return m.Researched>0?"样本已在母城完成研究":"任务结束，查看母城收到的报告";
        if(!m.Relay&&m.Reports.Any(r=>r.Sent==0&&r.Failure.Length==0))return "报告还在缓存，母城没有收到";
        if(!m.Powered&&!m.Finished)return "调查仪器断电，等待恢复供电";
        return IceName;
    }
    private void IceParagraph(string text,float x,float y,float width,int count,int px,Color color,float dy=24)
    {
        if(string.IsNullOrWhiteSpace(text))return;
        var font=GetThemeDefaultFont();int size=AccessSize(px);
        for(int i=0;i<count&&text.Length>0;i++)
        {
            int n=0;
            if(i==count-1)n=text.Length;
            else while(n<text.Length&&font.GetStringSize(text[..(n+1)],fontSize:size).X<width)n++;
            if(n>2&&n<text.Length&&"。！？，、；」".Contains(text[n]))n--;
            if(n>1&&n<text.Length&&"「（".Contains(text[n-1]))n--;
            n=Math.Max(1,n);
            Caption(text[..n],x,y+dy*i,px,color,width);
            text=text[n..].TrimStart();
        }
    }
    private void IceEntrance(float w,float h)
    {
        float y=(Landed?135:CanWatchWeather?180:130)+(_world.Outpost==null?0:49);
        if(IsSurveySample||ActiveBay!=null)y+=52;
        Chip("ice:open","行星际探索   P",new(w-200,y,176,41),VActive,"system");
        if(IceExample)Chip("ice:exit","回原世界",new(w-200,y+49,176,41));
        if(!Landed && _sky.IceShipPixel is {} p && p.X>150&&p.X<w-300 && p.Y>146 && p.Y<h-150 && !_zones.Any(z=>z.Rect.Intersects(new Rect2(p.X-118,p.Y-48,236,52))))
            Chip("ice:open","探索船 · "+Mission.TargetName,new(p.X-80,p.Y-46,160,31),VActive,"",13);
        if(!_iceTown||!Landed||_world.Ice==null)return;
        var d=Mission.Decision(Mission.Owner);
        string received=Mission.Reports.Count(r=>r.Receiver==Mission.Owner&&r.Decoded>0).ToString();
        float top=h-319;
        Plate(new(23,top,390,198),VGlass,VBorder,14);
        Caption(TownTitle(_world,Mission.Source)+"   /   议会收信",42,top+27,18,VPaper,312);
        Chip("ice:townoff","×",new(362,top+9,37,36),VPlain);
        Caption($"已解译 {received} 份    推荐 {Mission.Sites[d.Site].Name}",42,top+62,17,VSea,350);
        IceParagraph(d.Reason,42,top+93,348,2,14,VPale);
        Chip("ice:open","回到考察现场   P",new(42,top+143,204,39),VActive);
    }
    private void DrawIce(float w,float h)
    {
        if(_hideHud)return;
        var m=Mission;
        Shade(new(0,0,w,150),false);
        Shade(new(0,0,486,h),true);
        if(_iceView!=IV.Orbit||_icePage==IcePage.Atlas)
            Plate(new(12,80,359,h-168),new Color("071623b2"),new Color("35495470"),13);
        Chip("ice:system","星系全景",new(23,22,130,42),0,"system");
        Chip("ice:home","母城收信",new(162,22,132,42),0,"down");
        ClockBar(w);
        Chip("save","存档",new(w-270,22,102,42),0,"save");
        Chip("ice:exit",IceExample?"回原世界":"退出跟随",new(w-156,22,132,42));
        float x=24;
        Caption(m.TargetName+"  /  "+IceKinds[(int)m.Kind],x,107,22,VPaper,347,false,true);
        Caption(IceWhen(_world.Seconds)+"   ·   "+IceName,x,141,15,VSea,340,false,true);
        Chip("ice:flight","跟拍",new(x,169,75,37),_icePage==IcePage.Flight?VActive:0);
        Chip("ice:atlas","选址",new(x+81,169,75,37),_icePage==IcePage.Atlas?VActive:0);
        Chip("ice:mail","收信",new(x+162,169,75,37),_icePage==IcePage.Mail?VActive:0);
        Chip("ice:mission","任务簿",new(x+243,169,91,37),_icePage==IcePage.Mission?VActive:0);
        switch(_icePage)
        {
            case IcePage.Flight:IceFlightCard();break;
            case IcePage.Mail:IceLetters();break;
            case IcePage.Atlas:IceEvidence();break;
            case IcePage.Mission:IceResources();break;
            case IcePage.Routes:IceExamples();break;
        }
        if(IceExample)
        {
            Chip("ice:go0","正常回传",new(w-377,84,110,39),IceSide==0?VActive:0);
            Chip("ice:go1","中继停机",new(w-259,84,110,39),IceSide==1?VActive:0);
            Chip("ice:routes","更多航次",new(w-141,84,117,39),_icePage==IcePage.Routes?VLight:0);
        }
        Chip("ice:follow","一路跟随   F",new(w-173,159,149,39),_iceAuto?VActive:0);
        Chip("ice:orbit","看扫描轨道",new(w-173,207,149,39),!_iceAuto&&_iceView==IV.Orbit?VActive:0);
        Chip("ice:ground","看落点",new(w-173,255,149,39),!_iceAuto&&_iceView==IV.Ground?VActive:0);
        if(_icePage==IcePage.Atlas)IceGrid(w,h);
        if(_iceView==IV.Orbit&&_iceKit!.SiteVisible)
        {
            var spot=_iceKit.Screen(IP.Site)*Size/(Vector2)_iceViewport!.Size;
            var rect=new Rect2(spot.X-88,spot.Y-59,176,35);
            if(spot.X>470&&spot.X<w-392&&spot.Y>185&&spot.Y<h-138)
            {
                _hud.DrawCircle(spot,5,VGold);Stroke(spot,spot+new Vector2(0,-24),VGold);
                Chip("ice:ground",m.Sites[m.Site].Name+"   ·   落点 "+m.Region,rect,VActive,"",14);
            }
        }
        if(!m.Finished||m.Reports.Any(r=>r.Adopted==0&&r.Failure.Length==0))
        {
            Chip("ice:next","下一关键事件   J",new(24,h-73,198,47),VLight,"watch",16);
            Chip("ice:step","逐项推进",new(232,h-73,126,47));
        }
        else Chip("ice:atlas","查看选址结果",new(24,h-73,334,47),VLight,"watch",16);
        float width=Math.Min(w-418,766),left=(w+372-width)/2;
        Caption("拖动环绕    滚轮缩放    H 隐藏    Tab 选址",left+width/2,h-130,14,VPale,width,true,true);
        Plate(new(left,h-108,width,83),VGlass,VBorder,13);
        Caption(IceHeadline(),left+width/2,h-82,18,VGold,width-28,true);
        string guide=m.Phase==IcePhase.Planned?"按空格连续跟随，或按 J 前进。点「选址」查看两地资料。":
            m.History.LastOrDefault()?.Text??m.Reason;
        Caption(guide,left+width/2,h-49,15,VPale,width-28,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }
    private void IceFlightCard()
    {
        var m=Mission;
        for(int i=0;i<IceParts.Length;i++)
        {
            var (p,name)=IceParts[i];
            float y=225+45*i;
            bool visible=_iceKit!.Has(p);
            if(visible)Chip("ice:part"+(int)p,name,new(24,y,119,37),p==_iceFocus?VActive:0);
            else Caption(name,41,y+19,15,VMist,100);
            string label=p switch
            {
                IP.Mother=>m.Returned>0?"已回港":m.Launched>0?"航次 "+m.Order.Sortie:"准备出港",
                IP.Probe=>m.Separated?$"独立飞行 · 扫过 {m.Coverage} 区":"尚未分离",
                IP.Lander=>m.Phase==IcePhase.Wreck?"受损 · 留在陡坡":m.Landed>0?m.Sites[m.Site].Name:m.Released>0?"下降中":"等待释放",
                IP.Rover=>m.Deployed?$"电量 {m.Battery}/14  路点 {m.Route.Count}":"尚未驶出",
                _=>m.Laboratory>0?"样本已入库":m.Sealed?"已封存":m.OnRover>0?(m.Phase==IcePhase.Unload?"交接中":"在车上"):"空舱"
            };
            Caption(label,159,y+19,14,visible?VPale:VMist,195);
        }
        Plate(new(24,468,334,135),VGlass,VBorder,12);
        Caption("下一步",41,494,14,VGold,102);
        if(m.Released>0)Caption(m.Sites[m.Site].Name+"   /   落点 "+m.Region,159,494,14,VSea,181);
        var hint=m.Phase switch
        {
            IcePhase.Planned=>"货物准备好后，探索船将前往目标。点「任务簿」调整方案。",
            IcePhase.Wreck=>"陡坡让着陆器失去支撑。切回正常回传，比较安全落点。",
            IcePhase.Complete=>"点「母城收信」回到出发地，查看收到的证据和选址结果。",
            IcePhase.Stranded=>"巡视车已停驶。点「任务簿」查看留在现场的样本。",
            _ when !m.Relay=>"中继已关闭。点「收信」查看缓存，再恢复中继。",
            _ when m.Deployed&&m.Sampled==0=>"近看巡视车绕开山脊，检查电量和取样动作。",
            _ when m.Sampled>0=>"数据和岩样分别返航。点「任务簿」核对样品去向。",
            _ when m.Coverage>0=>"在「选址」切换调查方和合作方，比较已知信息。",
            _=>"点设备切换镜头，按 F 恢复自动跟拍。"
        };
        IceParagraph(hint,41,526,299,3,15,VPale,25);
    }
    private void IceReaderTabs()
    {
        string[] names=["观察者","调查方","合作方"];
        for(int i=0;i<3;i++)Chip("ice:reader"+i,names[i],new(24+i*114,222,106,36),_iceReader==i?VActive:0,"",14);
    }
    private void IceEvidence()
    {
        IceReaderTabs();
        var m=Mission;long now=_world.Seconds;
        int civ=IceCivilization;
        Caption(_iceReader==0?"现场实况   ·   不计入议会决策":IceTownName(civ)+"   ·   已解译资料",26,280,15,VGold,333);
        for(int i=0;i<2;i++)
        {
            float y=302+i*106;
            var s=m.Sites[i];var r=m.Known(civ,i,now);
            bool raw=_iceReader==0;
            bool old=m.Reports.Any(a=>a.Site==i&&a.Receiver==civ&&a.Decoded>0&&a.Expires<=now);
            bool waiting=m.Reports.Any(a=>a.Site==i&&a.Receiver==civ&&a.Received>0&&a.Decoded==0);
            string water=raw?s.Water.ToString():r!=null?$"{r.Low}–{r.High}":old?"已过期":waiting?"待解译":"未知";
            Plate(new(24,y,334,96),VGlass,VBorder,11);
            Caption(s.Name+(m.Region==s.Region&&m.Target!=5?"  ·  落点 "+s.Region:""),39,y+20,16,VPaper,194);
            Caption($"补给 {s.Supply}",250,y+20,14,VMist,95);
            Caption("水冰 "+water+(raw||r!=null?"%":""),39,y+49,15,raw||r!=null?VSea:VGold,156);
            Caption(raw?$"矿物 {s.Ore}%  坡度 {s.Slope}°":r==null?"矿物与地形未知":$"矿物 {r.Ore}%  坡度 {r.Slope}°",184,y+49,14,VPale,164);
            Caption(raw?"实况仅供对照":r==null?"等待调查资料":IceInstruments[(int)r.Source]+"    "+IceWhen(r.Measured),39,y+76,13,VMist,307);
        }
        var d=m.Decision(civ);
        Caption((_iceReader==0?"调查方":IceTownName(civ))+"建议  ·  "+m.Sites[d.Site].Name,25,535,17,VSea,214);
        Caption($"近 {d.Near}   远 {d.Far}",242,535,13,VMist,116);
        IceParagraph(d.Reason,25,565,329,3,14,VPale,22);
    }
    private void IceGrid(float w,float h)
    {
        float left=w-286,top=Math.Min(319,h-374);
        var m=Mission;int civ=IceCivilization;long now=_world.Seconds;
        Plate(new(left,top,262,226),VGlass,VBorder,12);
        Caption("远汐    /    观测足迹",left+14,top+23,15,VPaper,227);
        for(int cell=0;cell<12;cell++)
        {
            var report=m.KnownRegion(civ,cell,now);
            bool done=_iceReader==0?m.Scans.Any(s=>s.Success&&s.Cell==cell&&s.Site!=2):report!=null;
            bool expired=!done&&_iceReader!=0&&m.Reports.Any(r=>r.Site!=2&&r.Receiver==civ&&r.Region==cell&&r.Decoded>0&&r.Expires<=now);
            var rect=new Rect2(left+14+59*(cell%4),top+45+39*(cell/4),54,34);
            int site=cell==m.Sites[0].Region?0:cell==m.Sites[1].Region?1:-1;
            Plate(rect,done?new Color("205957"):new Color("192b39"),site>=0?VGold:VBorder,5);
            Caption(site==0?"近":site==1?"远":expired?"旧":done?"✓":"·",rect.GetCenter().X,rect.GetCenter().Y,14,done?VSea:expired?VGold:VMist,46,true);
        }
        Caption(_iceReader==0?"青色为仪器扫过的区域":"青色为已解译且有效的区域",left+14,top+180,13,VSea,237);
        Caption("金框为候选地    灰底为未知或过期",left+14,top+206,13,VMist,235);
    }
    private void IceLetters()
    {
        IceReaderTabs();
        var m=Mission;
        var list=m.Reports.Where(r=>_iceReader==0||r.Receiver==IceCivilization&&r.Received>0).Reverse().ToArray();
        _iceReport=Math.Min(_iceReport,Math.Max(0,list.Length-1));
        if(list.Length==0)
        {
            Caption(_iceReader==0?"尚未采集到观测数据":"尚无送达的报告",28,313,17,VGold,321);
            IceParagraph("数据需要经历采集、发报、抵达和解译。合作方还需要调查方同意共享。",28,359,314,4,15,VPale);
        }
        else
        {
            var r=list[_iceReport];
            Plate(new(24,274,334,263),VGlass,VBorder,12);
            string region=r.Site>=0?m.Sites[r.Site].Name:_world.Regions(3)[r.Region].Name;
            Caption($"第 {r.Id} 号  ·  {region}",40,301,16,VPaper,280);
            Caption($"{IceInstruments[(int)r.Source]}   →   {IceTownName(r.Receiver)}",40,329,14,VMist,290);
            int j=0;
            foreach(var (status,at) in new[]{("采集",r.Measured),("发报",r.Sent),("收到",r.Received),("解译",r.Decoded),("采用",r.Adopted)})
            {
                Caption(status,40,361+26*j,14,VMist,80);
                Caption(IceWhen(at),124,361+26*j,14,at>0?VSea:VPale,211);j++;
            }
            var state=r.Failure.Length>0?r.Failure:r.Expires<=_world.Seconds?"资料过期":r.Decoded>0?$"水冰 {r.Low}–{r.High} · 误差 ±{r.Error}":r.Received>0?"等待解译":r.Sent>0?"信号传输中":"缓存中 · 等待发报";
            Caption(state,40,505,15,VGold,300);
            Chip("ice:prior","上一份",new(24,547,94,34),VMuted);
            Caption($"{list.Length-_iceReport} / {list.Length}",191,564,14,VPale,103,true);
            Chip("ice:later","下一份",new(263,547,95,34),VMuted);
        }
        Chip("ice:relay",m.Relay?"关闭中继":"恢复中继",new(24,590,154,36),m.Relay?0:VLight,"",14);
        Chip("ice:share",m.Shared?"停止共享":"与合作方共享",new(187,590,171,36),m.Shared?VActive:0,"",14);
    }
    private void IceResources()
    {
        var m=Mission;
        if(m.Phase==IcePhase.Planned)
        {
            Caption("出发前调整提案",24,249,17,VGold,322);
            Chip("ice:kind","方案    "+IceKinds[(int)m.Kind]+"   ›",new(24,277,334,42),VActive);
            Chip("ice:fuel","燃料  "+m.Fuel,new(24,330,160,40));
            Chip("ice:window","推迟  "+m.Window+" 天",new(194,330,164,40));
            Chip("ice:risk","风险  "+m.Risk,new(24,381,160,40));
            Chip("ice:life","维生余量  "+m.Life,new(194,381,164,40));
            IceParagraph("点选调整条件，按 J 查看议会选择。燃料、窗口、地形风险与返航余量都会影响航次。",24,455,331,4,14,VPale);
        }
        else
        {
            Plate(new(24,225,334,303),VGlass,VBorder,12);
            Caption($"货批 {m.Order.Batch}   ·   "+TownTitle(_world,m.Source),40,253,17,VPaper,301);
            Caption($"已用燃料 {m.FuelUsed} / {m.Fuel}     口粮 {m.Food}",40,290,14,VPale,301);
            Caption($"岩样 {m.Deposit} 克     原地剩余 {m.Remaining} 克",40,323,14,VPale,301);
            Caption($"车上 {m.OnRover}    封装 {m.InCapsule}    实验室 {m.Laboratory}",40,353,14,VSea,308);
            Caption(m.Researched>0?"实物研究完成  "+IceWhen(m.Researched):"实物研究等待岩样入库",40,384,14,VGold,306);
            string who=m.Crew is {} p?p.Name+"  ·  "+(p.Returned>0?"已返乡":p.Duty>0?"考察轮值":p.Departed>0?"飞行中":"等候出发"):$"扫描 {m.ScanCount} 次    覆盖 {m.Coverage} 区";
            Caption(who,40,417,15,VPaper,305);
            IceParagraph(m.Bids.LastOrDefault(b=>b.Chosen)?.Reason??m.Reason,40,453,300,3,14,VMist,21);
        }
        if(m.Phase<IcePhase.Deploy)Chip("ice:rover","巡视策略    "+IceOrders[m.RoverPolicy]+"    ›",new(24,540,334,39));
        Chip("ice:power",m.Powered?"切断调查供电":"恢复调查供电",new(24,589,166,36),m.Powered?0:VLight,"",14);
        Chip("ice:mail","通信记录",new(201,589,157,36),VActive,"",14);
    }
    private void IceExamples()
    {
        Caption("从同一份提案出发",24,246,18,VGold,319);
        for(int i=0;i<IceCourses.Length;i++)Chip("ice:go"+i,IceCourses[i],new(24,270+46*i,334,39),IceSide==i?VActive:0);
        IceParagraph("前两条历史按同一天对照。其余航次分别计时。重看会重新生成五条历史，请先存档。",25,523,329,3,14,VPale,22);
        Chip("ice:restart","重新开始全部航次",new(24,587,334,38));
    }
}
