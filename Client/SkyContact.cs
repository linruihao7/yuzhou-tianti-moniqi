using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using Kind=OrbitalModels.SurveyKind;

// Keys survive a camera change and a save/reload. The display list is a projection
// of existing records. It does not create tasks, award supplies or move the clock.
internal readonly record struct SkyContact(string Key,Kind Type,string Name,int Body,Vector3 Offset,
    string State,bool Powered,bool Retired=false,int Destination=0,float Transit=0,
    bool Carrying=false, float Work=0, int Variant=0, string Origin="")
{
    internal const string Dock="outpost";
    internal static Vector3 Vec(OrbitalVector v)=>new((float)v.X,(float)v.Y,(float)v.Z);
    internal static bool Any(World w)
    {
        if(w.Outpost!=null)return true;
        if(w.HasOrbital && w.WeatherSatellite is {Orbit:>0} && (!w.HasSurvey||w.WeatherCollectedAt==0))return true;
        if(w.HasSurvey)foreach(var c in w.SurveyFleet)if(c.Visible)return true;
        if(w.HasPassage)foreach(var f in w.Fleet)if(f.Airborne && f.From.System==w.SystemNumber)return true;
        for(int i=1;i<=3;i++)if(w.Station(i).Visible)return true;
        return false;
    }
    internal static void Collect(World w,List<SkyContact> contacts)
    {
        contacts.Clear();
        long t=w.Seconds;
        if(w.HasOrbital && w.WeatherSatellite is {Orbit:>0} m && (!w.HasSurvey||w.WeatherCollectedAt==0))
        {
            bool storm=w.HasSurvey && w.WeatherOffline;
            contacts.Add(new("w"+m.Order.Batch,Kind.Weather,"气象卫星",2,Vec(OrbitalMotion.Position(t,m.Orbit)),
                m.Retired?"退役留轨":storm?"日暴停机":m.Status,m.Powered&&!storm,m.Retired,Origin:m.Order.Source.Code));
        }
        if(w.HasSurvey)
        {
            foreach(var c in w.SurveyFleet)
            {
                if(!c.Visible)continue;
                var type=c.Kind switch {OrbitalPart.Radio=>Kind.Communication,OrbitalPart.Mapper=>Kind.Mapping,
                    OrbitalPart.Scout=>Kind.Scout,OrbitalPart.Probe=>Kind.Probe,_=>Kind.Cleaner};
                bool away=type is Kind.Scout or Kind.Probe;
                bool attached=type==Kind.Scout && (c.Release==0 || t<c.Release);
                var relative=Vec(c.Position(t));
                if(type==Kind.Probe && w.Survey(OrbitalPart.Scout) is {} parent)
                {
                    var host=Vec(parent.Position(t));
                    var gap=relative.DistanceTo(host);
                    relative+=host.Normalized()*(OrbitalModels.ProbeSeat*.074f*(1-Mathf.SmoothStep(.08f,.32f,gap)));
                }
                float work=type==Kind.Cleaner?(c.InHold>0?1:Mathf.SmoothStep(.85f,1,(float)c.Progress(t))):0;
                int style=unchecked(w.Seed*31+c.Id.Builder.Town*43+(c.Parent?.Serial??c.Id.Serial)*73+
                    (int)(c.Order.Ordered/World.YearSeconds));
                contacts.Add(new("n"+(int)c.Kind+"x"+c.Id.Serial,type,c.Name,c.Home,relative,c.Status,
                    c.Powered,c.RetiredAt>0,away?c.Target:0,away?(float)c.Progress(t):0,attached||c.InHold>0,
                    work,style,c.Id.Builder.Code));
            }
        }
        for(int i=1;i<=3;i++)
        {
            var station=w.Station(i);
            if(!station.Visible)continue;
            float a=Mathf.Tau*(t%(23*World.DaySeconds))/(23*World.DaySeconds)+i*.55f;
            var orbit=new Vector3(Mathf.Cos(a),.31f*Mathf.Sin(a),.95074f*Mathf.Sin(a))*1.56f;
            contacts.Add(new("r"+i+"y"+station.LaunchYear,Kind.Relay,w.Bodies[i].Name+"中继",i,orbit,
                station.Active?"转送信号":"离线待修",station.Active,Variant:i,Origin:station.OwnerName));
        }
        if(w.Outpost is {} dock)
        {
            // A different orbit from the relay. The source and the station never share a ledger.
            float a=Mathf.Tau*(t%(37*World.DaySeconds))/(37*World.DaySeconds)+.92f;
            var p=new Vector3(Mathf.Cos(a),.42f*Mathf.Sin(a),-.90752f*Mathf.Sin(a))*1.86f;
            contacts.Add(new(Dock,Kind.Outpost,w.Regions(dock.Source.Planet)[dock.Source.Region].Name+"一号站",dock.Source.Planet,p,
                dock.Abandoned?"已封存":dock.Level==0?"组装中":$"在岗 {dock.OnDuty} 人",
                dock.Power>0,dock.Abandoned,Variant:dock.Owner,Origin:dock.Source.Code));
        }
        if(!w.HasPassage)return;
        foreach(var f in w.Fleet)
        {
            if(!f.Airborne || f.From.System!=w.SystemNumber)continue;
            float phase=(float)f.PassageAt(t);
            if(f.Stage==FlightStage.Ascent)phase=0;
            if(f.Stage is FlightStage.Descent or FlightStage.Approach)phase=1;
            float a=(float)OrbitalMotion.Phase(t,f.Departed);
            var p=Vec(OrbitalMotion.Radial(a))*(f.Stage switch {
                FlightStage.Ascent=>1.025f+.29f*(float)f.Progress(t),FlightStage.Descent=>1.315f-.29f*(float)f.Progress(t),_=>1.315f});
            bool interstellar=f.To.System!=w.SystemNumber;
            if(interstellar && phase>=1)continue;
            contacts.Add(new("f"+f.Id,Kind.Ship,f.CallSign,f.From.Planet,p,f.Leg,true,false,
                interstellar?-1:f.To.Planet,phase, f.Parts>0,Variant:f.Id,Origin:f.From.Code));
        }
    }
}
