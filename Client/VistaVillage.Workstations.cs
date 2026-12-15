using System;
using Godot;

public partial class VistaVillage
{
    // Yard space, before the site's east/west flip. Reserve the entire sweep of
    // a patrol so a moving arm or a passing fork doesn't make a worker teleport.
    private readonly record struct Patrol(float X,float Y,float Dx=0,float Dy=0)
    {
        public Vector2 Center=>new(X,Y);
        public Vector2 Swing=>new(Dx,Dy);
        public Rect2 Feet=>new(X-Dx-3.5f,Y-Dy-1.4f,2*Dx+7,2*Dy+2.8f);
        public Rect2 PersonalSpace=>new(X-Dx-4,Y-Dy-9,2*Dx+8,2*Dy+10);
    }

    // Local patrols follow the saw bench, dry terrace edges, mine shoulder,
    // pedestrian bays, panel service track, care garden, lab and boarding gates.
    // Entries after the staffed positions are alternatives for a blocked apron.
    private static readonly Patrol[][] DutyStations=
    [
        [new(-53,12),new(-3,19,4),new(33,28,4),new(19,25,0,3),new(-37,30,2),new(6,19,1)],
        [new(13,-7.9f,0,.2f),new(-33,31,8,1),new(21,25,4),new(4,27,2),new(-10,28,3),new(38,21,2)],
        [new(-55,26,1,1),new(51,26,1,3),new(-20,29,7,.7f),new(16,33,4,.4f),new(-39,28,3),new(2,31,4)],
        [],
        [new(-51,21,0,3),new(38,22,4),new(49,17),new(-51,29)],
        [new(24,22,5,1.8f),new(-59,20,1,4),new(-29,20,8,.6f),new(-29,33.5f,8,.5f),new(5,25,0,3),new(49,22,2)],
        [new(-1,9,0,5),new(-37,9,4),new(29,9,3),new(-4,25,3),new(7,27),new(49,17,0,2)],
        [new(18,20,3,2),new(-35,28,4),new(0,13,5),new(31,25,2,3),new(47,27,2),new(-50,28,3)],
        [new(-55,25,0,3),new(8,20,0,3),new(20,26,3),new(35,22,2,3),new(49,29,2),new(-3,32,2)]
    ];
    private static readonly Patrol[][] Groundbreaking=
    [
        [new(-10,8,3),new(-43,15,0,3),new(29,18,4),new(12,12,2),new(-21,28,5)],
        [new(10,-5,4),new(-36,16,6),new(35,13,0,3),new(-8,28,4),new(14,23,3)],
        [new(-39,28,4),new(17,33,4),new(45,27,3),new(-55,15,1,3),new(-10,31,5)],
        [],
        [new(-18,3,4),new(-35,27,4),new(19,25,3),new(39,28,2)],
        [new(-40,2,4),new(-27,26,5),new(5,12,3),new(39,14,2)],
        [new(-10,7,3),new(-33,28,4),new(23,17,3),new(44,21,2),new(2,24,2)],
        [new(12,14,4),new(-35,28,3),new(-10,20,3),new(43,9,3),new(-53,28,2)],
        [new(21,14,2),new(-37,28,4),new(-12,27,3),new(50,18,2),new(3,25,1)]
    ];
    private static readonly Patrol[] ExpansionPosts=
    [
        new(33,29,3),new(26,25,3),new(-40,31,3),new(-33,19),
        new(-51,22,0,2),new(6,24,0,3),new(-37,32,3),new(36,18,1),new(51,28,1)
    ];

    private static Rect2 TruckSpace(Outpost f,Vector2 at)
    {
        var ground=(at-f.Center)*new Vector2(SiteFlip(f),1)/f.Plot.Scale;
        return new(ground-new Vector2(8.5f,11)/f.Plot.Scale,new Vector2(17,13)/f.Plot.Scale);
    }

    // Use the same excursion and fork reach as FreightYard. The entire loaded
    // aisle stays segregated from both receiving clerks and the outdoor bay.
    private const float ForkLeft=-30,ForkRight=4;
    private static float ForkTruck(float t)=>Mathf.Lerp(ForkLeft,ForkRight,
        .5f+.5f*Math.Clamp(MathF.Cos(t*.91f)*1.26f,-1,1));
    private static Rect2 ForkAisle=>new(ForkLeft-10,11,ForkRight-ForkLeft+35,22);

    internal static bool ForkliftClear(Outpost f)=>f.State.Kind!=4 || f.State.Level==0 ||
        !f.HasCarrier || !ForkAisle.Intersects(TruckSpace(f,f.Vehicle));

    private static bool FloorClear(Outpost f,Rect2 feet)
    {
        bool At(float x,float y,float w,float h)=>feet.Intersects(new Rect2(x,y,w,h));
        int k=f.State.Kind,level=f.State.Level;
        if(level==0)return k switch
        {
            0=>!At(-18,-36,36,40) && !At(-36,3,24,19),
            1=>!At(-4,-46,36,37) && !At(2,2,25,13),
            2=>!At(-53,-22,80,32) && !At(23,-5,32,25),
            3=>!At(-55,-12,30,17) && !At(25,-12,30,17) && !At(-55,12,27,15),
            4=>!At(-47,-40,44,36) && !At(0,-1,55,20) && !At(-45,13,26,8),
            5=>!At(-54,6,54,14) && !At(-60,-50,26,46),
            6=>!At(-22,-42,36,37) && !At(21,-16,23,25) && !At(-45,13,26,8),
            7=>!At(-19,-36,40,42) && !At(-59,3,35,20),
            _=>!At(-54,-5,58,24) && !At(30,-47,6,66)
        } && (k<5 || !At(21,24,23,5));
        if(f.State.Working && k>=5 && At(21,24,23,5))return false;
        if(!f.State.Active && At(SiteFlip(f)>0?47:-60,13,13,12))return false;
        if(k==5)
            foreach(var pad in GridPads)
                if(level>=pad.Tier && feet.Intersects(pad.Footprint))return false;
        return k switch
        {
            0=>!At(-31,-53,57,66) && !At(-40,4,27,20) && !At(24,4,20,20) &&
                !At(45,3,18,17) && (level<3 || !At(-10,24,24,6)),
            1=>!At(-43,-62,79,51) && !At(33,-30,26,31) && !At(8,-6,22,27) &&
                (level<3 || !At(29,-9,20,26)) && !At(-51,2,48,16),
            2=>!At(-51,-58,91,70) && !At(36,-31,25,49) &&
                !At(-52,9,97,13+(feet.End.X+52)*.1f) && (!f.State.Working || !At(-48,0,34,27)),
            3=>!At(-55,-62,112,56) && !At(-60,-5,28,26) && !At(30,-8,24,27),
            4=>!At(-57,-38,51,49) && !At(-3,-65,57,77) && !feet.Intersects(ForkAisle) &&
                (!f.State.Working || !At(-53,-15,28,32)),
            5=>!At(16,-53,43,67),
            6=>!At(-49,-58,96,59) && !At(-45,16,30,12) && !At(-28,3,12,6) &&
                !At(10,12,26,16) && (!f.State.Working || !At(-44,-12,22,36)),
            7=>!At(-62,-13,41,36) && !At(-26,-60,52,66) && !At(-17,21,22,12) &&
                (level<2 || !At(24,-54,31,67)),
            _=>!At(-54,-54,58,73) && !At(-46,19,48,11) && !At(4,-59,54,73) && !At(43,13,16,12)
        };
    }

    internal static bool WorkstationClear(OnSite w)
    {
        if(w.Worker.Driver)return true;
        var f=w.Site;
        if(ForkOperator(w))return ForkliftClear(f);
        var local=(w.Position-f.Center)*new Vector2(SiteFlip(f),1)/f.Plot.Scale;
        var at=new Patrol(local.X,local.Y+6);
        return FloorClear(f,at.Feet) && (!f.HasCarrier ||
            !at.PersonalSpace.Intersects(TruckSpace(f,f.Vehicle)));
    }

    private static bool AvailablePost(Outpost f,Patrol route,ReadOnlySpan<Rect2> used)
    {
        var body=route.PersonalSpace;
        foreach(var other in used)if(body.Intersects(other))return false;
        if(!FloorClear(f,route.Feet))return false;
        return !f.HasCarrier || !body.Intersects(TruckSpace(f,f.LoadingBay)) &&
            !body.Intersects(TruckSpace(f,f.Vehicle));
    }

    private static Patrol Station(Outpost f,int slot,bool building,ReadOnlySpan<Rect2> used)
    {
        int k=f.State.Kind;
        if(k==0 && !building && slot==0 && f.State.Active && f.Ecology?.Stand is {Mature:>0} grove)
        {
            // The foot and the saw stay on the surveyed skid approach. If a
            // vehicle occupies the gate the operator works at the sawmill.
            var edge=LoggingStand.WorkFloor(grove.Edge);
            var at=new Patrol(edge.X,edge.Y,.45f);
            if(AvailablePost(f,at,used))return at;
        }
        if(k==3)
        {
            // The six-file muster leaves the centre line and both relief bays open.
            for(int i=slot;i<18;i++)
            {
                int row=i/6;
                float column=i%6-2.5f;
                // Builders fan out around the tents and the stack of timber.
                var p=f.State.Level==0
                    ? new Patrol(row==0?column*8.25f:row==1?column*13:column*12+8,-2+row*11,row==0?0:1.6f)
                    : new Patrol(column*10,-2+row*11,.65f);
                if(AvailablePost(f,p,used))return p;
            }
        }
        if(building && f.State.Level>0 && AvailablePost(f,ExpansionPosts[k],used))return ExpansionPosts[k];
        foreach(var p in (f.State.Level==0?Groundbreaking:DutyStations)[k])
            if(AvailablePost(f,p,used))return p;
        // On narrow lots a bay or a new wing can consume a preferred position.
        // Search the front shoulder first, then the side aisles.
        for(int y=33;y>=0;y-=4)
        for(int x=-54;x<=54;x+=6)
        {
            var p=new Patrol(x,y);
            if(AvailablePost(f,p,used))return p;
        }
        throw new InvalidOperationException($"没有可用的工位，场区 {k}，等级 {f.State.Level}，岗位 {slot}");
    }
}
