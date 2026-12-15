using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    private readonly record struct Costume(PathKind Kind,bool Changed,bool Live,int Line);

    // The named people on the road represent household shares. Their IDs
    // are NOT IDs in the census. Show a stable sample of the actual vote.
    private static Costume? StreetWear(Resident p)
    {
        if(p.Home.Art is not {} a || !a.PilotWorks)return null;
        if(!a.PublicWorks && p.Role is not (Trade.Watcher or Trade.Miller))return null;
        var s=a.School;
        if(a.Changed && s.Participants+s.Holdouts>0)
        {
            int total=s.Participants+s.Holdouts,n=p.Home.People.Count;
            int keep=Math.Clamp((int)MathF.Round(n*(float)s.Holdouts/total),s.Holdouts>0 && n>1?1:0,
                s.Participants>0 && n>1?n-1:n);
            if(p.Index<keep)return null;
        }
        else if((p.Index+1)%5==0)return null;
        return new(a.Mixed && p.Role is Trade.Builder or Trade.Driver?s.Second:s.Focus,
            a.Changed && s.Participants>0 && p.Role!=Trade.Builder,s.Operating,s.Line);
    }
    // A real worker keeps their own decision when changing jobs or towns.
    private Costume? Uniform(Outpost f,int worker)
    {
        var art=Home(f.Civ,f.Region)?.Art;
        if(_earth is not {HasPaths:true} w)return null;
        if(w.PersonAtWork(worker) is {} member && w.PersonPath(member.Id) is {} choice)
        {
            if(choice==PathKind.Common)return null;
            return new(choice,true,art?.School.Operating==true,art?.School.Line??0);
        }
        if(art is not {PublicWorks:true} a)return null;
        return new(a.School.Focus,false,a.School.Operating,a.School.Line);
    }
    internal PathKind? WorkerChoice(OnSite w)=>Uniform(w.Site,w.Worker.Id) is {Changed:true} uniform?uniform.Kind:null;
    private void Robe(Costume cut,float stride,int key,bool worker)
    {
        var p=Pigments(cut.Kind,cut.Live,key%7);
        Color trim=cut.Line==1?p.Wall:p.Rim;
        float y=worker?-7:-9;
        float a=worker?2.9f:3.9f;
        float wave=_quiet?0:stride;
        // Room for gait, tools, hands and actual cargo in front of the coat.
        switch(cut.Kind)
        {
            case PathKind.Mind:
                Q(p.Ink,new(-a,y),new(a,y),new(a+1,-1),new(-a-2+wave,-1));
                Q(p.Roof,new(-a+1,y),new(a-1,y),new(a,-2),new(-a-1+wave,-2));
                L(-a,y,1,-4,p.Wall,1.4f);L(a-1,y,-1,-2,trim,1.35f);
                R(-a-1+wave,-2.5f,2*a+1,1.3f,trim);
                break;
            case PathKind.Machine:
                R(-a,y,2*a,-y-2,p.Ink);R(-a+1,y,2*a-2,3,p.Roof);
                R(-a-1,y,2.6f,4,p.Side);R(-a-1,y,2.6f,2,trim);
                R(0,y+1,2,1.7f,p.Glow);
                if(cut.Changed)
                {
                    R(-3+stride,-4,2,4,p.Wall);R(1-stride,-4,2,4,p.Wall);
                    R(-4+stride,-1,4,1.5f,p.Ink);R(1-stride,-1,4,1.5f,p.Ink);
                }
                break;
            case PathKind.Living:
                R(-a+1,y,2*a-2,-y-2,p.Side);
                Frond(1,y,-a-2+wave,-2,2.9f,p.Ink,p.Roof,p.Rim);
                Frond(0,y,a+1,-3,2.2f,p.Side,p.Wall,p.Glow);
                if(cut.Changed)Frond(-a,y+1,-a-4,y-4+wave,2,p.Ink,p.Roof,p.Glow);
                break;
            case PathKind.Digital:
                R(-a,y,a*2,-y-2,p.Ink);R(-a+1,y+1,2*a-2,3,p.Roof);
                R(-a,y+1,1.4f,5,p.Rim);R(-a,y+5,a+1,1.2f,p.Rim);
                R(0,y+1,2,2,p.Glow);
                if(cut.Changed)
                {
                    R(-a-2,y-1+wave,2.4f,2.4f,p.Rim);
                    R(-a-3,y+3+wave,1.7f,1.7f,p.Glow);
                }
                break;
            case PathKind.Habitat:
                R(-a,y,2*a,-y-2,p.Side);
                Q(p.Wall,new(-a,y),new(a,y),new(a+1,-4),new(-2,-3));
                R(-a-1,y+1,3,5,p.Roof);R(-a-1,y+2,3,1,trim);
                L(-a,y,a,-5,p.Side,1.5f);
                break;
            default:
                R(-a,y,2*a,-y-2,p.Side);R(-a+1,y,2*a-2,4,p.Roof);
                R(-a,y+3,2*a,1,trim);R(-1,y+1,2,2,p.Wall);
                break;
        }
    }

    private void Crown(Costume cut,float stride,bool worker,bool hardHat=false)
    {
        var p=Pigments(cut.Kind,cut.Live);
        float y=worker?-12:-16;
        float w=worker?3.4f:4.55f;
        bool asc=cut.Changed;
        float sway=_quiet?0:stride;
        switch(cut.Kind)
        {
            case PathKind.Mind:
                Q(p.Ink,new(-w,y+1),new(-2,y-4),new(2,y-4),new(w,y+1));
                R(-w,y-1,2*w,2.5f,p.Roof);
                R(-w,y,2*w,1,p.Rim);R(0,y,2,2,p.Glow);
                if(asc)
                {
                    float top=y-5+sway*.45f;
                    Oval(0,top,w+1.8f,1.7f,p.Rim);Oval(0,top,w,1,p.Side);
                    R(-w-1,y+1,2,3,p.Wall);R(w,y+1,1,3,p.Glow);
                }
                break;
            case PathKind.Machine:
                R(-w,y-2,2*w,4,p.Ink);R(-w+1,y-2,2*w-2,2.6f,p.Roof);
                R(-w-1,y,2*w+2,1.4f,p.Rim);
                R(-w-1,y+1,2.7f,3.6f,p.Side);R(-w-1,y+2,1.5f,1.5f,p.Glow);
                if(asc)
                {
                    R(-w+1,y+1,2*w-1,4,p.Ink);R(-2,y+2,5,1.4f,p.Glow);
                    R(-1,y+4,3,1,p.Wall);
                }
                break;
            case PathKind.Living:
                Oval(-.5f,y,w+.7f,2.5f,p.Side);
                Frond(.5f,y+1,-w-1,y-4+sway,2.7f,p.Ink,p.Roof,p.Rim);
                if(asc)
                {
                    Frond(0,y,w+1,y-4-sway,2,p.Ink,p.Wall,p.Glow);
                    R(-w,y+1,2.1f,3,p.Roof);
                }
                Oval(.5f,y,1.4f,1.6f,p.Glow);
                break;
            case PathKind.Digital:
                R(-w,y-2,2*w,3.5f,p.Ink);R(-w+1,y-1,2*w-2,1,p.Rim);
                R(-w-1,y,2,4,p.Roof);R(-w-2,y+1,2,2,p.Glow);
                if(asc)
                {
                    R(-w+1,y+1,2*w-1,4,p.Ink);
                    R(-2,y+2,2,1.6f,p.Rim);R(2,y+2,1.6f,1.6f,p.Glow);
                    R(w-2,y-4+sway,2,2,p.Rim);
                }
                break;
            case PathKind.Habitat:
                Q(p.Ink,new(-w-2,y+2),new(0,y-4),new(w+2,y+2));
                Q(p.Roof,new(-w-1,y+1),new(0,y-3),new(w+1,y+1));
                R(-w-2,y+1,2*w+4,1,p.Rim);
                if(asc)Frond(-1,y,-w-2,y-5+sway,2,p.Side,p.Wall,p.Roof);
                break;
            default:
                R(-w+1,y-3,2*w-2,4,p.Ink);R(-w+2,y-2,2*w-4,2,p.Roof);
                R(-w-1,y,2*w+2,1.4f,p.Rim);R(w-2,y-2,2,2,p.Glow);
                break;
        }
        if(hardHat){R(-3,y-1,6,2,Dye(0xf49422));R(-3,y,7,1,Dye(0xffda75));}
    }
}
