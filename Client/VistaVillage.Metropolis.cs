using System;
using Godot;

public partial class VistaVillage
{
    // The lot is a stable address, so a renovation can retain its old silhouette on
    // a neighbouring parcel. Animation here is always derived from the surface clock.
    private void MetroBuilding(Town t, int age, int lot, Vector2 pos, float size,
        int tier, int family, int variant)
    {
        Local(t,pos,size);
        _metro=MetroStyle(age,family);
        // The region selects the architectural tradition. The same parcel keeps its
        // blueprint at every tier, even after saving or rewinding the simulation.
        int seed = variant & 0x3fffffff;
        int form = ((seed>>3)%12 + family*5)%12;
        bool back = pos.Y < -20;
        var crest = _metro.Sign;
        float width = lot == -1 ? 32 : lot == -5 ? 10 : lot < 0 ? 20 : 16;
        Oval(width*.28f,1,width*1.24f,width*.31f,Dye(0x182f36,.37f));
        if (lot == -5)
        {
            MetroFountain(age,tier,family);
            return;
        }

        // Low oblique sunlight reaches the projecting roofs and flues.
        float depth = lot==-1 ? 20 : back ? 16 : 9;
        Q(Dye(0x182b40,.22f),new(-width,0),new(-width+depth,-depth*.53f),
            new(width+depth,-depth*.53f),new(width,3));

        switch (age)
        {
            case 4:
                if (lot==-1) MetroFoundry(tier,family,crest);
                else if (lot==-3) MetroTank(tier,family);
                else if (family!=0) MetroWorks(lot,tier,seed,form);
                else if (lot==-6) MetroMill(false,crest,tier,family);
                else MetroBrick(lot,seed,crest,tier,family,form);
                break;
            case 5:
                if(lot==-1) MetroCivicCenter(tier,family,seed,crest);
                else if(family==1 && (lot>=0 || lot==-4)) MetroTerracotta(lot,tier,form,seed,back);
                else if(family==2 && (lot>=0 || lot==-4)) MetroNeon(lot,tier,form,seed,back);
                else MetroDowntown(lot,seed,back,crest,tier,family,form);
                break;
            case 6:
                if(lot==-1) MetroGardenCrown(tier,family);
                else MetroGardens(lot,seed,back,tier,family,form);
                break;
            case 7:
                if (lot==-1) MetroOrbitalPort(tier,family);
                else if (lot==-6) MetroPad(tier,family);
                else if(lot==-3) MetroReactor(tier,family);
                else MetroSolarResidence(lot,tier,form,seed,back);
                break;
        }
        if(lot>=12) MetroShopfront(age,tier,form,crest);
    }

    private void MetroShopfront(int age,int tier,int form,Color crest)
    {
        float w=7+2*tier;
        var frame=_metro.Ink;
        var glass=_metro.Glass;
        var trim=_metro.Rim;
        R(-w,-10,w*2,11,frame);
        for(int i=0;i<tier+1;i++)
        {
            float dx=(w*2-2)/(tier+1);
            R(1-w+dx*i,-7,dx-1,6,glass);
        }
        if(age==4)
        {
            for(int k=0;k<6;k++)
            {
                float dx=(w+2)/3;
                R(-w-2+k*dx,-12,dx,6,k%2==0?crest:trim);
            }
        }
        else
        {
            R(-w-1,-13,2*w+2,6,_metro.Roof);
            if(age>=6) Oval(0,-12,w+3,2,glass);
            R(-w+1,-11,6+form%4,2,_metro.Sign); R(w-4,-11,3,2,trim);
        }
        if(tier<2) return;
        R(w-2,-21,2,11,frame); R(w-2,-21,9,2,frame);
        if(age>=6) DrawCircle(new(w+4,-17),3.7f,glass);
        else { R(w+1,-20,6,7,crest); R(w+2,-19,4,4,trim); }
        if(tier==3) { R(-w-3,-4,7,5,frame); R(-w-2,-5,5,3,Dye(0x8cc649)); }
    }

    private Color MetroLamp(uint day, uint night) =>
        Dye(day).Lerp(Tone(night),Math.Clamp((.75f-_light)*2f,0,1));

    private void MetroFountain(int age,int tier,int family)
    {
        var steel = _metro.Ink;
        var rim = _metro.Rim;
        var water = _metro.Glass;
        Oval(0,0,11,4,steel);
        Oval(0,-2,11,4,rim);
        Oval(0,-2,9,3,water);
        if (tier==1)
        {
            R(-2,-5,4,4,steel); R(-1,-8,2,6,water);
            Oval(0,-8,3,1.5f,rim);
            return;
        }
        if(tier==3)
        {
            for(int side=-1;side<=1;side+=2)
            {
                R(side*8-1,-8,3,7,steel); R(side*8-1,-9,3,3,_metro.Sign);
                L(side*8,-9,side*4,-13,water,1.5f);
            }
            if(family==1) Oval(0,-14,8,2,water);
            if(family==2) R(-1,-18,2,14,rim);
        }
        R(-3,-7,6,6,steel);
        R(-2,-6,2,5,rim);
        Oval(0,-7,5,2,rim);
        if (age<6)
        {
            for(int i=-1;i<=1;i++)
            {
                float y = -13+MathF.Abs(i)*3+MathF.Sin(_time*2+i);
                L(0,-7,i*3,y,water,1.5f);
                R(i*4-1,y,2,2,Tone(0xe1faff));
            }
        }
        else
        {
            float y = -12+MathF.Sin(_time*1.7f);
            float w = 1+MathF.Abs(MathF.Sin(_time))*3;
            Q(water,new(-w,y),new(0,y-4),new(w,y),new(0,y+4));
            L(-w,y,0,y-4,Tone(0xf4fff1),1.4f);
            Oval(0,y,9,7,Tone(0x62f5fe,.14f));
        }
    }

    private void MetroTank(int tier,int family)
    {
        var iron = _metro.Ink;
        var rust = _metro.Shade;
        var light = _metro.Rim;
        if(family==1)
        {
            float height=15+10*tier;
            R(-12,-height,24,height,iron); R(-10,-height+2,20,height-4,_metro.Wall);
            for(int i=0;i<=tier;i++)
            {
                float y=-height+3+i*9;
                R(-15,y,30,3,iron);R(-14,y,28,1,_metro.Sign);
                L(-10,y+2,10,y+8,light,1.2f);
            }
            Oval(0,-height,12,4,light); Oval(0,-height,10,3,_metro.Shade);
            R(13,-height,4,height,iron);R(14,-height+2,1,height-3,light);
            return;
        }
        if(family==2)
        {
            float y=-15-tier*8;
            R(-11,y,22,-y,iron);R(-10,y,16,-y,_metro.Wall);
            for(int i=-1;i<=1;i++) R(i*6-1,y+4,2,-y-8,_metro.Glass);
            Oval(0,y,16,7,_metro.Roof);
            Q(_metro.Roof,new(-15,y-1),new(0,y-14),new(15,y-1));
            L(-12,y-3,0,y-14,_metro.Sign,2);R(-1,y-18,2,5,_metro.Sign);
            for(int k=1;k<tier;k++) R(-12,y+k*9,24,2,light);
            return;
        }
        if(tier==1)
        {
            for(int i=-1;i<=1;i+=2) L(i*10,0,i*8,-18,iron,3);
            L(-9,-13,9,-3,rust,2);L(9,-13,-9,-3,rust,2);
            R(-11,-27,22,13,iron); R(-10,-26,17,10,rust);
            Oval(0,-27,11,4,light); Oval(0,-27,9,3,Dye(0x458ba1));
            R(-11,-23,22,2,iron); R(-11,-17,22,1,light);
            return;
        }
        if(tier==3)
        {
            R(-19,-39,4,39,iron); R(-18,-38,2,38,light);
            R(-18,-39,20,3,rust);
            R(8,-55,3,17,iron); R(9,-56,7,4,Dye(family==1 ? 0x2897a0u:0xe75939u));
            R(-16,-5,34,6,iron); R(-15,-5,32,2,rust);
        }
        for(int i=-1;i<=1;i+=2)
        {
            L(i*10,-25,i*14,0,iron,4);
            L(i*10,-24,i*14,-2,rust,1.7f);
            L(i*11,-23,-i*13,-4,iron,2);
        }
        R(-14,-12,28,2,iron);
        Oval(0,-24,16,5,iron);
        R(-14,-44,28,20,iron);
        R(-12,-43,18,20,_metro.Wall);
        for(int i=-10;i<=10;i+=4)
            R(i,-42,2,19,i<0 ? light : rust);
        for(int i=-41;i<=-25;i+=8)
        {
            R(-15,i,30,3,iron);
            R(-13,i,18,1,Dye(0xb6c0ba));
        }
        Q(iron,new(-18,-43),new(-2,-53),new(4,-53),new(18,-43),new(14,-40),new(-14,-40));
        Q(_metro.Roof,new(-16,-43),new(-1,-52),new(6,-43));
        L(-17,-43,-1,-53,light,1.4f);
        L(-15,-43,12,-43,Dye(0xd0cec4),1.4f);
        if(tier==2) return;
        R(11,-36,2,36,iron); R(16,-36,2,36,iron);
        for(int i=-34;i<0;i+=5) R(11,i,7,1,light);
    }

    // Right return wall. The dark verticals wrap around the corner while each
    // line of windows vanishes towards the back of its own parcel.
    private void MetroReturn(float x,float h,float depth,bool brick)
    {
        float slope=depth*.56f;
        Color shade=_metro.Shade;
        Color edge=_metro.Ink;
        Q(edge,new(x,1),new(x+depth,1-slope),new(x+depth,-h-slope),new(x,-h));
        Q(shade,new(x,0),new(x+depth-1,-slope),new(x+depth-1,1-h-slope),new(x,1-h));
        for(float y=5-h;y<-4;y+=brick?9:7)
        {
            L(x+1,y,x+depth-1,y-slope+1,edge,3);
            L(x+2,y-1,x+depth-2,y-slope+1,_metro.Glass,1.1f);
        }
        L(x+depth*.52f,-slope*.52f,x+depth*.52f,-h-slope*.52f,shade,1.5f);
    }

    private void MetroStack(float x,float height)
    {
        float y = -height;
        var iron = _metro.Ink;
        Q(iron,new(x-6,-15),new(x-4,y),new(x+4,y),new(x+6,-15));
        Q(_metro.Wall,new(x-4,-15),new(x-3,y),new(x+1,y),new(x+2,-15));
        L(x-3,y,x-4,-15,_metro.Rim,1.6f);
        for(float k=y+8;k<-22;k+=10) R(x-4,k,8,1.5f,iron);
        R(x-5,y,10,5,iron);
        R(x-5,y,10,1.7f,Dye(0xe19e69));
        for(int i=0;i<7;i++)
            R(x-2+3*(i%2),y+13+3*i,2.4f,1.5f,_metro.Shade);
        R(x-4,y+7,8,4,_metro.Sign);
        for (int i=0;i<6;i++)
        {
            float t=(_time*.29f+i/6f+height)%1;
            float px=x+19*t*t+MathF.Sin(4*t+_time)*t*3;
            Oval(px,y-3-30*t,3+7*t,4+5*t,Dye(0x564e54,(1-t)*.78f));
            Oval(px-1,y-5-30*t,2+6*t,3+5*t,Dye(0xcfbda7,(1-t)*.62f));
        }
    }

    private void MetroMill(bool main,Color crest,int tier,int family)
    {
        int bays = main ? Math.Max(3,1+tier) : tier==3 ? 3:2;
        int step = main && tier>1 ? 15:13;
        float left = -bays*step*.5f, h=main ? 16+6*tier : 14+4*tier;
        var dark=Dye(0x472e31);
        var brick=Dye(family==1 ? 0x765853u : family==2 ? 0xba753fu:0xb84d31u);
        var glint=Dye(0xffb06b);
        var pane=MetroLamp(0xffbd4d,0xffdc65);
        if(main) MetroStack(tier==3?-18:-10,tier==3?71:tier==2?58:51);
        if(main && tier==3) MetroStack(-3,81);
        if(!main && tier==3) MetroStack(-12,57);
        MetroStack(main?5*tier:8,main?35+tier*10:29+tier*7);
        MetroReturn(-left,h+1,10,true);
        R(left-1,-h-2,-left*2+2,h+3,dark);
        for(int i=0;i<bays;i++)
        {
            float x=left+i*step,w=step;
            R(x,-h,w-1,h-1,brick);
            R(x,-h,2,h-1,glint);
            R(x+2,-h,w-3,4,Dye(0x84352a));
            Q(Dye(0x364356),new(x+w-6,-h-11),new(x+w+4,-h-16),
                new(x+w+11,-h-6),new(x+w+1,-h));
            L(x+w-6,-h-11,x+w+4,-h-16,Dye(0xb0c1c9),1.6f);
            L(x+w+1,-h-2,x+w+9,-h-6,Dye(0x768da6),1.2f);
            Q(dark,new(x-2,-h),new(x+w-6,-h-11),new(x+w-1,-h-11),new(x+w+1,-h));
            Q(Dye(0x778697),new(x,-h-2),new(x+w-6,-h-10),new(x+w-2,-h-10),new(x+4,-h-2));
            L(x-1,-h-1,x+w-6,-h-11,Dye(0xe6e1cd),1.6f);
            L(x+w-6,-h-10,x+w,-h-1,glint,1.3f);
            R(x+5,-h-2,5,3,glint);
            R(x+3,-h+4,w-6,h-8,dark);
            R(x+5,-h+3,w-10,2,dark);
            if (i==1)
            {
                R(x+4,-h+6,w-8,h-13,Dye(0x713728));
                R(x+3,-9,w-6,10,dark);
                R(x+1,-12,w-2,4,crest);
                R(x+2,-12,w-4,1.5f,glint);
                R(x+4,-7,2,6,pane);
            }
            else
            {
                R(x+4,-h+6,w-8,h-13,pane);
                R(x+w/2-1,-h+5,1.5f,h-11,dark);
                for(float y=-h+10;y<-8;y+=6) R(x+3,y,w-6,2,dark);
                R(x+2,-6,w-4,1.6f,glint);
            }
        }
        R(left,-h,-left*2,1.6f,glint);
        R(left+2,-4,7,6,Dye(0x75482e)); R(left+2,-4,7,2,glint);
        if (tier==1) return;
        // A copper feeder runs from the outboard condenser to the boiler.
        float e=-left;
        R(e-4,-22,13,3,dark); R(e-3,-22,12,1.5f,glint);
        R(e-4,-22,4,18,dark); R(e-3,-21,1.5f,16,glint);
        R(e+3,-16,7,14,dark); R(e+4,-16,4,13,Dye(0xba8153));
        Oval(e+6,-16,4,2,Dye(0xffd291));
        R(e+3,-12,7,2,dark); R(e+3,-6,7,2,dark);
        if (main)
        {
            R(left-5,-18,6,18,dark); R(left-4,-18,3,16,Dye(0xa6a6a0));
            L(left-3,-18,left+6,-24,dark,4);
            L(left-3,-19,left+6,-25,Dye(0xe0d6b9),2);
            DrawCircle(new(left+6,-24),3.6f,dark);
            DrawCircle(new(left+6,-24),2,glint);
        }
        if (_light<.5f) Oval(0,-11,-left,13,Tone(0xff742d,.13f));
    }

    private void MetroBrick(int lot,int seed,Color crest,int tier,int family,int form)
    {
        bool shop=lot==-4, store=lot==-2;
        bool flat = lot>=0 && (form%4==0 || family==1 && form%3==1);
        bool mill = lot>=0 && !flat && (form%4==1 || family==2 && form%3==2);
        float w=store||shop?19:11+tier*2+(seed>>9)%3;
        float h=store ? 15+5*tier : shop ? 13+6*tier : 9+8*tier+(seed>>5)%5;
        var brick=Dye(family==1 ? (flat?0x7c6660u:0xa96d4eu) : family==2 ? (mill?0xc28944u:0xb76036u)
            : flat?0x985338u:mill?0xd17d41u:(seed&4)==0?0xb45936u:0x9b3930u);
        var rim=Dye(0x512f2d);
        var clay=Dye(0xef995b);
        var roof=Dye(family==2 ? 0x2e767cu : form%2==0 ? 0x596679u : 0x76454au);
        MetroReturn(w,h,8,true);
        Q(Dye(0x343440),new(w-6,-h-9),new(w+2,-h-14),new(w+8,-h-5),new(w,-h));
        R(-w,-h,w*2,h+1,rim);
        R(-w+1,-h,w*1.5f,h-2,brick);
        R(-w+2,-h,2,h-1,clay);
        R(w-7,-h,6,h-2,brick.Darkened(.26f));
        Q(rim,new(-w-2,-h+1),new(-w+5,-h-9),new(w-6,-h-9),new(w+2,-h+1));
        Q(roof,new(-w,-h),new(-w+6,-h-8),new(w-7,-h-8),new(w,-h));
        R(-w+5,-h-9,2*w-10,2,Dye(0x98afbc));
        R(-w,-h,w*2,2,clay);
        R(w-9,-h-12,5,10,rim);
        R(w-10,-h-12,7,2,clay);
        R(-w+6,-h-6,8,6,rim); R(-w+8,-h-5,4,4,Dye(0xdce7cf));
        if(flat && tier>1)
        {
            R(-w-1,-h-10,w*2+2,11,brick);
            R(-w-1,-h-11,w*2+2,3,rim);
            Q(Dye(0x9c9184),new(-w-1,-h-11),new(7-w,-h-16),new(w+8,-h-16),new(w+1,-h-11));
            R(-w,-h-11,w*2,1.5f,clay);
            R(w-6,-h-22,5,10,rim); R(w-6,-h-22,2,9,clay);
            for(int k=-12;k<=12;k+=6) R(k,-h-7,3,5,rim);
        }
        if((mill||store) && tier>1)
        {
            R(-w+3,-h-15,9,14,rim); R(-w+4,-h-14,6,13,Dye(0xaa5b37));
            R(-w+2,-h-15,11,2,clay);
            DrawCircle(new(-w+7,-h-8),3.3f,Dye(0xffebbb));
            L(-w+7,-h-10,-w+7,-h-8,rim);L(-w+7,-h-8,-w+9,-h-7,rim);
        }
        for(int i=0;i<12;i++)
        {
            int key=Hash(i*79+seed);
            R(-w+2+key%(int)(2*w-5),-2-key%((int)h-5),3,1.3f,i%3==0 ? clay : brick.Darkened(.26f));
        }
        bool gable=lot>=0 && !mill && !flat && (form%4==3 || family==2);
        if(gable)
        {
            Q(rim,new(-w,-h),new(-2,-h-10-tier*2),new(w-2,-h));
            Q(brick,new(2-w,-h),new(-2,-h-8-tier*2),new(w-5,-h));
            R(-5,-h-6,6,6,rim); R(-4,-h-5,4,3,MetroLamp(0x8aced5,0xffda77));
        }
        int rows=store ? tier-1 : tier;
        for(int j=0;j<rows;j++)
        {
            float y=-h+4+j*8;
            int windows=tier==1?3:4;
            for(int i=0;i<windows;i++)
            {
                float x=-w+4+i*(w*2-7)/windows;
                R(x,y,4.5f,6,rim);
                R(x+1,y+1,2.5f,4,MetroLamp(0x728e9a,0xffdf96));
                R(x-1,y+6,6,1,clay);
            }
        }
        R(-5,-8,10,9,rim); R(-4,-7,3,7,Dye(0x7e5036));
        if (tier==3 && lot>=0)
        {
            if (family==1 || flat)
            {
                float side=seed%2==0?-1:1;
                for(int i=0;i<2;i++)
                {
                    float y=-21+i*10;
                    L(side*(w-9),y,side*(w-1),y+10,rim,1.6f);
                    R(side*w-5,y,10,2,rim); R(side*w-5,y,10,.7f,clay);
                }
            }
            else
            {
                R(-w-2,-13,w*2+4,3,rim);
                R(-w-2,-14,w*2+4,1.5f,clay);
                for(int j=-2;j<=2;j++) R(j*6,-17,1.5f,5,rim);
            }
        }
        if (mill||flat)
        {
            R(w-6,-h+2,2.5f,h-3,rim); R(w-6,-h+2,1,h-3,clay);
            R(-w+4,-8,5,8,rim); R(-w+5,-7,3,5,MetroLamp(0x588197,0xffdb65));
        }
        if (shop)
        {
            for(int i=0;i<8;i++) R(-16+4*i,-12,4,6,i%2==0 ? crest : Dye(0xffecce));
            if (tier>=2) { R(-11,-h-13,22,8,rim); R(-10,-h-12,20,5,crest); }
            if (tier==3) { R(-8,-h-11,11,2,Dye(0xffeda3)); R(6,-h-12,3,4,Dye(0xffc855)); }
        }
        if (store)
        {
            R(-12,-13,24,13,rim); R(-10,-11,20,11,Dye(0x83543a));
            for(int i=-9;i<=9;i+=6) R(i,-10,2,10,clay);
            R(-17,-6,8,7,Dye(0xc6934e)); R(-17,-5,8,1,rim);
            if(tier==3)
            {
                R(15,-h-15,3,h+15,rim); R(-1,-h-15,22,3,rim);
                L(16,-h-7,5,-h-14,rim,2); R(1,-h-13,1,12,rim);
                R(-2,-h-3,7,5,clay);
            }
        }
    }

    // Sky-facing roofs, left façades in sun and right returns in shadow give the
    // buildings the same projection as the small cottages of the previous era.
    private void MetroBlock(float x, float w, float h, int seed, bool glass)
    {
        var ink=_metro.Ink;
        var wall=_metro.Wall;
        var stone=_metro.Shade;
        var high=_metro.Rim;
        var pane=_metro.Family==0 ? (glass ? _metro.Glass : _metro.Shade) : _metro.Ink;
        float l=x-w/2,r=l+w, edge=r-w*.27f;
        float d=Math.Min(9,w*.33f);
        MetroReturn(r,h+2,d,false);
        R(l-1,-h-1,w+2,h+2,ink);
        R(l,-h,w,h,stone);
        R(l,-h,edge-l,h,wall);
        R(l+1,-h+2,edge-l-2,h-3,pane);
        R(edge+1,-h+2,r-edge-2,h-3,ink);
        if (glass && _metro.Family==0)
        {
            Q(Dye(seed%3==0?0x68d7bcu:0x69bfea),new(l+1,-h+2),new(edge-1,-h+2),new(edge-1,-h*.77f),new(l+1,-h*.48f));
            Q(Dye(0x3fa4d5),new(l+1,-h*.43f),new(edge-1,-h*.71f),new(edge-1,-h*.60f),new(l+1,-h*.32f));
            R(l+2,-h+2,1.5f,h-5,Dye(0xb6e7eb));
        }
        for(float y=-h+6;y<-5;y+=glass?5:6)
        {
            R(l,y,edge-l,glass?1:2,wall);
            R(edge,y,r-edge,glass?1:2,stone);
            if(_light>.7f && glass && (int)(-y)%3!=0) continue;
            int room=Hash(seed*17+(int)y);
            float wx=l+2+(room%3)*Math.Max(3,(edge-l-4)/3);
            if ((room&8)==0) R(wx,y-3.8f,3,3,_metro.Family==0?MetroLamp(0x9bc5d4,0xffdd82):_metro.Glass);
            if ((room&4)!=0) R(edge+1,y-3.8f,3,3,_metro.Family==0?MetroLamp(0x3b5e77,0xffbf6c):_metro.Sign);
        }
        for (float a=l+5;a<edge-2;a+=glass?6:5) R(a,-h+1,glass?1:1.6f,h-4,wall);
        R(l,-h+1,1.5f,h-3,high);
        R(edge-1,-h,2,h,wall);
        R(l-1,-h-2,w+2,4,ink); R(l,-h-1,w,3,wall);
        Q(high,new(l-1,-h-2),new(l+d,-h-8),new(r+d,-h-8),new(r+1,-h-2));
        Q(stone,new(l+3,-h-3),new(l+d+1,-h-7),new(r+d-4,-h-7),new(r-1,-h-3));
        R(l+5,-h-8,7,5,ink);
        R(l+5,-h-8,5,5,wall);
        R(l+5,-h-8,7,1.5f,high);
        if(w>20)
        {
            // Roof lift motor, vent grille, aerial and warm parapet lighting.
            R(r-3,-h-10,6,6,ink); R(r-3,-h-10,4,5,stone);
            R(r-4,-h-11,7,2,high); R(r-2,-h-8,3,1,ink);
            R(l+1,-h,edge-l-1,1,_metro.Sign);
            if(h>38 && seed%3!=1)
            {
                R(r-1,-h-22,1.5f,13,ink); R(r-4,-h-18,7,1.4f,stone);
                R(r-1,-h-23,2,2,Tone(0xf95651));
            }
        }
        R(l+1,-4,w-2,4,ink);
        R(l+4,-4,2,4,wall); R(edge-4,-4,2,4,wall);
    }

    private void MetroDowntown(int lot,int seed,bool back,Color crest,int tier,int family,int form)
    {
        var white=_metro.Rim;
        var steel=_metro.Shade;
        var glass=_metro.Glass;
        var ink=_metro.Ink;
        if (lot==-3)
        {
            if (tier==1)
            {
                MetroBlock(0,24,17,seed,false);
                R(-11,-9,22,3,crest); R(-8,-4,16,4,ink);
                for (int i=-1;i<=1;i+=2)
                {
                    L(i*6,-23,i*9,-34,steel,3);
                    R(i*8-4,-33,9,2,white); R(i*8-3,-29,7,1.5f,steel);
                }
                return;
            }
            if(tier==3)
            {
                for(int i=-1;i<=1;i+=2)
                {
                    float x=i*17;
                    R(x-3,-22,6,20,ink); R(x-2,-26,4,24,steel);
                    R(x-4,-27,8,3,white); R(x-3,-21,6,2,glass);
                    L(x,-20,0,-30,steel,3);
                }
                L(-15,-32,15,-32,ink,3); L(-15,-33,15,-33,glass,1);
            }
            // Cooling tower and a short row of outdoor transformers.
            Q(ink,new(-16,-4),new(-10,-28),new(-11,-45),new(11,-45),new(10,-28),new(16,-4));
            Q(_metro.Wall,new(-14,-5),new(-8,-28),new(-9,-45),new(9,-45),new(8,-28),new(14,-5));
            Q(white,new(-13,-5),new(-8,-28),new(-9,-45),new(1,-45),new(0,-28),new(2,-5));
            Oval(0,-45,12,4,white); Oval(0,-45,10,2,ink);
            R(-9,-37,18,4,crest);
            if(family==1) MetroPlanter(-14,-16,27,seed);
            if(family==2)
            {
                R(-14,-25,28,3,glass); R(-12,-20,24,2,crest);
                R(10,-46,3,26,ink); R(10,-48,2,12,glass);
            }
            for(int i=0;i<5;i++)
            {
                float f=(_time*.3f+i*.2f)%1;
                Oval(f*f*11,-47-16*f,5+6*f,3+4*f,Dye(0xf5f8ff,(1-f)*.4f));
            }
            R(-17,-8,34,9,ink);
            for(int x=-16;x<14;x+=7)
            {
                R(x,-10,5,9,steel); R(x,-11,5,2,white);
                R(x+1,-7,2,4,glass);
            }
            return;
        }
        if (lot is -6 or -2)
        {
            if (tier==3)
            {
                MetroBlock(lot==-6?5:-7,17,42,seed+1,true);
                if(lot==-6) { R(15,-44,3,44,steel); R(14,-44,5,3,crest); }
                else { R(-20,-44,3,44,ink); R(-20,-44,32,3,crest); L(9,-42,9,-31,steel); }
            }
            float h=(lot==-6 ? 13:16)+5*tier;
            MetroBlock(0,39,h,seed,false);
            for(int i=0;i<4;i++)
            {
                float x=-17+9*i;
                if(i<=tier)
                {
                    float roof=-h-3;
                    Q(ink,new(x,roof),new(x+3,roof-5),new(x+11,roof-5),new(x+8,roof));
                    Q(_metro.Roof,new(x+1,roof-1),new(x+3,roof-4),new(x+10,roof-4),new(x+8,roof-1));
                }
                R(x,-12,8,12,ink); R(x+1,-10,6,9,steel);
                R(x+1,-9,6,2,white);
            }
            R(-18,-16,36,4,crest);
            if(family==1) MetroPlanter(-16,-h-4,16,seed);
            if(family==2) R(-17,-h-2,33,2,glass);
            if(lot==-6) R(-13,-15,11,2,Tone(0xfff7bc));
            else {R(-19,-6,16,7,_metro.Wall); R(3,-7,12,8,_metro.Sign);}
            return;
        }
        bool shop=lot==-4;
        float height=shop ? 11+8*tier : 8+13*tier+(seed%5)*3+(back?6*tier:0);
        int profile=form%4;
        if(!shop && tier==1)
        {
            MetroBlock(0,18+form%7,height,seed,family==0 || profile==0);
            if(profile==1) R(-13,-height+3,25,2,crest);
            if(profile==2) {R(-10,-height+4,3,height-4,white);R(6,-height+4,2,height-4,white);}
            if(profile==3) {R(8,-height-13,2,11,ink); R(6,-height-12,6,2,crest);}
        }
        else if (!shop && profile==0)
        {
            MetroBlock(-4,23,height,seed,true);
            MetroBlock(10,16,height*.57f,seed+1,false);
            R(-17,-height*.65f,27,3,white);
            R(-17,-height*.65f+3,26,2,steel);
        }
        else if(!shop && profile==2)
        {
            // Older stepped apartment buildings still have deep balconies.
            MetroBlock(3,21,height,seed+4,false);
            MetroBlock(0,33,height*.77f,seed+1,false);
            for(float y=10-height*.77f;y<-9;y+=12)
            {
                R(-18,y,23,3,steel); R(-18,y,23,1.6f,white);
                R(-15,y-3,5,3,Dye(0x549054)); R(-14,y-4,2,2,Dye(0xf48a65));
            }
            R(9,-height*.77f+3,4,height*.77f-4,Dye(0xb9724c));
        }
        else if(!shop && profile==1)
        {
            MetroBlock(-8,16,height*.78f,seed,false);
            MetroBlock(6,20,height*.84f,seed+1,true);
            R(-14,-height*.45f,25,5,ink); R(-14,-height*.45f,25,2,white);
        }
        else MetroBlock(0,shop?40:32,height,seed,!shop);
        if(tier==3)
        {
            if(shop)
            {
                R(-16,-height-15,32,11,ink); R(-15,-height-14,30,9,crest);
                for(int i=-2;i<=2;i++) R(i*5,-height-12,3,5,MetroLamp(0xfff2bd,0xffffae));
            }
            else if(family==1)
            {
                MetroBlock(-3,30,17,seed,false); R(-16,-18,31,2,crest);
                for(int i=-2;i<=2;i++) R(i*5-3,-16,2,12,white);
            }
            else if(family==2)
            {
                float y=-height*.49f;
                R(-18,y,35,7,ink); R(-17,y,33,2,white);
                R(-15,y+3,30,2,glass); R(-16,y+6,32,1,crest);
            }
            else
            {
                float y=-height*.55f;
                R(-13,y,27,2.5f,white); R(-13,y+2,27,1.4f,glass);
                R(-12,y+5,3,-y-5,steel); R(-11,y+5,1.5f,-y-5,glass);
            }
        }
        if(shop)
        {
            R(-20,-12,40,12,ink);
            for(int x=-18;x<17;x+=6) R(x,-9,5,8,MetroLamp(0x70badb,0xffda87));
            R(-22,-16,44,7,crest);
            R(-16,-14,18,2,white);
            R(12,-14,5,3,white);
        }
        else
        {
            R(-9,-7,11,7,ink); R(-7,-6,7,6,glass);
            R(-10,-9,13,3,crest);
        }
    }

    private void MetroTerrace(float x,float y,float w,bool planted)
    {
        var white=_metro.Rim;
        Oval(x,y+2,w,4,_metro.Ink);
        Oval(x,y,w,4,white);
        Oval(x,y-1,w-1,3,planted ? _metro.Leaf:_metro.Shade);
        if (!planted)
        {
            L(x-w+3,y,x+w-3,y,_metro.Sign,1.2f);
            return;
        }
        for(int i=-2;i<=2;i++)
        {
            float px=x+i*(w-3)*.39f, py=y+1-Math.Abs(i)*.7f;
            R(px-1,py-4,4,6,_metro.Shade);
            R(px-2,py-5,5,4,_metro.Leaf);
            R(px-1,py-6,3,2,_metro.Family==2 ? _metro.Glass : Dye(0xd4e856));
            if(i%2==0) R(px+1,py-3,2,1.8f,_metro.Sign);
        }
    }

    private void MetroWalk(float x,float y,float w)
    {
        Q(_metro.Ink,new(x,y-3),new(x+w,y-6),new(x+w,y+1),new(x,y+4));
        L(x,y-2,x+w,y-5,_metro.Rim,1.6f);
        L(x,y+2,x+w,y-1,_metro.Sign,1.6f);
        for(int i=1;i<4;i++) L(x+i*w/4,y-2-i*.75f,x+i*w/4,y+2-i*.75f,_metro.Wall,1.4f);
    }

    private void MetroSail(float x,float w,float h,int sign,bool gardens)
    {
        // Tapered curtain of glass between the outer rib and the central spine.
        float u=w*sign, a=x-u, b=x+u, top=x+.7f*u;
        var ink=_metro.Ink;
        var white=_metro.Rim;
        var blue=_metro.Glass;
        var shine=_metro.Sign;
        Q(_metro.Shade,new(top,-h),new(b+u*.22f,-h*.75f),new(b+u*.3f,-3),new(b,0));
        L(b+u*.21f,-h*.69f,b+u*.25f,-6,_metro.Roof,1.5f);
        Q(ink,new(a,-2),new(x-u*.84f,-h*.35f),new(x-u*.38f,-h*.71f),
            new(top,-h),new(b,-h*.85f),new(b,0));
        Q(blue,new(a+u*.23f,-2),new(x-u*.6f,-h*.35f),new(x-u*.18f,-h*.69f),
            new(top,-h*.94f),new(top,-2));
        Q(_metro.Roof,new(x-u*.3f,-h*.51f),new(top,-h*.9f),
            new(top,-h*.68f),new(x-u*.45f,-h*.34f));
        L(x-.2f*u,-h*.12f,x+.32f*u,-h*.75f,_metro.Ink,2.5f);
        L(x+.3f*u,-h*.12f,x+.45f*u,-h*.78f,shine,1.2f);
        for(int k=1;k<=6;k++)
        {
            float f=k/9f;
            L(a+u*(.14f+1.5f*f*f),-h*f,top,-h*f,shine,1);
        }
        Q(white,new(a,-2),new(x-u*.84f,-h*.35f),new(x-u*.38f,-h*.71f),
            new(top,-h),new(top,-h*.92f),new(x-u*.11f,-h*.66f),
            new(x-u*.54f,-h*.32f),new(a+u*.32f,-2));
        Q(_metro.Wall,new(top,-h),new(b,-h*.85f),new(b,0),new(top,0));
        L(top,-h,top,-2,white,2);
        L(top-sign*2,-h*.82f,top-sign*2,-3,shine,1.2f);
        MetroTerrace(x,-5,w*1.16f,false);
        if (gardens) MetroTerrace(x-u*.17f,-h*.4f,w*1.1f,true);
        else MetroTerrace(x+u*.24f,-h*.55f,w*.9f,false);
    }

    private void MetroDome(float x,float y,float w)
    {
        var glass=_metro.Glass;
        var rib=_metro.Rim;
        Oval(x,y,w+1,w,_metro.Ink);
        Oval(x,y,w-1,w-1,glass);
        for(int i=-1;i<=1;i++)
        {
            L(x,y-w,x+i*w*.56f,y-w*.58f,rib,1.3f);
            L(x+i*w*.56f,y-w*.58f,x+i*w*.7f,y,rib,1.2f);
        }
        L(x-w*.84f,y-w*.42f,x+w*.84f,y-w*.42f,rib,1.3f);
        if(_metro.Family==2)
        {
            Q(_metro.Wall,new(x-w*.83f,y-w*.4f),new(x-w*.4f,y-w*.64f),new(x,y));
            Q(_metro.Sign,new(x,y-w),new(x+w*.52f,y-w*.55f),new(x,y-w*.42f));
        }
        R(x-w*.48f,y-w*.69f,4,3,Tone(0xeeffff));
        R(x-w-1,y,w*2+2,w+1,_metro.Ink);
        R(x-w,y,w*2,w,_metro.Shade);
        R(x-w,y+1,w*2,3,_metro.Sign);
        for(float a=x-w+2;a<x+w-3;a+=5) R(a,y+5,3,w-6,rib);
    }

    // Glass conservatories share the civic dome's curved glazing, not its floor plan.
    // The address keeps the same wing, crown or atrium as new levels are built.
    private void MetroConservatory(int form,int tier,float h)
    {
        var rib=_metro.Rim;
        var shade=_metro.Ink;
        var glass=_metro.Glass;
        var shine=_metro.Sign;
        switch(form)
        {
            case 0:
                MetroSail(6,7+tier,h,1,tier>=2);
                if(tier==3) MetroSail(-10,8,h*.72f,-1,true);
                MetroDome(-5,-8-tier,8+tier);
                if(tier>1) MetroTerrace(-4,-10,13,true);
                break;
            case 1:
                // A narrow light well under a raised winter garden.
                float r=9+tier, top=-(h-r);
                R(-8,top,16,-top,shade); R(-6,top,8,-top,glass);
                for(int i=0;i<tier;i++)
                {
                    float y=top+8+i*11;
                    R(-9,y,18,2,rib); R(-6,y-4,3,3,shine);
                }
                MetroDome(0,top,r);
                MetroTerrace(0,top+r,r+2,tier>=2);
                if(tier==3) MetroDome(8,-11,11);
                MetroTerrace(0,-4,15,true);
                break;
            case 2:
                if(tier==3) MetroHelix(-4,h,13,3,false);
                else if(tier==2) MetroSail(-6,9,h*.83f,-1,false);
                MetroDome(6,-11,11);
                MetroDome(-8,-8,8);
                MetroWalk(-13,-8,25);
                if(tier>=2) MetroTerrace(1,-4,17,true);
                break;
            default:
                // Staggered glazed arch with a planted awning at street level.
                float crown=h*.69f, w=10+tier;
                Q(shade,new(-w,0),new(-w+1,-crown),new(-3,-crown-8),
                    new(4,-crown-8),new(w,-crown+3),new(w,0));
                R(1-w,1-crown,w*2-3,crown-2,glass);
                for(int j=-1;j<=1;j++)
                {
                    float x=j*6, y=-crown-6+Math.Abs(j)*5;
                    R(x-1,y,2,-y,rib);
                    L(x,y,x+4,y+2,shine,1.6f);
                }
                for(int i=0;i<tier;i++) MetroTerrace(0,-crown+5+i*13,w+2,i%2==0);
                if(tier==3) MetroDome(-7,-11,11);
                R(-3,-8,6,8,shade); R(-2,-6,3,6,shine);
                break;
        }
    }

    private void MetroGardens(int lot,int seed,bool back,int tier,int family,int form)
    {
        if(family==1 && lot is -2 or -4 or -6)
        {
            if(tier>=2) MetroGlassGarden(8,11,tier,1);
            MetroGlassGarden(lot==-2?0:-6,13,tier,lot==-4?2:0);
            if(lot==-4) MetroShopfront(6,tier,form,_metro.Rim);
            else if(lot==-2)
            {
                R(-12,-10,24,10,_metro.Ink);
                for(int k=-1;k<=1;k++) R(7*k-2,-9,5,8,_metro.Rim);
            }
            else
            {
                DrawCircle(new(7,-9),9,_metro.Ink);
                DrawCircle(new(7,-9),6,_metro.Sign);
                DrawCircle(new(7,-9),4,_metro.Shade);
                L(7,-9,7+5*MathF.Cos(_time),-9+5*MathF.Sin(_time),_metro.Glass,2);
            }
            return;
        }
        if(lot is -2 or -4)
        {
            if(tier==1)
            {
                if(family==0) MetroSail(0,13,34,lot==-4?1:-1,true);
                else MetroDome(0,-13,13);
                if(lot==-4) MetroTerrace(0,-5,15,true);
                return;
            }
            if(tier==3)
            {
                if(family==2) MetroConservatory(3,tier,74);
                else if(lot==-4) MetroHelix(6,51,13,3,false);
                else MetroSail(-10,10,58,1,false);
            }
            if(lot==-4)
            {
                MetroDome(0,-18,18);
                MetroTerrace(0,-5,21,true);
                MetroTerrace(0,-19,20,false);
            }
            else
            {
                MetroSail(6,13,46,-1,true);
                MetroDome(-8,-12,12);
                MetroTerrace(-2,-5,21,false);
            }
        }
        else if(lot==-3)
        {
            if (tier==1)
            {
                R(-2,-22,4,22,_metro.Rim);
                for(int i=0;i<3;i++)
                {
                    float a=_time*2+i*MathF.Tau/3;
                    L(0,-21,MathF.Sin(a)*13,-21+MathF.Cos(a)*13,_metro.Wall,3);
                }
                DrawCircle(new(0,-21),2,_metro.Sign);
                MetroTerrace(0,-4,11,false);
                return;
            }
            if (tier==3)
            {
                for(int i=-1;i<=1;i+=2) MetroSail(i*13,6,31,i,false);
                MetroWalk(-15,-14,31);
            }
            R(-3,-39,6,39,_metro.Ink); R(-2,-39,3,37,_metro.Rim);
            for(int i=0;i<3;i++)
            {
                float a = _time*1.5f+i*MathF.Tau/3;
                var tip = new Vector2(MathF.Sin(a),MathF.Cos(a));
                var edge = new Vector2(-tip.Y,tip.X);
                var hub = new Vector2(0,-35);
                Q(_metro.Rim,hub,hub+tip*9+edge*4,hub+tip*22,hub+tip*9-edge);
            }
            DrawCircle(new(0,-35),3,_metro.Sign);
            MetroTerrace(0,-4,15,true);
        }
        else if(lot==-6)
        {
            if(tier==3) { MetroSail(-8,12,57,-1,true);MetroWalk(-14,-20,28); }
            if(tier>=2) MetroSail(9,10,47,1,false);
            MetroDome(-6,-13,13);
            MetroTerrace(0,-4,20,false);
        }
        else
        {
            float h=14+13*tier+seed%14+(back ? 6*tier:0);
            int profile=form%4;
            if(family==2)
            {
                MetroConservatory(((seed>>11)+lot+form)%4,tier,h);
            }
            else if (family==1)
            {
                if(lot%4!=3)
                {
                    MetroGlassGarden(0,13+seed%4,tier,(lot+(seed>>11)%2)%3);
                }
                else
                {
                    MetroHelix(0,h,12+tier+profile,1+tier,false);
                    if(profile>=2)
                    {
                        R(-2,-h-12,4,13,_metro.Ink);
                        Oval(0,-h-10,8,4,_metro.Sign); Oval(0,-h-11,6,3,_metro.Shade);
                    }
                    if(tier==3 || profile==2) MetroGlassGarden(-7,9,1,0);
                }
            }
            else if(tier==1)
            {
                if (profile==1) MetroSail(0,12,h,1,true);
                else MetroSail(0,10,h,profile==0 ? -1:1,false);
            }
            else if(tier==2)
            {
                if(profile==1)
                {
                    MetroSail(0,14,h,-1,true);
                    MetroTerrace(0,-15,17,true);
                }
                else MetroSail(0,13,h,(seed&1)==0?-1:1,true);
            }
            else if (profile==0)
            {
                MetroSail(-7,10,h,-1,true);
                MetroSail(9,9,h*.79f,1,false);
                MetroWalk(-15,-h*.48f,29);
                MetroTerrace(2,-10,18,true);
            }
            else if (profile==3)
            {
                MetroSail(7,11,h,1,true);
                MetroDome(-5,-14,14);
                MetroTerrace(-4,-15,17,true);
            }
            else if (profile==1)
            {
                MetroSail(-7,10,h,-1,true);
                MetroDome(0,-17,17);
                MetroTerrace(0,-18,19,true);
                MetroTerrace(0,-4,21,false);
            }
            else
            {
                MetroSail(0,16,h,(seed&1)==0 ? -1:1,true);
                MetroTerrace(4,-h*.69f,12,false);
            }
        }
    }

    private void MetroReactor(int tier,int family)
    {
        var p=_metro;
        float radius=8+tier*4, y=-radius-8;
        if(family==1)
        {
            for(int i=-1;i<=1;i+=2)
                Q(p.Roof,new(i*4,0),new(i*radius,-4),new(i*radius,y*2),new(i*7,y));
        }
        for(int side=-1;side<=1;side+=2)
        {
            float x=side*radius*.8f;
            L(x,-1,x*.7f,y,p.Ink,6);
            L(x,-1,x*.7f,y,p.Rim,2);
            if(tier>=2)
            {
                R(x-2,y*2,4,-2*y,p.Shade);R(x-1,y*2,2,-2*y,p.Sign);
                R(x-2,y*2-3,4,4,p.Rim);
            }
        }
        DrawCircle(new(0,y),radius,p.Ink);
        DrawCircle(new(0,y),radius-2,p.Wall);
        DrawCircle(new(0,y),radius-5,p.Glass);
        DrawCircle(new(0,y),radius-7,p.Shade);
        DrawCircle(new(0,y),radius-10,p.Sign);
        for(int i=0;i<5;i++)
        {
            float a=i*MathF.Tau/5+_time*1.5f;
            float x=MathF.Cos(a),v=MathF.Sin(a);
            L(x*(radius-6),v*(radius-6)+y,x*(radius-2),v*(radius-2)+y,p.Rim,2.5f);
        }
        Oval(0,-1,radius+3,4,p.Ink); Oval(0,-3,radius,2,p.Rim);
        if(tier==3)
        {
            Oval(0,y-17,23,6,p.Ink); Oval(0,y-18,22,4,p.Sign); Oval(0,y-19,18,3,p.Wall);
        }
    }

    private void MetroElevator()
    {
        var ink=_metro.Ink;
        var blue=_metro.Wall;
        var shell=_metro.Rim;
        var trim=_metro.Glass;
        var core=_metro.Sign;
        var cool=_metro.Sign;
        if (_light<.7f)
        {
            Oval(0,-89,45,18,Tone(0xffbd3a,.08f));
            Oval(0,-58,17,68,Tone(0xffba41,.08f));
        }
        // Rear of the orbital dock and cross braces, occluded by the lift.
        MetroRing(false);
        for(int sign=-1;sign<=1;sign+=2)
        {
            L(0,-123,sign*29,-91,ink,2);
            L(0,-123,sign*29,-91,trim,.9f);
            L(0,-58,sign*32,-91,blue,3);
            L(0,-58,sign*32,-91,trim,1);
        }
        Q(ink,new(-19,0),new(-11,-29),new(-7,-112),new(-4,-137),new(4,-137),
            new(7,-112),new(11,-29),new(19,0));
        R(-6,-118,12,109,blue);
        R(-1,-143,2,31,ink); R(-1,-143,2,12,cool);
        for(int sign=-1;sign<=1;sign+=2)
        {
            L(sign*16,-4,sign*8,-33,shell,4);
            L(sign*8,-33,sign*5,-116,shell,3);
            L(sign*5,-116,sign*2,-134,trim,2);
            L(sign*5,-34,sign*2,-121,trim,2);
            L(sign*9,-3,sign*4,-43,trim,2);
        }
        R(-1,-128,2,117,core);
        for(int i=0;i<2;i++)
        {
            float y=-15-103*(.5f+.5f*MathF.Sin(_time*.52f+i*MathF.PI));
            float x=i==0 ? -6:6;
            R(x-3,y-6,6,11,ink); R(x-2,y-5,4,9,trim);
            R(x-2,y-3,4,3,cool);
        }
        for(int k=0;k<3;k++)
        {
            float y=-32-k*15;
            Oval(0,y+1,11-k,3,ink); Oval(0,y,10-k,2,blue);
            R(-7+k,y,14-k*2,1.5f,cool);
            R(-1,y-2,2,4,core);
        }
        Oval(0,-89,14,6,ink); Oval(0,-91,13,5,trim); Oval(0,-92,10,4,blue);
        MetroRing(true);
        float phase=_time*.59f;
        float px=MathF.Cos(phase)*37, py=-89+MathF.Sin(phase)*10;
        R(px-3,py-2,7,4,ink); R(px-2,py-2,5,2,cool); R(px+1,py,2,2,core);
        for(int i=-1;i<=1;i+=2)
        {
            R(i*23-3,-17,7,16,ink); R(i*23-2,-17,4,16,shell);
            R(i*23-1,-21,2,8,trim);
        }
        for(int side=-1;side<=1;side+=2)
        {
            float x=side*18;
            Q(ink,new(x-side*5,-4),new(x-side*4,-21),new(x,-30),new(x+side*5,-19),new(x+side*8,-3));
            R(x-2,-21,4,18,blue); R(x-1,-25,2,16,trim);
            L(side*9,-46,x,-25,shell,1.5f);
            L(side*10,-26,x,-7,cool,2);
        }
        Oval(0,-3,31,8,ink); Oval(0,-6,29,7,shell); Oval(0,-7,25,5,blue);
        Oval(0,-10,19,5,trim); Oval(0,-11,15,4,ink);
        for(int i=-3;i<=3;i++) R(i*6-1,-6-Math.Abs(i),3,4,i==0 ? core : cool);
        R(-7,-7,14,8,ink); R(-5,-5,10,6,core);
    }

    private void MetroRing(bool front)
    {
        // Only draw the narrow annulus. The town is visible through the middle.
        var ink=_metro.Ink;
        var white=_metro.Rim;
        var lamp=_metro.Glass;
        var cyan=_metro.Sign;
        float sign=front ? 1:-1;
        Vector2 ArcPoint(int i)
        {
            float a=i*MathF.PI/16;
            return new Vector2(37*MathF.Cos(a),-89+sign*10*MathF.Sin(a));
        }
        for(int i=0;i<16;i++)
        {
            var a=ArcPoint(i);
            var b=ArcPoint(i+1);
            DrawLine(a,b,ink,7);
            DrawLine(a+Vector2.Up*1.5f,b+Vector2.Up*1.5f,white,2.2f);
            DrawLine(a+Vector2.Down,b+Vector2.Down,lamp,1.3f);
            if (i%2==0) R(a.X-1,a.Y-2,2,4,cyan);
        }
        if(front)
        {
            for(int i=2;i<16;i+=4)
            {
                var p=ArcPoint(i);
                R(p.X-3,p.Y-6,6,11,ink);
                R(p.X-2,p.Y-5,4,8,white);
                R(p.X-2,p.Y-3,4,3,lamp);
            }
        }
    }

    private void MetroPad(int tier,int family)
    {
        var ink=_metro.Ink;
        var metal=_metro.Shade;
        var white=_metro.Wall;
        var amber=_metro.Glass;
        Oval(0,-1,23,7,ink); Oval(0,-3,22,6,metal);
        Oval(0,-4,18,5,amber); Oval(0,-4,15,4,ink);
        if(tier>=2)
        {
            R(12,-31,5,27,ink); R(13,-31,2,26,white);
            for (int k=0;k<4;k++) R(11,-27+k*6,7,2,metal);
            R(12,-34,4,4,amber);
        }
        if(tier==3)
        {
            R(-19,-44,7,41,ink); R(-18,-43,2,38,amber);
            R(-19,-46,24,4,ink); R(-19,-45,23,2,amber);
            for(int k=0;k<4;k++)
            {
                L(-18,-41+k*8,-13,-34+k*8,white,1.5f);
                R(-19,-34+k*8,7,1,metal);
            }
            R(-16,-50,2,5,amber);
        }
        // A vertical shuttle climbs to the transfer deck and lands back at this pad.
        float t=Math.Clamp((.5f+.5f*MathF.Sin(.48f*_time)-.22f)/.78f,0,1);
        float y=-5-(17+17*tier)*t*t*(3-2*t);
        if(t>.01f)
        {
            float jet=(_quiet?10:10+1.6f*MathF.Sin(_time*8))*Math.Min(1,t*5);
            Q(amber,new(-4,y-1),new(4,y-1),new(0,y+jet));
            Q(Tone(0xfffbdc),new(-2,y-2),new(2,y-2),new(0,y+jet*.65f));
            Oval(0,y+jet*.36f,7,jet,Tone(0xffc43d,.19f));
        }
        Q(ink,new(-6,y),new(-6,y-22),new(-3,y-31),new(0,y-35),new(4,y-30),new(6,y-23),new(6,y));
        Q(white,new(-5,y-6),new(-5,y-23),new(0,y-33),new(4,y-24),new(4,y-6));
        R(2,y-23,3,18,metal);
        R(-5,y-23,10,4,ink); R(-4,y-23,6,2,_metro.Sign);
        R(-5,y-10,10,2,amber);
        for(int i=-1;i<=1;i+=2)
        {
            if(tier==3) { R(i*6-2,y-21,4,17,metal); R(i*6-1,y-20,2,15,white); }
            Q(ink,new(i*5,y-15),new(i*11,y-5),new(i*11,y),new(i*5,y-3));
            L(i*6,y-12,i*10,y-4,white,2);
        }
        if(family==1) { R(-4,y-16,8,5,amber); R(-1,y-31,2,6,amber); }
        else if(family==2) { L(-4,y-18,0,y-12,_metro.Sign,2); L(4,y-18,0,y-12,_metro.Sign,2); }
        else R(-1,y-19,2,14,amber);
        R(-4,y-3,8,2,metal);
    }
}
