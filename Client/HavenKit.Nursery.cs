using Godot;
using System;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private void Cushion(Vector3 centre,Vector3 radius,Color paint,bool dome=false)
        {
            // A closed ellipsoid or its upper half with an equatorial seal.
            int first=_positions.Count;
            int n=Fine?16:Mid?10:6;
            int segments=Fine?30:Mid?18:12;
            int from=dome?n/2:0;
            if(dome)Sweep(0,0,0,1,paint,segments);
            for(int i=from;i<n;i++)
            {
                float a=Mathf.Pi*i/n,b=Mathf.Pi*(i+1)/n;
                Sweep(-Mathf.Cos(a),i==0?0:Mathf.Sin(a),-Mathf.Cos(b),i==n-1?0:Mathf.Sin(b),paint,segments);
            }
            for(int i=first;i<_positions.Count;i++)
            {
                _positions[i]=centre+_positions[i]*radius;
                _normals[i]=(_normals[i]/radius).Normalized();
            }
        }
        private void Nursery(int style)
        {
            var apricot=new Color("ee8554");var blush=new Color("ff9170");
            var quilt=new Color("faad66");var face=new Color("ffcb9b");
            var hair=new Color("612f2c");var peach=new Color("ffd498",.24f);
            // The carrier remains attached to the floor. The child is
            // reclined under a separate, convex transparent pressure shell.
            for(int s=-1;s<=1;s+=2)
            {
                Box(new(s*.086f,.009f,0),new(.039f,.018f,.154f),AlloyBlue);
                Beam(new(s*.086f,.017f,.059f),new(s*.062f,.085f,0),.025f,Ivory);
                Beam(new(s*.086f,.017f,-.059f),new(s*.062f,.085f,0),.025f,Alloy);
            }
            Cushion(new(0,.083f,0),new(.156f,.048f,.1f),WorksPaint(style));
            Cushion(new(0,.105f,0),new(.178f,.043f,.116f),Ivory);
            Cushion(new(0,.124f,0),new(.175f,.014f,.114f),AlloyBlue);
            Cushion(new(0,.134f,0),new(.165f,.014f,.103f),quilt);
            Box(new(0,.091f,.112f),new(.102f,.029f,.014f),Ink);
            for(int i=-2;i<=2;i++)Box(new(.018f*i,.091f,.12f),new(.012f,.009f,.005f),i==0?SeaLight:peach);
            var axis=new Basis(Vector3.Right,-.67f);
            var head=new Vector3(-.071f,.178f,0);
            Cushion(head+new Vector3(-.017f,-.012f,0),new(.061f,.033f,.062f),Ivory);
            Cushion(new(.045f,.169f,0),new(.094f,.037f,.062f),apricot);
            Cushion(new(.049f,.181f,0),new(.078f,.027f,.057f),quilt);
            Mount(head,axis,1,()=>
            {
                Cushion(Vector3.Zero,new(.048f,.047f,.046f),face);
                Cushion(new(-.005f,.028f,-.01f),new(.047f,.023f,.043f),hair);
                for(int s=-1;s<=1;s+=2)
                {
                    Cushion(new(s*.045f,.001f,0),new(.009f,.013f,.011f),blush);
                    Cushion(new(s*.025f,-.013f,.037f),new(.009f,.005f,.003f),blush);
                    var eye=new Vector3(s*.017f,.002f,.0437f);
                    Beam(eye+new Vector3(-.007f,.001f,.001f*s),eye+Vector3.Down*.002f,.0027f,hair);
                    Beam(eye+Vector3.Down*.002f,eye+new Vector3(.007f,.001f,-.001f*s),.0027f,hair);
                }
                Cushion(new(0,-.008f,.045f),new(.004f,.004f,.003f),blush);
                Cushion(new(0,-.019f,.042f),new(.006f,.002f,.0018f),hair);
                Cushion(new(-.015f,.029f,.033f),new(.014f,.012f,.008f),hair);
            });
            for(int i=-1;i<=1;i+=2)
            {
                Cushion(new(.002f,.188f,.041f*i),new(.021f,.018f,.016f),Ivory);
                Cushion(new(-.017f,.194f,.042f*i),new(.014f,.013f,.013f),face);
                Beam(new(.009f,.202f,.042f*i),new(.043f,.21f,0),.008f,Ivory);
            }
        }
    }
}

