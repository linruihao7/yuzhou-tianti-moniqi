using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class ForgeKit
{
    internal Vector2 HitPixel(Part part,int index=0)
    {
        var tag=new Tag(part,index);
        if(!Has(part,index))return new(-999,-999);
        bool Visible(Vector2 v)=>v.X>0&&v.Y>0&&v.X<_view.Size.X&&v.Y<_view.Size.Y&&Pick(v)==part&&LastIndex==index;
        var pixel=Screen(part,index);
        if(Visible(pixel))return pixel;
        foreach(var p in _rig.Items)
        {
            if(p.Tag!=tag)continue;
            var box=p.Mesh.GetAabb();var c=box.GetCenter();
            for(int j=0;j<17;j++)
            {
                Vector3 point=p.Pose*(j==0?c:c.Lerp(box.GetEndpoint((j-1)%8),j<9?.43f:.78f));
                if(Camera.IsPositionBehind(point))continue;
                pixel=Camera.UnprojectPosition(point);
                if(Visible(pixel))return pixel;
            }
        }
        return new(-999,-999);
    }

    internal string Check()
    {
        var f=_rig.Program;
        int tris=0,feet=0,occupants=0,docked=0,loads=0;
        float gap=0,contact=0,liftError=0;
        var ids=new HashSet<Tag>();
        var ground=_rig.Items.Find(p=>p.Form==Form.Terrain).Mesh;
        var inverse=_rig.Planet.AffineInverse();
        var berths=new HashSet<int>();
        foreach(var p in _rig.Items)
        {
            var instances=p.Node.Multimesh;
            var t=instances.GetInstanceTransform(p.Instance);
            int count=p.Mesh.SurfaceGetArrayIndexLen(0);
            // Read the transform back from the GPU submission object. A stale
            // instance count after a branch or LOD swap must be detectable.
            if(!p.Node.Visible||p.Instance>=instances.VisibleInstanceCount||!t.IsFinite()||t.Basis.Determinant()<=0||
                t.Origin.DistanceTo(p.Pose.Origin)>.0005f||!p.Mesh.GetAabb().HasVolume()||count<=0||count%3!=0||
                p.Node.CastShadow!=GeometryInstance3D.ShadowCastingSetting.On||
                p.Node.Layers!=(_rig.Bodies[p.Tag.Slot].Shadow?2u:1u))
                throw new InvalidOperationException($"forge invalid instance {p.Tag} form={p.Form} #{p.Instance} transform={t}");
            tris+=count/3;ids.Add(p.Tag);
            if(p.Form==Form.Carrier)occupants++;
            if(p.Form==Form.Load&&p.Tag.Id is Part.Ship or Part.Ferry)loads++;
            if(p.Form is Form.Foundation or Form.Drum&&ground!=null)
            {
                var site=inverse*t.Origin;
                float distance=OrbitalModels.StationHit(ground,site+Vector3.Up*2,Vector3.Down);
                gap=Mathf.Max(gap,Mathf.Abs(distance-2));
                if(p.Form==Form.Foundation)feet++;
            }
            if(p.Form==Form.Cable)
            {
                liftError=Mathf.Max(t.Origin.DistanceTo(_rig.Bodies[(int)Part.Lift].Pose.Origin),
                    (t*Vector3.Up).DistanceTo(_rig.Tip.Origin));
            }
        }
        if(gap>.002f||liftError>.002f)throw new InvalidOperationException($"forge terrain={gap}, cable={liftError}");
        if(!Turntable)
        {
            int cargo=0;
            foreach(var b in _rig.Bodies)
                if(b.Present&&!ids.Contains(b.Tag)&&!(b.Tag.Id==Part.Mine&&f.Installed==0))
                    throw new InvalidOperationException("forge missing "+b.Tag);
            for(int i=0;i<f.Ships.Count;i++)
            {
                var s=f.Ships[i];
                if(s.Cargo>0)cargo++;
                if(s.Berth>=0&&!berths.Add(s.Berth))throw new InvalidOperationException("forge double berth "+s.Berth);
                if(s.Leg is not (ForgeLeg.Lock or ForgeLeg.Unload))continue;
                var ship=_rig.Bodies[new Tag(f.Busy?Part.Ship:Part.Ferry,i).Slot].Pose;
                var berth=_rig.Bodies[new Tag(Part.Berth,s.Berth).Slot].Pose;
                contact=Mathf.Max(contact,(ship*new Vector3(6.6f,0,0)).DistanceTo(berth.Origin));
                docked++;
            }
            int shoes=f.Installed==0?0:f.Elevator?12:8;
            if(occupants!=f.Ships.Count||loads!=cargo||contact>.001f||feet!=shoes)
                throw new InvalidOperationException($"forge mismatch ships={occupants}/{f.Ships.Count} loads={loads}/{cargo} dock={contact} feet={feet}/{shoes}");
        }
        return FormattableString.Invariant($"model={_target.Id} index={_target.Index} mine={f.Mine} pit={f.Pit} build={f.Build} id={f.Hull.Code} bodies={ids.Count} pieces={_rig.Items.Count} batches={_rig.Batches} triangles={tris} ships={occupants} carriers={f.Active} loads={loads} queue={f.Queue} modules={f.Modules.Count} berths={f.Berths} locked={docked} dock={contact:F6} feet={feet} terrain={gap:F6} cable={liftError:F6} lod={Lod(_target.Id,_target.Index)} shade={_rig.Bodies[_target.Slot].Shadow}");
    }

    private Tag TestTarget=>_target.Id is Part.Ferry or Part.Ship or Part.Depot or Part.Port?_target:
        new(_rig.Program.Busy?Part.Port:Part.Depot);
    internal void Eclipse(bool dark)
    {
        var radial=(_rig.Bodies[TestTarget.Slot].Centre-Home).Normalized();
        Illuminate(dark?-radial:radial);
    }
    internal void Occlude(float portion)
    {
        var tag=TestTarget;
        var target=_rig.Bodies[tag.Slot].Centre;
        var line=target-Home;
        var u=line.Normalized();
        float b=Radius+Span(tag.Id)*1.57f*(.5f-portion);
        float c=Mathf.Clamp(b/line.Length(),0,1);
        var t=u.Cross(Mathf.Abs(u.Z)>.91f?Vector3.Right:Vector3.Back).Normalized();
        var v=t*c-u*Mathf.Sqrt(1-c*c);
        var eye=target+v*(line.Length()*2+48);
        Camera.LookAtFromPosition(eye,target,u.Cross(t).Normalized());
        Camera.Near=1;_sky.Position=eye;_planet.Visible=true;
        // Isolate the occulting limb from the other ship lanes for V4.
        _rig.Solo=tag;_rig.Selected=tag;
        Illuminate(Key);
    }
    internal string Challenge()
    {
        var tag=TestTarget;var selected=_target;var view=_framing;
        var yaw=_yaw;var pitch=_pitch;var zoom=_zoom;var pan=_pan;var guides=_guides;
        var turn=Turntable;long now=_world.Seconds;
        if(!_rig.Has(tag))throw new InvalidOperationException("forge commissioning required");
        try
        {
            Turntable=false;
            void Aim(float y,float p=0)=>Sync(_world,View.Close,tag.Id,y,p,index:tag.Index);
            Aim(0);
            var screen=Screen(tag.Id,tag.Index);
            var saved=_rig.Bodies[tag.Slot].Pose;
            for(int i=0;i<=8;i++)
            {
                Aim(Mathf.Tau*i/8);
                if(!_rig.Bodies[tag.Slot].Pose.IsEqualApprox(saved)||_world.Seconds!=now)
                    throw new InvalidOperationException("forge camera altered trajectory");
                Check();
            }
            float drift=screen.DistanceTo(Screen(tag.Id,tag.Index));
            if(drift>2)throw new InvalidOperationException("forge orbit drift "+drift);
            Aim(0,1.51f);Check();Aim(0,-2.12f);Check();Aim(0);
            Eclipse(true);
            if(!_rig.Bodies[tag.Slot].Shadow)throw new InvalidOperationException("forge eclipse");
            Eclipse(false);
            if(_rig.Bodies[tag.Slot].Shadow)throw new InvalidOperationException("forge unlit");
            int Probe(float portion)
            {
                Occlude(portion);
                int hits=0;
                // From exactly the same orientation all target faces remain
                // testable. Probe real vertices just inside their triangles.
                foreach(var item in _rig.Items)
                {
                    if(item.Tag!=tag)continue;
                    var v=item.Mesh.GetFaces();
                    int stride=Math.Max(1,v.Length/(90*3))*3;
                    for(int k=0;k+2<v.Length;k+=stride)
                    {
                        var p=item.Pose*((v[k]+v[k+1]+v[k+2])/3);
                        var pixel=Camera.UnprojectPosition(p);
                        if(Pick(pixel)==tag.Id&&LastIndex==tag.Index)hits++;
                    }
                }
                return hits;
            }
            int clear=Probe(0),partial=Probe(.5f),hidden=Probe(1);
            if(clear<=partial||partial==0||hidden!=0||HitPixel(tag.Id,tag.Index).X>=0)
                throw new InvalidOperationException($"forge occultation {clear}/{partial}/{hidden}");
            int level=2;
            foreach(float px in new[]{150f,135f,32f,27f,33f,37f,161f,185f})
            {
                level=IceKit.Carrier.Level(level,px);
                if(level!=(px switch{150 or 185=>2,27 or 33=>0,_=>1}))throw new InvalidOperationException("forge LOD");
            }
            return FormattableString.Invariant($"azimuth=8 poles=2 drift={drift:F4} eclipse=1 daylight=1 clear={clear} partial={partial} hidden={hidden} lodSteps=8");
        }
        finally
        {
            Turntable=turn;
            Sync(_world,view,selected.Id,yaw,pitch,zoom,guides,pan,selected.Index);
        }
    }
}
