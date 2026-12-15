using Godot;
using System;
using System.Runtime.CompilerServices;

public partial class VistaVillage
{
    // Combine consecutive silhouettes across rotated buildings and walkers.
    // Only the local transform is baked into the vertices. The canvas still
    // applies its own camera transform. No depth, tint or simulation changes.
    private Transform2D _pen=Transform2D.Identity;
    private void EnterNative()
    {
        Submit();
        if(_pen!=Transform2D.Identity)DrawSetTransformMatrix(_pen);
    }
    private void ExitNative()
    {
        if(_pen!=Transform2D.Identity)DrawSetTransformMatrix(Transform2D.Identity);
    }
    private readonly Vector2[] _points = new Vector2[8192];
    private readonly Color[] _pigments = new Color[8192];
    private readonly int[] _indices = new int[8192 * 3];
    private int _vertices, _elements;

    private void Submit()
    {
        if (_elements == 0) { _vertices = 0; return; }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _indices.AsSpan(0, _elements),
            _points.AsSpan(0, _vertices), _pigments.AsSpan(0, _vertices), default, default, default, default, -1);
        _elements = _vertices = 0;
    }

    // Inlined scalar math avoids nested temporary transforms on the mono
    // path. The overwhelmingly common case is an unrotated local basis.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Vector2 Vertex(Vector2 p)
    {
        Vector2 result;
        result.X=p.X*_pen.X.X+p.Y*_pen.Y.X+_pen.Origin.X;
        result.Y=p.X*_pen.X.Y+p.Y*_pen.Y.Y+_pen.Origin.Y;
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
    {
        if (_vertices + 4 > _points.Length) Submit();
        int v = _vertices, i = _elements;
        _points[v] = Vertex(a); _points[v+1] = Vertex(b); _points[v+2] = Vertex(c); _points[v+3] = Vertex(d);
        _pigments[v] = _pigments[v+1] = _pigments[v+2] = _pigments[v+3] = tint;
        _indices[i] = v; _indices[i+1] = v+1; _indices[i+2] = v+2;
        _indices[i+3] = v; _indices[i+4] = v+2; _indices[i+5] = v+3;
        _vertices += 4; _elements += 6;
    }

    private void DrawRect(Rect2 rect,Color tint)
    {
        var a = rect.Position;
        var c = rect.End;
        Quad(a, new(c.X,a.Y), c, new(a.X,c.Y), tint);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void DrawLine(Vector2 a,Vector2 b,Color tint,float width)
    {
        float x=b.X-a.X,y=b.Y-a.Y;
        float length=MathF.Sqrt(x*x+y*y);
        if(length==0)return;
        float half=width*.5f,dx=y/length*half,dy=-x/length*half;
        Quad(new(a.X-dx,a.Y-dy),new(b.X-dx,b.Y-dy),new(b.X+dx,b.Y+dy),new(a.X+dx,a.Y+dy),tint);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BatchPolygon(ReadOnlySpan<Vector2> points, Color tint,bool fan=false)
    {
        if (points.Length < 3) return;
        if (points.Length > _points.Length)
        {
            EnterNative();
            base.DrawColoredPolygon(points, tint, default, null);
            ExitNative();
            return;
        }
        if (_vertices + points.Length > _points.Length) Submit();
        // Fan only strictly convex outlines. Concave roofs use Godot triangulation.
        bool convex = true;
        float px=points[^1].X-points[^2].X,py=points[^1].Y-points[^2].Y;
        int turn = 0;
        if(!fan)for (int i=0; i<points.Length; i++)
        {
            var from=i==0?points[^1]:points[i-1];
            float x=points[i].X-from.X,y=points[i].Y-from.Y;
            int sign = Math.Sign(px*y-py*x);
            if (sign == 0 || (turn!=0 && sign!=turn)) { convex=false; break; }
            turn=sign;
            px=x;py=y;
        }
        if (convex)
        {
            for (int k=2; k<points.Length; k++)
            {
                _indices[_elements++] = _vertices;
                _indices[_elements++] = _vertices+k-1;
                _indices[_elements++] = _vertices+k;
            }
        }
        else
        {
            var triangles = Geometry2D.TriangulatePolygon(points);
            if (triangles.Length == 0) return;
            foreach (var index in triangles)
                _indices[_elements++] = _vertices + index;
        }
        for(int k=0;k<points.Length;k++)_points[_vertices+k]=Vertex(points[k]);
        _pigments.AsSpan(_vertices,points.Length).Fill(tint);
        _vertices += points.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private new void DrawCircle(Vector2 center,float radius,Color tint)
    {
        const int count=64;
        if(_vertices+count>_points.Length)Submit();
        int v=_vertices;
        for(int i=0;i<count;i++)
        {
            var rim=CircleRim[i];
            _points[v+i]=Vertex(new Vector2(center.X+rim.X*radius,center.Y+rim.Y*radius));
            _pigments[v+i]=tint;
            if(i<2)continue;
            _indices[_elements++]=v;
            _indices[_elements++]=v+i-1;
            _indices[_elements++]=v+i;
        }
        _vertices+=count;
    }
    private static readonly Vector2[] CircleRim=Array.ConvertAll(
        System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Range(0,64)),i=>Vector2.FromAngle(Mathf.Tau*i/64));
    private void DrawArc(Vector2 center,float radius,float start,float end,int count,Color tint,float width)
    {
        EnterNative();
        base.DrawArc(center,radius,start,end,count,tint,width);
        ExitNative();
    }
    private void DrawPolyline(Vector2[] path, Color tint, float width)
    {
        EnterNative();
        base.DrawPolyline(path,tint,width);
        ExitNative();
    }
    private new void DrawSetTransform(Vector2 pos,float angle,Vector2? scale)
    {
        Vector2 axis=Vector2.FromAngle(angle),size=scale??Vector2.One;
        _pen=new(axis*size.X,new Vector2(-axis.Y,axis.X)*size.Y,pos);
    }
}
