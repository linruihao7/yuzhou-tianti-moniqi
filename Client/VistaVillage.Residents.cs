using System;
using Godot;

public partial class VistaVillage
{
    private readonly record struct LocalDress(uint Cloth,uint Skirt,uint Hat,uint Trim);
    private static readonly LocalDress[] DressByTown =
    [
        new(0xb3522b,0xe9ae50,0xa23d24,0xffe0a4), new(0x187b6a,0xe3bd59,0x8ac745,0xf4df77), new(0x3f573a,0x99572e,0x513828,0xffe2ae),
        new(0xc77d2b,0x689345,0xf5c04f,0xfff1bc), new(0x126f87,0x36c0ad,0xedd490,0x9ef1ed), new(0x34446a,0xdcded6,0x24354a,0xf78055),
        new(0xf0eee1,0x3571ad,0x296ba6,0xeeb845), new(0x1e8b93,0xf4d481,0xdef9ed,0xffb640), new(0xc53928,0x34413f,0x302b38,0xffc849),
        new(0x993a2b,0xb8b3b1,0x934034,0xffd77f), new(0x4a6576,0x28374f,0x68504a,0xfe9b42), new(0xac241c,0x1e7268,0x21373a,0xf2c05f),
        new(0x305278,0xa84232,0x80412c,0xffcf75), new(0x343e55,0x6a7782,0xe99337,0xff972a), new(0x2d796e,0xebd9ac,0x367e76,0xffe689),
        new(0x2f5a9b,0xe3edfb,0x373f51,0x87ddff), new(0xd05a3c,0xf9ca8a,0x468454,0xffdd73), new(0x492970,0xab3782,0x352057,0x63fff4),
        new(0xf1fff7,0x1c9885,0xf2ffff,0x74ffd3), new(0x183c40,0xb4772e,0x283c3d,0xffd16e), new(0x9283df,0xcaf1ff,0x87a1f9,0xf2bfff),
        new(0x34283f,0xae742d,0x2a2134,0xffcd61), new(0xe7edf0,0xbf2046,0xf2f3f2,0xff5871), new(0x41278b,0x7574de,0x5743a0,0x79fff7)
    ];
    private static readonly uint[] Skin = [0xf1bd84,0xd9965a,0xf3c797,0xd6834b,0xbb7849];
    private static readonly uint[] Hair = [0x48352d,0x573929,0x723f2b,0x47333c,0x8d5b3e];

    private void DrawResident(Resident p)
    {
        float scale = PersonScale(p);
        float stride = p.Walking ? MathF.Sin(p.Gait) : 0;
        bool usingTool = !p.Walking && p.Cargo is Load.Hoe or Load.Hammer;
        float working = usingTool ? .5f+.5f*MathF.Sin(_time*10+p.Id) : 0;
        float lift = MathF.Abs(stride)*1.4f-working;
        var foot = p.Pos + p.Offset;
        int age=p.Home.Age;
        int theme=p.Home.Buildings.Theme;
        var dress=DressByTown[age*3+theme];
        var coat=Dye((p.Id+(int)p.Role)%3==1 ? dress.Skirt : dress.Cloth);
        var trim=age>=6 || age==5 && theme==2 ? Tone(dress.Trim) : Dye(dress.Trim);
        var edge = Dye(0x24202a);
        var sun = coat.Lerp(Dye(0xffebad),.28f);
        var cap = Dye(Hair[(p.Id*7)%Hair.Length]);
        var skin = Dye(Skin[p.Id%Skin.Length]);
        var sash=Dye(dress.Skirt);
        DrawSetTransform(foot,0,Vector2.One*scale);
        Oval(1,0,6.6f,2.4f,Dye(0x30282a,.54f));
        if(p.Journey != Journey.None)
        {
            Oval(1,1,8,3,Tone(0xffd56c,.24f));
            if (_light < .72f)
            {
                float intensity = .72f - _light;
                for (int k=0;k<4;k++)
                    DrawCircle(new(5*p.Face,-6),10+6*k,Tone(0xffb94c,intensity*(.17f-k*.03f)));
            }
            if(p.Journey is Journey.Food or Journey.Knowledge)
            {
                DrawSetTransform(foot,0,new Vector2(p.Face*scale,scale));
                Cart(p);
            }
        }
        DrawSetTransform(foot+Vector2.Up*lift*scale,0,new Vector2(p.Face*scale,scale));
        R(-2.8f+stride*1.6f,-3,2.5f,3,edge);
        R(.8f-stride*1.6f,-3,2.5f,3,edge);
        if(age is 2 or 3)
        {
            float hem=-5-stride*.6f;
            Q(sash,new(-4,-9),new(1,-8),new(-2,-2),new(hem,-3));
            R(hem,-3.2f,3,1.4f,trim);
        }
        R(-4,-10,8,8,edge);
        R(-3,-8,6,5,coat);R(-3,-8,1.7f,5,sun);
        R(-3,-4.5f,6,1,Dye(0x684337));
        R(0,-4.5f,1.6f,1,Dye(0xffcf62));
        R(-3,-9.5f,7,2,sash);
        R(-4,-8.5f,2.5f,3,sash);
        if(age<=3) L(-2,-8,2,-5,trim,1.2f);
        else
        {
            R(-2,-8,1.3f,4,trim); R(1.3f,-8,1.3f,4,trim);
            if(age>=6) R(-4,-9,8,1.3f,trim);
        }
        var wear=StreetWear(p);
        if(wear is {} outfit)Robe(outfit,stride,p.Index,false);
        R(-3.5f,-8.5f,1.8f,2,Dye(p.Home.Civ==0 ? 0xff6932u : 0x57cde6u));
        R(-4.3f,-16,9.4f,7,edge);
        R(-3.1f,-14.5f,7.1f,4.6f,skin);
        R(-4,-16,7.4f,3.2f,cap);R(-4,-14,2.5f,4.2f,cap);
        R(-3.7f,-16.5f,4.7f,1.4f,cap.Lightened(.2f));
        R(-1,-12.8f,1.2f,1.7f,edge);R(2,-12.8f,1.2f,1.7f,edge);
        R(-2.1f,-11.2f,1.3f,1,Dye(0xe28a63));
        if(wear is {} capStyle)Crown(capStyle,stride,false);
        else ResidentHeadwear(age,theme,p,Dye(dress.Hat),trim,edge);
        float arm = stride*1.3f + working*4;
        R(-3+arm,-7,2.5f,3.6f,skin);
        R(2-arm,-7,2.6f,2.9f,skin);
        switch(p.Cargo)
        {
            case Load.Grain:
            case Load.Bundle:
                R(-6,-10,5,7,edge);
                R(-6,-9,4,5,Dye(p.Cargo==Load.Grain ? 0xf2bc59u : 0x967357u));
                R(-6,-8,4,1,Dye(0xffdd8b));R(-5,-11,2,2,Dye(0xa4743e));
                break;
            case Load.Hoe:
            case Load.Hammer:
                var ash=Dye(0x67432e);
                L(3,-4,7+working*3,-11+arm*2,ash,1.7f);
                R(5+working*3,-12+arm*2,p.Cargo==Load.Hammer ? 5 : 4,2.1f,Dye(0x535264));
                R(5+working*3,-12+arm*2,3.8f,1,Dye(0xeee7c8));
                break;
            case Load.Wood:
                R(-5,-7,11,3,edge);
                R(-5,-7,10,2,Dye(0xb27547));R(4,-7,2,2,Dye(0xefcd7d));
                break;
            case Load.Journal:
                R(2,-8,4.5f,4,Dye(0x7b422c));R(3,-8,3.3f,3,Dye(0xf2dfb3));
                break;
            case Load.Lamp:
                R(4,-8,4,6,Dye(0x7c4d30)); R(5,-7,2,4,Tone(0xffdd89));
                DrawCircle(new(6,-5),10,Tone(0xffba44,.19f));
                break;
        }
        if (p.Journey != Journey.None && _light < .72f)
        {
            R(4,-9,4,6,edge); R(4.6f,-8,2.8f,4,Tone(0xffdd89));
            R(5,-7,1.5f,2,Tone(0xfff9d6));
        }
    }

    private void ResidentHeadwear(int age,int theme,Resident p,Color hat,Color trim,Color edge)
    {
        bool field=p.Role is Trade.Farmer or Trade.Miller;
        float brim=field ? 6.5f : 5;
        var lit=hat.Lerp(Dye(0xfff2cb),.34f);
        if(age>=6)
        {
            var visor=Dye(theme==0 ? 0x126a7eu : theme==1 ? 0x44253bu : 0x291c67u);
            R(-5,-16,11,5,edge); R(-4,-15,9,3,visor);
            R(-5,-18,10,3,hat); R(1,-15,3,1.3f,trim);
            if(theme==0)
            {
                Oval(0,-17,5,2.8f,hat);
                R(-3,-19,6,1,lit);
                if(age==7) DrawArc(new(0,-16),5.7f,MathF.PI,MathF.Tau,10,trim,1.4f);
                else R(-5,-15,2,4,trim);
            }
            else if(theme==1)
            {
                Q(trim,new(-5,-16),new(-5,age==7 ? -22:-19),new(3,-16));
                R(-5,-15,2,5,hat); R(-4,-13,2,2,trim);
            }
            else
            {
                Q(lit,new(-4,-18),new(0,-21),new(4,-18));
                R(-6,-17,2,5,trim); R(5,-17,2,5,trim);
                if(age==7) { R(-5,-21,1.5f,5,trim); R(4,-21,1.5f,5,trim); }
            }
            return;
        }
        switch(age*3+theme)
        {
            case 0: // Pigmented leather band and feather.
                R(-4,-15,8,1.6f,hat); L(-3,-15,-5,-20,trim,2);
                if(field) R(-2,-18,2,3,lit);
                break;
            case 1:
                Q(hat,new(-6,-14),new(-3,-19),new(5,-15)); R(-5,-15,10,1.4f,trim);
                L(-2,-17,1,-21,lit,2);
                break;
            case 2:
                R(-5,-17,10,3,hat); R(-4,-19,7,3,hat); R(-5,-15,10,1.6f,trim);
                R(-5,-14,2,4,hat);
                break;
            case 3:
                R(-brim,-15,2*brim,2,edge); R(-brim,-16,2*brim,2,hat);
                R(-3,-19,6,4,hat); R(-3,-17,6,1.2f,Dye(0x9a5228)); R(-3,-19,5,1,trim);
                break;
            case 4:
                Q(hat,new(-brim,-14),new(0,-20),new(brim,-14));
                L(-brim,-14,0,-20,lit,1.5f); R(-brim,-15,2*brim,1.2f,Dye(0x176575));
                break;
            case 5:
                R(-4,-17,9,3,hat); R(-2,-20,4,4,hat); R(-2,-18,4,1.5f,trim);
                if(field) R(-6,-15,12,1.5f,lit);
                break;
            case 6:
                L(-4,-16,3,-14,trim,1.6f); R(-5,-18,3,3,hat);
                R(-1,-18,2,2,trim); R(2,-16,2,2,trim);
                break;
            case 7:
                Oval(0,-16,5.8f,3.5f,hat); L(-4,-14,3,-18,Dye(0x288a95),1.6f);
                R(1,-16,2,2,trim);
                break;
            case 8:
                R(-5,-16,10,2,hat); R(-4,-19,7,3,Dye(0xe74b31)); R(-3,-21,3,2,trim);
                R(-4,-16,8,1.4f,trim);
                break;
            case 9:
                Q(hat,new(-5,-14),new(-4,-18),new(2,-20),new(5,-14));
                R(-5,-15,10,1.3f,trim); R(-5,-14,2,4,hat);
                break;
            case 10:
                R(-5,-18,10,4,hat); R(-4,-19,8,2,lit); R(-5,-16,10,2,Dye(0x919398));
                R(-5,-14,2,4,hat); R(1,-16,2,2,trim);
                break;
            case 11:
                R(-6,-15,12,1.5f,hat); R(-4,-18,8,4,hat); R(-2,-20,4,3,hat);
                R(-4,-16,8,1.5f,Dye(0xb53c26)); R(-1,-18,2,2,trim);
                break;
            case 12:
                R(-4,-17,8,3,hat); R(-4,-15,10,1.4f,lit);
                if(p.Role==Trade.Driver) R(-4,-20,7,4,edge);
                break;
            case 13:
                R(-4,-18,8,4,hat); R(-5,-16,11,2,trim);
                R(-4,-14,8,2,edge); R(1,-14,2,2,lit);
                break;
            case 14:
                R(-3,-20,7,6,hat); R(-5,-15,11,1.5f,lit); R(-3,-17,7,1.4f,trim);
                break;
            case 15:
                if(field || p.Role==Trade.Driver) { R(-4,-17,8,3,hat); R(2,-15,4,1.5f,lit); }
                else { R(-3,-14,8,1.2f,edge); R(2,-14,2,1,trim); }
                break;
            case 16:
                Oval(0,-16,5,2.7f,hat); R(-brim,-15,2*brim,1.5f,trim); R(-4,-17,3,1.3f,lit);
                break;
            case 17:
                R(-4,-18,8,3,hat); R(-3,-19,5,2,Dye(0xd446a8));
                R(-5,-15,10,2,edge); R(-2,-15,7,1.3f,trim); R(-5,-15,2,4,trim);
                break;
        }
        if(age>=4 && p.Role==Trade.Builder)
        {
            R(-4,-18,8,3,Dye(0xffb039)); R(-5,-16,11,1.7f,Dye(0xffdc6a));
        }
    }

    private void Cart(Resident p)
    {
        var timber=Dye(0x71472a);
        var board=Dye(0xd59147);
        var rail=Dye(0xf1bb6a);
        Oval(-14,0,11,3,Dye(0x38342e,.45f));
        L(-12,-4,-3,-5,timber,1.5f);
        if(!p.Returning)
        {
            for(int i=0;i<3;i++)
            {
                float x=-21+i*4;
                R(x,-12,5,7,timber);
                R(x+1,-12,4,6,Dye(p.Journey==Journey.Knowledge ? 0xe7dabbU : 0xfcd372U));
                R(x+1,-13,2,2,board);
            }
        }
        if(p.Home.Art is {PublicWorks:true} a)
        {
            var k=a.School.Focus;
            var paints=Pigments(k,a.School.Operating);
            timber=paints.Ink;board=paints.Roof;rail=paints.Rim;
            CargoTail(-22,-9,k,paints,a.Changed,p.Walking?MathF.Sin(p.Gait):0);
        }
        R(-23,-9,16,6,timber);R(-22,-8,14,3,board);R(-23,-9,16,1,rail);
        DrawCircle(new(-16,-3),3.5f,Dye(0x3b3332));
        DrawCircle(new(-16,-3),2.2f,board);
        var spoke=Vector2.FromAngle(p.Gait)*2;
        DrawLine(new Vector2(-16,-3)-spoke,new Vector2(-16,-3)+spoke,timber,1.1f);
        R(-22,-19,1.4f,10,timber);R(-21,-19,6,4,Dye(p.Home.Civ==0 ? 0xfd7842u : 0x59c9e3u));
    }
}
