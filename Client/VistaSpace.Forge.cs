using Cosmos.Core;
using Godot;
using System;

public partial class VistaSpace
{
    private ForgeKit.Rig? _forge;
    internal int ForgeIndex {get;private set;}
    internal Vector2? ForgeShipPixel {get;private set;}
    private void ClearForge()
    {
        if(_forge!=null)_forge.Root.Visible=false;
        ForgeShipPixel=null;
        ForgeIndex=0;
    }
    private void PositionForge(World w)
    {
        if(!_inSystem||w.Forge is not {} f||_registry==null)return;
        var home=_positions[f.Source.Planet];
        float radius=Sizes[f.Source.Planet];
        float angle=Mathf.Tau*((w.Seconds-f.Start)%(4*World.DaySeconds))/(4f*World.DaySeconds);
        var orbit=new Basis(Vector3.Right,.41f)*new Basis(Vector3.Up,angle-.47f);
        var dock=home+orbit.Z*(radius*1.77f);
        float unit=f.Busy?.0082f:.0182f;
        var plant=new Transform3D(orbit.Scaled(Vector3.One*unit),dock);
        var mine=f.Silver?_positions[4]:IcePosition(IceMission.Asteroid,w.Seconds);
        var body=new Transform3D(Basis.Identity.Scaled(Vector3.One*(f.Silver?Sizes[4]/58:.0121f)),mine);
        _forge??=new ForgeKit.Rig(_registry);
        _forge.Root.Visible=true;
        _forge.Locate(f,w.Seconds,body,plant,home,radius,true);
        _forge.Render(_cameraOrigin,_focal,SurveyLight);
        // This is only the optional navigation chip. The chart mesh and
        // collision test continue to exist when every label is disabled.
        for(int i=0;i<f.Ships.Count;i++)
        {
            var ship=f.Ships[i];
            if(!ship.Active)continue;
            var tag=new ForgeKit.Tag(f.Busy?ForgeKit.Part.Ship:ForgeKit.Part.Ferry,i);
            var local=_cameraFrame.Transposed()*(_forge.Bodies[tag.Slot].Centre-_cameraOrigin);
            if(local.Z>=0||IceBlock(local.Normalized())<=local.Length())continue;
            var p=ToScreen(local);
            if(p.X<0||p.Y<0||p.X>=Size.X||p.Y>=Size.Y)continue;
            ForgeShipPixel=p;
            break;
        }
    }
    internal ForgeKit.Part PickForge(Vector2 pixel)
    {
        ForgeIndex=0;
        if(!_inSystem||_forge==null||!_forge.Root.IsVisibleInTree())return ForgeKit.Part.None;
        var ray=Ray(pixel);
        float d=_forge.Pick(_cameraOrigin,_cameraFrame*ray,out var item);
        if(d>=IceBlock(ray))return ForgeKit.Part.None;
        ForgeIndex=item.Index;
        return item.Id;
    }
}
