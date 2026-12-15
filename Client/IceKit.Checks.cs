using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class IceKit
{
    // Find an actual visible triangle of an open truss. A projected anchor
    // alone can identify a void, a nearer ship, or the other side of the globe.
    internal Vector2 HitPixel(Part p)
    {
        if(!Has(p))return new(-999,-999);
        var centre=Screen(p);
        bool Valid(Vector2 pixel)=>pixel.X>=0&&pixel.Y>=0&&pixel.X<_viewport.Size.X&&pixel.Y<_viewport.Size.Y&&Pick(pixel)==p;
        if(Valid(centre))return centre;
        for(int i=0;i<_fleet.Count;i++)
        {
            var piece=_fleet.Items[i];
            if(piece.Id!=p)continue;
            var box=piece.Shape.GetAabb();
            var t=piece.Node.Transform;
            for(int k=0;k<=8;k++)
            {
                var pivot=t*(k==0?box.GetCenter():box.GetCenter().Lerp(box.GetEndpoint(k-1),.63f));
                if(Camera.IsPositionBehind(pivot))continue;
                var pixel=Camera.UnprojectPosition(pivot);
                if(Valid(pixel))return pixel;
            }
        }
        return new(-999,-999);
    }

    internal string Check()
    {
        int triangles=0,contacts=0;
        float gap=0;
        var inv=_pad.AffineInverse();
        var found=new HashSet<Part>();
        for(int i=0;i<_fleet.Count;i++)
        {
            var piece=_fleet.Items[i];
            var pose=piece.Node.Transform;
            var box=piece.Shape.GetAabb();
            int indices=piece.Shape.SurfaceGetArrayIndexLen(0);
            if(!piece.Node.Visible || !pose.IsFinite() || pose.Basis.Determinant()<=0 ||
                !box.HasVolume() || indices<3 || indices%3!=0 ||
                piece.Node.CastShadow!=GeometryInstance3D.ShadowCastingSetting.On ||
                piece.Node.Layers!=(_fleet.Shadow[(int)piece.Id]?2u:1u))
                throw new InvalidOperationException($"ice invalid model {piece.Id} piece={i} {box}");
            triangles+=indices/3;found.Add(piece.Id);
            if(_mission.Landed>0&&piece.Form is Form.Shoe or Form.Tyre or Form.Drill)
            {
                if(piece.Form==Form.Drill&&(_mission.Phase!=IcePhase.Sampling||_mission.Progress(_now)<.44))continue;
                // Cast from the actual render node back onto the drawn terrain.
                // The tyre datum is its axle, the other datums are the tips.
                var p=inv*pose.Origin;
                if(piece.Form==Form.Tyre)p.Y-=.28f;
                float hit=OrbitalModels.StationHit(_terrain,p+Vector3.Up,Vector3.Down);
                gap=Mathf.Max(gap,Mathf.Abs(hit-1));
                contacts++;
            }
        }
        for(int i=1;i<=5;i++)
            if(found.Contains((Part)i)!=(Has((Part)i)&&(!Turntable||_focus==(Part)i)))throw new InvalidOperationException("ice missing body "+(Part)i);
        if(Ruined(_mission)&&(Has(Part.Capsule)||Has(Part.Rover)))throw new InvalidOperationException("survivor after impact");
        if(_mission.Landed>0&&(_fleet.Feet!=4||_fleet.Wheels!=6))throw new InvalidOperationException("ice contact count");
        if(_fleet.WheelError>.0005f||_fleet.FootError>.0005f||_fleet.SampleError>.0005f)throw new InvalidOperationException("ice ground separation");
        if(gap>.002f)throw new InvalidOperationException("ice terrain mesh gap "+gap);
        float dock=0;
        if(Has(Part.Capsule)&&(_mission.Docked>0||_mission.Released==0))
            dock=(_fleet.Poses[(int)Part.Capsule]*new Vector3(0,1.62f,0)).DistanceTo(_fleet.Poses[(int)Part.Mother]*new Vector3(1,-1.4f,0));
        if(dock>.0005f)throw new InvalidOperationException("ice capture ring drift "+dock);
        return FormattableString.Invariant($"phase={_mission.Phase} target={_mission.Target} site={_mission.Site} t={_now} batch={_mission.Order.Batch} focus={_focus} mode={_mode} bodies={found.Count} pieces={_fleet.Count} triangles={triangles} lod={Lod(_focus)} shade={_fleet.Shadow[(int)_focus]} feet={_fleet.Feet} wheels={_fleet.Wheels} foot={_fleet.FootError:F6} tyre={_fleet.WheelError:F6} drill={_fleet.SampleError:F6} dock={dock:F6} travel={_fleet.Travel:F4} meshContacts={contacts} meshGap={gap:F6}");
    }

    internal void Eclipse(bool dark)
    {
        var radial=Anchor(Part.Mother).Normalized();
        Illuminate(dark?-radial:radial);
    }
    internal void Occlude(float portion)
    {
        Vector3 ship=Anchor(Part.Mother);
        float radius=ship.Length();
        // A ray through the centreline misses the centre of the sphere by b.
        // At b=R it grazes the limb. The pressure hull straddles that ray.
        float b=Radius+28*(.5f-portion);
        float c=Mathf.Clamp(b/radius,0,1);
        var tangent=_fleet.Poses[(int)Part.Mother].Basis.Z;
        var view=tangent*c-ship.Normalized()*Mathf.Sqrt(1-c*c);
        var eye=ship+view*(radius*2+42);
        Camera.LookAtFromPosition(eye,ship,_fleet.Poses[(int)Part.Mother].Basis.X);
        _sky.Position=eye;
        Camera.Near=1;
        _planet.Visible=true;_field.Visible=false;_surface=false;
        Illuminate(_light);
    }

    internal string Challenge()
    {
        if(!Has(Part.Mother))throw new InvalidOperationException("launch required for ice challenges");
        var view=_view;var focus=_focus;var yaw=_yaw;var pitch=_pitch;var zoom=_zoom;var guides=_guides;var pan=_pan;
        float drift=0;
        try
        {
            void Aim(float turn,float tilt=0,float range=1,View v=View.Close)=>Sync(_mission,_now,v,Part.Mother,turn,tilt,range);
            Aim(0);
            var pixel=Screen(Part.Mother);
            var saved=_fleet.Poses[(int)Part.Mother];
            for(int i=0;i<=8;i++)
            {
                Aim(Mathf.Tau*i/8);
                if(!saved.IsEqualApprox(_fleet.Poses[(int)Part.Mother]))throw new InvalidOperationException("ice camera moved ship");
                Check();
            }
            drift=pixel.DistanceTo(Screen(Part.Mother));
            if(drift>2)throw new InvalidOperationException("ice orbit failed to close");
            Aim(0,1.08f);Check();
            Aim(0,-2.04f);Check();
            Aim(0);
            Eclipse(true);
            if(!_fleet.Shadow[(int)Part.Mother])throw new InvalidOperationException("ice eclipse direct light");
            Eclipse(false);
            if(_fleet.Shadow[(int)Part.Mother])throw new InvalidOperationException("ice daylight missing");
            int clear=0,partial=0,hidden=0;
            int Count()
            {
                int n=0;
                for(int i=0;i<_fleet.Count;i++)
                {
                    var item=_fleet.Items[i];
                    if(item.Id!=Part.Mother)continue;
                    var point=item.Node.Transform*item.Shape.GetAabb().GetCenter();
                    if(Pick(Camera.UnprojectPosition(point))==Part.Mother)n++;
                }
                return n;
            }
            Occlude(0);clear=Count();
            Occlude(.5f);partial=Count();
            Occlude(1);hidden=Count();
            if(clear==0||partial==0||partial>=clear||hidden!=0||HitPixel(Part.Mother).X>=0)
                throw new InvalidOperationException($"ice horizon picks {clear}/{partial}/{hidden}");
            int level=2;
            foreach(float px in new[]{150f,135f,32f,27f,33f,37f,161f,185f})
            {
                int next=Carrier.Level(level,px);
                if(next!=(px switch{150 or 185=>2,27 or 33=>0,_=>1}))throw new InvalidOperationException("ice lod hysteresis");
                level=next;
            }
            return FormattableString.Invariant($"azimuth=8 poles=2 drift={drift:F4} eclipse=1 daylight=1 clear={clear} partial={partial} hidden={hidden} lodSteps=8");
        }
        finally{Sync(_mission,_now,view,focus,yaw,pitch,zoom,guides,pan);}
    }
}
