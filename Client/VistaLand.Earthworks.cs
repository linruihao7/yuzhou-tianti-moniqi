using System;
using System.Collections.Generic;
using Godot;

public partial class VistaLand
{
    // Construction is a reversible change to the ground atlas. It is independent of
    // time of day, weather, animation frames and the stock/production simulation.
    // The atlas combines contributions by channel maximum. Retain the
    // exact quantized pixels of each independent part, not the final color:
    // withdrawing a road must reveal any overlapping yard or other road.
    private readonly record struct EarthPixel(int Cell,byte Clear,byte Soil,byte Gravel,bool Cut);
    private sealed class GroundPatch(Parcel site,int kind)
    {
        public readonly Parcel Site=site;
        public readonly int Kind=kind;
        public bool Built;
        public VistaVillage.LoggingStand? Stand;
        public Vector2[] Access=[],Path=[];
        public readonly List<EarthPixel> Join=[],Road=[],Yard=[];
    }
    private readonly List<GroundPatch> _cleared=[];
    private byte[]? _works;
    private ImageTexture? _worksTexture;

    private readonly List<Parcel> _buried=[];
    internal void Earthworks(IReadOnlyList<VistaVillage.Outpost> facilities,IReadOnlyList<Parcel> scars)
    {
        if(_material==null || Terrain==null)return;
        bool changed=facilities.Count!=_cleared.Count || scars.Count!=_buried.Count;
        for(int i=0;!changed && i<scars.Count;i++)changed=!ReferenceEquals(scars[i],_buried[i]);
        if(!changed)
        {
            for(int i=0;i<facilities.Count;i++)
            {
                var f=facilities[i];
                var prev=_cleared[i];
                if(ReferenceEquals(f.Plot,prev.Site) && f.State.Kind==prev.Kind && (f.State.Level!=0)==prev.Built &&
                    (prev.Kind!=0 || ReferenceEquals(f.Ecology?.Stand,prev.Stand)) &&
                    f.Haul.Approach.AsSpan().SequenceEqual(prev.Access) && f.Haul.Path.AsSpan().SequenceEqual(prev.Path))continue;
                changed=true;break;
            }
        }
        if(!changed)return;
        if(_cleared.Count>facilities.Count)_cleared.RemoveRange(facilities.Count,_cleared.Count-facilities.Count);
        _buried.Clear();
        if(scars.Count>0)_buried.AddRange(scars);
        _material.SetShaderParameter("developed",facilities.Count+scars.Count>0);
        if(facilities.Count+scars.Count==0)return;
        _works??=new byte[4*W*H];
        Array.Clear(_works);
        var relief=Terrain.Relief;
        var timber=Terrain.Grove;
        var felled=new bool[Terrain.Trees+1];
        List<EarthPixel> stamps=null!;
        // Red removes understory, green replaces grass with worn earth, blue mixes in
        // crushed stone. Per-pixel edges use the same grid as the terrain, including snow.
        void Stamp(int x,int y,float clear,float soil,float gravel)
        {
            if((uint)x>=W||(uint)y>=H)return;
            int cell=x+y*W;
            bool cut=clear>.85f && timber[cell]!=0;
            if(relief[cell]!=0)
            {
                if(cut)stamps.Add(new(cell,0,0,0,true));
                return;
            }
            if(clear<=0 && soil<=0 && gravel<=0)return;
            stamps.Add(new(cell,(byte)(255*Math.Clamp(clear,0,1)),(byte)(255*Math.Clamp(soil,0,1)),
                (byte)(255*Math.Clamp(gravel,0,1)),cut));
        }
        void Apply(List<EarthPixel> pixels)
        {
            foreach(var px in pixels)
            {
                if(px.Cut)felled[timber[px.Cell]]=true;
                int n=4*px.Cell;
                _works[n]=Math.Max(_works[n],px.Clear);
                _works[n+1]=Math.Max(_works[n+1],px.Soil);
                _works[n+2]=Math.Max(_works[n+2],px.Gravel);
            }
        }
        void Wear(Vector2 start,Vector2 end,float width,bool rail)
        {
            var a=start/Unit;var b=end/Unit;
            var axis=b-a;
            float d2=Math.Max(.001f,axis.LengthSquared());
            int pad=(int)MathF.Ceiling(width/Unit+4);
            int x0=(int)Math.Min(a.X,b.X)-pad,x1=(int)Math.Max(a.X,b.X)+pad;
            int y0=(int)Math.Min(a.Y,b.Y)-pad,y1=(int)Math.Max(a.Y,b.Y)+pad;
            for(int y=y0;y<=y1;y++)
            for(int x=x0;x<=x1;x++)
            {
                var v=new Vector2(x+.5f,y+.5f)-a;
                float dist=(v-axis*Math.Clamp(v.Dot(axis)/d2,0,1)).Length()*Unit;
                if(dist>width+6)continue;
                float rim=width-dist+Painter.Grain(x,y)*3;
                Stamp(x,y,(rim+3)*.43f,(rim+1)*.25f,rail?(rim+2)*.3f:0);
            }
        }
        for(int i=0;i<facilities.Count;i++)
        {
            var f=facilities[i];
            var plot=f.Plot;
            int kind=f.State.Kind;
            if(_cleared.Count==i)_cleared.Add(new(plot,kind));
            var patch=_cleared[i];
            if(!ReferenceEquals(plot,patch.Site) || kind!=patch.Kind)
                _cleared[i]=patch=new(plot,kind);
            var access=f.Haul.Approach;
            if(!access.AsSpan().SequenceEqual(patch.Access))
            {
                patch.Access=access;
                stamps=patch.Join;
                stamps.Clear();
                for(int j=1;j<access.Length;j++)Wear(access[j-1],access[j],6,false);
            }
            var path=f.Haul.Path;
            if(!path.AsSpan().SequenceEqual(patch.Path))
            {
                patch.Path=path;
                stamps=patch.Road;
                stamps.Clear();
                for(int j=1;j<path.Length;j++)Wear(path[j-1],path[j],6,false);
                Wear(plot.Road[0],path[0],3,false);
                Wear(path[0]-Vector2.Right*6,path[0]+Vector2.Right*6,6,true);
                Wear(path[^1]-Vector2.Right*6,path[^1]+Vector2.Right*6,6,true);
            }
            var stand=kind==0?f.Ecology?.Stand:null;
            if(patch.Yard.Count!=0 && patch.Built==(f.State.Level!=0) && ReferenceEquals(stand,patch.Stand))continue;
            patch.Stand=stand;
            patch.Built=f.State.Level!=0;
            stamps=patch.Yard;
            stamps.Clear();
            float scale=plot.Scale;
            var mid=f.Center/Unit;
            float progress=f.State.Level==0?.82f:1;
            int spanX=(int)MathF.Ceiling(88*scale/Unit),spanY=(int)MathF.Ceiling(54*scale/Unit);
            for(int y=(int)mid.Y-spanY;y<=mid.Y+spanY;y++)
            for(int x=(int)mid.X-spanX;x<=mid.X+spanX;x++)
            {
                var local=(new Vector2(x+.5f,y+.5f)-mid)*Unit/scale;
                float u=MathF.Abs(local.X)/68f,v=MathF.Abs(local.Y)/36f;
                float grain=Painter.Grain(x,y);
                float hue=Painter.Grain(x>>2,y>>2);
                float d=kind is 0 or 2 or 5 or 6 or 7 ? MathF.Sqrt(u*u+v*v):Math.Max(u,v);
                float margin=(d-progress)+grain*.108f+(hue-.5f)*.17f;
                float clear=(.24f-margin)*6;
                // Clear trees separately from paving. Courtyards, wind parks and
                // laboratories retain grass between their individual buildings.
                float wear=kind switch
                {
                    0=>Math.Clamp((.97f-d)*1.35f+.15f*grain,0,1),
                    1=>.42f+.12f*grain,
                    3=>Math.Clamp(1.35f-d,0,1)*.52f,
                    4=>Math.Clamp(1.6f-d,0,1)*.81f,
                    5=>.09f+.13f*hue,
                    6=>.07f+.12f*grain,
                    7=>.07f+.1f*grain,
                    8=>.31f+.16f*hue,
                    _=>1
                };
                float soil=Math.Clamp((.13f-margin)*4.7f,0,1)*wear;
                float gravel=kind==2?(.1f-margin)*2.6f:kind>=4?.6f*soil:0;
                Stamp(x,y,clear,soil,gravel);
            }
            Wear(plot.Road[0],f.Center.Lerp(plot.Road[0],kind==2?0:.69f),kind==2?8:5,kind==2);
            if(stand==null && plot.Anchor is {} resource)
            {
                var start=plot.LocalPoint(SupplyLanding(kind));
                var end=plot.LocalPoint(resource);
                // Keep the stand itself intact. Clear only the track to its near edge.
                Wear(start,kind==0?start.Lerp(end,.68f):end,kind==0?3.5f:2.7f,false);
            }
            if(plot.Adit is {} foot)
            {
                var toe=f.Center+foot*scale;
                Wear(toe,f.Center+new Vector2(-47,-14)*scale,12*scale,true);
                Wear(toe+Vector2.Left*18*scale,toe+Vector2.Right*18*scale,8*scale,true);
                Wear(toe+Vector2.Left*11*scale,toe+Vector2.Right*11*scale,20*scale,true);
            }
        }
        // An abandoned pit still displaces vegetation. Leave a weathered
        // shoulder on the terrain atlas, with the same grain and snow cover
        // as the surrounding hillside. Do not clear any disused truck route.
        if(scars.Count>0)
        {
            stamps=new();
            foreach(var site in scars)
            {
                var mid=site.Center/Unit;
                var scale=site.Scale;
                int span=(int)Math.Ceiling(89*scale/Unit);
                for(int y=(int)mid.Y-span;y<=mid.Y+span;y++)
                for(int x=(int)mid.X-span;x<=mid.X+span;x++)
                {
                    var q=(new Vector2(x+.5f,y+.5f)-mid)*Unit/scale;
                    float d=new Vector2(q.X/65f,q.Y/35f).Length();
                    float edge=1.02f-d+.18f*Painter.Grain(x>>2,y>>2)-.15f*Painter.Grain(x,y);
                    Stamp(x,y,(edge+.12f)*6,edge*2.2f,edge*1.45f);
                }
                if(site.Adit is {} foot)
                {
                    var toe=site.Center+foot*scale;
                    Wear(toe,site.Center+new Vector2(-47,-14)*scale,10*scale,true);
                    Wear(toe-Vector2.Right*12*scale,toe+Vector2.Right*12*scale,18*scale,true);
                }
            }
            Apply(stamps);
        }
        foreach(var patch in _cleared)
        {
            Apply(patch.Join);
            Apply(patch.Road);
            Apply(patch.Yard);
        }
        foreach(var f in facilities)
        {
            if(f.State.Kind!=0)continue;
            if(f.Ecology?.Stand is {} stand)
            {
                // Replace the selected grove once. Annual cuts and maturation
                // stay in the village draw batch without uploading the atlas.
                foreach(var id in stand.Cover)felled[id]=true;
            }
            else if(f.Plot.Anchor!=null)felled[f.Plot.Habitat.TreeId]=false;
        }
        // Clear all visible pixels of a felled tree, including its shadow.
        for(int tree=1;tree<felled.Length;tree++)
            if(felled[tree])
                for(int i=Terrain.TreeOffsets[tree];i<Terrain.TreeOffsets[tree+1];i++)
                    _works[Terrain.TreePixels[i]]=255;
        foreach(var face in Terrain.Exposures)
        {
            if(!felled[timber[face.Cell]])continue;
            int n=4*face.Cell;
            _works[n]=face.R;_works[n+1]=face.G;_works[n+2]=face.B;_works[n+3]=255;
        }
        using var image=Image.CreateFromData(W,H,false,Image.Format.Rgba8,_works);
        if(_worksTexture==null)
        {
            _worksTexture=ImageTexture.CreateFromImage(image);
            _material.SetShaderParameter("works",_worksTexture);
        }
        else _worksTexture.Update(image);
    }

    private sealed partial class Painter
    {
        public static float Grain(int x,int y)=>Hash(x,y);
    }
}
