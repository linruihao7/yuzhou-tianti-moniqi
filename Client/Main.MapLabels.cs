using System;
using System.Collections.Generic;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    // Shared towns have two smaller skylines either side of the regional centre.
    internal Rect2? Skyline(int region)
    {
        Rect2? bounds=null;
        foreach(var t in _towns)
        {
            if(t.Region!=region)continue;
            float height=t.Age switch {7=>151,5 or 6=>135,4=>125,_=>111};
            var body=new Rect2(t.Point(new(-165,-height)),new Vector2(330,height+95)*t.Stretch).Abs();
            bounds=bounds?.Merge(body)??body;
        }
        return bounds;
    }
}

public partial class Main
{
    private readonly List<Rect2> _labelMasks=[];
    private readonly List<(Rect2 Body, string Key, string Text, int Style)> _labelTargets=[];

    private void MapLabels(float w,float h,bool fields)
    {
        _labelMasks.Clear();
        _labelTargets.Clear();
        var area=new Rect2(14,76,w-28-(_lens==Lens.None?0:366),h-158);
        if(_newHere && _lens==Lens.None && _bulletinLife==0)_labelMasks.Add(new(22,78,286,42));
        if(_bulletinLife>0)_labelMasks.Add(new(w*.5f-232,h-124,464,42));

        // Gather every silhouette before placing any chip. A neighbouring town's
        // outposts may be visible even when the list belongs to this town.
        for(int region=0;region<12;region++)
        {
            if(_towns.Skyline(region) is not {} skyline)continue;
            var body=new Rect2(MapPoint(skyline.Position),skyline.Size*_scaleLand);
            _labelMasks.Add(body);
            if(fields || !area.HasPoint(MapPoint(VistaLand.Site(region))) || Town(region) is not {} settlement)continue;
            string age=CityAges.Name(_world,settlement.CivId);
            string label=$"{Place(region)}   {age}   {_towns.ResidentPopulation(region)} 人";
            _labelTargets.Add((body,"region"+region,label,region==Area?VActive:0));
        }
        foreach(var f in _towns.Fields)
        {
            var p=MapPoint(f.Center);
            float scale=f.Plot.Scale*_scaleLand;
            float top=VisualTop(f.Plot);
            var body=new Rect2(p-new Vector2(65,top)*scale,new Vector2(130,top+36)*scale);
            _labelMasks.Add(body);
            if(!fields || f.Region!=Area || f.Civ!=_fieldCiv || !area.HasPoint(p))continue;
            int n=f.State.Kind;
            _labelTargets.Add((body,"field"+n,$"{n+1}  {f.State.Name}",f.State.Working?VActive:0));
        }

        int px=fields?13:14;
        var font=GetThemeDefaultFont();
        foreach(var (body,key,label,style) in _labelTargets)
        {
            string text=label;
            int type=AccessSize(px);
            float width=MathF.Ceiling(font.GetStringSize(text,fontSize:type).X)+20;
            float height=type+(fields?13:18);
            if(!PlaceLabel(area,body,new(width,height),fields,out var rect))
            {
                // At minimum zoom a whole industrial district may occupy a few
                // dozen pixels. Its index still opens the same full list entry.
                if(!fields || !PlaceLabel(area,body,new(height,height),true,out rect))continue;
                text=label[..1];
            }
            if(fields)
            {
                var from=body.GetCenter().Clamp(rect.Position,rect.End);
                var to=from.Clamp(body.Position,body.End);
                Stroke(from,to,new Color("081723cf"),3);
                Stroke(from,to,new Color("ffe7ad"),1.2f);
                _hud.DrawCircle(to,2.2f,VGold);
            }
            Chip(key,text,rect,style,"",px);
            _labelMasks.Add(rect);
        }
    }

    private bool PlaceLabel(Rect2 area,Rect2 body,Vector2 size,bool fields,out Rect2 rect)
    {
        rect=default;
        if(size.X>area.Size.X || size.Y>area.Size.Y)return false;
        var center=body.GetCenter();
        var extent=(body.Size+size)*.5f+Vector2.One*9;
        // Prefer below a facility or above a skyline. Slide along that edge
        // before trying the opposite edge, then the two sides.
        ReadOnlySpan<int> shifts=[0,-16,16,-32,32];
        for(int edge=0;edge<4;edge++)
        foreach(int shift in shifts)
        {
            float sign=((edge&1)==0?1:-1)*(fields?1:-1);
            var delta=edge<2?new Vector2(shift,sign*extent.Y):new Vector2(sign*extent.X,shift);
            var origin=(center+delta-size*.5f).Clamp(area.Position,area.End-size).Round();
            var test=new Rect2(origin,size);
            var margin=test.Grow(6);
            bool blocked=false;
            foreach(var mask in _labelMasks)
                if(mask.Intersects(margin)){blocked=true;break;}
            if(blocked)continue;
            rect=test;
            return true;
        }
        return false;
    }
}
