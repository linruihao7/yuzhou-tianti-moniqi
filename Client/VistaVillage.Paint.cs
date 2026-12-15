using System;
using Godot;

public partial class VistaVillage
{
    private Color _sun;
    private static Color Tone(uint rgb, float a = 1) =>
        new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    private Color Dye(uint rgb, float a = 1) => Tone(rgb,a) * _sun;
    private void R(float x,float y,float w,float h,Color color)
    {
        var rect=new Rect2(x,y,w,h);
        DrawRect(rect,color);
        if(_capture && color.A>=.82f)Face(rect);
    }
    private void L(float x, float y, float u, float v, Color color, float width = 1) =>
        DrawLine(new(x,y),new(u,v),color,width);
    private void Q(Color color,params Vector2[] vertices)
    {
        BatchPolygon(vertices,color);
        if(!_capture || color.A<.82f || vertices.Length<3)return;
        var box=new Rect2(vertices[0],Vector2.Zero);
        for(int i=1;i<vertices.Length;i++)box=box.Expand(vertices[i]);
        Face(box,vertices);
    }
    private void Oval(float x, float y, float w, float h, Color color)
    {
        ReadOnlySpan<Vector2> rim = [new(x-w,y),new(x-w*.82f,y-h*.64f),new(x-w*.38f,y-h*.96f),new(x+w*.32f,y-h),
            new(x+w*.82f,y-h*.63f),new(x+w,y),new(x+w*.82f,y+h*.63f),new(x+w*.38f,y+h*.96f),
            new(x-w*.34f,y+h),new(x-w*.83f,y+h*.62f)];
        // Only opaque, selectable faces keep a copy beyond this draw.
        if (_capture && color.A >= .82f) Q(color, rim.ToArray());
        else BatchPolygon(rim,color,true);
    }

    private void Local(Town town, Vector2 offset, float size = 1, float angle = 0)
    {
        var origin=town.Point(offset);
        var scale=Vector2.One*(size*town.Scale);
        DrawSetTransform(origin,angle,scale);
        if(_capture)
        {
            _surfaceOrigin=origin;
            _surfaceSize=angle==0?scale:Vector2.Zero;
        }
    }

    private static int Hash(int x)
    {
        uint n = unchecked((uint)x * 747796405u + 2891336453u);
        n = unchecked(((n >> (int)((n >> 28) + 4)) ^ n) * 277803737u);
        return (int)((n >> 22 ^ n) & 0x7fffffffu);
    }

    public override void _Draw()
    {
        if (_earth == null || _planet is < 1 or > 3) return;
        _sun = new Color(.41f,.5f,.71f).Lerp(new Color(1,1,.97f),_light);
        var transform = GetGlobalTransformWithCanvas();
        var bounds = GetViewportRect().Grow(220 * transform.Scale.X);
        PaintOldMines(transform,bounds);
        if(_earth.Frontier)PaintFrontierSites(transform,bounds);
        else
        foreach (var ruin in _earth.Ruins)
        {
            if (ruin.PlanetId != _planet || Home(ruin.CivId,ruin.RegionId) != null) continue;
            var center = VistaLand.Site(ruin.RegionId);
            if (!bounds.HasPoint(transform * center)) continue;
            DrawSetTransform(center,0,Vector2.One);
            Ruins();
        }
        _layers.Clear();
        _roots.Clear();
        PaintOutskirts(transform,bounds);
        foreach (var town in _towns)
        {
            if (!bounds.HasPoint(transform * town.Center)) continue;
            Ground(town);
            District(town);
        }
        if(_earth.HasHazards)PaintFloodFloor(transform,bounds);
        var streetBounds=GetViewportRect().Grow(28*transform.Scale.X);
        PaintAprons(transform,streetBounds);
        DrawDistricts(transform,bounds);
        // Tall mine heads and construction cranes can extend above a site.
        PaintFacilities(transform,GetViewportRect().Grow((_earth.Ecological?146:120)*transform.Scale.X));
        if(_earth.HasHazards)PaintDisasters(transform,bounds);
        if(_earth.HasPassage)PaintLanding(transform,bounds);
        if(_earth.HasTrade)PaintOrders(transform,bounds);
        if(_earth.Frontier)PaintPioneerFocus(transform,bounds);
        Submit();
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }

    private void PathTo(Vector2 b, float thick, Color color)
    {
        var mid = b * .46f + new Vector2(2,3);
        DrawLine(Plaza,mid,color,thick);
        DrawLine(mid,b,color,thick);
        DrawCircle(mid,thick*.55f,color);
        DrawCircle(b,thick*.55f,color);
    }

    private void Ground(Town town)
    {
        DrawSetTransform(town.Center,0,town.Stretch);
        var palette=LocalPalette(town);
        var shadow=Dye(palette.Base,.83f);
        var track=Dye(palette.Road);
        var sand=track.Lightened(.12f);
        int seed=town.Buildings.Variant(town.Age,-3)>>2;
        if(town.OpenDays(_lastTick)<110)
        {
            NewStreets(town);
            return;
        }
        if (_time>=town.FoundedAt)
        {
            Surroundings(town);
            DrawSetTransform(town.Center,0,town.Stretch);
        }
        if (town.Age >= 4 && _time >= town.FoundedAt)
        {
            CityRoads(town,town.Age,false);
            CityGardens(town);
            VillageTrees(town);
            return;
        }
        // Small paths fan out to actual doors. Cart tracks widen into paved streets.
        if(town.Roads.Piers.Count==0)
        for (int pass=0;pass<2;pass++)
        {
            var pigment = pass == 0 ? shadow : track;
            for (int i=0;i<town.Homes;i++) PathTo(Dwellings[i],pass==0 ? 6 : 4,pigment);
            if (town.Age>0) foreach (var row in Rows) PathTo(row,pass==0 ? 7 : 5,pigment);
            PathTo(Depot,pass==0 ? 11 : 8,pigment);
            PathTo(Mill,pass==0 ? 11 : 8,pigment);
            PathTo(Hall,pass==0 ? 14 : 11,pigment);
            PathTo(Market,pass==0 ? 10 : 7,pigment);
            if (town.Age>1) PathTo(Shop,pass==0 ? 10 : 7,pigment);
            if (town.Age>=2)
            {
                L(-152,3,152,3,pigment,pass==0?14:11);
                L(0,-31,0,90,pigment,pass==0?14:11);
            }
        }
        if (_time < town.FoundedAt) return;
        if(Locale(town) is 1 or 4) Boardwalks(town,palette);
        Forecourt(town,palette);
        for (int i=0;i<46;i++)
        {
            int h=Hash(i+seed+47);
            float x=h%220-110;
            float y=MathF.Sin(h%97)*(64-.27f*Math.Abs(x));
            R(x,y,1+h%3,1.2f,(i%2==0?sand:shadow) with {A=.41f});
        }
        if (town.Age==0)
        {
            ForagingGround(town);
            VillageTrees(town);
            return;
        }
        for(int i=0;i<Rows.Length;i++) Plot(town,i);
        DrawSetTransform(town.Center,0,town.Stretch);
        if(town.Roads.Piers.Count==0)Garden(town);
        if(town.Age>=2)
        {
            for (int i=-15;i<15;i++)
            {
                float x=i*10;
                R(x,2,9,1,Dye(0x715a4d,.45f));
                R(x,4,1,3,Dye(0x806b52,.38f));
                R(x+4,-1,1,3,Dye(0x806b52,.38f));
            }
        }
        VillageTrees(town);
    }

    private void Plot(Town town, int index)
    {
        if(TradeYard(town,index))return;
        var center=Rows[index];
        float scale = index == 0 ? .88f : index == 1 ? .65f : .8f;
        Local(town,center,scale,index==1 ? .13f : -.13f);
        bool paddy = Locale(town) is 4 or 5 or 7 or 11;
        var soil = Dye(paddy?0x50867eu:Locale(town)==10?0x614a42u:0x805136u);
        var rim = Dye(paddy?0x294f4fu:LocalPalette(town).Base);
        Q(rim,new(-32,-16),new(37,-16),new(31,16),new(-39,16));
        Q(soil,new(-30,-14),new(35,-14),new(29,14),new(-37,14));
        var day = _earth!.Day;
        float ready = Math.Clamp((town.Budget?.Harvest ?? town.Climate.Harvest) / 115f,0,1);
        float phase = (day-1)/365f;
        float growth = phase < .56f ? .14f + phase*1.52f : phase < .75f ? 1f : .11f;
        Color tips = Dye(0xaee458).Lerp(Dye(0xffdb59),Math.Clamp(phase*4.2f-1.28f,0,1));
        if (town.Climate.Temperature<2) tips = Dye(0xeadeaf);
        for (int row=0;row<6;row++)
        {
            float y=-11+row*4.6f;
            float x=-29-row*1.2f;
            L(x,y,x+61,y,paddy ? Dye(0x76b7a3) : soil.Lightened(.23f),3.1f);
            if (ready < .01f || phase > .75f || phase > .59f + (index * 6 + row) * .009f) continue;
            L(x,y-1,x+61,y-1,Dye(phase>.4f ? 0xc99239u : 0x7b9335u),1.7f);
            for(int col=0;col<14;col++)
            {
                int h=Hash(col+row*19+index*157);
                if (h%100>ready*70+25) continue;
                float height = 1 + growth*(3 + h%4) * (.44f+.56f*ready);
                float px = x+col*4.5f;
                float swish = MathF.Sin(_time*2.6f + col*.29f+row*.11f)*1.3f;
                L(px,y,px+swish,y-height,tips,1.7f);
                if (phase>.4f) R(px+swish-.9f,y-height-1,2,2,Dye(0xffef91));
            }
        }
        var rail = Dye(0x775132);
        L(-38,14,29,14,rail,2);
        for (int i=0;i<6;i++)
        {
            R(-39+i*13,10,2.5f,8,rail);
            R(-39+i*13,10,2.5f,1.5f,Dye(0xf2c582));
        }
    }


    private void Flag(Town t,Vector2 origin,Color c,float scale)
    {
        Local(t,origin,scale);
        R(-1,-19,2,21,Dye(0x593831));
        float v=MathF.Sin(_time*3.1f)*1.5f;
        Q(c,new(1,-18),new(16,-17+v),new(12,-13+v),new(17,-9+v),new(1,-10));
        R(3,-16,2,4,Dye(0xffe490));
        R(-1,-21,3,3,Dye(0xffc449));
    }

    private void Plume(Vector2 start,float size,bool coal)
    {
        if(_capture)_surfaceSize=Vector2.Zero;
        DrawSetTransform(start,0,Vector2.One * size);
        for (int i=0;i<5;i++)
        {
            float f=(_time*.35f+i*.2f+start.X*.01f)%1;
            float x=f*f*20+MathF.Sin(f*6.3f+_time)*1.9f;
            float y=-f*26;
            Oval(x,y,2.6f+f*5,2.8f+f*3,Dye(coal ? 0x776d69u : 0xfff8e5u,(1-f)*.60f));
        }
    }
}
