namespace Cosmos.Core;

public sealed partial class World
{
    // Ten passes: one station-keeping period is four days. Each fresh swath
    // uses the longitude under the vehicle and one attitude-selected latitude.
    // A rear-facing pass is occulted. The next orbit can revisit from the relay.
    private void ScanIce(IceMission m,int pass)
    {
        int column=(3+(int)Math.Round(4*(m.OrbitAngle(Seconds)-m.Longitude)/Math.Tau)+4)%4;
        int band=pass switch{1 or 2 or 5=>0,6 or 8 or 10=>1,_=>2};
        int region=m.Target==5?0:pass==0?1:band*4+column;
        var source=pass switch{0=>IceSource.Flyby,6 or 7=>IceSource.Relay,_=>IceSource.Orbiter};
        var site=m.Target==5?m.Sites[2]:m.Sites.Take(2).FirstOrDefault(s=>s.Region==region);
        int repeated=m.Passes.Count(p=>p.Success&&p.Region==region);
        bool blocked=pass==2&&Math.Cos(m.OrbitAngle(Seconds)-m.Longitude)<.01;
        string failure=!m.Powered?"探测器断电，未取得新足迹":blocked?"目标在背面，星体遮住传感视线":"";
        bool success=failure.Length==0;
        string name=site?.Name??Regions(3)[region].Name;
        string reason=!success?failure:source==IceSource.Flyby?"飞越取得粗略范围":
            (source==IceSource.Relay?"母船接力":"绕飞测绘")+(repeated>0?"，复扫校准误差":"，补进一处足迹");
        m.Passes.Add(new(pass,Seconds,site?.Site??-1,region,source,region,success,reason));
        IceNote(m,name+" · "+reason,pass==0||source==IceSource.Relay?m.Mother:m.Probe);
        if(!success)return;
        int error=pass==0?40:Math.Max(20,30-repeated*5);
        int water=site?.Water??(int)Math.Round(Regions(3)[region].Water*100);
        int ore=site?.Ore??StyleOf(Seed,region,24,100);
        int slope=site?.Slope??StyleOf(Seed,region,3,38);
        int noise=StyleOf(Seed,region,pass,13)-6;
        AddIceReport(m,source,site?.Site??-1,region,water+noise,ore-noise,slope+noise/3,error);
    }

    private void SurveyIcePoint(IceMission m,IceSource source)
    {
        if(!m.Powered)return;
        var site=m.Sites[m.Site];
        int error=source switch {IceSource.Lander=>20,IceSource.Rover=>14,_=>2};
        // Points are measured on the traversed path, never projected into
        // another region. A core assay has a much narrower uncertainty.
        AddIceReport(m,source,site.Site,site.Region,site.Water,site.Ore,site.Slope,error);
    }

    private void AddIceReport(IceMission m,IceSource source,int site,int region,int water,int ore,int slope,int error)
    {
        int id=m.Mail.Count(r=>r.Receiver==m.Owner)+1;
        long expires=Seconds+180*DaySeconds;
        m.Mail.Add(new(id,m.Owner,site,region,source,Math.Clamp(water,0,100),Math.Clamp(ore,0,100),
            Math.Max(0,slope),error,Seconds,expires,Seconds+2*DaySeconds));
    }

    // Both recipients retain the original instrument serial. Sharing is a
    // separate dispatch after decoding. Re-enabling it never clones a receipt.
    private void ShareIce(IceMission m,IceReport original)
    {
        if(!m.Shared||original.Receiver!=m.Owner||!original.Valid(Seconds)||
           m.Mail.Any(r=>r.Id==original.Id&&r.Receiver==m.Ally))return;
        m.Mail.Add(original with{Receiver=m.Ally,Next=Math.Min(original.Expires,Seconds+DaySeconds),
            Sent=0,Due=0,Distance=0,Received=0,Decoded=0,Adopted=0,Attempts=0});
    }

    private void ReadIceReport(IceMission m,int index)
    {
        var r=m.Mail[index];
        var destination=r.Receiver==m.Owner?m.Source:Outpost!.Partner;
        string name=PortName(destination);
        var city=ResolvePort(destination);
        void Store(IceReport updated,string text)
        {
            m.Mail[index]=updated;
            if(text.Length>0)IceNote(m,$"{name} · 第 {r.Id} 份报告"+text,m.Probe);
        }
        if(r.Adopted>0)
        {
            // Expiring evidence changes the current recommendation. Keep the
            // old measured data and all historical votes intact.
            Store(r with{Next=long.MaxValue},"");
            if(r.Site is 0 or 1&&Civilizations[r.Receiver].Alive)ChooseIceSite(m,r.Receiver,0);
            return;
        }
        if(city is not {Active:true}||city.CivId!=r.Receiver||!Civilizations[r.Receiver].Alive)
        {
            const string reason="原接收方消亡或地址已变，停止投递";
            Store(r with{Next=long.MaxValue,Failure=reason},"，"+reason);
            return;
        }
        if(Seconds>=r.Expires)
        {
            const string reason="已过有效期，未采用";
            Store(r with{Next=long.MaxValue,Failure=reason},reason);
            return;
        }
        long Later(long due)=>Math.Min(due,r.Expires);
        // Partner copies travel on the local council route. The second city
        // need not own a deep-space ground station to receive a decoded map.
        bool link=r.Receiver==m.Owner
            ? m.Relay&&Outpost is {OnDuty:>0} station&&station.Part(StationPart.Antenna).Active&&
              GroundStationReady(city)&&(r.Sent>0||m.Powered)
            : CanPass(m.Owner,m.Ally)&&(r.Sent>0||m.Shared);
        if(r.Received==0&&(!link||!Receiving))
        {
            Store(r with{Next=Later(Seconds+12*DaySeconds),Attempts=r.Sent==0?r.Attempts+1:r.Attempts,Sent=0,Due=0},
                r.Sent>0?"未收到回执，按原编号重发":r.Attempts==0?"在中继缓存，等待重试":"");
            return;
        }
        if(r.Sent==0)
        {
            // Reserve a downlink slot and lock propagation at emission. The
            // shared copy uses the two settlements' local communication path.
            double range=r.Receiver==m.Owner?IceDistance(m):2.0/24000;
            long due=Seconds+(r.Receiver==m.Owner?3:1)*DaySeconds+TravelSeconds(range);
            Store(r with{Distance=range,Sent=Seconds,Due=due,Next=Later(due),Attempts=r.Attempts+1},
                r.Attempts>0?"已按原编号重发":"正在传输");
        }
        else if(r.Received==0)
            Store(r with{Received=Seconds,Next=Later(Seconds+DaySeconds)},"已到达，等待解译");
        else if(r.Decoded==0)
        {
            var decoded=r with{Decoded=Seconds,Next=Later(Seconds+DaySeconds)};
            Store(decoded,"已解译，等待议会审议");
            ShareIce(m,decoded);
        }
        else
        {
            Store(r with{Adopted=Seconds,Next=r.Expires},"已归档");
            if(r.Site is 0 or 1)ChooseIceSite(m,r.Receiver,r.Id);
        }
    }

    private void ChooseIceSite(IceMission m,int civ,int id)
    {
        // Route prices are known at launch. Geology, slope and uncertainty
        // enter only from the recipient's adopted reports, never Sites.Water.
        IceReport? Adopted(int site)=>m.Mail.Where(r=>r.Receiver==civ&&r.Site==site&&r.Adopted>0&&r.Valid(Seconds))
            .OrderBy(r=>r.Error).ThenByDescending(r=>r.Measured).FirstOrDefault();
        int Score(int site,IceReport? r)=>100-2*m.Sites[site].Supply+
            (r==null?0:r.Low+Math.Max(0,r.Ore-r.Error)/4-r.Slope);
        var a=Adopted(0);var b=Adopted(1);
        int near=Score(0,a),far=Score(1,b);
        int selected=b is {Error:<=14}&&far>near+3?1:0;
        string reason=selected==1?"冰穹水冰下限和矿化收益足以抵消坡度与远程补给成本。":
            b==null?"冰穹缺少有效报告，暂留补给便宜的极辉。":
            b.Error>14?"远区仅有初测，仍等巡视车复核，保留极辉。":
            "计入冰量、矿化、坡度与补给后，改址收益不足，保留极辉。";
        if(id==0&&m.Choices.LastOrDefault(x=>x.Civ==civ) is {} prior&&
           prior.Near==near&&prior.Far==far&&prior.Reason==reason)return;
        m.Choices.Add(new(Seconds,civ,selected,near,far,id,reason));
        if(id!=0)IceNote(m,Civilizations[civ].Name+"议会 · "+reason);
    }
}
