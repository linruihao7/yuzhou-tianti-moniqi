using Cosmos.Core;
using Godot;
using System;

public partial class VistaSpace
{
    // There is only one root for the station across the sky, survey and dock cameras.
    private StationKit? _stationKit;
    private bool _stationPosed;
    private int _kitStyle=-1;
    private long _kitSeed;
    internal int StationHit;
    internal int StationFocus=int.MinValue;
    internal int StationStyle, StationDemo;
    internal StationKit? DockModel=>_stationKit;
    internal static int BuildStyle(World w,OrbitalStation station)=>station.Style;
    private void DiscardHardware(SatelliteNode node)
    {
        if(node.Type!=OrbitalModels.SurveyKind.Outpost){_vehicles.RemoveSurvey(node.Model);return;}
        if(_stationKit!=null){_stationKit.Root.Visible=false;_stationKit.Root.QueueFree();_stationKit=null;}
    }
    private StationKit PrepareStation(World w,bool tracking)
    {
        var s=w.Outpost!;
        bool demo=tracking && StationDemo>0;
        int style=demo?StationStyle:BuildStyle(w,s);
        long seed=StationKit.Seed(w.Seed,s.Owner,s.Id.Serial,s.ProposedAt/World.YearSeconds);
        if(_stationKit!=null && (_kitStyle!=style || _kitSeed!=seed))
        {
            _stationKit.Root.Visible=false;
            _stationKit.Root.QueueFree();
            _stationKit=null;
        }
        if(_stationKit==null)
        {
            _kitStyle=style;_kitSeed=seed;
            _stationKit=new StationKit(_registry!,style,seed);
            if(_satellites.TryGetValue(SkyContact.Dock,out var node))node.Model=_stationKit.Root;
        }
        return _stationKit;
    }
    private const float ModelUnit=.025f;
    private static Transform3D StationTransform(in SkyContact c,Vector3 centre,float unit)=>
        new(Orientation(c).Scaled(Vector3.One*(unit*ModelUnit)),centre);
    private void PoseStation(StationKit kit,World w,bool tracking)
    {
        if(tracking && StationDemo>0)kit.Preview(StationDemo,w.Seconds);
        else
        {
            var sun=kit.Root.GlobalBasis.Orthonormalized().Transposed()*SurveyLight;
            kit.Pose(w.Outpost!,w.Seconds,Mathf.Atan2(sun.Z,sun.Y));
        }
        _stationPosed=true;
    }
    private float StationDistance(StationKit kit,float unit,float zoom,out Vector3 offset)
    {
        bool close=StationDemo==0 && StationFocus!=int.MinValue && kit.Has(StationFocus);
        offset=close?kit.Anchor(StationFocus):Vector3.Zero;
        float span=close?(StationFocus is >=1000?5.1f:StationFocus<0?2.65f:5.7f):Math.Max(kit.Span,7.35f);
        return unit*ModelUnit*span*1.56f/zoom;
    }
    internal Vector2 StationPixel(int id)
    {
        if(_stationKit==null||!_stationKit.Has(id))return new(-999,-999);
        var local=_cameraFrame.Transposed()*(_stationKit.Anchor(id)-_cameraOrigin);
        return local.Z>=0?new(-999,-999):ToScreen(local);
    }
}
