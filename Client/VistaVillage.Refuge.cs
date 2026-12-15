using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class VistaVillage
{
    // Camps use a surveyed shoulder beside a real through road. The extra
    // short path connects that shoulder to the same curve as the evacuees.
    private readonly record struct Refuge(int Toward,float Exit,Vector2 Centre,float Scale);
    private readonly Dictionary<int,Refuge> _refuges=[];
    private World? _shelterMap;
    private int _shelterBody;
    private Refuge Shelter(Crisis c)
    {
        if(_earth!=_shelterMap || _planet!=_shelterBody)
        {
            _refuges.Clear();_overflows.Clear();_shelterMap=_earth;_shelterBody=_planet;
        }
        if(_refuges.TryGetValue(c.Id,out var known))return known;
        var home=VistaLand.Site(c.Region);
        if(_survey==null || _earth==null)return new(c.Region,0,home,.56f);
        bool Clear(Vector2 at,float s,ref float cost)
        {
            foreach(var t in _towns)
                if(Math.Abs(at.X-t.Center.X)<163+42*s && Math.Abs(at.Y-t.Center.Y)<102+27*s)return false;
            foreach(var f in _fields)if(at.DistanceSquaredTo(f.Center)<Mathf.Pow(44*s+57*f.Plot.Scale,2))return false;
            for(int j=-6;j<=6;j++)
            for(int i=-9;i<=9;i++)
            {
                var tile=at+new Vector2(i*4.25f,j*3.8f)*s;
                if(_survey.At(tile)!=0 || _survey.OnTrail(tile))return false;
                if(_survey.HasTree(tile))cost+=12;
            }
            for(int j=-5;j<=5;j++)
            for(int i=-7;i<=7;i++)
            {
                var around=at+new Vector2(i*8,j*8)*s;
                if(_survey.At(around) is VistaLand.Survey.Freshwater or VistaLand.Survey.Solid)
                    cost+=14;
            }
            return true;
        }
        var best=new Refuge(c.Region,0,home,.48f);
        float score=float.MaxValue;
        foreach(int to in _earth.Regions(c.Planet)[c.Region].Neighbors)
        {
            float length=VistaLand.RouteLength(c.Region,to);
            foreach(float s in new[]{1f,.85f,.7f,.55f})
            for(int leg=4;leg<=14;leg++)
            {
                float q=leg/20f;
                if(q*length<119)continue;
                var path=VistaLand.Route(c.Region,to,q);
                var side=(VistaLand.Route(c.Region,to,q+.008f)-path).Normalized().Orthogonal();
                for(int hand=-1;hand<=1;hand+=2)
                for(int gap=36;gap<=102;gap+=11)
                {
                    var pos=path+side*(hand*gap);
                    float exposed=c.Kind==Danger.Flood?pos.X-home.X:home.X-pos.X;
                    float cost=length*q+gap+310*(1-s)+Math.Max(0,exposed*.84f);
                    if(cost>=score || !Clear(pos,s,ref cost)||cost>=score)continue;
                    bool safe=true;
                    for(int j=1;j<=6;j++)if(_survey.At(path.Lerp(pos,j/7f))!=0){safe=false;break;}
                    if(!safe)continue;
                    best=new(to,q,pos,s);score=cost;
                }
            }
        }
        // A completely built-up district has no full site. In that case use
        // the existing square, never a patch of open water or a mountain.
        return _refuges[c.Id]=best;
    }
    internal int RescueTrails()
    {
        int bits=0;
        foreach(var c in _earth!.Responses)
        {
            if(!c.Active || c.Planet!=_planet)continue;
            bits|=VistaLand.TrailBits(c.Region,Shelter(c).Toward);
            if(c.Donor>0 && c.InTransit>0)
                bits|=VistaLand.TrailBits(_earth.Places[c.Donor-1].RegionId,c.Region);
        }
        return bits;
    }
    internal bool ShelterClear(Crisis c,VistaLand atlas)
    {
        var camp=Shelter(c);
        if(_survey==null || camp.Toward==c.Region || !atlas.HasFootpath(c.Region,camp.Toward))return false;
        for(int j=-21;j<=21;j++)
        for(int i=-38;i<=38;i++)
        {
            var p=camp.Centre+new Vector2(i,j)*camp.Scale;
            if(_survey.At(p)!=0 || _survey.OnTrail(p) || _survey.HasTree(p))return false;
        }
        return true;
    }
    internal Vector2 RefugePoint(Crisis c)=>Shelter(c).Centre;
    private Vector2 FootPath(Crisis c,float travel)
    {
        var site=Shelter(c);
        float v=Math.Clamp(travel,0,1);
        if(site.Toward==c.Region)return site.Centre;
        if(v<.83f)return VistaLand.Route(c.Region,site.Toward,site.Exit*v/.83f);
        var end=VistaLand.Route(c.Region,site.Toward,site.Exit);
        return end.Lerp(site.Centre,(v-.83f)/.17f);
    }
    private Vector2 AidPath(Crisis c,float q)
    {
        if(c.Donor<=0 || _earth==null)return RefugePoint(c);
        int region=_earth.Places[c.Donor-1].RegionId;
        var leg=Shelter(c);
        float onward=leg.Exit*VistaLand.RouteLength(c.Region,leg.Toward)+35;
        float from=VistaLand.RouteLength(region,c.Region);
        float d=(from+onward)*Math.Clamp(q,0,1);
        return d<from?VistaLand.Route(region,c.Region,d/from):FootPath(c,(d-from)/onward);
    }
    internal Vector2 AidPoint(Crisis c)=>AidPath(c,(float)c.Cart(_lastTick));
    internal Vector2 RefugeColumn(Crisis c)
    {
        if(c.Response==Response.Resettled && c.Destination>=0)return VistaLand.Site(c.Destination);
        if(c.Response is not (Response.Leaving or Response.Returning))return c.Active?RefugePoint(c):VistaLand.Site(c.Region);
        float u=(float)c.Fraction(_lastTick);
        return FootPath(c,c.Response==Response.Leaving?u:1-u);
    }
    internal (Crisis Crisis,int Mode)? RefugeAt(Vector2 p)
    {
        if(_earth?.HasHazards!=true)return null;
        foreach(var c in _earth.Responses)
        {
            if(c.Planet!=_planet || !c.Active)continue;
            if(c.InTransit>0 && p.DistanceSquaredTo(AidPoint(c))<19*19)return(c,2);
            if(c.Response is Response.Leaving or Response.Returning && p.DistanceSquaredTo(RefugeColumn(c))<26*26)return(c,1);
            var site=Shelter(c);var d=(p-site.Centre)/site.Scale;
            if(Math.Abs(d.X)<38 && Math.Abs(d.Y)<27)return(c,3);
        }
        return null;
    }

    // The logical cells determine which streets are flooded. Only their
    // outboard run-off is extended towards the nearest bank in the baked
    // terrain. A hill or a neighbouring district terminates that search.
    private readonly Dictionary<(Vector2,float),float[]> _overflows=[];
    private ReadOnlySpan<float> Banks(Vector2 home,float scale)
    {
        if(_survey==null)return default;
        var key=(home,scale);
        if(_overflows.TryGetValue(key,out var line))return line;
        line=new float[Crisis.Rows+1];
        for(int k=0;k<line.Length;k++)
        {
            float y=(k-7.5f)*12;
            float fallback=161+MathF.Sin(k*1.11f)*6+MathF.Cos(k*.67f)*4;
            line[k]=fallback;
            if(scale<.95f)continue;
            for(float x=162;x<=282;x+=2)
            {
                var ground=_survey.At(home+new Vector2(x,y)*scale);
                if(ground==VistaLand.Survey.Mountain)break;
                if(ground is VistaLand.Survey.Freshwater or VistaLand.Survey.Solid)
                {line[k]=x+10;break;}
            }
        }
        _overflows[key]=line;
        return line;
    }
    private void PaintFloodFloor(Transform2D view,Rect2 bounds)
    {
        foreach(var c in _earth!.Responses)
        {
            if(!c.Active || c.Planet!=_planet)continue;
            var home=VistaLand.Site(c.Region)+PlotOffset(c.Region,c.Office);
            if(!bounds.HasPoint(view*home))continue;
            float scale=PlotScale(c.Region);
            DrawSetTransform(home,0,Vector2.One*scale);
            if(c.Kind==Danger.Fire)
            {
                for(int y=0;y<Crisis.Rows;y++)
                for(int x=0;x<Crisis.Columns;x++)
                {
                    byte z=c.Cell(x,y);
                    if(z==0)continue;
                    int seed=Hash(x+37*y);
                    float a=(x-11)*14+(seed%9-4),b=(y-7)*12+((seed>>5)%7-3);
                    Oval(a,b,14,11,Dye(0x68372b,.48f));
                    Oval(a,b,10+seed%5,7+(seed>>4)%5,Dye(z==4?0x483b36u:0x984933u,.86f));
                    if(z==4)
                    {
                        L(a-3,b+1,a+5,b-3,Dye(0x251f23),2);
                        L(a-1,b-2,a+1,b-11,Dye(0x36252b),1.8f);
                        L(a,b-5,a-3,b-8,Dye(0x36252b),1.3f);
                    }
                }
                continue;
            }
            var bank=Banks(home,scale);
            float clock=_quiet?0:_time;
            for(int y=0;y<Crisis.Rows;y++)
            {
                int first=-1;
                for(int x=0;x<Crisis.Columns;x++)
                {
                    byte z=c.Cell(x,y);
                    if(z==0)continue;
                    if(first<0)first=x;
                    if(x+1<Crisis.Columns && c.Cell(x+1,y)>0)continue;
                    // A span may contain islands. Join adjacent rows only on
                    // the wet side of their boundary, never across dry land.
                    float left=(first-11.5f)*14,right=(x-10.5f)*14,top=(y-7.5f)*12;
                    bool outlet=x==22 && !bank.IsEmpty;
                    float edgeA=outlet?bank[y]:right,edgeB=outlet?bank[y+1]:right;
                    float w=1.3f*MathF.Sin(clock*2.6f+y*1.17f);
                    float lo=left-2+w,hi=left+MathF.Sin(y*1.37f)*5;
                    Q(Dye(0x208db1,.83f),new(lo,top-.4f),new(edgeA,top-.4f),new(edgeB,top+12.4f),new(hi,top+12.4f));
                    Oval(lo+4,top+5.5f,9,8,Dye(0x5ac2c2,.56f));
                    if(outlet && edgeB>178)
                    {
                        float width=edgeB-154;
                        Oval(154+width*.43f,top+5,width*.68f,10,Dye(0x2487ac,.56f));
                        for(int j=0;j<3;j++)
                        {
                            float p=(clock*.19f+j*.333f+y*.73f)%1;
                            float sx=149+width*(1-p);
                            float sy=top+6+4*MathF.Sin(1.55f*j+y);
                            L(sx-3,sy,sx+6,sy-.8f,Tone(0xa1f5ec,.56f*MathF.Sin(p*3.14f)),1);
                        }
                    }
                    for(int i=first;i<=x;i++)
                    {
                        int hash=Hash(i+53*y);
                        float a=14*(i-11)+hash%7-3,b=top+4+((hash>>4)%6);
                        byte height=c.Cell(i,y);
                        Oval(a,b,11+hash%4,8+((hash>>6)%4),
                            Dye(height==3?0x176f9eu:height==2?0x308eacu:0x62b2b9u,.59f));
                        if((hash&3)==0)L(a-7+w,b,a+3+w,b-1,Tone(0xd5fff6,.52f),1);
                        if(y==0 || c.Cell(i,y-1)==0)
                        { L(a-5,top+w,a+4,top-1,Tone(0x9ae3df,.42f),1.1f); }
                    }
                    L(lo-2,top+1,hi-4,top+9,Tone(0xa0e7de,.73f),1.2f);
                    L(lo+1,top+8,lo+6+w,top+8,Tone(0xd2f4de,.59f),1);
                    first=-1;
                }
            }
        }
    }

    private void FlameFront(int x,int y,byte level,float clock)
    {
        int r=Hash(x+37*y);
        float u=(x-11)*14+(r%9-4),v=(y-7)*12+((r>>5)%7-3);
        float phase=(r%413)*.11f;
        float flicker=MathF.Sin(clock*(5+(r%7)*.4f)+phase);
        float size=(level==3?.65f:level==2?1.18f:.92f)*(.68f+((r>>9)%55)*.013f);
        float high=Math.Max(6,(13+flicker*2.7f)*size);
        Oval(u,v-3,20*size,15*size,Tone(0xfc8025,.16f));
        Oval(u,v-1,11*size,6*size,Tone(0xff9d28,.37f));
        float lean=high*(.25f+.12f*MathF.Sin(clock*3+phase));
        for(int j=-1;j<=1;j++)
        {
            float a=u+j*4.5f*size,b=v-Math.Abs(j)*2;
            float length=high*(j==0?1:.39f+.17f*MathF.Sin(phase+j+clock*6));
            float w=(j==0?4.8f:2.8f)*size;
            Oval(a,b-2,w+1,3*size,Tone(j==0?0xff8a23u:0xe1531cu,.82f));
            Q(Tone(j==0?0xff8a21u:0xe45317u,.94f),
                new(a-w,b-1),new(a-w*.46f,b-length*.56f),new(a+lean,b-length),
                new(a+w*.5f+lean*.22f,b-length*.35f),new(a+w,b-1));
        }
        Oval(u,v-2.3f,3.5f*size,3.2f*size,Tone(0xffda67));
        Q(Tone(0xffdf79),new(u-size*2,v-2),new(u+lean*.57f,v-high*.65f),new(u+size*3,v-2));
        float drift=(phase+clock*.45f)%1;
        float dx=drift*(16+r%19);
        if((r&3)!=0)
        {
            float rise=v-high-(25+(r>>6)%27)*drift;
            float fog=(.14f+.26f*(1-drift))*MathF.Sin(drift*3.14f);
            Oval(u+dx,rise,6+10*drift,5+9*drift,Dye(0x3a383b,fog));
            Oval(u+dx-3,rise+4,4+6*drift,3+9*drift,Dye(0x777172,fog*.7f));
        }
        R(u-2+dx*.53f,v-high*.67f-18*drift,1.2f,2,Tone(0xffde75,1-drift));
    }

    private void RescueWalker(Vector2 p,float t,int color)
    {
        DrawSetTransform(p,0,Vector2.One);
        var trousers=Dye(0x31313c);
        Oval(1,.6f,3.9f,1.6f,Dye(0x122335,.47f));
        float stride=MathF.Sin(t);
        L(-.8f,-3,-1.2f-stride,.5f,trousers,1.7f);L(.8f,-3,1.2f+stride,.5f,trousers,1.7f);
        R(-2.4f,-7,4.8f,4.8f,Dye(color%3==0?0xe59953u:color%3==1?0x71b6abu:0xefce88u));
        R(-2,-11,4,4,Dye(0xe4af84));R(-2.3f,-11.6f,4.5f,1.7f,trousers);
        R(-3,-6.6f,1.4f,3,Dye(0x834135));
    }
    private void PaintDisasters(Transform2D view,Rect2 bounds)
    {
        foreach(var job in _earth!.Defences)
        {
            var p=_earth.Places[job.Place-1];
            if(p.PlanetId!=_planet || !p.Active || !bounds.HasPoint(view*VistaLand.Site(p.RegionId)))continue;
            var ground=VistaLand.Site(p.RegionId)+PlotOffset(p.RegionId,p.CivId);
            float scale=PlotScale(p.RegionId);
            DrawSetTransform(ground,0,Vector2.One*scale);
            DrawProtection(ground,scale,job.Kind,job.Ready?1:Math.Clamp((_lastTick-job.Start)/(float)(job.Finish-job.Start),0,1));
        }
        foreach(var c in _earth.Responses)
        {
            if(c.Planet!=_planet || !c.Active)continue;
            var home=VistaLand.Site(c.Region)+PlotOffset(c.Region,c.Office);
            if(bounds.HasPoint(view*home))
            {
                DrawSetTransform(home,0,Vector2.One*PlotScale(c.Region));
                float clock=_quiet?0:_time;
                for(int y=0;y<Crisis.Rows;y++)
                for(int x=0;x<Crisis.Columns;x++)
                {
                    byte a=c.Cell(x,y);
                    if(a==0 || a==4)continue;
                    float u=(x-11)*14,v=(y-7)*12;
                    float phase=x*2.71f+y*.97f;
                    if(c.Kind==Danger.Fire)
                    {
                        FlameFront(x,y,a,clock);
                    }
                    else
                    {
                        Oval(u+MathF.Sin(phase)*3,v+3,12,7,Dye(0x2a92b6,.28f));
                        if((x+2*y)%3==0)
                        {
                            float dx=MathF.Sin(phase+clock*2)*2;
                            L(u-6+dx,v+1,u+dx,v,Tone(0xbefff6,.75f),1.1f);
                            L(u+3+dx,v+1,u+6+dx,v+1,Tone(0xd3eceb,.6f),.9f);
                        }
                    }
                }
                if(c.Response==Response.Building)
                {
                    float t=(float)c.Fraction(_lastTick);
                    float scale=PlotScale(c.Region);
                    bool repair=c.Action==Adaptation.Repair;
                    if(!repair)DrawProtection(home,scale,c.Kind,t);
                    for(int j=0;j<4;j++)
                    {
                        float y=-37+j*21;
                        float x=repair?(c.Kind==Danger.Flood?102:-102):ProtectionLine(home,scale,c.Kind==Danger.Flood,y).X;
                        DrawSetTransform(home,0,Vector2.One*scale);
                        L(x-9,y,x+9,y-10,Dye(0x846049),2);L(x+9,y,x-9,y-10,Dye(0x966747),2);
                        R(x-9,y-12,18,3,Dye(0xe6b772));
                        R(x-7,y-16,14*t,4,Dye(0xb3774b));
                        if(j<c.Rescuers)
                            RescueWalker(home+new Vector2(x+(x>0?-9:9),y+MathF.Sin(clock*3+j)*4)*scale,clock*6+j,j);
                    }
                }
            }
            var refuge=Shelter(c);
            if(bounds.HasPoint(view*refuge.Centre))PaintShelter(c,refuge);
            if(c.Response is Response.Leaving or Response.Returning)
            {
                int count=Math.Clamp((c.People+16)/17,1,16);
                float q=(float)c.Fraction(_lastTick);
                for(int n=0;n<count;n++)
                {
                    float u=Math.Clamp(q-.032f*(n/2),0,1);
                    var p=FootPath(c,c.Response==Response.Leaving?u:1-u);
                    p+=new Vector2(n%2==0?-2.8f:2.8f,2*MathF.Sin(n));
                    if(bounds.HasPoint(view*p))RescueWalker(p,u*88+n,n);
                }
            }
            if(c.InTransit==0)continue;
            var at=AidPoint(c);
            var vec=AidPath(c,Math.Min(1,(float)c.Cart(_lastTick)+.001f))-at;
            int flip=vec.X<0?-1:1;
            DrawSetTransform(at,(vec*flip).Angle(),new(flip,1));
            var dark=Dye(0x233449);var box=Dye(0xf2d8a0);
            foreach(float x in new[]{-7f,7f}){DrawCircle(new(x,0),3,dark);DrawCircle(new(x,0),1.3f,box);}
            R(-12,-7,24,6,dark);R(-11,-12,14,9,box);R(3,-10,8,7,Dye(0xb44a36));
            R(5,-9,5,4,Tone(0x8cd8ec));R(10,-5,2,2,Tone(0xffe476));
            R(-5,-11,2,7,Dye(0x248875));R(-8,-9,8,3,Dye(0x248875));
            R(4,-13,4,2,Tone(c.StoppedAt>0?0xff6d3cu:0x74e3ccu));
        }
    }
    private Vector2 ProtectionLine(Vector2 home,float scale,bool river,float y)
    {
        float shift=4*MathF.Sin(y*.053f)+MathF.Sin(y*.13f)*1.6f;
        if(!river)return new(-155-shift,y);
        var bank=Banks(home,scale);
        if(!bank.IsEmpty)
        {
            float q=Math.Clamp((y+90)/12,0,14.99f);
            float far=Mathf.Lerp(bank[(int)q],bank[(int)q+1],q%1);
            if(far>=190)return new(Math.Clamp(far-20,168,246),y);
        }
        return new(154+shift,y);
    }
    private void DrawProtection(Vector2 home,float scale,Danger type,float t)
    {
        bool river=type==Danger.Flood;
        for(int i=0;i<Math.Ceiling(30*t);i++)
        {
            float y=(i-15)*6;
            Vector2 a=ProtectionLine(home,scale,river,y),b=ProtectionLine(home,scale,river,y+6);
            bool crossing=_survey?.OnTrail(home+a*scale)==true;
            if(crossing || (!river && y is >=-9 and <9) || y>72 || Math.Abs(a.X-b.X)>17)continue;
            DrawLine(a,b,Dye(river?0x414957u:0x856138u,.83f),river?11:14);
            DrawLine(a,b,Dye(river?0x9f927au:0xc09965u),river?8:10);
            if(river)
            {
                DrawLine(a+new Vector2(-2,0),b+new Vector2(-2,0),Dye(0xe9d7af),2.5f);
                L(a.X-3,y,a.X+3,y,Dye(0x5c544c),.94f);
                R(a.X,y+1.5f,2,2,Dye(0xbdb3a0));
            }
            else
            {
                L(a.X-3,y+1,a.X+3,y-1,Dye(0xd9b775),1.2f);
                R(a.X+Hash(i)%6-4,y+1,2,2,Dye(0x836442));
                if(i%3==0)
                {
                    R(a.X-3,y-3,4,4,Dye(0x6d4332));
                    Oval(a.X-1,y-3,2.7f,1.4f,Dye(0xf2c081));
                }
            }
            if(i%8==0)
            {
                R(a.X-3,y-10,2,12,Dye(0x503b36));R(a.X-1,y-10,6,4,Tone(0xfaab49));
            }
        }
    }
    private void PaintShelter(Crisis c,Refuge site)
    {
        Vector2 centre=site.Centre;
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        if(site.Toward!=c.Region)
        {
            var road=VistaLand.Route(c.Region,site.Toward,site.Exit);
            DrawLine(road,centre,Dye(0x7d603f,.57f),7);DrawLine(road,centre,Dye(0xc3a373),4);
            for(int j=1;j<10;j++)
            {
                var rock=road.Lerp(centre,j*.09f)+(centre-road).Normalized().Orthogonal()*(j%2==0?3:-3);
                Oval(rock.X,rock.Y,1.8f,1,Dye(0xd8bd85,.76f));
            }
        }
        DrawSetTransform(centre,0,Vector2.One*site.Scale);
        L(-30,0,30,0,Dye(0x927147,.65f),9);
        L(-28,1,27,1,Dye(0xd1ae78,.74f),5);
        float night=1-_light;
        float clock=_quiet?0:_time;
        for(int i=0;i<53;i++)
        {
            int h=Hash(i+97*c.Place);
            float x=h%73-36,y=(h>>7)%38-16;
            Oval(x,y,2+h%5,1+(h>>9)%3,Dye(i%3==0?0x916b48u:0xcfa46bu,.39f));
            if(i%5==0)R(x,y,2,1,Dye(0xe4c086,.7f));
        }
        int count=Math.Clamp((c.People+39)/40,1,6);
        for(int i=0;i<count;i++)
        {
            float u=-21+21*(i%3)+(i<3?0:-3),v=(i<3?-4:18)+(i%3==0?1:-1);
            float h=i==0?15:12+(i&1);
            float width=i==0?10:9;
            var shade=Dye(i%3==1?0xb08052u:0xd4a475u).Lerp(Tone(0xe9ac62),night*.33f);
            var canvas=Dye(i%3==1?0xe6c98du:0xfce2aeu).Lerp(Tone(0xffcd7d),night*.4f);
            Oval(u+2,v,12,4,Dye(0x473b31,.58f));
            Oval(u+1,v+1,9,2,Dye(0xd5a365,.5f));
            Q(shade,new(u-width,v),new(u-2,v-h),new(u+4,v-h),new(u+width,v));
            Q(canvas,new(u-width,v),new(u-2,v-h),new(u+4,v));
            L(u-2,v-h,u+5,v-h,Dye(0xffdd9e),1.4f);
            L(u-2,v-h,u-width-2,v+1,Dye(0xe6d2a3),.65f);
            L(u+4,v-h,u+width+1,v+1,Dye(0x7b5439),.85f);
            Q(Dye(0x524239),new(u-5,v),new(u-2,v-h*.7f),new(u+1,v));
            if(i%3!=1 && night>.23f)
            {
                Q(Tone(0xfcac43,night),new(u-4,v),new(u-2,v-h*.52f),new(u+.7f,v));
                Oval(u-2,v,7,3,Tone(0xffb549,.29f*night));
            }
            if(i==0)
            {
                R(u-3,v-h-8,1.4f,9,Dye(0x374541));
                R(u-2,v-h-8,9,6,Tone(0x46c6ad));
                R(u+1.5f,v-h-7,1.4f,4,Tone(0xffedd4));R(u,v-h-5.6f,4.5f,1.3f,Tone(0xffedd4));
            }
        }
        R(29,-19,1.5f,23,Dye(0x514136));R(29,-19,6,1.4f,Dye(0x514136));
        for(int i=0;i<3;i++)
            Oval(33,-15,6+i*4,6+i*4,Tone(0xffac41,(.17f-.04f*i)*night));
        R(32,-18,3,5,Tone(0xffda78));R(32,-14,3,1,Dye(0x624330));
        for(int i=0;i<Math.Min(9,c.CampFood);i++)
        {
            float x=26+i%3*4,y=12-i/3*4;
            R(x,y,4,4,Dye(0x634332));R(x,y,3,3,Dye(0xf4ba54).Lightened(.14f*night));
        }
        if(c.Response==Response.Safe)
        {
            int n=Math.Min(4,c.Rescuers);
            for(int i=0;i<n;i++)
            {
                float x=-22+i*14+MathF.Sin(clock*1.7f+i)*4;
                RescueWalker(centre+new Vector2(x,2+2*MathF.Cos(clock+i*3))*site.Scale,clock*4+i,i+1);
            }
        }
    }
}
