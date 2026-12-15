using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private async Task SurfaceChecks(string folder)
    {
        Directory.CreateDirectory(folder);
        async Task View(string name,Vector2 center,float zoom,float clock=3.5f,bool hud=false)
        {
            _scaleLand=_targetLand=zoom;
            _look=_where=ClampLook(center);
            _simTime=clock;
            _hideHud=!hud;
            _bulletinLife=0;
            RefreshScene();
            for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await Capture(Path.Combine(folder,name+".png"));
            GD.Print($"SURFACE {name} y={_world.Year} d={_world.Day} center={center} z={zoom} t={clock}");
        }
        Flow(8);RefreshScene();
        for(int i=0;i<4;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Click(Spot("tribe"));Flow(44);
        _world.Paused=true;_hideHud=true;_lens=Lens.None;_bulletinLife=_fading=0;
        var home=_world.Settlements.First(s=>s.Population>0);
        int civ=home.CivId,region=home.RegionId;
        void Day(double d)
        {
            _world.Step(_world.SocialEpoch+36*World.YearSeconds+(long)(d*World.DaySeconds)-_world.Seconds);
            RefreshScene();
        }
        Day(196);
        foreach(var f in _towns.Fields) GD.Print($"HAUL {f.State.Kind} {f.Center} {f.LoadingBay} -> {f.ReceivingBay} length={f.Haul.Length}");
        await View("农庄停靠",new(672,726),10);
        await View("矿场车厢",new(980,504),10);
        var mine=_towns.FieldAt(civ,region,2)!.Value;
        var hit=mine.Vehicle+new Vector2(2,-3.3f);
        var driver=mine.Driver!;
        var cab=_towns.Worker(driver.Id)!.Value;
        Check(_towns.CarrierAt(hit)?.State.Kind==2 && ShiftAt(hit)==null,"unobstructed truck bed");
        Check(ShiftAt(cab.Position)?.Worker.Id==driver.Id,"driver in cab");
        _hideHud=false;
        Click(MapPoint(hit));Flow(42);
        Check(_ride && _fieldKind==2 && _watchWorker<0,"mine truck bed follows vehicle");
        GD.Print($"PICK_OK bed={hit} riding={_ride} kind={_fieldKind} cab={driver.Id}");
        await View("点击车厢",_look,_scaleLand,3.5f,true);
        ClearFieldTracking();_lens=Lens.None;
        await View("医疗中心路口",new(667,630),9);
        var audit=_towns.StreetAudit();
        var edges=_towns.StreetTerrainAudit();
        GD.Print($"APPROACH count={edges.Links} water={edges.Wet} slope={edges.Slope}");
        Check(edges.Wet==0 && edges.Slope==0,"dry approaches");
        GD.Print($"STREET links={audit.Links} trees={audit.Trees} conflicts={audit.Conflicts} hidden={audit.Hidden} picked_hidden={audit.PickedHidden}");
        Check(audit.Links==_towns.Fields.Count && audit.Conflicts==0 && audit.PickedHidden==0,"city streets and resident selection");
        await View("海岛鱼群",new(441.0131f,575.6589f),10,18.3f);
        Day(210);
        await View("农庄出发6",new(672,726),10,4.1f);
        foreach(double day in new[]{236,240,241.8})
        {
            Day(day);
            await View($"汇车{day}",new(668,545),9,5.76f);
        }
        await View("西口卸货",new(652,523),5.65f,5.76f);
        int count=0;
        foreach(var k in new[]{0,4,5,7,8})
        {
            var f=_towns.FieldAt(civ,region,k)!.Value;
            var mark=f.Vehicle+new Vector2(-1,-3.3f);
            GD.Print($"MERGE kind={k} position={f.Vehicle} load={f.Work.Load} picked={_towns.CarrierAt(mark)?.State.Kind}");
            Check(f.Work.Load>0 && _towns.CarrierAt(mark)?.State.Kind==k && ShiftAt(mark)==null,"distinct cargo vehicle "+k);
            count++;
        }
        var wood=_towns.FieldAt(civ,region,0)!.Value;
        var target=wood.Vehicle+new Vector2(-1,-3.3f);
        await View("汇车点击前",new(668,545),9,5.76f,true);
        Click(MapPoint(target));Flow(42);
        Check(_ride && _fieldKind==0 && _watchWorker<0,"forest delivery truck");
        await View("汇车点击后",_look,_scaleLand,5.76f,true);
        GD.Print($"MERGE_OK carriers={count} clicked={_fieldKind}");
        int close=0;
        for(int n=0;n<=365;n++)
        {
            Day(242+n/3d);
            for(int i=0;i<_towns.Fields.Count;i++)
            {
                var a=_towns.Fields[i];
                if(!a.HasCarrier)continue;
                for(int j=0;j<i;j++)
                {
                    var b=_towns.Fields[j];
                    var gap=(a.Vehicle-b.Vehicle).Abs();
                    if(!b.HasCarrier||gap.X>=16||gap.Y>=11.5f)continue;
                    if(close++<10)GD.Print($"CONTACT n={n} a={a.State.Kind} {a.Vehicle} b={b.State.Kind} {b.Vehicle}");
                }
            }
        }
        _towns.CheckRoadLayout(_land.Terrain!);
        Check(close==0,"no fleet overlap during departure and return");
        GD.Print($"SURFACE_OK near={close}");
    }
}

public partial class VistaVillage
{
    internal void CheckRoadLayout(VistaLand.Survey map)
    {
        int lanes=0,wet=0,inside=0,joins=0,bays=0,cross=0;
        var scene=new VistaVillage();
        scene._survey=map;
        for(int r=0;r<12;r++)
        {
            scene._sites=map.Allocate([r]);
            foreach(float scale in new[]{.69f,.82f,1.02f})
            {
                var location=new Town(new Settlement(0,r,400,0,0),VistaLand.Site(r),scale){Age=7};
                scene._towns.Clear();
                scene._towns.Add(location);
                scene.PlanFreight(map);
                for(int k=0;k<9;k++)
                {
                    var p=scene._sites[r,k]!;
                    var lane=scene._lanes[p];
                    lanes++;
                    var join=scene.FitToLand(location,ApproachEnd(location,p.Road,lane.Path[^1]));
                    if((scene.RoadFlags(join,5)&3)!=0)
                    {
                        joins++;
                        GD.Print($"JOIN r={r} k={k} scale={scale} flags={scene.RoadFlags(join,5)} points={string.Join(" ",join)}");
                    }
                    if(scene.RoadFlags(lane.Path,5)!=0){wet++;GD.Print($"VERGE r={r} k={k} scale={scale}");}
                    if(Enumerable.Range(0,101).Any(n=>TownClearance(lane.Along(n/100f),location)<-.05f || InYard(lane.Along(n/100f),p)))
                    {
                        inside++;
                        GD.Print($"TOUCH r={r} k={k} scale={scale} lane={lane.Path[0]} -> {lane.Path[^1]}");
                    }
                    for(int j=0;j<k;j++)
                    {
                        var other=scene._lanes[scene._sites[r,j]!];
                        if(Together(lane.Path[^1],other.Path[^1])||Together(lane.Path[0],other.Path[0]))bays++;
                        if(Enumerable.Range(0,101).Any(n=>Together(lane.Position(n/100f),other.Position(n/100f),16,11.5f)))
                        {
                            cross++;
                            GD.Print($"CROSS r={r} k={k} j={j} scale={scale} lane={lane.Path[0]} -> {lane.Path[^1]} other={other.Path[0]} -> {other.Path[^1]}");
                        }
                    }
                }
            }
        }
        scene.Free();
        GD.Print($"ROAD_LAYOUT lanes={lanes} joins={joins} wet={wet} touch={inside} bay_conflicts={bays} same_phase={cross}");
        if(lanes!=324 || wet+inside+bays+joins+cross!=0)throw new InvalidOperationException("road layout regression");
    }
}
