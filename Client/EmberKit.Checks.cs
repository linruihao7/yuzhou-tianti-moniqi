using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class EmberKit
{
    internal Part Pick(Vector2 pixel)
    {
        LastIndex=0;
        if(pixel.X<0||pixel.Y<0||pixel.X>=_view.Size.X||pixel.Y>=_view.Size.Y)return Part.None;
        Vector3 origin=Camera.ProjectRayOrigin(pixel),direction=Camera.ProjectRayNormal(pixel);
        float near=Camera.Near/Mathf.Max(.001f,-direction.Dot(Camera.Basis.Z));
        float best=Camera.Far;
        var chosen=default(Tag);
        for(int i=0;i<_systems;i++)
        {
            if(_stars[i].Visible)
            {
                float t=Intersect(origin,direction,Suns[i],SunRadius);
                if(t>=near&&t<best){best=t;chosen=new(Part.Star,i);}
            }
            if(_planets[i].Visible)
            {
                float t=Intersect(origin,direction,_worlds[i].Origin,PlanetRadius);
                if(t<near||t>=best)continue;
                best=t;chosen=i==0?new(Part.Home):i==1&&P.Founded>0?new(Part.Colony):new(Part.Star,i);
            }
        }
        foreach(var piece in _pieces)
        {
            var frame=piece.Pose.AffineInverse();
            float t=OrbitalModels.StationHit(piece.Mesh,frame*origin,frame.Basis*direction);
            if(t>=best||t<near)continue;
            best=t;chosen=piece.Tag;
        }
        int index=_swarm.Pick(origin,direction,ref best,near);
        if(index>=0)chosen=new(Part.Collector,index);
        LastIndex=chosen.Index;return chosen.Id;
    }
    internal Vector2 HitPixel(Part p,int index=0)
    {
        var none=new Vector2(-999,-999);
        if(!Has(p,index))return none;
        var tag=Resolve(p,index);
        bool Visible(Vector2 xy)=>Pick(xy)==tag.Id&&LastIndex==index;
        var centre=Screen(p,index);
        if(Visible(centre))return centre;
        Vector2 Seek(ArrayMesh mesh,Transform3D pose)
        {
            var box=mesh.GetAabb();
            for(int i=0;i<17;i++)
            {
                Vector3 loc=box.GetCenter();
                if(i>0)loc=loc.Lerp(box.GetEndpoint((i-1)%8),i<9?.45f:.73f);
                var at=pose*loc;
                if(Camera.IsPositionBehind(at))continue;
                var pixel=Camera.UnprojectPosition(at);
                if(Visible(pixel))return pixel;
            }
            // A spoke, aperture or truss can leave every box sample empty.
            // Probe points strictly inside the original triangle faces too.
            var vertices=mesh.GetFaces();
            int step=Math.Max(1,vertices.Length/(3*28))*3;
            for(int j=0;j+2<vertices.Length;j+=step)
            {
                var at=pose*((vertices[j]+vertices[j+1]+vertices[j+2])/3);
                if(Camera.IsPositionBehind(at))continue;
                var pixel=Camera.UnprojectPosition(at);
                if(Visible(pixel))return pixel;
            }
            return none;
        }
        if(p==Part.Collector&&_swarm.Shape(index) is {} surface)return Seek(surface,_swarm.Pose(index));
        if(p==Part.Star)
        {
            var point=Suns[index];
            for(int i=0;i<16;i++)
            {
                var spot=point+Camera.Basis*new Vector3(Mathf.Cos(i*2.4f),Mathf.Sin(i*2.4f),0)*SunRadius*(i*.05f);
                if(Camera.IsPositionBehind(spot))continue;
                var xy=Camera.UnprojectPosition(spot);if(Visible(xy))return xy;
            }
        }
        foreach(var piece in _pieces)
        {
            if(piece.Tag!=tag)continue;
            var xy=Seek(piece.Mesh,piece.Pose);if(xy.X>=0)return xy;
        }
        return none;
    }

    internal string Check()
    {
        int stars=0,lit=0,cold=0,hot=0,shade=0,loads=0,triangles=0,arms=0,ships=0,batches=0;
        int collectorCount=_swarm.Verify(P,_now);
        var tags=new HashSet<Tag>();
        foreach(var batch in _batches.Values)if(batch.Node.Visible)batches++;
        foreach(var piece in _pieces)
        {
            var group=piece.Batch;
            var transform=group.Data.GetInstanceTransform(piece.Instance);
            int n=piece.Mesh.SurfaceGetArrayIndexLen(0);
            if(!group.Node.Visible||piece.Instance>=group.Data.VisibleInstanceCount||
                !transform.IsFinite()||transform.Basis.Determinant()<=0||!piece.Mesh.GetAabb().HasVolume()||
                n<=0||n%3!=0||transform.Origin.DistanceTo(piece.Pose.Origin)>.001f||
                (group.Data.GetInstanceCustomData(piece.Instance).R>.5f)!=(piece.State.R>.5f))
                throw new InvalidOperationException($"ember invalid {piece.Tag} {piece.Form} {transform}");
            tags.Add(piece.Tag);triangles+=n/3;
            if(piece.State.B>.5f)shade++;
            if(piece.State.R>.5f)lit++;else cold++;
            switch(piece.Form)
            {
                case Form.HotRing:if(piece.State.R>.5f)hot++;break;
                case Form.Load:case Form.Freight:case Form.Probe:loads++;break;
                case Form.Boom:arms++;break;
                case Form.Ship:case Form.Trunk:case Form.SailBus:case Form.Skiff:case Form.Liner:ships++;break;
            }
        }
        float berth=0;
        foreach(var b in _bodies.Values)
        {
            if(Turntable&&b.Tag!=_target)continue;
            if(b.Tag.Id==Part.Star){stars++;continue;}
            if(b.Tag.Id==Part.Collector)continue;
            if(!tags.Contains(b.Tag)||!b.Pose.IsFinite()||b.Pose.Basis.Determinant()<=0)
                throw new InvalidOperationException("ember missing "+b.Tag);
            if(b.Tag.Id==Part.Builder)
            {
                var ship=P.Builders[b.Tag.Index];
                if(ship.Leg is EmberLeg.Idle or EmberLeg.Reserved or EmberLeg.Loading)
                    berth=Math.Max(berth,(b.Pose*new Vector3(6.6f,0,0)).DistanceTo((_dock*Berth(ship.Index)).Origin));
                if(ship.Leg is EmberLeg.Lock or EmberLeg.Unload or EmberLeg.Assemble or EmberLeg.Trial)
                    berth=Math.Max(berth,b.Pose.Origin.DistanceTo(ServiceAt(P.Collectors[ship.Target],_now).Origin));
            }
            if(b.Tag.Id==Part.Return&&P.Return is {Leg:EmberLeg.Lock or EmberLeg.Unload or EmberLeg.Complete}&&P.Dock.Scrapped==0)
                berth=Math.Max(berth,(b.Pose*new Vector3(6.6f,0,0)).DistanceTo((_dock*Berth(2)).Origin));
        }
        if(berth>.0007f||_now!=_world.Seconds)throw new InvalidOperationException("ember berth error "+berth);
        if(!Turntable)
        {
            int panels=0,active=0;
            foreach(var c in P.Collectors)
            {
                if(Swarm.Present(c))panels++;
                if(c.Online)active++;
                if(_swarm.Has(c.Index)!=Swarm.Present(c))throw new InvalidOperationException("ember gap "+c.Id);
            }
            if(panels!=collectorCount||active!=P.Online||Has(Part.Colony)!=(P.Founded>0)||
                Has(Part.Dock)!=(P.Dock.Built>0&&P.Dock.Scrapped==0)||!P.Dock.Online&&hot>0)
                throw new InvalidOperationException($"ember ledger {panels}/{collectorCount} {active}/{P.Online} heat={hot}");
            foreach(var b in P.Builders)
            {
                bool present=b.Id>0;
                bool loaded=_pieces.Exists(o=>o.Tag==new Tag(Part.Builder,b.Index)&&o.Form==Form.Load);
                if(present!=Has(Part.Builder,b.Index)||loaded!=(b.Cargo>0))
                    throw new InvalidOperationException("ember ship cargo "+b.Index);
            }
        }
        return FormattableString.Invariant($"model={_target.Id} index={_target.Index} stars={stars} bodies={_bodies.Count} pieces={_pieces.Count} meshBatches={batches} triangles={triangles} checked={collectorCount} lit={lit} cold={cold} furnace={hot} shadow={shade} arms={arms} ships={ships} loads={loads} dock={berth:F6} operator={P.Dock.Operator} pressure={P.Dock.Pressure} wear={P.Dock.Wear} charge={P.Dock.Charge} power={P.Output} {Stats}");
    }

    internal void Occlude(float portion)
    {
        var b=_bodies[_target];
        var radial=(b.Pivot-Suns[0]).Normalized();
        var side=radial.Cross(Math.Abs(radial.Y)>.95f?Vector3.Back:Vector3.Up).Normalized();
        float ratio=Mathf.Clamp((SunRadius+(1-2*portion)*b.Span)/b.Pivot.Length(),0,.998f);
        var eye=b.Pivot+(side*ratio-radial*Mathf.Sqrt(1-ratio*ratio))*(b.Pivot.Length()+SunRadius*2.42f);
        Camera.LookAtFromPosition(eye,b.Pivot,side.Cross(radial).Normalized());
        Camera.Near=.035f;_stars[0].Visible=true;_sky.Position=eye;
    }
    internal string Challenge()
    {
        var saved=(_mode,_target,_yaw,_pitch,_zoom,_pan,Turntable,StylePreview,_diagnostic);
        long time=_world.Seconds;
        var tag=Has(Part.Collector)?new Tag(Part.Collector):Has(Part.Dock)?Resolve(Part.Dock,0):new Tag(Part.Mine);
        try
        {
            Turntable=true;StylePreview=-1;Diagnostics(0);
            void Aim(float yaw,float pitch=0)=>Sync(_world,View.Close,tag.Id,yaw,pitch,index:tag.Index);
            Aim(0);
            var original=_bodies[tag].Pose;
            var start=Screen(tag.Id,tag.Index);
            for(int i=0;i<=8;i++)
            {
                Aim(i*Mathf.Tau/8);
                if(!_bodies[tag].Pose.IsEqualApprox(original)||_world.Seconds!=time)
                    throw new InvalidOperationException("ember camera changed pose");
                Check();
            }
            float drift=start.DistanceTo(Screen(tag.Id,tag.Index));
            if(drift>2)throw new InvalidOperationException("ember camera drift "+drift);
            Aim(0,-1.57f);Check();Aim(0,1.57f);Check();Aim(0);
            int clear=0,partial=0,hidden=0;
            if(tag.Id==Part.Collector)
            {
                int Probe(float fraction)
                {
                    Occlude(fraction);
                    int hits=0;
                    var mesh=_swarm.Shape(tag.Index)!;
                    var v=mesh.GetFaces();
                    int step=Math.Max(1,v.Length/(3*113))*3;
                    for(int j=0;j+2<v.Length;j+=step)
                    {
                        var point=original*((v[j]+v[j+1]+v[j+2])/3);
                        if(Pick(Camera.UnprojectPosition(point))==tag.Id&&LastIndex==tag.Index)hits++;
                    }
                    return hits;
                }
                clear=Probe(0);partial=Probe(.5f);hidden=Probe(1);
                if(clear<=partial||partial==0||hidden!=0||HitPixel(tag.Id,tag.Index).X>=0)
                    throw new InvalidOperationException($"ember occlusion {clear}/{partial}/{hidden}");
            }
            // Rays of sunlight in the same scene must enter and leave the
            // parent's shadow cylinder independently of the camera angle.
            var planet=_worlds[0].Origin;
            var light=(Suns[0]-planet).Normalized();
            if(Intersect(planet-10*light,light,planet,PlanetRadius)>=10||
                Intersect(planet+10*light,light,planet,PlanetRadius)!=float.PositiveInfinity)
                throw new InvalidOperationException("ember eclipse");
            int lod=2;
            foreach(float px in new[]{150f,135f,32f,27f,33f,37f,161f,185f})
            {
                lod=IceKit.Carrier.Level(lod,px);
                if(lod!=(px switch{150 or 185=>2,27 or 33=>0,_=>1}))throw new InvalidOperationException("ember LOD");
            }
            return FormattableString.Invariant($"azimuth=8 poles=2 drift={drift:F4} eclipse=1 daylight=1 clear={clear} partial={partial} hidden={hidden} lodSteps=8");
        }
        finally
        {
            Turntable=saved.Turntable;StylePreview=saved.StylePreview;Diagnostics(saved._diagnostic);
            Sync(_world,saved._mode,saved._target.Id,saved._yaw,saved._pitch,saved._zoom,saved._pan,saved._target.Index);
        }
    }
}
