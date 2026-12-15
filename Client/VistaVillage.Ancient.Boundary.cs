using System;
using Godot;

public partial class VistaVillage
{
    // The perimeter follows the local culture of the town, even when one of its
    // preserved houses was built by another school of builders.
    private void AncientBoundary(int age,int family,bool front)
    {
        if(age==3)
        {
            if(family==1) BasaltRing(front);
            else VermilionCourt(front);
            return;
        }
        if(age==2)
        {
            if(family==1) PeacockArcade(front);
            else ObsidianPlinth(front);
            return;
        }
        for(int d=-1;d<=1;d+=2)
        {
            float x=(front?132:118)*d,y=front?78:-70;
            if(family==1)
            {
                // Bound reed frames and fishing nets strung between posts.
                int n=age==0?4:7;
                for(int j=0;j<n;j++)
                {
                    float a=x-9*d*j,b=y+(front?1:-1)*j;
                    R(a-1,b-12,2.5f,13,Dye(0x61402a));R(a-1,b-12,1,10,Dye(0xe3b867));
                    R(a-2,b-11,4,2,Dye(0x366e65));
                    if(j==0) continue;
                    L(a,b-9,a+9*d,b-9,Dye(0xbb8a47),2);
                    L(a,b-3,a+9*d,b-3,Dye(0xab874a));
                    for(int k=0;k<2;k++)
                    {
                        float c=a+4*k*d;
                        L(c,b-9,c+4*d,b-3,Dye(0xecd897));
                        L(c,b-3,c+4*d,b-9,Dye(0xd2c888));
                    }
                }
                if(age==1 && !front) AncientPennant(x,y-7,Dye(0x19ab9d),16);
            }
            else if(age==0)
            {
                // A serrated palisade of peeled logs behind the timber hall.
                int n=front?8:15;
                var ink=Dye(0x35282a);
                for(int j=0;j<n;j++)
                {
                    float a=x-4*d*j,b=y+(front?1:-1)*j*.55f;
                    float h=(front?7:13)+(j*7)%4;
                    R(a-2,b-h,4,h+1,ink);R(a-2,b-h,2.5f,h,Dye(0x905133));
                    Q(Dye(0xe4ab69),new(a-2,b-h),new(a,b-h-4),new(a+2,b-h));
                }
                L(x,y-5,x-4*d*(n-1),y-5+(front?1:-1)*(n-1)*.55f,Dye(0x583327),2);
                if(!front) AncientPennant(x,y-12,Dye(0xa02d23),17);
            }
            else
            {
                // A pierced plaster screen between stepped black coping stones.
                float a=d<0?x:x-59;
                float h=front?8:14;
                R(a,y-h,59,h,Dye(0x404452));R(a+1,y-h+2,57,h-4,Dye(0xfff4dc));
                R(a-2,y-h-1,63,2,Dye(0x273449));R(a-1,y-h-2,61,1,Dye(0x91a098));
                for(int k=0;k<=2;k++)
                {
                    float c=a+k*29;
                    R(c-3,y-h-4,6,h+4,Dye(0xbdbcae));R(c-3,y-h-4,4,h+2,Dye(0xfff4df));
                    R(c-5,y-h-5,10,2,Dye(0x2e3847));
                    if(!front && k!=2)
                    {
                        DrawCircle(new(c+14,y-h*.5f),4.5f,Dye(0x454650));
                        DrawCircle(new(c+14,y-h*.5f),3,Dye(0x9fa88e));
                        R(c+13,y-h*.5f-4,1,8,Dye(0x444351));
                    }
                }
            }
        }
    }

    private void AncientTorch(float x,float y,float size)
    {
        float flicker=_quiet?1:1+.11f*MathF.Sin(_time*6+x);
        float h=10*size*flicker;
        Oval(x,y-h*.47f,size*8,h,Tone(0xff7f21,.13f+(1-_light)*.24f));
        Q(Tone(0xf05417),new(x-4*size,y),new(x-3*size,y-h*.68f),new(x+size,y-h),new(x+4*size,y-2),new(x+2*size,y));
        Q(Tone(0xffc535),new(x-3*size,y),new(x+size,y-h*.71f),new(x+3*size,y));
        R(x-size,y-3*size,2*size,3*size,Tone(0xfff094));
        R(x-size*5,y,size*10,2,Dye(0x64302a));
        R(x-size*4,y,size*8,1,Dye(0xf39c47));
    }

    private void BasaltRing(bool front)
    {
        var edge=Dye(0x1a1b29); var rock=Dye(0x404456);
        var face=Dye(0x555968); var shine=Dye(0x9095a5);
        var copper=Dye(0xd87534);
        void Wall(float a,float b,float y,float h)
        {
            Q(Dye(0x231d29,.35f),new(a-3,y),new(b,y),new(b+7,y+6),new(a+2,y+6));
            R(a,y-h,b-a,h+1,edge); R(a,y-h+3,b-a,h-5,rock);
            R(a,y-h+3,b-a,2,face);R(a,y-h,b-a,1.5f,shine);
            for(float x=a;x<b-4;x+=9)
            {
                R(x,y-h-4,6,5,edge);R(x,y-h-4,5,4,face);R(x,y-h-4,5,1,shine);
                R(x+1,y-5,5,1,edge);
                if(((int)(x-a))%27!=0) continue;
                Q(edge,new(x-4,y+1),new(x-1,y-h+2),new(x+4,y-h+2),new(x+7,y+1));
                Q(face,new(x-3,y),new(x,y-h+3),new(x+2,y-h+3),new(x+2,y));
                R(x,y-h+5,2,4,copper);
            }
        }
        void Bastion(float x,float y,float h)
        {
            Q(edge,new(x-14,y+1),new(x-10,y-h),new(x+10,y-h),new(x+14,y+1));
            Q(face,new(x-12,y-1),new(x-9,y-h+1),new(x-4,y-h+1),new(x-6,y-1));
            Q(rock,new(x-6,y-1),new(x-4,y-h+1),new(x+5,y-h+1),new(x+7,y-1));
            L(x-11,y-2,x-8,y-h+4,shine,1.5f);
            R(x-12,y-h-2,24,7,edge);R(x-11,y-h-1,21,4,face);
            R(x-11,y-h,21,1.5f,copper);
            for(int j=-1;j<=1;j++)
            {
                R(x+j*7-3,y-h-7,6,6,edge);R(x+j*7-3,y-h-7,5,5,rock);
                R(x+j*7-3,y-h-7,5,2,shine);
            }
            R(x-4,y-h+6,8,h-9,edge);R(x-2,y-h+8,4,h-13,Tone(0xf07623));
            R(x-1,y-h+9,2,h-15,Tone(0xffdd63));
            R(x-13,y-3,26,3,edge);R(x-11,y-4,22,1.6f,face);
            AncientTorch(x,y-h-7,h>25?1.35f:.85f);
        }
        if(!front)
        {
            Wall(-132,132,-75,21);
            Bastion(-69,-75,30);Bastion(73,-75,30);
        }
        for(int dir=-1;dir<=1;dir+=2)
        {
            float x=dir*150, y=front?17:-77;
            R(x-7,y,15,front?60:63,edge);
            R(x-6,y,10,front?59:62,rock);R(x-5,y,4,front?59:62,face);
            for(int j=0;j<7;j++)
            {
                R(x-4,y+j*8,9,3,shine);R(x-3,y+1+j*8,9,3,rock);
            }
            if(!front)
            {
                Wall(dir<0?-151:122,dir<0?-122:151,-60,18);
                Bastion(dir*129,-68,36);Bastion(x,-10,22);
            }
            else
            {
                Bastion(x,39,20);
                Wall(dir<0?-149:17,dir<0?-17:149,86,12);
                Bastion(dir*140,85,26); Bastion(dir*18,93,23);
            }
        }
        if(!front) return;
        Q(edge,new(-12,71),new(12,71),new(12,87),new(0,79),new(-12,87));
        Q(face,new(-11,72),new(11,72),new(11,83),new(0,77),new(-11,83));
        R(-14,69,28,4,edge);R(-13,69,26,2,copper);
        Q(copper,new(-5,70),new(0,63),new(5,70),new(0,76));
        Q(edge,new(-2,70),new(0,67),new(2,70),new(0,73));
    }

    // Broad curved eaves, ceramic ridge and gilded end caps. x,y are the
    // projected ridge centreline and the low point of the eave.
    private void JadeRoof(float x,float y,float w,float h,bool inkRoof=false)
    {
        var shadow=Dye(0x192238);
        var tile=Dye(inkRoof?0x34404fu:0x176269u);
        var light=Dye(inkRoof?0x697684u:0x4aa39au);
        var gold=Dye(inkRoof?0xb4b8abu:0xffc865u);
        float tip=h*.44f;
        Q(shadow,new(x-w-2,y-tip-1),new(x-w*.6f,y-h*.44f),new(x-w*.36f,y-h),new(x+w*.36f,y-h),new(x+w*.6f,y-h*.44f),new(x+w+2,y-tip-1),new(x+w*.78f,y+1),new(x-w*.78f,y+1));
        Q(tile,new(x-w,y-tip),new(x-w*.59f,y-h*.34f),new(x-w*.33f,y-h+1),new(x+w*.33f,y-h+1),new(x+w*.59f,y-h*.34f),new(x+w,y-tip),new(x+w*.72f,y-1),new(x-w*.72f,y-1));
        for(int j=-3;j<=3;j++) L(x+j*w*.1f,y-h+1,x+j*w*.21f,y-1,j%2==0?light:shadow,1.3f);
        R(x-w*.41f,y-h-1,w*.82f,2,gold);
        R(x-w*.75f,y-1,w*1.5f,1.5f,gold);
        for(int k=-1;k<=1;k+=2)
        {
            L(x+k*w*.75f,y-1,x+k*(w+1),y-tip-1,gold,1.4f);
            R(x+k*(w+1)-1,y-tip-3,2,3,gold);
        }
    }

    private void SilkLantern(float x,float y)
    {
        R(x-1,y-5,2,12,Dye(0x5f2826));
        Oval(x,y,3,4,_light<.63f?Tone(0xff7127):Dye(0xf33119));
        R(x-1,y-3,1.5f,6,Dye(0xff9655));
        R(x-2,y-5,4,1.4f,Dye(0xfac959));R(x-2,y+3,4,1.4f,Dye(0xfac959));
        if (_light<.63f) Oval(x,y,6,7,Tone(0xff6f20,.18f));
    }

    private void VermilionCourt(bool front)
    {
        var dark=Dye(0x42282d);var red=Dye(0xb52e24);var gold=Dye(0xf8b551);
        var blue=Dye(0x17545d);var stone=Dye(0xefdbbc);
        void Wall(float a,float b,float y,float h)
        {
            R(a,y-h,b-a,h+1,dark); R(a,y-h+2,b-a,h-4,stone);
            R(a,y-h-2,b-a,5,blue);R(a,y-h,b-a,1,Dye(0x4e9992));
            R(a,y-h+3,b-a,2,red);
            for(float x=a+2;x<b-1;x+=9)
            {
                R(x,y-h-2,1.5f,4,Dye(0x419482));
                if(((int)(x-a-2))%27==0) {R(x,y-h+3,3,h-3,red);R(x,y-h+3,1,h-4,gold);}
            }
        }
        void Tower(float x,float y,bool large)
        {
            float w=large?13:10;
            R(x-w,y-13,2*w,14,dark); R(x-w+1,y-12,2*w-2,11,stone);R(x+w-7,y-12,6,11,Dye(0xb79884));
            R(x-w-1,y-14,2*w+2,4,red);R(x-w-1,y-14,2*w+2,1,gold);
            int floors=large?2:1;
            for(int j=0;j<floors;j++)
            {
                float h=y-13-12*j;
                R(x-w+2,h-11,2*w-4,11,red); R(x-w+3,h-9,2*w-6,6,dark);
                for(int i=-1;i<=1;i++) R(x+i*5-1,h-9,2,7,_light<.6f?Tone(0xffce7c):gold);
                JadeRoof(x,h-9,w+3,8);
            }
            SilkLantern(x-w+1,y-18); SilkLantern(x+w-1,y-18);
        }
        if(!front) Wall(-137,137,-75,13);
        for(int d=-1;d<=1;d+=2)
        {
            float x=150*d, y=front?20:-76;
            R(x-6,y,12,front?64:65,dark);R(x-5,y,8,front?64:65,stone);
            R(x-5,y,5,front?64:65,blue);
            for(int i=0;i<11;i++) R(x-5,y+i*6,5,1.4f,Dye(0x4b9c91));
            if(!front)
            {
                Wall(d<0?-150:128,d<0?-128:150,-66,11);
                Tower(d*135,-67,true); Tower(x,-8,false);
            }
            else
            {
                Tower(x,39,false);
                Wall(d<0?-142:17,d<0?-17:142,89,10);
                Tower(d*139,87,true);
            }
        }
        if(!front) return;
        for(int d=-1;d<=1;d+=2)
        {
            R(d*14-4,71,8,24,dark);R(d*14-3,71,6,23,red);R(d*14-3,73,2,21,gold);
            R(d*14-5,92,10,4,Dye(0x948880));
        }
        R(-20,71,40,5,dark);R(-20,72,40,2,red);R(-18,72,36,1,gold);
        R(-12,62,24,9,red);R(-10,63,20,7,dark);
        for(int i=-2;i<=2;i++) R(i*4-1,64,2,5,gold);
        JadeRoof(0,72,24,9);JadeRoof(0,62,17,10);
        SilkLantern(-17,80); SilkLantern(17,80);
    }
    private void PeacockArcade(bool front)
    {
        var cool=Dye(0x006779);var blue=Dye(0x06baaf);
        var sand=Dye(0xffdb91);var shadow=Dye(0x975a3e);
        void Spire(float x,float y,float h)
        {
            R(x-6,y-h,12,h,shadow);R(x-5,y-h,7,h,sand);
            for(int j=0;j<2;j++)
            {
                float a=y-h+j*h*.42f;
                R(x-8,a,16,4,cool);R(x-7,a,14,1.5f,blue);
                R(x-2,a+6,3,5,Dye(0x3f4055));
            }
            AncientDome(x,y-h-6,6,cool,blue);
            R(x-7,y-3,14,3,Dye(0xc88b56));
        }
        if(front)
        {
            for(int d=-1;d<=1;d+=2)
            {
                Spire(d*141,75,21);
                R(d*141-12,74,24,3,shadow);R(d*141-12,72,24,2,sand);
            }
            return;
        }
        for(int i=0;i<8;i++)
        {
            float x=i*34-136;
            R(x-4,-91,8,20,shadow);R(x-3,-91,5,19,sand);
            Q(sand,new(x,-96),new(x+34,-96),new(x+34,-75),new(x+28,-82),new(x+25,-87),new(x+17,-92),new(x+9,-87),new(x+6,-82),new(x,-75));
            R(x,-98,34,4,cool); R(x,-97,34,1,blue);
            R(x-5,-86,10,3,cool);
            if(i%2==1) AncientDome(x,-98,10,cool,blue);
        }
        Spire(-137,-71,34);Spire(137,-71,34);
    }

    private void ObsidianPlinth(bool front)
    {
        var ink=Dye(0x241c2c);var stone=Dye(0x463544);var scarlet=Dye(0xb32a23);var gold=Dye(0xffad41);
        for(int d=-1;d<=1;d+=2)
        {
            float x=d*139,y=front?80:-73;
            if(!front)
            {
                float a=d<0?-141:0;
                R(a,-90,141,17,ink);R(a,-89,141,4,scarlet);
                for(int i=0;i<10;i++)
                {
                    float c=a+i*14;
                    R(c,-84,12,8,stone);R(c+2,-83,8,5,gold);R(c+3,-81,5,3,stone);
                    if(i%2==0){ R(c,-94,10,4,ink);R(c,-94,10,1,gold); }
                }
            }
            for(int k=0;k<3;k++)
            {
                float w=18-k*4;
                R(x-w,y-k*6-6,w*2,7,ink);R(x-w,y-k*6-6,w*2,2,scarlet);
            }
            Q(ink,new(x-8,y-18),new(x-3,y-39),new(x+3,y-39),new(x+8,y-18));
            R(x-2,y-36,4,16,scarlet);R(x-5,y-31,10,3,gold);
            AncientTorch(x,y-38,1.2f);
        }
    }

    private void LocalTradeHall(int age,int family,int tier)
    {
        var dark=Dye(0x47322a); var light=Dye(0xffdd84);
        var material=Dye(age==3 && family==1?0x474658u:family==1?0x00838au:age==2?0x942722u:0xcb3b26u);
        Oval(3,1,21,5,Dye(0x3b2f2a,.38f));
        float w=10+3*tier,h=13+3*tier;
        R(-w,-h,3,h+1,dark);R(w-3,-h,3,h+1,dark);
        if(age==2 && family==1)
        {
            AncientDome(0,-h-4,9,material,Dye(0x32e3c7));
            R(-w-2,-h-1,w*2+4,4,material);
            for(int i=-2;i<=2;i++) Q(i%2==0?light:material,new(i*5-2,-h+3),new(i*5+2,-h+3),new(i*5,-h+7));
        }
        else if((family==2 && age!=2) || age==1)
        {
            JadeRoof(0,-h,w+4,9,age==1 && family==2);
            SilkLantern(1-w,-h+5); SilkLantern(w-1,-h+5);
            if(tier==3) JadeRoof(0,-h-7,w-1,8,age==1 && family==2);
        }
        else
        {
            for(int j=0;j<tier+1;j++)
            {
                R(-w-3+j*3,-h-j*4,2*w+6-j*6,5,material);
                R(-w-3+j*3,-h-j*4,2*w+6-j*6,1,light);
            }
            AncientTorch(0,-h-tier*4,.8f);
        }
        R(-w,-8,2*w,9,dark); R(-w+1,-6,2*w-2,5,material);
        for(int i=0;i<5;i++)
        {
            float a=-w+3+i*(w*2-6)/4;
            R(a-2,-11,4,4,Dye(i%2==0?0xff7434u:0xf7d341u)); R(a-1,-12,2,1,light);
        }
        if(tier>1) {R(-w-5,-5,9,6,dark);R(-w-4,-6,7,5,light);}
    }

    private void AncientWheel(int family,int tier)
    {
        bool black=family==2;
        var ink=Dye(0x382d31);var wood=Dye(0xa66232);var gold=Dye(0xf7bf65);
        float h=13+tier*5;
        R(-16,-h,30,h+1,ink);R(-15,-h+1,28,h-2,Dye(black?0xfff5dau:0xbd8d4bu));
        R(4,-h+1,9,h-2,Dye(black?0x989796u:0x6c4b36u));
        for(int j=0;j<tier;j++)
        {
            R(-12,-h+3+j*7,6,5,ink); R(-11,-h+4+j*7,4,3,AncientGlass);
        }
        JadeRoof(-1,-h,18,8,black);
        if(tier==3) { R(-9,-h-13,14,7,wood);JadeRoof(-2,-h-12,11,6,black); }
        R(-8,0,34,5,Dye(0x16697d));R(-5,1,27,2,Dye(0x5ed5c4));
        float r=8+tier*1.6f,x=9,y=2-r;
        DrawCircle(new(x,y),r+1,ink);DrawCircle(new(x,y),r,wood);DrawCircle(new(x,y),r-2,Dye(0x413736));
        for(int j=0;j<10;j++)
        {
            float a=j*MathF.Tau/10+_time*.85f;
            float u=x+r*MathF.Cos(a), v=y+r*MathF.Sin(a);
            L(x,y,u,v,gold,1.3f); R(u-2,v-2,4,4,wood);R(u-2,v-2,3,1.5f,gold);
        }
        DrawCircle(new(x,y),3,ink); DrawCircle(new(x,y),1.8f,gold);
        if(!_quiet)for(int j=0;j<5;j++)
        {
            float t=(_time*1.5f+j*.2f)%1;
            R(x-3-t*9,2-t*(1-t)*14,1.7f,2,Dye(0xc4feef));
        }
    }

    private void AncientCraft(Town t,Vector2 pos,float size,int family,int tier)
    {
        var dark=Dye(0x22212b); var gold=Dye(0xffc44b);
        Oval(2,1,22,5,Dye(0x2c2824,.4f));
        if(family==1)
        {
            for(int j=0;j<tier;j++)
            {
                float x=-12+j*10,h=33+tier*4-j*6;
                R(x-4,-h,8,h,dark); R(x-3,-h,4,h,Dye(0x585765));R(x-5,-h-1,10,4,Dye(0xb8622f));
                R(x-5,-h,10,1,gold);
                Plume(t.Point(pos)+new Vector2(x,-h)*size*t.Scale,.63f*size,true);Local(t,pos,size);
            }
            Q(dark,new(-19,1),new(-13,-22),new(11,-22),new(18,1));
            Q(Dye(0x545562),new(-17,-1),new(-12,-20),new(8,-20),new(13,-1));
            R(-15,-19,29,3,Dye(0xb96939)); R(-19,-3,37,4,dark);
            DrawCircle(new(-3,-8),8,dark);R(-11,-8,16,7,dark);
            AncientTorch(-3,-2,1.3f);
        }
        else
        {
            var red=Dye(0xb72a23);
            for(int d=-1;d<=1;d+=2)
            {
                R(d*11-2,-26,5,27,dark);R(d*11-1,-25,3,25,red);
                R(d*11-4,-4,9,5,Dye(0xcebc98));
            }
            R(-15,-25,30,4,dark);R(-14,-24,28,2,red);
            R(-1,-23,2,7,dark);
            Oval(0,-15,5,6,Dye(0xc08335));R(-5,-15,10,8,Dye(0xc08335));R(-7,-8,14,3,dark);
            R(-6,-9,12,2,gold);R(-4,-17,3,7,gold);
            for(int j=0;j<tier;j++)
            {
                float y=-22-j*9;
                if(j>0) R(-10+j,y,20-j*2,7,red);
                JadeRoof(0,y,18-j*3,8);
            }
            SilkLantern(14,-15);SilkLantern(-14,-15);
        }
    }

    private void CulturePlaza(int age,int family,int tier)
    {
        if(age==0 || family==0)
        {
            AncientPlaza(age);
            AncientSquare(age,tier,family,Dye(age==2?0x185ca9u:0xd74529u));
            return;
        }
        var red=Dye(0xbc3222);var gold=Dye(0xffc856);var ink=Dye(0x322b39);
        bool brazier=age==2 && family==2 || age==3 && family==1;
        Oval(1,0,12,4,Dye(0x33272a,.46f));
        if(brazier)
        {
            for(int j=0;j<tier;j++)
            {
                R(-11+j*2,-j*3-3,22-j*4,4,ink);
                R(-11+j*2,-j*3-3,22-j*4,1.5f,age==2?red:gold);
            }
            AncientTorch(0,-tier*3,tier*.36f+.62f);return;
        }
        Oval(0,-2,10,4,ink); R(-10,-5,20,4,Dye(0xc29970));
        Oval(0,-5,10,4,Dye(0xf0deb2)); Oval(0,-5,8,3,Dye(0x16a9b0));
        if(age==2)
        {
            for(int i=0;i<tier;i++)
            {
                R(-1,-13-6*i,3,7,gold);Oval(0,-12-6*i,6-i,2,Dye(0x137e88));
                L(4-i,-12-6*i,6-i,-6-i*6,Dye(0x8ff3f7),1.6f);
                L(-4+i,-12-6*i,-6+i,-6-i*6,Dye(0x8ff3f7),1.6f);
            }
            return;
        }
        R(-9,-16,2,12,red); R(7,-16,2,12,red);R(-9,-14,18,2,ink);R(0,-13,1,7,ink);
        JadeRoof(0,-15,12,6,age==1 && family==2);
        if(tier>=2) { SilkLantern(-10,-10);SilkLantern(10,-10); }
        if(tier==3) JadeRoof(0,-20,8,6,age==1 && family==2);
    }

    private void CultureRack(int lot,int family,int tier)
    {
        bool woven=family==1;
        var wood=Dye(woven?0x785028u:0x482424u);
        var rope=Dye(woven?0xf6dc8bu:0xbd7d49u);
        var shade=Dye(woven?0x6ba348u:0x2b574cu);
        float h=13+tier*3;
        Oval(3,1,17,4,Dye(0x393123,.38f));
        R(-13,-h,3,h+2,wood);R(10,-h,3,h+2,wood);
        R(-14,-h,28,3,wood); R(-14,-h,25,1,rope);
        if(woven)
        {
            for(int j=-2;j<=2;j++)
            {
                float x=j*4;
                L(x-2,-h+2,x+2,-5,rope);
                L(x+2,-h+2,x-2,-5,rope);
                if(lot==-3)
                {
                    Oval(x,-h*.57f,2,4,Dye(j%2==0?0x46b99du:0xf79749u));
                    R(x-1,-h*.57f+1,1,1,wood);
                }
            }
            L(-10,-5,10,-5,wood,1.7f);
        }
        else
        {
            for(int j=0;j<(lot==-2?4:2);j++)
            {
                R(-14,-4-j*3,29,3,wood); R(-14,-4-j*3,3,3,rope); R(-9,-4-j*3,20,1,rope);
            }
            if(lot!=-2) for(int j=-1;j<=1;j++)
            {
                float x=j*6;
                R(x-1,-h+1,2,6,rope);R(x-2,-h+5,4,7,Dye(lot==-3?0xcf5126u:0xd3904au));
            }
        }
        if(tier==1 && lot==-3) return;
        Q(wood,new(-17,-h),new(-8,-h-8),new(8,-h-8),new(17,-h));
        Q(shade,new(-15,-h-1),new(-8,-h-7),new(8,-h-7),new(15,-h-1));
        for(int j=-2;j<=2;j++) L(j*3,-h-7,j*5,-h-1,rope,1.4f);
    }
}
