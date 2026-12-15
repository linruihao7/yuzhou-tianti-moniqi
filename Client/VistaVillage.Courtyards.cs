using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    private void StackHouse(float w,float h,bool hall,Design d,PaintBox p,float pulse)
    {
        float cx=(d.Form%2==0?-1:1)*w*.27f;
        int n=hall?5:d.Form%2+2;
        if(d.Line==1)n++;
        float rise=h/n;
        R(cx-4,-h,8,h,p.Ink);R(cx-1,-h,2,h,p.Glow);
        for(int j=0;j<n;j++)
        {
            float side=(j%2==0?-1:1);
            float r=w*(j==0?.96f:j%2==0?.62f:.72f);
            float x=j==0?0:side*w*.29f;
            float y=-rise*(j+1);
            if(d.Transformed && d.Live && j>0)
            {
                x+=side*pulse*1.8f;
                y-=j*(hall?2.8f:1.6f)+pulse;
            }
            float left=x-r,right=x+r;
            float thick=rise-(j==0?0:1);
            R(left,y,2*r,thick,p.Ink);
            R(left+1,y+1,2*r-2,thick-2,j%2==0?p.Side:p.Roof);
            Q(p.Ink,new(left,y),new(left+5,y-4),new(right+5,y-4),new(right,y));
            Q(p.Wall,new(left+2,y),new(left+5,y-3),new(right+3,y-3),new(right,y));
            Q(p.Ink,new(right,y),new(right+5,y-4),new(right+5,y+thick-4),new(right,y+thick));
            L(right+2,y,right+2,y+thick-4,p.Side,2);
            R(left+1,y+1,2*r-2,1,p.Rim);
            for(int k=0;k<(int)(r/3);k++)
            {
                float z=left+2+k*6;
                R(z,y+3,4,thick*.34f,p.Ink);
                int id=(k+j*3+d.Form)%4;
                R(z,y+3,1+id,1.5f,id==0?p.Glow:p.Rim);
            }
            if(j==n-1)
            {
                if(hall || d.Transformed && d.Form%2==1)
                {
                    float ay=y-12+pulse*2;
                    if(!d.Transformed)R(x-1,ay,2,y-ay,p.Rim);
                    R(x-5,ay-5,10,10,p.Ink);R(x-4,ay-4,8,8,p.Rim);
                    R(x-2,ay-2,4,4,p.Roof);R(x-1,ay-1,2,2,p.Glow);
                    for(int i=-1;i<=1;i+=2)
                    {
                        float sx=x+i*(8+2*pulse);
                        R(sx-1,ay-3,2,5,p.Glow);R(sx+2*i,ay+2,2,2,p.Rim);
                    }
                }
                else R(x-5,y-6,10,3,p.Ink);
            }
        }
        if(hall || d.Form%2==0)
        {
            R(-w,-h*.72f,3,h*.72f,p.Ink);
            R(-w+1,-h*.72f,1.5f,h*.64f,p.Rim);
            for(int i=1;i<=4;i++)R(-w-1,-i*h*.14f,6,2,p.Roof);
        }
        if(d.Line==1)
        {
            R(-w,-h*.64f,4,h*.64f,p.Ink);
            for(float y=-h*.64f;y<-3;y+=4)R(1-w,y,2,2,p.Glow);
        }
    }

    private void WindPetals(float x,float y,float radius,PaintBox p,float angle)
    {
        for(int j=0;j<3;j++)
        {
            var tip=Vector2.FromAngle(angle+j*MathF.Tau/3);
            var normal=tip.Orthogonal();
            var c=new Vector2(x,y);
            Q(p.Ink,c,c+tip*radius*.46f+normal*radius*.25f,c+tip*radius,c+tip*radius*.64f-normal*radius*.08f);
            Q(p.Wall,c+tip,c+tip*radius*.46f+normal*radius*.19f,c+tip*radius*.96f);
        }
        Oval(x,y,2,2,p.Ink);Oval(x,y,1.25f,1.25f,p.Rim);
    }
    private void HangingFarm(float w,float h,bool hall,Design d,PaintBox p,float pulse)
    {
        int n=hall?4:d.Form%3==0?3:2;
        float dz=h/n,sign=d.Form%2==0?1:-1;
        float x=0,y=0;
        bool autumn=Season==2 || !d.Live;
        Color leaf=autumn?Dye(0xd88236):p.Roof;
        for(int i=0;i<n;i++)
        {
            float r=w*(1-.52f*i/n);
            x=sign*(w-r)*.85f;y=-(i+1)*dz;
            R(x-r,y,r*2,dz+1,p.Ink);R(x-r+1,y+1,r*2-2,dz-1,p.Wall);
            R(x-r+1,y+1,r*.55f,dz-1,p.Side);
            R(x-r+3,y+3,2*r-6,dz*.39f,p.Ink);
            for(float k=x-r+4;k<x+r-4;k+=5)R(k,y+4,3,dz*.18f,p.Glow);
            if(dz>13)
            {
                R(x-r+2,y+dz-5,2*r-4,2,p.Side);
                for(int j=-1;j<=1;j++)
                {
                    float b=x+j*r*.57f;
                    R(b-3,y+dz-8,6,4,p.Side);R(b-2,y+dz-7,4,2,p.Glow);
                    R(b-3,y+dz-4,7,2,leaf);
                }
            }
            R(x-r-2,y-2,2*r+4,4,p.Ink);R(x-r-1,y,2*r+2,1,p.Rim);
            R(x-r-1,y-3,2*r+2,3,p.Side);
            for(float b=x-r;b<=x+r-2;b+=5)
            {
                float growth=2+((int)(b+r)+d.Form)%3;
                R(b,y-2-growth,4,growth+1,leaf);
                R(b,y-2-growth,3,1,p.Rim);
            }
            if(d.Line==0)
            {
                float a=x-r*sign*.83f;
                R(a-1,y,3,dz,p.Ink);R(a,y,1.6f,dz,p.Glow);
                if(d.Live)R(a,y+(dz-2)*(.5f+pulse*.45f),1.6f,2,p.Wall);
            }
        }
        if(d.Line==1 || hall || d.Transformed && d.Form%2==1)
        {
            float r=hall?18:10;
            float ax=x+sign*4,ay=y-r-4;
            R(ax-1,ay,3,y-ay,p.Ink);R(ax,ay,1,y-ay,p.Wall);
            WindPetals(ax,ay,r,p,_quiet || !d.Live?.3f:_time*1.28f+d.Form);
        }
        else
        {
            Q(p.Ink,new(x-9,y-3),new(x-4,y-12),new(x+10,y-12),new(x+5,y-3));
            Q(p.Side,new(x-7,y-4),new(x-3,y-11),new(x+8,y-11),new(x+4,y-4));
            L(x-4,y-7,x+5,y-7,p.Glow,1);L(x+2,y-11,x-2,y-4,p.Rim);
        }
        if(d.Transformed && hall)
        {
            float tx=-sign*(w-4);
            R(tx-1,-h,2,h*.59f,p.Ink);
            WindPetals(tx,-h,12,p,_quiet || !d.Live?0:_time*1.7f);
        }
    }

    private void GuildHouse(float w,float h,bool hall,Design d,PaintBox p,float pulse)
    {
        float y=-h*(hall?.44f:.68f);
        R(-w,y,w*2,-y,p.Ink);R(-w+1,y+1,w*2-2,-y-2,p.Wall);
        R(-w,y*.41f,w*2,2,p.Side);
        for(float x=3;x<w-4;x+=7)
        for(int j=-1;j<=1;j+=2)
        {
            R(x*j-2,y+3,5,6,p.Ink);R(x*j-1,y+4,3,4,p.Glow);
            R(x*j-3,y+9,7,1,p.Side);
        }
        int n=hall?3:d.Form%2+1;
        float r=w/n;
        for(int i=0;i<n;i++)
        {
            float x=-w+r*(1+2*i),top=y-r*.72f-3;
            Q(p.Ink,new(x-r-2,y+2),new(x,top-2),new(x+r+2,y+2));
            Q(p.Roof,new(x-r,y+1),new(x,top),new(x+r,y+1));
            L(x-r,y,x,top,p.Rim,1.4f);R(x-2,y-5,4,4,p.Ink);
        }
        if(hall)
        {
            R(-9,-h,18,h-9,p.Ink);R(-8,-h+2,16,h-12,p.Side);R(-7,-h+1,11,h-14,p.Wall);
            Q(p.Ink,new(-12,-h+3),new(0,-h-13),new(12,-h+3));
            Q(p.Roof,new(-10,-h+2),new(0,-h-11),new(10,-h+2));
            Oval(0,-h+12,8,8,p.Ink);Oval(0,-h+12,6,6,p.Glow);
            L(0,-h+12,0,-h+7,p.Side,1.4f);L(0,-h+12,4,-h+14,p.Ink,1.4f);
            R(-10,-h+21,20,2,p.Ink);
            for(float v=-h+25;v<-11;v+=8)
            {
                R(-6,v,12,5,p.Side);
                for(int i=-1;i<=1;i++)R(i*4-1,v+1,2,3,p.Glow);
                R(-9,v+5,18,1,p.Ink);
            }
            for(int j=-1;j<=1;j+=2)
            {
                R(j*17-5,-10,10,10,p.Ink);R(j*17-4,-9,8,8,p.Side);
                R(j*17-3,-7,6,2,p.Rim);
            }
            R(-1,-h-25,2,14,p.Ink);
            Q(p.Roof,new(1,-h-24),new(14,-h-22+pulse),new(10,-h-18+pulse),new(1,-h-17));
            if(d.Line==1)for(int i=-1;i<=1;i+=2)R(i*16-2,y+1,4,13,p.Roof);
        }
    }

    // Compact variations for the town square and grounded loading platforms.
    private void Installation(float x,float y,PathKind k,PaintBox p,float pulse,float s,bool advanced)
    {
        R(x-3*s,y-3*s,6*s,4*s,p.Ink);R(x-2*s,y-3*s,4*s,2*s,p.Rim);
        R(x-s,y-11*s,2*s,9*s,p.Ink);
        float top=y-11*s;
        switch(k)
        {
            case PathKind.Mind:
                Facet(x,top+pulse,3*s,5*s,p);
                Nimbus(x,top,6*s,2*s,pulse*2,p,advanced);break;
            case PathKind.Machine:
                BeamLift(x,top+3*s,7*s,p,pulse);break;
            case PathKind.Living:
                Frond(x,y-3*s,x-8*s,top,3*s,p.Ink,p.Wall,p.Glow);
                Bud(x,top+pulse,4.5f*s,p,true);break;
            case PathKind.Digital:
                R(x-4*s,top-4*s,8*s,8*s,p.Ink);R(x-3*s,top-3*s,6*s,6*s,p.Rim);
                R(x-2*s,top-2*s,4*s,4*s,p.Side);
                R(x-s,top-2*s+pulse,2*s,2*s,p.Glow);break;
            case PathKind.Habitat:
                WindPetals(x,top,7*s,p,_quiet?.3f:pulse*1.6f);break;
            default:
                Q(p.Roof,new(x,top),new(x+9*s,top+pulse),new(x+6*s,top+3*s),new(x,top+5*s));
                R(x-s,top-s,2*s,2*s,p.Glow);break;
        }
    }
}
