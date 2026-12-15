using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    // All these units use the caller's site transform and its approach road.
    private readonly record struct LabPaint(Color Ink,Color Shade,Color Shell,Color Face,Color Trim,
        Color Screen,Color Beacon,Color Accent,Color Gold,float Clock,bool Running);

    private void PaintTechnology(Outpost f)
    {
        var state=f.State;
        int kind=state.Kind,age=f.Age,tier=state.Level,theme=f.Theme,seed=f.Seed;
        bool active=state.Active;
        var m=MetroStyle(age,theme);
        float offset=(Hash(seed)%137)*.079f;
        var ink=Dye(0x17253a).Lerp(m.Ink,.57f);
        var shell=Dye(0xfff4db).Lerp(m.Rim,.29f);
        var shade=Dye(0x3b5166).Lerp(m.Shade,.54f);
        var face=Dye(0xafc8cc).Lerp(m.Wall,.55f);
        var glass=active ? MetroLamp(0x267e9c,0x41c3de).Lerp(m.Glass,.28f) : Dye(0x3e5462);
        var p=new LabPaint(ink,shade,shell,face,m.Roof,glass,
            active ? Tone(0x7bfce3) : Dye(0x4d6273),active ? m.Sign : m.Shade,
            active ? MetroLamp(0xffab41,0xffd773) : Dye(0x87694e),active ? _time+offset : 0,active);
        if(YardPaint(f) is {} art)p=p with{Trim=art.Roof,Shell=shell.Lerp(art.Wall,.6f),
            Shade=art.Side,Accent=art.Rim,Beacon=art.Glow};
        // Face the doors and the substation towards the arriving road. The back
        // entrance skirts the buildings instead of running through the main hall.
        int sign=f.Plot.Gate.X<0 ? -1 : 1;
        Vector2 gate=new(Math.Abs(f.Plot.Gate.X),f.Plot.Gate.Y);
        Vector2 junction=gate.Y<0 ? new(kind==8?64:58,-20) : new(32,24);
        if(kind==8 && gate.X>45 && gate.Y>=0)junction=new(64,27);
        YardPath(f,new Vector2(sign*junction.X,junction.Y),kind==8?9:6);
        DrawSetTransform(f.Center,0,new Vector2(f.Plot.Scale*sign,f.Plot.Scale));
        SiteLandscaping(p,kind,seed,gate,junction);
        if(tier>0)
        {
            switch(kind)
            {
                case 5: GridPlant(p,tier,seed,gate);Retrofit(f,34,-24-7*tier,7);break;
                case 7: LabCampus(p,tier,age,seed);Retrofit(f,-43,-1-3*tier,8);break;
                case 8: PassengerPort(f,p,tier,theme,seed);Retrofit(f,37,-24-tier*10,6);break;
            }
        }
        if(state.Working)BuildTechnology(p,kind,tier,state.Progress,seed,f.Builders);
        DrawSetTransform(f.Center,0,Vector2.One*f.Plot.Scale);
    }

    private void LabLight(in LabPaint p,float x,float y,Color color)
    {
        R(x-1,y-6,2,7,p.Ink);
        R(x-2,y-7,4,2.6f,color);
        if(p.Running && _light<.63f)
        {
            Oval(x,y-6,6,5,Tone(0x96ffe9,.14f));
            Oval(x,y,8,2,Tone(0xffde84,.18f));
        }
    }

    private readonly record struct PanelPad(float X,float Y,float Width,float Height,float Phase,int Tier)
    {
        // Inclined glass extends four units behind the foot, and the pair of
        // support legs projects another four units toward the service track.
        public Rect2 Footprint=>new(X,Y-Height,Width+4,Height+4);
    }
    private static readonly PanelPad[] GridPads=
    [
        new(-62,9,20,10,.1f,1),new(-36,12,20,10,.25f,1),new(-9,14,19,11,.42f,2),
        new(-51,24,20,10,.7f,3),new(-24,27,20,10,.85f,3)
    ];

    private void GridPlant(in LabPaint p,int tier,int seed,Vector2 gate)
    {
        // The three towers stand on independent concrete footings. The cable trench
        // descends from each tower to the bank behind the service house.
        float slope=(seed%5)-2;
        Vector2 a=new(-50,-9+slope),b=new(-20,-19),c=new(10,-10-slope);
        Vector2 manifold=new(21,1),tap=new(44,11);
        // Worn ground curves between pads. Leave unoccupied rows grassy.
        ServiceTrack(new(21,15),new(3,22),seed);
        ServiceTrack(new(3,22),new(-16,tier==3?32:20),seed+17);
        ServiceTrack(new(-16,tier==3?32:20),new(-56,tier==3?28:17),seed+8);
        ServiceTrack(new(-56,tier==3?28:17),new(-64,7),seed+3);
        ServiceTrack(new(-64,7),a,seed+4);
        if(tier>=2)ServiceTrack(a,b,seed+5);
        if(tier>=3)ServiceTrack(b,c,seed+6);
        GridTrench(a,manifold,p);
        if(tier>=2)GridTrench(b,manifold,p);
        if(tier>=3)GridTrench(c,manifold,p);
        GridTrench(manifold,tap,p);
        GridTrench(new(-54,7),new(-26,10),p);
        GridTrench(new(-26,10),manifold,p);
        if(tier>=2)GridTrench(new(2,11),manifold,p);
        if(tier>=3)
        {
            GridTrench(new(-38,22),new(-26,10),p);
            GridTrench(new(-15,24),new(2,11),p);
        }
        if(tier>=2)GridRotor(p,b.X,b.Y,18,35,.52f);
        GridRotor(p,a.X,a.Y,16,31,(seed%9)*.32f);
        if(tier>=3)GridRotor(p,c.X,c.Y,14,38,1.74f);

        // Individual shadows and broken grass between tilted rows of collectors.
        foreach(var pad in GridPads)
            if(tier>=pad.Tier)GridPanel(p,pad.X,pad.Y,pad.Width,pad.Height,pad.Phase);
        Oval(41,-6,20,7,Dye(0x1c3445,.45f));
        if(tier==3)GridCell(p,49,-14,7,23,false);
        GridCell(p,34,-8,10,12+7*tier,true);

        // Narrow switching house and bank of outdoor insulators.
        Q(Dye(0x1c3445,.38f),new(18,10),new(47,10),new(56,17),new(24,17));
        R(17,-5,30,18,p.Ink);R(18,-4,24,15,p.Face);R(39,-5,7,17,p.Shade);
        Q(p.Shell,new(15,-5),new(20,-10),new(51,-10),new(47,-5));
        R(16,-6,32,3,p.Trim);
        R(20,1,8,11,p.Ink);R(21,2,6,6,p.Screen);R(19,12,10,2,p.Shell);
        for(int i=0;i<3;i++)R(31,1+3*i,6,1.6f,i<tier?p.Accent:p.Shade);
        for(int i=0;i<3;i++)
        {
            float x=45+i*5;
            R(x-1,-3,2,16,p.Ink);
            for(int r=0;r<3;r++)R(x-1.8f,-3+r*3,3.6f,1.5f,p.Shell);
            R(x-1,-4,2,2,p.Gold);
        }
        L(42,7,58,7,p.Ink,3);L(42,6,58,6,p.Face,1.5f);
        // The cable to the first road pole has the same anchor even on a mirrored plot.
        Vector2 pole=gate+new Vector2(0,-15);
        for(int i=0;i<2;i++)
        {
            var start=new Vector2(45+i*10,-4);
            var last=start;
            for(int k=1;k<=8;k++)
            {
                float t=k/8f;
                var next=start.Lerp(pole,t)+new Vector2(0,t*(1-t)*10);
                DrawLine(last,next,p.Ink,1.1f);last=next;
            }
        }
        LabLight(p,41,19,p.Beacon);
    }

    private void GridRotor(in LabPaint p,float x,float foot,float radius,float height,float phase)
    {
        float y=foot-height;
        L(x,foot,x+height*.46f,foot+height*.19f,Dye(0x242f37,.24f),3);
        Oval(x+3,foot,9,3,Dye(0x1b2b36,.55f));
        Q(p.Ink,new(x-4,foot),new(x-1.7f,y),new(x+1.7f,y),new(x+4,foot));
        Q(p.Shell,new(x-2.5f,foot),new(x-1,y),new(x+.8f,y),new(x+1,foot));
        R(x-3,foot-6,6,3,p.Trim);
        Oval(x,foot,6,2,p.Face);
        var hub=new Vector2(x,y);
        float angle=phase+p.Clock*24/radius;
        for(int i=0;i<3;i++)
        {
            float a=angle+i*MathF.Tau/3;
            var u=new Vector2(MathF.Cos(a),MathF.Sin(a));
            var v=new Vector2(-u.Y,u.X);
            var middle=hub+u*radius*.42f;
            var tip=hub+u*radius;
            Q(p.Ink,hub-v*1.2f,middle-v*2.5f,tip+v*.4f,middle+v*2.4f,hub+v);
            Q(p.Shell,hub,middle-v*1.7f,tip,middle+v*1.6f);
            DrawLine(hub+u*radius*.78f,hub+u*radius*.95f,p.Gold,1.6f);
        }
        DrawCircle(hub,3.5f,p.Ink); DrawCircle(hub,2.4f,p.Face); DrawCircle(hub,1.3f,p.Beacon);
    }

    private void GridPanel(in LabPaint p,float x,float y,float w,float h,float phase)
    {
        var glass=Dye(0x245497);
        Q(Dye(0x18283a,.38f),new(x+1,y+3),new(x+5,y-h+5),new(x+w+8,y-h+6),new(x+w+3,y+5),new(x+3,y+5));
        Q(p.Ink,new(x,y),new(x+4,y-h),new(x+w+4,y-h),new(x+w,y+2),new(x,y+2));
        Q(glass,new(x+1,y),new(x+5,y-h+1),new(x+w+3,y-h+1),new(x+w-1,y));
        for(int i=0;i<4;i++)
        {
            float u=x+w*i/4;
            L(u,y,u+4,y-h,Dye(0x8fb3d4),.8f);
        }
        L(x+2,y-h*.5f,x+w+2,y-h*.5f,Dye(0x9abae4),.8f);
        L(x+4,y-h,x+w+4,y-h,p.Shell,1.3f);
        R(x+3,y+1,2,3,p.Shade); R(x+w-4,y+1,2,3,p.Shade);
        R(x+w-3,y+1,2,1.5f,p.Beacon);
        if(p.Running && !_quiet)
        {
            float sweep=(p.Clock*.19f+phase)%1;
            float u=x+2+(w-4)*sweep;
            L(u,y-.6f,u+3.3f,y-h+1,Dye(0xa7ffff,.53f*_light),1.5f);
        }
    }

    private void GridCell(in LabPaint p,float x,float y,float w,float height,bool sign)
    {
        float top=y-height;
        Oval(x+3,y,w+3,4,p.Ink);
        R(x-w,top,w*2,height,p.Ink);
        R(x-w+1,top,w*2-2,height-1,p.Shade);
        R(x-w+1,top,w*.65f,height-1,p.Face);
        R(x-w+2,top,2,height-1,p.Shell);
        Oval(x,top,w+1,4,p.Ink); Oval(x,top-1,w,3,p.Face); Oval(x,top-1,w-3,2,p.Trim);
        R(x-3,top-6,6,4,p.Ink); R(x-2,top-6,4,2,p.Gold);
        float f=p.Clock*.35f%1;
        for(int j=0;j<5;j++)
        {
            float v=y-5-j*(height-10)/5;
            R(x+w-6,v,5,3,p.Ink);
            if(p.Running && j<=f*5) R(x+w-5,v+1,3,1.6f,p.Beacon);
        }
        R(x-w,y-4,w*2,3,p.Trim);
        if(!sign)return;
        float k=y-height*.5f;
        DrawCircle(new(x-2,k),8,p.Ink);
        Q(p.Gold,new(x-1,k-7),new(x-6,k+1),new(x-3,k+1),new(x-4,k+7),
            new(x+2,k-2),new(x-1,k-2));
    }

    private void LabCampus(in LabPaint p,int tier,int age,int seed)
    {
        // Open gardens and sectioned glass links keep the institute, test plots,
        // sample lab and server wing separate even when the player zooms out.
        float center=tier==1?4:0,w=16+2*tier;
        float top=-9-tier*5;
        if(tier>1)
        {
            // A short spur links the server wing to the branching garden path.
            L(32,10,27,21,Dye(0x828671),6);
            L(32,10,27,21,Dye(0xc4c4b0),4);
        }
        for(int j=0;j<2;j++)
        {
            float x=j==0?-22:11,y=j==0?21:29;
            R(x-1,y-1,5,11,Dye(0x314239,.6f));
            for(int i=0;i<3;i++)
            {
                Oval(x+1,y+i*3,2.6f,2.3f,Dye(0x407043));
                R(x,y+i*3-2,2,2,Dye(0xb4c956));
                if(i%2==j)R(x+1,y+i*3-2,1.3f,1.3f,Dye(0xffaa87));
            }
        }
        CampusWalkway(p,new(-41,12),new(-10,-3));
        CampusWalkway(p,new(-42,-15),new(-12,-7));
        CampusDome(p,-44,-14,tier,seed);
        Oval(center+6,1,w+6,8,Dye(0x142a33,.32f));
        Oval(center,-2,w+4,8,p.Ink);
        R(center-w,top,w*2,-top,p.Ink); R(center-w+1,top,w*2-2,-top-1,p.Face);
        R(center+w*.58f,top,w*.4f,-top-1,p.Shade);
        for(int floor=0;floor<tier;floor++)
        {
            float v=-6-floor*6;
            R(center-w,v,2*w,4,p.Ink);
            for(int i=0;i<8;i++)
            {
                float x=center-w+2+i*(w*2-2)/8f;
                R(x,v+1,(w*2-2)/8f-1.5f,2.3f,(seed+i+floor)%4==0?p.Gold:p.Screen);
            }
        }
        Oval(center,top+2,w+2,9,p.Ink); Oval(center,top,w+2,9,p.Shell);
        Oval(center,top,w-4,6,p.Shade); Oval(center,top,w-8,4,p.Ink);
        Oval(center,top,w-11,3,p.Screen);
        R(center-6,-9,12,11,p.Ink); R(center-4,-6,8,8,p.Screen);
        R(center-1,-6,2,8,p.Face); R(center-9,-10,18,4,p.Trim); R(center-5,-10,10,1.5f,p.Beacon);
        if(tier>=2)
        {
            // Secondary bank of server racks with a moving read/write pattern.
            int banks=tier-1;
            for (int j=0;j<banks;j++)
            {
                float x=29+j*13,y=-22-6*tier+j*9;
                R(x,y,12,1-y,p.Ink); R(x+1,y+1,9,-y,p.Shade);
                R(x+1,y,2,-y,p.Face);
                Q(p.Shell,new(x,y),new(x+4,y-5),new(x+14,y-5),new(x+12,y));
                for(int r=0;r<tier+2;r++)
                {
                    float v=y+5+r*6;
                    R(x+3,v,8,4,p.Ink);
                    R(x+4,v+1,5,2,r==(int)(p.Clock*2.7f+j)%(tier+2)?p.Beacon:p.Screen);
                }
                R(x+5,y-10,1.5f,6,p.Ink); R(x+4,y-11,3,3,p.Accent);
            }
            CampusWalkway(p,new(center+w-3,-5),new(31,-5));
        }
        // A transparent display on the roof initially shows one sample. The last
        // expansion adds a second strand with rotating, depth-sorted base pairs.
        float height=12+7*tier;
        float cap=top-height;
        if(p.Running)
        {
            R(center-10,cap,20,height,Tone(0x51ecff,.14f));
            Oval(center,top,13,4,Tone(0x8ff6ef,.46f));
            if(tier==1)
            {
                float u=center+MathF.Sin(p.Clock*.63f)*2;
                float v=top-11+MathF.Sin(p.Clock*1.9f)*2;
                DrawCircle(new(u,v),6,Dye(0x257373));
                DrawCircle(new(u,v),4,p.Beacon);
                for(int i=0;i<3;i++)
                {
                    float a=p.Clock*1.4f+i*MathF.Tau/3;
                    float x=u+MathF.Cos(a)*10,y=v+MathF.Sin(a)*7;
                    L(u,v,x,y,p.Screen,1.5f); DrawCircle(new(x,y),2.4f,p.Gold);
                }
            }
            else
            {
                int n=tier==3 ? 10:8;
                float a=p.Clock*1.4f, len=(height-4)/n;
                for(int i=0;i<n;i++)
                {
                    float b=a+i*.66f, u=MathF.Sin(b)*8, s=MathF.Sin(b+.66f)*8, v=cap+2+i*len;
                    bool side=MathF.Cos(b)>0;
                    if(tier==3 && Math.Abs(u)>.15f) L(center-u,v,center+u,v,Dye(0xe6eeff),1.2f);
                    L(center+u,v,center+s,v+len,side?p.Beacon:p.Screen,2.6f);
                    if(tier==3) L(center-u,v,center-s,v+len,!side?p.Gold:p.Accent,2.4f);
                    else R(center-u-1,v-1,2.5f,2.5f,p.Gold);
                }
            }
        }
        else
        {
            Oval(center,top,10,3,p.Shade);
            R(center-3,top-2,6,2,Dye(0xb68543));
        }
        if(tier==3)
        {
            for(int i=-1;i<=1;i+=2)
            {
                R(center+i*13-1,cap+2,2,height,p.Shade);
                R(center+i*13-1,cap+3,1,height-2,p.Shell);
            }
            Oval(center,cap+2,15,3,p.Ink); Oval(center,cap+1,14,2,p.Shell);
            Oval(center,cap,10,1.6f,p.Screen);
        }
        LabNursery(p,-61,22,tier,age);
        if(tier>1)
        {
            R(25,1,25,12,p.Ink);R(26,3,23,9,p.Shell);
            R(28,4,18,5,p.Shade);
            float scan=1+6*(1+MathF.Sin(p.Clock*2));
            R(28+scan,5,4,3,p.Beacon);
            R(23,0,29,3,p.Trim);
        }
        // Trial beds on either side of the access lane.
        for(int j=0;j<3;j++)
        {
            int x=-17+j*8;
            R(x,21,6,12,Dye(0x684d3b));
            for(int i=0;i<3;i++)
            {
                R(x+1,22+4*i,4,2,Dye(0x44683d));
                R(x+1,21+4*i,3,2,Dye(0x8abf53));
                R(x+2,21+4*i,1,1,(j+i)%2==0?Dye(0xffdf74):Dye(0xe88777));
            }
        }
        LabLight(p,-13,14,p.Gold);LabLight(p,39,20,p.Beacon);
    }

    private void LabNursery(in LabPaint p,float x,float y,int tier,int age)
    {
        float w=33+2*tier, h=13+tier*3;
        var bevel=Dye(0x214455);
        Oval(x+w*.5f+1,y,w*.58f,5,Dye(0x162d37,.43f));
        R(x,y-h,w,h,bevel); R(x+1,y-h,w-2,h-2,Dye(0x234b46));
        Q(bevel,new(x-1,y-h),new(x+6,y-h-10),new(x+w-8,y-h-10),new(x+w+1,y-h));
        Q(Dye(0x76c6bd),new(x+1,y-h),new(x+7,y-h-9),new(x+w-8,y-h-9),new(x+w-1,y-h));
        R(x+6,y-h-11,w-13,2,p.Shell);
        for(int i=0;i<5;i++)
        {
            float a=x+4+i*(w-7)/5,b=y-6-(i*7+age)%5;
            R(a-2,y-5,5,4,Dye(0xb17342));R(a,b-5,1.5f,y-4-b+5,Dye(0x94c441));
            R(a-2,b-4,3,3,Dye(0x8ed949)); R(a+1,b-2,3,2,Dye(0x4eab57));
            if(i<=tier) R(a-1,b-6,2,2,Dye(0xffc648));
        }
        R(x+1,y-h,w-2,h-2,Dye(0x6bdad5,.21f));
        for(int i=0;i<=4;i++)
        {
            float a=x+w*i/4,b=x+6+(w-13)*i/4;
            L(a,y-h,b,y-h-10,p.Shell,1.3f);
            R(a-.6f,y-h,1.3f,h,p.Face);
        }
        R(x-1,y-h,w+2,2,p.Shell);R(x-1,y-2,w+2,3,p.Trim);
        float sample=x+3+(w-6)*(.5f+.5f*MathF.Sin(p.Clock*1.25f));
        if(p.Running)
        {
            Q(Tone(0x92ffb3,.34f),new(sample-1,y-h),new(sample+1,y-h),new(sample+3,y-3),new(sample-3,y-3));
            L(sample,y-h,sample,y-3,p.Beacon,1.3f);
        }
        R(sample-3,y-h-2,6,5,p.Ink); R(sample-2,y-h-1,4,2,p.Gold);
    }

    private void PassengerPort(in Outpost field,in LabPaint p,int tier,int theme,int seed)
    {
        var pavement=Dye(0x26344f).Lerp(p.Shade,.42f);
        var lines=Dye(0xa0b5ca);
        // The shuttle deck is independent of the terminal. The only paved strip
        // crossing the foreground is the baggage lane, flanked by paired approach lamps.
        PortForecourt(p,pavement,lines,tier);
        PortGateway(p,tier,theme);
        PortTerminal(p,tier,theme);
        // A full round trip includes a dwell at both the docking pad and gate.
        float phase=p.Clock*.082f%1;
        float u=p.Running ? Math.Clamp(.5f-.83f*MathF.Cos(phase*MathF.Tau),0,1) : 0;
        float progress=u*u*(3-2*u);
        bool scheduled=_earth is {HasPassage:true} && !_earth.Settings.Interstellar;
        Flight? next=scheduled?OnPad(field):null;
        bool parked=next?.Stage==FlightStage.Window;
        if(scheduled)progress=next is {Stage:FlightStage.Ascent}? (float)next.Progress(_lastTick):0;
        float cx=-25-3*progress,cy=7-(tier==1?39:45)*progress;
        if(scheduled)cy=6-110*progress*progress;
        float scale=1-.47f*progress;
        float travel=p.Running ? 4*progress*(1-progress):0;
        Oval(-24,11,30,11,Dye(0x182638,.47f));Oval(-25,9,29,10,p.Ink);
        Oval(-25,8,27,9,p.Face);Oval(-25,8,25,8,p.Gold);Oval(-25,8,23,7,pavement);
        for(int i=0;i<8;i++)
        {
            float a=i*MathF.Tau/8;
            R(-26.5f+MathF.Cos(a)*26,7+MathF.Sin(a)*8,3,2,p.Beacon);
        }
        R(-31,4,2,8,lines);R(-21,4,2,8,lines);R(-29,7,8,2,lines);
        if(!scheduled || next!=null)
            Oval(-25+progress*9,9,19-10*progress,6-3*progress,Dye(0x0d1728,.62f-.34f*progress));
        // The boarding bridge retracts before the shuttle begins moving.
        float bridge=p.Running?Math.Clamp((MathF.Cos(phase*MathF.Tau)-.65f)*5,0,1):0;
        if(scheduled)bridge=parked?1:0;
        float gangway=14+bridge*24;
        R(19-gangway,4,gangway+5,8,p.Ink);
        R(20-gangway,5,gangway+3,5,p.Face);
        R(19-gangway,6,gangway+4,2,p.Screen);
        for(float x=18;x>20-gangway;x-=5)R(x,5,1.6f,6,p.Shade);
        if(!scheduled || next!=null)
            PortShuttle(p,cx,cy,scale,travel,scheduled?1:theme);
        if(scheduled && next!=null && !parked)
        {
            for(int j=0;j<8;j++)
            {
                float q=(j*.125f+p.Clock*.58f)%1;
                float side=j%2==0?1:-1;
                Oval(-25+side*(6+q*24),10-q*11,5+q*9,2+q*6,
                    Tone(0xf6f7fc,.48f*(1-q)*(1-progress)));
            }
        }
        if(p.Running && travel>.2f && !_quiet)
            for(int i=0;i<4;i++)
            {
                float f=(p.Clock*.7f+i*.25f)%1;
                float side=i%2==0?1:-1;
                Oval(-25+side*(8+15*f),9-4*f,3+4*f,1+f*2,Tone(0xdbeaff,.25f*(1-f)*travel));
            }

        float cart=-22+16*MathF.Sin(p.Clock*.72f+(seed%9));
        Oval(cart,28,10,3,Dye(0x162638,.5f));
        R(cart-8,23,16,5,p.Ink);R(cart-7,22,14,4,p.Gold);
        R(cart-5,20,5,5,p.Trim); R(cart+1,19,4,6,p.Face);
        for(int i=-1;i<=1;i+=2) R(cart+i*5-2,26,4,3,p.Ink);
        LabLight(p,-50,13,p.Gold); LabLight(p,42,16,p.Beacon);
    }

    private void PortGateway(in LabPaint p,int tier,int theme)
    {
        // The orbital transfer aperture grows out of a pair of docking beacons.
        float cx=-28,cy=-38,radius=16+3*tier;
        var rail=p.Face.Lerp(p.Shell,.25f);
        if(tier>=2)
        {
            Oval(cx,cy,radius,radius+3,p.Ink);
            Oval(cx,cy,radius-2,radius+1,p.Shade);
            Oval(cx,cy,radius-4,radius-1,p.Screen);
            Oval(cx,cy,radius-6,radius-3,Dye(0x0e1736));
            if(p.Running)
            {
                for(int i=0;i<3;i++)
                {
                    float f=(p.Clock*.32f+i/3f)%1;
                    float w=2+(radius-10)*f;
                    Oval(cx,cy,w,w*1.13f,Tone(theme==0?0xffb952u:theme==1?0xff6b6cu:0x54ffe9u,.21f*(1-f)));
                }
                for(int i=0;i<(tier==3 ? 11:6);i++)
                {
                    float a=i*2.4f+p.Clock*.77f;
                    float r=6+Hash(43+i*9)%10;
                    R(cx+MathF.Cos(a)*r-1,cy+MathF.Sin(a)*r-1,2,2,i%3==0?p.Shell:p.Beacon);
                }
            }
            for(int i=0;i<14;i++)
            {
                float a=i*MathF.Tau/14;
                float x=MathF.Sin(a),y=-MathF.Cos(a);
                float x1=cx+x*(radius-4), y1=cy+y*(radius-1);
                float x2=cx+x*radius,y2=cy+y*(radius+3);
                L(x1,y1,x2,y2,rail,3.5f);
                bool wave=p.Running && !_quiet && (int)(p.Clock*4)%14==i;
                R(x2-1.5f,y2-1.5f,3,3,wave ? p.Shell : i%2==0?p.Beacon:p.Accent);
            }
            if(tier==3)
            {
                Q(p.Ink,new(cx-9,-63),new(cx-5,-69),new(cx+5,-69),new(cx+9,-63));
                R(cx-5,-68,10,4,p.Trim);R(cx-3,-68,6,2,p.Gold);
            }
        }
        for(int i=-1;i<=1;i+=2)
        {
            float x=cx+(radius-2)*i;
            float top=tier==1?-37:-38;
            Oval(x+3,-5,8,3,Dye(0x202c42,.45f));
            Q(p.Ink,new(x-6,-5),new(x-3,top),new(x+3,top),new(x+6,-5));
            R(x-2,top+2,4,-top-9,p.Face);
            R(x-1,top+3,2,-top-13,p.Screen);
            R(x-4,-10,8,6,p.Trim);
            R(x-7,-7,14,4,p.Shade);R(x-6,-7,12,1.5f,p.Shell);
            R(x-4,top,8,5,p.Ink);R(x-3,top,6,3,p.Gold);
            if (tier==1)
            {
                L(x,-32,x-7*i,-43,p.Ink,4);
                L(x,-32,x-7*i,-43,p.Face,2);
                R(x-7*i-2,-45,4,4,p.Beacon);
            }
            if (tier==3)
            {
                L(x,-23,x+i*11,-6,p.Ink,5); L(x,-23,x+i*11,-6,rail,2);
                R(x+i*10-2,-10,5,6,p.Accent);
            }
        }
    }

    private void PortTerminal(in LabPaint p,int tier,int theme)
    {
        float x=37,y=-21-tier*10;
        Oval(38,10,27,6,Dye(0x101d36,.46f));
        Q(p.Ink,new(x-12,-3),new(x-7,y+4),new(x+7,y+4),new(x+11,-3));
        R(x-6,y+2,12,-y-7,p.Shade); R(x-6,y+2,5,-y-7,p.Face);
        for(int i=0;i<tier;i++)
        {
            R(x-7,y+11+i*7,14,4,p.Ink);
            R(x-5,y+12+i*7,10,2,p.Screen);
        }
        R(x-3,y-11,2,10,p.Ink);R(x-4,y-13,4,4,p.Gold);
        if(tier>1) { R(x+5,y-8,1.5f,8,p.Ink);R(x+4,y-9,4,2,p.Beacon); }
        Q(p.Ink,new(x-9,y+10),new(x-16,y-2),new(x+16,y-2),new(x+9,y+10));
        Q(p.Screen,new(x-8,y+6),new(x-13,y),new(x+13,y),new(x+8,y+6));
        for(int i=-1;i<=1;i++) L(x+i*8,y,x+i*6,y+6,p.Ink,1.7f);
        R(x-16,y-3,32,3,p.Trim); R(x-14,y-4,28,2,p.Shell);
        R(x-9,y+7,18,2,p.Accent);
        float w=12+3*tier;
        float left=x-w;
        R(left,-10,w*2,22,p.Ink); R(left+1,-10,w*2-2,20,p.Face);
        R(left+1,-7,w*2-2,8,p.Shade);
        for(int i=0;i<tier+3;i++)
        {
            float d=(2*w-3)/(tier+3);
            R(left+2+i*d,-6,d-1,5,i%3==0?p.Gold:p.Screen);
        }
        Q(p.Shell,new(left-2,-10),new(left+5,-18),new(x+w-5,-18),new(x+w+2,-10));
        Q(p.Trim,new(left+1,-11),new(left+5,-16),new(x+w-5,-16),new(x+w-1,-11));
        if(theme==2) { R(x-7,-17,14,4,p.Ink); R(x-6,-16,12,2,p.Accent); }
        R(left-2,-11,w*2+4,2,p.Shell);
        R(x-8,2,16,10,p.Ink);
        R(x-6,4,12,7,p.Screen); R(x-1,4,2,8,p.Shell);
        R(x-10,1,20,3,p.Accent);
        R(x-8,12,16,2,p.Shell);
        if (tier>1)
        {
            R(x+11,4,7,7,p.Ink); R(x+12,5,5,5,p.Gold);
        }
    }

    private void PortShuttle(in LabPaint p,float x,float y,float s,float travel,int theme)
    {
        // Wide forward cabin with lit passenger windows, short wingtip pods and
        // twin vertical lift jets. Size follows the climb toward the rear gate.
        var nose=new Vector2(x,y-17*s);
        var stripe=theme==1?Dye(0xce3b40):p.Accent;
        for(int side=-1;side<=1;side+=2)
        {
            float a=side*s;
            if(travel>.02f)
            {
                float jet=travel*(_quiet?8:8+MathF.Sin(p.Clock*6));
                float tx=x+side*8*s;
                Q(p.Beacon,new(tx-2*s,y+6*s),new(tx+2*s,y+6*s),new(tx,y+7*s+jet));
                L(tx,y+6*s,tx,y+6*s+jet*.76f,p.Shell,1.5f);
                if(!_quiet) Oval(tx,y+7*s+jet*.4f,3,jet*.6f,Tone(0x7eeeff,.2f));
            }
            Q(p.Ink,new(x+3*a,y-9*s),new(x+19*a,y+3*s),new(x+20*a,y+9*s),
                new(x+6*a,y+6*s),new(x+4*a,y+10*s));
            Q(p.Face,new(x+4*a,y-6*s),new(x+18*a,y+4*s),new(x+19*a,y+7*s),new(x+4*a,y+3*s));
            L(x+8*a,y-s,x+17*a,y+5*s,stripe,2*s);
            R(x+8*a-2*s,y-s,4*s,9*s,p.Ink); R(x+8*a-s,y-2*s,2*s,8*s,p.Shell);
            R(x+8*a-s,y+6*s,2*s,2*s,p.Beacon);
        }
        Q(p.Ink,nose,new(x+5*s,y-11*s),new(x+6*s,y+10*s),new(x-6*s,y+10*s),new(x-5*s,y-11*s));
        Q(p.Shell,new(x,y-15*s),new(x+4*s,y-10*s),new(x+4*s,y+8*s),new(x-4*s,y+8*s),new(x-4*s,y-10*s));
        R(x-4*s,y-10*s,8*s,4*s,p.Ink); R(x-3*s,y-9*s,6*s,2*s,p.Screen);
        R(x-s,y-5*s,2*s,10*s,stripe);
        for(int i=0;i<3;i++)
        {
            R(x-4*s,y+(-5+4*i)*s,2*s,2*s,p.Ink);
            R(x+2*s,y+(-5+4*i)*s,2*s,2*s,p.Ink);
        }
        R(x-4*s,y+6*s,8*s,3*s,stripe);
    }
}
