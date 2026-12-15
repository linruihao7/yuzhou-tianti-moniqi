using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class LakeKit
{
    internal const int Bays=15;
    private const float BayAngle=Mathf.Tau/(Bays*6);
    private const float HullScale=.48f;
    private static readonly Transform3D DockingPad=At(0,.358f,.42f);
    private static readonly Transform3D SupplyBerth=new(Basis.Identity,new(25,204,24));

    private static Part Kind(LakePart kind)=>kind switch
    {
        LakePart.Mirror=>Part.Mirror,LakePart.Shade=>Part.Shade,LakePart.Coil=>Part.Coil,_=>Part.Belt
    };
    private static Vector3 Receiver(LakeProgram p,LakeAsset a,long now)
    {
        float angle=(float)p.Angle(now);
        float d=Mathf.Sin(angle-p.Aim*Mathf.Pi/2);
        float offset=(a.Index==0?0:a.Index==1?-1:1)*2.94f;
        // Track a swath on the receiver; the optic, highlight and diagnostic
        // outgoing ray are derived from this exact same point in metres.
        if(p.Aim==1)return new(Radius,7*d,offset);
        float x=7*d,z=offset+1.47f*d;
        float level=p.Region.Lake?.93f+.021f*p.Region.Shore:0;
        float sx=MathF.Floor(x/Spacing)*Spacing,sz=MathF.Floor(z/Spacing)*Spacing;
        float u=(x-sx)/Spacing,v=(z-sz)/Spacing;
        float Surface(float h00,float h10,float h01,float h11)=>
            u+v<=1?(1-u-v)*h00+u*h10+v*h01:(u+v-1)*h11+(1-v)*h10+(1-u)*h01;
        float land=Surface(Height(sx,sz),Height(sx+Spacing,sz),Height(sx,sz+Spacing),Height(sx+Spacing,sz+Spacing));
        float water=Surface(Curve(sx,sz),Curve(sx+Spacing,sz),Curve(sx,sz+Spacing),Curve(sx+Spacing,sz+Spacing))+level;
        return new(x,Mathf.Max(land,water),z);
    }
    internal static Transform3D AssetPose(LakeProgram p,LakeAsset a,long now,Vector3 sun)
    {
        int i=a.Index;
        float angle=(float)p.Angle(now);
        switch(a.Kind)
        {
            case LakePart.Mirror:
            {
                var radial=new Basis(Vector3.Back,-angle);
                var station=radial.Y*MirrorRadius+Vector3.Back*(i==0?0:i==1?-18.7f:18.7f);
                var outgoing=(Receiver(p,a,now)-station).Normalized();
                var n=(sun+outgoing).Normalized();
                if(n.LengthSquared()<.8f)n=radial.Y;
                var parked=Upward((radial.Y+radial.Z*.64f).Normalized(),radial.X);
                var active=Upward(n,radial.Z.Cross(n));
                if(a.Stage==LakeStage.Calibration&&a.Due!=long.MaxValue&&a.Due>a.Since)
                    parked=parked.Slerp(active,Ease((now-a.Since)/(float)(a.Due-a.Since)));
                return new(a.Powered&&p.Aim!=2?active:parked,station);
            }
            case LakePart.Shade:
            {
                var frame=Upward(sun,Vector3.Back.Cross(sun));
                var target=Centre+frame.X*(i==0?-4.45f:4.45f)+frame.Z*(Mathf.Sin(angle)*4.1f);
                float along=target.Dot(sun);
                float orbit=206+i*11;
                var centre=target+sun*(Mathf.Sqrt(orbit*orbit-target.LengthSquared()+along*along)-along);
                float sweep=Mathf.PosMod(angle+Mathf.Pi,Mathf.Tau)-Mathf.Pi;
                float outside=Mathf.Max(0,Mathf.Abs(sweep)-Mathf.Pi/4);
                var transfer=new Basis(Vector3.Back,-Mathf.Sign(sweep)*outside*4/3);
                return new(transfer*frame,transfer*centre);
            }
            case LakePart.Coil:
            {
                var orbit=new Basis(Vector3.Up,.645f)*new Basis(Vector3.Back,i==0?-.39f:.41f);
                return new(orbit,orbit.Y*181);
            }
            default:
            {
                var belt=Incline*new Basis(Vector3.Back,-(i-1)*Mathf.Tau/6);
                return new(belt,belt.Y*BeltRadius);
            }
        }
    }
    private static Transform3D Bay(Transform3D root,int slot)
    {
        var frame=root.Basis*new Basis(Vector3.Back,-(slot-Bays/2)*BayAngle);
        return new(frame,frame.Y*BeltRadius);
    }
    private static Transform3D Fin(Transform3D root,int slot,bool powered)=>
        root*At(slot*1.415f,0,0)*Axis(Vector3.Back,powered?.065f:1.46f);
    internal static ShaderMaterial ChartMaterial(bool powered,bool shadow=false)
    {
        var mat=SpaceFinish.Bind(new ShaderMaterial{Shader=new Shader{Code=shadow?Hardware+Umbra:Hardware}});
        mat.SetShaderParameter("lit",powered);mat.SetShaderParameter("shade",shadow);
        return mat;
    }
    // Whole-system chart has a separate camera, clock and origin. Share the
    // installation count, object frames and rigid meshes with the local scene.
    internal static IEnumerable<(Form Form,Transform3D Pose,int Variant)> Distant(LakeProgram p,LakeAsset a,long now,Vector3 sun)
    {
        var frame=AssetPose(p,a,now,sun);
        int style=Math.Abs(a.Style%6);
        bool skin=a.Stage!=LakeStage.Frame;
        switch(a.Kind)
        {
            case LakePart.Mirror:
                yield return(Form.Frame,frame,style);
                if(skin)yield return(Form.Petal,frame,style);
                break;
            case LakePart.Shade:
                yield return(Form.Canopy,frame,style);
                if(skin)for(int j=-4;j<=4;j++)yield return(Form.Louver,Fin(frame,j,a.Powered),style);
                break;
            case LakePart.Coil:
                yield return(Form.Magnet,frame,skin?style:style+6);
                break;
            default:
                for(int j=0;j<Bays;j++)
                {
                    var bay=Bay(frame,j);
                    if(a.Stage!=LakeStage.Online)
                    {
                        if(Math.Abs(j-Bays/2)<=1)yield return(Form.Girder,bay,style);
                        if(j==Bays/2)yield return(Form.Welder,Scale(bay*At(0,1.87f,6.41f),1.6f),style%3);
                        continue;
                    }
                    yield return(Form.Arc,bay,style);
                    if(skin&&j%3==1)yield return(Form.Plant,bay,style);
                }
                break;
        }
    }
    private void Locate()
    {
        _bodies.Clear();Array.Clear(_footprints);Array.Clear(_silhouettes);
        Set(Basin,new(Basis.Identity,Centre+Vector3.Up*Mathf.Max(.28f,WaterLevel)),39,false);
        Set(new(Part.OldPort),new(Basis.Identity,Seat(OldPort)),6.8f,Region.OldPort,new(0,1.16f,0));
        Set(new(Part.Town),new(Basis.Identity,Seat(Town)),8.9f,Region.OldResidents>0,new(0,1.04f,0));
        Set(new(Part.Ice),new(Basis.Identity,Seat(Glacier)),7,P.Running&&P.Ice&&P.IceReserve>0,new(0,1.04f,0));
        if(Region.NewPortBuilt)
            Set(new(Part.NewPort),new(Basis.Identity,Seat(NewPort)),7.8f,Region.NewPort,new(0,1.33f,0));
        if(Region.Farm)
            Set(new(Part.Farm),new(Basis.Identity,Seat(Farm)),8.7f,Region.Crops>0,new(0,.61f,0));
        for(int k=0;k<P.Assets.Count;k++)
        {
            var a=P.Assets[k];var pose=AssetPose(P,a,_now,_sunward);
            var tag=new Tag(Kind(a.Kind),a.Index);
            bool live=a.Kind==LakePart.Belt&&a.Index<P.Belt.Count?P.Belt[a.Index].Powered:a.Powered;
            Set(tag,pose,a.Kind==LakePart.Belt?15:16,live,asset:a);
            if(!live||Eclipsed(pose.Origin,_sunward))continue;
            if(a.Kind==LakePart.Mirror&&P.MirrorOn&&P.Face(_now))
                _footprints[a.Index]=Receiver(P,a,_now);
            if(a.Kind==LakePart.Shade&&P.ShadeOn&&Region.Shadow>0&&_sunward.Y>0)
            {
                float range=HitBall(pose.Origin,-_sunward,Radius);
                if(float.IsFinite(range))_silhouettes[a.Index]=pose.Origin-_sunward*range;
            }
        }
        if(P.Vessel!=0)
            Set(new(Part.Freighter),FlightPose(),3.83f,P.Power);
    }
    private void Equipment(Body b,LakeAsset a)
    {
        int style=Turntable&&StylePreview>=0?Style:Math.Abs(a.Style%6);
        bool skin=a.Stage!=LakeStage.Frame;
        var pose=b.Pose;
        switch(a.Kind)
        {
            case LakePart.Mirror:
                Put(b,Form.Frame,pose,style);
                Put(b,Form.Keel,Scale(pose*At(0,-3.11f,0),.72f),style);
                if(skin)Put(b,Form.Petal,pose,style);
                foreach(int side in Signs)
                {
                    var wing=pose*Turn(side>0?0:Mathf.Pi)*At(1.03f,-2.17f,0);
                    Put(b,Form.Panel,Scale(wing*Axis(Vector3.Right,-.38f*side),1.14f),4*style+(a.Index%4));
                }
                Put(b,Form.Antenna,Scale(pose*At(0,-3.08f,0)*Axis(Vector3.Right,Mathf.Pi),.84f));
                break;
            case LakePart.Shade:
                Put(b,Form.Canopy,pose,style);
                Put(b,Form.Receiver,Scale(pose*At(0,-1.19f,0)*Axis(Vector3.Right,Mathf.Pi*.5f),1.64f));
                if(skin)for(int i=-4;i<=4;i++)Put(b,Form.Louver,Fin(pose,i,b.Powered),style);
                break;
            case LakePart.Coil:
                Put(b,Form.Magnet,pose,skin?style:style+6);
                foreach(int s in Signs)
                    Put(b,Form.Scanner,Scale(pose*At(6.42f*s,.85f,0),.74f));
                break;
            case LakePart.Belt:
                for(int i=0;i<Bays;i++)
                {
                    var unit=Bay(pose,i);
                    if(a.Stage!=LakeStage.Online)
                    {
                        if(Math.Abs(i-Bays/2)<=1)Put(b,Form.Girder,unit,style);
                        continue;
                    }
                    float px=14*_focal/Mathf.Max(.01f,Camera.Position.DistanceTo(unit.Origin));
                    int lod=IceKit.Carrier.Level(_bayLod[a.Index,i],px);
                    _bayLod[a.Index,i]=(byte)lod;
                    Put(b,Form.Arc,unit,style,level:lod);
                    if(!skin)continue;
                    if(i%3==1)
                    {
                        Put(b,Form.Plant,unit,style,level:lod);
                        Put(b,Form.Refinery,Scale(unit*At(0,2.06f,0),.317f),style%3,level:lod);
                    }
                    else
                    {
                        foreach(int s in Signs)
                        {
                            var wing=unit*At(0,.13f,s*1.42f)*Turn(-s*Mathf.Pi/2);
                            Put(b,Form.Panel,Scale(wing,1.37f),4*style+(i%4),level:lod);
                        }
                    }
                }
                break;
        }
        if(a.Repairs>0)Put(b,Form.Repair,pose*At(0,-.55f,1.17f),a.Repairs%3);
        if(a.Stage!=LakeStage.Online)
        {
            float t=a.Due==long.MaxValue||a.Due<=a.Since?0:Ease((_now-a.Since)/(float)(a.Due-a.Since));
            var vessel=pose*Turn(t*4.17f)*At(0,1.87f,a.Kind==LakePart.Belt?6.41f:8.4f);
            Put(b,Form.Welder,Scale(vessel,1.6f),style%3,P.Running&&P.Power);
        }
    }

    private static Transform3D Berth(Vector2 location)=>new Transform3D(Basis.Identity,Seat(location))*DockingPad;
    private static Transform3D Destination(LakeFlight t)=>t.Destination switch
    {
        0=>Berth(OldPort),1=>Berth(NewPort),_=>SupplyBerth
    };
    private static Transform3D Origin(LakeFlight t)=>t.Kind==LakeCargo.Ice?Berth(Glacier):
        new(Basis.Identity,new(-63,223,47));
    private static Transform3D Hull(Transform3D at)=>Scale(at*At(0,HavenKit.FerryFoot*HullScale,0),HullScale);
    private Transform3D FlightPose()
    {
        if(P.Flight is not {} f)return Hull(P.Flights.Count==0?Berth(OldPort):Origin(P.Flights[^1]));
        var source=Origin(f);var berth=Destination(f);
        var over=berth*At(0,4.7f,0);var lane=berth*At(3.21f,12.21f,4.83f);
        float t=(float)f.Progress(_now);
        Transform3D Cruise(Transform3D from,Transform3D to,float u)
        {
            float rise=from.Origin.DistanceTo(to.Origin)*.44f;
            var seat=from.InterpolateWith(to,u);
            seat.Origin=from.Origin.BezierInterpolate(from.Origin+Vector3.Up*rise,to.Origin+Vector3.Up*rise,to.Origin,u);
            return seat;
        }
        return Hull(f.Leg switch
        {
            LakeLeg.Reserved or LakeLeg.Loading=>source,
            LakeLeg.Cruise=>Cruise(source,lane,Ease(t)),
            LakeLeg.Waiting=>lane,
            LakeLeg.Approach=>t<.56f?lane.InterpolateWith(over,Ease(t/.56f)):
                over.InterpolateWith(berth,Ease((t-.56f)/.44f)),
            LakeLeg.Return=>Cruise(berth,source,Ease(t)),
            LakeLeg.Complete or LakeLeg.Cancelled=>source,
            _=>berth
        });
    }
    private void Ship(Body b)
    {
        Put(b,Form.Vessel,b.Pose,Style);
        if(P.Flight is {Loaded:true} f)
        {
            var cargo=b.Pose;
            if(f.Leg==LakeLeg.Unload)cargo*=At(0,1.21f*Ease((float)f.Progress(_now)),0);
            Put(b,Form.Pallet,cargo,f.Kind==LakeCargo.Ice?1:0);
        }
        if(P.Flight is {Destination:2}&&!Turntable)Put(b,Form.Berth,SupplyBerth,Style);
    }
}
