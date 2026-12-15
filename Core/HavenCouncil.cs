namespace Cosmos.Core;

public sealed partial class World
{
    // Compare the same integer scores at every meeting. The wait option
    // includes the retained commitment; close ties keep the current policy.
    private void SelectHavenRoute(HavenProgram h)
    {
        var ring=h.Sites[1];var moon=h.Sites[2];var ice=h.Sites[3];
        int costs=h.Freight*5;
        int openings=h.Capacity-h.Population;
        int demand=h.Sites.Skip(1).Sum(x=>x.NeedParts+x.NeedFood);
        bool exposed=!h.Supply||!h.SpareSupply;
        bool land=h.Supply&&h.Life&&h.Power&&h.Water;
        int margin=FreeFood(h,ring)-ring.Population;
        int hands=h.Sites.Skip(1).Sum(s=>s.Workers);
        bool shortage=h.Established!=0&&margin<0;
        var school=SchoolAt(h.Source.Town)?.Focus;
        HavenScore[] candidates=[
            new(HavenRoute.Home,10+(!h.Life?200:0)+(exposed?96:0)+(shortage?28:0),
                !h.Life?"维生舱隔离，优先安置居民":exposed?"补给中断，保留母港安全口粮":"保留母港应急储备"),
            new(HavenRoute.Colony,land?115-3*costs+(moon.Ore>0?7:0)+(ice.Active?8:0):-1,
                $"有勘测档案，运价 {h.Freight}，碎银矿藏余 {moon.Ore}"),
            new(HavenRoute.Habitat,h.Power&&h.Life?70+Math.Min(16,openings*2)+Math.Clamp(2-h.Freight,0,1)*38+
                (h.Established==0?35:0)+(school==PathKind.Living?25:0):-1,
                $"空余床位 {Math.Max(0,openings)}，近轨接驳运价 {h.Freight}"),
            new(HavenRoute.Automation,h.Power&&h.SpareSupply?30+3*costs+Math.Min(15,demand)+(school==PathKind.Machine&&moon.Active?48:0):-1,
                $"跨站运费压力 {costs}，在岗 {hands} 人，备件{(h.SpareSupply?"可运":"停发")}"),
            new(HavenRoute.Energy,h.Power?20+Math.Max(0,6-h.Battery):230,
                h.Power?$"蓄电余量 {h.Battery}":"扩建母线停电，优先恢复能源"),
            new(HavenRoute.DeepSpace,h.Signal&&h.Power?30+(h.Prospect&&ice.Samples>0?180:0)+
                (school==PathKind.Mind&&ice.Active&&ice.Samples>0?78:0):-1,$"冰原有效记录 {ice.Samples}，观测窗口{(h.Prospect?"已开放":"未开放")}"),
            new(HavenRoute.Ecology,30+(h.Protection?180:0)+(!h.Water?110:0)+(school==PathKind.Habitat?12:0),
                h.Protection?"限制矿区扰动，转向样品观察":!h.Water?"取水口冻结，暂停耗水生产":"维持水源与矿区恢复")
        ];
        var best=candidates.OrderByDescending(x=>x.Score).ThenByDescending(x=>x.Route==h.Route).ThenBy(x=>x.Route).First();
        int wait=Math.Max(45,candidates[(int)h.Route].Score+3);
        bool keep=best.Score<=wait;
        var winner=keep?candidates[(int)h.Route]:best;
        if(h.Choices.Count==0||winner.Route!=h.Route)
            HavenNote(h,"Route",winner.Reason+"。");
        h.Route=winner.Route;
        h.Style=h.Route switch
        {
            HavenRoute.Colony=>3,HavenRoute.Habitat=>2,HavenRoute.Automation=>4,
            HavenRoute.Energy=>5,HavenRoute.DeepSpace=>1,HavenRoute.Ecology=>2,_=>0
        };
        h.Council.Add(new(Seconds,h.Route,wait,Array.AsReadOnly(candidates),(keep?"维持当前方案。":"")+winner.Reason));
    }

    private void InterruptHavenMail(HavenProgram h)
    {
        if(h.Mail.LastOrDefault() is not {Received:0,Failure.Length:0} letter)return;
        h.Mail[^1]=letter with{Failure="收发失联，议案未送达"};
        HavenNote(h,"Lost",$"第 {letter.Id} 封来信失联，协定尚未生效。");
    }

    private void DiscussHaven(HavenProgram h)
    {
        if(!h.Signal||h.Mail.LastOrDefault() is {Adopted:0,Failure.Length:0})return;
        HavenPact pact;
        if(h.Supply&&h.SpareSupply)
        {
            if(h.Cooperation&&!h.Autonomous)return;
            pact=HavenPact.Reconnect;
        }
        else
        {
            if(h.Interruptions<2||h.Autonomous)return;
            var moon=h.Sites[2];var ice=h.Sites[3];
            bool local=moon.Active&&ice.Active&&(moon.Mined>0||ice.Harvest>0)&&h.Water;
            int delay=h.Freight+Math.Min(8,h.Interruptions);
            bool charter=local&&!h.Representation&&delay>=6;
            pact=charter?HavenPact.Charter:HavenPact.Appeal;
            if(!h.Cooperation&&pact==HavenPact.Appeal)return;
        }
        int from=pact==HavenPact.Reconnect?0:3;
        int to=from==0?3:0;
        string text=pact switch
        {
            HavenPact.Charter=>"地方已有生产能力，运输延迟且缺少议席，申请自治",
            HavenPact.Appeal=>h.Representation?"地方代表提出应急补给案":"外运迟滞，地方议会请求援助",
            _=>"恢复联系，重开货运协定，沿用旧港、船票与合同"
        };
        // Delivery includes the local courier and the receiver's relay
        // window. Freeze the estimate at dispatch, never at receipt.
        var a=Position(h.Source.Planet);var b=Position(3);
        double distance=Math.Sqrt(Math.Pow(b.X-a.X,2)+Math.Pow(b.Y-a.Y,2));
        long due=Seconds+(5+h.Freight)*DaySeconds+(long)Math.Ceiling(distance*500);
        h.Mail.Add(new(h.Mail.Count+1,pact,from,to,Seconds,due,h.Current.Count(t=>t.Type==HavenTrip.Freight),text));
        HavenNote(h,"Send",text+"。已发信，等待接收。",site:from);
    }

    private void ReceiveHavenMail(HavenProgram h)
    {
        if(h.Mail.LastOrDefault() is not {Adopted:0,Failure.Length:0} letter||Seconds<letter.Due)return;
        if(letter.Received==0)
        {
            h.Mail[^1]=letter with{Received=Seconds};
            HavenNote(h,"Receive",$"第 {letter.Id} 封议案抵达，次日表决。",site:letter.To);return;
        }
        if(Seconds<letter.Received+DaySeconds)return;
        bool open=h.Supply&&h.SpareSupply;
        if((letter.Pact==HavenPact.Reconnect)!=open||letter.Pact==HavenPact.Charter&&(h.Representation||!h.Water))
        {
            h.Mail[^1]=letter with{Failure="收信后条件已变，提案撤回"};
            HavenNote(h,"Withdraw","收信后条件已变，保留旧约，等候复议。");return;
        }
        h.Mail[^1]=letter with{Adopted=Seconds};
        h.Autonomous=letter.Pact==HavenPact.Charter;
        h.Cooperation=letter.Pact==HavenPact.Reconnect;
        HavenNote(h,"Adopt",(h.Autonomous?"地方自治生效":h.Cooperation?"恢复合作协定":"求援议案通过")+
            $"。发信时在途的 {letter.Contracts} 笔货单按原约结清。",site:letter.To);
        if(letter.Pact==HavenPact.Reconnect)SupplyHaven(h);
    }
}
