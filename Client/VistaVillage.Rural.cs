using System;
using Godot;

public partial class VistaVillage
{
    // A single transformed site. All geometry, including the moving parts, stays
    // in yard space. Staff are drawn from the site roster after its equipment.
    private void RuralComplex(Outpost site)
    {
        int kind=site.State.Kind,age=site.Age,tier=site.State.Level,theme=site.Theme,seed=site.Seed;
        bool active=site.State.Active;
        var adit=site.Plot.Adit;
        float clock=active ? _time+(seed%349)*.061f : 0;
        uint hue=(age,theme) switch {
            (0,0)=>0xc4512cu,(0,1)=>0x90b348u,(0,_)=>0x286152u,
            (1,0)=>0xd79038u,(1,1)=>0x157f79u,(1,_)=>0x47516au,
            (2,0)=>0x2f68b1u,(2,1)=>0x049397u,(2,_)=>0xc34028u,
            (3,0)=>0xb43823u,(3,1)=>0x525369u,(3,_)=>0x10706du,
            (4,0)=>0xac4728u,(4,1)=>0x54506bu,(4,_)=>0x3b7282u,
            (5,0)=>0x417bacu,(5,1)=>0xc96940u,(5,_)=>0x73588au,
            (_,0)=>0x268eacu,(_,1)=>0xc07c30u,_=>0x7954c4u
        };
        Color roof=Dye(hue);
        Color trim=age<4 ? Dye(0xffdb93) : age<6 ? Dye(0xffb949) :
            Tone(theme==0 ? 0x8bfff3u : theme==1 ? 0xffdb76u : 0xe6b6ffu);
        if(YardPaint(site) is {} craft){roof=craft.Roof;trim=craft.Rim;}
        switch(kind)
        {
            case 0: RuralLogging(age,tier,theme,seed,active,clock,roof,trim,site);break;
            case 1: RuralEstate(age,tier,theme,seed,active,clock,roof,trim,site);break;
            case 2: RuralQuarry(age,tier,theme,seed,active,clock,roof,trim,adit,site);break;
        }
        if(age>=6) RuralTender(kind,age,clock,trim,active,adit);
    }

    // An autonomous carriage shuttles above the working yard. The later model
    // has a halo drive instead of rotors. Both sit parked outside working hours.
    private void RuralTender(int kind,int age,float clock,Color light,bool active,Vector2? adit)
    {
        float a=kind==0?36:kind==1?46:adit is { X:<0 }?32:-36;
        float x=a+MathF.Sin(clock*.83f)*10;
        float y=active?-52+5*MathF.Cos(clock*1.66f):-36;
        var panel=Dye(0xd5eee9); var edge=Dye(0x243849);
        if(active && !_quiet)
        {
            Q(Tone(0x86fdea,.14f),new(x-2,y+3),new(x+2,y+3),new(x+9,y+21),new(x-9,y+21));
            Oval(x,y+21,9,2,Tone(0xb6faff,.24f));
        }
        if(age==6)
        {
            for(int d=-1;d<=1;d+=2)
            {
                float u=x+d*7;
                L(x,y,u,y-3,edge,2);
                R(u-1,y-6,2,4,panel);
                float reach=active?3+MathF.Sin(clock*9)*1.5f:3;
                R(u-reach,y-6,2*reach,1.5f,light);
            }
        }
        else
        {
            Oval(x,y,11,4,edge); Oval(x,y,10,3,light); Oval(x,y,7,2,edge);
            R(x-3,y-7,6,5,edge); R(x-2,y-6,4,4,light);
        }
        R(x-5,y-3,10,7,edge);R(x-4,y-3,8,5,panel);
        R(x-3,y-2,6,2,edge);R(x-1,y-2,2,2,light);
        R(x-2,y+3,4,2,edge);
        if(kind==0) RuralLog(x-4,y+9,9,true);
        else if(kind==1) { R(x-3,y+5,6,4,Dye(0x677634));R(x-2,y+5,4,2,Dye(0xe2cf56)); }
        else RuralBoulder(x,y+9,4,Dye(0x66969c),light);
    }

    private void RuralLight(float x,float y,int age,bool active)
    {
        var lamp=age<6?0xffd267u:0x83f8ffu;
        R(x-2,y-2,5,5,Dye(0x423337));
        R(x-1,y-1,3,3,active?Tone(lamp):Dye(0x6c6657));
        if(!active || _light>.65f) return;
        Oval(x,y,9,8,Tone(lamp,(.65f-_light)*.26f));
        Oval(x,y,5,4,Tone(lamp,(.65f-_light)*.35f));
    }

    // Timber joinery gives way to iron trusses, concrete and luminous roof strips.
    private void RuralRoof(float x,float y,float w,float h,int age,Color roof,Color trim)
    {
        var edge=Dye(age<4?0x4a2c28u:0x273544u);
        if(age<=3)
        {
            Q(edge,new(x-w-2,y+1),new(x-w*.6f,y-h-1),new(x+w*.52f,y-h-1),new(x+w+2,y+1));
            Q(roof,new(x-w,y-1),new(x-w*.57f,y-h),new(x+w*.47f,y-h),new(x+w,y-1));
            Q(roof.Darkened(.31f),new(x+w*.47f,y-h),new(x+w,y-1),new(x+w*.42f,y-1));
            for(int i=-3;i<=2;i++)
                L(x+i*w*.17f,y-h+1,x+i*w*.28f,y-1,i%2==0?roof.Lerp(trim,.56f):roof.Darkened(.22f),1.2f);
            R(x-w*.61f,y-h-1,w*1.15f,2,trim);
            if(age==0)
            {
                L(x-w,y,x-w*.46f,y-h-4,edge,2); L(x+w,y,x+w*.38f,y-h-4,edge,2);
            }
            else if(age==2)
            {
                R(x-w-1,y-2,w*2+2,2,Dye(0xfaf2d2));
                R(x-w*.57f,y-h-2,w*1.12f,2,Dye(0xe7c081));
            }
            else if(age==3)
            {
                R(x+w*.42f,y-h-6,5,7,Dye(0x9d5136));
                R(x+w*.42f-1,y-h-7,7,2,edge);
            }
        }
        else
        {
            float lean=age>=6 ? 6 : 3;
            Q(edge,new(x-w-1,y+2),new(x-w+lean,y-h),new(x+w+lean,y-h),new(x+w+1,y+2));
            Q(roof,new(x-w,y-1),new(x-w+lean+1,y-h+1),new(x+w+lean-1,y-h+1),new(x+w,y-1));
            R(x-w,y,w*2,1.5f,trim);
            for(int j=-2;j<=2;j++)
            {
                float u=x+j*w*.33f;
                L(u,y-2,u+lean-1,y-h+1,roof.Darkened(.32f),1.4f);
            }
            if(age==5)
            {
                R(x-w+lean+2,y-h+1,w*1.3f,h-3,Dye(0x274063));
                for(int k=0;k<4;k++) R(x-w+lean+3+k*w*.32f,y-h+2,w*.24f,h-5,Dye(0x528fb9));
                R(x-w+lean+2,y-h*.55f,w*1.3f,1,Dye(0xc0e0f0));
            }
            if(age>=6) R(x-w+lean+1,y-h+2,w*1.42f,1.6f,trim);
        }
    }

    private void RuralWheel(float x,float y,float r,float a,int spokes,Color frame,Color spoke)
    {
        var hub=Dye(0x352b31);
        DrawCircle(new(x,y),r+1,hub);
        DrawCircle(new(x,y),r,frame);
        DrawCircle(new(x,y),r-2,hub);
        for(int j=0;j<spokes;j++)
        {
            float f=a+MathF.Tau*j/spokes;
            float u=x+MathF.Cos(f)*r,v=y+MathF.Sin(f)*r;
            L(x,y,u,v,spoke,1.25f);
            R(u-1.4f,v-1.4f,2.8f,2.8f,frame);
        }
        DrawCircle(new(x,y),2.5f,hub);R(x-1,y-1,2,2,spoke);
    }

    private void RuralSteam(float x,float y,float clock,bool active)
    {
        if(!active || _quiet) return;
        for(int j=0;j<4;j++)
        {
            float p=(clock*.36f+j*.25f)%1f;
            Oval(x+p*p*9,y-13*p,1.5f+p*3,1.4f+p*2.8f,Dye(0xffedcf,.62f*(1-p)));
        }
    }

    private void RuralTree(float x,float y,float h,int theme,float tilt)
    {
        var deep=Dye(theme==0?0x204d36u:theme==1?0x174d4fu:0x345332u);
        var mid=Dye(theme==0?0x37753eu:theme==1?0x207874u:0x73912fu);
        var sun=Dye(theme==0?0x92bd47u:theme==1?0x68c397u:0xe3be47u);
        int stout=Hash((int)(x*31+y*47+h*19));
        var rim=deep.Darkened(.19f);
        var light=sun.Lerp(mid,.42f);
        float s=MathF.Sin(tilt),c=MathF.Cos(tilt);
        Vector2 P(float a,float b)=>new(x+a*c+b*s,y+a*s-b*c);
        Oval(x+3,y,Math.Min(h*.32f,9),2.5f,Dye(0x253423,.38f));
        var tip=P(0,h*.79f);
        L(x,y,tip.X,tip.Y,Dye(0x53311e),Math.Min(4,h*.13f));
        L(x-1,y,tip.X-1,tip.Y,Dye(0xcf8541),1.1f);
        // Short uneven boughs throw small shadows on the tier below them.
        for(int k=0;k<4;k++)
        {
            int q=Hash(stout+k);
            float w=h*(.278f-k*.044f)*(1+.03f*(q%6)),a=h*(.19f+k*.151f), b=h*(.60f+k*.135f);
            float off=(q%5-2)*.56f;
            Q(rim,P(-w,a),P(off,b),P(w,a),P(w*.55f,a+.5f),P(w*.33f,a-2),
                P(-w*.24f,a-1),P(-w*.4f,a+1));
            Q(deep,P(-w+1,a+1),P(off,b),P(w-1,a+1),P(w*.18f,a));
            Q(mid,P(-w+.5f,a+1),P(off,b),P(w*.34f,a+3),P(-w*.45f,a+1.7f));
            Q(light,P(-w+.4f,a+1.3f),P(off,b),P(-w*.18f,a+2));
            for(int l=0;l<3;l++)
            {
                var pos=P((l-1)*w*.46f,a+2+((q>>(2+l*4))%4));
                R(pos.X-1,pos.Y,1+(q>>8)%2,1.1f,l==0?sun:deep);
            }
        }
    }

    private void RuralLog(float x,float y,float length,bool plank)
    {
        var bark=Dye(0x59301f);
        R(x,y-5,length,6,bark);R(x,y-4,length,3,Dye(plank?0xf8bd63u:0x9c552du));
        R(x,y-5,length,1.5f,Dye(plank?0xffe399u:0xcf8d40u));
        if(plank)
        {
            R(x-1,y-5,4,5,Dye(0xffdc8d));
            R(x+4,y-5,2,6,bark); R(x+length-5,y-5,2,6,bark);
        }
        else
        {
            Oval(x,y-2,3.5f,3.4f,bark);Oval(x,y-2,2.7f,2.5f,Dye(0xf6be71));
            R(x-1,y-3,2,2,Dye(0xc57c39));
            R(x+length*.53f,y-3,4,1,Dye(0x693821));
        }
    }

    private void RuralLogging(int age,int tier,int theme,int seed,bool active,float clock,Color roof,Color trim,Outpost site)
    {
        var ink=Dye(0x472924); var timber=Dye(0x96532c);
        var bright=Dye(0xe1a55b); var metal=Dye(0x3a4854);
        var frame=age<4?ink:metal;
        // Exposed sawdust and the shadow cast by the shed, not a separate land tile.
        Q(Dye(0x3a3229,.26f),new(-18,1),new(15,-15),new(35,-7),new(18,5));
        for(int i=0;i<23;i++)
        {
            int n=Hash(unchecked(seed+i*67));
            float x=n%75-36,y=4+(n/100)%18;
            R(x,y,1+n%4,1,Dye(i%2==0?0x86522du:0xfbe19bu,.77f));
        }
        float cycle=(clock*.141f)%1;
        int stock=site.Ecology==null?int.MaxValue:site.Work.Stock;
        if(site.Ecology!=null)
        {
            // The tree now stands at the live forest edge. Leave the mill
            // entrance clear for the sled instead of replaying a falling tree.
            for(int i=0;i<4;i++)L(-51+i*5,3,-52+i*5,11,frame,1.7f);
            if(active)RuralLog(-49+cycle*10,8,13,false);
        }
        else if(cycle<.81f)
        {
            float fall=Math.Clamp((cycle-.48f)/.27f,0,1);
            RuralTree(-44,8,27,theme,1.46f*fall*fall);
        }
        else
        {
            R(-47,4,7,5,timber);Oval(-44,4,4,2,bright);
            if(cycle<.94f) RuralLog(-38+(cycle-.81f)*45,8,18,false);
        }
        if(tier>=2)
        {
            // An overhead travelling hoist loads the timber drying racks.
            float top=-33-tier*4;
            for(int k=0;k<2;k++)
            {
                float a=27+k*25;
                R(a,top,3,top*-1+1,frame);R(a,top,1,-top,bright);
                L(a,top+11,a+(k==0?9:-9),top+3,frame,2.4f);
                R(a-2,-3,7,4,frame);
            }
            R(25,top,33,4,frame);R(26,top,31,1.5f,trim);
            float run=clock*.95f;
            float cx=41+8*MathF.Cos(run), lift=top+16+10*(1+MathF.Sin(run*2))*.5f;
            R(cx-4,top-2,8,8,frame);R(cx-3,top-1,6,5,trim);
            L(cx,top+5,cx,lift-3,ink,1.5f);
            L(cx-7,lift+2,cx,lift-4,ink); L(cx+7,lift+2,cx,lift-4,ink);
            if(active) RuralLog(cx-7,lift+5,15,false);
            for(int i=0;i<Math.Min(tier,stock/3);i++) RuralLog(36,-1-i*5,19,true);
        }
        else RuralTree(43,-9,31,theme,0);
        if(tier==3 || age>=4)
        {
            R(11,-43,7,21,frame); R(12,-42,4,18,age>=4?Dye(0xbb6645):timber);
            R(10,-45,9,4,frame); R(10,-45,8,1,trim);
            if(age>=4 && age<=5) RuralSteam(14,-46,clock,active);
            else if(age>=6) RuralLight(14,-46,age,active);
        }
        // Open-front saw shed, belt drive, moving stock and cutting head.
        float eave=-13-3*tier;
        Oval(4,1,26,7,Dye(0x342726,.48f));
        R(-18,eave,37,-eave+2,frame);
        R(-16,eave+1,32,-eave-1,Dye(age>=5?0xb7c9c4u:0xc0803bu));
        R(-14,eave+4,26,-eave-5,Dye(0x45312a));
        R(11,eave+1,6,-eave,age>=5?metal:timber);
        for(int i=0;i<3;i++) R(-17+i*16,eave,3,-eave+3,frame);
        for(int j=-2;j<=2;j++)
        {
            R(11,eave+11+j*4,5,1,ink);
            L(3+j*5,eave+4,6+j*5,eave+8,Dye(0xd4984f,.41f),1.4f);
        }
        L(-16,eave+7,-10,eave+2,bright,2);
        L(8,eave+3,14,eave+8,bright,2);
        // The intake bay is open on the trail side so stock can pass under cover.
        Q(Dye(0x392e26,.38f),new(-31,1),new(-30,-3),new(-15,-7),new(-12,2));
        R(-31,eave+7,2.8f,1-eave-7,frame);
        R(-30,eave+7,1,1-eave-7,bright);
        L(-30,eave+12,-24,eave+6,frame,2);
        Q(frame,new(-34,eave+8),new(-25,eave-2),new(-14,eave-2),new(-17,eave+8));
        Q(roof.Darkened(.17f),new(-32,eave+6),new(-24,eave-1),new(-16,eave-1),new(-18,eave+6));
        L(-33,eave+6,-17,eave+6,bright,1.6f);
        RuralRoof(0,eave,21,age==0?9:12,age,roof,trim);
        Retrofit(site,12,eave-10,7);
        if(tier>=2)
        {
            R(-11,eave-9,14,8,ink);
            R(-10,eave-8,12,6,Dye(0xc58e48));
            R(-8,eave-7,8,4,active&&_light<.62f?Tone(0xffd37c):metal);
            R(-5,eave-7,2,4,frame);
            Q(frame,new(-14,eave-9),new(-4,eave-18),new(6,eave-9));
            L(-13,eave-9,-4,eave-18,trim,2);
            L(-4,eave-18,5,eave-9,roof,2.5f);
        }
        RuralLight(13,eave+6,age,active);
        R(-24,6,50,6,frame);R(-23,6,48,2,bright);
        R(-21,12,4,4,frame);R(18,12,4,4,frame);
        for(int i=0;i<8;i++) R(-22+i*6,8,3,3,age<4?timber:Dye(0x9aa4a2));
        float feed=(clock*.35f)%1;
        if(site.Ecology==null || active)RuralLog(-22+feed*24,6,21,feed>.56f);
        if(age==0)
        {
            float a=MathF.Sin(clock*4)*6;
            L(-10+a,-1,10+a,1,bright,3);
            R(-12+a,-4,2,7,ink);R(9+a,-2,2,6,ink);
        }
        else
        {
            RuralWheel(-2,0,7,clock*3.3f,8,Dye(0xbfc4ba),Dye(0x758694));
            L(-13,-7,-5,1,frame,2);
            if(tier==3) RuralWheel(-14,-6,5,-clock*4.2f,6,bright,trim);
            if(active && !_quiet)
                for(int k=0;k<4;k++)
                {
                    float a=(clock*1.5f+k*.25f)%1;
                    R(2+10*a,1-22*a*(1-a),2,1,Dye(0xffd47a,1-a));
                }
        }
        for(int i=0;i<Math.Min(tier+1,stock);i++) RuralLog(-37+i*2,22-i*4,18,false);
        for(int i=0;i<Math.Min(tier,stock/2);i++) RuralLog(25+i,21-i*4,16,true);
        if(tier==3)
        {
            R(-10,24,24,6,ink); R(-9,24,22,5,bright);
            for(int i=0;i<4;i++) R(-8+i*5,24,2,5,timber);
            if(age>=6) R(-8,25,20,1.5f,trim);
        }
    }

    private void RuralEstate(int age,int tier,int theme,int seed,bool active,float clock,Color roof,Color trim,Outpost site)
    {
        var bank=Dye(0x6c4527);var hay=Dye(0xffd55f);
        int season=Season;
        float flow=site.Irrigation;
        bool running=active && flow>0;
        var field=Dye(0x659536);var beam=Dye(age<4?0x704326u:0x374757u);
        var water=Dye(flow>0?0x2d9baau:0x705038u);var foam=Dye(0xabe9ce);
        Q(Dye(0x3d4135,.25f),new(-37,-15),new(-36,-22),new(32,-27),new(43,-18),new(31,-10),new(-4,-11));
        // A dry delivery lane separates the two glasshouses from the barn's loading floor.
        // Terraced bunds step down towards the lane. Rice, brassicas and maize
        // keep distinct silhouettes and are clipped to the banks of their beds.
        for(int j=0;j<3;j++)
        {
            int lip=Hash(seed+j*39)%4;
            float x=j==0?-44:j==1?-53:-48, y=-10+j*14;
            float w=j==0?48:j==1?56:52;
            Q(bank,new(x,y),new(x+w,y-6),new(x+w-4,y+7),new(x+11,y+14),new(x-5,y+13));
            Q(Dye(0x967238),new(x,y-2),new(x+w,y-8),new(x+w-4,y+4),new(x+7,y+11),new(x-5,y+10));
            L(x-4,y+9,x+w-4,y+3,Dye(0xe3b966),1.7f);
            // Each inlet meets the exact shared junction above the supply ditch.
            Vector2 joint=j==0?new(-49,-2):j==1?new(-61,11):new(-56,26);
            L(joint.X,joint.Y,x-3,y+11,bank,4.5f);
            L(joint.X,joint.Y,x-3,y+11,water,2.5f);
            var first=new Vector2(x-3,y+11);
            var last=new Vector2(x+w-4,y+5);
            if(flow<1)DrawLine(first,last,Dye(0x644127),2.5f);
            if(flow>0)DrawLine(first,first.Lerp(last,flow),water,2.5f);
            R(x-4,y+9,1.2f,3+lip*.45f,beam);
            for(int n=0;n<5;n++) R(x+4+n*8,y+12-n*1.02f,4,1,Dye(0x795236));
            int crop=(j+theme+seed%3)%3;
            int columns=j==1?10:9;
            for(int r=0;r<2;r++)
            {
                float x0=x-2*r,y0=y+3+r*5;
                var rowColor=!active||season==3 ? Dye(0xa37c47) : season==0?Dye(0x877342):crop==1?field:Dye(0x92ac32);
                if(flow<1)rowColor=rowColor.Lerp(Dye(0x996437),1-flow);
                L(x0-1,y0-1,x0+w-4,y0-7,rowColor,3.8f);
                for(int c=0;c<columns;c++)
                {
                    float v=c/(float)columns, a=x0+v*(w-4)+1,b=y0-6*v;
                    int h=Hash(unchecked(seed+j*41+c*7+r*29));
                    float bend=active?.82f*MathF.Sin(clock*2+v*4+j):0;
                    if(!active)continue;
                    if(v+.04f>flow)
                    {
                        L(a-1,b,a+2,b-1,Dye(0x6f462a));
                        if((h&1)==0)L(a,b,a-1,b-3,Dye(0xd1a14e));
                        continue;
                    }
                    if(season==3)
                    {
                        R(a,b-2,1.5f,2,Dye(0xdbb467));
                        continue;
                    }
                    if(season==0)
                    {
                        R(a,b-2,1.3f,2,Dye(0x447834));
                        R(a-1,b-3,2.5f,1.5f,Dye(0x9ed858));
                        continue;
                    }
                    if(season==1)
                    {
                        float height=4+crop+h%3;
                        L(a,b,a+bend,b-height,Dye(0x307337),1.8f);
                        L(a,b-2,a+2+bend,b-height+1,Dye(0xb1dd4c),1.7f);
                        continue;
                    }
                    if(crop==0)
                    {
                        L(a,b,a+bend,b-5-h%3,Dye(0xdca434),1.8f);
                        R(a-1+bend,b-7-h%3,3,4,hay);
                        R(a+bend,b-7-h%3,1,2,Dye(0xffefa0));
                    }
                    else if(crop==1)
                    {
                        R(a-2,b-4,4.5f,4,Dye(0x2a723e));
                        R(a-2,b-5,3,3,Dye(0xadcd49));
                        R(a,b-3,2,2,Dye(h%3==0?0xffff93u:0xeb7442u));
                    }
                    else
                    {
                        L(a-2,b-5,a,b,Dye(0x397d3e),2);
                        L(a,b,a+2+bend,b-7,Dye(0x93c849),2);
                        R(a-1+bend,b-7,2.3f,4,Dye(0xf49025));
                    }
                }
            }
            if(running)
            {
                float f=(clock*.31f+j*.27f)%1;
                R(x-3+(w-4)*f*flow,y+10-6*f*flow,4,1,foam);
            }
        }
        // Grain elevator and a series of silos on the high bank.
        int bins=tier>1?tier-1:1;
        for(int j=0;j<bins;j++)
        {
            float x=-31+j*13,y=-17,h=12+6*tier-j*4+(age>=4?5:0);
            Oval(x+3,y,10,3,Dye(0x503629,.39f));
            R(x-7,y-h,15,h+1,beam);
            R(x-6,y-h,13,h,age<4?Dye(0xd99b47):Dye(0xc5d6d2));
            R(x+2,y-h,5,h,age<4?Dye(0x915633):Dye(0x708695));
            R(x-5,y-h,2,h,age<4?hay:Dye(0xfffbda));
            for(int i=0;i<3;i++) R(x-7,y-h*(i+1)/4,15,1.5f,beam);
            if(j==0 && tier>=2)
            {
                // Access ladder follows the silo's shaded edge.
                R(x-10,y-h+1,1.3f,h,beam);R(x-7,y-h+1,1.4f,h,beam);
                for(float rung=3;rung<h;rung+=4)R(x-10,y-h+rung,4,1.1f,trim);
            }
            if(age<4)
            {
                Q(beam,new(x-10,y-h+1),new(x,y-h-9),new(x+10,y-h+1));
                Q(roof,new(x-8,y-h),new(x,y-h-8),new(x+8,y-h));
                L(x-9,y-h,x,y-h-8,trim,1.5f);
            }
            else
            {
                Oval(x,y-h,8,3,beam);Oval(x,y-h-1,7,2,roof);
                R(x-2,y-h-5,5,5,beam);R(x-2,y-h-5,5,1,trim);
            }
        }
        // Gabled barn with the loading doors facing the yard.
        float barn=15,baseY=-13,eave=baseY-10-tier*2;
        var siding=Dye(age<4?0xb44f2cu:age<6?0xa14532u:0xaad6d7u);
        Oval(barn+2,baseY,22,4,Dye(0x402f28,.35f));
        R(barn-16,eave,34,baseY-eave+1,beam);
        R(barn-15,eave+1,32,baseY-eave-1,siding); R(barn+5,eave+1,12,baseY-eave-1,siding.Darkened(.26f));
        R(barn-10,baseY-11,11,12,beam);
        L(barn-10,baseY-10,barn,baseY-1,trim,1.6f);L(barn-10,baseY-1,barn,baseY-10,trim,1.6f);
        R(barn+8,eave+3,6,7,beam);
        R(barn+9,eave+4,4,4,active&&_light<.65f?Tone(0xffdb6f):Dye(0x476879));
        RuralRoof(barn,eave,19,11,age,roof,trim);
        Retrofit(site,barn+10,eave-10,7);
        Q(beam,new(barn-18,eave+1),new(barn-6,eave-15),new(barn+6,eave+1));
        Q(siding,new(barn-16,eave),new(barn-6,eave-13),new(barn+4,eave));
        L(barn-18,eave,barn-6,eave-15,trim,2); L(barn-6,eave-15,barn+6,eave,trim,2);
        R(barn-9,eave-7,6,6,beam); R(barn-8,eave-6,4,4,hay);
        if(tier==3)
        {
            R(23,-47,7,10,beam);R(24,-46,5,8,trim);
            Q(roof,new(20,-47),new(26,-55),new(33,-47));
            R(26,-60,1.5f,7,beam);
            float wave=active?MathF.Sin(clock*2)*1.6f:0;
            Q(trim,new(27,-60),new(37,-58+wave),new(27,-55));
        }
        RuralLight(18,-19,age,active);
        // Irrigation wheel, sluice and moving paddles.
        Oval(44,-6,16,8,bank); Oval(44,-7,10+5*flow,2+4*flow,water);
        FarmDitch(new(44,-7),new(7,-3),clock,active,flow);
        FarmDitch(new(7,-3),new(2,25),clock,active,flow);
        // Planks span the supply channel between the barn and the sheds.
        L(13,-9,14,-1,beam,6);
        for(int j=0;j<4;j++) R(10+j*.22f,-9+j*2,7,1.6f,Dye(0xd2a65e));
        R(40,-22,3,17,beam);R(50,-22,3,17,beam);
        RuralWheel(46,-16,8.5f+tier,clock*.92f*flow,8,age>=5?Dye(0x768da4):Dye(0xac6229),trim);
        if(running && !_quiet)
            for(int k=0;k<5;k++)
            {
                float a=(clock*1.12f+k*.2f)%1;
                R(40-9*a,-7-17*a*(1-a),2,1.6f,foam);
            }
        for(int j=0;j<(tier==3?2:1);j++)
        {
            float x=12+j*19,y=16-j*4;
            Q(Dye(0x263d27,.36f),new(x-4,y+5),new(x+20,y+5),new(x+24,y+1),new(x+11,y-7));
            R(x-3,y-11,20,16,bank);R(x-2,y-10,18,13,Dye(0x805134));
            for(int i=0;i<3;i++)
            {
                R(x-1,y-9+i*4,16,3,field);
                for(int k=0;k<3;k++) R(x+k*5,y-10+i*4,3,3,Dye(j==0?0xff8542u:0xf4e386u));
            }
            if(age<4 && tier==1) continue;
            bool glass=age>=4;
            var rib=glass?Dye(0xe5f4dc):Dye(0x805531);
            if(glass)
            {
                Q(Dye(0x4bdbd4,.47f),new(x-4,y-10),new(x+6,y-22),new(x+17,y-10),new(x+17,y+4),new(x-4,y+4));
                Q(Dye(0x7debea,.53f),new(x-4,y-10),new(x+2,y-16),new(x+2,y-2),new(x-4,y+4));
            }
            for(int k=0;k<2;k++)
            {
                float a=y-10+14*k;
                L(x-4,a,x+6,a-12,rib,1.6f);L(x+6,a-12,x+17,a,rib,1.6f);
            }
            for(int k=0;k<3;k++) R(x-4+k*10,y-(k==1?22:10),1.5f,15,rib);
            if(age>=6) R(x-4,y+3,21,1.5f,trim);
        }
        if(age>=5 || tier==3)
        {
            float arm=-47+40*(.5f+.5f*MathF.Sin(clock*.95f))*flow;
            R(arm,3,2,15,beam);R(arm-6,2,15,2,trim);
            if(running) for(int j=-1;j<=1;j++)
            {
                float t=(clock*1.7f+j*.17f+1)%1;
                L(arm+j*6,5,arm+j*7,6+6*t,Dye(0xbceeff,.86f),1.5f);
            }
        }
    }

    private void RuralBoulder(float x,float y,float w,Color ore,Color glint)
    {
        var edge=Dye(0x37323a);
        Q(edge,new(x-w,y),new(x-w*.72f,y-w*.86f),new(x-w*.24f,y-w*1.28f),new(x+w*.62f,y-w*.92f),new(x+w,y),new(x+w*.48f,y+1));
        Q(ore,new(x-w+1,y-1),new(x-w*.68f,y-w*.79f),new(x-w*.23f,y-w*1.19f),new(x+w*.57f,y-w*.85f),new(x+w-1,y-1));
        Q(ore.Darkened(.34f),new(x+w*.56f,y-w*.89f),new(x+w-1,y-1),new(x-w*.16f,y-1));
        L(x-w*.66f,y-w*.77f,x-w*.24f,y-w*1.16f,glint,1.5f);
        L(x-w*.24f,y-w*1.16f,x+w*.49f,y-w*.86f,glint,1.3f);
    }

    private void RuralQuarry(int age,int tier,int theme,int seed,bool active,float clock,Color roof,Color trim,Vector2? adit,Outpost site)
    {
        float worked=site.Ecology is {} local?1-local.State.Ore/(float)Math.Max(1,local.State.OreMax):0;
        bool old=site.Ecology==null;
        int benches=old?3+tier:2+Math.Min(4,(int)(worked*5));
        var ink=Dye(0x262334);
        var strut=Dye(age<4?0x5a3726u:0x2e3848u);
        var girder=Dye(age<4?0xb76d36u:age==4?0xa64429u:0xdc9432u);
        var stone=Dye(theme==0?0x716975u:theme==1?0x736055u:0x526071u);
        var seam=Dye(theme==0?0xf19754u:theme==1?0xffc05bu:0x46c2c7u);
        if(!old)seam=seam.Lerp(stone,worked*.65f);
        var light=Dye(0xdcc599);
        var quarry=Dye(theme==0?0x9b8173u:theme==1?0xab815au:0x81898au);
        if(adit is {} mouth)
        {
            stone=stone.Lerp(Dye(0x515e68),.54f);
            quarry=quarry.Lerp(Dye(0x888775),.42f);
            MineApproach(mouth,age,tier,seed,active,clock,stone,seam,trim,worked);
        }
        // The receding ledges use a faceted rim and an offset lower bench. The
        // lowest point is visible just to the left of the suspended skip.
        for(int j=0;j<8;j++)
        {
            int h=Hash(unchecked(seed+j*87));
            float x=-45+j*9,y=-13-MathF.Sin(j*.45f)*8;
            if(adit!=null && x< -27)continue;
            RuralBoulder(x,y,4+h%6,stone,j%3==0?seam:light);
        }
        float cx=-19,cy=-5;
        for(int i=0;i<benches;i++)
        {
            float w=38-i*5.4f,h=19-i*2.75f;
            if(!old){w*=.80f+.20f*worked;h*=.76f+.24f*worked;}
            float x=cx+i*1.2f,y=cy+i*1.35f;
            var bench=quarry.Darkened(.12f*i);
            var face=stone.Darkened(.13f*i);
            Q(face,new(x-w,y),new(x-w*.58f,y-h),new(x+w*.34f,y-h),new(x+w,y-h*.3f),new(x+w*.88f,y+h*.5f),new(x+w*.34f,y+h),new(x-w*.61f,y+h*.83f));
            Q(bench,new(x-w+2,y+1),new(x-w*.54f,y-h+4),new(x+w*.32f,y-h+4),new(x+w-2,y-h*.3f+2),new(x+w*.78f,y+h*.55f),new(x+w*.32f,y+h-1),new(x-w*.55f,y+h*.78f));
            L(x-w,y,x-w*.58f,y-h,light.Darkened(i*.1f),1.5f);
            L(x-w*.58f,y-h,x+w*.34f,y-h,light.Darkened(i*.12f),1.2f);
            if(old || i==benches-1 || i>worked*4)
            {
                R(x-w*.32f,y-h+1,3,2,seam);R(x+w*.22f,y-h+1,2,1.5f,seam);
            }
            for(int j=0;j<4;j++)
            {
                int chip=Hash(unchecked(seed+i*11+j*23));
                float chipX=x-w*.53f+(j+.15f)*w*.19f;
                R(chipX,y-h+.5f,1+chip%3,1+(chip>>8)%3,face.Lightened(.09f));
            }
        }
        if(old || worked>=.65f)
        {
            Oval(-14,1,9,4,ink); Oval(-14,2,6,2,Dye(0x354455));
        }
        else
        {
            var underside=quarry.Darkened(.35f);
            Oval(-15,0,11,4,underside);
            for(int i=0;i<6-6*worked;i++)
                L(-26+i*4,1+(i%2),-22+i*4,-3,seam,2.5f);
        }
        if(adit.HasValue)
        {
            // Wooden transfer chute from the incline's terminus to the yard track.
            L(-47,-13,-58,-4,strut,7);
            L(-58,-4,-51,15,strut,7);
            L(-47,-13,-58,-4,stone,4);
            L(-58,-4,-51,15,stone,4);
            L(-49,-15,-61,-5,light,1.5f);
            L(-61,-5,-54,14,light,1.5f);
            R(-57,10,9,5,ink);R(-56,11,7,2,girder);
            // The incline tips at the bottom, then the stones move down the chute.
            float phase=clock*(.98f+tier*.15f);
            float drop=(phase/Mathf.Tau+.57f)%1;
            if(active && drop<.33f)
            {
                var bend=new Vector2(-58,-4);
                var cargo=drop<.13f?new Vector2(-47,-13).Lerp(bend,drop/.13f):
                    bend.Lerp(new Vector2(-51,13),(drop-.13f)/.2f);
                RuralBoulder(cargo.X,cargo.Y,2.6f,seam,light);
            }
        }
        // The ramp climbs out to the unloading bay on the lip of the pit.
        for(int j=0;j<2;j++)
        {
            float x=-46+j*7;
            L(x,8,x+15,-8,strut,2);
        }
        for(int j=0;j<6;j++)L(-46+j*2.7f,8-j*2.9f,-39+j*2.7f,8-j*2.9f,light,1.3f);
        if(tier>=2)
        {
            // Screening shed with a roofed sorting belt and a vent stack.
            float sx=40,sy=-10;
            Oval(sx+2,sy,20,5,Dye(0x2d2831,.4f));
            if(tier==3 || age>=4)
            {
                R(sx+3,-43,7,25,strut);R(sx+4,-42,4,23,girder);
                R(sx+2,-44,9,3,strut);R(sx+3,-44,7,1,light);
                if(age>=4 && age<6) RuralSteam(sx+6,-46,clock,active);
                if(age>=6) RuralLight(sx+6,-44,age,active);
            }
            R(sx-14,sy-15,27,16,strut);R(sx-13,sy-14,25,13,quarry);
            R(sx+3,sy-14,8,13,stone);
            for(int j=0;j<3;j++)
            {
                R(sx-10+j*6,sy-11,5,7,ink);
                R(sx-9+j*6,sy-10,3,5,active&&_light<.6f?Tone(0xffca58):Dye(0x5c757b));
            }
            RuralRoof(sx,sy-15,15,10,age,roof,trim);
            Retrofit(site,sx,sy-24,9);
            L(25,-6,52,5,strut,7);L(25,-8,52,3,Dye(0x7e6c66),3);
            for(int j=0;j<4;j++)
            {
                float p=(j*.25f+clock*.43f)%1;
                R(25+p*27,-11+p*11,4,3,j%2==0?stone:seam);
            }
        }
        else RuralBoulder(41,-11,13,stone,light);
        // A-frame headgear, the sheave and the two ends of one continuous cable.
        float top=-29-tier*7-(age>=4?4:0);
        float span=12+tier*1.6f;
        const float tower=8;
        for(int d=-1;d<=1;d+=2)
        {
            float foot=tower+d*span, cap=tower+5*d;
            L(foot,7,cap,top,strut,6);
            L(foot-1,7,cap-1,top,girder,2);
            R(foot-4,5,9,4,ink);R(foot-4,5,8,1.6f,light);
        }
        for(int j=0;j<4;j++)
        {
            float p=j*.25f,y=top+(6-top)*p;
            float a=5+(span-5)*p,b=a+(span-5)*.25f;
            L(tower-a,y,tower+a,y,strut,2);
            L(tower-a,y,tower+b,y+(6-top)*.25f,girder,2);
            L(tower+a,y,tower-b,y+(6-top)*.25f,strut,1.4f);
        }
        R(tower-13,top,27,5,ink);R(tower-13,top+1,26,2,trim);
        R(tower-17,top+4,35,3,strut);
        for(int j=0;j<4;j++) R(tower-15+j*10,top-3,1.6f,8,strut);
        R(tower-16,top-3,33,1.5f,light);
        float travel=.5f-.5f*MathF.Cos(clock*1.47f);
        float skipY=top+13+(1-travel)*(-top-12);
        float hook=tower-18;
        L(hook,top+3,hook,skipY,strut,1.5f);
        L(hook,top+3,tower-2,top-6,strut,1.6f);
        L(tower+3,top-6,tower+span,3,strut,1.6f);
        RuralWheel(tower,top-4,6,travel*8,6,girder,light);
        RuralLight(tower+11,top+1,age,active);
        L(hook,skipY-2,hook-5,skipY+2,ink);L(hook,skipY-2,hook+5,skipY+2,ink);
        if(active && MathF.Sin(clock*1.47f)>0) RuralBoulder(hook,skipY+4,4,seam,light);
        Q(ink,new(hook-7,skipY+1),new(hook+7,skipY+1),new(hook+5,skipY+9),new(hook-5,skipY+9));
        R(hook-5,skipY+3,10,4,girder); R(hook-6,skipY+2,12,1,trim);
        if(tier==3)
        {
            R(19,-14,14,17,ink);R(20,-13,12,14,roof);R(21,-11,9,7,ink);
            R(22,-10,7,4,active?trim:stone);R(25,-10,1.5f,5,ink);
            R(17,-16,18,3,strut);R(17,-16,17,1.2f,light);
        }
        // Walkers stay on the outside shoulder of the haul track. A lighter
        // strip marks the turn towards the sorting stacks at its lower end.
        var track=Dye(0xb09070,.63f);
        L(-55,25,34,35,track,5);
        L(34,35,52,25,track,5);
        for(int i=0;i<9;i++)
            L(-49+i*10,23+i,-44+i*10,23.5f+i,Dye(0xe3c37e,.7f),1.2f);
        // Loaded car rolls downhill and comes back empty along the same rails.
        for(int j=0;j<=13;j++)
        {
            float x=-49+j*7,y=12+j*.71f;
            L(x,y,x-2,y+9,Dye(0x614438),3);
        }
        L(-51,13,44,23,ink,2.5f);L(-52,19,43,29,ink,2.5f);
        L(-51,12,44,22,light);L(-52,18,43,28,light);
        float f=.5f-.5f*MathF.Cos(clock*1.23f);
        float u=-40+75*f,v=18+7.5f*f;
        for(int d=-1;d<=1;d+=2)
        {
            DrawCircle(new(u+d*5,v),3,ink);
            DrawCircle(new(u+d*5,v),1.5f,light);
        }
        if(active && MathF.Sin(clock*1.23f)>=0)
        {
            RuralBoulder(u-3,v-8,5,stone,light);
            RuralBoulder(u+3,v-8,4,seam,light);
        }
        Q(ink,new(u-10,v-11),new(u+10,v-11),new(u+7,v-2),new(u-7,v-2));
        Q(girder,new(u-8,v-10),new(u+8,v-10),new(u+6,v-4),new(u-6,v-4));
        R(u-9,v-11,18,2,trim);R(u-1,v-9,2,6,strut);
        for(int i=0;i<(old?tier+2:Math.Min(tier+2,site.Work.Stock));i++)
        {
            float x=42+(i%3)*7,y=16-(i/3)*6;
            RuralBoulder(x,y,6,i%2==0?seam:stone,light);
        }
    }
}
