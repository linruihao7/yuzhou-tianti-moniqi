using System;
using Godot;

public partial class VistaVillage
{
    // The town owns the paving and the local fleet. The long-distance carriers
    // below keep their regional livery when they cross another town's boundary.
    private readonly record struct StreetFinish(uint Edge,uint Curb,uint Road,uint Stripe,
        uint Body,uint Roof,uint Light);
    private static readonly StreetFinish[] StreetFinishes =
    [
        new(0x693827,0xc87b50,0x967155,0xffcb7b,0x94342a,0xd55732,0xffcc6b),
        new(0x171e2c,0x606777,0x323a49,0xfea239,0x263042,0x77778a,0xff9234),
        new(0x594c39,0xffddb0,0xb9a082,0xffedcd,0xe9cf93,0x278579,0xffe28a),
        new(0x344e64,0xb7d8e6,0x485c71,0xf4f9ff,0xe6f8ff,0x286ab2,0x9ae7ff),
        new(0x744233,0xe9bc89,0x8a5e4d,0xffe7af,0xffad62,0x46855a,0xffdf8b),
        new(0x180e38,0x8043a8,0x291d4b,0xff7eda,0xd64196,0x422479,0x5efffd),
        new(0x327978,0xf4fff1,0x579b9d,0xecffe5,0xe1fff5,0x338f81,0x63ffe4),
        new(0x352725,0xb48140,0x203c3d,0xf7ce74,0x184341,0xd59450,0xffdb6b),
        new(0x4256a2,0xbadfff,0x5b5eae,0xebdcff,0xb5eaff,0x7e61d1,0xe4bbff),
        new(0x150f27,0xb68137,0x302c3f,0xffdf83,0x2d253c,0xf4b744,0xffdf65),
        new(0x882d46,0xfffbec,0x895c70,0xffdae5,0xfff6ef,0xc52547,0xff5c80),
        new(0x211742,0x6650bb,0x2a346a,0x8cfae6,0x482684,0x956bfd,0x54ffea)
    ];

    // Vehicles are visual commuters. Their clocks follow the same pause and speed controls
    // as the residents; actual grain, migration and knowledge still come from the town ledger.
    private void CityRoads(Town t,int age,bool front)
    {
        if(age<4) return;
        DrawSetTransform(t.Center,0,t.Stretch);
        bool future=age>=6;
        float clock=_time+t.Region*3.71f+t.Civ*1.37f;
        int theme=t.Buildings.Theme;
        var finish=StreetFinishes[(age-4)*3+theme];
        var district=t.Art;
        if(district is {PublicWorks:true,Public:>=6} a0)
        {
            var c=Craft(a0.School.Focus);
            finish=new(c.Ink,c.Wall,c.Side,c.Rim,c.Wall,c.Roof,a0.School.Operating?c.Signal:c.Wall);
        }
        var edge=Dye(finish.Edge);
        var curb=Dye(finish.Curb);
        var road=Dye(finish.Road);
        var stripe=future || age==5 && theme==2 ? Tone(finish.Stripe) : Dye(finish.Stripe);
        var clear=curb.Lerp(Dye(0xffffff),.7f);
        var lamp=Tone(finish.Light);
        if(!front)
        {
            // Each outer street curves down to the lower avenue or the station.
            float bottom=age==5 ? 83.5f : 68;
            for(int side=-1;side<=1;side+=2)
            {
                var bend=new Vector2[14];
                for(int i=0;i<=6;i++)
                {
                    float a=i*MathF.PI/12;
                    float x=side*(136+15*MathF.Sin(a));
                    bend[i]=new(x,18-15*MathF.Cos(a));
                    bend[13-i]=new(x,bottom-15+15*MathF.Cos(a));
                }
                DrawPolyline(bend,edge,20);
                DrawPolyline(bend,curb,18);
                DrawPolyline(bend,road,13);
                if(age!=4)
                {
                    for(int i=1;i<13;i+=3)
                        DrawLine(bend[i],bend[i+1],stripe,1.25f);
                    for(float y=20;y<bottom-19;y+=11)
                        R(side*151-.6f,y,1.2f,5,stripe);
                }
                // Distinct pavements continue up both sides of town.
                float bx=side*161;
                R(bx-3,28,7,19,edge); R(bx-2,27,5,18,curb);
                for(int n=0;n<3;n++)
                {
                    float fy=30+n*5;
                    if(age==4 && theme==1) L(bx-2,fy+2,bx+2,fy-1,stripe,2.3f);
                    else if(age==7 || theme==2 && age>=5)
                    {
                        Q(edge,new(bx-4,fy),new(bx,fy-5),new(bx+4,fy),new(bx,fy+3));
                        L(bx-2,fy,bx,fy-3,lamp,1.5f); L(bx,fy-3,bx+2,fy,stripe,1.5f);
                    }
                    else
                    {
                        Oval(bx,fy,4.5f,3.6f,Dye(0x3e7546));
                        Oval(bx-1,fy-1,3.2f,2.3f,Dye(0x8dbc4b));
                        R(bx+1,fy-2,1.8f,1.8f,Dye(n==1 ? 0xff855du : 0xffed8cu));
                    }
                }
                R(bx-1,4,2,15,edge);
                R(bx-4,2,8,5,edge); R(bx-3,3,6,3,lamp);
                if(_light<.55f) Oval(bx,5,9,7,Tone(finish.Light,.23f));
                for(int z=0;z<5;z++)
                    R(side*151-6+z*2.6f,19,1.5f,4,clear);
            }
            // The boulevard and two smaller north/south streets bound the civic square.
            for(int pass=0;pass<3;pass++)
            {
                float w=pass==0 ? 12 : pass==1 ? 11 : 7;
                var pigment=pass==0 ? edge : pass==1 ? curb : road;
                R(-137,3-w,274,w*2,pigment);
                for(int x=-50;x<=50;x+=100)
                    R(x-w*.73f,-61,w*1.46f,143,pigment);
            }
            if(age==4)
            {
                for(int x=-134;x<134;x+=8)
                {
                    if(theme==0) { R(x,-1,4,1.5f,edge); R(x+2,6,5,1.5f,curb); }
                    else if(theme==1) { L(x,-4,x+3,-7,stripe,2); L(x,13,x+3,10,stripe,2); }
                    else { R(x,-4,1,14,edge); R(x,3,8,.7f,edge); }
                }
                return;
            }
            if(future || theme==2)
            {
                for(int y=-4;y<=10;y+=14)
                {
                    R(-136,y,272,1.4f,lamp);
                    if(theme==2) R(-136,y+2,272,1, stripe);
                }
            }
            else if(theme==1)
            {
                for(int x=-133;x<136;x+=15)
                {
                    R(x,11,10,3,Dye(0x47683b));
                    R(x+1,10,8,2,Dye(0x91ba50));
                }
            }
            for(int x=-133;x<132;x+=12)
                if(Math.Abs(Math.Abs(x)-50)>10) R(x,2.5f,6,1.2f,stripe);
            for(int x=-50;x<=50;x+=100)
            {
                for(int y=-56;y<78;y+=12)
                    if(Math.Abs(y-3)>12) R(x-.55f,y,1.1f,6,stripe);
                for(int i=0;i<5;i++)
                {
                    R(x-13,i*3-4,5,1.5f,clear);
                    R(x+8,i*3-4,5,1.5f,clear);
                }
                for(int k=-1;k<=1;k+=2)
                {
                    float post=x+16*k;
                    R(post-1,6,2,10,edge);
                    R(post-2,4,4,5,Dye(0x23343f));
                    R(post-1,5,2,2,Tone(k<0 ? 0xff5843u : 0xbafd67u));
                }
            }
            if(age==5)
            {
                R(-137,74,274,19,edge);
                R(-137,75,274,17,curb);
                R(-137,77,274,13,road);
                for(int x=-134;x<132;x+=13) R(x,83,7,1.3f,stripe);
            }
            // Two-way traffic follows the street's centreline, including both
            // quarter circles. In a rail city it terminates under the station roofs.
            float straight=bottom-33,arc=15*MathF.PI/2;
            float half=272+straight+2*arc;
            float loop=age==5 ? half*2 : 2*half-272;
            int cars=age==5 ? 10 : 6;
            for(int i=0;i<cars;i++)
            {
                int dir=i%2==0 ? -1 : 1;
                float s=(clock*(future ? 62 : 46)+loop*i/cars)%loop;
                if(dir<0) s=(loop-s)%loop;
                if(age!=5) s=(s+half+272)%(2*half);
                bool lower=s>=half;
                if(lower) s-=half;
                Vector2 at,tangent;
                if(s<272) { at=new(s-136,3); tangent=Vector2.Right; }
                else if(s>=272+arc && s<272+arc+straight)
                {
                    at=new(151,18+s-272-arc);
                    tangent=Vector2.Down;
                }
                else
                {
                    bool last=s>=272+arc+straight;
                    float a=(s-272-(last ? straight : 0))/15;
                    at=new(136+15*MathF.Sin(a),(last ? bottom-15 : 18)-15*MathF.Cos(a));
                    tangent=new(MathF.Cos(a),MathF.Sin(a));
                }
                if(lower) { at=new(-at.X,bottom+3-at.Y); tangent=-tangent; }
                tangent*=dir;
                at+=new Vector2(-tangent.Y,tangent.X)*3.4f;
                var direction=(tangent*t.Stretch).Normalized();
                int mirror=direction.X>=0?1:-1;
                DrawSetTransform(t.Point(at),(direction*mirror).Angle(),new Vector2(mirror,1)*t.Scale*.88f);
                if(district is {PublicWorks:true,Public:>=4} fleet)RouteCoach(fleet,i,false,clock);
                else LocalCoach(finish,age,theme,i);
            }
            return;
        }

        // The viaduct touches down in two terminal shelters. Its shadow stays on the ground.
        if(age!=5)
        {
            R(-139,84,278,9,Dye(0x20333b,.32f));
            Color rail=edge;
            if(future)
            {
                for(int x=-112;x<=112;x+=56)
                {
                    if(theme==0)
                    {
                        Q(edge,new(x-10,84),new(x+10,84),new(x+3,93),new(x-3,93));
                        Q(curb,new(x-7,85),new(x+6,85),new(x,92));
                    }
                    else if(theme==1)
                    {
                        L(x-6,84,x+4,93,edge,5); L(x+6,84,x-4,93,curb,4);
                        L(x+4,85,x-4,92,lamp,1.5f);
                    }
                    else
                    {
                        Q(edge,new(x-6,88),new(x,83),new(x+6,88),new(x,94));
                        R(x-2,85,4,6,lamp);
                    }
                    R(x-6,92,13,2,edge);
                }
                R(-144,78,288,8,rail);
                R(-144,78,288,4,curb); R(-144,83,288,1.7f,lamp);
                if(theme==2) R(-144,79,288,1.2f,stripe);
                if(theme==1) for(int x=-130;x<132;x+=14) L(x,78,x+4,82,edge,2);
            }
            else
            {
                R(-144,78,288,11,edge);
                for(int x=-142;x<=142;x+=6)
                {
                    R(x,78,3,11,rail);
                    R(x+2,78,1,11,curb);
                }
                for(int y=80;y<=86;y+=6)
                {
                    R(-144,y,288,2.4f,rail);
                    R(-144,y,288,1,Dye(0xcad1d0));
                }
            }
            float center=93*MathF.Sin(clock*(future ? .86f : .55f)+.37f);
            for(int i=0;i<3;i++)
            {
                _surfaceOrigin=t.Point(new(center+(1-i)*23,future ? 79 : 85));
                DrawSetTransform(_surfaceOrigin,0,t.Stretch);
                if(district is {PublicWorks:true,Public:>=7} line)RouteCoach(line,i,true,clock);
                else LocalTrain(finish,age,theme,i,clock);
            }
            _surfaceOrigin=t.Center;
            DrawSetTransform(t.Center,0,t.Stretch);
            for(int side=-1;side<=1;side+=2)
            {
                int x=side*137;
                R(x-11,85,22,4,rail);
                R(x-9,70,3,16,rail); R(x+6,70,3,16,rail);
                StationRoof(x,age,theme,finish);
            }
        }
        for(int x=-112;x<=112;x+=56)
        {
            R(x,79,2,15,edge); R(x-1,92,4,2,edge);
            if(theme==0) { R(x,78,7,2,edge); R(x+3,80,5,2,lamp); }
            else if(theme==1)
            {
                L(x-4,77,x+1,82,edge,2); L(x+1,82,x+6,77,edge,2);
                R(x-5,76,4,2,lamp); R(x+4,76,4,2,lamp);
            }
            else
            {
                Oval(x+1,79,4,4,edge); Oval(x+1,79,2.7f,2.7f,lamp);
                if(age>=5) R(x+1,82,1,8,lamp);
            }
            if(_light<.67f) Oval(x+(theme==0 ? 5 : 1),82,9,6,Tone(finish.Light,(.67f-_light)*.48f));
        }
    }
    private void LocalCoach(StreetFinish finish,int age,int theme,int i)
    {
        var glass=Dye(finish.Edge);
        var enamel=Dye(i%3==0 ? finish.Roof : i%3==1 ? finish.Body : finish.Curb);
        var light=Tone(finish.Light);
        int left=i%5==4 ? -12 : -7;
        if(age==5)
        {
            EnterNative();
            TransportSprites.Car(this,i,_light);
            ExitNative();
            R(left+1,-4,5-left,3,enamel);
            if(theme==0)
            {
                R(left+2,-9,2-left,2,glass); R(left+2,-9,1-left,1,light);
                R(0,-4,2,2,light);
            }
            else if(theme==1)
            {
                R(left+2,-9,1-left,2,Dye(0xffe4b1));
                R(left+3,-9,3,2,enamel); R(left+2,-3,4-left,1,Dye(0xffdf9b));
            }
            else
            {
                R(left,-2,6-left,1,light);
                R(left+2,-8,2-left,2,Dye(finish.Roof)); R(left+4,-8,3,1,Tone(0xf781ff));
            }
            return;
        }

        Oval(-1,1,9,2,Dye(0x0d1831,.45f));
        if(theme==0)
        {
            Oval(0,-4,8,4.5f,enamel); Oval(0,-6,5.6f,2.6f,glass);
            R(-3,-7,4,1,light); R(-6,-2,12,1.5f,light);
        }
        else if(theme==1)
        {
            Q(enamel,new(left,-8),new(4,-6),new(9,-2),new(-6,-1));
            Q(glass,new(-4,-7),new(4,-6),new(6,-4),new(-1,-4));
            L(left,-8,-3,-4,light,1.5f); R(-5,-2,10,1.3f,light);
        }
        else
        {
            Q(enamel,new(-8,-5),new(-3,-9),new(3,-9),new(8,-4),new(2,-1),new(-4,-1));
            R(-4,-7,8,3,glass); R(-6,-3,11,1.6f,light);
            R(-9,-5,3,3,light); R(6,-5,3,3,light);
        }
        if(_light<.46f) Q(Tone(finish.Light,.23f),new(6,-4),new(18,-6),new(18,0),new(6,-2));
    }

    private void LocalTrain(StreetFinish finish,int age,int theme,int unit,float clock)
    {
        var body=Dye(finish.Body);
        var shell=Dye(finish.Roof);
        var rim=Dye(finish.Edge);
        var glow=Tone(finish.Light);
        if(age==4)
        {
            // Keep the steam plume, wheel motion and connecting rods.
            EnterNative();
            TransportSprites.Train(this,age,unit,clock,_light);
            ExitNative();
            if(unit==0)
            {
                R(-11,-16,11,3,shell);
                R(3,-18,7,2,theme==1 ? glow : shell);
                R(-2,-10,11,5,body); R(-2,-10,10,1.5f,shell);
                R(1,-10,2,5,glow);
            }
            else
            {
                R(-10,-13,21,9,body); R(-11,-15,22,3,shell);
                if(theme==1)
                {
                    for(int i=-8;i<=8;i+=5) L(i,-13,i+4,-7,glow,1.6f);
                }
                else
                {
                    for(int x=-8;x<=8;x+=4)
                    {
                        R(x,-11,3,5,rim); R(x,-11,2,3,glow);
                    }
                    if(theme==2) { R(-7,-17,14,3,shell); R(-5,-17,10,1,Dye(0xffedbd)); }
                }
            }
            return;
        }
        float left=unit==2 ? -5 : -11, right=unit==0 ? 4 : 11;
        R(-11,-2,23,4,Dye(0x1c2034,.37f));
        if(theme==0)
        {
            Q(body,new(-12,-2),new(left,-10),new(left+3,-13),new(right,-13),new(11,-5),new(12,-1));
            R(left,-13,right-left,2,shell);
            if(age==7) DrawArc(new(0,-8),6,0,MathF.Tau,14,glow,1.4f);
        }
        else if(theme==1)
        {
            Q(body,new(-12,-2),new(left,-14),new(right,-11),new(13,-3),new(10,-1));
            Q(shell,new(left,-17),new(right,-11),new(left,-9));
            R(-11,-5,21,3,shell);
        }
        else
        {
            Q(body,new(-12,-4),new(left,-11),new(left+3,-15),new(right-3,-15),
                new(right,-12),new(12,-4),new(9,-1),new(-10,-1));
            R(left,-12,right-left,2,shell);
            L(left+3,-15,right-3,-15,glow,1.5f);
        }
        R(left,-10,right-left,5,rim);
        for(float x=left+1;x<right-2;x+=4)
            R(x,-9,2.4f,2.8f,_light<.48f ? glow : shell.Lerp(Dye(0xe8ffff),.55f));
        R(-10,-3,20,1.6f,glow);
        if(unit==0) L(right,-9,9,-5,rim,2.4f);
        if(unit==2) L(left,-9,-9,-5,rim,2.4f);
    }

    private void StationRoof(float x,int age,int theme,StreetFinish finish)
    {
        Color baseCoat=Dye(finish.Edge), body=Dye(finish.Body),roof=Dye(finish.Roof),lamp=Tone(finish.Light);
        R(x-13,68,26,5,baseCoat);
        if(age==4)
        {
            if(theme==0)
            {
                Q(body,new(x-15,69),new(x,58),new(x+15,69));
                L(x-15,69,x,58,roof,3); L(x,58,x+15,69,roof,3);
                R(x-2,63,4,4,lamp);
            }
            else if(theme==1)
            {
                R(x-14,61,28,8,body);
                for(int i=-13;i<12;i+=6) L(x+i,67,x+i+4,62,lamp,2);
                R(x-15,59,30,3,roof);
            }
            else
            {
                Oval(x,67,13,7,roof); R(x-13,66,26,3,body);
                Oval(x,63,5,5,baseCoat); Oval(x,63,4,4,lamp);
                L(x,60,x,63,baseCoat,1); L(x,63,x+2,64,baseCoat,1);
            }
        }
        else if(theme==0 && age==7)
        {
            DrawArc(new(x,66),10,0,MathF.Tau,20,baseCoat,5);
            DrawArc(new(x,66),10,0,MathF.Tau,20,lamp,2.5f);
            R(x-16,66,32,3,roof);
        }
        else if(theme==0 || theme==1 && age==7)
        {
            Q(body,new(x-16,69),new(x-5,age==7 ? 49 : 55),new(x+1,64),new(x+16,69));
            Q(roof,new(x-5,age==7 ? 49 : 55),new(x+1,64),new(x-2,68));
            Q(roof,new(x-2,68),new(x+1,64),new(x+16,69));
            L(x-15,68,x-5,age==7 ? 49 : 55,lamp,1.4f);
        }
        else if(theme==1)
        {
            Oval(x,65,15,7,body); Oval(x,63,12,4,roof);
            L(x-12,70,x+10,60,lamp,2.2f);
            L(x-10,60,x+12,70,lamp,1.6f);
        }
        else
        {
            for(int i=-1;i<=1;i++)
            {
                float u=x+i*8,top=i==0 ? 53 : 59;
                Q(body,new(u-5,68),new(u,top),new(u+5,68));
                Q(roof,new(u,68),new(u,top),new(u+5,68));
                L(u-5,68,u,top,lamp,1.5f);
            }
        }
        R(x-10,70,20,1.7f,lamp);
    }
}

// A common scale and palette keep regional transport and urban traffic visually connected.
internal static class TransportSprites
{
    public static void Position(Node2D owner,Vector2 center,Vector2 direction,float size)
    {
        int sign=direction.X>=0 ? 1 : -1;
        owner.DrawSetTransform(center,(direction*sign).Angle(),new Vector2(sign*size,size));
    }

    private static Color Tint(uint rgb,float light) =>
        new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f)*
        new Color(.28f+.72f*light,.42f+.58f*light,.65f+.35f*light);

    public static void Car(Node2D owner,int index,float light)
    {
        void Box(float x,float y,float w,float h,Color c) => owner.DrawRect(new Rect2(x,y,w,h),c);
        Color body=Tint((index%5) switch
        {
            0=>0xef593du, 1=>0xffc23du, 2=>0xe9f0eau, 3=>0x48c4d1u, _=>0x3879b8u
        },light);
        var frame=Tint(0x27354a,light);
        bool bus=index%5==4;
        int l=bus ? -12 : -7;
        Box(l+1,-1,8-l,4,new Color(0,0,0,.33f));
        Box(l,-5,7-l,6,frame); Box(l+1,-5,5-l,5,body);
        Box(l+2,-7,1-l,4,frame);
        Box(l+2,-8,1-l,2,body.Lightened(.26f));
        Box(l+3,-6,-l,2,light<.45f ? new Color("ffdb92") : Tint(0x9ad7ee,light));
        for(int x=l+5;x<2;x+=4) Box(x,-6,1,3,frame);
        Box(l+2,0,3,2,frame); Box(3,0,3,2,frame);
        Box(5,-4,2,2,new Color("ffefb2")); Box(l,-3,1.5f,2,new Color("f04033"));
        if(light<.46f)
            owner.DrawColoredPolygon([new(7,-3),new(18,-5),new(18,1),new(7,-1)],new Color(1,.89f,.55f,.26f));
    }

    public static void Train(Node2D owner,int age,int unit,float clock,float light)
    {
        void Box(float x,float y,float w,float h,Color c) => owner.DrawRect(new Rect2(x,y,w,h),c);
        bool steam=age==4;
        Color frame=Tint(0x1e3042,light);
        Color lamp=new("ffdf91");
        Color cream=Tint(0xeaf4f8,light);
        Color accent=steam ? Tint(0xbe3926,light) : new Color(age==6 ? "51e7f7" : "ffd272");
        Box(-12,-2,24,4,new Color(0,0,0,.33f));
        if(steam)
        {
            Box(-12,-4,24,3,frame);
            Box(-11,-5,22,2,accent);
            if(unit==0)
            {
                Box(-10,-14,9,10,frame); Box(-9,-12,6,4,lamp);
                Box(-11,-15,11,2,accent); Box(-2,-10,12,6,frame);
                Box(-1,-10,10,1.6f,Tint(0x53768c,light));
                Box(5,-17,3,9,frame); Box(4,-17,5,2,frame);
                Box(10,-9,2,3,lamp); Box(1,-10,1,6,lamp);
                for(int i=0;i<4;i++)
                {
                    float v=(clock*.85f+i*.25f)%1;
                    var p=new Vector2(6-v*15,-19-12*v);
                    owner.DrawCircle(p,2+4*v,new Color(.95f,.94f,.86f,(1-v)*.68f));
                }
            }
            else
            {
                Box(-10,-13,21,9,unit==1 ? accent : Tint(0x325a65,light));
                Box(-11,-14,22,2,frame);
                for(int i=-8;i<=8;i+=4) Box(i,-11,2.7f,4,lamp);
            }
            for(int x=-7;x<10;x+=7)
            {
                owner.DrawCircle(new(x,-1.5f),3.3f,frame);
                owner.DrawCircle(new(x,-1.5f),2,accent);
            }
            float w=MathF.Sin(clock*11);
            owner.DrawLine(new(-7,-1+w),new(7,-1+w),cream,1.3f);
            return;
        }
        float left=unit==2 ? -4 : -11, right=unit==0 ? 4 : 11;
        owner.DrawColoredPolygon([new(-11,-2),new(left,-11),new(right,-11),new(12,-3),new(11,-1),new(-10,-1)],cream);
        Box(-11,-3,22,2,frame); Box(-10,-4,21,1.6f,accent);
        Box(left,-9,right-left,4,frame);
        for(float x=left+1;x<right-2;x+=4) Box(x,-8,2.5f,2.5f,light<.5f ? lamp : Tint(0x6497bc,light));
        if(unit==0) owner.DrawLine(new(3,-9),new(8,-5),frame,2.6f);
        if(unit==2) owner.DrawLine(new(-4,-9),new(-8,-5),frame,2.6f);
    }
}
