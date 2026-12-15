using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    private Tradition? YardArt(Outpost f)
    {
        if(_earth?.HasPaths!=true)return null;
        var style=Home(f.Civ,f.Region)?.Art;
        return style is {PublicWorks:true} a && a.Public>=2+f.State.Kind%4?a:null;
    }
    private PaintBox? YardPaint(Outpost f)
    {
        if(YardArt(f) is not {} a)return null;
        var paint=Pigments(a.School.Focus,a.School.Operating && f.State.Active,f.State.Kind);
        var fitting=a.Service(f.State.Kind);
        return fitting==a.School.Focus?paint:paint with{Rim=Dye(Craft(fitting).Roof)};
    }

    // Every terminal fits inside the existing bay and leaves room in front
    // for the driver, the bed and the visible material on it.
    private void RouteBerth(Outpost f,bool receiving)
    {
        if(f.State.Level<1 || YardArt(f) is not {} a)return;
        var k=receiving?a.School.Focus:a.Service(f.State.Kind);
        bool active=a.School.Operating && f.State.Active && !f.Work.Closed;
        var p=Pigments(k,active);
        float pulse=active && !_quiet?MathF.Sin(_time*1.32f+f.Seed%13):0;
        R(-9,-4,18,1.5f,p.Roof);
        if(!receiving || a.Changed)
            Installation(-6,-4,k,p,pulse,f.Age<4?.61f:.8f,a.Changed);
        R(8,-7,1.4f,5,p.Ink);R(7,-8,3,2,p.Glow);
    }
    private void CargoTail(float x,float y,PathKind k,PaintBox p,bool high,float swing)
    {
        float top=y-(high?6:4);
        switch(k)
        {
            case PathKind.Mind:
                L(x+2,y,x-1,top,p.Rim,1.5f);
                Facet(x-1,top+swing,1.6f,2.5f,p);
                if(high)L(x+1,y,x-3,y-2,p.Glow,1.5f);
                break;
            case PathKind.Machine:
                R(x,y-5,2,6,p.Ink);R(x,top,4,2,p.Roof);
                for(int j=0;j<3;j++)L(x+1+j*3,y+1,x+3+j*3,y-2,p.Rim,1.4f);
                break;
            case PathKind.Living:
                Frond(x+4,y,x-2,top+1+swing,3,p.Ink,p.Roof,p.Wall);
                if(high)Frond(x+4,y,x+1,top-2,2,p.Side,p.Wall,p.Glow);
                break;
            case PathKind.Digital:
                R(x,y-3,3,4,p.Side);R(x-1,top+1+swing,2,2,p.Rim);
                if(high)R(x+2,top-2+swing,2.4f,2.4f,p.Glow);
                break;
            case PathKind.Habitat:
                R(x,top,1.4f,y-top,p.Ink);
                Q(p.Wall,new(x,top-1),new(x+6,y-2),new(x+1,y-1));
                L(x,top,x+5,y-2,p.Side,1.5f);
                break;
            default:
                R(x,top-2,1.4f,y-top+2,p.Ink);R(x,top-2,5,3,p.Roof);
                R(x+2,top-2,1,3,p.Rim);break;
        }
    }

    // Silhouette and running gear vary, cab and load origins do not.
    private void Chassis(PathKind k,PaintBox p,bool high,bool moving,float phase)
    {
        bool hover=high && k is PathKind.Mind or PathKind.Digital;
        if(k==PathKind.Machine)
        {
            R(-9,-3,18,5,p.Ink);R(-8,-2,16,3,p.Side);
            for(int i=-6;i<=6;i+=4)
            {
                R(i-1,-2,2,2,p.Wall);R(i-1+(moving?MathF.Sin(phase):0),0,2,1,p.Ink);
            }
            return;
        }
        for(int i=-1;i<=1;i+=2)
        {
            float x=i*5;
            if(hover)
            {
                R(x-4,-3,8,2,p.Ink);
                if(k==PathKind.Mind)Oval(x,-1,4,1.3f,p.Rim);
                else R(x-3,-1,6,1.3f,p.Rim);
                R(x-1,0,2,1,p.Glow);
            }
            else if(k==PathKind.Living && high)
            {
                float shift=moving?MathF.Sin(phase+i)*1.6f:0;
                for(int j=-1;j<=1;j+=2)
                {
                    float toe=x+j*3+shift*j;
                    L(x,-4,toe,1,p.Ink,2.2f);R(toe-1,0,2.8f,1,p.Wall);
                }
            }
            else
            {
                Oval(x,-1,2.8f,2.8f,p.Ink);Oval(x,-1,1.55f,1.55f,k==PathKind.Habitat?p.Roof:p.Rim);
                R(x-.55f,-1.5f,1.1f,1.1f,p.Side);
            }
        }
    }

    private void RouteCoach(Tradition a,int index,bool rail,float clock)
    {
        var k=rail?a.School.Focus:a.Service(index);
        var p=Pigments(k,a.School.Operating,index);
        float r=rail?11:8, roof=rail?-13:-9;
        bool high=a.Changed;
        float wave=_quiet?0:MathF.Sin(clock*3+index);
        Oval(0,0,r+1,2,Dye(0x142233,.34f));
        switch(k)
        {
            case PathKind.Mind:
                Q(p.Ink,new(-r-1,-9),new(-2,roof-1),new(r+1,-5),new(r-2,-2),new(-r+1,-2));
                Q(p.Wall,new(-r,-8),new(-2,roof),new(r,-5),new(r-3,-3),new(-r+2,-3));
                L(-r,-7,-r-2,roof-3,p.Rim,2);
                if(high)Nimbus(0,roof-1+wave,6,1.7f,0,p);break;
            case PathKind.Machine:
                R(-r,roof,2*r,-roof-2,p.Ink);R(-r+1,roof+1,2*r-2,-roof-4,p.Roof);
                R(-r,roof-3,6,4,p.Ink);R(-r+1,roof-2,4,1,p.Wall);
                R(r-2,-5,3,3,p.Rim);
                for(int j=-6;j<=1;j+=3)L(j,-3,j+2,-6,p.Ink,1.4f);
                break;
            case PathKind.Living:
                Oval(0,roof*.55f,r+1,-roof*.56f,p.Ink);
                Oval(0,roof*.56f,r,-roof*.45f,p.Roof);
                Frond(-1,roof+3,-r-2,roof-3+wave,3,p.Ink,p.Wall,p.Rim);break;
            case PathKind.Digital:
                R(-r,roof,2*r-2,-roof-2,p.Ink);R(r-3,roof+3,4,-roof-5,p.Roof);
                R(-r,roof+1,2*r-2,1,p.Glow);R(-r,-4,2*r,1.6f,p.Rim);
                if(high)R(-r+1,roof-4+wave,5,2,p.Rim);break;
            case PathKind.Habitat:
                R(-r+1,roof,2*r-2,-roof-2,p.Ink);R(-r+2,roof,2*r-4,-roof-3,p.Wall);
                Q(p.Roof,new(-r-1,roof-2),new(r-1,roof-3),new(r+1,roof),new(-r,roof+1));
                L(-r,roof-2,r-1,roof-3,p.Rim,1.3f);
                if(high)Q(p.Wall,new(-r,roof-7),new(-r+6,roof-3),new(-r,roof-3));break;
            default:
                R(-r,roof,2*r,-roof-1,p.Ink);R(-r+1,roof+1,2*r-2,-roof-3,p.Roof);
                for(int j=-6;j<=5;j+=4)R(j,roof-1,2,2,p.Wall);break;
        }
        for(int i=0;i<(rail?4:3);i++)
        {
            float x=-r+3+i*4.3f;
            R(x,-9,3.6f,3.6f,p.Ink);R(x+.45f,-8.4f,2.6f,2.1f,p.Glow);
        }
        R(r-1,-5,1.7f,1.6f,p.Rim);
        Chassis(k,p,high,true,_quiet?0:clock*7);
    }
    private void FreightDress(Outpost f,Tradition fleet)
    {
        // A joint workshop can supply undercarriages to another tradition.
        // Retain the owner's silhouette, paint and driver in the upper half.
        var k=fleet.School.Focus;
        var chassis=fleet.Service(f.State.Kind);
        bool moving=f.Moving && !f.Work.Closed && !f.Hold.HasValue && !_quiet;
        float phase=moving?_time*7:0;
        var p=Pigments(k,fleet.School.Operating && !f.Work.Closed);
        R(-9,-6,18,3,p.Side);R(-9,-5,18,1.5f,p.Rim);
        CargoTail(-9,-7,k,p,fleet.Changed,MathF.Sin(phase)*.6f);
        if(fleet.Changed)
        {
            switch(k)
            {
                case PathKind.Mind:
                    Q(p.Wall,new(-10,-8),new(-6,-6),new(8,-6),new(6,-3),new(-7,-3));
                    R(-6,-5,10,1.35f,p.Roof);break;
                case PathKind.Digital:
                    R(-9,-6,17,3,p.Ink);
                    for(int n=0;n<4;n++)R(-8+4*n,-6,3,1.6f,n==0?p.Glow:p.Rim);
                    break;
                case PathKind.Habitat:
                    L(-8,-4,4,-4,p.Wall,2);
                    for(int n=-7;n<4;n+=4)R(n,-6,2,3,p.Roof);
                    break;
                case PathKind.Living:
                    Frond(-6,-3,1,-8,2,p.Side,p.Roof,p.Rim);break;
            }
        }
        if(f.Age>=4)
        {
            switch(k)
            {
                case PathKind.Mind:
                    Q(p.Wall,new(7,-11),new(11,-5),new(7,-5));R(1,-12,6,1.5f,p.Rim);
                    if(fleet.Changed)Nimbus(5,-14+MathF.Sin(phase)*.55f,5,1.5f,-1,p);
                    break;
                case PathKind.Machine:
                    R(1,-12,8,2,p.Roof);R(8,-9,2,5,p.Ink);R(7,-5,3,2,p.Rim);
                    R(2,-13,6,1,p.Wall);R(8,-8,1.6f,2,p.Glow);break;
                case PathKind.Living:
                    Frond(8,-10,1,-15,3.4f,p.Ink,p.Roof,p.Rim);Oval(8,-6,2,2,p.Wall);break;
                case PathKind.Digital:
                    R(1,-12,6,2,p.Rim);R(7,-10,2,4,p.Roof);R(7,-7,3,1,p.Glow);
                    if(fleet.Changed){R(1,-15,3,2,p.Glow);R(6,-15,2,2,p.Rim);}
                    break;
                case PathKind.Habitat:
                    Q(p.Roof,new(0,-10),new(1,-13),new(9,-13),new(10,-10));R(1,-13,7,1,p.Wall);
                    if(fleet.Changed)
                    {
                        Q(p.Ink,new(1,-13),new(2,-19),new(9,-13));
                        Q(p.Wall,new(2,-13),new(2,-18),new(8,-13));
                    }
                    break;
                default:R(1,-12,8,2,p.Roof);R(7,-6,3,1.6f,p.Wall);break;
            }
            if(f.Driver is {} driver && Uniform(f,driver.Id) is {Changed:true} suit)
            {
                var mask=Pigments(suit.Kind,suit.Live);
                R(4,-9,3,1.3f,mask.Roof);R(6,-8,1,1,mask.Glow);
            }
        }
        Chassis(chassis,chassis==k?p:Pigments(chassis,fleet.School.Operating),fleet.Changed,moving,phase);
    }
}
