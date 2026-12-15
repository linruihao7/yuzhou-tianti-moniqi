using System;
using Godot;

public partial class VistaVillage
{
    private static Vector2 ResourceLanding(int kind)=>VistaLand.SupplyLanding(kind);

    // Match the hand-cart approach at the gate, then widen into the yard.
    private void YardPath(Outpost f,Vector2 dest,float width=7)
    {
        var start=f.Plot.Gate;
        if(start.DistanceSquaredTo(dest)<.04f)return;
        bool early=f.Age<4;
        float mouth=3.4f/f.Plot.Scale;
        var offset=(dest-start).Normalized().Orthogonal();
        var bend=start.Lerp(dest,.42f);
        var edge=Dye(early?0x886137u:0x485858u,.91f);
        var surface=Dye(early?0xd9b980u:0x828a86u);
        // Short connectors often end right at the pedestrian track. Carry
        // its colour through the join instead of leaving a sliver of asphalt.
        float length=start.DistanceTo(dest);
        if(length<9){edge=Dye(0x76624c);surface=Dye(0xc2ab83);width=mouth;}
        var a=offset*(mouth*.5f);var b=offset*(width*.5f);
        DrawLine(start,bend,edge,mouth+1);
        DrawLine(bend,dest,edge,width+1);
        DrawCircle(start,mouth*.5f+0.5f,edge);
        DrawCircle(start,mouth*.5f,surface);
        Q(surface,start-a,start+a,bend+b,bend-b);
        DrawLine(bend,dest,surface,width);
        DrawCircle(dest,width*.5f,surface);
        if(!early && length>12)
            DrawLine(start.Lerp(dest,.08f),start.Lerp(dest,.31f),Dye(0xe9d9a7),1.2f);
    }

    private void MineGround(Outpost f)
    {
        // The survey may put the gate beside or behind the pit. Keep the
        // approach on the outer shoulder until it meets the rail-side path.
        var gate=f.Plot.Gate;
        int sign=gate.X<0?-1:1;
        var left=new Vector2(-55,25);var turn=new Vector2(34,35);var right=new Vector2(52,25);
        var stop=gate.Y>=18?Geometry2D.GetClosestPointToSegment(gate,
            gate.X<turn.X?left:turn,gate.X<turn.X?turn:right):sign<0?left:right;
        Span<Vector2> walk=stackalloc Vector2[4];
        int count=0;
        walk[count++]=gate;
        if(gate.Y< -8)walk[count++]=new(sign*63,-27);
        if(gate.Y<18)walk[count++]=new(sign*63,19);
        walk[count++]=stop;
        for(int j=1;j<count;j++)
        {
            var a=walk[j-1];var b=walk[j];
            if(a.DistanceSquaredTo(b)<.01f)continue;
            DrawLine(a,b,Dye(0x76624c),5/f.Plot.Scale);
            DrawLine(a,b,Dye(0xc2ab83),3.4f/f.Plot.Scale);
            DrawCircle(b,1.7f/f.Plot.Scale,Dye(0xc2ab83));
        }
        var shadow=Dye(0x23313a,.36f);
        for(int j=0;j<26;j++)
        {
            int h=Hash(f.Seed+j);
            float x=(j%2==0?-1:1)*(52+h%13),y=(h>>5)%39-18;
            var rock=h%3==0?Dye(0xab8d66):Dye(0x686050);
            float w=1+h%5;
            bool onPath=false;
            for(int i=1;i<count;i++)
            {
                Vector2 at=new(x,y);
                if(at.DistanceTo(Geometry2D.GetClosestPointToSegment(at,walk[i-1],walk[i]))>=w+3)continue;
                onPath=true;break;
            }
            if(onPath)continue;
            Oval(x+1,y+1,w+1,w*.62f,shadow);
            Oval(x,y,w,w*.68f,rock);R(x-w*.42f,y-w*.46f,w,1,rock.Lightened(.36f));
        }
    }

    private void ResourceLink(Outpost f,Vector2 a)
    {
        var b=ResourceLanding(f.State.Kind);
        var dir=(b-a).Normalized();var perp=dir.Orthogonal();
        float t=_quiet||!f.State.Active?0:_time;
        bool wet=f.State.Kind==1;
        if(wet)
        {
            float flow=f.Irrigation;
            DrawLine(a,b,Dye(0x785937),8);
            DrawLine(a,b,Dye(0xb9a670),6);
            DrawLine(a,b,Dye(flow>0?0x2a7481u:0x80623fu),flow>0?2.1f+2.7f*flow:4.8f);
            if(flow>0)DrawLine(a+perp*flow,b+perp*flow,Dye(0x50b7af),1+1.8f*flow);
            for(int i=0;i<5*flow;i++)
            {
                var ripple=a.Lerp(b,(t*.25f+i*.2f)%1);
                DrawLine(ripple-perp,ripple+perp,Dye(0xcbf5dd,.73f),1.1f);
            }
            // Reeds at the wet end, stones along the bank and a short plank
            // crossing where the channel reaches the cultivated ground.
            if(a.DistanceTo(b)>33)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    for(int i=0;i<6;i++)
                    {
                        int h=Hash(f.Seed+sign+37*i);
                        var pt=a.Lerp(b,.28f+i*.115f)+perp*(sign*(4.1f+h%3));
                        if(i<2)
                        {
                            DrawLine(pt,pt+new Vector2(sign*2,-3-h%4),Dye(0x518448),1.3f);
                            DrawLine(pt,pt+new Vector2(-sign,-3),Dye(0xe6d471),1);
                        }
                        else
                        {
                            Oval(pt.X,pt.Y,1.3f+h%2,1,Dye(0x786448,.74f));
                            R(pt.X-1,pt.Y-1.1f,1.8f,1,Dye(0xe0c494));
                        }
                    }
                }
                var deck=a.Lerp(b,.69f);
                for(int i=-1;i<=1;i++)
                {
                    var point=deck+dir*(i*2.6f);
                    DrawLine(point-perp*6,point+perp*6,Dye(0x693c2d),3);
                    DrawLine(point-perp*5.6f,point+perp*5.6f,Dye(0xe7b468),1.75f);
                }
            }
            // The flume extends beyond the foam into the water.
            for(int s=-1;s<=1;s+=2)
            {
                var post=a+perp*(s*4)+dir*3;
                Oval(post.X,post.Y,3,1.5f,Dye(0x45382d,.5f));
                R(post.X-1,post.Y-6,2.4f,6,Dye(0x784932));
                R(post.X-1,post.Y-7,2.4f,2,Dye(0xffd18a));
            }
            var head=a+dir*3+Vector2.Up*5;
            DrawLine(head-perp*5,head+perp*5,Dye(0x945734),2);
            return;
        }
        // Drag marks lead out of the yard to a tree that survives the clearing.
        float sway=f.Ecology!=null?0:Math.Min(3.6f,a.DistanceTo(b)*.075f);
        Vector2 Trail(float u)=>a.Lerp(b,u)+perp*(MathF.Sin(u*MathF.PI)*sway);
        var last=a;
        for(int i=1;i<=9;i++)
        {
            var point=Trail(i/9f);
            DrawLine(last,point,Dye(0xa67b4b,.55f),7);
            for(int s=-1;s<=1;s+=2)
                DrawLine(last+s*perp*2,point+s*perp*2,Dye(0x69472d,.76f),1.3f);
            if(i is 3 or 5 or 7)
            {
                var sprig=point+perp*(i==5?6:-6);
                R(sprig.X-1,sprig.Y,4,1,Dye(0x725334,.68f));
                R(sprig.X,sprig.Y-2,1.5f,2,Dye(0x498442));
                R(sprig.X+2,sprig.Y-1,2,1,Dye(0xeeca6f));
            }
            last=point;
        }
        float pos=.5f-.39f*MathF.Cos(t*1.41f);
        var bundle=Trail(pos);
        dir=(Trail(pos+.02f)-Trail(pos-.02f)).Normalized();perp=dir.Orthogonal();
        if(!f.State.Active || MathF.Sin(t*1.41f)<0)return;
        for(int i=-1;i<=1;i++)
        {
            var c=bundle+perp*i*2.65f;
            DrawLine(c-dir*6,c+dir*6,Dye(0x72452d),3.6f);
            DrawLine(c-dir*5,c+dir*5,Dye(0xb8804b),2.1f);
            DrawCircle(c+dir*6,1.6f,Dye(0xf6c679));
        }
        DrawLine(bundle-perp*5,bundle+perp*5,Dye(0x433935),1.4f);
    }

    private void GridConnection(Outpost f)
    {
        var plot=f.Plot;
        float length=plot.Length;
        int spans=Math.Max(1,(int)Math.Ceiling(length/50));
        Vector2 prior=plot.Road[0]+new Vector2(0,-15*plot.Scale);
        var pole=Dye(0x435563);var top=Dye(0xc4d1c1);
        for(int j=0;j<=spans;j++)
        {
            float u=j/(float)spans;
            var at=plot.Along(u);
            if(j>0)
            {
                var tangent=(at-plot.Along(Math.Max(0,u-.08f))).Normalized();
                at+=tangent.Orthogonal()*5;
            }
            float height=j==0?15*plot.Scale:13;
            var cross=at+Vector2.Up*height;
            DrawLine(at,at+new Vector2(5,1),Dye(0x37403c,.45f),2.4f);
            DrawLine(at,cross,pole,1.7f);
            DrawLine(cross+Vector2.Left*3.8f,cross+Vector2.Right*3.8f,pole,1.5f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var offset=new Vector2(sign*2.9f,-.6f);
                DrawCircle(cross+offset,1,top);
                if(j==0)continue;
                var last=prior+offset;
                for(int n=1;n<=5;n++)
                {
                    float q=n*.2f;
                    var p=prior.Lerp(cross,q)+offset+Vector2.Down*(q*(1-q)*10);
                    DrawLine(last,p,Dye(0x263139,.8f),.55f);
                    last=p;
                }
            }
            if(_light<.45f && f.State.Active && j%2==0)
            {
                DrawCircle(cross,2.6f,Tone(0xffd876,.18f));
                DrawCircle(cross,.9f,Tone(0xffdf99));
            }
            prior=cross;
        }
    }
}
