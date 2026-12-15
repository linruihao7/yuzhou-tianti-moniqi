using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Cosmos.Core;

public partial class VistaVillage
{
    internal readonly record struct Outpost(int Civ,int Region,int Age,int Theme,int Seed,
        VistaLand.Parcel Plot,FieldState State,SiteWork Work,FreightLane Haul,bool Relief,
        ShiftWorker? Driver,bool Builders)
    {
        public Vector2 Center=>Plot.Center;
        public Vector2 LoadingBay=>Haul.Path[0];
        public Vector2 ReceivingBay=>Haul.Path[^1];
        public float? Hold {get;init;}
        public EcoPlot? Ecology {get;init;}
        public float Irrigation=>Ecology is {} land && land.State.SeasonalNeed>0?
            Math.Clamp(land.State.SeasonalDraw/(float)land.State.SeasonalNeed,0,1):1;
        public float DistanceFraction=>Hold??Haul.Progress(Trip);
        public Vector2 Vehicle=>Haul.Along(DistanceFraction);
        public bool Moving=>Work.Moving;
        public bool Return=>Work.Returning;
        public float Trip=>Work.Trip;
        public bool HasCarrier=>Moving || Return || Work.Load>0 || Driver!=null;
        public string Direction=>Hold.HasValue?"路口让行":!Moving ? Work.Closed?"等待通路":"停靠" :
            Return?"返程":State.Kind is 3 or 6?"进城服务":"送往城镇";
    }
    private readonly List<Outpost> _fields=[];
    private VistaLand.Parcel?[,]? _sites;
    private VistaLand.Survey? _survey;
    private int[] _occupants=[];
    private long _fieldTick=-1,_fieldCommand=-1;
    internal IReadOnlyList<Outpost> Fields=>_fields;
    internal Outpost? CarrierAt(Vector2 point)
    {
        for(int i=_fields.Count-1;i>=0;i--)
        {
            var item=_fields[i];
            if(!item.HasCarrier)continue;
            var d=(point-item.Vehicle)*new Vector2(CarrierFacing(item),1)/.76f;
            bool body=d.X is >=-9.5f and <=10 && d.Y is >=-7.5f and <=1.7f;
            bool bed=d.X is >=-8.5f and <=1 && d.Y<=-7 && d.Y>=(item.Work.Load>0?-13:-10);
            bool cab=d.X is >=1.5f and <=10.5f && d.Y>= (item.Age<4?-14:-11.5f) && d.Y<=-6;
            if(body||bed||cab)return item;
        }
        return null;
    }
    internal Outpost? OutpostAt(Vector2 point)
    {
        if(CarrierAt(point) is {} truck)return truck;
        for(int i=_fields.Count-1;i>=0;i--)
        {
            var item=_fields[i];
            Vector2 p=(point-item.Center)/item.Plot.Scale;
            if(item.State.Kind==0 && item.Ecology?.Stand is {} trees && trees.Contains(p))return item;
            if(item.Plot.Anchor is {} local &&
                Geometry2D.GetClosestPointToSegment(p,local,ResourceLanding(item.State.Kind)).DistanceSquaredTo(p)<65)return item;
            if(item.State.Level>0 && item.Plot.Adit is {} foot && p.DistanceSquaredTo(foot+Vector2.Up*7)<19*19)return item;
            if(Math.Abs(p.X)<66 && p.Y>=-55 && p.Y<=35)return item;
        }
        return null;
    }
    internal Outpost? FieldAt(int civ,int region,int kind)
    {
        foreach(var item in _fields)
            if(item.Region==region && item.Civ==civ && item.State.Kind==kind)return item;
        return null;
    }

    internal void UpdateFields(VistaLand.Survey terrain)
    {
        long command=_earth!.NextCommandId;
        if(_fieldTick==_lastTick && _fieldCommand==command && ReferenceEquals(_survey,terrain))
        {
            PositionShifts();
            return;
        }
        if(_fieldTick<0||!ReferenceEquals(_survey,terrain))
        {
            var occupied=_towns.OrderBy(t=>t.Buildings.Founded).ThenBy(t=>t.Region).ThenBy(t=>t.Civ)
                .Select(t=>Key(t.Civ,t.Region)).ToArray();
            occupied=IncludeHistoricMines(occupied);
            if(_sites==null || !ReferenceEquals(_survey,terrain)||!occupied.SequenceEqual(_occupants))
            {
                _sites=terrain.Allocate(occupied);
                _occupants=occupied;
                _survey=terrain;
            }
            RefreshScars();
            PlanFreight(terrain);
        }
        _fields.Clear();
        _fieldCommand=command;
        _homeShares.Clear();
        _fieldTick=_lastTick;
        foreach(var town in _towns)
        {
            if(town.Network==null)continue;
            var ecology=_earth.Ecological?PrepareResources(town,terrain):null;
            int deployed=0;
            for(int kind=0;kind<FieldNetwork.Count;kind++)
            {
                if(_sites![Key(town.Civ,town.Region),kind] is not {} plot ||
                    town.Network.At(kind,_lastTick) is not {} state ||
                    _earth.Industry(town.Civ,town.Region,kind) is not {} work)continue;
                int seed=town.Buildings.Variant(FieldNetwork.Gates[kind],32+kind);
                ShiftWorker? driver=null;
                bool building=false,staffed=false;
                foreach(var person in work.Workers)
                {
                    if(person.Sick)continue;
                    deployed++;
                    if(person.Driver)driver=person;
                    else if(person.Role=="施工员")building=true;
                    else staffed=true;
                }
                if(!staffed && state.Active)state=state with {Active=false};
                _fields.Add(new(town.Civ,town.Region,town.Age,town.Buildings.Theme,seed,
                    plot,state,work,_lanes[plot],town.Network.Emergency && kind is 3 or 4 or 6,
                    driver,building){Ecology=kind<3?ecology:null});
            }
            BalanceShares(town,deployed);
        }
        QueueAtJunctions();
        PrepareAccess();
        PositionShifts();
    }

    private void PaintOutskirts(Transform2D transform,Rect2 bounds)
    {
        // Join the road edges before filling the junctions.
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        for(int pass=0;pass<2;pass++)
        foreach(var f in _fields)
        {
            var road=f.Haul.Path;
            if(road.Length<2)continue;
            bool visible=false;
            foreach(var at in road)if(bounds.HasPoint(transform*at)){visible=true;break;}
            if(!visible)continue;
            bool old=f.Age<4;
            float width=old?5:8;
            // Hand-carts continue from the original gate to the loading bay.
            DrawLine(f.Plot.Road[0],f.LoadingBay,Dye(pass==0?0x76624cu:0xc2ab83u),pass==0?5:3.4f);
            if(pass==0)
            {
                DrawPolyline(road,Dye(old?0x806442u:0x364454u,.85f),width+2);
                continue;
            }
            DrawPolyline(road,Dye(old?0xdbc283u:0x78818au),width);
            if(!old)
            {
                var color=f.Age>=6?Tone(0x95edff,.85f):Dye(0xe5d19d);
                for(float d=4;d<f.Haul.Length;d+=17)
                    DrawLine(f.Haul.Along(d/f.Haul.Length),f.Haul.Along((d+7)/f.Haul.Length),color,1.2f);
            }
        }
    }

    private void PaintAprons(Transform2D transform,Rect2 bounds)
    {
        foreach(var f in _fields)
        {
            if(bounds.HasPoint(transform*f.LoadingBay))DrawBay(f,false);
            if(bounds.HasPoint(transform*f.ReceivingBay))DrawBay(f,true);
        }
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        foreach(var f in _fields)
            if(ReferenceEquals(f.Plot,HighlightedRoute))
                DrawPolyline(f.Haul.Path,f.Work.Closed?Tone(0xff8979,.86f):Tone(0xffd473,.84f),
                    Math.Clamp(2.5f/transform.Scale.X,.65f,2.8f));
    }

    private void PaintFacilities(Transform2D transform,Rect2 bounds)
    {
        foreach(var f in _fields)
            if(f.State.Kind==5 && f.State.Level>0)
            {
                DrawSetTransform(Vector2.Zero,0,Vector2.One);
                GridConnection(f);
            }
        foreach(var field in _fields)
        {
            if(!bounds.HasPoint(transform*field.Center))continue;
            DrawSetTransform(field.Center,0,Vector2.One*field.Plot.Scale);
            var s=field.State;
            if(s.Kind==0 && field.Ecology?.Stand is {} trees)PaintStand(field,trees);
            else if(field.Plot.Anchor!=null)ResourceLink(field,field.Plot.Anchor.Value);
            switch(s.Kind)
            {
                case 0 or 1:PaintFarmland(field);break;
                case 2:
                    MineGround(field);
                    if(field.Ecology is {State.Ore:0})
                        RetiredMine(field.Plot,field.Seed,1,field.Work.Stock);
                    else if(s.Level==0)SinkQuarry(field);
                    else
                    {
                        RuralComplex(field);
                        if(s.Working)MineExpansion(s,field.Builders);
                    }
                    break;
                case 3 or 4 or 6:PaintCivicSite(field);break;
                default:PaintTechnology(field);break;
            }
            if(s.Level>0&&!s.Active)
            {
                R(47,13,13,12,Dye(0x413438));
                R(50,15,2,8,Tone(0xffcb68));R(55,15,2,8,Tone(0xffcb68));
            }
            PaintShift(field);
        }
        foreach(var f in _fields)
        {
            if(f.Work.Closed)RoadBarricade(f);
            if(!f.HasCarrier||!bounds.HasPoint(transform*f.Vehicle))continue;
            DrawCarrier(f);
        }
    }

    private void RoadBarricade(Outpost f)
    {
        // Mark a closed approach on the public road. Its vehicle stays on the
        // exact segment recorded by the simulation, even when it carries a load.
        var stop=f.Haul.Along(.14f);
        var tangent=(f.Haul.Along(.18f)-f.Haul.Along(.10f)).Normalized();
        var cross=tangent.Orthogonal()*6;
        DrawSetTransform(stop,0,Vector2.One);
        var ink=Dye(0x56342e);
        for(int s=-1;s<=1;s+=2)DrawLine(cross*s,cross*s+Vector2.Up*5,ink,1.8f);
        var left=Vector2.Up*4-cross;
        DrawLine(left,left+cross*2,ink,4);
        for(int j=0;j<6;j++)
            DrawLine(left+cross*(j/3f),left+cross*((j+1)/3f),j%2==0?Dye(0xe04f31):Tone(0xffdf91),2.4f);
    }

    private void MineExpansion(FieldState state,bool staffed)
    {
        var beam=Dye(0x704934);var top=Dye(0xffcf66);
        float height=16+state.Progress*29;
        R(-46,9-height,3,height+13,beam);R(-33,9-height,3,height+13,beam);
        for(float i=0;i<height;i+=9)
        {
            L(-45,8-i,-31,1-i,top,1.4f);R(-47,8-i,18,1.4f,beam);
        }
        R(-48,8-height,34,3,top);
        float drop=8+(_quiet||!staffed?0:4*MathF.Sin(_time*2));
        R(-18,10-height,1,drop,beam);R(-22,10-height+drop,9,5,Dye(0xa96638));
        for(int j=0;j<5;j++)R(-44+j*6,20-j%2*3,5,6,Dye(0xd3823a));
    }

    private static int CarrierFacing(Outpost f)
    {
        var delta=f.Haul.Along(Math.Min(1,f.DistanceFraction+.025f))-f.Haul.Along(Math.Max(0,f.DistanceFraction-.025f));
        return (delta.X<0?-1:1)*(f.Return?-1:1);
    }

    private void DrawCarrier(Outpost f)
    {
        int face=CarrierFacing(f);
        DrawSetTransform(f.Vehicle,0,new Vector2(face*.76f,.76f));
        var outline=Dye(0x27333e);
        var paint=Dye(f.State.Kind switch {0=>0xa87541u,1=>0xe2ac35u,2=>0xe48729u,3=>0x637849u,
            4=>0x399aafu,5=>0x568fcbu,6=>0xfef4d9u,7=>0x985ecau,_=>0xdfdfcau});
        var style=YardArt(f);
        if(style is {} a)
        {
            var c=Pigments(a.School.Focus,a.School.Operating);
            paint=c.Roof;outline=c.Ink;
        }
        Oval(1,1,11,3,Dye(0x243747,.42f));
        R(-9,-7,18,6,outline); R(-8,-7,16,4,paint);
        if(f.Age>=4)
        {
            R(2,-11,6,7,outline); R(3,-10,4,5,Dye(0x8bd6e4));
            if(f.Driver is {} driver)
            {
                R(4,-9,2.7f,3,Dye(Skin[driver.Id%Skin.Length]));
                R(3,-10,4,1.7f,outline);
            }
            R(8,-6,2,2,f.Moving?Tone(0xffdb8a):paint);
            if(f.Moving&&_light<.5f)Oval(14,-3,9,3,Tone(0xffdf90,.21f));
        }
        else if(f.Driver is {} hauler)
        {
            R(6,-9,4,8,Dye(0x9d543d));R(6,-13,4,4,Dye(Skin[hauler.Id%Skin.Length]));
            R(5,-14,6,2,Dye(0xe7bd5a));
        }
        if(f.Relief && f.Age>=4)
        {
            R(4,-13,3,2,Tone(0xffba43));
            R(-8,-6,9,2,Dye(0xffd067));
        }
        if(f.Work.Load>0)
        {
            // Keep the cargo legible against the route colours of the cab.
            Color cargo=style!=null && f.State.Kind>=3?Dye(f.State.Kind switch
            {
                3=>0x819364u,4=>0xc38f54u,5=>0xe3c15bu,6=>0xfff6e4u,7=>0x65bcd4u,_=>0xa4bed7u
            }):paint;
            CarrierCargo(f,cargo,outline);
        }
        else
        {
            R(-8,-8,10,2,outline);R(-7,-8,8,1,paint.Lightened(.46f));
            R(-8,-10,1.5f,3,outline);R(0,-10,1.5f,3,outline);
        }
        if(style is {} fleet)FreightDress(f,fleet);
        if(f.Work.Closed)
        {
            R(-10,-3,2,2,Tone(0xffbd4b));
            R(7,-3,2,2,Tone(0xffbd4b));
        }
        if(style!=null)return;
        for(int k=-1;k<=1;k+=2)
        {
            if(f.Age>=6){R(k*5-2,-1,5,2,Tone(0x64ebff));continue;}
            DrawCircle(new(k*5,-1),2.6f,outline);DrawCircle(new(k*5,-1),1.3f,Dye(0xdbcda7));
        }
    }
}
