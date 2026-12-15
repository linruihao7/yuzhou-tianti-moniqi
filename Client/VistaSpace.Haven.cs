using Godot;
using Cosmos.Core;
using System;

public partial class VistaSpace
{
    private HavenKit.Rig? _haven;
    internal int HavenIndex {get;private set;}
    internal Vector2? HavenShipPixel {get;private set;}
    private void ClearHaven()
    {
        if(_haven!=null)_haven.Root.Visible=false;
        HavenShipPixel=null;HavenIndex=0;
    }
    private void PositionHaven(World w)
    {
        if(!_inSystem||w.Haven is not {} h||_registry==null)return;
        var home=_positions[h.Source.Planet];
        float radius=Sizes[h.Source.Planet];
        // Keep the contact's accepted orbit. Remove its low-tier stand-in
        // from visibility and the grid that serves legacy traffic picking.
        var hub=Transform3D.Identity;
        foreach(var contact in _visibleCraft)
        {
            if(contact.Key!=SkyContact.Dock)continue;
            hub=new Transform3D(Orientation(contact).Scaled(Vector3.One*(radius*.0127f)),home+contact.Offset*radius);
            break;
        }
        if(hub==Transform3D.Identity)return;
        if(_satellites.TryGetValue(SkyContact.Dock,out var dock)&&dock.Shown)
        {
            dock.Shown=false;dock.Model.Visible=false;
            foreach(var cell in _hitCells.Values)cell.Remove(SkyContact.Dock);
        }
        Transform3D Site(int id)
        {
            int i=h.Sites[id].Body;
            return new Transform3D(_localFrames[i].Orthonormalized().Scaled(Vector3.One*(Sizes[i]/58)),_positions[i]);
        }
        _haven??=new HavenKit.Rig(_registry);
        _haven.Root.Visible=true;
        _haven.Locate(w,hub,home,radius,Site(2),Site(3),chart:true);
        _haven.Render(_cameraOrigin,_focal,SurveyLight);
        for(int i=0;i<h.Traffic.Count;i++)
        {
            var t=h.Traffic[i];
            if(!t.Loaded)continue;
            var tag=new HavenKit.Tag(HavenKit.Part.Ship,t.Id-1);
            var local=_cameraFrame.Transposed()*(_haven.Bodies[tag].Centre-_cameraOrigin);
            if(local.Z>=0||IceBlock(local.Normalized())<=local.Length())continue;
            var pixel=ToScreen(local);
            if(pixel.X<0||pixel.Y<0||pixel.X>=Size.X||pixel.Y>=Size.Y)continue;
            // This cue is optional. A nearer ship or station must occlude it.
            var d=_haven.Pick(_cameraOrigin,_cameraFrame*local.Normalized(),out var first);
            if(d<float.PositiveInfinity&&first==tag)
            {
                HavenShipPixel=pixel;break;
            }
        }
    }
    internal HavenKit.Part PickHaven(Vector2 pixel)
    {
        HavenIndex=0;
        if(!_inSystem||_haven==null||!_haven.Root.IsVisibleInTree())return HavenKit.Part.None;
        var ray=Ray(pixel);
        var direction=_cameraFrame*ray;
        float distance=_haven.Pick(_cameraOrigin,direction,out var tag);
        if(distance>=IceBlock(ray))return HavenKit.Part.None;
        if(_forge!=null&&_forge.Root.IsVisibleInTree()&&_forge.Pick(_cameraOrigin,direction,out _)<distance)
            return HavenKit.Part.None;
        HavenIndex=tag.Index;
        return tag.Id;
    }
}
