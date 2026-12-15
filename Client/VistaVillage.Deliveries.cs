using System;
using Cosmos.Core;
using Godot;

// The two jetty berths, their offshore buoys and the swept waterlines are
// surveyed by VistaLand. Never draw a hull on the inland road.
public partial class VistaLand
{
    internal Vector2? CargoSeaLane(int origin,float progress)
    {
        if(_planet!=2 || _fishingLanes.Length<2 || (uint)origin>1)return null;
        var lane=_fishingLanes[origin];
        if(lane.Pier==Vector2.Zero)return null;
        // Coastal traffic heads out to the cargo buoy and comes back to
        // the shared pier. A land office collects at the pier on arrival.
        float outwards=progress<=.5f?2*progress:2*(1-progress);
        return lane.Berth.Lerp(lane.Bank,Mathf.SmoothStep(0,1,outwards));
    }
}
public partial class VistaVillage
{
    public VistaLand? DeliveryRoutes {get;set;}
    private readonly record struct FreightPose(Vector2 Point,Vector2 Forward,Vector2 Base);
    private FreightPose? DeliveryPose(Order o,float offset=0)
    {
        if(_earth is not {HasTrade:true} || !o.Active || o.Stage==ContractStage.Reserved)return null;
        var from=_earth.Places[o.Seller-1];
        var to=_earth.Places[o.Buyer-1];
        if(from.PlanetId!=_planet || to.PlanetId!=_planet)return null;
        int a=from.RegionId,b=to.RegionId;
        float elapsed=o.Stage==ContractStage.Loading?0:(float)o.Progress(_lastTick);
        float total=VistaLand.RouteLength(a,b);
        float length=Math.Max(total,1);
        float start=o.Legs==1?.16f:o.Leg switch{0=>.15f,1=>.33f,_=>.69f};
        float finish=o.Legs==1?.84f:o.Leg switch{0=>.33f,1=>.69f,_=>.86f};
        float t=Math.Clamp(Mathf.Lerp(start,finish,elapsed)+offset/length,.05f,.94f);
        int sign=o.Stage==ContractStage.Returning?-1:1;
        if(o.Mode==Vehicle.Ship)
        {
            if(DeliveryRoutes?.CargoSeaLane(a,elapsed) is not {} sea)return null;
            float look=Math.Clamp(elapsed+.006f,.01f,1);
            var next=DeliveryRoutes.CargoSeaLane(a,look)??sea;
            return new(sea,new((next.X>sea.X?1:-1)*sign,0),sea);
        }
        if(o.Mode==Vehicle.Air)
        {
            var first=VistaLand.Site(a);var last=VistaLand.Site(b);
            var foot=first.Lerp(last,t);
            return new(foot-new Vector2(0,58+132*MathF.Sin(t*MathF.PI)),(last-first).Normalized()*sign,foot);
        }
        var road=VistaLand.Route(a,b,t);
        var ahead=VistaLand.Route(a,b,t+.006f);
        var tangent=(ahead-road).Normalized();
        if(tangent==Vector2.Zero)tangent=Vector2.Right;
        var at=road+tangent.Orthogonal()*(o.Mode==Vehicle.Wagon?3:0);
        return new(at,tangent*sign,at);
    }

    internal Vector2? DeliveryPoint(Order o)=>DeliveryPose(o)?.Point;
    internal Order? ConvoyAt(Vector2 world)
    {
        if(_earth?.HasTrade!=true)return null;
        Order? best=null;
        float distance=22;
        foreach(var o in _earth.Carriers)
        {
            int pieces=o.Mode==Vehicle.Rail?3:1;
            for(int i=0;i<pieces;i++)
            {
                if(DeliveryPose(o,(o.Stage==ContractStage.Returning?1:-1)*i*27) is not {} pose)continue;
                var d=(world-pose.Point).Rotated(-pose.Forward.Angle());
                float r=o.Mode==Vehicle.Air?17:10;
                if(Math.Abs(d.X)>15 || Math.Abs(d.Y+2)>r)continue;
                if(d.Length()>=distance)continue;
                best=o;distance=d.Length();
            }
        }
        return best;
    }

    private static uint ShipmentPaint(Goods item)=>item switch
    {
        Goods.Ore=>0xe59654u,Goods.Timber=>0xb97940u,Goods.Boards=>0xedc372u,Goods.Tools=>0x7ac8d3u,_=>0xbfc77au
    };
    private void PaintOrders(Transform2D view,Rect2 bounds)
    {
        foreach(var o in _earth!.Carriers)
        {
            if(DeliveryPose(o) is not {} body || !bounds.HasPoint(view*body.Point))continue;
            var ink=Dye(0x1d3041);var coat=Dye(ShipmentPaint(o.Item));var glass=Tone(0xb2eced);
            var steel=Dye(0xaab8bf);var lamp=Tone(o.Stage is ContractStage.Delayed?0xff624bu:0xffdd82u);
            var seller=_earth.Places[o.Seller-1];
            var fleet=Home(seller.CivId,seller.RegionId)?.Art;
            void Fit(float x,float y)
            {
                if(fleet is not {PublicWorks:true} a)return;
                var k=a.School.Focus;
                var p=Pigments(k,a.School.Operating);
                CargoTail(x,y,k,p,a.Changed,_quiet || !a.School.Operating?0:MathF.Sin(_time*3));
                R(-11,-3,20,1.6f,p.Roof);R(-11,-2,12,1,p.Rim);
            }
            int pieces=o.Mode==Vehicle.Rail?3:1;
            var previous=body.Point;
            for(int i=0;i<pieces;i++)
            {
                if(DeliveryPose(o,(o.Stage==ContractStage.Returning?1:-1)*i*27) is not {} pose)continue;
                var f=pose.Forward;
                int flip=f.X>=0?1:-1;
                DrawSetTransform(Vector2.Zero,0,Vector2.One);
                if(i>0)DrawLine(previous,pose.Point,ink,2);
                previous=pose.Point;
                DrawSetTransform(pose.Base,0,Vector2.One);
                Oval(1,3,14,4,Tone(0x0e192a,.47f));
                DrawSetTransform(pose.Point,(f*flip).Angle(),new(flip,1));
                if(o.Mode==Vehicle.Air)
                {
                    Q(ink,new(-6,0),new(-10,-18),new(-6,-17),new(6,-1),new(6,1),new(-6,17),new(-10,18));
                    Q(steel,new(-5,0),new(-9,-16),new(-6,-15),new(5,0),new(-6,15),new(-9,16));
                    R(-14,-3,26,7,ink);R(-12,-2,24,4,coat);
                    Q(steel,new(10,-2),new(16,0),new(10,2));R(9,-2,2,4,glass);
                    R(-14,-6,3,12,coat);R(-10,-18,2,2,lamp);Fit(-13,-3);
                    continue;
                }
                if(o.Mode==Vehicle.Ship)
                {
                    L(-13,1,-21,4,Tone(0xc4fafa,.66f),1.3f);L(-14,3,-25,6,glass,1);
                    Q(ink,new(-15,-4),new(16,-4),new(10,3),new(-10,3));R(-11,-3,23,3,coat);
                    R(-10,-10,7,6,steel);R(-9,-9,5,2,glass);
                    R(-6,-15,1,6,ink);R(-6,-15,2,2,lamp);
                    R(1,-8,6,4,coat);R(7,-9,5,5,ink);Fit(-10,-10);
                    continue;
                }
                bool cab=o.Mode==Vehicle.Rail && i==0;
                foreach(int x in new[]{-8,8})
                {
                    DrawCircle(new(x,1),2.8f,ink);DrawCircle(new(x,1),1.45f,steel);
                }
                R(-12,-8,24,9,ink);R(-11,-7,22,5,cab?Dye(0x386565):coat);
                R(-11,-2,22,1,Dye(0xffd486));
                if(cab)
                {
                    R(2,-12,9,8,ink);R(3,-11,7,4,glass);R(-10,-10,7,3,steel);
                    for(int d=0;d<4;d++)R(-7+2*d,-7,1,4,ink);
                }
                else
                {
                    if(o.Item==Goods.Ore)
                        for(int j=0;j<6;j++)Oval(-9+j*3.2f,-8,2.1f,1.4f+j%2,Dye(j%2==0?0x735646u:0x4a3d42u));
                    else for(int n=-2;n<=2;n++)R(n*4-1,-10,3,3,steel);
                    for(int n=-2;n<=2;n++)R(n*4,-7,1,5,ink);
                    if(o.Mode==Vehicle.Wagon)
                    {
                        R(5,-12,7,11,ink);R(6,-11,5,5,glass);R(4,-13,8,2,coat);
                        R(7,-9,3,3,Dye(0xe6ad73));
                    }
                }
                R(10,-6,2,2,lamp);Fit(-11,-8);
                if(_light<.6f && i==0)Q(new(lamp,.25f),new(11,-7),new(24,-10),new(24,-1),new(11,-4));
            }
            if(o.Stage==ContractStage.Transfer)
            {
                DrawSetTransform(body.Point,0,Vector2.One);
                R(-18,-22,2,26,ink);R(-18,-23,30,3,coat);
                L(-16,-21,-5,-11,steel,1.4f);R(7,-21,1,8,ink);
                R(4,-15,7,5,coat);
            }
        }
    }
}
