using System;
using Godot;

public partial class VistaVillage
{
    private readonly record struct YardColors(Color Ink, Color Stone, Color Roof, Color Mark,
        Color Window, Color White, Color Shade);

    private void PaintCivicSite(Outpost f)
    {
        int kind=f.State.Kind,age=f.Age,tier=f.State.Level,theme=f.Theme,seed=f.Seed;
        bool active=f.State.Active||f.State.Working&&f.Builders;
        int local=Hash(seed);
        float t=ServiceTime(f);
        uint roof=kind switch
        {
            3=>theme==0 ? 0x506944u : theme==1 ? 0x32656bu : 0x454669u,
            4=>theme==0 ? 0x396595u : theme==1 ? 0x225858u : 0x6b4178u,
            _=>theme==0 ? 0x319685u : theme==1 ? 0x328ab4u : 0x6871b8u
        };
        uint mark=kind==6 ? 0x1fad65u : theme==0 ? 0xffb131u : theme==1 ? 0xff6432u : 0x53edf2u;
        var paint=Dye(roof).Lightened((local%6)*.022f);
        var wall=Dye(kind==6 ? 0xfffdeau : age<3 ? 0xe9bd7bu : age==4 ? 0xb96645u :
            theme==0 ? 0xdbcdabu : theme==1 ? 0xadcccfu : 0xb3afceu);
        var c=new YardColors(Dye(0x282637),wall,paint,
            active && age>=6 ? Tone(mark) : Dye(mark),
            active && _light<.65f ? Tone(age>=6 ? 0x88fff6u : 0xffdf88u) : Dye(0x4885a1),
            Dye(0xfff6d9),Dye(0x202437,.43f));
        if(YardPaint(f) is {} art)c=c with{Roof=art.Roof,Stone=c.Stone.Lerp(art.Wall,.42f),
            Ink=art.Ink,Window=art.Glow,Mark=kind==6?c.Mark:art.Rim};
        // Turn the service entrance towards the actual approach. A rear road
        // rounds the buildings before it meets the yard, never under the hall.
        var door=f.Plot.Gate;
        float flip=door.X<0?-1:1;
        var entry=new Vector2(door.X*flip,door.Y);
        var turn=new Vector2(56,entry.Y< -8?-30:entry.Y<9?1:26);
        if(entry.Y>=16 && entry.X<41)turn=new Vector2(entry.X,27);
        YardPath(f,new(turn.X*flip,turn.Y),kind==4?11:8);
        if(flip<0) DrawSetTransform(f.Center,0,new Vector2(-1,1)*f.Plot.Scale);
        var lane=kind==4?Dye(0x727279):kind==6?Dye(0xb9b39f):Dye(0xb19b70);
        var landing=new Vector2(turn.X,kind==4?26:kind==6?22:26);
        CivicWalk(turn,landing,lane,kind==4?11:8,c);
        CivicWalk(landing,new(0,landing.Y),lane,kind==4?11:8,c);
        if(tier==0) CivicFoundations(f,c);
        else
        {
            switch(kind)
            {
                case 3: MusterYard(f,t,c,entry); break;
                case 4: FreightYard(f,t,c,entry); break;
                case 6: CareYard(f,t,c,entry); break;
            }
            if(f.State.Working) CivicExtension(f,c);
        }
        if(flip<0) DrawSetTransform(f.Center,0,Vector2.One*f.Plot.Scale);
    }

    // The wide eaves become a sawtooth mill roof and then a detached upper deck.
    private void YardHall(float x,float y,int w,int h,int age,YardColors c,bool bay=false)
    {
        float top=y-h, left=x-w, right=x+w;
        float reach=3+h*.26f;
        Q(c.Shade,new(left,y-4),new(right,y-6),new(right+reach,y-1),new(right+reach-3,y+3),new(left+2,y+3));
        R(left-1,y-2,w*2+2,4,c.Ink);
        R(left,top,2*w,h,c.Ink); R(left+1,top+1,2*w-2,h-2,c.Stone);
        R(right-5,top+1,4,h-2,c.Stone.Darkened(.25f));
        R(left+1,top+1,2*w-2,3,c.Shade);
        for(int row=0;row<h-6;row+=8)
        {
            for(int i=-w+3;i<=w-6;i+=6)
            {
                R(x+i,top+4+row,4,5,c.Ink); R(x+i+1,top+5+row,2,3,c.Window);
            }
        }
        float door=bay ? w-3 : 3;
        R(x-door,y-(bay?11:8),door*2,bay?11:8,c.Ink);
        R(x-door,y-(bay?12:9),door*2,2,c.Roof);
        if(bay) for(int i=0;i<3;i++) R(x-door+1,y-10+i*2,door*2-2,1,c.Stone.Darkened(.35f));
        else R(x,y-6,1,5,c.Roof);
        if(age<4)
        {
            int peak=age<=1 ? 12 : 9;
            Q(c.Ink,new(left-2,top+2),new(x-3,top-peak),new(right-2,top-peak),new(right+2,top+2));
            Q(c.Roof,new(left+1,top+1),new(x-3,top-peak+1),new(right-3,top-peak+1),new(right,top+1));
            Q(c.Roof.Lightened(.26f),new(left+1,top+1),new(x-3,top-peak+1),new(x+3,top+1));
            L(x-3,top-peak+1,right-3,top-peak+1,c.Mark,1.5f);
        }
        else if(age==4)
        {
            for(int i=-w;i<w;i+=10)
            {
                float a=x+i,b=Math.Min(a+10,right);
                Q(c.Ink,new(a,top),new(b,top-8),new(b,top));
                if(b-a>=6) Q(c.Roof,new(a+2,top),new(b-1,top-6),new(b-1,top));
                R(b-2,top-5,1.5f,4,c.Window);
            }
        }
        else
        {
            int slant=age==5 ? 2 : 5;
            Q(c.Ink,new(left-2,top+1),new(left+slant,top-7),new(right-slant,top-7),new(right+2,top+1));
            Q(c.Roof,new(left,top),new(left+slant,top-6),new(right-slant,top-6),new(right,top));
            R(left+slant,top-6,2*(w-slant),1.5f,c.Roof.Lightened(.4f));
            if(age>=6)
            {
                R(left-2,top-1,2*w+4,2,c.Mark);
                R(left+slant,top-10,2*(w-slant),2,c.Ink);
                R(left+slant,top-10,2*(w-slant),1,c.Window);
            }
            if(age==7) for(int s=-1;s<=1;s+=2)
                Q(c.Mark,new(x+s*(w-5),top-5),new(x+s*(w+1),top-15),new(x+s*w,top-5));
        }
        R(left-2,top+1,2*w+4,1.5f,c.Ink);
    }

    private void CargoBox(float x,float y,Color color,bool old,YardColors c)
    {
        R(x-8,y-9,16,9,c.Ink); R(x-7,y-8,14,7,color);
        R(x-7,y-8,14,2,color.Lightened(.3f)); R(x+5,y-6,2,5,c.Shade);
        if(old)
        {
            L(x-6,y-7,x+5,y-1,c.Shade,1.5f); L(x-6,y-1,x+5,y-7,c.Shade,1.5f);
        }
        else for(int j=-5;j<5;j+=3) R(x+j,y-6,1,5,c.Shade);
        R(x+2,y-6,3,2,c.White);
    }

    private void CareSign(float x,float y,float size,Color green)
    {
        R(x-size,y-size*3,size*2,size*6,green);
        R(x-size*3,y-size,size*6,size*2,green);
    }

    private void YardVan(float x,float y,int age,YardColors c,bool ambulance)
    {
        var body=ambulance ? c.White : c.Roof;
        R(x-11,y-3,22,3,c.Shade);
        R(x-10,y-13,15,11,c.Ink); R(x-9,y-12,13,9,body);
        R(x+4,y-10,7,8,c.Ink); R(x+5,y-9,5,4,c.Window);
        R(x+5,y-5,6,2,body); R(x+9,y-5,2,2,c.White);
        if(age<6) for(int i=-6;i<8;i+=12) Oval(x+i,y-2,2.6f,2.6f,c.Ink);
        else R(x-9,y-2,18,1.5f,c.Window);
        if(ambulance)
        {
            CareSign(x-3,y-8,1,c.Mark);
            R(x+1,y-15,4,2,c.Window);
        }
        else R(x-8,y-9,11,2,c.Mark);
    }

}
