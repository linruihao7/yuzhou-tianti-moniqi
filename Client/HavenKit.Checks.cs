using Godot;
using Cosmos.Core;
using System;
using System.Collections.Generic;

internal sealed partial class HavenKit
{
    internal Vector2 HitPixel(Part part,int index=0)
    {
        if(!Has(part,index))return new(-999,-999);
        bool Visible(Vector2 p)=>p.X>=0&&p.Y>=0&&p.X<_view.Size.X&&p.Y<_view.Size.Y&&Pick(p)==part&&LastIndex==index;
        var screen=Screen(part,index);
        if(Visible(screen))return screen;
        var tag=new Tag(part,index);
        foreach(var piece in _rig.Items)
        {
            if(piece.Tag!=tag)continue;
            var box=piece.Mesh.GetAabb();
            for(int j=0;j<17;j++)
            {
                var v=box.GetCenter();
                if(j>0)v=v.Lerp(box.GetEndpoint((j-1)%8),j<9?.47f:.83f);
                var p=piece.Pose*v;
                if(Camera.IsPositionBehind(p))continue;
                var pixel=Camera.UnprojectPosition(p);
                if(Visible(pixel))return pixel;
            }
        }
        return new(-999,-999);
    }
    internal string Check()
    {
        var h=_rig.Program;
        int ships=0,feet=0,people=0,docked=0,loads=0,tris=0,modules=0,lit=0,windows=0,sheds=0;
        float gap=0,terrain=0;
        var ids=new HashSet<Tag>();
        var berths=new HashSet<(int,int)>();
        foreach(var item in _rig.Items)
        {
            var batch=item.Node.Multimesh;
            var t=batch.GetInstanceTransform(item.Instance);
            int vertices=item.Mesh.SurfaceGetArrayIndexLen(0);
            if(!item.Node.Visible||item.Instance>=batch.VisibleInstanceCount||!t.IsFinite()||t.Basis.Determinant()<=0||
                !item.Mesh.GetAabb().HasVolume()||vertices<=0||vertices%3!=0||t.Origin.DistanceTo(item.Pose.Origin)>.0005f||
                item.Node.Layers!=(item.Shadow?2u:1u)||item.Node.CastShadow!=GeometryInstance3D.ShadowCastingSetting.On)
                throw new InvalidOperationException($"haven invalid piece {item.Form} tag={item.Tag} matrix={t}");
            ids.Add(item.Tag);tris+=vertices/3;
            switch(item.Form)
            {
                case Form.Liner:case Form.Freighter:ships++;break;
                case Form.Freight:loads++;break;
                case Form.Suit:case Form.Cradle:people++;break;
                case Form.Frame:modules++;break;
                case Form.Gallery:
                    windows++;if(item.Powered)lit++;
                    var m=h.Modules[item.Tag.Index];
                    if(item.Powered!=(m.Active&&h.Power&&m.Occupants>0))
                        throw new InvalidOperationException("haven stale apartment light "+m.Id);
                    break;
                case Form.Shed:sheds++;break;
                case Form.Foot:
                    feet++;
                    int i=item.Tag.Index;
                    var ground=_rig.Items.Find(p=>p.Tag==item.Tag&&p.Form is Form.Ground or Form.GroundIce).Mesh;
                    var local=_rig.Surfaces[i].AffineInverse()*t.Origin;
                    var height=OrbitalModels.StationHit(ground,local+Vector3.Up*2,Vector3.Down);
                    terrain=Mathf.Max(terrain,Mathf.Abs(height-2));
                    break;
            }
        }
        if(terrain>.002f)throw new InvalidOperationException("haven foot gap "+terrain);
        if(!Turntable&&_rig.Solo.Id==Part.None)
        {
            int aboard=0,cargo=0,present=0;
            foreach(var b in _rig.Bodies.Values)
                if(!ids.Contains(b.Tag))throw new InvalidOperationException("haven missing body "+b.Tag);
            for(int i=0;i<h.People.Count;i++)
            {
                var p=h.People[i];
                bool visible=p.Alive&&p.Location>0;
                if(visible)present++;
                if(visible!=Has(Part.Person,i))throw new InvalidOperationException("haven resident "+p.Id);
            }
            foreach(var f in h.Traffic)
            {
                if(!f.Loaded)continue;
                aboard++;
                if(f.Food+f.Parts>0)cargo++;
                if(f.Berth>=0&&!berths.Add((f.To,f.Berth)))throw new InvalidOperationException("haven double berth "+f.Id);
                if(f.Leg is not (HavenLeg.Locked or HavenLeg.Unload))continue;
                var ship=_rig.Bodies[new(Part.Ship,f.Id-1)].Pose;
                var seat=_rig.Dock(f.To,f.Berth);
                gap=Mathf.Max(gap,(ship*(Vector3.Down*FerryFoot)).DistanceTo(seat.Origin));docked++;
            }
            int pads=(h.Sites[2].Active?1:0)+(h.Sites[3].Active?1:0);
            if(people!=present||ships!=aboard||loads!=cargo||modules!=h.Modules.Count||gap>.001f||
                sheds!=h.Sites[2].Stores+h.Sites[3].Stores||feet!=pads*6)
                throw new InvalidOperationException($"haven people={people}/{present} ships={ships}/{aboard} cargo={loads}/{cargo} gap={gap} feet={feet} pads={pads} stores={sheds}");
        }
        return FormattableString.Invariant($"model={_target.Id} index={_target.Index} id={h.Id.Code} bodies={ids.Count} pieces={_rig.Items.Count} batches={_rig.Batches} triangles={tris} ships={ships} people={people} loads={loads} locked={docked} dock={gap:F6} feet={feet} terrain={terrain:F6} sheds={sheds} modules={modules} windows={windows} lit={lit} level={h.Level} style={h.Style} lod={Lod(_target.Id,_target.Index)} shade={_rig.Bodies[_target].Shadow}");
    }
    private Tag TestTarget=>_target.Id==Part.Ship?_target:Centre;
    internal void Eclipse(bool dark)
    {
        var radial=(_rig.Bodies[TestTarget].Centre-Home).Normalized();
        Illuminate(dark?-radial:radial);
    }
    internal void Occlude(float portion)
    {
        var tag=TestTarget;
        var body=_rig.Bodies[tag];
        var line=body.Centre-Home;var radial=line.Normalized();
        var across=radial.Cross(Mathf.Abs(radial.Z)>.94f?Vector3.Right:Vector3.Back).Normalized();
        float sine=Mathf.Clamp((Radius+body.Span*1.62f*(.5f-portion))/line.Length(),0,1);
        var eye=body.Centre+(across*sine-radial*Mathf.Sqrt(1-sine*sine))*(line.Length()*2+48);
        Camera.LookAtFromPosition(eye,body.Centre,radial.Cross(across).Normalized());
        Camera.Near=1;_planet.Visible=true;_sky.Position=eye;
        _rig.Solo=tag;_rig.Selected=tag;
        Illuminate(_rig.Sun);
    }
    internal string Challenge()
    {
        var tag=TestTarget;var world=_rig.World;long now=world.Seconds;
        var camera=(_target,_viewMode,_yaw,_pitch,_zoom,_guides,_pan,Turntable);
        try
        {
            Turntable=false;
            void Aim(float y,float p=0)=>Sync(world,View.Close,tag.Id,y,p,index:tag.Index);
            Aim(0);
            var centre=Screen(tag.Id,tag.Index);
            var transforms=new Dictionary<Tag,Transform3D>();
            foreach(var b in _rig.Bodies.Values)transforms.Add(b.Tag,b.Pose);
            for(int i=0;i<=8;i++)
            {
                Aim(Mathf.Tau*i/8);
                foreach(var b in _rig.Bodies.Values)
                    if(!transforms[b.Tag].IsEqualApprox(b.Pose)||now!=world.Seconds)
                        throw new InvalidOperationException("haven camera changed pose "+b.Tag);
                Check();
            }
            float drift=centre.DistanceTo(Screen(tag.Id,tag.Index));
            if(drift>2)throw new InvalidOperationException("haven orbit drift "+drift);
            Aim(0,1.55f);Check();Aim(0,-2.15f);Check();Aim(0);
            Eclipse(true);
            if(!_rig.Bodies[tag].Shadow)throw new InvalidOperationException("haven no eclipse");
            Eclipse(false);
            if(_rig.Bodies[tag].Shadow)throw new InvalidOperationException("haven no sunshine");
            int Probe(float portion)
            {
                Occlude(portion);int hits=0;
                foreach(var piece in _rig.Items)
                {
                    if(tag!=piece.Tag)continue;
                    var faces=piece.Mesh.GetFaces();
                    int stride=Math.Max(1,faces.Length/(3*93))*3;
                    for(int j=0;j+2<faces.Length;j+=stride)
                    {
                        var target=piece.Pose*((faces[j]+faces[j+1]+faces[j+2])/3);
                        if(Pick(Camera.UnprojectPosition(target))==tag.Id&&LastIndex==tag.Index)hits++;
                    }
                }
                return hits;
            }
            int clear=Probe(0),partial=Probe(.5f),hidden=Probe(1);
            if(clear<=partial||partial==0||hidden!=0||HitPixel(tag.Id,tag.Index).X>=0)
                throw new InvalidOperationException($"haven depth {clear}/{partial}/{hidden}");
            int lod=2;
            foreach(float px in new[]{150f,135f,32f,27f,33f,37f,161f,185f})
            {
                lod=IceKit.Carrier.Level(lod,px);
                if(lod!=(px switch{150 or 185=>2,27 or 33=>0,_=>1}))throw new InvalidOperationException("haven LOD");
            }
            return FormattableString.Invariant($"azimuth=8 poles=2 drift={drift:F4} eclipse=1 daylight=1 clear={clear} partial={partial} hidden={hidden} lodSteps=8");
        }
        finally
        {
            Turntable=camera.Turntable;
            Sync(world,camera._viewMode,camera._target.Id,camera._yaw,camera._pitch,camera._zoom,
                camera._guides,camera._pan,camera._target.Index);
        }
    }
}
