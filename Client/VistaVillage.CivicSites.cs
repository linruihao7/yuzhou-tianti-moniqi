using System;
using Godot;

public partial class VistaVillage
{
    private void CivicWalk(Vector2 a,Vector2 b,Color surface,float width,YardColors c)
    {
        if(a.DistanceSquaredTo(b)<.1f)return;
        DrawLine(a+Vector2.Down,b+Vector2.Down,c.Shade,width+1.5f);
        DrawLine(a,b,surface,width);
        DrawCircle(a,width*.5f,surface);
        DrawCircle(b,width*.5f,surface);
        var side=(a-b).Normalized().Orthogonal()*(width*.5f-.7f);
        DrawLine(a+side,b+side,surface.Lightened(.18f),1);
    }

    private void CivicLamp(float x,float y,YardColors c)
    {
        bool night=_light<.58f;
        var amber=night?Tone(0xffda83):Dye(0xedca87);
        Oval(x+1,y,3,1.5f,c.Shade);
        R(x-1,y-11,2,11,c.Ink);
        R(x-2,y-14,4,5,c.Ink);R(x-1,y-13,2,3,amber);
        R(x-3,y-15,6,2,c.Roof);
        if(!night)return;
        Oval(x,y-11,7,6,Tone(0xffdf88,.16f));
        Oval(x,y,8,3,Tone(0xffc661,.23f));
    }

    // Loose drifts of leaves, rather than a border around the parcel. The same
    // patches change colour with the valley in autumn and in winter.
    private void CivicGrove(float x,float y,int seed,YardColors c,bool flowers=false,bool tall=false)
    {
        int h=Hash(seed);
        int season=Season;
        bool fall=season==2 && (h&3)!=0;
        bool frost=season==3;
        var leaf=Dye(fall?0xc7723au:frost?0x558571u:0x5b983du);
        var tip=Dye(fall?0xffbd57u:frost?0xc1dfdau:0x9fcb56u);
        int height=tall?10+h%4:2;
        Oval(x+3,y+1,8,3,c.Shade);
        if(tall)
        {
            R(x-2,y-height,4,height,Dye(0x624738));
            R(x-1,y-height,1,height,Dye(0xbc8355));
            L(x-1,y-height+6,x-5,y-height,Dye(0x624738),1.5f);
        }
        for(int j=0;j<3;j++)
        {
            float u=x+(j-1)*4,v=y-height-(j==1?(tall?5:2):0)+(h>>j)%2;
            float r=(tall?5:3)+(h>>(j+4))%2;
            Oval(u,v,r,r,leaf.Darkened(.37f));
            Oval(u-1,v-1,r-1,r-1,leaf);
            R(u-r*.5f,v-r+1,3,1.5f,tip);
            if(flowers)R(u+(h>>5)%3-1,v-2,2,2,j==1?c.White:Dye(0xf8968a));
        }
    }

    private void SiteFrame(float x,float y,int half,float progress,int kind,YardColors c)
    {
        var beam=kind==4?Dye(0x465263):Dye(0x795335);
        var stripe=kind==4?Dye(0xe79841):Dye(0xd4aa65);
        float h=4+progress*(kind==6?26:19);
        R(x-half-2,y-8,half*2+4,10,c.Shade);
        R(x-half,y-6,half*2,6,Dye(0xb7a288));
        for(int j=0;j<4;j++)
        {
            float u=x-half+2*half*j/3f;
            R(u-1,y-h,2,h,beam);
            if(j<3 && progress>.27f)
                L(u+1,y-2,u+half*2/3f,y-h,stripe,1.5f);
        }
        R(x-half-1,y-h,2*half+2,2,beam);
        if(progress>.48f)
        {
            R(x-half-1,y-h+2,2*half+2,1,stripe);
            R(x-half,y-h*.48f,half*2,2,stripe);
        }
        if(progress>.74f)
        {
            Q(c.Roof,new(x-half-2,y-h),new(x-half+3,y-h-5),new(x+half,y-h-5),new(x+half+2,y-h));
            R(x-half-2,y-h,2*half+4,1.5f,c.Ink);
        }
    }

    private void CivicFoundations(Outpost f,YardColors c)
    {
        float p=f.State.Progress;
        var clay=Dye(0xb59366);
        var metal=Dye(0x58616a);
        switch(f.State.Kind)
        {
            case 3:
                CivicWalk(new(-39,15),new(18,15),clay,9,c);
                for(int s=-1;s<=1;s+=2)
                {
                    int x=39*s;
                    Q(c.Ink,new(x-13,4),new(x,-12),new(x+14,4));
                    Q(c.Roof,new(x-11,3),new(x,-10),new(x+11,3));
                    Q(c.Shade,new(x-5,4),new(x,-4),new(x+4,4));
                    L(x,-11,x,-18,c.Ink,1);
                }
                SiteFrame(0,-10,18,p,3,c);
                for(int j=0;j<5;j++)R(-54+j*5,21,4,5,Dye(0x92623f));
                break;
            case 4:
                SiteFrame(-25,-6,20,p,4,c);
                for(int x=7;x<54;x+=42)
                {
                    float h=4+p*38;
                    R(x-2,6-h,4,h,c.Ink);R(x-1,6-h,2,h,c.Mark);
                    R(x-5,4,10,4,metal);
                    if(p>.54f)R(5,4-h,47,4,c.Mark);
                }
                for(int j=0;j<3;j++)CargoBox(9+j*17,18,j==0?c.Mark:c.Roof,true,c);
                break;
            case 6:
                CivicWalk(new(0,-3),new(0,22),Dye(0xd3c8ad),9,c);
                SiteFrame(-4,-7,18,p,6,c);
                R(23,-7,20,16,c.Ink);R(24,-6,18,14,c.White);
                Q(c.Roof,new(20,-6),new(32,-16),new(46,-6));
                CareSign(33,0,1.1f,c.Mark);
                CivicGrove(-49,6,f.Seed,c,true,true);
                break;
        }
        for(int j=0;j<3;j++)R((f.State.Kind==3?-54:-45)+j*2,19-j*3,21,2,Dye(j==1?0x8d552eu:0xeabe76u));
    }

    private void CivicExtension(Outpost f,YardColors c)
    {
        int k=f.State.Kind;
        float x=k==4?-39:k==6?-33:-44,y=k==4?15:23;
        SiteFrame(x,y,k==4?13:10,f.State.Progress,k,c);
    }

    private void MusterYard(Outpost f,float t,YardColors c,Vector2 gate)
    {
        int age=f.Age,tier=f.State.Level;
        int seed=f.Seed;
        var path=Dye(0xba996b);
        var earth=Dye(age<4?0xba8854u:0x9c8f68u,.87f);
        var border=Dye(0xd9c499);
        CivicWalk(new(-46,13),new(-28,9),path,6,c);
        CivicWalk(new(0,26),new(0,-14),path,6,c);
        CivicWalk(new(0,-8),new(36,-11),path,5,c);
        CivicWalk(new(-39,-12),new(-26,12),path,5,c);
        // A handful of pines on the far side leave a gap on the access side.
        for(int j=0;j<4;j++)CivicFir(-58+13*j,-16-j%2*7,20+Hash(seed+j)%12,c);
        if(gate.Y>=-8)CivicFir(48,-15,26,c);
        Q(earth,new(-29,-4),new(26,-4),new(29,19),new(-30,19));
        L(-27,-2,-28,18,border,1);L(25,-2,27,18,border,1);
        for(int j=0;j<5;j++)
        {
            int x=j*10-21;
            R(x,0,3,1,border);R(x,16,3,1,border);
        }
        // Dormitories have independent entrances. A part of the outer yard remains
        // open to the route, including when a road approaches from behind the hall.
        YardHall(-37,-11,12,11+tier*2,age,c);
        Retrofit(f,-37,-27-tier*2,8);
        if(tier>=2)YardHall(33,-14,11,15,age,c,true);
        else CivicGrove(33,-12,seed+8,c);
        YardHall(0,-8,17,12+5*tier,age,c);
        float pole=-8-12-5*tier;
        R(-1,pole-28,2,28,c.Ink); R(-1,pole-28,1,27,c.White);
        float wave=_quiet ? 0 : MathF.Sin(t*3)*2;
        Q(Dye(0xc74235),new(1,pole-27),new(10,pole-28),new(20,pole-27+wave),
            new(17,pole-22+wave),new(20,pole-17+wave),new(10,pole-18),new(1,pole-17));
        Q(c.White,new(4,pole-22),new(8,pole-26),new(12,pole-22),new(8,pole-19));
        R(-2,pole-29,4,3,c.Mark);
        R(-6,pole-3,12,9,c.Ink); R(-5,pole-2,10,7,c.Roof);
        for(int j=0;j<2;j++)
            Q(c.Mark,new(-4,pole+j*2),new(0,pole+j*2+1),new(4,pole+j*2),
                new(4,pole+j*2+1),new(0,pole+j*2+2),new(-4,pole+j*2+1));

        if(tier>=2)
        {
            YardHall(-46,9,12,13,age,c,true);
            if(age>=4 && !f.State.Working) YardVan(-43,18,age,c,f.Relief);
        }
        if(tier>=3)
        {
            YardHall(39,7,10,12,age,c);
            CivicLamp(34,12,c);
        }
        else CivicGrove(41,5,seed+12,c);
        CivicFir(-60,16,17,c);
        if(f.Relief)
        {
            // Keep the six files clear. Incoming supplies go to the side bay.
            CargoBox(41,19,c.White,age<4,c);
            CareSign(41,14,1.1f,Dye(0x238472));
        }
        bool sideGate=gate.Y<16||gate.X>=41;
        float opening=sideGate?48:gate.X;
        // Two low, staggered wall segments leave the gate centred on the driveway.
        for(int j=0;j<13;j++)
        {
            float x=-55+j*9;
            if(MathF.Abs(x-opening)<13)continue;
            float y=28+MathF.Sin(j*.5f)*2;
            R(x-4,y-2,9,6,c.Shade);
            R(x-4,y-4,9,6,c.Roof.Darkened(.3f));
            R(x-4,y-5,9,2,c.Stone);
            if(j%2==0)R(x-5,y-7,3,9,c.Ink);
        }
        if(sideGate)
        {
            CivicLamp(48,19,c);CivicLamp(52,34,c);
        }
        else
        {
            CivicLamp(opening-11,32,c);CivicLamp(opening+11,32,c);
        }
        CivicGrove(-48,32,seed+4,c);
    }

    private void CivicFir(float x,float y,float h,YardColors c)
    {
        var deep=Dye(0x20463d);var pine=Dye(0x39745a);
        Oval(x+3,y,7,2,c.Shade);
        R(x-1,y-9,2,9,Dye(0x674633));
        for(int j=0;j<3;j++)
        {
            float w=8-j*1.8f,a=y-j*h*.22f-4,b=y-j*h*.22f-h*.54f;
            Q(deep,new(x-w,a),new(x,b),new(x+w,a),new(x,a+2));
            Q(pine,new(x-w+1,a),new(x,b+1),new(x+2,a-1));
            L(x-w+2,a-1,x,b+1,Dye(0x77a756),1);
        }
    }

    private void FreightYard(Outpost f,float t,YardColors c,Vector2 gate)
    {
        int tier=f.State.Level,age=f.Age;
        bool old=age<4;
        var asphalt=Dye(0x6c7074);
        var saffron=Dye(0xf5b950);
        var steel=Dye(0x484e5a);
        var roof=c.Roof;
        // The warehouse apron stops at the building. A separate pair of tracks
        // carries the gantry and a turning lane continues to the actual road.
        CivicWalk(new(-55,26),new(42,26),asphalt,13,c);
        // Separated pedestrian loading stands at the two ends of the fork lane.
        for(int x=-51;x<=38;x+=89)
        {
            CivicWalk(new(x,12),new(x,27),asphalt,10,c);
            float curb=x<0?-43:31;
            for(int i=0;i<5;i++)L(curb,14+4*i,curb,16+4*i,saffron,1.5f);
        }
        CivicWalk(new(-28,26),new(-28,-15),asphalt,12,c);
        CivicWalk(new(28,-15),new(28,26),asphalt,11,c);
        for(int j=0;j<5;j++)
        {
            float x=-56+j*20;
            if(j!=1)R(x,30,11,1,Dye(0xebe5c7));
        }
        for(int j=0;j<2;j++)
        {
            float y=j*12-6;
            R(-57,y,53,9,c.Shade);
            R(-58,y-1,53,8,Dye(0x8b8374));
            for(int i=0;i<5;i++)R(-57+i*10,y,1,6,Dye(0x6f655e));
        }
        for(int j=0;j<2;j++)
        {
            float x=3+j*45;
            R(x-3,-17,6,35,c.Shade);
            R(x-2,-18,4,34,steel);
            R(x-1,-18,1.5f,34,c.Stone);
            R(x-3,16,6,2,saffron);
        }
        for(int j=0;j<8;j++)
        {
            if(j==4)continue;
            float x=-52+j*13;
            L(x,16,x+3,13,saffron,1.5f);
        }
        CivicGrove(-55,-19,f.Seed,c,false,true);
        if(gate.Y>=-8)CivicGrove(54,-19,f.Seed+1,c);
        // Separated bays, staggered roof lines and a covered unloading canopy.
        YardHall(-29,-13,18,12+tier*4,age,c,true);
        Retrofit(f,-29,-30-tier*4,11);
        if(tier>1)YardHall(-3,-18,9,12+tier*4,age,c);
        R(-47,-23,37,5,c.Ink);R(-46,-22,35,3,roof);
        for(int j=0;j<6;j++)R(-45+j*6,-22,3,2,j%2==0?saffron:c.White);
        for(int j=0;j<2;j++)R(-45+j*33,-19,2,7,c.Ink);
        R(-33,-33,8,2,c.Mark);
        if(tier>=3)
        {
            R(-47,-42,14,6,c.Ink);R(-46,-41,12,4,c.Window);
            R(-40,-41,1,4,c.Ink);R(-48,-43,16,2,roof);
        }
        // Clear the two western stacks before raising the extension frame.
        for(int col=f.State.Working?2:0;col<3;col++)
        {
            int stacks=1+(col==1?tier-1:col==2?0:tier/2);
            for(int i=0;i<stacks;i++)
            {
                var body=(i+col)%3==0 ? roof : (i+col)%3==1 ? Dye(0xb84836) : Dye(0xdca347);
                CargoBox(-49+col*17,10-9*i,body,old,c);
            }
        }
        if(tier>1)CargoBox(38,6,Dye(0x3f867a),old,c);
        if(tier>2)CargoBox(16,6,Dye(0xb66b41),old,c);
        // Side transfer crane. The trolley dwells at either end to lower the load.
        float beam=-25-tier*7,travel=MathF.Cos(t*.99f);
        var girder=old?Dye(0x9b643a):f.Theme==2?Dye(0xf2b540):Dye(0xe7632f);
        for(int s=0;s<2;s++)
        {
            int x=3+s*45;
            R(x-3,beam,6,9-beam,c.Ink); R(x-2,beam,4,7-beam,girder);
            L(x,beam+12,x+(s==0?12:-12),beam,c.Ink,4);
            L(x,beam+12,x+(s==0?12:-12),beam,girder,2);
            R(x-6,7,12,4,c.Ink); R(x-5,7,10,2,c.Window);
        }
        R(-3,beam-6,61,8,c.Ink); R(-2,beam-5,59,6,girder);
        for(int i=0;i<7;i++) L(i*8,beam,i*8+5,beam-5,c.Shade,2);
        if(tier>1)
        {
            R(43,beam-15,13,10,c.Ink); R(44,beam-14,11,8,c.Stone);
            R(44,beam-13,7,4,c.Window); R(47,beam-13,1,4,c.Ink);
            R(42,beam-16,15,2,c.Roof);
        }
        float trolley=27+11*Math.Clamp(travel*1.6f,-1,1);
        float restHeight=(travel>0?tier>1:tier>2)?-3:6;
        float load=beam+20+Math.Max(0,MathF.Abs(travel)-.65f)*(restHeight-beam-20)/.35f;
        Oval(trolley+1,8,9,2,c.Shade);
        R(trolley-6,beam-2,12,7,c.Ink); R(trolley-5,beam-1,10,4,c.Roof);
        L(trolley-4,beam+4,trolley-5,load-9,c.Ink,1.5f);
        L(trolley+4,beam+4,trolley+5,load-9,c.Ink,1.5f);
        CargoBox(trolley,load,f.Relief?c.White:Dye(0xe56636),old,c);

        // The forks lower at the stacking bay, rise just off the ground during
        // travel and deposit their crate at the other end.
        float arc=t*.91f;
        float lift=Math.Clamp((1-MathF.Abs(MathF.Cos(arc)))*24,0,4);
        float truck=ForkTruck(t);
        Oval(truck+3,31,15,3,c.Shade);
        R(truck-10,22,18,7,c.Ink);
        R(truck-9,23,16,5,saffron);
        R(truck-7,15,13,8,c.Ink);
        R(truck-5,16,9,6,c.Window);
        R(truck-8,14,15,2,saffron);
        R(truck+7,11,2,18,steel);R(truck+9,16,1,13,c.Ink);
        R(truck+8,29-lift,16,1.5f,c.Ink);
        if(MathF.Sin(arc)>0)CargoBox(truck+17,29-lift,f.Relief?c.White:roof,old,c);
        for(int j=-1;j<=1;j+=2)
        {
            DrawCircle(new(truck+5*j,30),3,c.Ink);
            DrawCircle(new(truck+5*j,30),1.5f,c.Stone);
        }
        CivicLamp(-60,21,c);
        if(gate.X<36)CivicLamp(50,32,c);
        CivicGrove(-56,33,f.Seed+2,c);
    }

    private void CareYard(Outpost f,float t,YardColors c,Vector2 gate)
    {
        int age=f.Age,tier=f.State.Level;
        var stone=Dye(0xd1bc91);
        var rim=Dye(0xf1ead0);
        var green=Dye(0x238472);
        var glass=_light<.52f?Tone(0xffce82):Dye(0x76c6cc);
        var asphalt=Dye(0x8f8e82);
        // A narrow pedestrian path runs through the garden separately from
        // the ambulance bay. The courtyard retains the valley's own grass.
        CivicWalk(new(-54,21),new(-36,9),stone,5,c);
        CivicWalk(new(-36,9),new(-1,9),stone,5,c);
        CivicWalk(new(-36,9),new(-36,-7),stone,5,c);
        CivicWalk(new(-1,22),new(-1,-7),rim,10,c);
        CivicWalk(new(0,22),new(43,22),asphalt,13,c);
        CivicWalk(new(30,22),new(30,-12),stone,5,c);
        for(int j=0;j<5;j++)R(-5,4+3*j,8,1,Dye(0xaf9c83));
        for(int j=0;j<3;j++)R(10+13*j,27,8,1,rim);
        // On the access side leave a gap along the sweep of the inbound road.
        CivicGrove(-48,-18,f.Seed+7,c,true,true);
        CivicGrove(-26,-22,f.Seed+5,c,true,true);
        if(gate.Y>=-8)CivicGrove(39,-20,f.Seed+3,c,false,true);
        if(tier>=2)
        {
            // Glass garden gallery between the main house and detached ward.
            R(-35,-17,24,10,c.Ink);R(-34,-16,22,8,glass);
            for(int j=0;j<5;j++)R(-34+5*j,-16,1,9,rim);
            R(-35,-18,24,2,c.Roof);
            YardHall(-36,-6,13,10+tier*3,age,c);
            R(-48,-21,23,2,green);
        }
        if(tier>=3)
        {
            YardHall(31,-10,12,19,age,c);
            R(20,-19,23,5,green);R(21,-18,21,2,glass);
            R(18,-10,26,2,c.Ink);
            R(19,-10,24,1,green);
        }
        else
        {
            // First aid pavilion before the second ward is built.
            R(22,-10,19,10,rim);
            Q(c.Roof,new(19,-10),new(30,-20),new(44,-10));
            CareSign(31,-5,1.1f,c.Mark);
        }
        int height=13+tier*6;
        YardHall(-1,-5,17,height,age,c);
        Retrofit(f,-10,-10-height,6);
        float top=-height-5;
        R(-10,top-15,18,18,c.Ink);R(-9,top-14,16,16,c.White);
        CareSign(-1,top-6,2.1f,c.Mark);
        R(-14,-16,26,4,c.Ink);R(-14,-16,26,2,c.Roof);
        R(-11,-12,2,7,rim);R(7,-12,2,7,rim);
        R(-12,-6,22,2,c.Roof); R(-14,-4,26,2,c.White);
        // Herb beds, a bench and blossom trees vary with the seasons.
        for(int j=0;j<2;j++)
        {
            float x=-43+j*14;
            R(x,17,12,12,c.Shade);
            R(x-1,16,12,11,Dye(0x936948));
            for(int i=0;i<3;i++)
            {
                R(x,17+i*3,10,2,Dye(0x469258));
                R(x+1+((i+j)%2)*5,16+i*3,2,2,i%2==0?rim:Dye(0xe69888));
            }
        }
        R(-28,5,12,2,Dye(0x865333));R(-28,3,12,2,Dye(0xd9a064));
        R(-27,7,2,2,c.Ink); R(-19,7,2,2,c.Ink);
        CivicGrove(-55,9,f.Seed+1,c,true,true);
        CivicGrove(-51,27,f.Seed+3,c,true);
        CivicGrove(-16,29,f.Seed+9,c,true);
        CivicGrove(17,5,f.Seed+10,c,true);
        CivicLamp(-11,15,c);
        CivicLamp(40,11,c);
        // Keep the treatment bay clear while the service vehicle is out.
        float xVan=23;
        if(f.HasCarrier)
        {
            R(xVan-10,19,20,1.4f,c.White);R(xVan-10,27,20,1.4f,c.White);
            CareSign(xVan,23,.95f,c.Mark);
        }
        else if(age>=4)YardVan(xVan,25,age,c,true);
        else
        {
            R(xVan-8,19,16,6,c.Ink);R(xVan-7,19,14,4,c.White);
            Oval(xVan-5,25,2,2,c.Ink);Oval(xVan+5,25,2,2,c.Ink);
            CareSign(xVan,21,.8f,c.Mark);
        }
        if(f.Relief)
        {
            CargoBox(12,6,rim,true,c);
            CareSign(12,1,.9f,c.Mark);
        }
    }
}
