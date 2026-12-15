using Cosmos.Core;
using System;
using Godot;

public partial class VistaLand
{
    private bool _eco;
    private long _watersAt=-1;
    private readonly ResourceView[] _fleet=new ResourceView[2];
    private readonly bool[] _openBerth=new bool[2];
    private readonly bool[] _quays=new bool[2];
    private readonly record struct FishingLane(Vector2 Pier,Vector2 Berth,Vector2 Bank);
    private FishingLane[] _fishingLanes=[];

    // Only the day and simulation second select departure, catch and landing.
    // The presentation clock controls the sails, wake and swaying hull.
    private bool ReadWaters(World world,int planet)
    {
        _eco=world.Ecological && !world.Geological;
        if(!_eco){_watersAt=-1;return false;}
        long at=4L*world.Year+world.Season;
        bool season=_watersAt!=at;
        _watersAt=at;
        if(planet!=2)return season;
        for(int n=0;n<2;n++)
        {
            _fleet[n]=world.Resources(planet,n);
            _openBerth[n]=_regionAge[n]>=1;
            _quays[n]=world.Frontier &&
                (world.Place(0,n) is {PlanetId:2,Trade:TownTrade.Port} ||
                 world.Place(1,n) is {PlanetId:2,Trade:TownTrade.Port});
        }
        return season;
    }

    private sealed partial class Painter
    {
        public readonly FishingLane[] FishingLanes=new FishingLane[2];

        // A second mooring shares the existing jetty with the inland ridge
        // town. Verify the whole swept waterline, including sway, before use.
        private void ChartFishingLanes()
        {
            bool Wet(Vector2 p)
            {
                int x=(int)(p.X/Unit),y=(int)(p.Y/Unit);
                if((uint)x>=W || (uint)y>=H)return false;
                int off=y*W+x;
                return Bed[4*off+3]<120 && !_slopes[off] && Art[4*off+3]!=Pier;
            }
            bool Clear(Vector2 start,Vector2 end)
            {
                int steps=(int)Math.Ceiling(start.DistanceTo(end));
                for(int i=0;i<=steps;i++)
                {
                    Vector2 mid=start.Lerp(end,i/(float)Math.Max(steps,1));
                    for(int y=-5;y<=7;y++)
                    for(int x=-18;x<=18;x++)
                        if(!Wet(mid+new Vector2(x,y)))return false;
                }
                return true;
            }
            if(Shoals.Count<4)return;
            for(int r=0;r<2;r++)
            {
                var pier=PierLamp+new Vector2(2,r==0?22:51);
                var bank=Shoals[r==0?1:3];
                bool found=false;
                for(int gap=22;gap<=46 && !found;gap+=3)
                for(int step=0;step<12;step++)
                {
                    var berth=pier+Vector2.Left*gap;
                    var end=new Vector2(bank.X-9*step,bank.Y);
                    if(!Clear(berth,end))continue;
                    FishingLanes[r]=new(pier,berth,end);found=true;break;
                }
            }
        }
    }

    internal Vector2 FisheryFocus(int region=0)
    {
        int n=Math.Clamp(region,0,1);
        if(_fishingLanes.Length==2 && _fishingLanes[n].Pier!=Vector2.Zero)
        {
            var lane=_fishingLanes[n];
            return lane.Bank.Lerp(lane.Pier,.5f)+new Vector2(0,n==0?8:-18);
        }
        return new(411,628);
    }

    internal int VisibleFish=>ShoalsVisible();
    private int ShoalsVisible()
    {
        int count=ShoalCount*ShoalSize;
        if(!_eco)return count;
        ref readonly var coast=ref _fleet[0];
        return Math.Clamp((coast.Fish*count+coast.FishMax/2)/Math.Max(1,coast.FishMax),0,count);
    }

    private float FishingDay(int region)=>_fleet[region].SeasonDay+
        (float)((_scene!.Seconds-_scene.SocialEpoch)%World.DaySeconds)/(float)World.DaySeconds;

    internal Vector2 FishingBoat(int region)
    {
        if((uint)region>=2 || !_eco || _planet!=2 || !_dock || !_openBerth[region] ||
            _fishingLanes.Length<2 || _fishingLanes[region].Pier==Vector2.Zero)return Vector2.Zero;
        var lane=_fishingLanes[region];
        float day=FishingDay(region);
        float progress=_fleet[region].QuotaFishing==0?0:day<20?day/20:Math.Max(0,(55-day)/35);
        float rise=_lowFlash?0:1.08f*Wave(_age*.38f+region*.5f);
        return lane.Berth.Lerp(lane.Bank,Mathf.SmoothStep(0,1,progress))+new Vector2(0,rise);
    }

    internal int FisheryAt(Vector2 point)
    {
        if(!_eco || _planet!=2 || _fishingLanes.Length<2)return -1;
        for(int n=0;n<2;n++)
        {
            var boat=FishingBoat(n);
            if(boat==Vector2.Zero)continue;
            var d=point-boat;
            var pier=point-_fishingLanes[n].Pier;
            if(_quays[n] && pier.X is >=5 and <=52 && pier.Y is >=-11 and <=9)return n;
            if(Math.Abs(d.X)<19 && d.Y is >-20 and <6 || point.DistanceSquaredTo(_fishingLanes[n].Pier)<16*16)
                return n;
        }
        if(!_alive || _freeze>=.83f)return -1;
        int visible=ShoalsVisible();
        for(int s=0;s<ShoalCount;s++)
        for(int i=0;i<ShoalSize && s+i*ShoalCount<visible;i++)
        {
            var fish=FishAt(s,i,_age);
            if(point.DistanceSquaredTo((fish.Head+fish.Tail)*.5f)<9*9)
                return _openBerth[0]?0:_openBerth[1]?1:-1;
        }
        return -1;
    }

    private void DrawFishery()
    {
        for(int r=0;r<2;r++)
        {
            var boat=FishingBoat(r);
            if(boat==Vector2.Zero)continue;
            ref readonly var state=ref _fleet[r];
            var lane=_fishingLanes[r];
            float day=FishingDay(r);
            bool cast=day is >14 and <20 && state.QuotaFishing>0;
            bool crossing=day<55 && state.QuotaFishing>0;
            bool unloading=day is >=55 and <66 && state.QuotaFishing>0;
            var ink=Sun("243345");
            var flag=r==0?Sun("e35434"):Sun("36caba");
            if(_quays[r])ShippingQuay(lane.Pier,r,flag,unloading);
            Vector2 P(float x,float y)=>boat+new Vector2(x,y);
            if(!crossing)DrawLine(P(14,-2),lane.Pier,Sun("6f4a2e"),1.1f);
            if(cast)
            {
                // Floats and crossing net lines meet at the gunwale.
                for(int i=0;i<7;i++)
                {
                    float a=i*3.6f;
                    var floatPoint=P(a-10,8+MathF.Sin(i*.62f)*3);
                    DrawLine(P(-6+i*1.5f,-2),floatPoint,new Color("b3dfc995"),.85f);
                    DrawLine(P(7-i*1.4f,-2),floatPoint,new Color("b3dfc985"),.65f);
                    DrawCircle(floatPoint,1.12f,i%2==0?flag:Sun("f1e9be"));
                }
            }
            if(crossing && !_lowFlash)
            {
                int sign=day<20?1:-1;
                for(int j=0;j<3;j++)
                {
                    float u=(_age*.7f+j/3f)%1;
                    DrawLine(P(sign*(14+u*8),1+u*6),P(sign*(18+u*8),2+u*6),
                        new Color(.85f,1,1,.69f*(1-u)),1.15f);
                }
            }
            DrawLine(P(-15,2),P(15,2),new Color("16354a99"),5);
            DrawColoredPolygon([P(-17,-5),P(17,-5),P(12,3),P(-12,3)],ink);
            DrawColoredPolygon([P(-15,-4),P(15,-4),P(11,1),P(-11,1)],Sun("b76a35"));
            DrawLine(P(-16,-5),P(16,-5),Sun("ffce78"),2);
            DrawLine(P(-10,1),P(10,1),flag,1.5f);
            DrawLine(P(-4,-5),P(-4,-22),Sun("563326"),1.8f);
            if(crossing)
            {
                DrawColoredPolygon([P(-5,-20),P(-14,-9),P(-5,-7)],Sun("f1d092"));
                DrawColoredPolygon([P(-3,-19),P(5,-15),P(7,-8),P(-3,-8)],Sun("fff3cc"));
                DrawLine(P(-3,-14),P(5,-12),flag,1.15f);
            }
            else DrawLine(P(-7,-8),P(3,-8),Sun("ffe7a0"),3.5f);
            DrawColoredPolygon([P(-4,-22),P(4,-21),P(-4,-18)],flag);
            DrawRect(new(P(8,-10),new(4,5)),ink);
            DrawRect(new(P(8,-10),new(3,4)),flag);
            DrawRect(new(P(8,-13),new(3.7f,3)),Sun("e5af76"));
            DrawLine(P(7,-13),P(13,-13),Sun("f4c44e"),1.9f);

            // Show the current boat load. The first days after landing depict
            // that same consignment moving onto the jetty, never a second catch.
            int crates=unloading?state.QuotaFishing:state.AtSea;
            for(int c=0;c<crates;c++)
            {
                var p=P(1+c%2*5,-5-c/2*4);
                if(unloading)p=lane.Pier+new Vector2(2+c%2*6+(day-55)*.55f,4-c/2*4);
                DrawRect(new(p-new Vector2(2.7f,4.2f),new(5.7f,4.2f)),ink);
                DrawLine(p+new Vector2(-2,-2),p+new Vector2(2,-2),Sun("d28a47"),2.6f);
                DrawLine(p+new Vector2(-2,-4),p+new Vector2(2,-5),Sun("c4f5ee"),1.6f);
            }
            DrawLine(lane.Pier+Vector2.Up*3,lane.Pier+Vector2.Up*12,ink,1.6f);
            DrawLine(lane.Pier+Vector2.Up*10,lane.Pier+new Vector2(5,-10),flag,3);
        }
    }

    // Enlarge the sheltered side of the existing jetty. The original outer
    // mooring and the verified 35 by 9 waterline swept by each boat stay clear.
    private void ShippingQuay(Vector2 pier,int region,Color flag,bool unloading)
    {
        float y=region==0?-4:3;
        Vector2 P(float u,float v)=>pier+new Vector2(u,v+y);
        var edge=Sun("533a31");var oak=Sun("b77846");var tan=Sun("f7c681");
        DrawRect(new Rect2(P(10,-6),new Vector2(42,15)),new Color("16374566"));
        for(int i=0;i<4;i++)
        {
            float x=11+i*12;
            DrawLine(P(x,-6),P(x,11),edge,3);
            DrawLine(P(x+1,4),P(x+1,10),oak,1);
        }
        DrawRect(new Rect2(P(10,-7),new Vector2(42,14)),edge);
        for(int i=0;i<10;i++)
        {
            float x=11+i*4;
            DrawLine(P(x,-6),P(x,5),i%2==1?oak:Sun("d79a5f"),3.4f);
            DrawLine(P(x+1,-6),P(x+1,5),tan,.7f);
        }
        DrawLine(P(10,5),P(51,5),tan,1.6f);
        // The gangplank connects the new apron to the old central walkway.
        float inner=region==0?14:-15;
        DrawLine(P(43,0),P(43,inner),edge,10);
        DrawLine(P(43,0),P(43,inner),oak,8);
        for(int i=0;i<4;i++) DrawLine(P(39,inner*i/4),P(47,inner*i/4),tan,1);
        DrawLine(P(28,2),P(28,-23),edge,4);
        DrawLine(P(27,0),P(27,-23),tan,1.6f);
        DrawLine(P(28,-7),P(14,-19),edge,2.4f);
        DrawLine(P(12,-20),P(35,-20),edge,3.1f);
        DrawLine(P(12,-21),P(35,-21),tan,1.5f);
        DrawLine(P(28,-24),P(36,-24),flag,3);
        float drop=unloading && !_lowFlash?4.5f*MathF.Sin(_age*2.7f):0;
        DrawLine(P(14,-19),P(14,-9+drop),edge,1);
        DrawLine(P(13,-9+drop),P(16,-9+drop),Sun("515a62"),2);
        for(int i=0;i<2;i++)
        {
            var box=P(32+i*6,-5);
            DrawRect(new Rect2(box,new Vector2(5.5f,7)),edge);
            DrawLine(box+new Vector2(1,2),box+new Vector2(5,2),flag,2);
            DrawLine(box+new Vector2(1,5),box+new Vector2(5,5),tan,1.3f);
        }
    }
}
