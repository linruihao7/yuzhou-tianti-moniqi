using System;
using Godot;

public partial class VistaVillage
{
    // Only the site determines the architectural vocabulary. variant is persisted
    // indirectly by the world seed and street address, never sampled per frame.
    private void AncientBuilding(Town t, int age, int lot, Vector2 pos, float size,
        int tier, int family, int variant)
    {
        Local(t,pos,size);
        bool main=lot==-1, store=lot==-2;
        var crest=Dye((age,family) switch {
            (0,1)=>0x008e81u, (0,2)=>0xaa3625u, (1,1)=>0x088582u, (1,2)=>0xc33221u,
            (2,0)=>0x1249abu, (2,1)=>0x0098a7u, (2,2)=>0xdf351au,
            (3,1)=>0xe37424u, (3,2)=>0xdd2822u, _=>t.Civ==0?0xd64324u:0xa72829u
        });
        var warm=Dye(t.Civ==0?0xfd8c37u:0xffc559u);
        if (lot==-5)
        {
            CulturePlaza(age,family,tier);
            return;
        }
        if (age==0)
        {
            if(lot< -1)
            {
                if(family==0) AncientCampRack(lot);
                else CultureRack(lot,family,tier);
                if(tier>1) AncientDryingYard(lot,tier,family,crest);
            }
            else
            {
                if(family==0) AncientTent(main,variant,crest,tier);
                else AncientLodge(main,family,tier,variant,crest);
                if(tier==3) AncientCampPorch(main,family,crest);
            }
        }
        else if (lot==-4)
        {
            if(family!=0) LocalTradeHall(age,family,tier);
            else
            {
                AncientStall(age,crest,tier);
                if(tier==3) AncientPavilion(family,crest);
            }
        }
        else if (lot==-3 && age!=2)
        {
            if(family==0)
            {
                if(tier>1) AncientMillAnnex(tier,family);
                AncientMill(t,pos,size,age==3,crest,tier,family);
            }
            else if(age==1) AncientWheel(family,tier);
            else AncientCraft(t,pos,size,family,tier);
        }
        else
        {
            if(age==1 && family==0) AncientThatch(main,store,variant,tier);
            else if(age==1) AncientFarm(main,store,family,tier,variant,crest);
            else if(age==2)
            {
                bool civic=main || lot==-3;
                if(family==0 && civic) AncientForum(main,variant,crest,tier);
                else if(family==0) AncientVilla(store,variant,tier);
                else AncientTerrace(main,civic,store,family,tier,variant,crest);
            }
            else if(main && family==0) AncientKeep(crest,warm,tier);
            else if(family==0) AncientGables(store,variant,crest,tier);
            else if(family==1) AncientCitadel(main,store,tier,variant,crest);
            else AncientPagoda(main,store,tier,variant,crest);
            if (store && tier>1) AncientStorehouse(age,tier,family);
        }
        if(store) AncientStock(t,age);
    }

    private void AncientPennant(float x,float y,Color c,float h)
    {
        var ink=Dye(0x59352b);
        float top=y-h;
        float wave=MathF.Sin(_time*2.7f+x)*1.2f;
        R(x-1,top,2,h,ink); R(x-1,top,1,h,Dye(0xecbd61));
        Q(c,new(x+1,top+1),new(x+11,top+2+wave),new(x+8,top+5+wave),new(x+11,top+8+wave),new(x+1,top+8));
        R(x+1,top+1,2,7,Dye(0xffdb74));R(x-1,top-2,2,3,Dye(0xfec83a));
    }

    private void AncientLodge(bool main,int family,int tier,int seed,Color crest)
    {
        float w=main?16+tier*3:10+tier+seed%3;
        float h=main?10+tier*4:6+tier*2+seed%2;
        float rise=main?10+tier*4:6+tier*2;
        var ink=Dye(family==1?0x304832u:0x281e23u);
        var wicker=Dye(family==1?0xa39243u:seed%2==0?0x89412cu:0x763828u);
        var straw=Dye(family==1?0x97b844u:0x995831u);
        var light=Dye(family==1?0xf4f17cu:0xdca35cu);
        var side=Dye(family==1?0x408638u:0x462a24u);
        Oval(4,1,w+5,5,Dye(0x3d3026,.42f));
        R(-w,-h,w*2,h+1,ink); R(-w+1,-h,w*2-2,h,wicker);
        R(w*.48f,-h,w*.5f,h,side);
        for(float y=-h+2;y<-1;y+=3) R(-w+1,y,1.44f*w,1,straw);
        if(family==1)
        {
            Oval(0,-1,w,3,side); Oval(-w*.17f,-3,w*.78f,3,wicker);
            Oval(0,-h,w+4,5,ink);
            Q(ink,new(-w-4,-h),new(-5,-h-rise),new(5,-h-rise),new(w+4,-h));
            Q(straw,new(-w-2,-h),new(-4,-h-rise+1),new(4,-h-rise+1),new(w+2,-h));
            Oval(0,-h,w+2,3,straw);
            for(int j=-6;j<=6;j++)
            {
                float x=j*(w+2)/6;
                L(j*.65f,-h-rise+1,x,-h+3-Math.Abs(j)*.45f,j>3?side:j%2==0?wicker:light,1.6f);
            }
            Oval(0,-h-2,w*.85f,2,Dye(0x3d882c));
            for(int i=-3;i<=3;i++) R(i*w*.29f,-h-3,2.4f,5,Dye(0xd7e746));
            R(-5,-h-rise-1,10,3,side);R(-4,-h-rise-2,7,2,light);
            if(tier>1)
            {
                float y=-h-rise*.6f;
                Q(ink,new(-w*.66f,y),new(-2,-h-rise-6),new(2,-h-rise-6),new(w*.66f,y));
                Q(straw,new(-w*.56f,y-1),new(0,-h-rise-5),new(w*.55f,y-1));
                L(-w*.56f,y-1,0,-h-rise-5,light,2);
                R(-w*.54f,y,w*1.08f,2,crest);
            }
        }
        else
        {
            // Split logs under an overlapping course of pine shakes.
            for(int i=0;i<h-2;i+=4)
            {
                R(-w,-h+1+i,w*2,3,wicker); R(-w,-h+1+i,w,1,light);
                R(-w-1,-h+1+i,3,3,light); R(w-2,-h+1+i,3,3,straw);
            }
            float top=-h-rise;
            for(int j=0;j<4;j++) R(-w+1+j*(w*2-4)/3,-h,2,h+2,ink);
            Q(ink,new(-w-3,-h+1),new(-w*.48f,top-2),new(w*.57f,top-2),new(w+4,-h+1));
            Q(side,new(-w-1,-h),new(-w*.48f,top),new(w*.52f,top),new(w+2,-h));
            Q(wicker,new(-w,-h),new(-w*.48f,top),new(2,-h));
            for(int j=0;j<8;j++)
            {
                float x=j*w*.125f-w*.48f;
                L(x,top,x+w*.54f,-h,j%2==0?straw:wicker,1.5f);
            }
            L(-w-3,-h,-w*.4f,top-5,ink,2);
            L(3,-h,-w*.56f,top-5,ink,2);
            L(w+2,-h,w*.48f,top-5,ink,2);
            R(-w*.47f,top-1,w,2,light);
            Q(Dye(0x1b493c),new(-w*.42f,top+1),new(w*.53f,top+1),new(w+1,-h-1),new(3,-h-1));
            for(int i=0;i<4;i++) L(-w*.42f+i*w*.27f,top+1,3+i*w*.26f,-h-1,Dye(0x497556),1.4f);
            R(-w-2,-h,w*2+4,2,ink);
            if(tier>1)
            {
                float y=top+3;
                R(0,y-8,6,10,ink);R(1,y-7,4,8,wicker);R(-1,y-9,8,2,straw);
                R(-w-3,-h+1,w*2+6,2,crest);
            }
        }
        float door=main?6:3;
        R(-door-2,-h+3,door*2+2,h-2,ink);
        R(-door-2,-h+3,2,h-2,light);
        if(_light<.6f) R(-door,-h+5,door,h-5,Tone(0xe67a2e));
        if(tier==3 || main)
        {
            float x=w*.65f;
            R(x-2,-h+3,4,5,ink); R(x-1,-h+4,2,3,AncientGlass);
        }
        if(main && tier==3) AncientPennant(0,-h-rise-2,crest,17);
    }

    private void AncientCampPorch(bool main,int family,Color crest)
    {
        float w=main?12:7, h=main?15:9;
        var wood=Dye(0x572e22);
        var gold=Dye(0xffc468);
        R(-w,-h,2,h+3,wood); R(w-2,-h,2,h+3,wood);
        Q(wood,new(-w-3,-h),new(-w+1,-h-6),new(w-2,-h-6),new(w+3,-h));
        Q(family==1?gold:crest,new(-w-2,-h),new(-w+2,-h-5),new(w-2,-h-5),new(w+2,-h));
        for(int j=-1;j<=1;j++) R(j*(w-2)-1,-h,2,3,gold);
        if(!main) return;
        for(int k=-1;k<=1;k+=2)
        {
            float x=22*k;
            R(x-2,-26,4,28,wood); R(x-1,-24,2,24,gold);
            R(x-4,-27,8,9,wood); R(x-3,-26,6,6,crest);
            R(x-3,-24,2,2,gold); R(x+1,-24,2,2,gold);
            Q(gold,new(x-2,-21),new(x+2,-21),new(x,-16));
            L(x-5,-27,x+5,-27,wood,2);
        }
    }

    private void AncientDryingYard(int lot,int tier,int family,Color crest)
    {
        var wood=Dye(0x6d3829); var straw=Dye(0xf0aa4e);
        for(int j=0;j<tier-1;j++)
        {
            float x=-17+j*6, y=j-1;
            Oval(x,y,5,2,wood);R(x-4,y-6,8,6,wood);R(x-3,y-5,6,5,straw);
            R(x-4,y-4,8,1,wood);Oval(x,y-6,4,2,Dye(0xffda73));
        }
        if(tier<3) return;
        float y0=lot==-3?-23:-19;
        Q(wood,new(-19,y0),new(-11,y0-9),new(8,y0-9),new(19,y0));
        for(int i=-3;i<=3;i++)
            L(i*3,y0-8,i*5,y0,i%2==0?straw:family==2?crest:Dye(0xc27a3c),3);
        R(-12,y0-10,22,2,Dye(0xffd581));
    }

    private void AncientFarm(bool main,bool store,int family,int tier,int seed,Color crest)
    {
        bool raised=family==1;
        float w=main?18+2*tier:10+tier+seed%3;
        float floor=raised?(main?-11:-7):0;
        int stories=main?tier:tier==3||tier==2&&seed%2==0?2:1;
        float dh=main?13:10+seed%3;
        var ink=Dye(raised?0x223a36u:0x262739u); var beam=Dye(raised?0x6c4833u:0x363948u);
        var wall=Dye(raised?0xb78145u:0xfff6e2u);
        var shade=Dye(raised?0x6f442du:0xb9b8acu);
        var tile=Dye(raised?0x098e83u:seed%2==0?0x343945u:0x262c3cu);
        var light=Dye(raised?0x78e3bdu:0x989da3u);
        Oval(3,1,w+6,6,Dye(0x473322,.42f));
        if(raised)
        {
            for(int i=0;i<4;i++)
            {
                float x=-w+1+i*(2*w-3)/3;
                R(x-1,floor,3,-floor+1,ink);R(x-1,floor,1,-floor,wall);
                if(i<3) L(x,0,x+(2*w-3)/3,floor,beam,1.8f);
            }
            for(int i=0;i<-floor/2;i++) R(-8-i,floor+i*2,9,1.5f,Dye(0xf6bf67));
        }
        for(int j=0;j<stories;j++)
        {
            float y=floor-j*dh;
            R(-w,y-dh,2*w,dh+1,ink); R(-w+1,y-dh+1,2*w-2,dh-2,wall);
            R(w*.52f,y-dh+1,w*.48f-1,dh-2,shade);
            for(int i=0;i<(main?4:3);i++)
            {
                float x=-w+3+i*(w*2-6)/(main?4:3);
                R(x-2,y-dh,1.6f,dh,beam);
                if(j==0 && i==1)
                {
                    R(x,y-9,7,9,ink); R(x+1,y-8,4,7,beam);R(x+4,y-5,1.4f,1.4f,light);
                }
                else
                {
                    R(x,y-9,5,6,ink);R(x+1,y-8,3,4,AncientGlass);
                    R(x-1,y-3,7,1,beam);
                }
            }
            R(-w-1,y-1,2*w+2,2,beam);
            if(raised || j>0)
            {
                R(-w-2,y-5,2*w+4,1.6f,beam);
                for(float x=-w;x<=w;x+=5) R(x,y-5,1.5f,5,beam);
                R(-w-2,y-6,2*w+4,1,light);
            }
        }
        float top=floor-dh*stories;
        if(tier>1 && !raised)
        {
            float sx=seed%2==0?w-6:-w+4;
            R(sx,top-13,5,11,beam); R(sx-1,top-14,7,2,ink); R(sx,top-12,2,7,light);
        }
        if(raised)
        {
            JadeRoof(0,top,w+3,main?13:10);
            for(int i=-1;i<=1;i+=2) R(i*w-1,floor-1,3,4,Dye(0x58d4ac));
        }
        else
        {
            AncientEaves(w+3,top,main?14:9,tile,light,false);
            // Tall white firewalls form stepped silhouettes at the gable ends.
            for(int d=-1;d<=1;d+=2)
            {
                float x=w*d;
                R(x-2,top-7,5,7-top,ink); R(x-1,top-6,3,6-top,wall);
                for(int j=0;j<3;j++)
                {
                    float a=x-d*j*3,b=top-5-j*4;
                    R(a-2,b,5,8,wall); R(a-3,b-1,7,2,ink);
                }
            }
            SilkLantern(w-4,-6);
        }
        if(tier>1)
        {
            float x=seed%2==0? -w+6:w-6;
            R(x-5,top-5,10,6,ink);R(x-4,top-5,8,5,wall);
            Q(beam,new(x-7,top-5),new(x,top-13),new(x+7,top-5));
            R(x-2,top-7,4,6,AncientGlass);L(x-7,top-5,x,top-13,light,2);
        }
        if(tier==3 || store)
        {
            float x=w-5;
            R(x-4,floor-11,12,12,beam); R(x-3,floor-10,7,9,wall);
            R(x-2,floor-9,5,7,ink); R(x-1,floor-8,3,5,AncientGlass);
            Q(tile,new(x-6,floor-10),new(x-2,floor-16),new(x+6,floor-16),new(x+10,floor-10));
            R(x-6,floor-11,16,1,light);
        }
        if(main && tier==3) AncientPennant(2,top-12,crest,13);
    }

    private void AncientEaves(float w,float y,float rise,Color clay,Color shine,bool curved)
    {
        var ink=Dye(0x492c2b);
        float tip=curved?4:0;
        Q(ink,new(-w-1,y-tip),new(-w*.59f,y-rise-1),new(w*.5f,y-rise-1),new(w+1,y-tip),new(w-3,y+2),new(-w+3,y+2));
        Q(clay,new(-w,y-tip),new(-w*.56f,y-rise),new(w*.47f,y-rise),new(w,y-tip),new(w-3,y),new(-w+3,y));
        Q(clay.Darkened(.27f),new(w*.47f,y-rise),new(w-1,y-tip),new(w-3,y),new(w*.36f,y));
        for(int i=-4;i<=3;i++)
            L(i*w*.12f,y-rise+1,i*w*.18f,y-1,i%2==0?shine:clay.Darkened(.16f));
        R(-w*.57f,y-rise-1,w*1.07f,2,shine);
        R(-w+3,y-1,2*w-6,1,shine);
        if(curved)
        {
            L(-w,y-tip,-w+4,y,shine,1.5f);
            L(w,y-tip,w-4,y,shine,1.5f);
        }
    }

    private void AncientTerrace(bool main,bool civic,bool store,int family,int tier,int seed,Color crest)
    {
        bool domed=family==1;
        float w=main?22+tier*2:civic||store?17:11+seed%3+tier;
        int levels=civic?tier:tier==1?1:2;
        float dh=main?14:civic?10:tier==3?11:9;
        var ink=Dye(domed?0x614037u:0x1d1629u);
        var light=Dye(domed?0xffefb3u:0xffb340u);
        var wall=Dye(domed?0xf7c16bu:seed%2==0?0xcf321fu:0xb72e1fu);
        var shade=Dye(domed?0xc77b40u:0x482537u);
        var cap=Dye(domed?0x006979u:0x272134u);
        var shine=Dye(domed?0x0ae5c7u:0xfa5b20u);
        Oval(5,1,w+7,5,Dye(0x35362d,.38f));
        R(-w-2,-2,w*2+4,4,ink);R(-w-2,-2,w*2+3,2,light);
        float half=w, y=-2;
        for(int j=0;j<levels;j++)
        {
            half=w-j*(main?(domed?5:7):3);
            R(-half,y-dh,half*2,dh,ink);
            R(-half+1,y-dh+1,half*2-2,dh-1,wall);
            R(half*.54f,y-dh+1,half*.46f-1,dh-1,shade);
            int n=half>17?5:3;
            for(int i=0;i<n;i++)
            {
                float x=(i-(n-1)*.5f)*(2*half-5)/n;
                bool door=i==n/2 && j==0;
                float ry=y-dh+5;
                if(domed) DrawCircle(new(x,ry),door?3.5f:2.3f,ink);
                R(x-(door?3.5f:2.3f),ry-(domed?0:2),door?7:4.6f,dh-5+(domed?0:2),ink);
                R(x-1.5f,ry,3,dh-6,door?Dye(0x975433):AncientGlass);
                if(!domed) R(x-3,ry-3,6,1.5f,cap);
                R(x-3.5f,ry,1,dh-5,light);
            }
            y-=dh;
            R(-half-2,y-1,half*2+4,3,ink);
            R(-half-2,y-2,half*2+4,2,light);
            R(-half-1,y,half*2+2,1.5f,j==levels-1?cap:shade);
            if(!domed)
            {
                for(float x=-half;x<half-2;x+=5)
                {
                    R(x,y-4,3,3,shade);R(x,y-4,2,2,wall);
                }
            }
        }
        if(domed)
        {
            float radius=main?11+tier*1.8f:civic?8:6+seed%3;
            AncientDome(0,y-2,radius,cap,shine);
            if(tier>1)
            {
                for(int dir=-1;dir<=1;dir+=2)
                {
                    if(!main && (seed%2==0?dir==-1:dir==1)) continue;
                    float x=(w-2)*dir, h=main?16+5*tier:11;
                    R(x-4,-h,8,h,ink); R(x-3,-h+1,6,h-1,wall); R(x+1,-h+2,2,h-2,shade);
                    R(x-1,-h+2,2,6,AncientGlass);
                    R(x-5,-h-2,10,3,light);
                    AncientDome(x,-h-2,4.5f,cap,shine);
                }
            }
            if(main && tier==3)
            {
                R(-10,-16,20,15,light);R(-9,-15,18,14,shade);
                DrawCircle(new(0,-10),7,ink); R(-7,-10,14,10,ink);
                R(-6,-10,12,10,Dye(0x925232)); R(-1,-10,2,10,ink);
                AncientDome(0,-15,10,cap,shine);
            }
            if(tier==1 || main)
            {
                float gate=main?4:2.5f;
                DrawCircle(new(0,-6),gate+1,light);
                R(-gate-1,-6,2*gate+2,6,light);
                DrawCircle(new(0,-6),gate,ink);
                R(-gate,-6,2*gate,6,ink);
                R(-gate+1,-5,gate,5,Dye(0xaf6137));
            }
            if(tier==3 && !civic)
            {
                float x=seed%2==0?-w+2:w-2;
                R(x-3,-33,6,33,shade);R(x-3,-33,4,32,wall);
                R(x-4,-30,8,3,cap);R(x-1,-25,2,6,ink);
                AncientDome(x,-35,4,cap,shine);
            }
        }
        else
        {
            // The stairway spans the receding terraces and ends at a painted shrine.
            float front=civic ? -dh*(tier-1)-1 : tier>=2?-10:-5;
            Q(ink,new(-8,0),new(-5,front),new(5,front),new(8,0));
            for(float sy=front;sy<=0;sy+=3)
            {
                float sw=5+3*(1-sy/front);
                R(-sw,sy,2*sw,1.8f,light);
            }
            if(civic || tier==3)
            {
                float sw=main?8:5;
                R(-sw,y-9,sw*2,8,cap);R(-sw+1,y-8,sw*2-2,6,wall);
                R(-2,y-8,4,7,ink); R(-sw-1,y-11,sw*2+2,3,cap);
                R(-sw-1,y-12,sw*2+2,1,shine);
                R(-sw+1,y-14,sw*2-2,2,light);
                if(main) AncientTorch(0,y-14,1.25f);
            }
            if(main && tier>=2) for(int d=-1;d<=1;d+=2)
            {
                float x=(w-4)*d;
                Q(ink,new(x-4,1),new(x-2,-21),new(x+2,-21),new(x+4,1));
                Q(wall,new(x-3,0),new(x-1,-20),new(x+1,-20),new(x+2,0));
                R(x-4,-21,8,3,cap);
                Q(light,new(x-3,-21),new(x,-26),new(x+3,-21));
                R(x-1,-14,2,6,cap);
            }
            if(civic) for(int d=-1;d<=1;d+=2) AncientTorch((w-4)*d,main && tier>=2?-26:-dh-4,.76f);
            if(!civic && tier>=2)
            {
                int d=seed%2==0?1:-1;
                float x=d*(w-2);
                R(x-4,-12,8,13,ink); R(x-3,-12,5,12,wall);
                R(x-2,-9,3,6,AncientGlass);R(x-5,-13,10,2,light);
                if(tier==3) AncientTorch(x,-13,.73f);
            }
        }
    }

    private void AncientDome(float x,float y,float r,Color copper,Color highlight)
    {
        var ink=Dye(0x564749);
        DrawCircle(new(x,y),r+1,ink);
        DrawCircle(new(x,y),r,copper);
        // A drum at the base hides the lower hemisphere without covering the arcade.
        float h=r*.26f;
        R(x-r-1,y,r*2+2,r+1,Dye(0xf7c675));
        R(x+r*.41f,y,r*.59f+1,r+1,Dye(0xc77e4d));
        R(x-r-1,y+r-1,r*2+2,2,ink);
        for(int i=-1;i<2;i++)
        {
            float a=x+i*r*.6f;
            R(a-1,y+h,2,Math.Max(1,r*.55f),AncientGlass);
        }
        for(int i=-2;i<=2;i++)
        {
            float a=x+i*r*.39f;
            L(x,y-r,a,y-r*.52f,i<1?highlight:copper.Darkened(.30f),1.2f);
            L(a,y-r*.52f,a+i*r*.05f,y,i<1?highlight:copper.Darkened(.30f),1.2f);
        }
        R(x-r-1,y-1,r*2+2,2,ink); R(x-r-1,y-2,r*2+2,1,Dye(0xffcd65));
        R(x-1,y-r-4,2,4,Dye(0x976135)); DrawCircle(new(x,y-r-4),1.6f,Dye(0xffcc45));
    }

    private void AncientCitadel(bool main,bool store,int tier,int seed,Color crest)
    {
        var ink=Dye(0x171b2b);
        var granite=Dye(seed%2==0?0x606577u:0x4e5867u);
        var side=Dye(0x292939);
        var high=Dye(0x958b87);
        var shade=Dye(0x222435);
        float w=main?18+tier*2:store?17:11+seed%4;
        float h=main?22+tier*8:11+tier*4+seed%3;
        Oval(4,1,w+7,5,Dye(0x28252e,.45f));
        void Block(float x,float y,float half,float height,bool banner)
        {
            float top=y-height;
            R(x-half,top,half*2,height+1,ink);
            R(x-half+1,top+1,half*2-2,height-1,granite);
            R(x+half*.41f,top+1,half*.59f-1,height-1,side);
            R(x-half+1,top+2,2,height-3,high);
            for(float a=top+7;a<y-2;a+=6)
            {
                R(x-half+3,a,3,1.5f,side); R(x+half-4,a-2,3,1.5f,shade);
                R(x-half+4,a+2,3,1,high);
            }
            R(x-half-1,top,half*2+2,5,ink);
            R(x-half-1,top,half*2+1,3,granite);
            R(x-half-1,top,half*2,1,high);
            for(float a=x-half-1;a<=x+half-3;a+=6)
            {
                R(a,top-4,4,5,ink); R(a,top-4,3,4,granite); R(a,top-4,3,1,high);
            }
            for(float a=x-half+4;a<=x+half-3;a+=6)
            {
                R(a-1,top+7,3,6,ink);
                R(a,top+8,1.5f,4,_light<.58f?Tone(0xffd376):Dye(0xf89336));
            }
            for(int d=-1;d<=1;d+=2)
            {
                float px=x+d*(half-1);
                Q(ink,new(px-4,y),new(px-1,y-height*.65f),new(px+1,y-height*.65f),new(px+4,y));
                L(px-3,y,px-1,y-height*.65f,high,1.5f);
            }
            R(x-half,y-4,half*2,3,shade);
            R(x-half,y-4,half*1.5f,1,high);
            if(!banner) return;
            R(x-3,top+4,6,10,crest);
            Q(crest,new(x-3,top+14),new(x+3,top+14),new(x,top+18));
            R(x-1,top+5,2,8,Dye(0xffcc67));
        }
        if(main && tier==3) Block(2,-32,12,27,false);
        Block(0,0,w,h,false);
        if(main || (seed%2==0 && tier>=2))
        {
            float x=main?-w+2:-(w-2);
            Block(x,0,main?8:5,main?h+8:h+5,main);
            if(tier>1) Block(w-2,1,main?7:5,main?h-5:h-3,false);
            if(main) AncientTorch(x,-h-12,1.25f);
        }
        if(main && tier==3)
        {
            AncientTorch(2,-63,1.55f);
            Block(0,1,12,23,true);
        }
        float d=main?6:3;
        DrawCircle(new(0,-d-2),d+1,ink); R(-d-1,-d-2,d*2+2,d+3,ink);
        R(-d,-d-3,d*2,d+3,Dye(0x84482d)); R(-1,-d-3,2,d+3,ink);
        R(-d,-4,d*2,1.7f,ink);
        R(-d-2,0,d*2+4,1,high);
        R(-w,-h+1,2*w,1.5f,Dye(0xc07744));
        if(!main) AncientTorch(w-5,-h-4,.68f);
        if(!main && tier>=2)
        {
            R(0,-h+6,4,8,crest);R(1,-h+6,1,7,Dye(0xffcb66));
            if(tier==3) { R(-w+1,-h-8,7,8,ink); R(-w+2,-h-7,5,2,crest); }
        }
    }

    private void AncientPagoda(bool main,bool store,int tier,int seed,Color crest)
    {
        var post=Dye(0xc22b1d); var ink=Dye(0x522026);
        var paper=Dye(0xffedc6); var shade=Dye(0xb88b65);
        var roof=Dye(seed%3==0?0x275a68u:seed%3==1?0x485877u:0x176462u);
        var gold=Dye(0xffc453);
        bool courtyard=!main && !store && seed%3!=1;
        int floors=main?tier+1:store?2:courtyard && tier==3?2:tier;
        float w=main?20+tier*2:courtyard?14+seed%2:11+seed%3;
        float dh=main?14:10;
        Oval(3,1,w+6,5,Dye(0x352935,.4f));
        R(-w,-4,w*2,5,ink); R(-w,-4,w*2-1,3,shade);R(-w,-4,w*1.6f,1,paper);
        float y=-4;
        for(int j=0;j<floors;j++)
        {
            float half=w-j*(main?3.5f:2);
            R(-half,y-dh,2*half,dh,ink);R(-half+1,y-dh+1,2*half-2,dh-2,paper);
            R(half*.55f,y-dh+1,half*.45f-1,dh-2,shade);
            for(float x=-half+2;x<half-1;x+=5)
            {
                R(x,y-dh,1.7f,dh,post);
                if(x+4<half) R(x+2,y-dh+3,2,dh-6,_light<.56f?AncientGlass:shade);
            }
            R(-half-2,y-2,2*half+4,2,post);
            if(j>0)
            {
                R(-half-2,y-5,2*half+4,1,post);
                R(-half-2,y-6,2*half+4,1,gold);
            }
            else
            {
                R(-4,y-dh+1,8,dh-1,ink); R(-3,y-dh+2,6,dh-2,post);
                R(-1,y-6,2,2,gold);
            }
            y-=dh;
            JadeRoof(0,y+2,half+4,j==floors-1?10:7);
            if(j==0 && (tier>=2 || main))
            {
                for(int k=-1;k<=1;k+=2)
                {
                    float x=(half-3)*k;
                    R(x-1,y+2,2,7,ink); Oval(x,y+6,2.6f,3.6f,_light<.65f?Tone(0xffb747):crest);
                    R(x-1,y+9,2,2,gold);
                }
            }
        }
        if(!courtyard)
        {
            R(-1,y-14,2,7,post); DrawCircle(new(0,y-14),2,gold);
        }
        else
        {
            R(-7,y-8,14,2,ink); R(-8,y-10,2,4,gold); R(6,y-10,2,4,gold);
            if(tier==3)
            {
                float x=seed%2==0?10:-10;
                R(x-7,-11,14,12,ink); R(x-6,-10,12,9,paper);
                R(x-4,-9,8,8,post); R(x-3,-7,2,5,shade); R(x+1,-7,2,5,shade);
                JadeRoof(x,-10,9,7);
                SilkLantern(-x,-5);
            }
        }
        if(main && tier>=2)
        {
            for(int k=-1;k<=1;k+=2)
            {
                float x=(w-4)*k;
                R(x-6,-14,12,14,post); R(x-5,-13,9,11,paper);
                R(x-3,-10,6,8,ink); R(x-2,-9,4,6,AncientGlass);
                Q(ink,new(x-10,-14),new(x,-23),new(x+10,-14));
                Q(roof,new(x-8,-15),new(x,-22),new(x+8,-15));
                R(x-9,-15,18,1,gold);
            }
        }
    }

    private void AncientSquare(int age,int tier,int family,Color crest)
    {
        if(tier==1) return;
        var stone=Dye(age<2?0x85512bu:0xc4996fu);
        var light=Dye(0xffda94);
        for(int i=-1;i<=1;i+=2)
        {
            float x=10*i;
            R(x-2,-8,4,10,stone); R(x-2,-8,1,8,light);
            R(x-3,-9,6,2,light);
            if(age==0)
            {
                R(x-1,-16,2,9,stone);
                R(x-2,-14,5,4,crest);
                Q(light,new(x-2,-16),new(x,-20),new(x+2,-16));
            }
            if(age>1)
            {
                float a=(_time*1.5f+i*.25f+1)%1;
                L(x,-10,x*.7f,-14,Dye(0x6ed1dd),1.5f);
                L(x*.7f,-14,x*.42f,-6,Dye(0x6ed1dd),1.5f);
                R(x*(.7f-.28f*a),-14+a*8,1.4f,2,Dye(0xdaffff));
            }
        }
        if(tier<3) return;
        if(age==0)
        {
            L(-11,-16,0,-24,stone,1.6f);L(0,-24,11,-16,stone,1.6f);
            for(int j=-2;j<=2;j++)
            {
                float x=j*4,y=-23+Math.Abs(j)*3;
                Q(j%2==0?light:crest,new(x-2,y),new(x+2,y),new(x,y+4));
            }
        }
        else if(age==1)
        {
            R(-12,-20,2,17,stone); R(10,-20,2,17,stone);
            AncientEaves(14,-16,8,crest,light,family==1);
            R(-5,-26,10,2,stone);
        }
        else
        {
            R(-2,-23,4,10,stone);R(-2,-22,2,8,light);
            Oval(0,-21,5,2,light); Oval(0,-22,4,1,Dye(0x5ed0da));
            DrawCircle(new(0,-26),2.8f,Dye(0xfec95c));
            for(int j=-1;j<=1;j+=2) L(j*3,-22,j*5,-14,Dye(0xb4f2f1),1.4f);
        }
    }

    private void AncientPavilion(int family,Color crest)
    {
        var beam=Dye(0x773f25);
        var gold=Dye(0xffbf62);
        R(-16,-27,2,28,beam);R(14,-27,2,28,beam);
        AncientEaves(21,-22,9,family==0?crest:Dye(family==1?0xba7845u:0x3e7779u),gold,family==2);
        R(-12,-27,23,6,beam); R(-11,-26,21,4,gold);
        R(-9,-25,3,2,beam);R(-3,-25,6,2,beam);R(6,-25,3,2,beam);
        AncientPennant(2,-31,crest,10);
    }

    private void AncientMillAnnex(int tier,int family)
    {
        var wood=Dye(0x703a24); var light=Dye(0xffc271);
        for(int d=-1;d<=1;d+=2)
        {
            if(tier==2 && d>0) continue;
            float x=14*d;
            R(x-6,-12,12,13,wood);R(x-5,-10,9,9,Dye(0xd9964c));
            R(x-2,-9,5,9,wood); R(x-1,-8,3,7,Dye(0xbd7543));
            Q(wood,new(x-9,-10),new(x,-20),new(x+8,-10));
            Q(Dye(family==1?0x557074u:0xc75c35u),new(x-7,-11),new(x,-18),new(x+6,-11));
            L(x-7,-11,x,-19,light,1.4f);
        }
    }

    private void AncientStorehouse(int age,int tier,int family)
    {
        var frame=Dye(0x62402e);
        var plaster=Dye((age,family) switch {
            (1,2)=>0xfef1d5u,(2,2)=>0xb23425u,(3,1)=>0x545265u,(3,2)=>0xbe2d20u,
            _=>age<2?0xeab564u:0xead9adu
        });
        var roof=Dye((age,family) switch {
            (1,1)=>0x058d85u,(1,2)=>0x343847u,(2,0)=>0x2259b9u,(2,1)=>0x017b83u,
            (2,2)=>0x271b2cu,(3,1)=>0x252334u,(3,2)=>0x13666cu,_=>0xb84a2fu
        });
        // Additional bins fit between the loading door and the alley.
        int n=tier==2?1:2;
        for(int i=0;i<n;i++)
        {
            float x=-17+i*7, h=tier==2?10:18-i*3;
            R(x-4,-h,9,h+1,frame);
            R(x-3,-h,7,h,plaster);R(x+1,-h,3,h,Dye(0xbb8254));
            R(x-4,-h+3,9,1.5f,frame);R(x-4,-4,9,1.5f,frame);
            if(age==2 && family==1) AncientDome(x,-h-3,4,roof,Dye(0x33d7c6));
            else if(age==3 && family==2 || age==1 && family>0) JadeRoof(x,-h,6,5,age==1 && family==2);
            else if(age==2 && family==2 || age==3 && family==1)
            {
                R(x-5,-h-3,11,4,roof);R(x-4,-h-4,9,2,Dye(0xc5672f));
            }
            else
            {
                Q(frame,new(x-6,-h),new(x,-h-7),new(x+6,-h));
                Q(roof,new(x-5,-h-1),new(x,-h-6),new(x+4,-h-1));
            }
        }
    }
}
