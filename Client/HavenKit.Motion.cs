using Cosmos.Core;
using Godot;
using System;

internal sealed partial class HavenKit
{
    internal sealed partial class Rig
    {
        private readonly int[] _residents=new int[7];
        private readonly int[] _signal=new int[4];
        private int Marks;
        private int Style(int actual)=>Preview>=0?Preview%6:Math.Abs(actual%6);
        private float Cycle(int days,long epoch)=>
            Mathf.Tau*((Time-epoch)%(days*World.DaySeconds))/(float)(days*World.DaySeconds);
        internal static Transform3D Socket(int n)=>Turn(Mathf.Pi*.5f*n+.19f)*At(0,12.8f,9.24f);
        private static Transform3D Gallery(int i)=>new(GalleryAxes,new(0,Deck,RingRadius(i)+Floor));
        private int PierCount=>Math.Max(Program.Berths,Program.Modules.Count+1);
        private static float HubHeight(int n)=>n==0?8.4f:5.2f-3.5f*(n-1);
        internal const float Platform=61.52f;
        private Transform3D Land(int site)=>Surfaces[site]*At(0,Platform,0);
        private static ForgeKit.Strata Soil(int site)=>new(true,0,site==2?3:5);
        internal void Locate(World world,Transform3D port,Vector3 planet,float radius,
            Transform3D silver,Transform3D ice,bool chart=false,int preview=-1)
        {
            if(World!=world){_pool.Clear();Array.Clear(_bayLod);}
            World=world;Port=port;Chart=chart;Preview=preview;
            Home=planet;HomeRadius=radius;Surfaces[2]=silver;Surfaces[3]=ice;
            var h=Program;
            Marks=(int)(StationKit.Seed(world.Seed,h.Owner,h.Id.Serial,h.Start/World.YearSeconds)&7);
            Bodies.Clear();Array.Clear(_signal);Array.Clear(_residents);
            int count=h.Modules.Count;
            Set(Centre,port,count==0?23:24+count*11,new(0,HubHeight(count),0));
            for(int i=0;i<count;i++)
            {
                var m=h.Modules[i];
                // The spin is evaluated at the requested date, even while an individual
                // window is being tracked. An isolated wheel still coasts on its bearing.
                float a=m.InstalledAt>0?Cycle(29+i*12,m.InstalledAt)*(i==1?-1:1):0;
                var frame=port*At(0,-7*i,0)*Turn(a);
                Set(new(Part.Module,i),frame,2*RingRadius(i)+7);
                if(m.Stage!=HavenStage.Frame)
                    Set(new(Part.Window,i),frame*Gallery(i),4.36f,new(0,.71f,.34f));
            }
            for(int i=0;i<PierCount;i++)
                Set(new(Part.Berth,i),port*Socket(i),5.9f,new(0,-1.15f,0));
            for(int i=2;i<=3;i++)
            {
                var site=h.Sites[i];var at=Land(i);
                Set(new(Part.Site,i),at,30);
                if(!site.Active)continue;
                Set(new(Part.Store,i),at*At(7,0,-4.7f),10,new(0,.96f,0));
                Set(new(Part.Landmark,i),at*At(-6.3f,0,-4.2f),9.4f,new(0,1.73f,0));
            }
            for(int i=0;i<h.Traffic.Count;i++)
            {
                var trip=h.Traffic[i];
                if(!trip.Loaded)continue;
                var pose=Flight(trip);
                Set(new(Part.Ship,trip.Id-1),pose,8.29f);
                if(trip.To==1&&trip.Berth>=0&&trip.Berth<4)_signal[trip.Berth]=trip.Leg<HavenLeg.Locked?1:2;
            }
            for(int i=0;i<h.People.Count;i++)
            {
                var person=h.People[i];
                if(!person.Alive||person.Location<1)continue;
                Transform3D walk;
                if(person.Location==1&&person.Module>=4&&Bodies.TryGetValue(new(Part.Window,person.Module-4),out var flat))
                {
                    int rank=_residents[person.Module]++;
                    float x=rank switch{0=>-.34f,1=>.34f,2=>-1.02f,3=>1.02f,4=>-1.65f,_=>1.65f};
                    walk=flat.Pose*At(x,0,person.OnDuty?.72f:.49f);
                }
                else
                {
                    int rank=_residents[person.Location]++;
                    float x=-2.14f+.49f*(rank%10);
                    if(person.Location==1)walk=port*At(x,10.55f,2.52f+rank/10*.44f);
                    else walk=Land(person.Location)*At(x,0,(person.OnDuty?-2.72f:-.93f)+rank/10*.38f);
                }
                if(person.Age(Time)<2)
                {
                    Set(new(Part.Person,i),walk,.38f,Vector3.Up*.143f);
                    continue;
                }
                float adult=Mathf.Lerp(.97f,1.81f,Mathf.Clamp(person.Age(Time)/16f,0,1));
                Set(new(Part.Person,i),Scale(walk,adult),.231f,Vector3.Up*.103f);
            }
        }
        private void City()
        {
            var h=Program;
            int old=Style(h.Sites[1].Style);
            Put(Centre,Form.Original,Port,h.Power,old,Marks);
            for(int i=0;i<PierCount;i++)
            {
                var tag=new Tag(Part.Berth,i);
                var dock=Bodies[tag].Pose;
                int style=i<2?old:Style(h.Modules[i-1].Style);
                bool active=h.Power&&i<h.Berths;
                Put(tag,Form.Pier,dock,active,style);
                int signal=_signal[i];
                Put(tag,Form.Light,dock,active,style,signal);
                if(h.DockActive&&active&&signal!=2)
                {
                    float angle=.51f+.27f*Mathf.Sin(Cycle(8,h.Start)+i*2);
                    Put(tag,Form.Crane,dock*At(2.24f,-.58f,-1.13f)*Turn(angle),true,style);
                }
                else Put(tag,Form.Crane,dock*At(2.24f,-.58f,-1.13f)*Turn(-.47f),false,style);
            }
            for(int i=0;i<h.Modules.Count;i++)
            {
                var tag=new Tag(Part.Module,i);var m=h.Modules[i];
                int style=Style(m.Style);
                var rotor=Bodies[tag].Pose;
                bool online=m.Active&&h.Power;
                Put(tag,Form.Stator,Port*At(0,-7*i,0),h.Power,style,i);
                Put(tag,Form.Frame,rotor,online,style,i);
                if(m.Stage==HavenStage.Frame)continue;
                int n=Sectors(i);
                // The earliest wheel has paired gardens with open truss arcs.
                // Later wheels close the hull and add an outer service district.
                for(int j=0;j<n;j++)
                {
                    if(i==0&&j%8 is 3 or 4 or 5)continue;
                    var p=rotor*Turn(Mathf.Tau*j/n)*At(0,0,RingRadius(i));
                    int quarter=(j+Marks)%4;
                    bool live=online&&(m.Occupants>0||h.OnDuty>0);
                    bool house=j!=0&&((i==0&&j%2==1)||(style==2&&j%3==0));
                    bool inhabited=m.Occupants>0&&(quarter!=3||m.Occupants>=3);
                    Put(tag,house?Form.Greenhouse:Form.Sector,p,online&&(house?h.Sites[1].Farm:inhabited),style,quarter,j);
                    if(j>0&&j%(i==0?4:6)==(i==0?2:3))
                        Put(tag,Form.Signature,p,live,style,i,j);
                    else if(i==2&&j%2==1)Put(tag,Form.Street,p,live,style,(j+Marks)%5,j);
                }
                if(m.Stage==HavenStage.Sealed||m.Repairs>0)
                    Put(tag,Form.Scar,rotor*At(0,0,RingRadius(i)),h.Power,style,m.Stage==HavenStage.Sealed?1:0);
                var window=new Tag(Part.Window,i);
                Put(window,Form.Gallery,Bodies[window].Pose,online&&m.Occupants>0,style,i);
            }
        }
        private void Communities()
        {
            for(int i=2;i<4;i++)
            {
                var tag=new Tag(Part.Site,i);var s=Program.Sites[i];
                var body=Surfaces[i];var deck=Land(i);int style=Style(s.Style);
                if(!Chart)Put(tag,i==2?Form.Ground:Form.GroundIce,body,false,Soil(i).Code);
                if(!s.Active)continue;
                Put(tag,Form.Base,deck,s.Population>0,style);
                var soil=Soil(i);
                foreach(int end in Signs)for(int k=-1;k<=1;k++)
                {
                    float x=k*10.14f,z=end*7.62f;
                    var root=soil.Surface(x,z);var axes=soil.Plane(x,z);
                    Put(tag,Form.Foot,body*new Transform3D(axes,root));
                    Put(tag,Form.Leg,body*Between(root+axes.Y*.36f,new(x,Platform-.24f,z)));
                    Put(tag,Form.Leg,body*Between(root+axes.Y*.4f,new(x-k*1.31f,Platform-.24f,z-end*1.91f),.52f));
                }
                var store=new Tag(Part.Store,i);
                var rack=Bodies[store].Pose;
                for(int j=0;j<s.Stores;j++)
                {
                    var unit=rack*At(0,0,j*3.14f);
                    Put(store,Form.Shed,unit,s.Workers>0,style);
                    for(int n=0;n<4;n++)
                    {
                        int rank=n+4*j;
                        if(s.Food>rank)Put(store,Form.Food,unit*At(-1.74f+n*1.17f,.52f,-.45f));
                        if(s.Parts>rank)Put(store,Form.Case,unit*At(-1.74f+n*1.17f,.52f,.56f));
                    }
                }
                var zone=new Tag(Part.Landmark,i);
                var site=Bodies[zone].Pose;
                bool staffed=s.Workers>0;
                if(s.Mine)Put(zone,Form.Extractor,site,staffed,style);
                if(s.Farm)Put(zone,Form.Glasshouse,site*At(0,0,s.Mine?5.16f:0),staffed,style);
                if(s.Lab)
                {
                    var lab=site*At(0,0,s.Mine||s.Farm?5.16f:0);
                    Put(zone,Form.Lab,lab,staffed,style);
                    Put(zone,Form.Sensor,lab*At(0,2.4f,0)*Turn(staffed?Cycle(13,Program.Start):0),staffed,style);
                }
                if(!s.Mine&&!s.Farm&&!s.Lab)
                    Put(zone,s.Role==HavenRole.Transfer?Form.Terminal:Form.Shelter,site,staffed,style);
            }
        }
        private static readonly int[] Signs=[-1,1];
        private void Traffic()
        {
            foreach(var b in Bodies.Values)
            {
                var tag=b.Tag;
                if(tag.Id==Part.Person)
                {
                    var p=Program.People[tag.Index];
                    int style=Style(p.Generation+1);
                    if(p.Age(Time)<2)
                    {
                        Put(tag,Form.Cradle,b.Pose,true,style);
                        Put(tag,Form.Canopy,b.Pose);
                        continue;
                    }
                    Put(tag,Form.Suit,b.Pose,p.OnDuty,style,p.Id%4);
                    foreach(int side in Signs)
                    {
                        float swing=p.OnDuty?.49f+.34f*Mathf.Sin(Cycle(4,Program.Start)+p.Id+side):-.28f;
                        var arm=b.Pose*At(.054f*side,.129f,0)*new Transform3D(new Basis(Vector3.Right,-swing),default);
                        Put(tag,Form.Sleeve,arm,true,style);
                    }
                }
                if(tag.Id!=Part.Ship)continue;
                var f=Program.Flights[tag.Index];
                int paint=Style(f.Vessel.Serial);
                Put(tag,f.Type==HavenTrip.Freight?Form.Freighter:Form.Liner,b.Pose,true,paint);
                if(f.Food+f.Parts>0)
                    Put(tag,Form.Freight,b.Pose,true,paint,f.Food>0?1:0);
            }
        }
    }
}
