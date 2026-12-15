using System;
using System.Collections.Generic;
using Godot;

public partial class VistaLand
{
    // Parallel RGB material atlases. The spare byte stores depth or a surface family, never opacity.
    private sealed partial class Painter
    {
        public readonly byte[] Bed = new byte[4*W*H], Sky = new byte[4*256*256];
        public byte[] Art { get; private set; } = new byte[4*W*H];
        public readonly List<SpanBridge> Bridges = [];
        public Vector2 PierLamp;
        private readonly float[] river = new float[W*H];
        private readonly float[] clearance = new float[W*H];
        private readonly byte[] reserved = new byte[W*H];
        private readonly Random dice = new(327201);
        private const byte Grass=240, Beach=185, Rock=135;
        private const byte Path=36, Spur=56, Pier=75, Brush=95, Wood=130, Crag=170, Snow=205, Fixed=242;
        private static int U(float x) => (int)MathF.Round(x/Unit);
        private static float Sq(float f) => f*f;
        private static float Mix(float a,float b,float t) => a+(b-a)*t;
        private static float Fade(float x) => x*x*(3-2*x);
        private static float Smooth(float low,float high,float x) => Fade(Math.Clamp((x-low)/(high-low),0,1));
        private static float Hash(int x, int y)
        {
            uint n = unchecked((uint)x*0x9E3779B1u+(uint)y*0x8DA6B343u);
            n ^= n>>16;
            n = unchecked(n*0x85EBCA6Bu);
            n ^= n>>13;
            return (n&65535)*(1f/65535f);
        }
        private static float Noise(float x,float y,int mask=0x7fffffff)
        {
            int i=(int)MathF.Floor(x),j=(int)MathF.Floor(y);
            float u=Fade(x-i),v=Fade(y-j);
            int a=i&mask,b=(i+1)&mask,c=j&mask,d=(j+1)&mask;
            return Mix(Mix(Hash(a,c),Hash(b,c),u),Mix(Hash(a,d),Hash(b,d),u),v);
        }
        private static void Ink(byte[] a,int o,int color,int family,int shift=0)
        {
            a[o]=(byte)Math.Clamp((color>>16)+shift,0,255);
            a[o+1]=(byte)Math.Clamp(((color>>8)&255)+shift,0,255);
            a[o+2]=(byte)Math.Clamp((color&255)+shift,0,255);
            a[o+3]=(byte)family;
        }
        private void Pixel(int x,int y,int color,byte kind,int add=0)
        {
            if((uint)x>=W || (uint)y>=H)return;
            int n=y*W+x;
            // Preserve the original face behind each tree. Removing a tree for a
            // portal must expose the same ridge, without cutting a hole down to grass.
            if(kind!=Crag && kind!=Snow && Art[4*n+3] is Crag or Snow)
                _exposures.Add(new(n,Art[4*n],Art[4*n+1],Art[4*n+2]));
            _grove[n]=kind==Wood?_treeId:(ushort)0;
            Ink(Art,n*4,color,kind,add);
        }
        private void Oval(int x,int y,int rx,int ry,int color,byte kind,int add=0)
        {
            for(int j=-ry;j<=ry;j++)
            {
                int v=(int)(Math.Sqrt(1-Sq(j/(ry+.25f)))*rx+.2f);
                for(int i=-v;i<=v;i++) Pixel(x+i,y+j,color,kind,add);
            }
        }
        private void Stroke(float x,float y,float dx,float dy,int color,byte kind,int wide=0)
        {
            int len=(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dy)))+1;
            for(int i=0;i<=len;i++)
            {
                int a=(int)MathF.Round(x+dx*i/len), b=(int)MathF.Round(y+dy*i/len);
                if(wide>0) Oval(a,b,wide,wide,color,kind);
                else Pixel(a,b,color,kind);
            }
        }

        public void Bake()
        {
            for(int y=0;y<256;y++)
            for(int x=0;x<256;x++)
            {
                float n=.52f*Noise(x/64f,y/64f,3)+.27f*Noise(x/32f,y/32f,7)
                        +.14f*Noise(x/16f,y/16f,15)+.07f*Noise(x/8f,y/8f,31);
                int off=(y*256+x)*4;
                Sky[off]=(byte)(255*n);
                Sky[off+1]=(byte)(255*Noise(x/9f,y/5f));
                Sky[off+2]=(byte)(255*Hash(x,y));
                Sky[off+3]=255;
            }
            Array.Fill(river,999f);
            Array.Fill(clearance,-999f);
            Waterway(new(1088,319),new(985,430),new(1190,423),new(1095,540),14,23);
            Waterway(new(1095,540),new(1045,616),new(1150,701),new(962,747),23,24);
            Waterway(new(962,747),new(865,782),new(831,730),new(730,791),24,37);
            Waterway(new(730,791),new(612,857),new(523,712),new(404,728),37,64);
            Waterway(new(1641,342),new(1610,450),new(1833,496),new(1737,656),9,17);
            Waterway(new(1737,656),new(1610,760),new(1899,889),new(1744,1140),17,23);
            Waterway(new(1744,1140),new(1743,1240),new(1775,1401),new(1670,1440),23,40);
            Waterway(new(1720,675),new(1891,633),new(2122,589),new(2207,662),15,40);
            Waterway(new(1034,1013),new(1038,1164),new(637,941),new(398,1008),9,29);
            Pool(1088,344,57,35);
            Pool(1722,653,56,49);
            Pool(1743,995,128,46);
            foreach(Vector2 point in Sites)
                Exclude(point,190,127);
            for(int y=0;y<H;y++) PaintStrip(y);
            Decorate();
            Roads(0,1,Path);
            Roads(0,4,Path);
            Roads(1,4,Spur);
            Dock();
            RiparianPlants();
            Grove();
            Mountains();
            PlanOutskirts();
        }

        private void Exclude(Vector2 position, float width, float height)
        {
            int x0=U(position.X), y0=U(position.Y), w=U(width), h=U(height);
            for(int y=-h-45;y<=h+45;y++)
            {
                if((uint)(y0+y)>=H) continue;
                for(int x=x0-w-67;x<=x0+w+67;x++)
                {
                    if((uint)x>=W) continue;
                    int n=(y0+y)*W+x;
                    float range=MathF.Sqrt(Sq((x-x0)/(float)w)+Sq(y/(float)h));
                    if(range<1) reserved[n]=1;
                    clearance[n]=MathF.Max(clearance[n],8+(1-range)*126);
                }
            }
        }
        private void Pool(float sx,float sy,float rw,float rh)
        {
            int x0=U(sx), y0=U(sy);
            int w=U(rw)+22,h=U(rh)+22;
            for(int y=y0-h;y<=y0+h;y++)
            for(int x=x0-w;x<=x0+w;x++)
            {
                if((uint)x>=W || (uint)y>=H) continue;
                int n=y*W+x;
                float distance=(MathF.Sqrt(Sq((x-x0)*Unit/rw)+Sq((y-y0)*Unit/rh))-1)*rh;
                river[n]=Math.Min(river[n],distance);
            }
        }
        private void Waterway(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float width,float end)
        {
            for(int i=0;i<=200;i++)
            {
                float t=i/200f;
                var p=a.BezierInterpolate(b,c,d,t);
                float w=Mix(width,end,t);
                Pool(p.X,p.Y,w,w*.93f);
            }
        }

        private void PaintStrip(int y)
        {
            float v=y*Unit;
            float west=324+188*Smooth(401,630,v)-171*Smooth(770,948,v)+85*MathF.Cos(v*.021f)+18*MathF.Sin(v*.064f);
            west+=Math.Max(0,343-v)*.74f+Math.Max(0,v-1200)*.54f;
            float east=2220+65*MathF.Cos(v*.024f)+23*MathF.Sin(v*.04f)-Math.Max(0,v-1180)*.58f-Math.Max(0,322-v)*.9f;
            for(int x=0;x<W;x++)
            {
                float u=x*Unit;
                int index=y*W+x;
                float broad=Noise(x*.0091f,y*.0124f);
                float middle=Noise(x*.032f+2,y*.047f);
                float fine=Noise(x*.123f,y*.152f);
                float grain=Hash(x,y);
                float edges=(broad-.5f)*90+(middle-.5f)*33+(fine-.5f)*13+(grain-.5f)*3;
                float lat = Math.Min(v-95,1404-v);
                float dist=Math.Min(Math.Min(u-west,east-u),lat)+edges;
                float inset=Smooth(15,155,Math.Min(x,W-x))*Smooth(7,94,Math.Min(y,H-y));
                float depthNoise=Noise(x*.035f,y*.015f);
                // A few raised outcrops in the lee of the headland.
                if(u<590)
                {
                    float islet= Math.Min(MathF.Sqrt(Sq(u-448)+Sq((v-565)*1.6f))-31,
                                          MathF.Sqrt(Sq(u-540)+Sq((v-510)*1.7f))-26);
                    islet=Math.Min(islet,MathF.Sqrt(Sq(u-210)+Sq((v-851)*1.6f))-73);
                    dist=Math.Max(dist,-islet+(fine-.5f)*8+(middle-.5f)*24);
                }
                bool stream = river[index]<dist;
                if (stream) dist=river[index]+(middle-.5f)*9+(fine-.5f)*6;
                dist=Math.Max(dist,clearance[index]+(middle-.5f)*9+(fine-.5f)*5);
                if(dist<0)
                {
                    _freshwater[index]=stream;
                    float deep=-dist+(fine-.5f)*2+(middle-.5f)*4;
                    float blue=stream?deep*1.5f:deep;
                    float cap=(grain-.5f)*2;
                    int tint= blue<2+cap?0xe8fbd8:blue<5+cap?0x91e9cf:blue<11+cap?0x51cbbb:
                        blue<17+cap?0x2bb3af:blue<25?0x20a6ad:blue<35?0x1f95a8:
                        blue<55?0x2089a2:blue<86?0x1a7595:blue<124?0x196488:0x185881;
                    float grade=((broad-.5f)*10+(middle-.5f)*7+(depthNoise-.5f)*8)*inset;
                    Ink(Bed,index*4,tint,Math.Min(110,1+(int)(blue*.74f)),(int)grade);
                    continue;
                }
                bool cliff=Noise(x*.012f-35,y*.012f)>.58f && !stream && v<580;
                float shore=stream?5:cliff?13:12+(middle-.5f)*14;
                if(dist<shore)
                {
                    int stone=dist<3?0x425972:dist<6?0x736856:dist<10?0x947d5f:0xc2a57a;
                    int sand=dist<3?0xe2b875:dist<5?0xf0cc89:dist<8?0xefdb9f:0xdccd81;
                    Ink(Bed,index*4,cliff?stone:sand,cliff?Rock:Beach,(int)((grain-.5f)*12));
                    continue;
                }
                float h=broad*.54f+middle*.29f+fine*.11f+grain*.06f;
                int grass= h<.26f?0x719955:h<.36f?0x86a958:h<.47f?0x98b85f:h<.59f?0xa5bf63:
                           h<.69f?0xafc469:h<.78f?0xb8c871:0xc2cd74;
                if (dist<shore+3) grass=0x91a348;
                if (stream && dist<shore+11 && grain>.22f) grass=0x7ca34f;
                Ink(Bed,index*4,grass,Grass,(int)((h-.5f)*9));
            }
        }

        private void Roads(int a,int b,byte family)
        {
            var pts = new Vector2[480];
            int first=-1,last=-1;
            for(int i=0;i<pts.Length;i++)
            {
                var p=Route(a,b,i/(pts.Length-1f))/Unit;
                pts[i]=p;
                int x=(int)p.X,y=(int)p.Y;
                if(family<Path && Bed[(y*W+x)*4+3]<120)
                {
                    if(first<0) first=i;
                    last=i;
                }
                if(first>=0 && (i-last>20 || i==pts.Length-1))
                {
                    // Save each continuous crossing separately; even the shorelines are shared by all eras.
                    int from=Math.Max(0,first-9),to=Math.Min(i,last+9);
                    Bridges.Add(new(family-1,pts[from]*Unit,pts[to]*Unit,from/(pts.Length-1f),to/(pts.Length-1f)));
                    first=-1;
                }
                if(family<Path)continue;
                for(int j=-13;j<=13;j++)
                for(int k=-12;k<=12;k++)
                    reserved[(y+j)*W+x+k]=1;
            }
            bool spur=family==Spur;
            foreach(var p in pts) Oval((int)p.X,(int)p.Y,spur?3:5,spur?3:4,0xaa9554,family);
            foreach(var p in pts)
                Oval((int)p.X,(int)p.Y,spur?2:4,spur?2:3,spur?0xbca567:0xd9b674,family);
            for(int i=1;i<pts.Length;i+=2)
            {
                var p=pts[i];
                int x=(int)p.X,y=(int)p.Y;
                if(!spur && i%8<5) Pixel(x+1,y,0xefce8b,family);
                Pixel(x+dice.Next(-3,4),y+dice.Next(-2,3),dice.Next(2)==0?0xc7a166:0xe9c280,family);
            }
        }
        private void Dock()
        {
            int y=U(625);
            int x=U(618);
            while(x>U(490) && Bed[(y*W+x)*4+3]>=120) x--;
            while(x<U(676) && Bed[(y*W+x)*4+3]<120) x++;
            int a=x-48;
            PierLamp=new Vector2(a-8,y-23)*Unit;
            for(int i=x;i<U(740);i++)
            {
                Oval(i,y-(i-x)/11,3,2,0xd1ac67,Pier);
                for(int j=-8;j<=17;j++) reserved[(y+j)*W+i]=1;
            }
            for(int i=a-8;i<=x+5;i++)
            {
                bool landing=i<=a+4;
                int top=landing?-18:-5, bottom=landing?16:5;
                for(int j=top;j<=bottom+5;j++)
                {
                    if(j>bottom+2 && Bed[((y+j)*W+i)*4+3]>=120) continue;
                    int grain=landing?j+20:i;
                    int plank=(grain%4) switch { 0=>0x8a542e,1=>0xecaf67,_=>0xc8864c };
                    int color=j==top?0x683b2c:j==bottom?0xf7be78:j>bottom+2?0x1a6a73:j>bottom?0x634031:plank;
                    Pixel(i,y+j,color,Pier,(int)(Hash(grain/4,8)*17+Hash(i,j)*5)-12);
                    reserved[(y+j)*W+i]=1;
                }
                if((i-a+8)%12!=0)continue;
                foreach(int side in new[]{top,bottom})
                {
                    Stroke(i,y+side+2,0,-7,0x603c2c,Pier,1);
                    Stroke(i-1,y+side+1,0,-5,0xa06e3b,Pier);
                    Stroke(i-1,y+side-5,2,0,0xffcc87,Pier);
                }
            }
            // Two ringed barrels and a dinghy tied up at the lee side of the jetty.
            for(int j=0;j<2;j++)
            {
                int cx=a-4+6*j,cy=y-8-2*j;
                Oval(cx,cy,3,3,0x673b29,Pier);
                Oval(cx,cy-2,3,3,0x9c5d35,Pier);
                Stroke(cx-2,cy,4,0,0x5b4440,Pier);
                Oval(cx,cy-4,3,1,0xf3c479,Pier);
                Oval(cx,cy-4,1,0,0xb67945,Pier);
            }
            int sx=a+17,sy=y+13;
            Oval(sx+2,sy+3,11,3,0x165969,Pier);
            Oval(sx,sy+1,11,4,0x59352f,Pier);
            Oval(sx,sy,11,3,0xf7bc76,Pier);
            Oval(sx,sy,9,2,0x8a4e2d,Pier);
            Stroke(sx-5,sy-2,0,4,0xd59848,Pier);
            Stroke(sx+4,sy-2,0,4,0xd59848,Pier);
            Stroke(sx-2,sy-4,3,9,0xffdf91,Pier);
            Stroke(sx-9,sy-1,-3,-6,0xf0c481,Pier);
            Stroke(sx-9,sy+6,8,0,0x7fe0d8,Pier);
        }
    }
}
