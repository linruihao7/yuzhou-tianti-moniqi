using Cosmos.Core;
using Godot;
using System;

public partial class VistaVillage
{
    private Flight? OnPad(in Outpost site)
    {
        if(_earth?.Spaceport is not {} pad || pad.Base.Planet!=_planet || pad.Base.Region!=site.Region ||
           _earth.Place(site.Civ,site.Region)?.Id!=pad.Base.Town)return null;
        for(int i=0;i<_earth.Fleet.Count;i++)
        {
            var f=_earth.Fleet[i];
            if(f.From==pad.Base && f.Stage is FlightStage.Window or FlightStage.Ascent)return f;
        }
        return null;
    }
    internal Vector2 LaunchPoint(Flight f)
    {
        if(FieldAt(f.Leader,f.From.Region,8) is not {} field)return VistaLand.Site(f.From.Region);
        var aim=new Vector2(field.Plot.Gate.X<0?25:-25,0);
        if(f.Stage==FlightStage.Ascent)
        {
            float t=(float)f.Progress(_lastTick);
            aim.Y=-110*t*t;
        }
        return field.Plot.LocalPoint(aim);
    }
    internal Flight? PickFlight(Vector2 position)
    {
        if(_earth?.HasPassage!=true)return null;
        for(int i=TravelLedger.Fleet.Count-1;i>=0;i--)
        {
            var f=TravelLedger.Fleet[i];
            if(ArrivalPoint(f) is {} arrival &&
                (arrival.Vehicle.DistanceSquaredTo(position)<17*17 || arrival.Start.DistanceSquaredTo(position)<15*15))
                return f;
            if(f.From.System==_earth.SystemNumber && f.From.Planet==_planet && f.Stage is FlightStage.Building or FlightStage.Window or FlightStage.Ascent &&
                LaunchPoint(f).DistanceSquaredTo(position)<23*23)return f;
            if(f.To.System!=_earth.SystemNumber || f.To.Planet!=_planet || !f.Active)continue;
            if(f.Kind==FlightKind.Founding && f.Stage is FlightStage.Camp or FlightStage.Unloading &&
                (position-VistaLand.Site(f.To.Region)).Abs() is {X:<107,Y:<46})return f;
        }
        return null;
    }
    private void PaintLanding(Transform2D view,Rect2 bounds)
    {
        foreach(var f in TravelLedger.Fleet)
        {
            if(ArrivalPoint(f) is {} unload){PaintArrival(f,unload,view,bounds);continue;}
            if(f.To.System!=_earth!.SystemNumber || f.To.Planet!=_planet || !f.Active ||
                f.Stage is not (FlightStage.Camp or FlightStage.Unloading))continue;
            var centre=VistaLand.Site(f.To.Region);
            if(!bounds.HasPoint(view*centre))continue;
            DrawSetTransform(centre,0,Vector2.One);
            if(f.Kind!=FlightKind.Founding)continue;
            // The landing zone is inside the original surveyed buildable
            // ellipse. After registration this becomes the town's main square.
            float built=f.Stage==FlightStage.Camp?(float)f.Progress(_lastTick):1;
            float clock=_quiet?0:_time;
            var ink=Dye(0x192c42);var white=Dye(0xffecd0).Lightened(.1f);
            var edge=Dye(0x929fa6);var gold=Dye(0xd88947);var steel=Dye(0x4f6678);
            var lamp=Tone(0xffde7b);
            // Cleared gravel, tyre marks and lighting belong to this landing,
            // not to the planet before the crew arrives.
            for(int k=0;k<145;k++)
            {
                var angle=k*2.399963f;
                float d=Mathf.Sqrt((k+1)/145f);
                int code=Hash(k+1913);
                float sx=105*d*Mathf.Cos(angle),sy=42*d*Mathf.Sin(angle);
                float a=(1-.63f*d*d)*.83f;
                Oval(sx,sy,11+code%13,5+(code>>5)%6,Dye(k%3==0?0x807667u:0x918e81u,a));
                if(k%2==0)R(sx,sy,2+code%4,1,Dye(0x354150,.48f));
            }
            for(int k=0;k<12;k++)
            {
                float x=-89+k*16;
                for(int dy=-1;dy<=1;dy+=2)
                {
                    L(x,10+dy*7,x+15,10+dy*7,Dye(0x3d4951,.49f),1);
                    R(x+2,10+dy*7,2,1.2f,Dye(0xb9b69e));
                }
            }
            for(int k=0;k<55;k++)
            {
                int n=Hash(k+213);
                float x=n%195-97,y=(n>>9)%78-39;
                Oval(x,y,2+n%7,1+(n>>8)%5,Dye(0xc4b18d,.37f));
                if(k%4==0)L(x,y,x+8,y-2,Dye(0xd8cbb1,.4f),1.3f);
            }
            for(int i=0;i<3;i++)
            {
                float x=-60+i*61;
                L(x,11,x,-19,Dye(0x685440,.71f),9);L(x,9,x,-21,Dye(0xd8b67c),5);
            }
            L(-85,9,90,9,Dye(0x614d41,.7f),12);L(-85,9,90,9,Dye(0xd8b67c),7);
            for(int lane=0;lane<2;lane++)
                for(int i=0;i<18;i++)R(-80+9*i,lane==0?4:13,3,1.6f,Dye(0xffe4b9));
            for(int i=0;i<4;i++)
            {
                float x=-80+i*53;
                L(x,1,x,-7,ink,1.6f);R(x-2,-9,4,2,lamp);
                if(_light<.8f)Oval(x,4,14,7,Tone(0xffca7a,.16f*(1-_light)));
            }
            // Pressure hull and folded landing struts.
            Oval(-58,-11,32,9,Dye(0x142334,.52f));
            for(int i=-1;i<=1;i+=2)
            {
                float x=-61+i*18;
                L(-61+i*9,-21,x,-11,ink,4);L(-61+i*9,-21,x,-11,edge,2);
                R(x-5,-12,10,3,ink);R(x-3,-13,6,2,gold);
            }
            Oval(-61,-24,17,16,ink);Oval(-61,-26,15,14,white);
            R(-76,-26,30,10,steel);R(-76,-24,30,3,gold);
            R(-74,-33,26,6,ink);R(-72,-32,7,3,Tone(0x8edcef));R(-61,-32,8,3,Tone(0x8edcef));
            R(-72,-39,6,2,white);R(-68,-43,2,4,edge);
            R(-69,-44,4,2,Tone(0xf58f47));
            if(_light<.7f)Oval(-61,-30,16,9,Tone(0x76d9fd,.13f));
            R(-65,-23,8,8,ink);L(-61,-15,-54,-6,edge,6);
            for(int i=0;i<4;i++)R(-64+2*i,-14+2*i,6,1,steel);
            for(int j=0;j<3;j++)
            {
                float x=-25+38*j;float y=-13+(j%2)*5;
                float completion=Math.Clamp(built*2-j*.42f,0,1);
                Oval(x,y+2,23,6,Dye(0x21313b,.43f));
                R(x-16,y-5,32,7,ink);R(x-15,y-4,30,4,steel);
                float h=5+12*completion;
                for(int k=0;k<5;k++)
                    L(x-14+7*k,y-3,x-14+7*k,y-h-3,edge,1.5f);
                R(x-16,y-h-4,32,3,white);
                if(completion<.45f)
                {
                    for(int i=0;i<4;i++)L(x-14+i*7,y-h-2,x-7+i*7,y-2,gold,1.2f);
                    continue;
                }
                if(j==2)
                {
                    Oval(x,y-h*.7f-2,17,h*.74f,steel);
                    Oval(x,y-h*.7f-3,16,h*.72f,Dye(0x70bfae));
                    for(int i=0;i<5;i++)
                    {
                        float a=x-11+i*5.4f;
                        R(a-1,y-10+i%2,3,5,Dye(0x629a54));R(a,y-9,3,2,Dye(0xaddf6d));
                        L(a,y-5,a-3,y-h-3,white,1.2f);
                    }
                }
                else
                {
                    R(x-16,y-h-1,32,h-2,edge);R(x-15,y-h,30,h-3,white);
                    R(x-16,y-8,32,3,j==0?gold:Tone(0x3c99ac));
                    R(x-12,y-h+2,24,5,ink);
                    for(int k=0;k<4;k++)R(x-11+6*k,y-h+3,4,3,lamp);
                    R(x-3,y-9,7,9,steel);R(x-2,y-8,5,6,ink);
                    R(x-13,y-h-6,10,3,edge);
                }
            }
            // The mast survives the construction phase and carries the
            // landing light that the orbital view uses to return here.
            L(78,0,84,-48,ink,3);L(90,0,84,-48,ink,3);
            for(int j=0;j<6;j++)L(79+j*.8f,-6*j,87-j*.5f,-6*j-5,edge,1.7f);
            R(83,-54,2,25,white);Oval(84,-53,7,7,Tone(0xffba5c,.17f));R(82,-55,4,4,lamp);
            for(int j=0;j<4;j++)
            {
                float x=-82+38*j;
                Oval(x+13,34,17,4,Dye(0x182737,.43f));
                L(x+12,22,x+12,37,ink,2);
                Q(ink,new(x,20),new(x+27,20),new(x+24,33),new(x-4,33));
                Q(Dye(0x3b617c),new(x+1,21),new(x+25,21),new(x+23,31),new(x-2,31));
                for(int k=0;k<4;k++)L(x+5+k*6,21,x+2+k*6,31,Dye(0x91bbca),.8f);
                L(x,26,x+24,26,Dye(0x89a9bb),.8f);
            }
            for(int i=0;i<Math.Min(12,f.Parts);i++)
            {
                float x=63+i%4*7,y=31-i/4*6;
                R(x,y,7,6,ink);R(x+1,y,5,5,gold);R(x+2,y,2,5,white);
            }
            for(int i=0;i<Math.Clamp(f.OnBoard/16,1,10);i++)
            {
                float u=(clock*.12f+i*.119f)%1;
                float x=-67+140*(i%2==0?u:1-u);
                RescueWalker(centre+new Vector2(x,8+i%3*3),u*67,i);
            }
        }
    }
}
