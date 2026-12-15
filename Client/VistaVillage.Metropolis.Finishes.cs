using Godot;

public partial class VistaVillage
{
    // Daylight and the two night-light circuits are applied to structural elements,
    // so foliage, glass, stucco and luminous panels remain separate materials.
    private readonly record struct MetroFinish(Color Ink, Color Shade, Color Wall,
        Color Rim, Color Roof, Color Glass, Color Sign, Color Leaf, int Family);
    private MetroFinish _metro;

    private MetroFinish MetroStyle(int age,int family)
    {
        MetroFinish Finish(uint ink,uint shade,uint wall,uint rim,uint roof,
            uint day,uint night,uint sign,uint neon,uint leaf) =>
            new(Dye(ink),Dye(shade),Dye(wall),Dye(rim),Dye(roof),
                MetroLamp(day,night),MetroLamp(sign,neon),Dye(leaf),family);
        return (age,family) switch
        {
            (4,0)=>Finish(0x472430,0x79413b,0xb84b2e,0xfda664,0x534b58,0xf7c66b,0xffad3d,0xcb3e2a,0xffbd54,0x6e963a),
            (4,1)=>Finish(0x191921,0x2b2a32,0x494753,0x958e87,0x28242b,0xe16a2b,0xff912e,0xff9d27,0xffda4e,0xa7843c),
            (4,2)=>Finish(0x314340,0x88735a,0xffe4b2,0xfff8d7,0x28736a,0x487775,0xffdb82,0xce7940,0xffc070,0x58946c),
            (5,0)=>Finish(0x132d49,0x244f75,0x8eafcf,0xdff5fd,0x648caa,0x278cc9,0x79e1ff,0x98e4ff,0xe5f9ff,0x66965c),
            (5,1)=>Finish(0x532d32,0xa14c3c,0xd46a4b,0xffe1ab,0xbf5035,0x5b4546,0xffba54,0xf8af69,0xffdd89,0x67a94d),
            (5,2)=>Finish(0x160e29,0x291d47,0x482e6b,0x825aaf,0x301e56,0x67d8f3,0x4cffff,0xfa4998,0xff60ca,0xc968d3),
            (6,0)=>Finish(0x134c4d,0x22867d,0xdaf3dc,0xffffea,0x58bfa1,0x139582,0x5df5b8,0xc6ffb0,0xceff86,0x78c755),
            (6,1)=>Finish(0x0d2729,0x18302f,0x28504a,0xcb8445,0x805639,0x409069,0x87eb61,0xffbd55,0xffd77a,0x6fb44b),
            (6,2)=>Finish(0x382e69,0x534d95,0x9586cb,0xf4eaff,0x7051ab,0x70c9ef,0x68edff,0xd4a1ff,0xf1b8ff,0xba87e3),
            (7,0)=>Finish(0x0c0e19,0x232330,0x36313a,0xe4aa52,0x51413c,0xffbe38,0xffdf68,0xffe295,0xffeea0,0xbb7f31),
            (7,1)=>Finish(0x452532,0x872637,0xfff2dc,0xfffdf3,0xb42d47,0xe83840,0xff7062,0xff9268,0xffbc70,0xc73252),
            _    =>Finish(0x1b103a,0x342264,0x6445a0,0xbba5ff,0x442b7e,0x27e2c6,0x7fffdf,0xf184ff,0xffa4f7,0x6187ff)
        };
    }

    // A foundry's workers live in cast-iron framed tenements, or in arcaded
    // limestone courts under copper mansards. Warehouses keep the same language.
    private void MetroWorks(int lot,int tier,int seed,int form)
    {
        var p=_metro;
        bool furnace=p.Family==1, mill=lot==-6, depot=lot==-2, shop=lot==-4;
        float w=lot<0?18:11+tier+(seed>>6)%3;
        float h=lot<0?14+6*tier:10+8*tier+seed%6;
        if(mill) { MetroStack(w-7,h+18+tier*4); if(tier==3) MetroStack(-w+5,h+16); }
        float right=w+5;
        Q(p.Ink,new(w,1),new(right,-3),new(right,-h-5),new(w,-h));
        Q(p.Shade,new(w,0),new(right-1,-3),new(right-1,-h-4),new(w,1-h));
        R(-w,-h,w*2,h+1,p.Ink);
        R(1-w,1-h,2*w-2,h-2,p.Wall);
        if(furnace)
        {
            float shift=form%2==0 ? 4:-5;
            Q(p.Ink,new(-w-1,-h),new(6-w,-h-6),new(w+6,-h-6),new(w,-h));
            Q(p.Rim,new(-w,-h),new(7-w,-h-5),new(w+3,-h-5),new(w-2,-h));
            R(shift-7,-h-10,14,9,p.Ink);
            R(shift-6,-h-9,12,7,p.Wall);
            for(int i=0;i<3;i++) R(shift-5,-h-8+2*i,9,1,p.Ink);
            if(form%3!=0||lot<0)
            {
                R(-w+2,-h-12,4,h+11,p.Ink);
                R(-w+3,-h-11,1,h+9,p.Rim);
                R(-w+1,-h-13,6,2,p.Sign);
            }
            R(-w-1,-h,w*2+2,3,p.Ink);
            for(float y=5-h;y<-6;y+=8)
            {
                R(6-w,y,w*2-9,6,p.Ink);
                R(7-w,y+1,w*2-11,2,p.Glass);
                for(float x=10-w;x<w-4;x+=5) R(x,y,1.5f,6,p.Shade);
                R(6-w,y+5,w*2-9,1,p.Rim);
            }
            int side=(seed&1)==0?1:-1;
            float lo=side*w-5;
            R(lo,-h-3,9,h+3,p.Ink);
            for(int i=0;i<tier;i++)
            {
                float y=-h+9*i;
                L(lo,y,lo+8,y+8,p.Rim,1.5f); L(lo+8,y,lo,y+8,p.Rim,1.3f);
                R(lo,y+8,9,1.5f,p.Shade);
            }
            R(lo,-7,9,3,p.Sign);
            R(-w-1,-3,2*w+2,4,p.Ink);
            if(tier>=2)
            {
                R(3-w,-h-3,2*w-6,2,p.Sign);
                for(int i=0;i<tier;i++) R(w-4-i*5,-h-8,2,7,p.Ink);
            }
        }
        else
        {
            // Oxidised copper is broad on the roof, warm ivory on the projecting bays.
            float pitch=7+(form%3)*3;
            Q(p.Ink,new(-w-3,1-h),new(6-w,-h-pitch),new(w-4,-h-pitch),new(w+3,1-h));
            Q(p.Roof,new(-w-1,-h),new(7-w,1-h-pitch),new(w-5,1-h-pitch),new(w+1,-h));
            L(6-w,-h-pitch,w-4,-h-pitch,p.Sign,2);
            L(-w-2,-h,6-w,-h-pitch,p.Rim,1.6f);
            for(int i=0;i<tier;i++)
            {
                float x=(i-(tier-1)*.5f)*7;
                R(x-3,-h-5,6,5,p.Rim); R(x-2,-h-4,4,4,p.Glass);
                Q(p.Ink,new(x-4,-h-5),new(x,-h-9),new(x+4,-h-5));
            }
            if(mill || form%2==0)
            {
                float px=-w+3;
                R(px-4,-h-11,8,h+12,p.Shade);R(px-3,-h-10,6,h+10,p.Rim);
                Q(p.Roof,new(px-6,-h-9),new(px,-h-20),new(px+6,-h-9));
                R(px-1,-h-21,2,3,p.Sign);
                R(px-1,-h-6,3,8,p.Glass);
            }
            for(float y=6-h;y<-6;y+=9)
            {
                for(int x=-1;x<=1;x++)
                {
                    float u=x*(w-4)*.78f;
                    DrawCircle(new(u,y),2.5f,p.Ink);
                    R(u-2.5f,y,5,4,p.Ink); R(u-1.5f,y-1,3,5,p.Glass);
                    R(u-3.5f,y+4,7,1.5f,p.Rim);
                }
            }
            R(-w-2,-h,2*w+4,2,p.Rim);
            R(-w+1,-5,2*w-2,5,p.Shade);
            if (tier>=2) { R(-w,-12,2*w,2,p.Sign); R(-w,-11,2*w,2,p.Rim); }
        }
        if(shop || mill || depot)
        {
            R(-14,-11,28,12,p.Ink);
            R(-16,-13,32,3,p.Roof);
            for(int j=-1;j<=1;j++)
            {
                R(j*9-3,-9,6,8,shop?p.Glass:p.Shade);
                R(j*9-3,-9,6,2,p.Sign);
            }
            if(mill) {R(-5,-8,10,8,p.Glass);R(-3,-5,6,5,p.Sign);}
            if(depot) {R(7,-6,10,7,p.Sign);R(12,-6,2,7,p.Ink);}
            if(shop) for(int i=-3;i<=3;i++) R(i*4-2,-13,4,5,i%2==0?p.Sign:p.Rim);
        }
        else
        {
            R(-4,-8,8,9,p.Ink); R(-2,-7,4,7,p.Glass); R(-5,-9,10,2,p.Sign);
        }
    }

    private void MetroPlanter(float x,float y,float w,int key)
    {
        var p=_metro;
        R(x,y,w,3,p.Shade); R(x,y,w,1.5f,p.Rim);
        for(int i=0;i<4;i++)
        {
            float u=x+i*w*.24f;
            int h=2+Hash(key+i)%4;
            R(u,y-h,w*.26f,h,Dye(0x2d643e));
            R(u,y-h-1,w*.21f,3,p.Leaf);
            if(i%2==0) R(u+1,y-h-2,2,2,Dye(0xffd168));
        }
    }

    private void MetroTerracotta(int lot,int tier,int form,int seed,bool back)
    {
        var p=_metro;
        float h=13+tier*10+seed%8+(back?4*tier:0),w=13+tier;
        int sign=form%2==0?1:-1;
        if(lot==-4) {h=13+tier*7;w=18;}
        for(int i=0;i<=tier;i++)
        {
            float a=i/(float)tier;
            float half=w*(.55f+.45f*a),x=(w-half)*sign, y=-h+10*i;
            float l=x-half,r=x+half;
            Q(p.Ink,new(r,1),new(r+6,-3),new(r+6,y-4),new(r,y));
            Q(p.Shade,new(r,0),new(r+5,-3),new(r+5,y-3),new(r,y+1));
            R(l-1,y,half*2+2,-y+1,p.Ink); R(l,y+1,half*2,-y-2,p.Wall);
            Q(p.Rim,new(l-1,y),new(l+5,y-5),new(r+6,y-5),new(r+1,y));
            Q(p.Roof,new(l+2,y-1),new(l+6,y-4),new(r+3,y-4),new(r-1,y-1));
            for(float row=y+2;row<-6;row+=9)
            {
                R(l+2,row,2*half-4,6,p.Ink);
                for(float k=l+3;k<r-3;k+=5) R(k,row+1,3,4,p.Glass);
                R(l-1,row+6,half*2+2,2,p.Rim);
                if(i<tier)break;
            }
            if(i>0 || form%3!=0) MetroPlanter(sign>0?l:r-10,y-1,10,seed+i);
        }
        if(form%3==0) {R(-5,-h-12,9,8,p.Roof); R(-6,-h-13,11,2,p.Rim);}
        R(-7,-9,14,10,p.Ink); R(-4,-7,8,7,p.Glass); R(-9,-10,18,3,p.Sign);
        if(lot==-4) MetroShopfront(5,tier,form,p.Roof);
    }

    private void MetroNeon(int lot,int tier,int form,int seed,bool back)
    {
        var p=_metro;
        float h=14+13*tier+seed%12+(back?6*tier:0);
        if(lot==-4) h=19+8*tier;
        float x=form%2==0 ? 5:-5;
        MetroBlock(x,16+tier,h,seed,true);
        MetroBlock(-x*1.8f,13+tier,h*(.56f+form%3*.1f),seed+2,false);
        R(x-7,-h-1,2,h,p.Sign); R(x+5,-h,1.4f,h,p.Glass);
        if(form%3==0)
        {
            Q(p.Ink,new(x-9,-h),new(x+6,-h-18),new(x+8,-h));
            L(x-9,-h,x+6,-h-18,p.Glass,2);
        }
        else
        {
            R(x-3,-h-13,7,10,p.Shade); R(x-2,-h-11,2,7,p.Sign);
            R(x+2,-h-16,1.5f,13,p.Glass);
        }
        for(int i=0;i<tier;i++)
        {
            float y=-h*.5f+i*7;
            R(-16,y,32,4,p.Ink); R(-16,y+1,31,1.5f,i%2==0?p.Sign:p.Glass);
        }
        float side=-x*2.8f;
        R(side-4,-h*.72f,8,18,p.Ink);
        R(side-3,-h*.72f+1,6,16,p.Sign);
        for(int i=0;i<3;i++) R(side-1.5f,-h*.72f+3+4*i,3,2,p.Ink);
        R(-11,-9,22,9,p.Shade); R(-10,-8,20,2,p.Glass);
        R(-3,-6,6,6,p.Sign);
        if(lot==-4) MetroShopfront(5,tier,form,p.Sign);
    }

    // Greenhouses and orchard terraces sit below the spiral canopy. The circular
    // roof has its own glazing bars, while the orchard wings have walkable ledges.
    private void MetroGlassGarden(float x,float w,int tier,int kind)
    {
        var p=_metro;
        float h=kind==0 ? 6+tier*6 : 10+tier*9;
        R(x-w,-h,2*w,h+1,p.Ink);
        R(x-w+2,-h+1,w*2-4,h-3,p.Wall);
        for(int k=0;k<tier;k++)
        {
            float y=-h+k*(h-1)/tier;
            if(kind==1)
            {
                float half=w*(.72f+.28f*(k+1)/tier);
                Oval(x,y+2,half+2,4,p.Ink);
                Oval(x,y,half+2,4,p.Rim);
                Oval(x,y-1,half,3,p.Shade);
            }
            else
            {
                R(x-w-1,y,w*2+2,3,p.Rim);
                if(kind==2) MetroPlanter(x-w+1+(k%2)*w,y,w-1,k+1);
            }
            for(int j=-1;j<=1;j++)
                R(x+j*w*.54f-2,y+4,4,kind==0?3:4,p.Glass);
        }
        if(kind==0)
        {
            Oval(x,-h,w+1,w*.75f,p.Ink);
            Oval(x,-h,w,w*.67f,p.Glass);
            for(int j=-1;j<=1;j++)
                L(x,-h-w*.64f,x+j*w*.64f,-h,p.Rim,1.6f);
            R(x-w,-h,w*2,w*.68f,p.Shade);
            R(x-w-1,-h,2*w+2,2,p.Sign);
        }
        else if(kind==1)
        {
            R(x-3,-h-9,6,8,p.Rim); Oval(x,-h-9,8,4,p.Ink);
            Oval(x,-h-10,7,3,p.Leaf); R(x-3,-h-13,5,2,p.Glass);
        }
        else
        {
            R(x+w-7,-h-8,5,8,p.Shade); R(x+w-7,-h-8,2,7,p.Sign);
        }
        R(x-4,-8,8,9,p.Ink); R(x-2,-7,4,7,p.Sign);
        R(x-6,-9,12,2,p.Rim);
    }

    private void MetroSolarResidence(int lot,int tier,int form,int seed,bool back)
    {
        var p=_metro;
        float h=18+13*tier+seed%12+(back?6*tier:0);
        float w=10+tier+(seed>>5)%3;
        if(lot<0) { h=22+tier*7;w=17; }
        int outline=(seed>>8)%4;
        if(lot>=0 && outline==1)
        {
            // A lower passenger pier connects directly to its tower.
            float x=form%2==0 ? -12:12;
            R(x-4,-h*.65f,9,h*.65f,p.Ink);
            R(x-3,-h*.63f,6,h*.6f,p.Wall);
            R(x-1,-h*.72f,2,h*.55f,p.Glass);
            for(int k=0;k<tier;k++)
            {
                float py=-h*.58f+k*7;
                Oval(x,py,7,3,p.Ink); Oval(x,py-1,6,2,p.Rim);
            }
        }
        if(p.Family==0)
        {
            // A polished obsidian shaft carries one sun disc per construction phase.
            Q(p.Ink,new(-w,-2),new(-6,-h),new(6,-h),new(w,-2));
            Q(p.Wall,new(-w+3,-3),new(-4,-h+3),new(-1,-h+1),new(-1,-3));
            L(-5,-h,-w+2,-4,p.Rim,2);L(5,-h,w-2,-4,p.Roof,2);
            if(form%2==0)
            {
                Q(p.Rim,new(-6,-h+1),new(0,-h-12),new(6,-h+1));
                Q(p.Shade,new(0,-h-11),new(6,-h+1),new(0,-h+1));
            }
            else {R(-4,-h-8,2,9,p.Glass);R(2,-h-8,2,9,p.Glass);}
            for(int i=0;i<tier;i++)
            {
                float y=-h*.72f+11*i,r=w+1+(form+i)%4;
                Oval(0,y+2,r,4,p.Ink); Oval(0,y,r,4,p.Rim); Oval(0,y-1,r-2,3,p.Shade);
                R(-r+4,y+2,2*r-8,1.5f,p.Sign);
                R(-5,y-4,10,5,p.Ink); R(-1,y-4,2,5,p.Glass);
            }
            R(-1,-h+2,2,h-5,p.Glass);
            if(form%3==0) { DrawCircle(new(0,-h),6,p.Rim); DrawCircle(new(0,-h),4,p.Ink); }
        }
        else if(p.Family==1 && (lot<0 || lot%3==0 || lot%4==1))
        {
            // Broad maintenance hangars have short split fins rather than a rocket spire.
            float top=10+7*tier+seed%5;
            float wide=w+2;
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*wide;
                Q(p.Ink,new(x-side*6,-4),new(x+side*3,-2),new(x+side*3,-top-8),new(x-side*6,-top+3));
                Q(p.Roof,new(x-side*4,-4),new(x+side*2,-3),new(x+side*2,-top-5),new(x-side*4,-top+3));
                R(x,-top+2,2,top-7,p.Rim);
            }
            R(3-wide,-top,wide*2-6,top,p.Ink);
            R(4-wide,1-top,wide*2-8,top-2,p.Wall);
            Oval(0,-top,wide-3,5,p.Roof); Oval(0,-top-2,wide-5,3,p.Rim);
            for(int k=0;k<tier;k++)
            {
                float y=3-top+7*k;
                R(5-wide,y,wide*2-10,4,p.Shade);
                R(6-wide,y+1,wide*2-12,1.5f,p.Glass);
            }
        }
        else if(p.Family==1)
        {
            // Ceramic casings and red swept wings carry the launchport's markings.
            for(int i=-1;i<=1;i+=2)
            {
                float y=-h*(i==1 && form%2==1?.48f:.72f);
                Q(p.Ink,new(i*4,-3),new(i*(w+3),-6),new(i*(w+3),y),new(i*4,y-8));
                Q(p.Roof,new(i*4,-4),new(i*(w+1),-8),new(i*(w+2),y+1),new(i*4,y-5));
                L(i*6,y-4,i*(w+2),y+1,p.Rim,2);
                for(int j=0;j<tier;j++) L(i*5,y+5+j*6,i*(w+1),y+10+j*6,p.Wall,1.6f);
            }
            Q(p.Ink,new(-9,-1),new(-6,-h+3),new(3,-h-4),new(8,-h+4),new(9,-1));
            Q(p.Wall,new(-7,-2),new(-4,-h+4),new(3,-h),new(6,-h+4),new(6,-2));
            R(-4,-h+9,9,4,p.Ink);R(-2,-h+9,4,2,p.Glass);
            R(-5,-11,11,4,p.Roof);
            for(int i=0;i<tier;i++) R(-2,-h+16+6*i,3,4,p.Glass);
            if(form%3==1) R(3,-h-10,2,13,p.Glass);
        }
        else
        {
            for(int i=-1;i<=1;i+=2)
            {
                float x=i*w*.58f,y=-h*(i==1&&form%2==0?.78f:1);
                Q(p.Ink,new(x-7,-2),new(x-5,y+2),new(x,y-7),new(x+5,y+2),new(x+7,-2));
                R(x-4,y+3,8,-y-7,p.Wall);
                L(x,y-6,x+i*5,y+4,p.Sign,2);
                L(x+i*4,y+4,x+i*5,-6,p.Glass,1.8f);
                for(float a=y+6;a<-8;a+=7) R(x-3,a,5,2,p.Glass);
            }
            for(int i=0;i<tier;i++)
            {
                float y=-h*.67f+i*11;
                L(-w-3,y,w+3,y-4,p.Ink,6);
                L(-w-3,y,w+3,y-4,i%2==0?p.Sign:p.Glass,2);
            }
            if(form%3==0) { Oval(0,-h*.37f,w+5,3,p.Sign); Oval(0,-h*.37f-1,w+3,2,p.Shade); }
        }
        Oval(0,-2,w+4,4,p.Ink); Oval(0,-4,w+2,3,p.Wall);
        if(lot>=0 && outline==2)
        {
            MetroDome(-6,-10,10);
            R(-15,-10,18,2,p.Sign);
        }
        if(lot>=0 && outline==3)
        {
            R(-1,-h-14,2,18,p.Ink);
            Oval(0,-h+3,w,3,p.Ink); Oval(0,-h+1,w-2,2,p.Glass);
            R(-2,-h-15,4,3,p.Sign);
        }
        R(-6,-9,12,9,p.Ink);R(-4,-7,8,7,p.Glass);R(-1,-7,2,7,p.Ink);
        if(lot==-4) MetroShopfront(7,tier,form,p.Sign);
        if(lot==-2)
        {
            R(-12,-12,24,12,p.Ink);
            for(int k=-1;k<=1;k++)
            {
                R(k*7-3,-10,6,10,p.Wall); R(k*7-3,-9,6,2,p.Sign);
            }
        }
    }
}
