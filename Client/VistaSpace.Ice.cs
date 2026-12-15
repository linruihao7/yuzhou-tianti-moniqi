using Cosmos.Core;
using Godot;
using System;

public partial class VistaSpace
{
    private IceKit.Carrier? _iceCarrier;
    internal Vector2? IceShipPixel {get;private set;}
    private static Vector3 IcePosition(Body body,long now)
    {
        double period=body.PeriodDays*World.DaySeconds;
        double a=body.Phase+Math.Tau*((now-body.EpochSeconds)%period)/period;
        return new Vector3((float)Math.Cos(a),0,(float)Math.Sin(a))*((float)body.Radius*ChartUnits);
    }
    private void PositionIceCarrier(World world)
    {
        if(!_inSystem||world.Ice is not {Launched:>0} m||m.Returned>0)return;
        long now=world.Seconds;
        var origin=world.Bodies[m.Source.Planet];
        var target=m.Target==5?IceMission.Asteroid:world.Bodies[m.Target];
        float a=(float)m.OrbitAngle(now),gap=m.Target==5?.39f:_worldRadii[m.Target]*1.61f;
        var axis=new Vector3(Mathf.Cos(a),.23f*Mathf.Sin(a),Mathf.Sin(a));
        var course=new Vector3(-Mathf.Sin(a),.23f*Mathf.Cos(a),Mathf.Cos(a));
        var ship=IcePosition(target,now)+axis*gap;
        if(m.Phase is IcePhase.Outbound or IcePhase.Returning)
        {
            bool back=m.Phase==IcePhase.Returning;
            float t=(float)m.Progress(now);
            float r=_worldRadii[m.Source.Planet]*1.49f;
            Vector3 At(Body b,long time,float space)
            {
                float angle=(float)m.OrbitAngle(time);
                return IcePosition(b,time)+new Vector3(Mathf.Cos(angle),.23f*Mathf.Sin(angle),Mathf.Sin(angle))*space;
            }
            var launch=back?At(target,m.Since,gap):At(origin,m.Since,r);
            var goal=back?At(origin,m.Due,r):At(target,m.Due,gap);
            // Connect the actual endpoints at departure and arrival, curving away from the star.
            var normal=new Vector3(goal.Z-launch.Z,0,launch.X-goal.X).Normalized();
            if(normal.Dot(launch)<0)normal=-normal;
            var bend=(normal+.16f*Vector3.Up)*Mathf.Min(9f,.24f*launch.DistanceTo(goal));
            ship=launch.Lerp(goal,t)+bend*(4*t*(1-t));
            course=goal-launch+bend*(4-8*t);
        }
        var local=_cameraFrame.Transposed()*(ship-_cameraOrigin);
        if(local.Z>=0)return;
        var pixel=ToScreen(local);
        if(pixel.X< -50||pixel.Y< -50||pixel.X>Size.X+50||pixel.Y>Size.Y+50)return;
        _iceCarrier??=new IceKit.Carrier(_registry!);
        var x=course.Normalized();var z=x.Cross(Vector3.Up).Normalized();
        const float scale=.022f;
        _iceCarrier.Root.Transform=new(new Basis(x,z.Cross(x),z).Scaled(Vector3.One*scale),ship);
        _iceCarrier.Root.Visible=true;
        _iceCarrier.Sync(m,now,18*scale*_focal/-local.Z);
        if(IceBlock(local.Normalized())>local.Length())IceShipPixel=pixel;
    }
    private float IceBlock(Vector3 ray)
    {
        float d=float.PositiveInfinity;
        for(int i=0;i<=4;i++)
        {
            var delta=_centers[i];float dot=delta.Dot(ray);
            float q=_worldRadii[i]*_worldRadii[i]-(delta-ray*dot).LengthSquared();
            if(dot>0&&q>=0)d=Math.Min(d,dot-Mathf.Sqrt(q));
        }
        return d;
    }
    internal bool PickIceShip(Vector2 pixel)
    {
        if(!_inSystem||_iceCarrier==null||!_iceCarrier.Root.IsVisibleInTree())return false;
        var ray=Ray(pixel);float d=_iceCarrier.Pick(_cameraOrigin,_cameraFrame*ray,out _);
        return d>=0&&d<IceBlock(ray);
    }
}
