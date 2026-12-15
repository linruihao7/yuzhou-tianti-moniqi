using System;
using System.Collections.Generic;
using Godot;

public partial class VistaVillage
{
    // A building's door, or a person's shoes, give its position on the ground.
    // A new storey changes what it covers but never moves it to a different row.
    private enum StreetPart { RearWall, Building, Dome, Antenna, Foundation, Street, Light, Front, Walker, Caravan }
    private readonly record struct StreetItem(Town Town,StreetPart Part,Vector2 At,float Depth,
        int Order,float Size,int Lot,Resident? Person);
    private readonly List<StreetItem> _layers=[];
    private void QueuePart(Town t,StreetPart part,Vector2 at,float size=1,int lot=-100)
        => _layers.Add(new(t,part,at,t.Point(at).Y,_layers.Count,size,lot,null));

    private void DrawDistricts(Transform2D transform,Rect2 bounds)
    {
        if(_earth!.Frontier)QueueCaravans(transform,bounds);
        foreach(var p in _roster.Values)
        {
            var foot=p.Pos+p.Offset;
            if(AtHome(p) && bounds.HasPoint(transform*foot))
                _layers.Add(new(p.Home,StreetPart.Walker,foot,foot.Y,_layers.Count,1,-100,p));
        }
        _layers.Sort(static (a,b)=>a.Depth==b.Depth?a.Order.CompareTo(b.Order):a.Depth.CompareTo(b.Depth));
        Color daylight=_sun;
        Color lamplight=_sun.Lerp(new Color(1,.92f,.81f),.38f*(1-_light));
        _surfaces.Clear();
        foreach(var layer in _layers)
        {
            var t=layer.Town;
            _surfaceLayer=layer;
            _capture=layer.Part is not (StreetPart.Walker or StreetPart.Caravan);
            _surfaceOrigin=t.Center;
            _surfaceSize=t.Stretch;
            switch(layer.Part)
            {
                case StreetPart.RearWall: AncientWalls(t,t.Age,false);break;
                case StreetPart.Building: Lot(t,layer.Lot,layer.At,layer.Size);break;
                case StreetPart.Dome: Observatory(t,Dye(t.Civ==0?0xff7840u:0x59d1dbu));break;
                case StreetPart.Antenna: Relay(t);break;
                case StreetPart.Foundation: Construction(t,layer.At,layer.Size);break;
                case StreetPart.Street: Streetscape(t);break;
                case StreetPart.Light: Lantern(t,layer.At);break;
                case StreetPart.Caravan: DrawCaravanPiece(_column[layer.Lot]); break;
                case StreetPart.Front:
                    if(t.Age<4) AncientWalls(t,t.Age,true);
                    else CityRoads(t,t.Age,true);
                    break;
                case StreetPart.Walker:
                    _sun=lamplight;
                    DrawResident(layer.Person!);
                    _sun=daylight;
                    break;
            }
        }
        _capture=false;
    }

    // Reuse the opaque faces already submitted to the canvas. In particular,
    // spaces between towers, open gates and the sky beside sloped roofs are
    // clickable. Bounds only reject distant points; polygons decide the rest.
    private readonly record struct Surface(Rect2 Bounds,Vector2[]? Polygon,Vector2 Origin,
        Vector2 Scale,Town Town,int Lot,float Depth);
    private readonly List<Surface> _surfaces=[];
    private StreetItem _surfaceLayer;
    private bool _capture;
    private Vector2 _surfaceOrigin,_surfaceSize;
    private void Face(Rect2 rect,Vector2[]? polygon=null)
    {
        if(_surfaceSize==Vector2.Zero)return;
        var world=new Rect2(_surfaceOrigin+rect.Position*_surfaceSize,rect.Size*_surfaceSize).Abs();
        _surfaces.Add(new(world,polygon,_surfaceOrigin,_surfaceSize,
            _surfaceLayer.Town,_surfaceLayer.Lot,_surfaceLayer.Depth));
    }

    private Surface? SurfaceAt(Vector2 world)
    {
        var faces=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_surfaces);
        for(int i=faces.Length-1;i>=0;i--)
        {
            ref readonly var s=ref faces[i];
            if(!s.Bounds.HasPoint(world))continue;
            if(s.Polygon==null || Geometry2D.IsPointInPolygon((world-s.Origin)/s.Scale,s.Polygon))return s;
        }
        return null;
    }

    private bool Obscured(Resident p,Vector2 point)
        => SurfaceAt(point) is {} front && front.Depth>p.Pos.Y+p.Offset.Y;
}
