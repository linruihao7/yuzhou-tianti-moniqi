using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

public partial class VistaVillage
{
    // These are projections, never extra members of a town's annual census.
    // Negative picks are expeditions, positive picks are town records.
    public long FrontierFocus { get;set; }
    private readonly FrontierPlace?[] _oldPlaces=new FrontierPlace?[12];
    private readonly List<int>?[] _reservedPlaces=new List<int>?[12];
    private void ReserveFor(int region,int civ)
    {
        var offices=_reservedPlaces[region]??=new();
        int rank=offices.BinarySearch(civ);
        if(rank<0)offices.Insert(~rank,civ);
    }
    private int PlotCount(int region)=>_reservedPlaces[region]?.Count??0;
    private Vector2 PlotOffset(int region,int civ)
    {
        if(_reservedPlaces[region] is not { Count:>=2 } offices)return Vector2.Zero;
        int rank=offices.IndexOf(civ);
        if(offices.Count==2)return new(rank==0?-87:87,0);
        int columns=(int)Math.Ceiling(Math.Sqrt(offices.Count));
        int rows=(offices.Count+columns-1)/columns;
        int line=rank/columns,across=Math.Min(columns,offices.Count-line*columns);
        return new((rank%columns-(across-1)*.5f)*342/columns,(line-(rows-1)*.5f)*210/rows);
    }
    private float PlotScale(int region)=>PlotCount(region)<=2?1:1.65f/MathF.Ceiling(MathF.Sqrt(PlotCount(region)));
    private readonly Dictionary<int,FrontierPlace> _registerById=[];
    private readonly record struct CaravanPiece(FrontierTrip Trip,Vector2 Foot,int Index,float Sign,float Stride);
    private readonly List<CaravanPiece> _column=[];
    private IReadOnlyList<FrontierTrip> _journeys=Array.Empty<FrontierTrip>();
    private long _scouted, _scoutDay=-1;
    private int _scoutDestination=-1;
    private void CacheAddresses(World world)
    {
        _registerById.Clear();
        Array.Clear(_reservedPlaces);
        Array.Clear(_oldPlaces);
        _scoutDay=-1;
        if(!world.Frontier)return;
        foreach(var p in world.Places)
        {
            if(p.PlanetId!=_planet)continue;
            _registerById[p.Id]=p;
            if(p.Active)ReserveFor(p.RegionId,p.CivId);
            else if(_oldPlaces[p.RegionId] is not {} old || old.Id<p.Id)_oldPlaces[p.RegionId]=p;
        }
        // Reserve the two half plots together upon departure. The builders
        // will not have to move the tents when the second group arrives.
        foreach(var party in world.Expeditions)
            if(party.PlanetId==_planet && party.Stage!=TrailStage.Return)
                ReserveFor(party.Target,party.CivId);
    }

    private bool SharedCamp(FrontierTrip t)=>PlotCount(t.Target)>1;
    private Vector2 CampSite(FrontierTrip t)=>VistaLand.Site(t.Target)+
        PlotOffset(t.Target,t.CivId);
    private float CampScale(FrontierTrip t)=>SharedCamp(t)?.64f*PlotScale(t.Target):1;
    private Vector2 Gate(FrontierTrip t)=>Home(t.CivId,t.Origin)?.Center??VistaLand.Site(t.Origin);
    private static bool Encamped(FrontierTrip t)=>t.Stage is not (TrailStage.Travel or TrailStage.Return);

    // The first and last few metres may be on a shared parcel. Walk along
    // the short branch lane there; elsewhere use exactly the bridge spline.
    private Vector2 March(FrontierTrip t,float progress)
    {
        float q=Math.Clamp(t.Stage==TrailStage.Return?1-progress:progress,0,1);
        var start=Gate(t); var end=CampSite(t);
        var a=VistaLand.Site(t.Origin);var b=VistaLand.Site(t.Target);
        float first=start.DistanceTo(a),last=end.DistanceTo(b),d=VistaLand.RouteLength(t.Origin,t.Target);
        float remaining=(d+first+last)*q;
        if(remaining<first)return start.Lerp(a,remaining/first);
        if(remaining>first+d && last>0)return b.Lerp(end,Math.Min(1,(remaining-first-d)/last));
        return VistaLand.Route(t.Origin,t.Target,(remaining-first)/Math.Max(1,d));
    }

    private void UpdatePioneers(World world)
    {
        _column.Clear();
        _journeys=world.Frontier?world.Expeditions:Array.Empty<FrontierTrip>();
        foreach(var t in _journeys)
        {
            if(t.PlanetId!=_planet || Encamped(t))continue;
            float length=VistaLand.RouteLength(t.Origin,t.Target)
                +Gate(t).DistanceTo(VistaLand.Site(t.Origin))+CampSite(t).DistanceTo(VistaLand.Site(t.Target));
            // Each figure stands for a share of the party. Draw one load
            // tender and a retinue, with the supply cart as the follow point.
            int people=Math.Clamp((t.People+19)/20,1,5);
            for(int i=0;i<=people;i++)
            {
                float gap=i==0?0:i%2==1?14+7*(i-1):-14-7*(i-2);
                float p=(float)t.Progress+gap/Math.Max(1,length);
                // Followers join at their own gate instead of piling up at
                // either end when the cart enters or leaves the town.
                if(i!=0 && (p<0 || p>1))continue;
                var center=March(t,p);
                var axis=(March(t,p+.003f)-March(t,p-.003f)).Normalized();
                float side=i==0?0:i%2==0?-2.45f:2.45f;
                var foot=center+axis.Orthogonal()*side;
                float step=p*length*.41f+i*2.17f;
                _column.Add(new(t,foot,i,axis.X<0?-1:1,step));
            }
        }
    }

    public Vector2? FrontierPoint(long id)
    {
        if(_earth?.Frontier!=true || id==0)return null;
        if(id<0)
        {
            foreach(var t in _journeys)
                if(t.PlanetId==_planet && -t.Id==id)
                    return Encamped(t)?CampSite(t):March(t,(float)t.Progress)+Vector2.Up*8;
            return null;
        }
        if(!_registerById.TryGetValue((int)id,out var p))return null;
        return p.Active?Home(p.CivId,p.RegionId)?.Center:VistaLand.Site(p.RegionId);
    }

    public long FrontierHit(Vector2 worldPoint,float tolerance)
    {
        if(_earth?.Frontier!=true)return 0;
        float gap=Math.Clamp(tolerance,1,12);
        var cover=SurfaceAt(worldPoint);
        foreach(var unit in _column)
        {
            var delta=worldPoint-unit.Foot;
            if(Math.Abs(delta.X)>(unit.Index==0?13:5)+gap || delta.Y>3+gap || delta.Y< -21-gap)continue;
            if(cover is {} wall && wall.Depth>unit.Foot.Y)continue;
            return -unit.Trip.Id;
        }
        foreach(var t in _journeys)
        {
            if(t.PlanetId!=_planet || !Encamped(t))continue;
            var d=(worldPoint-CampSite(t))/CampScale(t);
            if(OnEncampment(t.Stage,d,gap))return -t.Id;
        }
        for(int i=0;i<_oldPlaces.Length;i++)
        {
            if(_oldPlaces[i] is not {} old || PlotCount(i)>0)continue;
            var p=worldPoint-VistaLand.Site(i);
            if(Math.Abs(p.X)<=30+gap && p.Y>=-32-gap && p.Y<=17+gap)return old.Id;
            for(int k=0;k<7;k++)
            {
                var d=p-Dwellings[k];
                if(Math.Abs(d.X)<17+gap && d.Y>=-20-gap && d.Y<=5+gap)return old.Id;
            }
        }
        return 0;
    }

    private void QueueCaravans(Transform2D transform,Rect2 bounds)
    {
        for(int i=0;i<_column.Count;i++)
        {
            var item=_column[i];
            if(!bounds.HasPoint(transform*item.Foot))continue;
            if(_towns.Count==0){DrawCaravanPiece(item);continue;}
            // Use the existing depth queue so façades and pedestrian feet
            // can hide a wagon, just as they do an ordinary resident.
            _layers.Add(new(_towns[0],StreetPart.Caravan,item.Foot,item.Foot.Y,_layers.Count,1,i,null));
        }
    }

    private void PaintFrontierSites(Transform2D transform,Rect2 bounds)
    {
        for(int i=0;i<_oldPlaces.Length;i++)
        {
            if(_oldPlaces[i] is not {} old)continue;
            var center=VistaLand.Site(i);
            if(!bounds.HasPoint(transform*center))continue;
            if(PlotCount(i)>0)continue;
            DrawSetTransform(center,0,Vector2.One);
            Ruins();
            FrontierRuin(old);
        }
        foreach(var party in _journeys)
        {
            if(party.PlanetId!=_planet || !Encamped(party))continue;
            var at=CampSite(party);
            if(!bounds.HasPoint(transform*at))continue;
            DrawSetTransform(at,0,Vector2.One*CampScale(party));
            Encampment(party,_oldPlaces[party.Target]!=null);
        }
        if(FrontierFocus>0 && _registerById.TryGetValue((int)FrontierFocus,out var town) && town.Active)
            ScoutTrail(town,transform,bounds);
    }

    private void ScoutTrail(FrontierPlace town,Transform2D transform,Rect2 bounds)
    {
        var world=_earth!;
        long day=world.Seconds/World.DaySeconds;
        if(_scouted!=FrontierFocus || day!=_scoutDay)
        {
            _scouted=FrontierFocus;
            _scoutDay=day;
            _scoutDestination=-1;
            int best=int.MinValue;
            foreach(var s in world.Survey(town.CivId,town.RegionId))
            {
                if(!s.Available || s.RegionId==town.RegionId || s.Score<best ||
                    s.Score==best && s.RegionId>=_scoutDestination)continue;
                _scoutDestination=s.RegionId;
                best=s.Score;
            }
        }
        if(_scoutDestination<0)return;
        int a=town.RegionId,b=_scoutDestination;
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        int count=Math.Max(10,(int)(VistaLand.RouteLength(a,b)/14));
        float scale=Math.Clamp(1.4f/transform.Scale.X,.75f,1.9f);
        for(int i=1;i<count;i++)
        {
            float t=i/(float)count;
            var pos=VistaLand.Route(a,b,t);
            if(!bounds.HasPoint(transform*pos) || _survey?.At(pos)!=0)continue;
            var along=(VistaLand.Route(a,b,t+.001f)-pos).Normalized();
            var edge=along.Orthogonal();
            var foot=pos+edge*(i%2==0?1.5f:-1.5f);
            DrawLine(foot-along*2.3f*scale,foot+along*2.3f*scale,Dye(0x48332a,.88f),3*scale);
            DrawLine(foot-along*scale,foot+along*2.1f*scale,Tone(0xffe599),1.6f*scale);
        }
        var target=VistaLand.Site(b);
        if(!bounds.HasPoint(transform*target))return;
        DrawSetTransform(target,0,Vector2.One*scale);
        SurveyStake(0,0,Tone(0xffcf69));
    }

    private void PaintPioneerFocus(Transform2D transform,Rect2 bounds)
    {
        if(FrontierPoint(FrontierFocus) is not {} pos || !bounds.HasPoint(transform*pos))return;
        DrawSetTransform(pos,0,Vector2.One);
        bool caravan=FrontierFocus<0;
        if(caravan)
            foreach(var t in _journeys)
                if(-t.Id==FrontierFocus && Encamped(t))return;
        float scale=Math.Clamp(1.6f/transform.Scale.X,.5f,1.75f);
        float radius=(caravan?18:30)+4*scale;
        for(int side=0;side<4;side++)
        {
            float a=side*Mathf.Pi*.5f+.4f;
            DrawArc(Vector2.Zero,radius,a,a+.77f,14,Tone(0x10242d,.8f),3.1f*scale);
            DrawArc(Vector2.Zero,radius,a,a+.77f,14,Tone(caravan?0xffd181u:0x8aead8u),1.5f*scale);
        }
    }
}
