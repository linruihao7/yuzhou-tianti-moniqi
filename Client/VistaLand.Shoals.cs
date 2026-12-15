using System;
using System.Collections.Generic;
using Godot;

public partial class VistaLand
{
    private List<Vector2> _shoals=[];
    internal int ShoalCount=>_shoals.Count;
    internal const int ShoalSize=5;
    private const float Reach=76,Swell=12,SpacingX=8,SpreadY=8,Sway=2;
    private const float HalfWidth=Reach+(ShoalSize-1)*SpacingX/2+12;
    private const float HalfHeight=Swell+SpreadY+Sway+12;

    private sealed partial class Painter
    {
        public readonly List<Vector2> Shoals=[];

        // Fit the whole sweep once on the terrain worker. The extra 12 units
        // cover the full tail swing, both stroke widths and a wet margin.
        // Keep a continuous route even when a tiny island blocks the original one.
        public void ChartShoals()
        {
            const float mid=376;
            int west=(int)((mid-HalfWidth)/Unit),east=(int)((mid+HalfWidth)/Unit);
            for(int s=0;s<4;s++)
            {
                float y=596+35*s;
                float best=float.PositiveInfinity;
                Vector2 chosen=default;
                for(int dy=-26;dy<=26;dy++)
                {
                    if(dy*dy>=best)continue;
                    int top=(int)((y+dy-HalfHeight)/Unit),bottom=(int)((y+dy+HalfHeight)/Unit);
                    int run=0;
                    for(int x=east;x>=0;x--)
                    {
                        int row=top;
                        for(;row<=bottom;row++)
                        {
                            int index=4*(row*W+x)+3;
                            if(Bed[index] is <4 or >=120 || Art[index]==Pier || _slopes[row*W+x])break;
                        }
                        if(row<=bottom){run=0;continue;}
                        if(++run<east-west+1)continue;
                        float dx=(x-west)*Unit;
                        float distance=dx*dx+dy*dy;
                        if(distance<best){best=distance;chosen=new(mid+dx,y+dy);}
                        break;
                    }
                }
                if(float.IsFinite(best))Shoals.Add(chosen);
            }
            ChartFishingLanes();
        }
    }

    internal (Vector2 Head,Vector2 Tail,Vector2 Fin) FishAt(int school,int index,float time)
    {
        float phase=(time*(.019f+school*.003f)+school*.37f)%1;
        var origin=_shoals[school]+new Vector2(Reach*Wave(phase),Swell*Wave(phase*2));
        var forward=new Vector2(Reach*MathF.Cos(phase*MathF.Tau),2*Swell*MathF.Cos(phase*2*MathF.Tau)).Normalized();
        var head=origin+new Vector2((index-(ShoalSize-1)*.5f)*SpacingX,
            Wave(index*.39f)*SpreadY+Sway*Wave(phase*28+index*.21f));
        var tail=head-forward*6;
        return (head,tail,tail-forward*3+forward.Orthogonal()*Wave(phase*48+index*.27f)*2);
    }
}
