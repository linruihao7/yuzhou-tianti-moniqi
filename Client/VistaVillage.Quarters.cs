using Godot;
using System;
using Cosmos.Core;

public partial class VistaVillage
{
    // Shops and courtyards fill in the streets of a growing settlement. They share
    // the existing food, labour and population accounts and never add inhabitants.
    private static readonly (int Age, Vector2 Door, float Size)[] Shops =
    [
        (2,new(-138,-40),.71f), (2,new(110,-49),.85f),
        (3,new(-31,-18),.62f), (3,new(32,-17),.66f),
        (4,new(-88,-58),.8f), (4,new(-126,-38),.68f),
        (5,new(-108,-27),.72f), (5,new(107,-31),.65f),
        (6,new(-21,-13),.56f), (6,new(23,-15),.51f)
    ];

    private static bool ShopVisible(Town t,int i) => t.Age>=Shops[i].Age &&
        !(i<=1 && t.Age>=4 || i is 2 or 3 && t.Age>=6);

    private void Grove(Town t,float x,float y,float size,int seed)
    {
        int h=Hash(seed+29*t.Region+7*t.Civ+(t.Buildings.Variant(t.Age,-1)>>6));
        size*=.85f+h%27*.012f;
        var p0=new Vector2(x,y);
        var foot=t.Point(p0);
        if(BlockedTree(foot,size*t.Scale))return;
        if(t.Roads.Piers.Count>0 && t.Roads.OnDeck(p0,3))return;
        if(t.Age>=2 && Math.Abs(x)<=153 && Math.Abs(y-3)<(t.Age>=4?10:7))return;
        if(t.Age>=4 && Math.Abs(Math.Abs(x)-50)<8 && y>=-61 && y<=84)return;
        if(t.Age>=4 && Math.Abs(Math.Abs(x)-151)<12 && y>=4 && y<=86)return;
        _roots.Add((foot,size*t.Scale));
        Local(t,p0,size);
        var p=LocalPalette(t);
        var trees=p.Trees;
        bool leafy=trees is Canopy.Orchard or Canopy.Blossom or Canopy.Maple or Canopy.Willow;
        bool autumn=Season==2 && leafy && h%4!=0 && t.Age<=5;
        var mid=Dye(p.Foliage);
        var sun=Dye(p.Tips);
        if(autumn)
        {
            mid=mid.Lerp(Dye(0xc36934),.54f);
            sun=sun.Lerp(Dye(0xffbf55),.68f);
        }
        if(Season==3 && t.Climate.Temperature<6) sun=sun.Lerp(Dye(0xe6f6ec),.66f);
        var shade=mid.Darkened(.39f);
        var light=mid.Lerp(sun,.56f);
        var trunk=Dye(t.Age>5? p.Base:0x634332u);
        float sway=_quiet?0:MathF.Sin(_time*1.3f+seed*.6f)*1.4f;
        Oval(4,1,12,4,Dye(0x243135,.37f));
        if(trees==Canopy.Reeds)
        {
            for(int i=0;i<7;i++)
            {
                float a=i*3-8, b= -9-Hash(i+seed)%14;
                L(a,0,a+sway,b,shade,2);
                L(a,-1,a+sway-5,b*.74f,i%2==0?sun:mid,2);
                if(i%2==0)R(a+sway-1,b-4,2.6f,6,Dye(0xd99b4b));
            }
            return;
        }
        if(trees==Canopy.Prism)
        {
            for(int i=-1;i<=1;i++)
            {
                float a=i*6, b=i==0?-32:-16-(h>>6)%9;
                Q(shade,new(a-4,-5),new(a+i*3,b),new(a+4,-5),new(a,0));
                Q(light,new(a-4,-5),new(a+i*3,b),new(a,-2));
                L(a+i*3,b,a-4,-6,Inlay(p),1.4f);
            }
            return;
        }
        R(-2,-25,4,26,trunk); R(-2,-19,1.4f,18,Dye(0xd59754));
        if(trees==Canopy.Pine)
        {
            for(int i=0;i<4;i++)
            {
                float a=14-i*2.5f,b=-4-i*7;
                Q(shade,new(-a,b),new(0,b-17),new(a,b));
                Q(mid,new(-a+1,b-3),new(0,b-17),new(a-3,b-3));
                Q(light,new(-a+1,b-3),new(0,b-17),new(-1,b-5));
                L(-a+2,b-5,0,b-17,sun,1.6f);
            }
            return;
        }
        if(trees==Canopy.Cypress)
        {
            Oval(0,-22,7,20,shade);Oval(-1,-24,5.6f,18,mid);
            Oval(-3,-27,2.5f,13,light);R(-4,-34,2,9,sun);
            return;
        }
        if(trees==Canopy.Bamboo)
        {
            for(int i=-1;i<=1;i++)
            {
                float a=i*6,b=-33+Math.Abs(i)*7;
                L(a,0,a+i*3,b,shade,3);
                for(int j=1;j<4;j++)
                {
                    float u=a+j*i,v=b*j/3;
                    R(u-1,v,3,2,light);
                    Q(j==3?sun:mid,new(u,v),new(u-7,v-6),new(u-11,v-5),new(u-6,v-2));
                    Q(light,new(u,v),new(u+7,v-3),new(u+12,v+1),new(u+8,v+1));
                }
            }
            return;
        }
        if(trees==Canopy.Palm)
        {
            for(int j=1;j<6;j++)R(-3,-4*j,6,1.4f,Dye(0xc1884d));
            for(int i=0;i<7;i++)
            {
                float a=(i-3)*6,b=-24-(3-Math.Abs(i))*4;
                float end=i%2==0?9:5;
                float shoulder=a*.68f,top=b-3;
                L(0,-23,shoulder,top,shade,5);
                L(0,-24,shoulder,top,i%2==0?mid:light,3.5f);
                L(shoulder,top,a+sway,b+end,mid,3.5f);
                L(0,-24,shoulder,top-1,sun,1.4f);
            }
            R(-4,-25,4,5,Dye(0xad642a));R(1,-25,3,4,Dye(0xe29d44));
            return;
        }
        bool flat=trees==Canopy.Acacia;
        for(int i=-1;i<=1;i++)
        {
            float a=i*(flat?10:7),b=i==0?-29:-20+(h>>7)%4;
            L(0,-11,a,b,trunk,2.5f);
            float w=flat?14:trees==Canopy.Kapok?12:10;
            float d=flat?5:9;
            Oval(a,b,w,d,shade);
            Oval(a-1,b-2,w-1,d-1,mid);
            Oval(a-2,b-4,w-3,d-2,light);
            R(a-6,b-d-2,6,2,sun); R(a-8,b-d+1,4,2,sun);
            if(trees==Canopy.Blossom)
            {
                for(int n=0;n<6;n++)
                    R(a-8+(n*7)%15,b-10+(n*3)%12,3,3,n%2==0?sun:Dye(0xffebe2));
            }
            if(trees==Canopy.Willow)
            {
                for(int n=-2;n<=2;n++)
                {
                    float u=a+n*4;
                    L(u,b-5,u+sway,b+7+Hash(n+seed)%9,n%2==0?light:mid,2.5f);
                }
            }
            if(trees==Canopy.Orchard)
                R(a+2,b-2,3.8f,3.8f,Dye(Season==2?0xffc53bu:0xe65429u));
        }
    }

    private void Surroundings(Town t)
    {
        DrawSetTransform(t.Center,0,t.Stretch);
        Foundation(t);
        int age=t.Age;
        var p=LocalPalette(t);
        var stone=Dye(p.Road);
        var shade=Dye(p.Base);
        if(age>=4)
        {
            for(int row=0;row<2;row++)
            for(int i=0;i<3;i++)
            {
                float x=i*100-140, y=row==0?-67:15;
                CityBlock(t,x,y,p);
            }
        }
        else if(age>=2)
        {
            Oval(0,-17,60,43,shade); Oval(0,-16,59,42,stone);
            for(int i=0;i<52;i++)
            {
                int h=Hash(i+23);
                R(h%90-45,h/87%46-42,4,1,stone.Darkened(.18f));
            }
        }
        if(age>=2 || Locale(t)==1)
        {
            for(int i=0;i<t.Homes;i++)
            {
                var a=Dwellings[i];
                if(age>=4 && t.Art is {PublicWorks:true,Public:>=6})
                {
                    Oval(a.X,a.Y,16,5,shade with{A=.31f});continue;
                }
                R(a.X-17,a.Y-12,35,18,shade); R(a.X-17,a.Y-13,34,17,stone);
                R(a.X-15,a.Y+2,29,1,stone.Lightened(.18f));
            }
        }
        PaintAccess(t);
    }

    private void VillageTrees(Town t)
    {
        int width=t.Scale<.6f ? 144 : 173;
        for(int i=0;i<16;i++)
        {
            int h=Hash(i+31*t.Region);
            float x=(i-7.5f)*18+(h%9);
            if (x>64 && x<126) continue;
            Grove(t,x,-75-h%24,.63f+h%7*.075f,i+7);
        }
        for(int side=-1;side<=1;side+=2)
        for (int i=0;i<9;i++)
        {
            int h=Hash(i+side*29+t.Region);
            float y=i*18-73;
            if (Math.Abs(y)<25 || side==1 && y<0) continue;
            Grove(t,side*(width+h%18),y,.6f+h%13*.038f,h);
        }
    }

    private void Streetscape(Town t)
    {
        if(t.Rebuilt)RelitStreet(t);
        if(t.Age<=1) return;
        // Leave the carriageway and its two north-south crossings clear.
        Grove(t,-103,-10,.62f,3); Grove(t,96,-10,.59f,7);
        Grove(t,-41,-9,.54f,18); Grove(t,41,-9,.58f,31);
        if (t.Age<4) return;
        for (int i=0;i<6;i++)
        {
            float x=-124+i*50;
            Grove(t,x,20,.42f,i+82);
            if (_light<.68f)
            {
                Local(t,new(x+10,15));
                float a=.68f-_light;
                Oval(0,-11,9,9,Tone(0xffd377,.18f*a));
                Oval(0,0,12,4,Tone(0xffdb7b,.28f*a));
                R(-.6f,-10,1.2f,10,Dye(0x405069));
                R(-1.5f,-12,4,3,Tone(0xffefa5));
            }
        }
        if (t.Age>=6)
        {
            DrawSetTransform(t.Center,0,t.Stretch);
            var neon=Inlay(LocalPalette(t));
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*42;
                // Behind the observatory the walkway joins the western edge of
                // its base. Keep the dome, telescope and relay clear.
                bool observatory=side==1 && t.Tech.Observatory && t.Tech.ObservatoryRegion==t.Region;
                float end=observatory?Sky.X-13:side*100, y=observatory?Sky.Y-4:-71;
                L(x,-64,end,y,Dye(LocalPalette(t).Base),5);
                L(x,-65,end,y-1,neon,1.4f);
                L(x,-67,end,y-3,Dye(0xe6ffff),1.4f);
            }
        }
    }
}
