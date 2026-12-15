using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    // Calendar milestones are already in the saved history. Never start a
    // district's renovation clock on camera entry, pause, or a reload.
    private readonly record struct Tradition(LocalSchool School,int Pilot,int Public,int Vote,int Union)
    {
        public bool PublicWorks=>School.Level>=3 && Public>=2;
        public bool Changed=>School.Level==4 && Vote>=1;
        public bool Mixed=>School.Second!=PathKind.Common && Union>=1;
        public PathKind Service(int index)=>Mixed && (index%3==1 || index==6)?School.Second:School.Focus;
        public bool PilotWorks=>School.Level>=2 && Pilot>=1;
    }

    private static Tradition? ReadTradition(World w,Town t)
    {
        if(!w.HasPaths || t.Register==null || w.SchoolAt(t.Register.Id) is not {Level:>0} s)return null;
        int pilot=0,opened=0,vote=0,joined=0;
        var log=w.PathLog;
        for(int i=log.Count-1;i>=0;i--)
        {
            var e=log[i];
            if(e.Year<s.Since)break;
            if(e.Town!=s.Place)continue;
            int years=w.Year-e.Year;
            if(e.Kind=="融合")joined=years;
            if(e.Kind=="飞升")vote=years;
            if(e.Kind=="应用")opened=years;
            if(e.Kind=="试点"){pilot=years;break;}
        }
        return new(s,pilot,opened,vote,joined);
    }

    private readonly record struct Design(PathKind Kind,int Line,bool Transformed,bool Live,int Form)
    {
        public string Hall=>Kind switch
        {
            PathKind.Mind=>Transformed?"悬环圣庭":Line==0?"听潮塔":"叙忆殿",
            PathKind.Machine=>Transformed?"叠层机城":Line==0?"吊装总厂":"精工修造院",
            PathKind.Living=>Transformed?"母树花冠":Line==0?"潮生树屋":"育枝温房",
            PathKind.Digital=>Transformed?"浮栈中枢":Line==0?"分布书库":"传忆书塔",
            PathKind.Habitat=>Transformed?"云田风庭":Line==0?"集水台地":"风帆驿站",
            _=>Line==0?"救济钟楼":"联商会馆"
        };
        public string Name(int lot)=>lot switch
        {
            -1=>Hall,-3=>Paths.Name(Kind)+"动力坊",-4=>Paths.Name(Kind)+"市集",
            -5=>Paths.Name(Kind)+"街心庭",-6=>Paths.Name(Kind)+"工坊",
            >=12=>Paths.Name(Kind)+"店屋",_=>Paths.Name(Kind)+"民居"
        };
    }
    private static Design? Blueprint(Town t,int lot,BuildingState b)
    {
        if(t.Art is not {} a || !a.PilotWorks || b.Level==0 || b.Protected ||
            t.Age==0 || lot==-2 || lot==-6 && b.Age==7)return null;
        // Keep the first inhabited street and specialist stores. The trial
        // starts in the small square, then construction spreads by address.
        if(lot is 0 or 1)return null;
        int variant=Hash(t.Region*47+lot*97+t.Civ*37+a.School.Place*23);
        int wait=lot switch{-5=>0,-1=>1,-3=>2,-6=>3,-4=>4,_=>2+variant%9};
        if(lot==-5 ? a.Pilot<1 : lot==2?a.Pilot<4:a.Public<wait)return null;
        if(lot>=0 && lot<12 && !a.Changed && lot%3==0)return null;
        bool other=a.Mixed && a.Union>=Math.Max(1,wait/2) && (lot is -6 or 3 or 7 or 16 or 21);
        var k=other?a.School.Second:a.School.Focus;
        bool mature=a.Changed && a.Vote>=Math.Max(1,wait) && b.Age>=5;
        return new(k,other?0:a.School.Line,mature,a.School.Operating,
            (b.Variant/7+variant%17+b.Family*3)&7);
    }

    private readonly record struct Pigment(uint Ink,uint Side,uint Wall,uint Rim,uint Roof,uint Signal);
    private static readonly Pigment[] Crafts=
    [
        new(0x482638,0xa4482a,0xffdb97,0xffba43,0xba3038,0xffeb9b),
        new(0x241645,0x51408b,0xfff1de,0xffc55a,0x9651d4,0x87fff9),
        new(0x1c2334,0x465067,0xb2c0c5,0xffcc5a,0xe66b27,0x94ecff),
        new(0x302741,0x873d56,0xffbc94,0xffec9e,0xe44872,0xbbffab),
        new(0x121936,0x304779,0x589bcf,0x91fffa,0x2251ae,0xff74cc),
        new(0x173e43,0x29746a,0xfff2ce,0xffcb58,0x79b948,0x91fbea)
    ];
    private static Pigment Craft(PathKind k)=>Crafts[(int)k];
    private readonly record struct PaintBox(Color Ink,Color Side,Color Wall,Color Rim,Color Roof,Color Glow);
    private PaintBox Pigments(PathKind kind,bool live,int variation=0)
    {
        var p=Craft(kind);
        Color roof=Dye(p.Roof).Lerp(Dye(p.Rim),.08f*(variation%3));
        return new(Dye(p.Ink),Dye(p.Side),Dye(p.Wall),Dye(p.Rim),roof,
            live?Tone(p.Signal):Dye(p.Side).Darkened(.28f));
    }

    // Architectural massing follows the road depth. No roof on the south
    // edge can become a second central tower, even after a transformation.
    private void RouteBuilding(Town t,int lot,Vector2 at,float size,BuildingState b,Design d)
    {
        bool hall=lot==-1, civic=lot<0, shop=lot>=12, rear=at.Y<-30;
        int tier=b.Level;
        float width=hall?26:lot==-5?9:shop?12:civic?18:12+tier;
        float height=hall?30+b.Age*4+tier*4:lot==-5?9:shop?12+tier*2:
            (civic?19:rear?21:12)+tier*3+(d.Form%3)*2;
        if(b.Age<4)height*=b.Age==1?.58f:.77f;
        else if(d.Transformed)height*=hall?1.23f:rear?1.34f:1.09f;
        if(!hall && !shop && lot!=-5)height*=.86f+.058f*d.Form;
        if(at.Y>=30)height=Math.Min(height,27);
        var p=Pigments(d.Kind,d.Live,d.Form);
        Local(t,at,size);
        Oval(width*.24f,1,width*1.23f,width*.33f,Dye(0x162739,.4f));
        float pulse=_quiet || !d.Live?0:MathF.Sin(_time*1.65f+lot*1.37f);
        if(lot==-5)
        {
            Oval(0,0,10,3.3f,p.Ink);Oval(0,-1,9,3,p.Wall);
            Installation(0,-2,d.Kind,p,pulse,d.Transformed?1.18f:.9f,d.Transformed);
            return;
        }
        switch(d.Kind)
        {
            case PathKind.Mind: Sanctuary(width,height,hall,d,p,pulse);break;
            case PathKind.Machine: GantryHouse(width,height,hall,d,p,pulse);break;
            case PathKind.Living: CoralHome(width,height,hall,d,p,pulse);break;
            case PathKind.Digital: StackHouse(width,height,hall,d,p,pulse);break;
            case PathKind.Habitat: HangingFarm(width,height,hall,d,p,pulse);break;
            default: GuildHouse(width,height,hall,d,p,pulse);break;
        }
        if(!hall && !shop && lot!=-4)StreetWing(width,height,lot,d,p);
        // Retain the function of street-facing lots in every tradition.
        if(lot==-4 || shop)
        {
            R(-width*.77f,-9,width*1.54f,9,p.Ink);
            for(int i=-2;i<=2;i++)
            {
                float x=i*width*.29f-width*.15f;
                R(x,-10,width*.3f,4,i%2==0?p.Rim:p.Wall);
                R(x,-6,width*.3f,1.4f,i%2==0?p.Roof:p.Side);
                R(x,-3,width*.27f,2,i%2==0?Dye(0xe16f37):Dye(0x98c562));
            }
        }
        else
        {
            float door=hall?5:3;
            R(-door-1,-door*2-1,door*2+2,door*2+2,p.Ink);
            R(-door,-door*2,door*2,door*2,p.Side);
            R(-door,-door*2,door*2,1.4f,p.Glow);
            R(0,-door*2,1,door*2,p.Ink);
            R(-door-2,0,door*2+4,1.6f,p.Wall);
            if(lot is -3 or -6)
            {
                for(int n=0;n<3;n++)R(6+3*n,-5,2,5,n==1?p.Glow:p.Ink);
                R(-14,-5,7,5,p.Ink);R(-13,-4,5,3,p.Rim);
            }
        }
    }
}
