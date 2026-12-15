using Cosmos.Core;
using Godot;
using System;
using LF=LakeKit.Form;

internal sealed partial class LakeKit
{
    private readonly record struct TreeSite(Transform3D Pose,int Limit,bool Rock);
    private static readonly TreeSite[] Stands=PlaceStands();
    private static TreeSite[] PlaceStands()
    {
        var list=new System.Collections.Generic.List<TreeSite>();
        var rng=new Random(161824);
        for(int patch=0;patch<112;patch++)
        {
            float x=rng.NextSingle()*64-32,z=rng.NextSingle()*51-27;
            bool rock=patch%4==0;
            int count=rock?5:8;
            for(int j=0;j<count;j++)
            {
                var p=new Vector2(x+rng.NextSingle()*4.1f,z+rng.NextSingle()*3.21f);
                var seat=Seat(p);
                if(p.LengthSquared()>33*33||seat.Y<Curve(p.X,p.Y)+3.22f||seat.Y>Radius+6.9f)continue;
                bool safe=true;
                for(int i=0;i<Pads.Length;i++)
                {
                    var d=(Pads[i]-p).Abs();
                    if(d.X<PadWidths[i]+.87f&&d.Y<PadDepths[i]+.87f)safe=false;
                }
                foreach(var path in Roads)
                    for(int i=1;i<path.Length;i++)
                    {
                        var h=path[i]-path[i-1];
                        float t=Mathf.Clamp((p-path[i-1]).Dot(h)/h.LengthSquared(),0,1);
                        if(p.DistanceSquaredTo(path[i-1]+t*h)<.66f)safe=false;
                    }
                if(!safe)continue;
                float k=.36f+rng.NextSingle()*.74f;
                list.Add(new(Scale(new Transform3D(new Basis(Vector3.Up,rng.NextSingle()*Mathf.Tau),seat),k),
                    rng.Next(1,98),rock));
            }
        }
        return list.ToArray();
    }
    private void Community(Body b)
    {
        var at=b.Pose;
        switch(b.Tag.Id)
        {
            case Part.Lake:
                // At orbital scale these plants are sub-pixel. Relief, ground
                // albedo and the water table remain the exact same geometry.
                float px=_focal/Mathf.Max(.1f,Camera.Position.DistanceTo(Centre));
                if(px>2.44f)
                    foreach(var tree in Stands)
                    {
                        if(tree.Rock)
                        {
                            if(tree.Limit>Region.IceLine)continue;
                            Put(b,Form.Shard,tree.Pose,tree.Limit%3,false,0);
                        }
                        else if(tree.Limit<Region.Green)
                            Put(b,Form.Tree,tree.Pose,tree.Limit%3,false,px>62?1:0);
                    }
                break;
            case Part.Ice:
                Put(b,Form.IceWorks,at,Style);
                if(P.InitialReserve>P.IceReserve)
                {
                    Put(b,Form.Mine,Scale(at*At(-1.36f,.12f,-.94f),.39f),Style%3);
                    int stock=Math.Clamp((P.IceReserve*5+P.InitialReserve-1)/P.InitialReserve,0,5);
                    for(int i=0;i<stock;i++)Put(b,Form.Shard,at*At(.16f+i*.44f,.16f,-1.31f),i%3);
                }
                break;
            case Part.OldPort:
                Put(b,Form.Old,at,Region.OldPort?0:1);
                Put(b,Form.Wharf,at*At(.69f,0,-1.15f)*Turn(-.58f),0);
                Put(b,Form.Road,Transform3D.Identity,0,!Region.RoadBlocked,Math.Min(1,b.Lod));
                if(Region.RoadBlocked)
                    Put(b,Form.Stake,new(Basis.Identity,RoadPoint(0,Steps(0)*4/5)),power:false);
                else if(Region.OldResidents>0)Hauler(b,0);
                Residents(b,Region.OldResidents);
                break;
            case Part.NewPort:
                Put(b,Form.New,at,Region.NewPort?0:1);
                Put(b,Form.Wharf,at*At(-.76f,0,-1.31f)*Turn(.62f),1);
                Put(b,Form.Bypass,Transform3D.Identity,1,Region.NewPort,Math.Min(1,b.Lod));
                Put(b,Form.Causeway,Transform3D.Identity,2,Region.NewPort,Math.Min(1,b.Lod));
                for(int j=0;j<3;j++)
                    Put(b,Form.House,Scale(at*At((j-1)*1.05f,.54f,-1.13f),.211f),j,Region.NewResidents>0);
                if(Region.NewPort&&Region.NewResidents>0)
                {
                    Hauler(b,2);
                    if(Region.Farm&&Region.Crops>0)Hauler(b,1);
                }
                Residents(b,Region.NewResidents);
                break;
            case Part.Town:
                Put(b,Form.District,at,Style);
                for(int j=0;j<6;j++)
                {
                    var house=at*At((j%3-1)*1.96f,.806f,-1.23f+1.72f*(j/3));
                    Put(b,Form.House,Scale(house,.366f),j%4);
                }
                if(P.SurfaceIndustry)
                {
                    var yard=at*At(-3.14f,.19f,.19f);
                    Put(b,Form.Yard,yard,Style,Region.Population>0);
                }
                if(P.GasSupplied>0||P.GasUsed>0)
                    Put(b,Form.Pump,at*At(3.18f,.19f,-.44f),Style,P.Running&&P.Decision==1);
                break;
            case Part.Farm:
                Put(b,Form.Field,at,Math.Clamp(Region.Crops/21,0,4));
                for(int s=0;s<3;s++)
                    Put(b,Form.Greenhouse,Scale(at*At(2.46f,.63f,(s-1)*1.27f),.32f),s);
                break;
        }
    }
    private void Residents(Body b,int residents)
    {
        // These suit figures are the first three actual names at this port.
        // Landing light and gate remain independent of how many figures fit.
        for(int i=0;i<Math.Min(residents,3);i++)
        {
            int id=P.Residents[i];
            float phase=Cycle(3)+id*.73f;
            var worker=b.Pose*At(1.13f+.31f*i+.057f*Mathf.Sin(phase),.206f,1.03f)*Turn(Mathf.Cos(phase)*.66f);
            worker=Scale(worker,1.53f);
            Put(b,Form.Worker,worker,id%6);
            foreach(int s in Signs)
                Put(b,Form.Sleeve,worker*At(.054f*s,.129f,0)*Axis(Vector3.Right,.43f*Mathf.Cos(phase+s)),id%6);
        }
    }
    private void Hauler(Body b,int road)
    {
        float phase=Cycle(road==1?9:5)+.37f*road;
        int steps=Steps(road);
        float where=(.5f-.31f*Mathf.Cos(phase))*steps;
        int i=Math.Min(steps-1,(int)where);
        var a=RoadPoint(road,i);var c=RoadPoint(road,i+1);
        var forward=(c-a).Normalized()*(Mathf.Sin(phase)>=0?1:-1);
        var side=forward.Cross(Vector3.Up).Normalized();
        var pose=new Transform3D(new Basis(forward,side.Cross(forward),side),a.Lerp(c,where-i));
        Put(b,Form.Truck,pose,road);
        float roll=-RoadLengths[road]*where/(steps*.089f);
        foreach(int s in Signs)foreach(int t in Signs)
            Put(b,Form.Wheel,pose*At(.173f*s,.089f,.154f*t)*Axis(Vector3.Back,roll));
    }
}

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private static readonly Color Fir=new("285748"),Husk=new("e3ad45"),Olive=new("84984a"),
            Decking=new("ad8164"),Wheat=new("e8cf7d"),IceBlue=new("9edcee",.48f);
        internal void LakeWorks(LF form,int variant)
        {
            switch(form)
            {
                case LF.Old:LakePort(false,variant==1);break;
                case LF.New:LakePort(true,variant==1);break;
                case LF.Wharf:Waterfront(variant==1);break;
                case LF.District:
                    Box(new(0,.026f,0),new(7.82f,.336f,4.26f),ColdAlloy);
                    for(int j=-3;j<=3;j++)
                    {
                        Box(new(j,.207f,1.57f),new(.79f,.043f,.087f),Husk);
                        Box(new(j,.27f,2.06f),new(.48f,.24f,.111f),Amber);
                    }
                    for(int side=-1;side<=1;side+=2)
                    {
                        Box(new(2.79f*side,.32f,0),new(.17f,.27f,4.11f),WorksPaint(variant));
                        Lattice(new(3.62f*side,.2f,-1.86f),new(3.62f*side,1.83f,-1.86f),.17f,.17f,3,Orange);
                        Drum(1.82f,2.12f,.093f,.093f,Ice,new(3.62f*side,0,-1.86f));
                    }
                    break;
                case LF.Yard:case LF.Pump:
                    for(int j=-1;j<=1;j++)
                    {
                        var o=new Vector3(0,0,j*.72f);
                        float height=j==0?2.49f:1.81f;
                        Vessel(0,height,.29f,o,Basis.Identity,form==LF.Yard?Oxide:Teal);
                        Drum(height-.13f,height+.041f,.22f,.22f,Slate,o);
                        Box(o+new Vector3(0,.83f,.27f),new(.29f,.16f,.06f),form==LF.Yard?Amber:Azure);
                        Beam(o+Vector3.Up*height,o+new Vector3(.32f,height,.18f),.11f,Foil);
                    }
                    break;
                case LF.Field:Terraces(variant);break;
                case LF.IceWorks:
                    PortDeck(false);
                    for(int i=-2;i<=2;i++)
                        Box(new(i*.94f,.112f,-1.56f),new(.93f,.22f,.93f),ColdAlloy);
                    Lattice(new(2.16f,.06f,-1.24f),new(2.16f,2.24f,-1.24f),.39f,.39f,5,Orange);
                    Lattice(new(-1,2.21f,-1.24f),new(2.69f,2.21f,-1.24f),.31f,.33f,6,Foil);
                    Drum(.26f,1.93f,.18f,.21f,Frost,new(1.62f,0,-1.24f));
                    Box(new(1.62f,1.28f,-1.24f),new(.53f,.37f,.57f),Slate);
                    break;
                case LF.Road:case LF.Bypass:case LF.Causeway:Grade(variant);break;
                case LF.Stake:
                    for(int s=-1;s<=1;s+=2)
                        Box(new(.21f*s,.21f,0),new(.057f,.44f,.064f),Slate);
                    Box(new(0,.38f,0),new(.62f,.14f,.052f),Ivory);
                    for(int j=-2;j<=2;j++)Box(new(j*.113f,.38f,0),new(.06f,.137f,.062f),Orange,new Basis(Vector3.Back,.34f));
                    break;
                case LF.Truck:
                    Box(new(0,.179f,0),new(.568f,.119f,.31f),Dark);
                    Box(new(.182f,.273f,0),new(.21f,.177f,.324f),Ivory);
                    Box(new(.203f,.298f,0),new(.187f,.067f,.338f),Glass);
                    Box(new(-.104f,.291f,0),new(.342f,.162f,.309f),variant==0?Orange:Teal);
                    Box(new(-.104f,.376f,0),new(.34f,.027f,.342f),Alloy);
                    for(int s=-1;s<=1;s+=2)
                        Box(new(.291f,.199f,s*.104f),new(.023f,.047f,.08f),Ice);
                    break;
                case LF.Wheel:
                    Drum(-.039f,.039f,.089f,.089f,Ink,default,AlongZ,Mid?16:8);
                    Drum(-.046f,.046f,.046f,.046f,Alloy,default,AlongZ,8);
                    Box(new(.029f,0,0),new(.02f,.024f,.099f),Orange);
                    break;
                case LF.Tree:
                    Drum(-.18f,.49f,.073f,.048f,Decking,count:5);
                    for(int i=0;i<3;i++)
                    {
                        var leaf=variant==0?new Color("3f7857"):variant==1?new Color("54754a"):new Color("2c5d46");
                        Drum(.11f+.205f*i,.63f+.199f*i,.261f-i*.036f,.014f,leaf,count:Mid?9:5);
                    }
                    break;
                case LF.Shard:
                    var b=new Basis(Vector3.Back,.13f*(variant-1));
                    Drum(-.21f,.52f+.11f*variant,.33f,.21f,IceBlue,default,b,5);
                    Drum(.518f+.11f*variant,.69f+.117f*variant,.21f,.046f,Frost,default,b,5);
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(form));
            }
        }
        private void PortDeck(bool newer)
        {
            float width=newer?5.39f:4.47f;
            Box(new(0,.033f,0),new(width,.345f,2.93f),Slate);
            Box(new(0,.169f,0),new(width+.041f,.067f,2.97f),newer?ColdAlloy:Decking);
            var seat=new Vector3(0,0,.42f);
            Drum(.202f,.271f,1.08f,1.04f,Dark,seat,count:Sides);
            Ring(.27f,.282f,.82f,.947f,Foil,seat,count:Sides);
            Drum(.269f,.358f,.35f,.268f,Frost,seat,count:Small);
            for(int j=0;j<12;j++)
            {
                var b=new Basis(Vector3.Up,j*Mathf.Pi/6);
                Box(seat+b.Z*.93f+b.Y*.298f,new(.106f,.034f,.134f),j%3==0?Ice:Enamel,b);
            }
            for(int s=-1;s<=1;s+=2)
            {
                float x=(newer?2.53f:2.09f)*s;
                Box(new(x,.17f,1.44f),new(.29f,.32f,.161f),newer?Azure:Amber);
                if(Mid)Lattice(new(x,-.17f,1.34f),new(x,.11f,-1.33f),.14f,.13f,5,Alloy);
                // Fender piles and retaining walls continue under the low bank.
                for(int j=-1;j<=1;j++)
                {
                    var foot=new Vector3(x,0,j*1.34f);
                    Drum(-1.23f,.16f,.189f,.143f,Dark,foot,count:8);
                    Ring(-.18f,.05f,.124f,.188f,ColdAlloy,foot,count:8);
                }
                var stripe=newer?Teal:Orange;
                var barrier=new Vector3(x*.77f,.31f,1.41f);
                Box(barrier,new(width*.187f,.17f,.112f),stripe);
                for(int j=-2;j<=2;j++)
                {
                    var post=barrier+new Vector3(.169f*j,0,0);
                    Box(post+Vector3.Back*.063f,new(.074f,.161f,.031f),Frost,new Basis(Vector3.Back,-.47f));
                }
                var lane=new Vector3(s*(newer?1.67f:1.47f),.214f,.46f);
                for(int j=-3;j<=3;j++)
                    Box(lane+Vector3.Back*j*.164f,new(.239f,.022f,.097f),j%3==1?stripe:ColdAlloy);
                Box(lane+Vector3.Right*.189f*s,new(.047f,.03f,1.23f),Husk);
                if(!Mid)continue;
                for(int j=0;j<11;j++)
                {
                    float z=(j-5)*.24f;
                    Box(new(x+.033f*s,.183f,z),new(.32f,.062f,.083f),j%3==0?Aurum:Rib);
                    if(Fine)Box(new(x*.67f,.213f,z),new(.438f,.015f,.022f),Dark);
                }
            }
        }
        private void LakePort(bool newer,bool abandoned)
        {
            PortDeck(newer);
            if(!newer)
            {
                // The orange working crane folds against its western gantry at
                // evacuation. Its lattice and the old customs hall stay in place.
                var band=abandoned?new Color("9b5438"):Orange;
                var pivot=new Vector3(-1.87f,.2f,-.64f);
                Lattice(pivot,pivot+Vector3.Up*3.63f,.54f,.64f,7,band);
                Box(pivot+Vector3.Up*3.19f,new(.88f,.54f,.91f),Ivory);
                Box(pivot+Vector3.Up*3.21f,new(.91f,.24f,.94f),Glass);
                Drum(3.51f,3.74f,.42f,.42f,Slate,pivot);
                if(Mid)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        var end=pivot+Vector3.Right*.444f*side;
                        Beam(end,end+Vector3.Up*3.07f,.055f,Alloy);
                        for(int i=1;i<14;i++)
                        {
                            var point=end+Vector3.Up*(.214f*i);
                            Beam(point-Vector3.Back*.159f,point+Vector3.Back*.159f,.038f,band);
                        }
                    }
                    for(int j=0;j<3;j++)
                    {
                        var tank=new Vector3(1.88f,0,.076f+j*.375f);
                        Drum(.2f,.823f,.161f,.161f,j==0?band:ColdAlloy,tank);
                        Drum(.8f,.87f,.177f,.151f,Enamel,tank);
                        Ring(.32f,.39f,.157f,.179f,Foil,tank);
                    }
                }
                var arm=pivot+Vector3.Up*3.74f;
                var boom=new Basis(Vector3.Back,abandoned?-1.06f:.17f);
                Lattice(arm-boom.X*.91f,arm+boom.X*3.09f,.28f,.36f,Mid?8:4,band);
                Box(arm-boom.X*.77f,new(.68f,.475f,.56f),Rib,boom);
                var apex=arm+Vector3.Up*.79f;
                Beam(arm,apex,.095f,Alloy);
                Beam(apex,arm+boom.X*2.7f,.052f,Dark);
                Beam(apex,arm-boom.X*.87f,.055f,Dark);
                Drum(.76f,.94f,.073f,.104f,Red,arm);
                var tip=arm+boom.X*2.92f;
                Beam(tip,tip+Vector3.Down*.54f,.037f,Slate);
                Box(tip+Vector3.Down*.55f,new(.14f,.21f,.14f),Foil);
                Box(new(.62f,.59f,-.949f),new(2.99f,.81f,.75f),abandoned?ColdAlloy:Ivory);
                Box(new(.62f,.64f,-.558f),new(2.92f,.253f,.052f),Ink);
                Box(new(.62f,1.04f,-.949f),new(3.13f,.19f,.83f),band);
                for(int i=-3;i<=3;i++)
                    Box(new(.62f+.393f*i,.64f,-.518f),new(.27f,.17f,.035f),Amber);
            }
            else
            {
                for(int s=-1;s<=1;s+=2)
                {
                    var origin=new Vector3(s*2.22f,.19f,-.44f);
                    float level=s==1?4.23f:3.06f;
                    var paint=abandoned?Slate:Teal;
                    Drum(0,.42f,.52f,.449f,Alloy,origin);
                    Drum(.39f,level,.441f,.213f,paint,origin);
                    for(int j=1;j<=4;j++)
                    {
                        float y=j*.164f*level,r=.458f-.045f*j;
                        Ring(y,y+.119f,r-.06f,r+.027f,j%2==1?Ivory:SeaLight,origin,count:Small);
                    }
                    var top=origin+Vector3.Up*level;
                    for(int i=0;i<3;i++)
                    {
                        var radial=new Basis(Vector3.Up,i*Mathf.Tau/3);
                        Beam(origin+radial.Z*.47f,top+radial.Z*.19f,.103f,Enamel);
                    }
                    Cushion(top,new(.411f,.33f,.411f),OceanGlass,true);
                    Ring(level-.23f,level,.27f,.523f,Ivory,origin);
                    Ring(level-.13f,level-.024f,.514f,.547f,Ice,origin);
                    Drum(level+.23f,level+.72f,.045f,.029f,Foil,origin);
                }
                // Crane rails and climbable maintenance access on the inner
                // tower faces, service cabin and mooring winch under the walk.
                for(int s=-1;s<=1;s+=2)
                {
                    float side=2.21f*s;
                    var garage=new Vector3(side,.54f,.52f);
                    Box(garage,new(.51f,.69f,.84f),ColdAlloy);
                    Box(garage+Vector3.Up*.299f,new(.58f,.114f,.88f),Frost);
                    Box(garage+Vector3.Back*.429f,new(.358f,.393f,.048f),Slate);
                    for(int j=0;j<4;j++)
                        Box(garage+new Vector3(-.136f+j*.093f,.008f,.461f),new(.045f,.289f,.043f),j==1?Aurum:Alloy);
                    Drum(.32f,.77f,.164f,.164f,Copper,new(side-.359f*s,0,.17f));
                    Ring(.72f,.83f,.161f,.218f,Enamel,new(side-.359f*s,0,.17f));
                    if(!Mid)continue;
                    float climb=side-.452f*s;
                    for(int rung=0;rung<14;rung++)
                        Beam(new(climb,.34f+.147f*rung,-.293f),new(climb,.34f+.147f*rung,-.092f),.037f,Husk);
                    for(int k=0;k<2;k++)
                        Beam(new(climb,.25f,-.293f+.201f*k),new(climb,2.39f,-.293f+.201f*k),.036f,Enamel);
                    Beam(new(side*.89f,2.17f,-.664f),new(side*.89f,2.17f,.376f),.083f,Alloy);
                    Beam(new(side*.89f,2.17f,.376f),new(side*.89f,.361f,.376f),.074f,Teal);
                    Box(new(side*.89f,1.27f,.38f),new(.18f,.33f,.19f),Yellow);
                }
                var band=abandoned?Slate:Ivory;
                Lattice(new(-2.23f,2.31f,-.57f),new(2.21f,2.31f,-.57f),.23f,.24f,8,band);
                Box(new(0,2.51f,-.57f),new(4.48f,.21f,.48f),OceanGlass);
                for(int j=-5;j<=5;j++)
                {
                    var joint=new Vector3(j*.373f,2.66f,-.565f);
                    Box(joint,new(.309f,.104f,.439f),j%3==0?Enamel:Teal);
                    Box(joint+Vector3.Up*.068f,new(.224f,.056f,.216f),j%3==0?Azure:Solar);
                }
                if(Mid)for(int j=-5;j<=5;j++)
                    Box(new(j*.374f,2.52f,-.32f),new(.22f,.121f,.04f),SeaLight);
            }
        }
        private void Waterfront(bool high)
        {
            float length=high?4.16f:3.45f;
            Box(new(0,.095f,-length*.5f),new(.91f,.18f,length),high?Enamel:Decking);
            for(int s=-1;s<=1;s+=2)
            {
                Beam(new(s*.43f,.39f,0),new(s*.43f,.39f,-length),.051f,Alloy);
                for(int j=0;j<=5;j++)
                {
                    var p=new Vector3(s*.41f,0,-length*j/5);
                    Drum(-3.16f,.39f,.067f,.058f,Slate,p,count:6);
                    Box(p+Vector3.Up*.42f,new(.11f,.092f,.11f),high?Ice:Aurum);
                }
            }
            Drum(-2.81f,.83f,.28f,.28f,high?Teal:Orange,new(0,0,-length));
            Ring(.62f,.71f,.27f,.34f,Alloy,new(0,0,-length));
            if(Mid)for(int j=0;j<24;j++)
                Box(new(0,.194f,-length*(j+.5f)/24),new(.75f,.028f,.021f),Rib);
        }
        private void Terraces(int crop)
        {
            Box(new(0,.037f,0),new(7.69f,.168f,5.15f),Decking);
            for(int row=0;row<4;row++)
            {
                var p=new Vector3(-1.16f,.137f,(row-1.5f)*1.21f);
                Box(p,new(5.06f,.114f,1.17f),Slate);
                Box(p+Vector3.Up*.06f,new(4.93f,.09f,1.12f),crop<2?Fir:Olive);
                Box(p+Vector3.Back*.563f,new(4.92f,.142f,.068f),OceanGlass);
                for(int j=-5;j<=5;j++)
                {
                    var grass=row<crop?Wheat:row==crop?Husk:new Color("7bb756");
                    Box(p+new Vector3(j*.449f,.126f,0),new(.32f,.13f+.024f*crop,1.03f),grass);
                    if(Fine)for(int k=-2;k<=2;k++)
                        Box(p+new Vector3(j*.449f,.217f+.012f*crop,k*.186f),new(.09f,.12f,.12f),grass);
                }
            }
            for(int i=-1;i<=1;i++)
                Box(new(2.46f,.183f,i*1.27f),new(1.87f,.21f,1.02f),ColdAlloy);
        }
        private void Grade(int route)
        {
            int count=LakeKit.Steps(route);
            var from=LakeKit.RoadPoint(route,0);
            for(int i=1;i<=count;i++)
            {
                var to=LakeKit.RoadPoint(route,i);
                var x=(to-from).Normalized();
                var z=x.Cross(Vector3.Up).Normalized();
                var axes=new Basis(x,z.Cross(x),z);
                var centre=(from+to)*.5f;
                float length=from.DistanceTo(to)+.036f;
                Box(centre-axes.Y*.068f,new(length,.136f,.54f),Slate,axes);
                if(i%3==0)Box(centre+axes.Y*.006f,new(length*.83f,.021f,.032f),Foil,axes);
                if(i%5==0)
                {
                    for(int s=-1;s<=1;s+=2)
                    {
                        var foot=centre+z*(s*.25f);
                        Box(foot-Vector3.Up*.34f,new(.074f,.91f,.078f),Alloy,axes);
                        Box(foot+Vector3.Up*.127f,new(.108f,.065f,.11f),route==0?Amber:Ice,axes);
                    }
                }
                if(Mid)for(int s=-1;s<=1;s+=2)
                    Box(centre+z*.257f*s+axes.Y*.011f,new(length,.051f,.049f),GreyKerb,axes);
                from=to;
            }
        }
        private static readonly Color GreyKerb=new("8699a8");
    }
}
