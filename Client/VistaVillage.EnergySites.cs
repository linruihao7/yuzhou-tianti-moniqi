using System;
using Godot;

public partial class VistaVillage
{
    private void SiteLandscaping(in LabPaint p,int kind,int seed,Vector2 gate,Vector2 junction)
    {
        // A continuous surface through the gate. Paving is local to the work
        // itself so the atlas beneath can still show dry grass, ice or scrub.
        var baseColor=kind switch {5=>Dye(0xb4966a),7=>Dye(0xc4c4b0),_=>Dye(0x536576)};
        var edge=baseColor.Darkened(.34f);
        if(junction.Y<0)
        {
            var bend=kind==8?new Vector2(64,27):new Vector2(62,12);
            var end=kind==8?new Vector2(38,27):new Vector2(35,24);
            DrawLine(junction,bend,edge,8);DrawLine(bend,end,edge,8);
            Oval(bend.X,bend.Y,4,4,edge);
            DrawLine(junction,bend,baseColor,6);DrawLine(bend,end,baseColor,6);
            Oval(bend.X,bend.Y,3,3,baseColor);
            if(kind==8)for(int i=0;i<5;i++)R(63.5f,-17+i*7,1,4,p.Face);
        }
        if(kind==5)
        {
            L(34,24,21,14,edge,5);L(34,24,21,14,baseColor,4);
            Oval(21,14,6,3,baseColor);
        }
        else if(kind==7)
        {
            L(-37,27,8,16,edge,5);L(-37,27,8,16,baseColor,4);
            L(34,24,0,11,edge,7);L(34,24,0,11,baseColor,6);
            L(0,13,0,-4,edge,7);L(0,13,0,-4,baseColor,6);
            for(int i=0;i<3;i++)R(-6,3+i*3,12,1.5f,p.Shell);
        }
        else
        {
            L(35,25,35,10,edge,15);L(35,25,35,10,baseColor,12);
            for(int i=0;i<3;i++)R(30,15+i*2,10,1,p.Face);
            R(43,15,16,10,edge);R(44,16,14,8,baseColor);
            if(junction.X>45)
            {
                L(39,27,64,27,edge,9);L(39,27,64,27,baseColor,7);
                for(int i=0;i<3;i++)R(43+i*7,27,4,1,p.Face);
            }
        }

        int clusters=kind==7?24:kind==5?22:12;
        for(int i=0;i<clusters;i++)
        {
            int h=Hash(unchecked(seed+0x193*i));
            float x=h%125-62;
            float y=i%2==0 ? 29+(h>>9)%6 : -19-(h>>10)%10;
            if(Math.Abs(x)>55)y*=.73f;
            if(gate.DistanceSquaredTo(new(x,y))<95 || x>47 || y>0 && x> -22)continue;
            if(y>0 && kind==8 && x> -56)continue;
            float w=2+h%4;
            bool onPath=false;
            if(y>0)
                foreach(var route in DutyStations[kind])
                    if(route.Feet.Grow(w+1).HasPoint(new Vector2(x,y))){onPath=true;break;}
            if(onPath)continue;
            Oval(x+1,y+1,w+1,1.7f,Dye(0x233c3c,.33f));
            if(kind==7)
            {
                Oval(x,y-1,w,3,Dye(0x366150));
                Oval(x-1,y-2,w*.77f,2.5f,Dye(0x72a25c));
                R(x-2,y-4,2,2,i%3==0?Dye(0xff9991):Dye(0xe6d775));
            }
            else
            {
                R(x-1,y-2,2,3,Dye(0x668648));
                L(x-1,y,x-3,y-3,Dye(0x91b353),1.5f);
                R(x+1,y-2,2,2,i%3==0?Dye(0xe5bc67):Dye(0xa4bd67));
            }
        }
    }

    private void ServiceTrack(Vector2 a,Vector2 b,int seed)
    {
        // Blended edges and a few tufts along the tracks keep turf visible.
        var normal=(b-a).Normalized().Orthogonal();
        DrawLine(a,b,Dye(0x85683b,.30f),6);
        DrawLine(a,b,Dye(0xe1bf8a,.62f),3.5f);
        Oval(a.X,a.Y,2.5f,2,Dye(0xcdae76,.75f));
        int n=(int)(a.DistanceTo(b)/4);
        for(int i=0;i<n;i++)
        {
            int bits=Hash(unchecked(seed*19+i));
            var at=a.Lerp(b,(i+.5f)/n)+normal*((bits%2==0?1:-1)*(2+(bits>>10)%4));
            float x=at.X,y=at.Y;
            if(Math.Abs(x)>66 || y>35)continue;
            if((bits>>5)%3==0)
            {
                Oval(x,y,2.7f,1.4f,Dye(0x384726,.46f));
                L(x,y,x-2,y-3,Dye(0x547233),1.6f);
                R(x,y-2,1.5f,2,Dye(0x9cb846));
            }
            else
            {
                R(x,y,2.4f,1.4f,Dye(0x685639,.7f));
                R(x+.3f,y-.5f,1.3f,1,Dye(0xe9d4a7));
            }
        }
    }

    private void PortForecourt(in LabPaint p,Color pavement,Color lines,int tier)
    {
        // Rounded baggage turnaround. A separate crossing brings passengers
        // from the street to the terminal, clear of the baggage cart.
        L(-54,26,43,26,p.Ink,13);
        L(-54,26,43,26,pavement,11);
        Oval(-53,26,7,6.5f,p.Ink);Oval(-53,26,6,5.5f,pavement);
        L(-58,-6,-58,24,p.Ink,7);L(-58,-6,-58,24,pavement,5);
        for(int i=0;i<6;i++)R(-59,-5+i*5,1.6f,3,p.Gold);
        R(-51,21,54,1,lines);R(-51,30,54,1,lines);
        for(int i=0;i<7;i++)R(-49+i*8,25,4,1,lines);
        for(int i=0;i<3;i++)
        {
            float x=-52+i*5;
            L(x,26,x+2,24,p.Gold,1.2f);L(x,26,x+2,28,p.Gold,1.2f);
        }
        for(int i=0;i<6;i++)R(10+i*3,21,1.5f,10,p.Shell);
        R(28,20,1,11,p.Gold);
        R(32,25,6,1.5f,p.Beacon);
        Q(p.Beacon,new(31,25),new(35,21),new(39,25));
        // Recessed, sequential strip lights along the approach.
        for(int j=0;j<10;j++)
        {
            float x=-56+j*9;
            bool lit=p.Running && (_quiet || j==9-(int)(p.Clock*5)%10);
            R(x,32,5,3,p.Ink);R(x+1,32,3,1.8f,lit?p.Shell:p.Beacon);
            if(lit && _light<.58f)Oval(x+2,33,7,3,Tone(0x83f9ff,.35f));
        }
        // Individual freight stands sit beside the service entrance.
        R(43,21,16,4,p.Ink);R(44,21,14,3,p.Shade);
        for(int i=0;i<4;i++)L(44+i*4,24,46+i*4,21,p.Gold,1.4f);
        for(int i=0;i<Math.Min(2,tier);i++)
        {
            int x=44+7*i;
            R(x,14,7,7,p.Ink);R(x+1,15,5,5,i==0?p.Trim:p.Face);
            R(x,13,7,2,p.Shell);R(x+3,14,1,6,p.Gold);
        }
    }

    private void GridTrench(Vector2 start,Vector2 end,in LabPaint p)
    {
        DrawLine(start,end,Dye(0x67583f,.69f),4.5f);
        DrawLine(start,end,p.Shade,2.6f);
        DrawLine(start,end,p.Face,1.1f);
        int count=Math.Max(1,(int)(start.DistanceTo(end)/11));
        for(int i=0;i<count;i++)
        {
            var at=start.Lerp(end,i/(float)count);
            R(at.X-1.5f,at.Y-1.5f,3,3,p.Ink);
            R(at.X-1,at.Y-1.5f,2,1.5f,p.Gold);
        }
        if(p.Running)
        {
            var charge=start.Lerp(end,p.Clock*.41f%1);
            R(charge.X-1.5f,charge.Y-1,3,2,p.Beacon);
        }
    }

    private void CampusWalkway(in LabPaint p,Vector2 a,Vector2 b)
    {
        DrawLine(a+new Vector2(2,2),b+new Vector2(2,2),Dye(0x0f1c27,.44f),9);
        DrawLine(a,b,p.Ink,8);
        a.Y-=1;b.Y-=1;
        DrawLine(a,b,p.Face,6);DrawLine(a,b,p.Screen,4);
        var side=(b-a).Normalized().Orthogonal();
        int steps=Math.Max(2,(int)(a.DistanceTo(b)/7));
        for(int i=0;i<steps;i++)
        {
            var post=a.Lerp(b,i/(float)steps);
            DrawLine(post-side*3,post+side*3,p.Shell,1.2f);
        }
        if(p.Running)
        {
            var sample=a.Lerp(b,p.Clock*.33f%1);
            R(sample.X-2,sample.Y-1,4,2,p.Beacon);
        }
    }

    private void CampusDome(in LabPaint p,float x,float y,int tier,int seed)
    {
        // A low telescope cupola sits above the glazed garden. Its slot tracks
        // the sky when staffed. The night lamp remains under the eaves.
        var shadow=Dye(0x132537,.43f);
        Oval(x+3,y+1,16,5,shadow);
        R(x-14,y-13,28,13,p.Ink);R(x-12,y-11,24,10,p.Face);
        float r=11+tier,cy=y-13;
        DrawCircle(new(x,cy),r,p.Ink);DrawCircle(new(x,cy),r-1.4f,p.Shell);
        float angle=.45f*MathF.Sin(p.Clock*.39f+seed%9);
        float left=x+MathF.Sin(angle)*(r-2),top=cy-MathF.Cos(angle)*(r-2);
        L(x,cy,left,top,p.Shade,6);
        L(x,cy,left,top,p.Ink,3);
        var at=new Vector2(left-6,top-6);
        DrawLine(new(x,cy),at,p.Ink,4.8f);DrawLine(new(x,cy),at,p.Face,2.4f);
        DrawCircle(at,3.6f,p.Ink);DrawCircle(at,2.1f,p.Screen);
        R(x-14,cy,28,r,p.Face);
        R(x-15,cy,30,3,p.Ink);R(x-14,cy,28,1.5f,p.Trim);
        R(x-14,y-3,28,3,p.Shade);
        for(int i=0;i<5;i++)R(x-11+5*i,y-9,3,4,i==tier?p.Gold:p.Screen);
        R(x+11,y-20,1,8,p.Ink);R(x+10,y-21,3,2,p.Beacon);
    }

    private void BuildTechnology(in LabPaint colors,int kind,int tier,float progress,int seed,bool staffed)
    {
        // Distinct work fronts: a lift mast, a greenhouse frame and a landing pad.
        // Later crews work beside the completed equipment. No square foundation
        // or scaffold is stamped over a running machine.
        var p=colors with {Clock=staffed?_time+(seed%29)*.2f:0,Running=staffed};
        var hazard=Dye(0xf3af4e);
        var steel=Dye(0x6f8da0);
        var ink=p.Ink;
        if(kind==5)
        {
            float x=tier switch {0=>-50,1=>-20,_=>10},y=tier==1?-19:-9;
            float length=6+progress*29;
            Oval(x,y,10,4,ink);Oval(x,y-1,9,3,p.Face);
            Q(ink,new(x-4,y),new(x-2,y-length),new(x+2,y-length),new(x+4,y));
            L(x,y,x,y-length,p.Shell,2.5f);
            L(x+1,y-length,x+16,y,steel,1.5f);
            R(x-3,y-length-2,6,5,hazard);
            if(progress>.6f)L(x,y-length,x+11,y-length-6,p.Shell,3);
            if(tier==0)
            {
                GridTrench(new(x,y),new(35,11),p);
                for(int j=0;j<3;j++)
                {
                    int u=-54+j*19;
                    R(u,17,15,2,ink);R(u+2,11,2,8,steel);R(u+11,11,2,8,steel);
                    if(progress>.62f+j*.13f)GridPanel(p,u,16,14,8,j*.2f);
                }
            }
        }
        else if(kind==7)
        {
            float x=tier==0?-17:30+(tier-1)*13;
            float w=tier==0?36:12,y=tier==0?2:8;
            float height=(tier==0?26:40)*progress+6;
            R(x-2,y-3,w+4,6,steel);
            for(int i=0;i<=3;i++)
            {
                float a=x+w*i/3;
                R(a-1,y-height,2,height,ink);
                R(a,y-height,1,height,p.Face);
            }
            for(float j=0;j<height-2;j+=8)
            {
                R(x-1,y-j-2,w+2,2,steel);
                L(x,y-j,x+w,y-Math.Min(height,j+8),p.Face,1.2f);
            }
            R(x-2,y-height,w+5,2,hazard);
            if(tier==0)
            {
                for(int i=0;i<5;i++)
                {
                    int a=-59+7*i;
                    L(a,21,a,9,p.Face,2);L(a,9,a+5,3,steel,2);
                }
                R(-59,19,30,3,ink);R(-54,3,30,2,p.Face);
                if(progress>.79f)CampusDome(p,-44,-14,1,seed);
            }
        }
        else
        {
            if(tier==0)
            {
                Oval(-25,8,29,10,ink);Oval(-25,7,28,9,steel);
                for(int i=0;i<12;i++)
                {
                    float a=MathF.Tau*i/12;
                    R(-26+24*MathF.Cos(a),6+8*MathF.Sin(a),3,2,i<progress*12?hazard:ink);
                }
                for(int i=0;i<2;i++)
                {
                    float x=-46+i*36;
                    R(x-3,-9-29*progress,6,29*progress+3,ink);
                    R(x-2,-9-29*progress,3,29*progress,p.Face);
                    R(x-4,-11-29*progress,8,3,hazard);
                }
            }
            float top=-10-progress*(tier==0?24:50);
            float tower=tier==0?33:56;
            R(tower-3,top,6,19-top,ink);R(tower-2,top,4,19-top,hazard);
            for(int j=12;j>top;j-=7)L(tower-2,j,tower+2,j-5,ink,1.3f);
            R(tower-24,top-1,32,3,hazard);
            float rise=5+(_quiet||!staffed?0:3*MathF.Sin(_time*1.6f));
            R(tower-20,top,1.5f,rise,ink);R(tower-25,top+rise,11,4,p.Shell);
        }
        for(int i=0;i<3;i++)
        {
            float x=21+8*i;
            R(x,24,7,5,ink);R(x+1,24,5,4,hazard);
            R(x+3,24,1,4,p.Face);
        }
    }
}
