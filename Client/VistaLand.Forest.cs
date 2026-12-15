using System;
using Godot;

public partial class VistaLand
{
    private sealed partial class Painter
    {
        private void Decorate()
        {
            for(int i=0;i<49600;i++)
            {
                int x=dice.Next(5,W-6), y=dice.Next(9,H-5);
                int n=y*W+x;
                byte family=Bed[n*4+3];
                if(family == Grass)
                {
                    if(dice.Next(8)==0)
                    {
                        bool bloom=Noise(x*.031f,y*.049f)>.58f;
                        int bright=bloom ? (dice.Next(3)==0 ? 0xffd462 : 0xfff4bf) : 0xc2d074;
                        Pixel(x,y,0x77994e,Brush);
                        Pixel(x+1,y-1,bright,Brush);
                        Pixel(x+2,y,0x7c9c51,Brush);
                        Pixel(x-1,y-1,0xc1ce68,Brush);
                        if(bloom) Pixel(x+3,y-2,bright,Brush);
                    }
                    else
                    {
                        int half=dice.Next(1,4);
                        Stroke(x,y,half,0,dice.Next(4)==0?0xc1d572:0x8caf55,Brush);
                        if(half>1) Pixel(x+1,y-1,0xcfdb77,Brush);
                    }
                }
                else if(family == Beach && dice.Next(3)==0)
                    Oval(x,y,dice.Next(1,3),0,0xbb985d,Fixed);
                else if(family is >7 and <19 && dice.Next(13)==0)
                    Boulder(x,y,dice.Next(2,5),true);
            }
            for(int i=0;i<540;i++)
            {
                int x=dice.Next(20,W-20),y=dice.Next(30,H-20);
                int n=y*W+x;
                if(Bed[n*4+3]!=Grass || reserved[n]!=0) continue;
                for(int k=0;k<dice.Next(2,6);k++) Boulder(x+dice.Next(-9,10),y+dice.Next(-3,5),dice.Next(2,7),false);
            }
        }

        private void Boulder(int x,int y,int r,bool shore)
        {
            Oval(x+1,y+1,r+1,r/2,shore?0x418e96:0x71884b,Fixed);
            Oval(x,y-r/3,r,r*2/3,0x5b6670,Fixed);
            Oval(x-1,y-r/2,r-1,r/2,0x98a19a,Fixed);
            Stroke(x-r*.7f,y-r*.71f,r*.8f,0,0xced2ba,Fixed);
            if(shore) Stroke(x-r,y+2,r,0,0xb5edda,Fixed);
        }

        private void Grove()
        {
            for(int row=25;row<H-6;row+=7)
            for(int column=13;column<W-14;column+=9)
            {
                int x = column+dice.Next(-4,5), y=row+dice.Next(-3,4);
                int n=y*W+x;
                if(Bed[n*4+3]!=Grass || reserved[n]!=0 || reserved[n-W*12]!=0) continue;
                float moisture=Noise(x*.0103f+19,y*.0174f)*.5f+Noise(x*.025f,y*.039f)*.28f+Noise(x*.077f,y*.108f)*.22f;
                float margin=.451f+dice.NextSingle()*.197f;
                if(moisture<margin && dice.Next(57)!=0) continue;
                float height = .58f+.61f*dice.NextSingle();
                bool pine = Noise(x*.017f+14,y*.022f)<.39f || y<241;
                bool fall = !pine && Noise(x*.033f,y*.028f+4)>.735f;
                Tree(x,y,height,pine,fall);
            }
        }

        private void RiparianPlants()
        {
            // Reeds, a few cattail heads, and small rafts of water lilies only on the sheltered banks.
            var r = new Random(151904);
            for(int i=0;i<34000;i++)
            {
                int x=r.Next(18,W-18),y=r.Next(22,H-15), n=y*W+x;
                if(reserved[n]!=0 || river[n]>11 || river[n]<-11 || Art[n*4+3]>=Path) continue;
                if(Noise(x*.044f,y*.063f)<.39f) continue;
                int d=Bed[n*4+3];
                if(d>5 && d<16)
                {
                    if(r.Next(3)>0) continue;
                    for(int j=0;j<r.Next(3,7);j++)
                    {
                        int u=x+r.Next(-7,8),v=y+r.Next(-4,5);
                        int depth=Bed[(v*W+u)*4+3];
                        if(depth<4 || depth>22)continue;
                        Oval(u,v+1,2,1,0x267a79,Brush);
                        Oval(u,v,2,1,0x6fae58,Brush);
                        Pixel(u-1,v-1,0xc0d76c,Brush);
                        if(j!=0)continue;
                        Pixel(u,v,0xff957c,Brush);
                        Stroke(u-1,v-1,2,0,0xffdac0,Brush);
                    }
                }
                else if(d==Beach || d==Grass)
                {
                    int seeds=r.Next(4,10);
                    for(int j=0;j<seeds;j++)
                    {
                        int u=x+r.Next(-6,7), v=y+r.Next(-2,3), h=r.Next(3,8), lean=r.Next(-2,3);
                        Stroke(u-1,v+1,3,0,0x52764a,Brush);
                        Stroke(u,v,lean,-h,0x48794a,Brush);
                        Stroke(u-1,v,lean-1,2-h,0x92ab4b,Brush);
                        Pixel(u+lean-1,v+2-h,0xd5d665,Brush);
                        if(h==7) Stroke(u+lean,v-h,0,1,0xa96334,Brush);
                    }
                }
            }
        }

        private void Tree(int x,int y,float s,bool pine,bool gold)
        {
            _treeId++;
            _roots.Add(new Vector2(x,y)*Unit);
            int w=(int)(s*(pine?6:7))+1;
            int trunk=(int)(s*4)+1;
            int shade=dice.Next(-13,9);
            int rim=gold?0x906439:pine?0x174b43:0x225940;
            int dim=gold?0xb87732:pine?0x226955:0x357947;
            int mid=gold?0xdca13e:pine?0x338c64:0x59974b;
            int sun=gold?0xf4c752:pine?0x58a863:0x7db84c;
            int tip=gold?0xffdd76:pine?0x9ac95e:0xabcc5e;
            Oval(x+w/2+2,y+1,w+1,w/3+1,0x668b47,Wood,shade);
            Oval(x+2,y,w-1,w/3,0x465e38,Wood,shade);
            Stroke(x,y-1,0,-trunk-2,0x65432c,Wood,1);
            Stroke(x-1,y-1,0,-trunk-2,0xad8048,Wood);
            if(pine)
            {
                int height=(int)(s*23);
                for(int tier=0;tier<4;tier++)
                {
                    int bottom=y-trunk-(int)(tier*s*3.7f);
                    int size=Math.Max(2,w-tier);
                    int top=tier==3?y-height:bottom-size*2;
                    // Irregular tufts break up the outline and cast their own shadow on the tier below.
                    for(int i=-size;i<=size;i++)
                    {
                        float extent=Math.Abs(i)/(size+.25f);
                        int tipY=top+(int)((bottom-top)*MathF.Pow(extent, .78f))-(i==-1?1:0);
                        int baseY=bottom+(int)(1.8f*Hash(x+i,bottom))-Math.Abs(i)%2;
                        for(int j=tipY;j<=baseY;j++)
                        {
                            float f=Hash(x+i,j);
                            int col=i>=2?dim:i>=0?mid:f<.36f?mid:sun;
                            if(j==baseY) col=rim;
                            else if(j==baseY-1) col=i<0?dim:rim;
                            else if(j==tipY) col=i<=0?tip:mid;
                            else if(i<=0 && f>.84f) col=tip;
                            else if(i>=2 && f>.85f) col=mid;
                            Pixel(x+i,j,col,Wood,shade);
                        }
                    }
                }
                return;
            }
            int center=y-trunk-w+1;
            Oval(x,center,w,w,rim,Wood,shade);
            Oval(x+1,center-1,w-1,w-1,dim,Wood,shade);
            Oval(x-w/2,center+1,w*2/3,w*2/3,dim,Wood,shade);
            Oval(x+w/2,center-1,w*2/3,w*2/3,dim,Wood,shade);
            Oval(x,center-w/2,w*3/4+1,w*2/3,mid,Wood,shade);
            Oval(x-w/2,center-1,w*2/3,w/2+1,mid,Wood,shade);
            Oval(x-w/4,center-w/2,w*2/3,w/2+1,sun,Wood,shade);
            Oval(x-w*2/3,center-1,w/3+1,w/3,sun,Wood,shade);
            Oval(x-w/2,center-w*3/4,w/3,w/4,tip,Wood,shade);
            int patches = w+4;
            for(int k=0;k<patches;k++)
            {
                int dx=dice.Next(-w,w+1), dy=dice.Next(-w,w);
                if(dx*dx+dy*dy>w*w) continue;
                int col=(dx+dy) switch { < -4 => tip, <0 => sun, <5 => mid, _ => dim };
                Pixel(x+dx,center+dy,col,Wood,shade);
                if(k%2==1) Pixel(x+dx+1,center+dy,col,Wood,shade);
            }
        }

        private void Mountains()
        {
            // Overlapping summits enclose the river catchment. Lower elevations carry scattered firs.
            Peak(816,456,145,102,.22f);
            Peak(935,430,186,166,.45f);
            Peak(997,453,144,95,.29f);
            Peak(708,464,141,98,.17f);
            Peak(1196,379,142,100,.24f);
            Peak(1306,382,194,147,.33f);
            Peak(1599,360,157,151,.38f);
            Peak(1490,378,237,188,.48f);
            Peak(1390,385,111,85,.26f);
            Peak(1730,488,118,112,.32f);
            Peak(1811,623,169,92,.16f);
            Peak(1610,712,140,96,.18f);
            Peak(1553,716,101,69,.14f);
            Peak(1356,1073,213,134,.26f);
            Peak(1463,1102,175,129,.2f);
            Peak(1635,1128,215,161,.4f);
            Peak(808,1107,143,88,.15f);
            Peak(700,1077,96,83,.13f);
            Peak(2010,665,159,112,.24f);
            Peak(532,319,132,92,.2f);
        }

        private void Peak(int center,int ground,int width,int height,float cap)
        {
            int x0=U(center), y0=U(ground),w=U(width)/2,h=U(height);
            var side=dice.Next(-12,12);
            var seed=dice.Next(999);
            for(int y=-h;y<=7;y++)
            {
                float t=1+y/(float)h;
                float spread=Math.Max(1,w*(.78f*t+.22f*t*t));
                float shift=side*(1-t)+(.5f-Noise(seed,y*.081f))*11*t;
                float left=spread+7*t*(Noise(y*.084f,seed+17)-.5f);
                float right=spread+7*t*(Noise(y*.064f,seed+64)-.5f);
                for(int x=(int)(shift-left);x<=shift+right;x++)
                {
                    int ix=x0+x, iy=y0+y;
                    float u=(x-shift)/spread;
                    float k=Noise(ix*.23f,iy*.19f);
                    float grain=Hash(ix,iy);
                    float edge=6*(1-u*u)+5*Noise(ix*.076f,seed);
                    if(y>edge-6)continue;
                    if(y>-h/3 && reserved[iy*W+ix]>0)continue;
                    float veins=u+.085f*(Noise(ix*.052f,iy*.081f)-.5f)+.035f*(grain-.5f);
                    float ridge=.18f*MathF.Sin(veins*14+seed)+.14f*Noise(veins*4,t*9);
                    bool snow=t<cap*(.95f+ridge+.4f*Noise(veins*4,seed)-.09f*k);
                    bool dark=veins>.04f+.13f*MathF.Sin(t*6+seed)+.06f*(k-.5f);
                    float crags=Noise(veins*8,seed+t*6);
                    int color;
                    if(snow)
                    {
                        color=dark?(crags>.47f?0x95afca:0x7899b7):
                            (crags<.28f?0xbbd0dc:crags>.73f?0xfffce2:0xe2eeeb);
                    }
                    else
                    {
                        color=dark?(crags<.28f?0x3a5266:crags>.67f?0x62768a:0x4e6377):
                            (crags<.3f?0x728184:crags>.67f?0xb7af93:0x9b9d8b);
                        if(veins<-.89f)color=0xbeb69c;
                        if(veins>.86f)color=0x465875;
                        if(t>.82f+.1f*(k-.5f)+.12f*crags)
                            color=dark?0x485e5e:0x738660;
                    }
                    _slopes[iy*W+ix]=true;
                    Pixel(ix,iy,color,snow?Snow:Crag,(int)((grain-.5f)*9+(k-.5f)*12));
                }
            }
            for(int i=0;i<w/2;i++)
            {
                int x=x0+dice.Next(-w,w), y=y0+dice.Next(-7,8);
                if(reserved[y*W+x]>0 || Bed[(y*W+x)*4+3]<120)continue;
                if(i%4==0) Boulder(x,y,dice.Next(2,5),false);
                else Tree(x,y,.53f+dice.NextSingle()*.36f,true,false);
            }
        }
    }
}
