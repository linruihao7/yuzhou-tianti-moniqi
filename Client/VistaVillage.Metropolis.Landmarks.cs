using System;
using Godot;

public partial class VistaVillage
{
    // Main lots are landmarks, separate from the smaller buildings on ordinary lots.
    // A family's characteristic profile is present from the first construction stage.
    private void MetroFoundry(int tier,int family,Color crest)
    {
        if (family==0)
        {
            MetroMill(true,crest,tier,family);
            return;
        }
        var iron=_metro.Ink;
        var copper=_metro.Rim;
        var brass=_metro.Sign;
        float h=34+15*tier;
        if (family==1)
        {
            // Shaft furnace. New pipe loops, galleries and side stacks appear in sequence.
            var steel=_metro.Wall;
            var glow=MetroLamp(0xf98535,0xff8f3b);
            if (tier>=2) MetroStack(-22,h-5);
            if (tier==3) MetroStack(23,h+8);
            for(int k=0;k<tier;k++)
            {
                float x=(k%2==0?1:-1)*(17+k*4);
                float y=12-h+k*9;
                L(0,y,x,y,iron,7); L(x,y,x,-4,iron,7);
                L(0,y-1,x,y-1,copper,3); L(x-1,y,x-1,-5,copper,3);
                R(x-4,y+4,8,3,steel); R(x-4,y+5,8,1,brass);
                R(x-4,-9,8,4,iron); R(x-4,-9,8,1,brass);
            }
            Q(iron,new(-12,0),new(-15,-h*.51f),new(-7,-h*.86f),new(-6,-h),
                new(6,-h),new(7,-h*.86f),new(15,-h*.51f),new(12,0));
            Q(steel,new(-8,-5),new(-12,-h*.51f),new(-4,-h*.89f),new(4,-h*.89f),
                new(12,-h*.51f),new(7,-5));
            R(-4,-h,7,h-7,_metro.Shade);
            R(-4,-h,3,h-9,glow);
            for(int i=0;i<=tier;i++)
            {
                float y=-h*(.32f+.52f*i/tier);
                float w=i==tier?11:16;
                R(-w,y,2*w,5,iron);
                R(-w,y,2*w,1.5f,brass);
                for(int j=-2;j<=2;j++) R(j*4-1,y+2,2,2,glow);
            }
            for(int i=-1;i<=1;i+=2)
            {
                L(i*14,-2,i*9,7-h,iron,3.5f);
                L(i*14-1,-2,i*9-1,7-h,Dye(0xbdc0af),1);
            }
            R(-9,-h-3,18,5,iron); R(-9,-h-3,18,2,copper);
            Q(iron,new(-6,-h-3),new(0,-h-10),new(6,-h-3));
            R(-17,-13,34,14,iron); R(-16,-13,32,3,steel);
            R(-7,-10,14,10,copper); R(-5,-8,10,8,glow); R(-2,-6,5,6,brass);
            for(int k=0;k<tier*2;k++)
            {
                float f=(_time*.6f+k*.21f)%1;
                R(MathF.Sin(k*10+f*4)*6,-6-13*f,1.5f,2,Tone(0xffe69a,1-f));
            }
            if(_light<.65f) Oval(0,-6,21,12,Tone(0xff7631,.2f));
            return;
        }

        // A clock tower stays visible as the workshop grows out on both sides.
        if(tier>1) MetroStack(-16,h-14);
        if(tier==3) MetroStack(22,h-23);
        int bays=1+tier;
        int width=bays*7;
        var brick=_metro.Wall;
        var eaves=_metro.Roof;
        float body=13+tier*6;
        MetroReturn(width,body,8,true);
        R(-width,-body,width*2,body+1,iron); R(-width+1,-body+1,width*2-2,body-2,brick);
        Q(iron,new(-width-3,-body),new(6-width,-body-9),new(width-5,-body-9),new(width+3,-body));
        Q(eaves,new(-width,-body-1),new(6-width,-body-8),new(width-6,-body-8),new(width,-body-1));
        R(-width-2,-body,width*2+4,2,copper);
        for(int i=0;i<2*bays;i++)
        {
            float x=4-width+i*7;
            R(x-2,-body+6,4,body-8,iron); R(x-1,-body+7,2,body-11,brass);
            R(x-3,-body+4,6,2,copper);
            R(x-2,-body*.4f,4,2,iron);
        }
        R(-10,-h+7,20,h-6,iron); R(-8,-h+7,16,h-8,brick);
        R(-7,-h+9,2,h-9,copper); R(5,-h+9,2,h-9,copper);
        Q(iron,new(-13,10-h),new(0,-h-10),new(13,10-h));
        Q(eaves,new(-10,8-h),new(0,-h-8),new(5,8-h));
        R(-1,-h-13,2,8,iron); R(-1,-h-13,3,3,brass);
        R(-12,8-h,24,3,copper);
        DrawCircle(new(0,20-h),8.6f,iron); DrawCircle(new(0,20-h),7,brass);
        float a=_time*.12f;
        L(0,20-h,MathF.Cos(a)*5,20-h+MathF.Sin(a)*5,iron,1.5f);
        L(0,20-h,MathF.Cos(a/12)*3.5f,20-h+MathF.Sin(a/12)*3.5f,iron,2);
        for(float y=31-h;y<-14;y+=8)
        {
            R(-4,y,8,6,iron);
            R(-3,y+1,2,4,brass);R(1,y+1,2,4,brass);
        }
        R(-5,-12,10,13,iron); R(-8,-14,16,4,crest);R(-2,-8,3,8,brass);
    }

    private void MetroCivicCenter(int tier,int family,int seed,Color crest)
    {
        var white=_metro.Rim;
        var shadow=_metro.Ink;
        var amber=_metro.Sign;
        var glass=_metro.Glass;
        float h=32+tier*19;
        if(family==0)
        {
            if (tier>=2) MetroBlock(-14,22,h*.73f,seed+1,true);
            MetroBlock(tier>1?5:0,24+2*tier,h,seed,true);
            float x=tier>1 ? 5:0;
            for(int i=0;i<tier;i++)
            {
                R(x-6+i*5,-h-16+i*2,1.8f,12-i*2,shadow);
                R(x-6+i*5,-h-17+i*2,2,3,Tone(0xff7743));
            }
            R(x-10,-h,3,h-5,white); R(x+3,-h,3,h-5,white);
            if (tier==3) MetroBlock(21,19,41,seed+5,false);
        }
        else if(family==1)
        {
            // Recessed stone terraces with warm cornices and a stepped lantern.
            R(-4,-h-12,8,20,shadow); R(-2,-h-11,3,10,amber);
            R(-1,-h-19,2,11,shadow); R(-1,-h-20,2,3,amber);
            for(int i=0;i<=tier;i++)
            {
                float top=h-i*17, w=17+12*i;
                MetroBlock(0,w,top,seed+i,false);
                R(-w*.5f-1,-top,w+2,3,amber);
                R(-w*.5f+1,-top+3,3,14,white);
                R(w*.5f-5,-top+3,3,14,Dye(0xb07552));
                if (i>0)
                {
                    MetroPlanter(-w*.5f,-top-2,9,seed+i);
                    MetroPlanter(w*.5f-4,-top-3,9,seed+i+4);
                }
            }
            R(-4,-h+2,8,h-7,shadow); R(-2,-h+3,1.5f,h-8,amber); R(1,-h+3,2,h-8,amber);
        }
        else
        {
            float x=11+tier*2;
            MetroBlock(-x,14+tier*2,h,seed,true);
            MetroBlock(x,14+tier*2,h-7,seed+2,true);
            for(int k=0;k<tier;k++)
            {
                float y=-h+13+19*k;
                R(-x-4,y,2*x+8,10,shadow); R(-x-4,y,2*x+8,2,white);
                R(-x-3,y+3,2*x+6,4,glass);
                for(int j=-2;j<=2;j++) R(j*5,y+2,1.4f,6,shadow);
                R(-x,y+8,x*2,1.5f,amber);
            }
            for(int i=-1;i<=1;i+=2)
            {
                float y=-h+(i==1 ? 7:0);
                R(x*i-5,y,2,-y,_metro.Sign);
                R(x*i+4,y+3,2,-y-3,_metro.Glass);
                L(x*i-7,y-3,x*i+7,y-15,_metro.Sign,2);
                R(x*i+6,y-16,2,13,_metro.Glass);
            }
            if (tier==3)
            {
                L(6-x,-h-15,x+6,-h-8,white,4);
                L(6-x,-h-14,x+6,-h-7,glass,2);
            }
        }
        if(tier>=2) MetroBlock(-3,29+6*tier,12+2*tier,seed+6,false);
        R(-11,-11,20,11,shadow); R(-10,-9,17,9,glass);
        R(-14,-11,26,3,crest);
        for(int x=-10;x<=8;x+=6) R(x,-8,2,9,white);
        R(-13,0,24,2,shadow);
    }

    private void MetroHelix(float x,float h,float radius,int turns,bool landmark)
    {
        var dark=_metro.Ink;
        var glass=_metro.Wall;
        var white=_metro.Rim;
        var light=_metro.Sign;
        float half=radius*(landmark?.74f:.64f);
        Q(dark,new(x-half,-3),new(x-half+3,-h),new(x+half-3,-h),new(x+half,-3));
        R(x-half+4,-h+2,half*2-8,h-5,glass);
        R(x+1,-h+3,2,h-4,light);
        if(landmark)
        {
            L(x-half+4,-h+3,x-half+2,-4,white,2);
            L(x+half-4,-h+3,x+half-2,-4,white,2);
            for(float y=-h+8;y<-9;y+=9) R(x-half+5,y,half-6,3,_metro.Glass);
        }
        for(int i=0;i<turns;i++)
        {
            float y=-h+6+i*(h-10)/turns;
            float offset=i%2==0 ? -2 : 2;
            float w=radius*(.72f+.28f*i/turns);
            L(x-w+offset,y+1,x+w+offset,y-6,dark,8);
            L(x-w+offset,y,x+w+offset,y-7,white,4);
            L(x-w+offset,y-2,x+w+offset,y-9,_metro.Roof,3);
            for(int k=-2;k<=2;k++)
            {
                float u=x+offset+k*w*.4f,v=y-6-k*1.4f;
                R(u-2,v-3,4,5,_metro.Shade);
                R(u-2,v-4,4,3,k%2==0?_metro.Leaf:_metro.Glass);
                if(k%2!=0) { R(u,v+2,1.6f,5+i%3,_metro.Leaf); R(u-1,v+4,3,2,_metro.Glass); }
                if (k==0 || k==1) R(u-1,v-5,2,2,_metro.Sign);
            }
            if(landmark)
            {
                L(x+w+offset-2,y-4,x+w-4,y+5,light,1.7f);
                L(x-w+offset+2,y+2,x-w+4,y+11,white,2);
            }
        }
        MetroTerrace(x,-4,radius,true);
    }

    private void MetroGardenCrown(int tier,int family)
    {
        float height=43+21*tier;
        var rib=_metro.Rim;
        var light=_metro.Sign;
        switch(family)
        {
            case 0:
                if(tier>=2) MetroSail(-14,12,height*.76f,-1,true);
                MetroSail(4,17,height,1,true);
                if(tier>=2)
                {
                    MetroWalk(-25,-height*.51f,24);
                    MetroTerrace(11,-height*.62f,17,true);
                }
                if(tier==3)
                {
                    MetroTerrace(9,-85,12,false);
                    MetroSail(21,9,49,1,false);
                }
                break;
            case 1:
                if(tier>=2) MetroGlassGarden(-19,12,2,0);
                if(tier==3) MetroGlassGarden(20,13,3,1);
                MetroHelix(0,height,18+tier,1+tier,true);
                if(tier>=2) MetroWalk(-23,-height*.32f,tier==2?27:47);
                break;
            case 2:
                float radius=16+4*tier;
                float y=-18-10*tier;
                for(int i=-1;i<=1;i+=2)
                {
                    if(tier>1)
                    {
                        L(i*(radius-5),y+5,i*(radius-7),y-1-radius,light,5);
                        L(i*(radius-5),y+5,i*(radius-7),y-1-radius,rib,2);
                    }
                    if(tier==3) MetroSail(i*25,8,89,i,false);
                }
                R(-radius,y,2*radius,-y,_metro.Shade);
                MetroDome(0,y,radius);
                for(int i=0;i<tier;i++)
                {
                    MetroTerrace(0,y+12*i,radius+3,i%2==0);
                    if(i>0)
                        for(int k=-3;k<=3;k++) R(k*5,y+i*12-9,2,4,light);
                }
                if(tier==3) { MetroDome(-19,-13,13); MetroDome(19,-13,13); }
                break;
        }
        MetroTerrace(-1,-9,15+tier*4,true);
        R(-8,-9,14,10,_metro.Ink); R(-5,-8,8,8,_metro.Sign);
    }

    private void MetroOrbitalPort(int tier,int family)
    {
        if (family==0 && tier==3) { MetroElevator(); return; }
        var dark=_metro.Ink;
        var blue=_metro.Wall;
        var white=_metro.Rim;
        var light=_metro.Glass;
        var secondary=_metro.Sign;
        float h=56+tier*26;
        float y=-h*.65f;
        if (family==1)
        {
            // Two fan-shaped solar wings, with more panels on a mature elevator.
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(15+tier*7);
                Q(dark,new(side*3,-h+6),new(x,-h*.56f),new(side*6,-21));
                Q(_metro.Roof,new(side*5,-h+13),new(x*.92f,-h*.56f),new(side*6,-30));
                L(side*3,-h+6,x,-h*.56f,white,2.5f);
                L(x,-h*.56f,side*6,-21,light,2.5f);
                for(int k=1;k<=tier*2+1;k++)
                {
                    float t=k/(2*tier+2f);
                    L(side*5,-h*(.61f-.33f*t),Mathf.Lerp(side*3,x,t),
                        Mathf.Lerp(-h+6,-h*.56f,t),secondary,1.3f);
                }
                if(tier>=2) L(x,-h*.56f,side*20,-8,white,2);
                if(tier==3)
                {
                    Q(_metro.Roof,new(x*.62f,-86),new(x,-106),new(x,-77));
                    L(x,-106,x,-77,light,2); L(x*.62f,-86,x,-106,white,2);
                }
            }
        }
        if(family==2)
        {
            float half=9+3*tier;
            for(int i=0;i<tier;i++)
            {
                float j=-h+20+25*i;
                R(-half,j,half*2,9,dark); R(-half,j+2,half*2,2,secondary);
                R(-half,j+6,half*2,1.4f,white);
                L(-half,j+9,half,j+18,white,1.5f); L(half,j+9,-half,j+18,white,1.5f);
            }
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*half;
                Q(dark,new(x-9,-7),new(x-6,-h+13),new(x,-h),new(x+6,-h+13),new(x+9,-7));
                R(x-3,-h+10,6,h-12,blue); R(x-1,-h+3,2,h-9,light);
                L(x+side*4,-h+12,x+side*7,-6,white,2);
                Oval(x,y,10,4,dark); Oval(x,y-2,9,2,secondary);
                if(tier>=2)
                {
                    Oval(x,-h+17,10,4,dark); Oval(x,-h+19,8,1.5f,secondary);
                    R(x-2,-h+11,4,7,white);
                }
                float car=-16-(h-31)*(.5f+side*.5f*MathF.Sin(_time*.51f));
                R(x-4,car-4,8,9,white); R(x-3,car-2,6,4,blue);
                R(x-3,car+2,6,1.7f,secondary);
            }
        }
        else
        {
            Q(dark,new(-14,-5),new(-6,-h+14),new(0,-h-5),new(6,-h+14),new(14,-5));
            R(-4,-h+8,8,h-12,blue); R(-1,-h+1,2,h-7,light);
            for(int side=-1;side<=1;side+=2)
                L(4*side,-h+13,11*side,-9,white,2);
            if (family==0)
            {
                float radius=16+tier*5;
                for(int side=-1;side<=1;side+=2)
                {
                    L(side*radius,y,0,-h+8,blue,2);
                    L(side*radius,y,0,-h+8,light,1);
                    L(side*radius,y,0,y+22,white,2);
                }
                Oval(0,y,radius+2,7,dark); Oval(0,y-2,radius,5,light);
                Oval(0,y-3,radius-4,3,blue); R(-4,y-7,8,7,white);
                for(int i=-3;i<=3;i++) R(i*5-1,y+3,2,2,secondary);
            }
            float car=-10-(h-22)*(.5f+.5f*MathF.Sin(_time*.56f));
            R(-4,car-5,8,10,light); R(-3,car-3,6,4,dark); R(-3,car-2,6,2,secondary);
            for(int i=0;i<tier;i++)
            {
                Oval(0,-17-i*12,14-i*2,4,dark);
                Oval(0,-17-i*12,12-i*2,2,white);
            }
        }
        float w=18+tier*5;
        Oval(0,-4,w,7,dark); Oval(0,-7,w-2,6,white); Oval(0,-8,w-5,4,blue);
        for(int i=-tier;i<=tier;i++) R(i*7-2,-5,4,3,secondary);
        R(-7,-10,14,10,dark); R(-4,-7,8,7,light);
        if(tier>1)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(w-6);
                R(x-3,-17,6,13,dark); R(x-2,-19,4,13,white);
                R(x-1,-22,2,11,secondary);
            }
        }
    }
}
