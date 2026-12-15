using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class LakeKit
{
    internal Part Pick(Vector2 pixel)
    {
        LastIndex=0;
        if(pixel.X<0||pixel.Y<0||pixel.X>=_view.Size.X||pixel.Y>=_view.Size.Y)return Part.None;
        var o=Camera.ProjectRayOrigin(pixel);var d=Camera.ProjectRayNormal(pixel);
        float hit=_planet.Visible?HitBall(o,d,Radius):float.PositiveInfinity;
        var tag=default(Tag);
        foreach(var part in _items)
        {
            var inv=part.Pose.AffineInverse();
            float t=OrbitalModels.StationHit(part.Mesh,inv*o,inv.Basis*d);
            if(t>=hit||t<Camera.Near)continue;
            hit=t;tag=part.Tag;
        }
        if(_land.Visible)
        {
            // Skip the large relief mesh when the nearest hull is in space.
            if(o.Length()<Radius+36||HitBall(o,d,Radius+36)<hit)
            {
                float t=OrbitalModels.StationHit(_dryMesh,o,d);
                if(t<hit){hit=t;tag=Basin;}
                if(_sea.Visible&&OrbitalModels.StationHit(_wetMesh,o-_sea.Position,d)<hit)tag=Basin;
            }
        }
        LastIndex=tag.Index;
        return tag.Id;
    }
    internal Vector2 HitPixel(Part p,int index=0)
    {
        var tag=new Tag(p,index);
        if(!_bodies.TryGetValue(tag,out var b))return new(-999,-999);
        bool Visible(Vector2 pt)=>Pick(pt)==p&&LastIndex==index;
        var centre=Screen(p,index);
        if(Visible(centre))return centre;
        if(_planet.Visible&&HitBall(Camera.Position,(b.Centre-Camera.Position).Normalized(),Radius-b.Span)
            <Camera.Position.DistanceTo(b.Centre)-b.Span&&p!=Part.Belt)return new(-999,-999);
        foreach(var item in _items)
        {
            if(item.Tag!=tag||item.Form is Form.Road or Form.Bypass or Form.Causeway)continue;
            var box=item.Mesh.GetAabb();
            for(int i=0;i<17;i++)
            {
                var point=box.GetCenter();
                if(i>0)point=point.Lerp(box.GetEndpoint((i-1)%8),i<9?.49f:.81f);
                var place=item.Pose*point;
                if(Camera.IsPositionBehind(place))continue;
                var pt=Camera.UnprojectPosition(place);
                if(Visible(pt))return pt;
            }
        }
        return new(-999,-999);
    }

    internal string Check()
    {
        var tags=new HashSet<Tag>();
        int arcs=0,frames=0,light=0,shadow=0,loads=0,freighters=0,mirrors=0,coils=0,panels=0,triangles=0,spots=0;
        int residents=0,traffic=0,drones=0,installed=0;
        float dock=0,aim=0;
        foreach(var item in _items)
        {
            var group=item.Group;
            var pose=group.Data.GetInstanceTransform(item.Slot);
            int count=item.Mesh.SurfaceGetArrayIndexLen(0);
            if(!group.Node.Visible||item.Slot>=group.Data.VisibleInstanceCount||!pose.IsFinite()||
                pose.Basis.Determinant()<=0||!item.Mesh.GetAabb().HasVolume()||count<=0||count%3!=0||
                pose.Origin.DistanceTo(item.Pose.Origin)>.0008f||group.Node.Layers!=(item.Shadow?2u:1u))
                throw new InvalidOperationException($"lake invalid {item.Tag} {item.Form} {pose}");
            tags.Add(item.Tag);triangles+=count/3;
            if(item.Shadow)shadow++;
            switch(item.Form)
            {
                case Form.Girder:frames++;break;
                case Form.Arc:
                    arcs++;
                    if(item.Lit)light++;
                    if(item.Tag.Index<P.Segments&&item.Lit!=P.Belt[item.Tag.Index].Powered)
                        throw new InvalidOperationException("lake belt lamp "+item.Tag.Index);
                    break;
                case Form.Vessel:freighters++;break;
                case Form.Pallet:loads++;break;
                case Form.Frame:mirrors++;break;
                case Form.Magnet:coils++;break;
                case Form.Canopy:panels++;break;
                case Form.Welder:drones++;break;
                case Form.Worker:residents++;break;
                case Form.Truck:traffic++;break;
            }
        }
        if(!Turntable)
        {
            if(_now!=_world.Seconds||P.Assets.Count*2!=P.Installed||_sea.Visible!=Region.Lake||
                Region.NewPortBuilt!=Has(Part.NewPort)||Region.Farm!=Has(Part.Farm)||
                Has(Part.Freighter)!=(P.Vessel!=0)||freighters!=(P.Vessel==0?0:1)||
                loads!=(P.Flight is {Loaded:true}?1:0)||residents!=Math.Min(3,Region.OldResidents)+Math.Min(3,Region.NewResidents))
                throw new InvalidOperationException($"lake state changed t={_now} loads={loads} residents={residents}");
            foreach(var body in _bodies.Values)
            {
                if(body.Tag!=Basin&&!tags.Contains(body.Tag))throw new InvalidOperationException("lake missing "+body.Tag);
                if(body.Asset is not {} a)continue;
                if(a.Stage==LakeStage.Online)installed++;
                if(a.Kind!=LakePart.Mirror)continue;
                var receiver=_footprints[a.Index];
                if(receiver==default)continue;
                if(!a.Powered||!P.Face(_now)||P.Aim==2)
                    throw new InvalidOperationException("lake beam without line of sight");
                var n=body.Pose.Basis.Y;
                var reflected=2*n.Dot(_sunward)*n-_sunward;
                var target=(receiver-body.Pose.Origin).Normalized();
                aim=Mathf.Max(aim,reflected.DistanceTo(target));spots++;
            }
            if(aim>.0001f||arcs!=Bays*P.Segments||frames!=(P.Building?.Kind==LakePart.Belt?3:0)||
                installed!=P.Segments+P.Mirrors+P.Coils+P.Shades||P.Assets.Count!=arcs/Bays+frames/3+mirrors+panels+coils||
                drones!=(P.Building==null?0:1))
                throw new InvalidOperationException($"lake assembly arcs={arcs} built={installed} beam={aim}");
            if(P.Flight is {Leg:LakeLeg.Locked or LakeLeg.Unload or LakeLeg.Arrived} t)
            {
                var ship=_bodies[new(Part.Freighter)].Pose;
                dock=(ship*(Vector3.Down*HavenKit.FerryFoot)).DistanceTo(Destination(t).Origin);
                if(dock>.0007f)throw new InvalidOperationException("lake berth gap "+dock);
            }
        }
        return FormattableString.Invariant($"model={_target.Id} index={_target.Index} bodies={_bodies.Count} pieces={_items.Count} batches={_batches} triangles={triangles} shadow={shadow} stage={P.Building?.Stage} built={installed} mirrors={mirrors} beams={spots} residual={aim:F7} panels={panels} coils={coils} arcs={arcs} frames={frames} litBays={light} segments={P.Segments} ships={freighters} loads={loads} dock={dock:F6} survey={P.Surveyed} waterY={WaterLevel:F3} people={residents} vehicles={traffic} lod={Lod(_target.Id,_target.Index)}");
    }
    internal void Eclipse(bool dark)
    {
        var test=_bodies[_target];
        var radial=test.Centre.Normalized();
        _sunward=dark?-radial:(radial+Vector3.Left*.35f).Normalized();
        Array.Clear(_footprints);Array.Clear(_silhouettes);
        Light();
    }

    internal void Occlude(float portion)
    {
        var b=_bodies[_target];
        var radial=b.Centre.Normalized();
        var across=radial.Cross(Mathf.Abs(radial.Z)>.93f?Vector3.Right:Vector3.Back).Normalized();
        float sine=Mathf.Clamp((Radius+b.Span*1.64f*(.5f-portion))/b.Centre.Length(),0,1);
        var eye=b.Centre+(across*sine-radial*Mathf.Sqrt(1-sine*sine))*(b.Centre.Length()*2+39);
        Camera.LookAtFromPosition(eye,b.Centre,radial.Cross(across).Normalized());
        Camera.Near=1;_planet.Visible=true;_sky.Position=eye;
    }
    internal string Challenge()
    {
        var saved=(_mode,_target,_yaw,_pitch,_zoom,_pan,Turntable,StylePreview,_diagnostic);
        var now=_world.Seconds;
        var tag=Has(Part.Mirror)?new Tag(Part.Mirror):Has(Part.Belt)?new Tag(Part.Belt):new Tag(Part.OldPort);
        try
        {
            Diagnostics(0);Turntable=true;StylePreview=-1;
            void Aim(float yaw,float pitch=0)=>Sync(_world,View.Close,tag.Id,yaw,pitch,index:tag.Index);
            Aim(0);
            var poses=new Dictionary<Tag,Transform3D>();
            foreach(var b in _bodies.Values)poses.Add(b.Tag,b.Pose);
            var start=Screen(tag.Id,tag.Index);
            for(int i=0;i<=8;i++)
            {
                Aim(i*Mathf.Tau/8);
                foreach(var b in _bodies.Values)
                    if(!poses[b.Tag].IsEqualApprox(b.Pose)||_world.Seconds!=now)
                        throw new InvalidOperationException("lake camera changed pose "+b.Tag);
                Check();
            }
            float drift=start.DistanceTo(Screen(tag.Id,tag.Index));
            if(drift>2)throw new InvalidOperationException("lake camera drift "+drift);
            Aim(0,-1.57f);Check();Aim(0,1.57f);Check();Aim(0);
            Eclipse(true);
            if(!Eclipsed(_bodies[tag].Centre,_sunward))throw new InvalidOperationException("lake false night");
            Eclipse(false);
            if(Eclipsed(_bodies[tag].Centre,_sunward))throw new InvalidOperationException("lake false day");
            int Probe(float portion)
            {
                Occlude(portion);
                int hits=0;
                foreach(var item in _items)
                {
                    if(item.Tag!=tag||item.Form is not (Form.Frame or Form.Petal))continue;
                    var v=item.Mesh.GetFaces();
                    int step=Math.Max(1,v.Length/(73*3))*3;
                    for(int j=0;j+2<v.Length;j+=step)
                    {
                        var point=item.Pose*((v[j]+v[j+1]+v[j+2])/3);
                        if(Pick(Camera.UnprojectPosition(point))==tag.Id&&LastIndex==tag.Index)hits++;
                    }
                }
                return hits;
            }
            int clear=0,partial=0,hidden=0;
            if(tag.Id==Part.Mirror)
            {
                clear=Probe(0);partial=Probe(.5f);hidden=Probe(1);
                if(clear<=partial||partial==0||hidden!=0||HitPixel(tag.Id,tag.Index).X>=0)
                    throw new InvalidOperationException($"lake occlusion {clear}/{partial}/{hidden}");
            }
            int lod=2;
            foreach(float px in new[]{150f,135f,32f,27f,33f,37f,161f,185f})
            {
                lod=IceKit.Carrier.Level(lod,px);
                if(lod!=(px switch{150 or 185=>2,27 or 33=>0,_=>1}))throw new InvalidOperationException("lake LOD");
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
