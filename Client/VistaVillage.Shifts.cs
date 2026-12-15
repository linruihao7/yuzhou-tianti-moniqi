using System;
using System.Collections.Generic;
using Godot;
using Cosmos.Core;

public partial class VistaVillage
{
    // Position is the centre of the visible torso or cab in world coordinates.
    // Compute it before culling, so inspecting and following work off screen too.
    internal readonly record struct OnSite(ShiftWorker Worker,Outpost Site,Vector2 Position,int Slot);
    private readonly Dictionary<int,OnSite> _assigned=[];
    private readonly Dictionary<int,int> _homeShares=[];

    internal OnSite? Worker(int identity)=>_assigned.TryGetValue(identity,out var w)?w:null;
    internal OnSite? FirstWorker(Outpost f)
    {
        OnSite? cab=null;
        foreach(var person in f.Work.Workers)
        {
            if(!_assigned.TryGetValue(person.Id,out var w))continue;
            if(!person.Driver)return w;
            cab=w;
        }
        return cab;
    }

    internal OnSite? WorkerAt(Vector2 point,float tolerance)
    {
        // A cab window is part of the driver's sprite. The bed, wheels and load
        // must never pick someone standing on the far side of the truck.
        if(CarrierAt(point) is {} truck)
        {
            if(truck.Driver is not {} driver || !_assigned.TryGetValue(driver.Id,out var cab))return null;
            var window=(point-cab.Position).Abs();
            return window.X<=2.05f && window.Y<=2.35f ? cab : null;
        }
        OnSite? hit=null;
        float front=float.NegativeInfinity;
        foreach(var w in _assigned.Values)
        {
            if(w.Worker.Driver)continue;
            var d=(point-w.Position)/w.Site.Plot.Scale;
            bool seated=ForkOperator(w);
            float pad=Math.Clamp(tolerance-1.6f,0,1.25f);
            if(Math.Abs(d.X)>3.45f+pad || d.Y<(seated?-3:-7)-pad || d.Y>(seated?3:6)+pad)continue;
            float depth=w.Position.Y+6*w.Site.Plot.Scale;
            if(depth<front)continue;
            front=depth;
            hit=w;
        }
        return hit;
    }

    // The simulation already counts each worker as a member of the settlement.
    // Keep whole household sizes for migration; only split the displayed shares.
    private void BalanceShares(Town town,int count)
    {
        if(count==0)return;
        int remaining=Math.Max(0,town.Place.Population-count);
        int keep=Math.Min(remaining,town.People.Count);
        int pool=town.Place.Population-town.People.Count;
        int excess=remaining-keep;
        foreach(var p in town.People)
        {
            int reserve=keep>0?1:0;
            keep-=reserve;
            int extra=pool>0?(int)((long)excess*(p.People-1)/pool):0;
            _homeShares[p.Id]=reserve+extra;
            excess-=extra;
            pool-=p.People-1;
        }
    }

    private static bool ForkOperator(OnSite w)=>w.Site.State.Kind==4 && w.Slot==0 && w.Worker.Role!="施工员";
    private static int SiteFlip(Outpost f)=>f.State.Kind>=3 && f.Plot.Gate.X<0 ? -1:1;
    private float ServiceTime(Outpost f)=>f.State.Active?_time+(Hash(f.Seed)%191)*.13f:0;

    private void PositionShifts()
    {
        _assigned.Clear();
        Span<Rect2> reserved=stackalloc Rect2[18];
        foreach(var f in _fields)
        {
            int operators=0,builders=0,occupied=0;
            if(f.Work.Workers.Length>reserved.Length)reserved=new Rect2[f.Work.Workers.Length];
            foreach(var person in f.Work.Workers)
            {
                if(person.Sick)continue;
                if(person.Driver)
                {
                    var head=f.Age<4?new Vector2(8,-10):new Vector2(5,-8);
                    var pin=f.Vehicle+head*new Vector2(CarrierFacing(f),1)*.76f;
                    _assigned.Add(person.Id,new(person,f,pin,-1));
                    continue;
                }
                bool building=person.Role=="施工员";
                int n=building?builders++:operators++;
                Vector2 foot;
                if(!building && f.State.Kind==4 && n==0)
                    foot=new(ForkTruck(ServiceTime(f))-1,25);
                else
                {
                    var route=Station(f,n,building,reserved[..occupied]);
                    reserved[occupied++]=route.PersonalSpace;
                    float t=(building?f.Builders:f.State.Active) && !_quiet
                        ? MathF.Sin(_time*(building?1.3f:1.08f)+n*.83f+(person.Id%23)) : 0;
                    foot=route.Center+route.Swing*t;
                }
                var local=new Vector2(foot.X*SiteFlip(f),foot.Y-6);
                _assigned.Add(person.Id,new(person,f,f.Plot.LocalPoint(local),n));
            }
        }
    }

    private void PaintShift(Outpost f)
    {
        // Match WorkerAt's depth ordering, including staggered rows at muster.
        Span<int> order=stackalloc int[f.Work.Workers.Length];
        int count=0;
        foreach(var person in f.Work.Workers)
        {
            if(person.Sick || person.Driver || !_assigned.TryGetValue(person.Id,out var worker))continue;
            int i=count++;
            while(i>0 && _assigned[order[i-1]].Position.Y>worker.Position.Y)
            {
                order[i]=order[i-1];
                i--;
            }
            order[i]=person.Id;
        }
        int sign=SiteFlip(f);
        foreach(int id in order[..count])
        {
            var w=_assigned[id];
            var foot=w.Position+Vector2.Down*(6*f.Plot.Scale);
            bool cutting=f.State.Kind==0 && w.Slot==0 && f.State.Active && w.Worker.Role=="伐木工" &&
                f.Ecology?.Stand is {} stand && foot.DistanceTo(f.Plot.LocalPoint(stand.Edge))<10*f.Plot.Scale;
            DrawSetTransform(foot,0,new Vector2(cutting?-1:sign,1)*f.Plot.Scale);
            DrawShiftWorker(w);
        }
        DrawSetTransform(f.Center,0,Vector2.One*f.Plot.Scale);
    }

    private void DrawShiftWorker(OnSite w)
    {
        var f=w.Site;
        var person=w.Worker;
        int k=f.State.Kind,slot=w.Slot;
        bool construction=person.Role=="施工员",moving=construction?f.State.Working:f.State.Active;
        bool seated=ForkOperator(w);
        int h=Hash(person.Id);
        float t=moving && !_quiet?_time:0;
        float step=moving && !_quiet?MathF.Sin(t*5+(k==3 && !construction?0:h%21)):0;
        var edge=Dye(0x302630);
        var skin=Dye(Skin[h%Skin.Length]);
        var coat=Dye(construction?0xec8b39u:k switch
        {
            0=>0xb45431u,1=>0x619140u,2=>0xdd7720u,3=>0x567750u,4=>0x287590u,
            5=>0x356fb6u,6=>0xf8f9e8u,7=>0xe3f3ffu,_=>0x5656a1u
        }).Lightened((h%4)*.05f);
        var cap=Dye(construction?0xffc24bu:k switch
        {
            1=>0xf0c65du,3=>f.Relief?0xfaf4ddu:0x414c35u,6=>0x23ae94u,
            7=>0x558abau,8=>0x89eae5u,_=>0xffb63eu
        });
        var apparel=Uniform(f,person.Id);
        if(apparel is {} wear){coat=Pigments(wear.Kind,wear.Live).Roof;cap=Pigments(wear.Kind,wear.Live).Rim;}
        if(seated)
        {
            R(-2,-6,4,3,coat);R(-2,-8,4,3,skin);R(-3,-9,6,1.6f,cap);
            R(1,-8,1,1,edge);
            return;
        }
        Oval(1,0,4.6f,1.6f,Dye(0x30282a,.45f));
        R(-2.4f-step,-3,1.8f,3,edge);R(.7f+step,-3,1.8f,3,edge);
        R(-3,-8,6,6,edge);R(-2,-7,4,4,coat);
        R(-2,-6,1.1f,3,coat.Lightened(.35f));R(1,-7,1,2,cap);
        if(apparel is {} fabric)Robe(fabric,step,h,true);
        R(-3,-12,6,5,edge);R(-2,-11,4.4f,3.4f,skin);R(1,-10,1,1.3f,edge);
        R(-3,-13,6,2,cap);R(-3,-13,4,1,cap.Lightened(.42f));
        R(-3.4f,-11.7f,k==1?8.3f:7,1.4f,cap);
        if(apparel is {} suit)Crown(suit,step,true,construction);
        R(-3.5f,-6+step,1.6f,3,skin);R(2,-6-step,1.8f,3,skin);
        if(!moving)return;
        if(construction && k==3 && (slot<6 || slot%3==0))
        {
            R(-3,-7,7,5,edge);R(-2,-6,5,3,Dye(0xb67e48));R(0,-6,1,3,cap);
        }
        else if(construction || k==0 && slot==0 || k==2 && slot==0)
        {
            // The tool belongs to this worker; it disappears with the shift.
            float lift=step*3;
            L(2,-4,5+step,-8+lift,Dye(0x6b3f28),1.6f);
            R(4+step,-10+lift,4,2,edge);R(4+step,-10+lift,4,1.3f,Dye(0xd5ded5));
        }
        else if(k==1 && slot==0 || k==3 && f.Relief || (k is 0 or 2 or 4) && slot>1)
        {
            R(-2,-7,8,5,edge);R(-1,-7,6,4,Dye(0xe3a551));R(1,-7,1.5f,4,Dye(0xffdc8c));
        }
        else if(k==6)
        {
            R(1,-5,5,4,edge);R(1,-6,5,4,cap);CareSign(3,-4,.5f,coat);
        }
        else if(k>=5)
        {
            R(2,-8+step,4,4,edge);R(2.5f,-8+step,3,2.4f,Tone(0x81edfa));
        }
    }

    private void CarrierCargo(Outpost f,Color paint,Color ink)
    {
        int rows=Math.Clamp(f.Work.Load,1,3);
        float top=-8-rows*2;
        switch(f.State.Kind)
        {
            case 0:
                for(int i=0;i<rows;i++)
                {
                    float y=-9-i*2;
                    R(-8,y,9,2,Dye(0x965332));R(-8,y,2,2,Dye(0xffcb81));
                }
                R(-4,top+1,1.3f,-top-7,ink);
                break;
            case 1:
                for(int j=0;j<3;j++)
                {
                    float y=top+(j==1?0:2);
                    R(-8+j*3,y,3,-6-y,Dye(0xf2bb56));R(-8+j*3,y,2,1,Dye(0xffe7a5));
                }
                break;
            case 2:
                for(int j=0;j<3;j++)RuralBoulder(-7+j*3,top+4+(j%2),2.8f,ink,Dye(0x939ca9));
                R(-9,-9,10,3,paint);
                break;
            default:
                top=Math.Min(-12,top);
                R(-9,top,10,-6-top,ink);R(-8,top+1,8,-7-top,paint);
                R(-8,top,8,1,paint.Lightened(.45f));
                if(f.State.Kind==6)CareSign(-4,top+3,.82f,Dye(0x23a987));
                else if(f.State.Kind==8)for(int i=0;i<2;i++)R(-8+i*4,top+1,3,3,Dye(0x569db2));
                else R(-5,top,1.8f,-6-top,ink);
                break;
        }
    }
}
