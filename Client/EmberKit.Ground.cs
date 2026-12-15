using Cosmos.Core;
using Godot;
using System;

internal sealed partial class EmberKit
{
    private void Quarry(Body b)
    {
        var body=_mine;var deck=b.Pose;
        Put(b,Form.Rock,body,_rock.Code,false,0);
        var rig=deck*At(-7.21f,2.23f,0);
        Put(b,Form.Quarry,rig,Style);
        foreach(int x in Signs)
        foreach(int z in Signs)
        {
            float east=-7.21f+x*2.84f,north=z*3.16f;
            var point=_rock.Surface(east,north);var axes=_rock.Plane(east,north);
            Put(b,Form.Foot,body*new Transform3D(axes,point));
            var start=point+axes.Y*.41f;var end=new Vector3(-7.21f+x*2.32f,_rock.Radius+2.23f,z*2.74f);
            Put(b,Form.Leg,body*Rod(start,end));
            Put(b,Form.Brace,body*Rod(start,end+Vector3.Left*(x*1.42f)));
        }
        bool active=b.Powered&&P.Shipping&&P.Dock.Online&&P.Decision!=4&&P.Home>0&&P.Stock<68;
        float swing=active?Mathf.Sin(Cycle(9)):.0f;
        var shoulder=new Vector3(-5.67f,_rock.Radius+3.45f,.72f);
        var elbow=new Vector3(-3.11f,_rock.Radius+6.12f+swing*.46f,.88f);
        var cut=_rock.Surface(1.27f+swing*1.62f,1.24f);
        var joint=cut+Vector3.Up*1.08f;
        Put(b,Form.Boom,body*Rod(shoulder,elbow));
        Put(b,Form.Boom,body*Rod(elbow,joint));
        Put(b,Form.Brace,body*Rod(elbow+new Vector3(0,.17f,.43f),joint+new Vector3(0,.14f,.32f)));
        Put(b,Form.Joint,body*new Transform3D(Basis.Identity,elbow));
        Put(b,Form.Joint,body*new Transform3D(Basis.Identity,joint));
        Put(b,Form.Drum,body*new Transform3D(new Basis(Vector3.Up,swing*12),cut),0,active);
        if(P.Extinct>0)Put(b,Form.Torn,rig*At(-1.8f,2.27f,1.68f)*Pitch(-.34f),0,false);
    }
    private void Settlement(Body b)
    {
        bool colony=b.Tag.Id==Part.Colony;
        int style=colony?(Style+2)%6:Style;
        bool abandoned=!b.Powered;
        var at=b.Pose;
        if(!Turntable)Put(b,Form.Promontory,at,colony?1:0,false,0);
        Put(b,Form.Base,at,style);
        // The colonists occupy the deck of their own landing site. Each
        // lower end follows the actual spherical surface below its corner.
        foreach(int end in Signs)
        for(int i=-1;i<=1;i++)
        {
            float x=i*10.24f,z=end*7.47f;
            float r=PlanetRadius/at.Basis.X.Length();
            var point=new Vector3(x,Mathf.Sqrt(r*r-x*x-z*z)-r-.067f/at.Basis.X.Length(),z);
            var seat=new Vector3(x,-.24f,z);
            Put(b,Form.Foot,at*new Transform3D(Basis.Identity,point));
            Put(b,Form.Leg,at*Rod(point+Vector3.Up*.22f,seat),0,false);
            Put(b,Form.Brace,at*Rod(point+Vector3.Up*.19f,seat+new Vector3(-i*1.33f,0,-end*1.3f)));
        }
        Put(b,Form.Shelter,at*At(-6.64f,0,2.47f),style);
        Put(b,Form.Glasshouse,at*At(6.81f,0,2.63f),style);
        Put(b,Form.Store,at*At(6.83f,0,-3.96f),style);
        Put(b,Form.Hall,at*At(-6.76f,0,-3.46f),style);
        var summit=at*At(-6.76f,2.35f,-3.46f);
        if(abandoned)Put(b,Form.Torn,summit*Pitch(-.51f));
        else Put(b,Form.Sensor,summit*Turn(Cycle(17)),style);
        int supplies=colony?P.ColonyStock:P.Stock;
        for(int j=0;j<Math.Min(4,supplies);j++)Put(b,Form.Pod,at*At(5.07f+j*1.17f,.52f,-3.43f));
        int dwellings=colony?Math.Min(3,1+P.Colony/8):3;
        for(int i=0;i<dwellings;i++)
        {
            var block=at*At(-6.58f,3.02f+1.29f*i,2.47f);
            bool dark=abandoned&&i==dwellings-1;
            if(dark)block*=Roll(-.21f)*Pitch(.32f);
            Put(b,Form.Cabin,Scale(block,.68f),i,dark?false:b.Powered);
        }
        if(colony)
        {
            Put(b,Form.Monument,at*At(0,0,-3.69f),style);
            if(P.Reconnected>0)Put(b,Form.Beacon,Scale(at*At(0,6.3f+.33f*style,-3.69f),1.7f),0,P.Signal);
        }
        else
        {
            Put(b,Form.Terminal,at*At(0,0,-3.65f),style);
            if(abandoned)Put(b,Form.Torn,at*At(0,2.36f,-3.65f)*Pitch(-.4f));
            else Put(b,Form.Stack,at*At(0,2.36f,-3.65f));
        }
        if(b.Level==0)return;
        int resident=0;
        foreach(var person in P.People)
        {
            if(!person.Alive||person.Location!=(colony?EmberPlace.Colony:EmberPlace.Home))continue;
            var position=at*At(-1.94f+resident*.88f,.108f,.48f);
            var suit=Scale(position,Math.Clamp(.76f+person.Age(_now)*.076f,.76f,2.13f));
            Put(b,Form.Person,suit,person.Generation%6,true);
            foreach(int side in Signs)
                Put(b,Form.Sleeve,suit*At(.054f*side,.129f,0)*Pitch(-.27f),style,true);
            if(++resident==5)break;
        }
    }
}
