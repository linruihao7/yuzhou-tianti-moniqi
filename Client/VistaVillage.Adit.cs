using System;
using Godot;

public partial class VistaVillage
{
    private void SinkQuarry(Outpost f)
    {
        float p=f.State.Progress;
        var timber=Dye(0x674333);
        var soil=Dye(0x9b7653);
        var stone=Dye(0x6e6660);
        var edge=Dye(0xd3ad72);
        var shadow=Dye(0x222534,.34f);
        var coat=Dye(0xe9a549);
        if(f.Plot.Adit is {} foot)
        {
            if(p>.51f)MineApproach(foot,f.Age,1,f.Seed,false,0,stone,edge,coat);
            else
            {
                L(foot.X,foot.Y,-47,-14,soil,6);
                for(int j=-1;j<=1;j+=2)R(foot.X+9*j,foot.Y-10,2,12,timber);
                if(p>.29f)R(foot.X-10,foot.Y-10,22,2,edge);
                for(int j=0;j<3;j++)RuralBoulder(foot.X-10+j*9,foot.Y+3,4,stone,edge);
            }
        }
        // Expose the benches before erecting the lifting frame and the loading line.
        for(int j=0;j<=p*4;j++)
        {
            float left=-52+j*6,right=13-j*6,y=-5+j;
            float h=13-j*2.2f;
            Q(stone.Darkened(j*.12f),new(left,y),new(left+10,y-h),new(right-7,y-h),
                new(right,y-2),new(right-7,y+h),new(left+6,y+h));
            Q(soil.Darkened(j*.14f),new(left+1,y+1),new(left+10,y-h+3),new(right-7,y-h+3),
                new(right-1,y),new(right-8,y+h-1),new(left+7,y+h-1));
            L(left+10,y-h,right-7,y-h,edge,1.2f);
        }
        for(int j=0;j<8;j++)
        {
            float x=28+j%4*7,y=6-j/4*5;
            RuralBoulder(x,y,5,j%3==1?soil:stone,edge);
        }
        for(int j=0;j<4;j++) RuralLog(27+j,18-j*3,20,false);
        if(p>.25f)
        {
            float h=(p-.25f)*49;
            for(int sign=-1;sign<=1;sign+=2)
            {
                float x=9+sign*15;
                R(x-4,5,8,4,stone);
                L(x,7,9+sign*6,5-h,timber,4);
                L(x-1,7,8+sign*6,5-h,edge,1);
                R(x-3,8,8,2,shadow);
            }
            for(int j=0;j<h-3;j+=8)
            {
                float w=15-j*9/h;
                L(9-w,5-j,9+w,5-j,timber,2);
                if(j+8<h)L(9-w,5-j,9+w-2,-3-j,edge,1.6f);
            }
            if(p>.78f)R(-3,4-h,25,4,timber);
        }
        for(int j=0;j<13*p;j++)L(-48+7*j,12+j*.7f,-50+7*j,21+j*.7f,timber,2.6f);
        if(p>.58f)
        {
            float len=(p-.58f)*209;
            for(int j=0;j<2;j++)L(-50,14+5*j,-50+len,14+5*j+len*.1f,stone,2);
        }
    }

    // The survey supplies the toe of a real cliff in the yard's local coordinates.
    // Only the entrance cuts into the rock. Its haul line descends onto the flats.
    private void MineApproach(Vector2 foot,int age,int tier,int seed,bool active,float clock,
        Color stone,Color ore,Color accent,float worked=0)
    {
        var under=Dye(0x232730,.45f);
        var ink=Dye(0x222636);
        var bed=Dye(0x8d7b63);
        var brace=Dye(age<4?0x674532u:0x414754u);
        var sun=Dye(age<4?0xd6a564u:0xa6b3b4u);
        var rock=Dye(0x78818a).Lerp(stone,.45f);
        float x=foot.X,y=foot.Y;
        // A diagonal mineral vein is interrupted by the cut. Broken rock lies
        // at the base of each side, leaving the original mountainside exposed.
        Q(under,new(x-18,y-1),new(x-8,y-17),new(x+9,y-15),new(x+20,y+2),new(x+2,y+6));
        Q(rock,new(x-17,y+1),new(x-15,y-9),new(x-9,y-15),new(x+2,y-19),
            new(x+11,y-16),new(x+17,y-5),new(x+14,y+2));
        Q(rock.Lightened(.21f),new(x-17,y),new(x-15,y-9),new(x-9,y-15),
            new(x+2,y-19),new(x-5,y-12),new(x-11,y-8));
        Q(rock.Darkened(.26f),new(x+2,y-19),new(x+11,y-16),new(x+17,y-5),
            new(x+13,y+2),new(x+7,y-8));
        if(worked<.75f)L(x-15,y-9,x-8,y-13,ore,1.3f);
        if(worked<.42f)L(x+6,y-15,x+10,y-17,ore,1.3f);
        L(x-13,y-3,x-9,y-8,stone,1.6f);
        for(int j=0;j<11;j++)
        {
            int h=Hash(unchecked(seed+127*j));
            float dx=(j%2==0?1:-1)*(12+h%9),dy=(h>>6)%8-1;
            float w=1.6f+(h>>10)%4;
            Oval(x+dx+1,y+dy,w+1,1.5f,under);
            RuralBoulder(x+dx,y+dy,w,rock,j==2?ore:rock.Lightened(.25f));
        }
        // Staggered support frames give the tunnel depth even in daylight.
        Q(ink,new(x-10,y+1),new(x-9,y-9),new(x-5,y-14),new(x+5,y-14),
            new(x+10,y-10),new(x+10,y+1));
        Q(Dye(0x101722),new(x-6,y),new(x-6,y-8),new(x-3,y-11),new(x+4,y-11),
            new(x+6,y-8),new(x+6,y));
        L(x-5,y-1,x-5,y-8,stone,1.2f);
        L(x-5,y-8,x+3,y-8,stone,1.3f);
        for(int sign=-1;sign<=1;sign+=2)
        {
            float sx=x+sign*9;
            L(sx,y+1,sx-sign,y-12,ink,4.4f);
            L(sx-.5f,y+1,sx-sign-.5f,y-12,brace,3);
            L(sx-1,y,sx-sign-1,y-11,sun,1);
            L(sx-sign,y-6,sx-sign*5,y-11,brace,2);
            if(tier>=2)
            {
                R(sx-2.4f,y-2,4.8f,3.5f,ink);
                R(sx-2.4f,y-2,4.8f,1,sun);
            }
        }
        R(x-11,y-14,22,4,ink);R(x-10,y-13,20,2.5f,brace);
        R(x-10,y-13,20,1,sun);
        R(x-2,y-11,4,3,ink);
        if(worked>.28f)
        {
            int rings=worked<.58f?1:worked<.85f?2:3;
            for(int i=0;i<rings;i++)
            {
                float w=6-i*1.5f,b=y-8+i*1.3f;
                var rim=sun.Darkened(.23f+i*.19f);
                L(x-w,b,x+w,b,rim,1.1f);
                L(x-w,b,x-w,y-.5f,rim,1);
                L(x+w,b,x+w,y-.5f,rim,1);
            }
        }
        if(worked>=1)
        {
            for(int i=0;i<3;i++)
            {
                float plank=y-8+i*3;
                L(x-9,plank,x+9,plank+1-i,brace,2.6f);
                L(x-9,plank-1,x+9,plank-i,sun,1);
            }
            L(x-8,y-1,x+8,y-10,bed,2.3f);
            L(x+8,y-1,x-8,y-10,bed,2.3f);
        }
        if(active)
        {
            var lamp=age>=6?accent:Tone(0xffcf68);
            if(_light<.62f)Oval(x,y-7,6,5,new Color(lamp,.16f));
            R(x-1.5f,y-10,3,2,lamp);
        }

        // A tapered bed joins the upper loading dock outside the exposed pit.
        // The sleepers and the ore tub use exactly the same path.
        var start=foot+new Vector2(0,-2);
        var end=new Vector2(-47,-14);
        var axis=end-start;
        var left=new Vector2(-axis.Y,axis.X).Normalized();
        void Run(Vector2 a,Vector2 b,float width,Color c)=>L(a.X,a.Y,b.X,b.Y,c,width);
        Run(start+new Vector2(1,2),end+new Vector2(1,2),13,under);
        Run(start,end,12,bed);
        int ties=Math.Max(4,(int)(axis.Length()/4.2f));
        for(int i=0;i<=ties;i++)
        {
            var p=start+axis*(i/(float)ties);
            Run(p-left*5,p+left*5,2,brace);
            if(i%2==0)
            {
                int h=Hash(unchecked(seed+i*71));
                var s=p+left*((i%4==0?1:-1)*(7+h%3));
                R(s.X,s.Y,1+h%3,1.6f,rock);
            }
        }
        for(int sign=-1;sign<=1;sign+=2)
        {
            var offset=left*(3*sign);
            if(worked>=1)
            {
                Run(start+offset,start+axis*.38f+offset,2.3f,brace);
                Run(start+axis*.58f+offset,end+offset,2.2f,brace);
                continue;
            }
            Run(start+offset,end+offset,2.1f,ink);
            Run(start+offset,end+offset,1,sun);
        }
        if(worked>=1)return;
        R(end.X-6,end.Y-1,13,4,ink);
        R(end.X-5,end.Y-1,11,1.6f,sun);
        float phase=clock*(.98f+tier*.15f);
        var car=start+axis*(active?.5f-.44f*MathF.Cos(phase):.89f);
        float u=car.X,v=car.Y;
        Oval(u+1,v,6,2,under);
        R(u-5,v-3,10,3,ink);
        if(active && MathF.Sin(phase)>=0)
        {
            RuralBoulder(u-1,v-5,3,stone,ore);
            RuralBoulder(u+2,v-5,2,ore,sun);
        }
        Q(ink,new(u-6,v-7),new(u+6,v-7),new(u+4,v-1),new(u-4,v-1));
        R(u-4,v-6,8,3,tier==1?bed:brace);
        R(u-5,v-7,10,1.4f,tier==3?accent:sun);
    }
}
