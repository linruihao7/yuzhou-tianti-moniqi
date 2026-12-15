using Cosmos.Core;
using Godot;
using System;

public partial class VistaVillage
{
    // All coordinates fall inside the 190 x 127 dry ellipse that the terrain
    // generator reserves BEFORE adding waterways, individual trees or crags.
    // Even two half-width camps leave a gap between the outer guy ropes.
    private static bool OnEncampment(TrailStage stage,Vector2 p,float allowance)
    {
        float w=stage>=TrailStage.Road?106:stage>=TrailStage.Store?72:55;
        return Math.Abs(p.X)<=w+allowance && p.Y>=-62-allowance && p.Y<=38+allowance;
    }

    internal bool FrontierDry(long id)
    {
        if(_survey==null)return false;
        foreach(var t in _journeys)
        {
            if(t.PlanetId!=_planet || t.Id!=-id || !Encamped(t))continue;
            var center=CampSite(t);
            for(int y=-43;y<=43;y+=2)
            for(int x=-109;x<=109;x+=2)
                if(_survey.At(center+new Vector2(x,y)*CampScale(t))!=0)return false;
            return true;
        }
        return false;
    }

    private void SurveyStake(float x,float y,Color tint)
    {
        var wood=Dye(0x5c3624);
        Oval(x+3,y,7,2,Dye(0x493b35,.43f));
        L(x-4,y,x,y-9,wood,2);L(x+4,y,x,y-9,wood,2);
        R(x-1,y-26,2,25,wood);
        float wind=_quiet?0:1.7f*MathF.Sin(_time*3+x);
        Q(tint,new(x+1,y-25),new(x+16,y-24+wind),new(x+11,y-20+wind),
            new(x+16,y-16+wind),new(x+1,y-17));
        R(x+2,y-24,3,6,Dye(0xffedc4));
        R(x-1.5f,y-28,3,3,Dye(0xffc154));
    }

    private void DrawCaravanPiece(CaravanPiece item)
    {
        bool bay=item.Trip.CivId==0;
        var origin=Home(item.Trip.CivId,item.Trip.Origin)?.Art;
        var tint=origin is {PublicWorks:true} a?Dye(Craft(a.School.Focus).Roof):Dye(bay?0xd66038u:0x328d9du);
        DrawSetTransform(item.Foot,0,new(item.Sign,1));
        if(item.Index==0)
        {
            int age=CityAges.At(_earth!,item.Trip.CivId);
            if(age>=4)FieldRover(0,0,PanelTint(item.Trip.CivId,item.Trip.Target,age),
                item.Trip.Food,item.Trip.Tools,item.Stride);
            else TrailCart(0,0,tint,item.Trip.Food,item.Trip.Tools,item.Stride);
            if(origin is {PublicWorks:true} city)CargoTail(-10,-11,city.School.Focus,
                Pigments(city.School.Focus,city.School.Operating),city.Changed,item.Stride);
            return;
        }
        Pathfinder(0,0,item.Index,tint,item.Stride,false);
    }

    // Clothes and packs are projected shares of the people still assigned
    // to this expedition. This does not insert simulated workers in either city.
    private void Pathfinder(float x,float y,int n,Color tint,float gait,bool building)
    {
        float stride=building?0:MathF.Sin(gait);
        var dark=Dye(0x332831);
        var face=Dye(Skin[(n+3)%Skin.Length]);
        var sun=Dye(0xffdc89);
        Oval(x+1,y,6,2,Dye(0x302f2b,.46f));
        R(x-3+1.7f*stride,y-4,2.5f,4,dark);
        R(x+.8f-1.7f*stride,y-4,2.5f,4,dark);
        y-=Math.Abs(stride)*1.1f;
        R(x-4,y-11,8,8,dark);
        R(x-3,y-10,6,5,n%3==0?Dye(0x677053):tint);
        R(x-2,y-10,1.4f,5,tint.Lightened(.35f)); R(x-2,y-5,3,1,sun);
        R(x-4.3f,y-16.8f,9.2f,7,dark);
        R(x-3,y-15,7,4.5f,face);R(x-4,y-15,2.4f,5,dark);
        R(x-.8f,y-13.6f,1.35f,1.7f,dark);R(x+2.6f,y-13.6f,1.1f,1.7f,dark);
        R(x-5,y-18.6f,9,4,Dye(0xaf743e));R(x-4,y-19.2f,7.5f,2,sun);
        R(x-6,y-16.8f,13,2,Dye(0xf3b757));
        if(!building)
        {
            R(x-7.5f,y-11,5.5f,7,dark);R(x-6.5f,y-10,4.2f,5,Dye(0x9b652d));
            R(x-7.5f,y-12,5,2.8f,Dye(0xede6bf));R(x-5,y-12,1.2f,7,Dye(0x644325));
            R(x+1+stride,y-8,3,3,face);
            if(n==1)
            {
                L(x+6,y-13,x+5+stride*1.5f,y+1,Dye(0x6c442e),1.6f);
                R(x+5,y-17,1.5f,6,dark);
                if(_light<.64f)
                {
                    Oval(x+6,y-12,10,10,Tone(0xffb342,.22f));
                    R(x+4,y-15,4,5,Tone(0xffdb79));
                }
                R(x+3.6f,y-13,3.7f,2,tint);
            }
        }
        else
        {
            float swing=_quiet?0:MathF.Sin(_time*7+n)*.83f;
            float u=x+4+6*MathF.Cos(swing),v=y-10+6*MathF.Sin(swing);
            L(x+3,y-7,u,v,Dye(0x774621),2);R(u-1.8f,v-2.6f,3.8f,5,Dye(0x4c5662));
            R(u-1.8f,v-2.6f,3.8f,1.4f,Dye(0xb9c8c8));R(x+2,y-9,3,3,face);
        }
    }

    private void TrailCart(float x,float y,Color flag,int food,int tools,float gait)
    {
        var edge=Dye(0x472e2d);
        var oak=Dye(0xa46132);
        var trim=Dye(0xe9b962);
        Oval(x+2,y,17,3,Dye(0x37262a,.5f));
        R(x-12,y-12,24,9,edge);R(x-11,y-11,22,6,oak);
        L(x+11,y-5,x+19,y-7,edge,2);
        R(x-11,y-19,1.5f,8,edge); R(x-16,y-19,6,5,flag);
        int packs=Math.Clamp((food+1)/2,0,3);
        for(int k=0;k<packs;k++)
        {
            float a=x-6+6*k;
            Oval(a,y-12,3.9f,5,edge);Oval(a,y-12,3.2f,4.4f,Dye(0xf9d286));
            R(a-2,y-18,4,2,trim); R(a-2,y-16,4,1,oak);
        }
        for(int i=0;i<Math.Min(2,tools);i++)
        {
            float a=x+6+i*3;
            L(a-2,y-11,a+2,y-20,oak,1.7f);R(a-1,y-21,6,2.5f,Dye(0x80909c));
            R(a-1,y-21,6,1,Dye(0xd3e2de));
        }
        R(x-12,y-10,24,5,oak);R(x-12,y-10,24,1.4f,trim);
        R(x-12,y-6,24,1.6f,edge);
        for(int i=0;i<2;i++)
        {
            float u=x-7+14*i;
            R(u-1,y-11,2,7,edge);
            Oval(u,y-3,4.2f,4.2f,edge);Oval(u,y-3,3.1f,3.1f,Dye(0xba7943));
            var axis=Vector2.FromAngle(gait)*2.7f;
            DrawLine(new Vector2(u,y-3)-axis,new Vector2(u,y-3)+axis,trim,1.5f);
            R(u-.8f,y-4,1.6f,1.6f,edge);
        }
    }

    private void Tent(float x,float y,float k,Color cloth)
    {
        var ridge=Dye(0x49332e);
        var gold=Dye(0xe5b365);
        var shade=cloth.Darkened(.24f);
        Vector2 P(float u,float v)=>new(x+k*u,y+k*v);
        Oval(x+3*k,y,24*k,6*k,Dye(0x433b31,.39f));
        DrawLine(P(-4,-25),P(-26,3),gold,1.3f*k);
        DrawLine(P(6,-22),P(26,1),gold,1.3f*k);
        R(x-27*k,y,2*k,5*k,ridge);R(x+25*k,y-2*k,2*k,5*k,ridge);
        Q(ridge,P(-22,0),P(-7,-24),P(7,-24),P(22,0));
        Q(shade,P(-19,-1),P(-6,-23),P(6,-23),P(-6,-1));
        Q(cloth,P(-7,-1),P(6,-22),P(19,-1));
        Q(ridge,P(-1,-1),P(6,-16),P(12,-1));
        Q(shade,P(6,-16),P(14,-2),P(8,-5));
        DrawLine(P(-7,-24),P(9,-24),gold,1.8f*k);
        DrawLine(P(-20,-2),P(-6,-22),cloth.Lightened(.2f),1.6f*k);
        DrawLine(P(6,-22),P(19,-2),gold,1.6f*k);
        R(x-20*k,y-4*k,16*k,2*k,gold);
        R(x+1*k,y-1*k,9*k,2*k,Dye(0xd19554));
    }

    private void LeanStore(float x,float y,int food,Color roof)
    {
        var edge=Dye(0x55322a);
        var oak=Dye(0xa46030);
        var light=Dye(0xe2b766);
        Oval(x+4,y,25,6,Dye(0x38332e,.4f));
        R(x-19,y-17,38,18,edge);
        for(int i=0;i<5;i++)R(x-18,y-15+3*i,36,2.5f,oak);
        R(x-8,y-15,18,15,Dye(0x352b29));
        for(int i=0;i<Math.Min(6,food);i++)
        {
            var u=x-5+i%3*5;var v=y-4-i/3*5;
            R(u-2,v-2,4.4f,5,Dye(0xffd889));R(u-2,v-3,3.4f,1.6f,light);
        }
        for(int i=0;i<4;i++){R(x-20+13*i,y-21,2,24,edge);R(x-19+13*i,y-17,1,17,light);}
        Q(edge,new(x-23,y-14),new(x-16,y-28),new(x+14,y-28),new(x+23,y-14));
        Q(roof,new(x-21,y-16),new(x-15,y-27),new(x+13,y-27),new(x+21,y-16));
        for(int i=0;i<6;i++)L(x-13+i*5,y-26,x-18+i*7,y-16,roof.Lightened(.23f));
        R(x-22,y-16,44,1.6f,light);
        R(x-17,y-2,34,1.6f,light); R(x-12,y,24,1.8f,oak);
        L(x-15,y-12,x-10,y-4,light,1.3f);L(x+11,y-5,x+17,y-12,light,1.3f);
    }

    private void CampWell(float x,float y,bool wet)
    {
        var edge=Dye(0x49342e);
        var oak=Dye(0x9d6738);
        var tile=Dye(0xd68b4a);
        Oval(x+2,y,11,5,Dye(0x434333,.47f));
        R(x-8,y-6,16,7,Dye(0x707679));
        for(int i=0;i<4;i++)R(x-7+4*i,y-4,3,3,Dye(0xc4b292));
        Oval(x,y-6,9,3,Dye(0xe9d9ba));Oval(x,y-6,6.5f,2,wet?Dye(0x4a9da9):edge);
        R(x-8,y-20,2.3f,16,edge);R(x+6,y-20,2.3f,16,edge);
        R(x-9,y-15,20,2.3f,oak);
        float drop=wet && !_quiet?2.5f+2.4f*MathF.Sin(_time*1.8f):2;
        R(x-1,y-14,1,drop+1,edge);R(x-3,y-14+drop,5,4,oak);R(x-3,y-14+drop,5,1,Dye(0xffc878));
        Q(edge,new(x-12,y-18),new(x,y-27),new(x+12,y-18));
        Q(tile,new(x-9,y-19),new(x,y-25),new(x+9,y-19));
        R(x-11,y-19,22,1.6f,Dye(0xeec879));
    }

    private void FrameHut(float x,float y,bool roof,bool restored,Color shade)
    {
        var deep=Dye(0x4d362d);var plank=Dye(0xac6737);var gleam=Dye(0xe3b978);
        Oval(x+2,y+1,22,5,Dye(0x433528,.45f));
        R(x-16,y-3,33,6,Dye(0x6e675d));
        for(int k=0;k<6;k++)
            R(x-16+5.5f*k,y-3,5,4,Dye(restored?0xaaa28bu:0xd9bb8cu));
        if(roof)
        {
            R(x-15,y-20,30,18,Dye(0xf9dfab));
            R(x+4,y-20,11,18,Dye(0xc29468));
        }
        for(int k=0;k<4;k++){R(x-16+k*10,y-20,2,19,deep);R(x-15+k*10,y-18,1,16,plank);}
        R(x-17,y-21,34,2.5f,deep);
        L(x-16,y-20,x,y-30,deep,2.6f);L(x,y-30,x+16,y-20,deep,2.6f);
        if(!roof)
        {
            L(x-15,y-3,x-6,y-20,plank,2);L(x-16,y-18,x-6,y-3,plank,1.8f);
            L(x+5,y-3,x+15,y-20,plank,2);R(x+3,y-14,16,1.5f,gleam);
            return;
        }
        Q(deep,new(x-20,y-17),new(x-5,y-31),new(x+7,y-31),new(x+19,y-17));
        Q(shade,new(x-17,y-18),new(x-4,y-30),new(x+6,y-30),new(x+17,y-18));
        R(x-18,y-18,36,1.6f,gleam);
        R(x-11,y-13,8,12,deep);R(x-10,y-11,5,10,plank);
        R(x+2,y-13,9,8,deep);
        R(x+3,y-12,7,6,_light<.6f?Tone(0xffda7a):Dye(0x6bb5bc));
        R(x+6,y-12,1.4f,6,plank);R(x+1,y-6,12,1.7f,gleam);
        if(_light<.65f)Oval(x+6,y-9,11,9,Tone(0xffba57,.14f));
    }

    private void Encampment(FrontierTrip t,bool reused)
    {
        var stage=t.Stage;
        int age=CityAges.At(_earth!,t.CivId);
        bool modern=age>=4;
        var trim=modern?PanelTint(t.CivId,t.Target,age):Dye(t.CivId==0?0xcc5737u:0x208b92u);
        var tan=Dye(0xf6d399);
        var brown=Dye(0x724324);
        var foot=Dye(0x957038,.57f);
        var sand=Dye(0xdfb776);
        int seed=Hash(t.Id*71+t.Target);
        // Scuffed paths only appear between occupied plots. A compacted
        // cross street and sill stones are added with the road work order.
        Oval(0,2,42,22,foot);
        for(int i=0;i<52;i++)
        {
            int h=Hash(i+seed);
            float x=h%111-55,y=(h>>11)%55-30;
            R(x,y,1+h%4,1.2f,Dye(i%2==0?0x774928u:0xf1cc7au,.4f));
        }
        void Lane(float x,float y,float w)
        {
            L(0,5,x,y,foot,w+2);L(0,5,x,y,sand,w);
            Oval(x,y,w,w*.67f,sand);
        }
        Lane(-28,-18,6); Lane(19,-33,5);
        if(stage>=TrailStage.Store)Lane(46,-9,6);
        if(stage>=TrailStage.Water)Lane(-31,24,6);
        if(stage>=TrailStage.Road)
        {
            L(-92,5,92,5,foot,14);L(-91,5,91,5,sand,11);
            L(-87,3,87,3,Dye(0x95623f,.6f),1.4f);L(-87,7,87,7,Dye(0x95623f,.6f),1.4f);
            for(int j=-8;j<=8;j++)R(j*10,10,7,1.7f,Dye(j%2==0?0xb49c79u:0xe3ce9eu));
            foreach(int side in new[]{-1,1})
            {
                if(modern)HabitatPod(side*85,-6,trim,stage==TrailStage.Homes,false);
                else FrameHut(side*85,-6,stage==TrailStage.Homes,reused,trim);
            }
        }
        Tent(14,-33,.87f,modern?Dye(0xdbefed):tan);
        Tent(-30,-18,1,trim.Lightened(.16f));
        SurveyStake(-4,-19,trim);
        if(modern && stage>=TrailStage.Store)HabitatPod(45,-11,trim,true,true);
        else if(stage>=TrailStage.Store)LeanStore(45,-11,t.Food,trim);
        else Tent(44,-9,.65f,tan);
        if(modern && stage>=TrailStage.Water)FilterTower(-32,29,_earth!.Resources(_planet,t.Target).Water>0,trim);
        else if(stage>=TrailStage.Water)CampWell(-32,25,_earth!.Resources(_planet,t.Target).Water>0);
        else
        {
            for(int k=0;k<3;k++){R(-39,14+3*k,22,3,brown);R(-37,14+3*k,18,1.7f,sand);}
        }
        // A grounded pot, banked coals and a carrying yoke mark the centre.
        Oval(1,-2,9.5f,4.5f,Dye(0x563d35));
        for(int k=0;k<8;k++)
        {
            float a=k*Mathf.Tau/8;
            Oval(1+7*MathF.Cos(a),-2+3.5f*MathF.Sin(a),2.6f,1.8f,Dye(0xafa591));
        }
        float flicker=_quiet?0:MathF.Sin(_time*8)*1.25f;
        Oval(1,-3,17+flicker,9,Tone(0xff933a,.09f+.13f*(1-_light)));
        Q(Tone(0xfc7331),new(-4,-2),new(0,-11+flicker),new(5,-2));
        Q(Tone(0xffde78),new(-3,-2),new(2,-7-flicker),new(4,-2));
        L(-7,-14,-10,0,brown,2);L(7,-14,9,0,brown,2);L(-10,-14,11,-14,brown,2);
        R(0,-14,1,5,brown);Oval(1,-9,4,2.5f,Dye(0x434250));
        if(modern)FieldRover(43,24,trim,stage>=TrailStage.Store?0:t.Food,t.Tools,0);
        else TrailCart(43,24,trim,stage>=TrailStage.Store?0:t.Food,t.Tools,0);
        int crew=Math.Clamp((t.People+17)/18,1,6);
        for(int i=0;i<crew;i++)
        {
            float phase=_time*.68f+i*.64f;
            float wave=_quiet?0:MathF.Sin(phase);
            (float x,float y)=i switch
            {
                0=>(-30+10*wave,1),1=>(29+11*wave,4),2=>(-52f,22f),3=>(4+10*wave,29f),
                4 when stage>=TrailStage.Road=>(-68f,3f),4=>(-15f,19f),_=>(66f,7f)
            };
            bool active=i==2 && stage<TrailStage.Homes || (i==4 || i==5) && stage==TrailStage.Road;
            bool back=i==4 || !active && i!=2 && MathF.Cos(phase)<0;
            float scale=CampScale(t);
            DrawSetTransform(CampSite(t)+new Vector2(x,y)*scale,0,new Vector2(back?-scale:scale,scale));
            Pathfinder(0,0,i+1,trim,_quiet || i==2 || i>3?0:wave*7,active);
        }
    }

    private void FrontierRuin(FrontierPlace old)
    {
        var stone=Dye(0x918672);
        var sun=Dye(0xdbbf94);
        var edge=Dye(0x54493e);
        Oval(4,4,36,13,Dye(0x433630,.42f));
        R(-27,-3,54,8,edge);
        for(int k=0;k<8;k++)R(-26+6.7f*k,-3,6,4,Dye(k%2==0?0x9b917du:0xb9a389u));
        for(int j=0;j<6;j++)
        {
            int h=Hash(old.Id+j*91);
            int n=j==0?6:j==5?4:1+h%3;
            for(int i=0;i<n;i++)
            {
                float x=-26+j*9+(i%2)*2,y=-7-i*4;
                R(x,y,8,4,edge);R(x,y,7.5f,3,stone);R(x,y,7,1,sun);
            }
        }
        L(-20,-2,0,-11,Dye(0x64503a),3);L(4,-7,17,3,Dye(0x6f5941),3);
        R(-20,-27,6,5,Dye(0x49503e));R(-22,-29,4,3,Dye(0x85975c));
        for(int j=0;j<4;j++)Hedge(j*17-29,7+(j%2)*3,j);
        R(-5,0,10,9,edge);R(-4,-1,8,8,Dye(0xbb9e75));
        R(-3,1,6,1,edge);R(-3,3,4,1,edge);
    }
}
