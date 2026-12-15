using System;
using Godot;

public partial class VistaLand
{
    private readonly record struct SpanBridge(int Index, Vector2 Start, Vector2 End,float From,float To);
    private readonly int[] _regionAge = new int[12];
    private readonly int[] _regionTheme = new int[12];
    private int _openLegs, _routeEvents, _routeDay;
    private readonly Vector2[]?[] _laneLines = new Vector2[Tracks.Roads.Length][];
    private readonly int[] _laneSides = new int[Tracks.Roads.Length];

    // Through traffic requires two occupied destinations. A single inhabited bank
    // can operate a shuttle as far as the crossing, but no farther.
    private int BridgeAge(int index)
    {
        var r=Tracks.Roads[index];
        int lo=Math.Min(_regionAge[r.A],_regionAge[r.B]);
        return lo<0 ? Math.Max(_regionAge[r.A],_regionAge[r.B]) : lo;
    }

    // Without a second settlement the engineered road ends at the far bank. The
    // old dirt footpath continues from there, and only people from real trips use it.
    private Vector2[]? RoadSection(int index)
    {
        var r=Tracks.Roads[index];
        int sides=(_regionAge[r.A]>=0 ? 1 : 0) | (_regionAge[r.B]>=0 ? 2 : 0);
        if(sides==_laneSides[index]) return _laneLines[index];
        _laneSides[index]=sides;
        float from=sides==2 ? 1 : 0, to=sides==1 ? 0 : 1;
        foreach(var bridge in _bridges)
            if(bridge.Index==index)
            {
                from=Math.Min(from,Math.Max(0,bridge.From-.045f));
                to=Math.Max(to,Math.Min(1,bridge.To+.045f));
            }
        if(to<=from) return _laneLines[index]=null;
        var p=new Vector2[39];
        for(int i=0;i<p.Length;i++) p[i]=r.Point(from+(to-from)*i/(p.Length-1));
        return _laneLines[index]=p;
    }

    private void DrawTransport()
    {
        if (_openLegs==0) return;
        var camera=GetGlobalTransformWithCanvas();
        var visible=GetViewportRect().Grow(70*camera.Scale.X);
        for(int i=0;i<Tracks.Roads.Length;i++)
        {
            if((_openLegs & (1<<i))==0) continue;
            var r=Tracks.Roads[i];
            int age=BridgeAge(i);
            if(age<4 || RoadSection(i) is not { } poly) continue;
            var box=new Rect2(camera*Site(r.A),Vector2.Zero).Expand(camera*Site(r.B))
                .Expand(camera*r.Outward).Expand(camera*r.Inward);
            if(!visible.Intersects(box,true)) continue;
            TransportLine(poly,age);
            if(_laneSides[i]!=3)
            {
                var stop=_laneSides[i]==1 ? poly[^1] : poly[0];
                DrawCircle(stop,8,Sun("696467"));
                DrawCircle(stop,5,Sun("b8b1a0"));
                DrawLine(stop,stop+Vector2.Up*13,Sun("394452"),2);
                DrawRect(new Rect2(stop+new Vector2(-4,-14),9,5),Sun("ffbd57"));
            }
        }
        foreach(var span in _bridges)
        {
            if((_openLegs & (1<<span.Index))==0) continue;
            if(!visible.Intersects(new Rect2(camera*span.Start,Vector2.Zero).Expand(camera*span.End),true)) continue;
            DrawBridge(span,BridgeAge(span.Index));
        }
        // In the trading economy each intercity cargo vehicle is painted
        // with its real order, including stops, changes and empty periods.
        if(_scene?.HasTrade==true){DrawSetTransform(Vector2.Zero,0,Vector2.One);return;}
        for(int i=0;i<Tracks.Roads.Length;i++)
        {
            if((_openLegs & (1<<i))==0) continue;
            var r=Tracks.Roads[i];
            if((_regularLegs & (1<<i))==0)continue;
            if(BridgeAge(i)>=4 && _laneSides[i]!=3 && _laneLines[i] is { } shortLine)
            {
                DrawFeeder(shortLine,BridgeAge(i),i,visible,camera);
                continue;
            }
            int age=Math.Min(_regionAge[r.A],_regionAge[r.B]);
            if(age<4) continue;
            int count=age==5 ? 4 : 1;
            for(int car=0;car<count;car++)
            {
                float duration=Tracks.Length[r.A,r.B]/(age==4 ? 45 : age==5 ? 66 : 89);
                float phase=(_age/duration+i*.271f+car*.25f)%1;
                int sign=car%2==0 ? 1 : -1;
                float t=sign==1 ? phase : 1-phase;
                var center=r.Point(t);
                if(!visible.HasPoint(camera*center)) continue;
                var heading=(r.Point(t+.002f)-r.Point(t-.002f)).Normalized();
                if(age==5)
                {
                    center+=new Vector2(-heading.Y,heading.X)*sign*4;
                    if(sign<0) heading=-heading;
                    TransportSprites.Position(this,center,heading,.91f);
                    TransportSprites.Car(this,car,_light);
                }
                else
                {
                    // Different cars take independent tangents to avoid cutting corners.
                    for(int j=0;j<3;++j)
                    {
                        if(t<0) break;
                        var p=r.Point(t);
                        var d=r.Point(t+.002f)-r.Point(t-.002f);
                        TransportSprites.Position(this,p,d.Normalized(),.87f);
                        TransportSprites.Train(this,age,j,_age,_light);
                        t-=.004f*20f/Math.Max(1,d.Length());
                    }
                }
            }
        }
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }

    private void DrawFeeder(Vector2[] poly,int age,int index,Rect2 visible,Transform2D camera)
    {
        float length=poly[0].DistanceTo(poly[^1]);
        if(length<100) return;
        float rate=(age==4 ? 90 : age==5 ? 120 : 160)/length;
        float phase=_age*rate+index*1.97f;
        int units=age==5 ? 1 : 2;
        float margin=units==1 ? 10 : 22;
        float along=.5f+(.5f-margin/length)*MathF.Sin(phase);
        for(int j=0;j<units;j++)
        {
            float sample=(along+((units-1)*.5f-j)*20/length)*(poly.Length-1);
            int k=Math.Clamp((int)sample,0,poly.Length-2);
            var p=poly[k].Lerp(poly[k+1],sample-k);
            if(!visible.HasPoint(camera*p)) continue;
            var direction=(poly[k+1]-poly[k]).Normalized();
            if(age==5)
            {
                if(MathF.Cos(phase)<0) direction=-direction;
                p+=new Vector2(-direction.Y,direction.X)*3.7f;
                TransportSprites.Position(this,p,direction,.91f);
                TransportSprites.Car(this,4,_light);
            }
            else
            {
                TransportSprites.Position(this,p,direction,.87f);
                TransportSprites.Train(this,age,j==0 ? 0 : 2,_age,_light);
            }
        }
    }

    private void TransportLine(Vector2[] poly,int age)
    {
        int steps=poly.Length-1;
        DrawPolyline(poly,Sun(age>=6 ? "5096ab" : "665c55"),age==5 ? 19 : 15);
        DrawPolyline(poly,Sun(age==4 ? "876d55" : age==5 ? "586572" : "e7f5fa"),age==5 ? 16 : 12);
        if(age!=5)
        {
            if(age==4)
                for(int i=1;i<steps;i++)
                {
                    var p=poly[i];
                    var arm=(poly[i+1]-poly[i-1]).Normalized().Orthogonal()*6;
                    DrawLine(p-arm,p+arm,Sun("513f31"),2.2f);
                }
            DrawPolyline(poly,Sun(age==4 ? "cdb597":"4abacc"),9);
            DrawPolyline(poly,Sun(age==4 ? "534944":"365768"),5);
            return;
        }
        for(int j=1;j<steps;j+=2) DrawLine(poly[j],poly[j].Lerp(poly[j+1],.8f),Sun("ffe8a0"),1.5f);
    }

    private void DrawBridge(SpanBridge span,int age)
    {
        Vector2 a=span.Start,b=span.End;
        if(a.X>b.X) (a,b)=(b,a);
        Vector2 f=(b-a).Normalized(), near=new(-f.Y,f.X), up=Vector2.Up;
        float length=a.DistanceTo(b);
        if(length<3) return;
        if(age<=0)
        {
            int stones=Math.Max(2,(int)Math.Ceiling(length/10));
            for(int i=0;i<=stones;i++)
            {
                var p=a.Lerp(b,i/(float)stones)+near*Wave(i*.39f)*2.5f;
                DrawCircle(p+new Vector2(1,2),5,Sun("436762"));
                DrawCircle(p,4.6f,Sun(i%2==0 ? "dbcb98" : "c8ac80"));
                DrawLine(p+new Vector2(-3,-2),p+new Vector2(2,-2),Sun("fff1cd"),1.6f);
            }
            return;
        }

        bool timber=age==1,stone=age is 2 or 3,iron=age==4,modern=age==5;
        var crossing=Tracks.Roads[span.Index];
        int theme=_regionTheme[_regionAge[crossing.A]==age ? crossing.A:crossing.B];
        float width=modern ? 13 : timber ? 8 : 10;
        var dark=Sun(timber ? "633723" : stone ? "675950" : iron ? "203341" : "41566a");
        var trim=Sun(timber ? "e3aa60" : stone ? "f7e6bd" : iron ? "a7adb0" : "e1f2f7");
        var bed=Sun(timber ? "bc7844" : stone ? "ccbba1" : iron ? "435362" : modern ? "576573" : "9fcee1");
        var lum=age>=6 ? new Color(age==6 ? "62fcf8" : "ffdd74") : new Color("ffd284");
        if(age==3&&theme==1){bed=Sun("656775");dark=Sun("343344");trim=Sun("dd934d");}
        if(age==3&&theme==2){bed=Sun("deb988");dark=Sun("843b30");trim=Sun("d64e29");}
        void Bar(Vector2 p,Vector2 q,Color c,float w) => DrawLine(p,q,c,w);
        void Dot(Vector2 p,Color c,float w) => DrawRect(new Rect2(p-Vector2.One*w*.5f,Vector2.One*w),c);
        int panels=Math.Max(2,(int)MathF.Round(length/(stone ? 26 : 18)));
        Bar(a+new Vector2(4,8),b+new Vector2(4,8),new Color("143b4e66"),width*2);
        if(stone)
        {
            // Leave the water visible below all three arch segments.
            for(int i=0;i<panels;i++)
            {
                Vector2 p=a.Lerp(b,i/(float)panels)+near*width;
                Vector2 q=p+(b-a)/panels;
                var prev=p-up*13;
                for(int k=1;k<=8;k++)
                {
                    float t=k/8f;
                    var next=p.Lerp(q,t)-up*(13-10*MathF.Sqrt(4*t*(1-t)));
                    Bar(prev,next,dark,7);
                    Bar(prev+up,next+up,trim,4);
                    prev=next;
                }
                Bar(p,p-up*14,dark,7);
                Bar(p+up,p-up*13,bed,4);
            }
        }
        Bar(a-up*2,b-up*2,dark,width*2+4);
        Bar(a,b,bed,width*2);
        if(timber || iron)
        {
            int planks=Math.Max(2,(int)(length/(timber ? 6 : 5)));
            for(int i=0;i<planks;i++)
            {
                var p=a.Lerp(b,i/(float)planks);
                Bar(p-near*width,p+near*width,dark,1.6f);
                Bar(p-near*width+f*1.6f,p+near*width+f*1.6f,trim,1);
            }
        }
        else if(stone)
        {
            for(float x=4;x<length;x+=8)
            {
                var p=a+f*x;
                Bar(p-near*7,p+near*7,Sun("b29d86"),1.2f);
            }
            Bar(a,b,trim,1);
        }
        else if(modern)
        {
            for(float x=0;x<length-6;x+=14) Bar(a+x*f,a+(x+6)*f,Sun("ffe398"),1.7f);
        }
        if(iron || age>=6)
        {
            Bar(a-near*4,b-near*4,trim,2);
            Bar(a+near*4,b+near*4,trim,2);
            if(age>=6) Bar(a,b,lum,1.5f);
        }
        for(int side=-1;side<=1;side+=2)
        {
            var x=a+near*width*side;
            var y=b+near*width*side;
            Bar(x,y,dark,3.4f);
            Bar(x+up*2,y+up*2,trim,2);
            for(int i=0;i<=panels;i++)
            {
                var p=x.Lerp(y,i/(float)panels);
                bool corner=i==0 || i==panels;
                float height=corner && age==3 ? 19 : corner ? 11 : 6;
                Bar(p,p+up*height,dark,3.6f);
                Bar(p+up,p+up*height,trim,1.6f);
                if(corner && age==3)
                {
                    DrawRect(new Rect2(p+new Vector2(-5,-17),10,17),bed);
                    DrawRect(new Rect2(p+new Vector2(-5,-17),3,17),dark);
                    if(theme==0)
                    {
                        DrawColoredPolygon([p+new Vector2(-7,-16),p+up*28,p+new Vector2(7,-16)],Sun("ae4237"));
                        Bar(p+up*12,p+up*8,dark,2);
                        Bar(p+up*26,p+up*34,dark,1);
                        DrawRect(new Rect2(p+new Vector2(0,-34),7,4),Sun("e75439"));
                    }
                    else if(theme==1)
                    {
                        Bar(p+new Vector2(-6,-17),p+new Vector2(6,-17),dark,4);
                        Dot(p+up*21,Sun("ff7822"),6);
                        Dot(p+up*23,lum,3);
                    }
                    else
                    {
                        var tile=Sun("155963");
                        DrawColoredPolygon([p+new Vector2(-8,-16),p+up*24,p+new Vector2(8,-16)],tile);
                        Bar(p+new Vector2(-9,-17),p+new Vector2(9,-17),tile,2.6f);
                        Dot(p+up*12,new Color("ff6639"),5);
                        Dot(p+up*24,lum,2.5f);
                    }
                }
                else if(corner)
                {
                    Dot(p+up*height,lum,4);
                    if(_light<.78f) LightPost(p+up*height);
                }
                if(iron && !corner)
                {
                    var top=p+up*(side<0 ? 20:10);
                    var neighbor=(y-x)/panels;
                    Bar(p,top,dark,3);
                    if(i>1) Bar(top-neighbor,top,dark,3);
                    Bar(p-neighbor,top,trim,1.6f);
                    Bar(top,p+neighbor,dark,2.5f);
                }
            }
            if(timber || stone) Bar(x+up*5,y+up*5,trim,1.7f);
            if(age>=6)
            {
                var anchor=x.Lerp(y,side<0 ? .3f : .73f);
                var high=anchor+up*(age==6 ? 36 : 43)+f*5;
                for(int j=1;j<=7;j++)
                    Bar(high,x.Lerp(y,j*.125f),trim,1.1f);
                Bar(anchor,high,dark,6);
                Bar(anchor,high,trim,4);
                Bar(x+up*4,y+up*4,lum,1.9f);
                Dot(high,lum,4.5f);
            }
        }
    }
}
