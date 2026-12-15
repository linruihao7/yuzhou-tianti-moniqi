using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private void DrawBrush(float w,float h)
    {
        var power=SelectedPower();
        var cells=_world.AffectedRegions(Planet,Area,World.IsLocal(_power)?1:_pathRange);
        foreach(int i in cells)
        {
            var point=MapPoint(VistaLand.Site(i));
            if(i!=Area)_hud.DrawLine(MapPoint(VistaLand.Site(Area)),point,VSea,2,true);
            _hud.DrawCircle(point,43,new Color("3fb6ab41"));
            _hud.DrawArc(point,43,0,Mathf.Tau,64,i==Area?VGold:VSea,2,true);
            Plate(new(point.X-67,point.Y-89,134,34),VGlass,VBorder);
            Caption(Place(i),point.X,point.Y-72,16,VPale,126,true);
        }
        float x=w/2-471;
        Plate(new(x,22,942,72),VGlass,VBorder);
        Caption(ActionTitle(_power),x+26,58,20,VGold,175);
        Caption(World.IsLocal(_power)?"点城镇选址，确认后交由居民处理":"点地图选区，拖得越远或滚轮向上可扩至 3 区",
            x+216,58,16,VPale,528);
        Chip("path:back","调整工具",new(x+770,37,145,42),VActive);
        float y=h-173;
        Plate(new(x,y,942,152),VGlass,VBorder);
        Caption("作用地区    "+string.Join("、",cells.Select(i=>Place(i))),x+25,y+29,18,VPaper,649);
        Caption(InfluenceInfo.Detail(_power),x+25,y+64,16,VPale,667);
        var r=_world.Resources(Planet,Area);
        int people=_world.Settlements.Where(t=>t.PlanetId==Planet && cells.Contains(t.RegionId)).Sum(t=>t.Population);
        Caption(power==null?BlockedPower():$"中心水系 {r.Water}/{r.WaterMax}   ·   区内 {people:N0} 人   ·   "+World.InfluenceText(power),
            x+25,y+109,15,power==null?VGold:VSea,674);
        if(power!=null)Chip("path:accept","确认 · "+Place(Area),new(x+728,y+23,186,46),VLight);
        Chip("path:close","取消   Esc",new(x+728,y+84,186,44),VMuted);
    }

    private void DrawLocalWeather(float w,float h)
    {
        if(!_world.HasPaths || _world.Geological || VisitingStar)return;
        foreach(var e in _world.LandscapeChanges)
        {
            if(e.Until<=_world.Seconds || e.Patch/12!=Planet-1 || !World.IsWeather(e.Kind))continue;
            int cell=e.Patch%12;
            var center=MapPoint(VistaLand.Site(cell));
            float spread=Math.Min(340,140*_scaleLand);
            if(center.X< -spread || center.Y< -spread || center.X>w+spread || center.Y>h+spread)continue;
            bool wet=e.Kind is Influence.Storm or Influence.Rain or Influence.Frost;
            var c=wet?new Color("b3ddff85"):new Color("ffbf5984");
            float time=ReduceFlash?0:_simTime;
            for(int i=0;i<58;i++)
            {
                float u=(i*.618034f)%1-.5f;
                float v=(i*.41151f+time*(wet?1.16f:.34f))%1-.5f;
                if(u*u+v*v>.25f)continue;
                var pt=center+new Vector2(u*spread*2,v*spread*1.45f);
                if(e.Kind is Influence.Frost or Influence.Dry or Influence.Warm)_hud.DrawCircle(pt,1.7f,c);
                else _hud.DrawLine(pt,pt+new Vector2(-3,11),c,1.4f,true);
            }
            if(_lens==Lens.None)
                Caption(InfluenceInfo.Label(e.Kind)+$"  {(e.Until-_world.Seconds+World.DaySeconds-1)/World.DaySeconds} 天",
                    center.X,center.Y-spread*.46f,14,VPale,189,true,true);
        }
        if(_lens!=Lens.None)return;
        foreach(var drop in _world.FoodDrops)
        {
            if(PathTown?.Id!=drop.Place)continue;
            string driver=_world.Person(drop.Driver)?.Name??"居民";
            string state=drop.Moving?driver+"取粮途中":"等待道路与人手";
            Chip("path:tab6",state+"  ·  "+drop.Units+" 份",new(w-303,91,277,39),VActive,"trail",14);
        }
    }
}
