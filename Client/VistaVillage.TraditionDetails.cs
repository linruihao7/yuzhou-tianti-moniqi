using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    // Public paving keeps a quiet middle value so light roofs and dark
    // silhouettes remain legible in the same neighbourhood.
    private void RouteCourt(float x,float y,Tradition district,StreetPalette local)
    {
        var k=district.School.Focus;
        var p=Pigments(k,district.School.Operating);
        Color stone=Dye(local.Soil).Lerp(p.Side,.37f);
        Color join=stone.Lerp(p.Ink,.24f);
        Color lit=stone.Lerp(p.Wall,.38f);
        for(int r=0;r<2;r++)
        {
            float u=x+r*2,v=y+r*2,w=80-r*4,h=57-r*4;
            Q(r==0?join:stone,new(u+8,v),new(u+w-8,v),new(u+w,v+7),new(u+w,v+h-7),
                new(u+w-8,v+h),new(u+8,v+h),new(u,v+h-7),new(u,v+7));
        }
        float cx=x+40,cy=y+28;
        switch(k)
        {
            case PathKind.Mind:
                for(int j=0;j<3;j++)
                {
                    Oval(cx,cy,31-8*j,21-5*j,lit);Oval(cx,cy,30-8*j,20-5*j,stone);
                }
                for(int k0=0;k0<8;k0++)
                {
                    var u=Vector2.FromAngle(k0*MathF.PI/4);
                    Oval(cx+31*u.X,cy+21*u.Y,2.3f,1.5f,p.Rim);
                }
                break;
            case PathKind.Machine:
                for(int j=-1;j<=1;j+=2)
                {
                    R(x+3,cy+j*10,74,2,join);R(x+3,cy+j*10,74,1,lit);
                    for(int i=0;i<9;i++)R(x+7+i*8,cy+j*10-1,1.5f,4,join);
                }
                for(int j=-1;j<=1;j+=2)for(int i=0;i<4;i++)
                    L(cx-8+i*5,cy+21*j,cx-6+i*5,cy+24*j,p.Rim,1.4f);
                break;
            case PathKind.Living:
            case PathKind.Habitat:
                for(int j=-1;j<=1;j+=2)
                {
                    float u=cx+j*18,v=cy+j*12;
                    Oval(u,v,16,10,join);Oval(u,v-1,15,9,Dye(k==PathKind.Living?0x4d8875u:0x7d984cu));
                    Oval(u,v-2,13,6,Dye(0x519d9b));Oval(u-1,v-3,10,3,Dye(0x74b49a));
                    R(u-8,v-3,8,1,Dye(0xc3e7bf));
                    for(int i=-1;i<=1;i++)Lily(u+i*6,v+i*2,i+2);
                }
                break;
            case PathKind.Digital:
                for(int j=0;j<3;j++)
                {
                    float v=y+9+j*16;
                    L(x+3,v,cx-9,v,lit,1.6f);L(cx-9,v,cx,v+6,lit,1.6f);
                    R(cx,v+5,34,1.6f,lit);R(cx+30,v+4,4,4,p.Rim);
                }
                break;
            default:
                for(int j=0;j<6;j++)
                {
                    float v=y+7+j*8;
                    R(x+5,v,70,1,join);
                    for(int i=0;i<4;i++)R(x+7+i*16+j%2*7,v,1,8,join);
                }
                break;
        }
    }

    // A short street wing gives different addresses a different outline.
    // These structures share the lot's picking transform with the front door.
    private void StreetWing(float w,float h,int lot,Design d,PaintBox p)
    {
        float sign=d.Form%2==0?1:-1;
        float x=sign*(w-2),baseY=-Math.Min(h*.57f,18);
        if(lot==-3 || lot==-6 || d.Form%3==1)
        {
            switch(d.Kind)
            {
                case PathKind.Mind:
                    Oval(x,-3,6,2,p.Ink);R(x-3,baseY,6,-baseY-3,p.Wall);
                    R(x-1,baseY+2,2,-baseY-6,p.Side);
                    Oval(x,baseY,5,4,p.Roof);R(x-5,baseY,10,1.5f,p.Rim);
                    Facet(x,baseY-5,1.8f,3,p);break;
                case PathKind.Machine:
                    R(x-4,baseY-4,8,4-baseY,p.Ink);R(x-3,baseY-3,6,2-baseY,p.Side);
                    for(float y=baseY-2;y<-3;y+=4)R(x-2,y,5,1.5f,p.Rim);
                    R(x-5,baseY-5,10,2,p.Roof);break;
                case PathKind.Living:
                    L(x,-1,x-sign*5,baseY,p.Ink,4);L(x,-1,x-sign*5,baseY,p.Rim,2);
                    Bud(x-sign*3,baseY+5,5,p,false);
                    Frond(x,-2,x+sign*6,-11,3,p.Side,p.Roof,p.Rim);break;
                case PathKind.Digital:
                    for(int i=0;i<3;i++)
                    {
                        R(x-3,-6-i*6,7,5,p.Ink);R(x-2,-5-i*6,5,3,p.Wall);
                        R(x-2,-5-i*6,2,2,i%2==1?p.Glow:p.Rim);
                    }
                    break;
                case PathKind.Habitat:
                    R(x-4,baseY,8,-baseY,p.Side);R(x-3,baseY+1,6,-baseY-3,p.Wall);
                    for(int i=-1;i<=1;i++)R(x+i*3-1,baseY-3,3,5+i,p.Roof);
                    R(x-5,baseY,10,2,p.Ink);R(x-2,-6,4,4,p.Side);break;
                default:
                    R(x-4,baseY,8,-baseY,p.Side);
                    Q(p.Roof,new(x-6,baseY+1),new(x,baseY-6),new(x+6,baseY+1));
                    R(x-2,baseY+2,4,5,p.Glow);break;
            }
        }
        else if(d.Form%3==0)
        {
            R(x-4,-4,8,4,p.Side);R(x-4,-4,8,1.5f,p.Rim);
            for(int i=-1;i<=1;i++)R(x+i*3-1,-7+i,2,3-i,p.Roof);
        }
    }

    // Attach to the surveyed roof, rather than to the centre of a parcel.
    private void Retrofit(Outpost f,float x,float y,float w)
    {
        if(f.State.Level<1 || YardArt(f) is not {} a)return;
        var k=a.School.Focus;
        bool live=a.School.Operating && f.State.Active;
        var p=Pigments(k,live);
        float wave=live && !_quiet?MathF.Sin(_time+f.State.Kind):0;
        float h=4+f.State.Level*2+(a.Changed?4:0);
        switch(k)
        {
            case PathKind.Mind:
                for(int i=-1;i<=1;i+=2)
                {
                    Q(p.Wall,new(x+i*w-2,y+1),new(x+i*w,y-h),new(x+i*w+2,y+1));
                    R(x+i*w-1,y-h,2,3,p.Rim);
                }
                Facet(x,y-h*.56f+wave,3,h*.47f,p);
                Nimbus(x,y-h*.45f,w+2,3,wave,p,a.Changed);break;
            case PathKind.Machine:
                R(x-w,y-h,4,h,p.Ink);R(x-w+1,y-h,2,h,p.Roof);
                if(f.State.Level>=2)BeamLift(x-w+2,y-h+1,w*1.66f,p,wave);
                else R(x-w-1,y-h,6,2,p.Rim);break;
            case PathKind.Living:
                for(int i=-1;i<=1;i+=2)
                    Frond(x,y,x+i*(w+2),y-h+wave*i,4,p.Ink,Dye(live?0x56bd8fu:0x9d7256u),p.Glow);
                Bud(x,y-h*.52f,3+f.State.Level,p,true);break;
            case PathKind.Digital:
                for(int i=-1;i<=1;i++)
                {
                    float z=h-(i==0?0:4-i);
                    R(x+i*5-2,y-z,4,z,p.Ink);
                    R(x+i*5-1,y-z+1,2,Math.Min(5,z-1),i==0?p.Glow:p.Rim);
                }
                break;
            case PathKind.Habitat:
                R(x-w,y-2,2*w,3,p.Roof);
                R(x-1,y-h,2,h,p.Ink);WindPetals(x,y-h,5+f.State.Level,p,live&&!_quiet?_time*1.4f:0);break;
            default:
                R(x-1,y-h,2,h,p.Ink);
                Q(p.Roof,new(x,y-h),new(x+w,y-h+wave),new(x+w-2,y-h+5),new(x,y-h+4));break;
        }
        R(x-w-1,y,2*w+2,1.7f,p.Ink);R(x-w,y-1,2*w,1,p.Rim);
        if(a.Service(f.State.Kind)!=k)
        {
            var support=Pigments(a.School.Second,live);
            for(int side=-1;side<=1;side+=2)
            {
                R(x+side*w-2,y-3,4,4,support.Ink);R(x+side*w-1,y-3,2,2,support.Roof);
            }
        }
    }
}
