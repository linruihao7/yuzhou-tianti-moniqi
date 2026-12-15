namespace Cosmos.Core;

// Fixed-point energy shares. The second 15% panel overlaps the first by
// 5%. Mirrors take 10% each from the OTHER footprint, after any local
// shading of the donor. Rounding and conversion loss stay on that ledger.
public readonly record struct LakeLight(int Shadow,int Taken,int Reflected,int Loss)
{
    public static LakeLight Project(int incoming,int available,int panels,int mirrors)
    {
        int shadow=incoming*(panels>=2?25:panels==1?15:0)/100;
        int draw=Math.Min(available,available*Math.Clamp(mirrors,0,3)/10);
        int sent=draw*8/10;
        return new(shadow,draw,sent,draw-sent);
    }
}

public sealed partial class World
{
    private void RefreshLake(LakeProgram p)
    {
        long season=(Seconds-p.Start)%YearSeconds;
        p.Storm=SolarStorm||season>=75*DaySeconds&&season<95*DaySeconds;
        p.Facing=p.Face(Seconds);
        int mirrors=0,panels=0,coils=0;
        foreach(var a in p.Equipment)
        {
            a.Powered=p.Running&&a.Stage==LakeStage.Online&&a.ServiceDue>Seconds&&
                (a.Kind switch{
                    LakePart.Mirror=>p.Decision==1,
                    LakePart.Shade=>p.Decision==1&&p.Sunshade,
                    LakePart.Coil=>p.Shield,
                    _=>!p.Grid||a.Index!=2});
            if(!a.Powered)continue;
            if(a.Kind==LakePart.Mirror)mirrors++;
            else if(a.Kind==LakePart.Shade)panels++;
            else if(a.Kind==LakePart.Coil)coils++;
        }
        p.MirrorOn=mirrors>0;p.ShadeOn=panels>0;p.CoilOn=coils>0;
        int processing=0;
        foreach(var b in p.Sections)
        {
            b.Powered=p.Equipment[b.Asset-1].Powered;
            b.Output=b.Powered&&p.Ore>0?1:0;processing+=b.Output;
        }
        // A dedicated two-sided solar bus on the carrier and twelve
        // additional units from the six independent industrial branches.
        p.Generation=p.Running?18+p.Segments*2:0;
        p.Use=p.Running?2+mirrors*2+panels+coils*2+processing*2+(p.Building==null?0:1):0;
        var r=p.Region;var dry=p.Dry;
        double distance=Bodies[p.Body].Radius;
        r.Input=dry.Input=(int)Math.Round(100*EffectiveLuminosity*(Ember is {Dock.Built:>0,Stress:false} e?e.Light/1000d:1)*(1.55*1.55)/(distance*distance),MidpointRounding.AwayFromZero);
        r.Reflected=r.Diverted=r.Lost=dry.Reflected=dry.Diverted=dry.Lost=dry.Shadow=0;
        bool overBasin=(Seconds-p.Start+2*DaySeconds)%(16*DaySeconds)<4*DaySeconds;
        var optics=LakeLight.Project(r.Input,dry.Input,overBasin?panels:0,0);
        r.Shadow=optics.Shadow;
        if(p.Facing&&mirrors>0)
        {
            var donor=p.Aim==0?dry:r;var target=p.Aim==0?r:dry;
            var beam=LakeLight.Project(target.Input,donor.Input-donor.Shadow,0,mirrors);
            donor.Diverted=beam.Taken;donor.Lost=beam.Loss;target.Reflected=beam.Reflected;
        }
        r.Exposure=(p.Storm?100:12)*(4-coils)/4;
        dry.Exposure=p.Storm?100:12;
    }
    private void AccrueLake(LakeProgram p)
    {
        long dt=Seconds-p.Last;
        if(dt<=0)return;
        Add(p.Region,true);Add(p.Dry,false);
        foreach(var segment in p.Sections)segment.Work+=dt*segment.Output;
        p.Last=Seconds;

        void Add(LakeRegion region,bool local)
        {
            LakeMeter m=region.Meter;
            m.Seconds+=dt;m.Input+=dt*region.Input;m.Reflected+=dt*region.Reflected;
            m.Diverted+=dt*region.Diverted;m.Lost+=dt*region.Lost;
            m.Shadow+=dt*region.Shadow;m.Light+=dt*region.Light;
            m.Exposure+=dt*region.Exposure;m.Unshielded+=dt*(p.Storm?100:12);
            if(p.Storm)m.Storm+=dt;
            if(p.Drought)m.DryWeather+=dt;
            if(!local)return;
            if(p.Running&&p.Decision==1)m.Powered+=dt;
            if(p.CoilOn)m.Protected+=dt;
            m.Used+=dt*p.Use;m.Generated+=dt*p.Generation;m.Discarded+=dt*(p.Generation-p.Use);
        }
    }

    private void SettleLake(LakeProgram p)
    {
        int year=p.YearsElapsed+1;
        foreach(var segment in p.Sections)
        {
            int units=Math.Min(p.Ore,(int)(segment.Work/YearSeconds));
            segment.Work%=YearSeconds;
            p.Ore-=units;p.Spares+=units;segment.Production+=units;p.Production+=units;
        }
        var r=p.Region;
        if(p.Running&&p.SurfaceIndustry&&Haven!.Sites[3].Workers>0&&p.Ore>0)
        {p.Ore--;p.Spares++;p.SurfaceOutput++;}
        UpdateLakeClimate(p,r);UpdateLakeClimate(p,p.Dry);
        if(r.Lake&&r.OldPort)
        {
            r.OldPort=false;r.RoadBlocked=true;p.RoadDue=Seconds+45*DaySeconds;
            if(p.FirstLake==0)p.FirstLake=Seconds;
            LakeNote(p,"Lake","连续两季有积温和液水，湖面连成一片。低岸旧路淹没，转运船须在轨等待。");
        }
        else if(!r.Lake&&r.NewPort)
        {
            r.NewPort=false;r.RoadBlocked=true;p.RoadDue=Seconds+45*DaySeconds;
            if(p.Receded==0)p.Receded=Seconds;
            LakeNote(p,"Retreat","低温或水量不足已持续两年。新港离水，暂停运输，修复原港道路。");
        }
        WriteReading(r);WriteReading(p.Dry);

        void WriteReading(LakeRegion s)
        {
            bool home=s==p.Region;
            p.Books.Add(new(year,Seconds,s.Id,s.Meter,s.Heat,s.Ice,s.Water,s.IceLine,s.Atmosphere,
                s.Humidity,s.Cloud,s.Green,s.Shore,s.Habitable,s.Crops,s.Population,s.OldResidents,s.NewResidents,
                s.Lake,s.Farm,s.OldPort,s.NewPort,s.RoadBlocked,s.Harvest,home?p.Delivered:0,s.Melted,s.Frozen,
                s.Recovered,s.Escaped,s.Taken,p.Segments,p.Production,p.Decision,p.Maintenance,p.IceReserve,
                p.InTransit,p.Loss,p.GasReserve,s.Leaked,s.Native,s.Revision));
            s.Meter=new();
        }
    }

    private void UpdateLakeClimate(LakeProgram p,LakeRegion s)
    {
        var m=s.Meter;
        if(m.Seconds!=YearSeconds)throw new InvalidOperationException("湖岸年报的照射时段有缺口。");
        // The pump draws from a finite gas reservoir. Its duty interval
        // depends on the maintenance bus alone, never on radiation cover.
        if(s==p.Region)
        {
            int gas=Math.Min(p.GasReserve,(int)(m.Powered*3/YearSeconds));
            if(gas>0)
            {
                p.GasReserve-=gas;p.GasUsed+=gas;s.Atmosphere+=gas;
                p.Work.Add(new(Seconds,0,0,0,gas,"从勘定的地下气藏取气，补充薄大气"));
            }
            int leak=Math.Min(s.Atmosphere-s.InitialAir,1+(s.Atmosphere-s.InitialAir)/5);
            s.Leaked+=leak;s.Atmosphere-=leak;
        }
        // Heat is a game-scale accumulated index with a one-year half
        // life. Direct sunlight, beam and shade share the same integrator.
        int target=(int)((m.Light-100*YearSeconds)*11/YearSeconds)+s.InitialHeat+s.Atmosphere-s.InitialAir;
        s.Heat=Math.Clamp((s.Heat+Math.Clamp(target,0,100))/2,0,100);
        int melt=Math.Min(s.Ice,Math.Max(0,s.Heat-27)/2);
        int freeze=Math.Min(s.Water,Math.Max(0,45-s.Heat));
        s.Ice+=freeze-melt;s.Water+=melt-freeze;s.Melted+=melt;s.Frozen+=freeze;
        int take=Math.Min(s.Water,s.Farm&&s.Population>0?3:0);
        int recover=take*2/3;
        s.Water+=recover-take;s.Taken+=take;s.Recovered+=recover;
        int evaporation=Math.Min(s.Water,(s.Water==0?0:1+s.Heat/40)+(int)(m.DryWeather*15/YearSeconds));
        s.Escaped+=evaporation;s.Water-=evaporation;
        s.IceLine=s.Ice+s.Water==0?0:s.Ice*100/(s.Ice+s.Water);
        s.WetYears=s.Heat>=48&&s.Water>=32?s.WetYears+1:0;
        s.ColdYears=s.Heat<37||s.Water<18?s.ColdYears+1:0;
        if(s.WetYears>=2)s.Lake=true;
        if(s.ColdYears>=2||s.Water==0)s.Lake=false;
        s.Shore=s.Lake?Math.Min(s.Water,100):0;
        s.Humidity=Math.Clamp((s.Humidity+Math.Min(100,s.Water*2))/2,0,100);
        s.Cloud=Math.Clamp((s.Cloud+s.Humidity)/2,0,100);
        bool grows=s.WetYears>=2&&s.Humidity>=38&&s.Atmosphere>=s.InitialAir+2;
        s.Green=Math.Clamp(s.Green+(grows?18:-24),0,100);
        s.Habitable=Math.Clamp(Math.Min(s.Humidity,s.Heat)+s.Green/5,0,100);
        s.Farm=s.Lake&&s.Green>=18&&s.Heat>=42&&s.Water>=20;
        s.Crops=s.Farm?Math.Min(s.Green,Math.Min(s.Water,s.Heat)):0;
        s.Native=Math.Clamp(s.Native-(s.Lake?3:0)+(s.Heat<30?1:0),0,100);
        s.Revision++;
    }
}
