using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    // Only the metal rim is opaque. The sky in the middle of a halo must
    // stay transparent to both drawing and picking.
    private void Nimbus(float x,float y,float w,float h,float tilt,PaintBox p,bool broken=false)
    {
        Vector2 a=new(x+w,y+tilt);
        for(int i=1;i<=16;i++)
        {
            float angle=i*MathF.PI/8,u=MathF.Cos(angle);
            Vector2 b=new(x+w*u,y+h*MathF.Sin(angle)+tilt*u);
            if(!broken || i%8 is not (1 or 2))
            {
                DrawLine(a,b,p.Ink,3.1f);
                DrawLine(a,b,i>8?p.Rim:p.Glow,1.65f);
            }
            a=b;
        }
    }

    private void Facet(float x,float y,float w,float h,PaintBox p)
    {
        Q(p.Ink,new(x-w-1,y),new(x,y-h-1),new(x+w+1,y),new(x,y+h+1));
        Q(p.Roof,new(x-w,y),new(x,y-h),new(x+w,y),new(x,y+h));
        Q(p.Glow,new(x-w,y),new(x,y-h),new(x,y+h*.47f));
        Q(p.Side,new(x,y+h*.47f),new(x+w,y),new(x,y+h));
    }

    private void Sanctuary(float w,float h,bool hall,Design d,PaintBox p,float pulse)
    {
        bool high=d.Transformed, song=d.Line==1 || !hall && d.Form%3==2;
        int spires=hall?3:1;
        for(int i=0;i<spires;i++)
        {
            float x=i==0?0:(i==1?-1:1)*w*.73f;
            float r=hall?(i==0?10:5):w*(d.Form%2==0?.55f:.71f);
            float y=-h*(i==0?1:i==1?.61f:.73f);
            // Fluted ivory buttresses hold the split purple vault.
            Q(p.Ink,new(x-r-4,0),new(x-r,y*.8f),new(x,y-5),new(x+r,y*.8f),new(x+r+4,0));
            Q(p.Wall,new(x-r-2,-1),new(x-r+1,y*.78f),new(x,y-1),new(x+r-1,y*.78f),new(x+r+2,-1));
            Q(p.Side,new(x+1,y+1),new(x+r-1,y*.78f),new(x+r+2,-1),new(x+r*.4f,-1));
            R(x-1.5f,y*.68f,3,-y*.5f,p.Ink);R(x-1,y*.66f,1.6f,-y*.47f,p.Glow);
            float top=y-(song?2:hall?16:6);
            if(song)
            {
                Oval(x,y*.81f,r+1,-y*.21f,p.Ink);Oval(x,y*.81f,r,-y*.19f,p.Roof);
                Oval(x-r*.23f,y*.89f,r*.42f,-y*.068f,p.Wall);
            }
            else
            {
                Q(p.Roof,new(x-r,y*.77f),new(x,top),new(x+r,y*.77f));
                Q(p.Side,new(x,top),new(x+r,y*.77f),new(x+1,y*.74f));
                L(x-r,y*.77f,x,top,p.Rim,1.4f);
            }
            Oval(x,y*.75f,r+2,2.3f,p.Ink);Oval(x,y*.75f-1,r+1,1.4f,p.Rim);
            if(i==0 && (hall || high && d.Form%3!=0))
            {
                float dy=high?pulse*2:0;
                if(high)
                {
                    Facet(0,top-6+dy,4,hall?9:5,p);
                    Nimbus(0,y*.8f+dy,w*1.14f,w*.29f,pulse*4+4,p);
                    if(hall)Nimbus(0,top-6+dy,17,12,-5,p,true);
                }
                else Facet(0,top-2,2.5f,4,p);
            }
        }
        if(hall)
        {
            for(int i=-1;i<=1;i+=2)
            {
                L(i*w*.73f,-h*.37f,i*7,-h*.51f,p.Side,4);
                L(i*w*.73f,-h*.38f,i*7,-h*.52f,p.Rim,1.6f);
                R(i*w*.73f-2,-h*.36f,4,5,p.Glow);
            }
        }
        float baseY=-Math.Min(h*.44f,hall?24:13);
        Oval(0,baseY,w,5,p.Ink);Oval(0,baseY-1,w-1,4,p.Roof);
        R(-w,baseY,2*w,-baseY,p.Ink);
        int arches=hall?7:d.Form%2==1?5:3;
        float span=2*w/arches;
        for(int i=0;i<arches;i++)
        {
            float x=-w+span*i;
            R(x+1,baseY+1,span-2,-baseY-1,p.Wall);
            Oval(x+span*.5f,baseY+5,span*.34f,3,p.Side);
            R(x+span*.16f,baseY+5,span*.68f,-baseY-5,p.Side);
            R(x+span*.43f,baseY+4,1.3f,3,p.Glow);
        }
        R(-w-1,baseY-1,2*w+2,1.7f,p.Rim);
        if(hall)Nimbus(0,baseY-7,w*.82f,5,0,p);
    }

    private void BeamLift(float x,float y,float reach,PaintBox p,float wave)
    {
        float a=x+reach;
        R(x-2,y-9,4,13,p.Ink);R(x-1,y-8,2,11,p.Rim);
        L(x,y-8,a,y,p.Ink,1.4f);
        R(Math.Min(a,x)-3,y-1,Math.Abs(reach)+7,4,p.Ink);
        R(Math.Min(a,x)-2,y,Math.Abs(reach)+5,2,p.Roof);
        float at=x+reach*(.71f+.18f*wave),drop=y+10-wave*3;
        R(at-.6f,y+2,1.2f,drop-y-2,p.Ink);
        R(at-2,drop-1,4,4,p.Ink);R(at-1,drop,2,2,p.Rim);
    }

    private void GantryHouse(float w,float h,bool hall,Design d,PaintBox p,float pulse)
    {
        int side=d.Form%2==0?1:-1;
        float mast=side*w*.49f;
        float top=-h;
        R(mast-5,top,10,h,p.Ink);R(mast-3,top+1,6,h-2,p.Side);
        for(float y=top+5;y<-4;y+=8)L(mast-3,y,mast+3,y+5,p.Wall,1.3f);
        float deck=-h*(hall?.61f:.77f);
        R(-w,deck,w*2,-deck,p.Ink);
        float a=-side*w*.57f;
        R(a-3,deck-8,6,10,p.Ink);R(a-2,deck-6,4,6,p.Roof);
        R(a-4,deck-9,8,2,p.Wall);
        for(int i=0;i<4;i++)
        {
            float x=-w+1+i*w*.5f;
            R(x,deck+2,w*.5f-2,-deck-3,i%2==0?p.Side:p.Wall);
            R(x+1,deck+4,w*.5f-4,4,p.Ink);
            R(x+1,deck+4,w*.5f-4,1.6f,p.Glow);
        }
        for(float v=deck+11;v<-6;v+=7)
        {
            R(-w+1,v,2*w-2,1.4f,p.Ink);
            for(int i=1;i<4;i++)
            {
                float u=-w+2+i*w*.5f;
                R(u,v+2,w*.5f-4,3,p.Ink);
                R(u,v+2,w*.5f-5,1.3f,i==2?p.Glow:p.Rim);
            }
        }
        for(int n=-1;n<=1;n+=2)R(n*(w-1)-1,deck,2,-deck,p.Side);
        int floors=hall?(d.Transformed?5:3):d.Transformed?2:1;
        for(int i=0;i<floors;i++)
        {
            float y=deck-(i+1)*(h+deck)/floors;
            float x=mast+(i%2==0?-side*5:0);
            float r=hall?(i%2==0?13:9):7;
            R(x-r-1,y,2*r+2,8,p.Ink);R(x-r,y+1,2*r,5,i%2==0?p.Roof:p.Side);
            R(x-r,y+1,2*r,1,p.Rim);
            if(d.Live || i==0)
            {
                R(x-r+1,y+3,r,2,p.Ink);R(x-r+1,y+3,r*.7f,1.4f,p.Glow);
                R(x+r-3,y+2,2,4,p.Wall);
            }
            else L(x-r,y+1,x+r,y+6,p.Ink,2);
        }
        if(d.Line==0 && (hall || d.Transformed && d.Form%2==0))
            BeamLift(mast,top-2,-side*w*1.34f,p,pulse);
        else
        {
            float r=hall?12:6;
            Oval(mast,top,r+1,r+1,p.Ink);
            Oval(mast,top,r-1,r-1,p.Roof);
            for(int j=0;j<6;j++)
            {
                var u=Vector2.FromAngle(j*MathF.PI/3+pulse);
                L(mast+u.X*2,top+u.Y*2,mast+u.X*(r+2),top+u.Y*(r+2),p.Ink,2);
            }
            Oval(mast,top,2,2,p.Glow);
        }
        // Cutouts around a working vertical hoist.
        float liftX=-side*w*.63f, liftY=deck*.55f+pulse*(-deck*.25f);
        R(liftX-4,deck,8,-deck,p.Ink);
        for(int j=-1;j<=1;j+=2)R(liftX+j*2.5f-.5f,deck,1,-deck,p.Wall);
        R(liftX-4,liftY,8,5,p.Roof);R(liftX-3,liftY+1,6,1.4f,p.Glow);
        R(-w-1,deck-1,2*w+2,2.4f,p.Ink);R(-w,deck-1,2*w,1.3f,p.Rim);
        for(float x=-w;x<w-4;x+=6)L(x,-2,x+2,-5,p.Rim,2);
    }

    private void Bud(float x,float y,float r,PaintBox p,bool ripe)
    {
        Oval(x,y,r,r*1.26f,p.Ink);
        Oval(x,y-.6f,r-1,r*1.22f-1,p.Side);
        Oval(x-r*.15f,y-r*.19f,r*.78f,r*.95f,ripe?p.Roof:p.Wall);
        Oval(x-r*.31f,y-r*.53f,r*.37f,r*.31f,p.Rim);
        Q(p.Ink,new(x-r*.44f,y+r*.28f),new(x,y-r*.08f),new(x+r*.44f,y+r*.28f),new(x,y+r*.95f));
        Oval(x,y+r*.31f,r*.27f,r*.32f,p.Glow);
    }
    private void Frond(float x,float y,float u,float v,float r,Color edge,Color leaf,Color vein)
    {
        float cx=(x+u)*.5f,cy=(y+v)*.5f;
        float dx=x==u?r:MathF.CopySign(r,u-x);
        Q(edge,new(x,y),new(cx-dx*.62f,cy-r),new(u,v),new(cx+dx*.73f,cy+r));
        Q(leaf,new(x,y),new(cx-dx*.5f,cy-r*.76f),new(u,v),new(cx+dx*.52f,cy+r*.65f));
        L(x,y,u,v,vein,1.05f);
    }
    private void CoralHome(float w,float h,bool hall,Design d,PaintBox p,float pulse)
    {
        Color leaf=Dye(d.Live?0x46ad91u:0x977050u);
        float y=-h*.77f;
        for(int i=-2;i<=2;i++)
        {
            float x=i*w*.5f,neck=x*.4f;
            float bend=-h*(.23f+.09f*Math.Abs(i));
            L(x,0,neck,bend,p.Ink,6);L(neck,bend,-neck*.4f,y,p.Ink,7);
            L(x,0,neck,bend,p.Wall,3);L(neck,bend,-neck*.4f,y,p.Side,5);
            L(neck-1,bend,-neck*.4f-1,y,p.Wall,1.35f);
        }
        if(hall || d.Transformed)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float ax=side*w*.83f,ay=y*(side<0?.74f:.92f);
                L(0,y*.47f,ax,ay,p.Ink,6);L(0,y*.47f,ax,ay,p.Wall,3);
                Bud(ax,ay,w*.38f,p,side<0);
                if(hall)Bud(-ax*.78f,y*.38f,w*.32f,p,false);
            }
        }
        var green=Dye(d.Live?0x13494fu:0x584344u);
        int leaves=d.Line==1?3:2;
        for(int i=0;i<leaves;i++)
        {
            float root=y*(.43f+.27f*i);
            for(int side=-1;side<=1;side+=2)
            {
                float tx=w*side*(.91f+i*.19f);
                Frond(0,root,tx,root-7+pulse*1.3f-4*i,4+i,green,leaf,p.Glow);
            }
        }
        float r=w*(hall?.57f:d.Form%2==1?.55f:.66f);
        if(!hall && d.Form%3==0)
        {
            Bud(-r*.79f,y+3,r*.75f,p,true);
            Bud(r*.81f,y-1,r*.68f,p,false);
        }
        else Bud(0,y,r,p,d.Form%3!=1 || hall);
        if(hall)
        {
            for(int i=-1;i<=1;i+=2)
            {
                L(i*4,y*.39f,i*9,-6,p.Wall,4);
                Bud(i*9,-11,4,p,false);
            }
        }
        if(d.Transformed && (hall || d.Form%3!=0))
        {
            float cap=y-r*1.02f;
            for(int i=-1;i<=1;i++)
            {
                float x=i*r*.94f+1.5f*pulse,top=cap-(i==0?12:6);
                L(0,cap+2,x,top,p.Side,2);
                Oval(x,top,3,4,p.Ink);Oval(x,top,2,3,i==0?p.Glow:p.Rim);
            }
        }
        if(d.Line==0)
        {
            Oval(0,-3,w*.87f,3,green);Oval(0,-4,w*.8f,2,leaf);
        }
        else for(int i=-1;i<=1;i+=2)Bud(i*w*.54f,-6,4,p,true);
    }
}
