using Cosmos.Core;
using Godot;
using System;

internal sealed partial class ForgeKit
{
    internal sealed partial class Rig
    {
        private Transform3D Pose(Part part)=>Bodies[(int)part].Pose;
        private void Industry()
        {
            var f=Program;
            if(f.Installed<2)return;
            bool power=f.Powered;
            float days=((Time-f.Start)%(World.DaySeconds*30))/(float)World.DaySeconds;
            var hub=new Tag(f.Busy?Part.Port:Part.Depot);
            Put(hub,f.Busy?Form.Hub:Form.Depot,Port,power,_style);
            if(f.Busy)
            {
                float turn=power?days*Mathf.Tau/3:0;
                Put(hub,Form.Rotor,Port*new Transform3D(new Basis(Vector3.Up,turn),Vector3.Up*9.27f),power);
            }
            for(int i=0;i<f.Berths;i++)
            {
                var tag=new Tag(Part.Berth,i);
                Put(tag,Form.Dock,Bodies[tag.Slot].Pose,power&&f.Warehouse,_style);
            }
            for(int i=0;i<f.Modules.Count;i++)
            {
                var tag=new Tag(Part.Module,i);
                var m=f.Modules[i];
                var p=Bodies[tag.Slot].Pose;
                Put(tag,Form.Bay,p,m.Active,m.Berth%3);
                if(m.Received>0&&m.Batch>0&&f.Trace(m.Batch)?.Stored>0)
                    Put(tag,Form.Crate,p*At(0,i/8<8?1.63f:-1.63f,0),false,m.Berth%3);
            }
            if(f.Installed<3)return;
            var refinery=new Tag(Part.Refinery);
            var solar=new Tag(Part.Solar);var fuel=new Tag(Part.Fuel);
            var forge=Pose(Part.Refinery);
            Put(refinery,Form.Furnace,forge,power,_style);
            Put(refinery,Form.HotRing,forge,power&&f.Work>0);
            if(f.Metal+f.Parts>0)Put(refinery,Form.Crate,forge*At(0,5.12f,0),false,2);
            var collector=Pose(Part.Solar);
            Put(solar,Form.Farm,collector,power,_style);
            var local=collector.Basis.Orthonormalized().Transposed()*Light;
            float turnLeaf=Mathf.Atan2(-local.X,local.Y);
            for(int s=-1;s<=1;s+=2)
                for(int axis=-1;axis<=1;axis+=2)
                {
                    var twist=new Basis(Vector3.Back,turnLeaf)*(s==1?Basis.Identity:Reverse);
                    Put(solar,Form.Blade,collector*new Transform3D(twist,new(7.72f*axis,0,s*1.41f)),false,_style);
                }
            var pump=Pose(Part.Fuel);
            Put(fuel,Form.Pump,pump,power&&f.Tank>0,_style);
            var joint=new Vector3(-1.84f,1.26f,5.56f);
            var tip=joint+new Vector3(-1.6f,-.42f,power&&f.Tank>0?2.81f:.42f);
            Put(fuel,Form.Arm,pump*Rod(new(0,0,4.12f),joint));
            Put(fuel,Form.Pipe,pump*Rod(joint,tip));
            Put(fuel,Form.Tip,pump*new Transform3D(Basis.Identity,tip));
            if(f.Installed<4)return;
            var yard=new Tag(Part.Yard);var slip=Pose(Part.Yard);
            Put(yard,Form.Slip,slip,power,_style);
            bool working=power&&f.Build is >0 and <5&&(f.Build!=2||f.Engine);
            float rail=f.Build switch{1=>0,2=>4.1f,3=>-4.42f,4=>-1.63f,_=>-10.21f};
            if(working)rail+=Mathf.Sin(days*Mathf.Tau)*.73f;
            var gate=slip*At(rail,0,0);
            Put(yard,Form.Gantry,gate,working,_style);
            if(f.Build==0)return;
            var hull=new Tag(Part.Hull);var pHull=Pose(Part.Hull);
            Put(hull,Form.Keel,pHull,false,_style);
            if(f.Build>=2)Put(hull,Form.Bridge,pHull,f.Build>=5,_style);
            if(f.Build>=3)Put(hull,Form.Drives,pHull,f.Build>=5,_style);
            if(f.Build>=4)Put(hull,Form.Payload,pHull,f.Build>=5,_style);
            if(working)
            {
                float y=f.Build switch{1=>.98f,2=>1.59f,3=>1.56f,_=>1.52f};
                Put(yard,Form.Pipe,gate*Rod(new(0,3.07f,0),new(0,y+.31f,0)));
                Put(yard,Form.Tip,gate*At(0,y+.31f,0),true);
            }
        }
        private void Traffic()
        {
            var f=Program;
            for(int i=0;i<f.Ships.Count;i++)
            {
                var s=f.Ships[i];
                var tag=new Tag(f.Busy?Part.Ship:Part.Ferry,i);
                var pose=Bodies[tag.Slot].Pose;
                int variant=(_style+s.Id-1)%3;
                Put(tag,Form.Carrier,pose,s.Leg!=ForgeLeg.Service,variant);
                if(s.Cargo<=0)continue;
                float t=(float)s.Progress(Time);
                bool unloading=s.Leg==ForgeLeg.Unload;
                float receive=unloading?Ease(t):0;
                float loading=s.Leg==ForgeLeg.Loading?1-Ease(t):0;
                // A single sling moves the one load from the ventral rack
                // down into the open cradle, then inward below the airlock.
                var hold=new Vector3(0,-.63f,0);
                if(unloading)hold+=new Vector3(6.66f*Ease((receive-.36f)/.64f),-2.84f*Ease(receive/.36f),0);
                else hold.Y-=loading*1.54f;
                Put(tag,Form.Load,pose*new Transform3D(Basis.Identity,hold),false,variant);
                if(s.Leg is ForgeLeg.Lock or ForgeLeg.Unload)
                {
                    var berth=new Tag(Part.Berth,s.Berth);
                    var shoulder=new Vector3(8.24f,-1.41f,0);
                    var elbow=new Vector3(7.36f,-4.96f,0);
                    var grip=hold+new Vector3(0,-1.01f,0);
                    if(s.Leg==ForgeLeg.Lock)grip=elbow.Lerp(grip,.072f+.928f*Ease(t));
                    Put(berth,Form.Arm,pose*Rod(shoulder,elbow));
                    Put(berth,Form.Arm,pose*Rod(elbow,grip));
                    Put(berth,Form.Rotary,pose*new Transform3D(Basis.Identity,elbow));
                    Put(berth,Form.Tip,pose*new Transform3D(new Basis(Vector3.Right,Mathf.Pi),grip));
                }
            }
        }
    }
}
