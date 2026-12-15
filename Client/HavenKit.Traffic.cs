using Cosmos.Core;
using Godot;
using System;

internal sealed partial class HavenKit
{
    internal sealed partial class Rig
    {
        private static float Ease(float x)=>Mathf.SmoothStep(0,1,x);
        // y=0 is the docking face. The passenger deck has a connected collar
        // on its underside, which stays coincident throughout check-in.
        internal Transform3D Dock(int site,int berth)
        {
            if(site==1)return Port*Socket(berth);
            if(site==0)
            {
                var n=(Port.Origin-Home).Normalized();
                var side=Mathf.Abs(n.X)>.9f?Vector3.Back:Vector3.Right;
                var z=side.Cross(n).Normalized();
                float unit=Port.Basis.X.Length();
                // Inbound berth zero is separate from the four launch stands. Each
                // tangent is seated on the spherical homeworld at the same radius.
                if(berth>0)
                {
                    var offset=n.Cross(z)*(berth%2==1?-10:10)+z*(berth<=2?-10:10);
                    n=(n*HomeRadius+offset*unit).Normalized();
                    z=side.Cross(n).Normalized();
                }
                return new(new Basis(n.Cross(z),n,z).Scaled(Vector3.One*unit),Home+n*HomeRadius);
            }
            var floor=Land(site);
            if(!Program.Sites[site].Active)
            {
                // The pioneer alights on a surveyed patch. The pad is only
                // erected by the signed delivery that activates this site.
                float h=Soil(site).Ground(0,4.04f);
                return Surfaces[site]*At(0,h,4.04f);
            }
            return floor*At(0,.21f,4.04f);
        }
        private Transform3D Flight(HavenFlight f)
        {
            int n=f.Ship-1;
            var start=Dock(f.From,f.From==1?n%Program.Berths:f.From==0?f.Ship:0)*At(0,FerryFoot,0);
            var end=Dock(f.To,Math.Max(0,f.Berth))*At(0,FerryFoot,0);
            if(f.Leg==HavenLeg.Loading)return start;
            if(f.Leg is HavenLeg.Locked or HavenLeg.Unload)return end;
            var lane=f.To==1?Port*Turn(.19f+n*Mathf.Pi/2)*At(0,36+n*2,15):
                Dock(f.To,0)*At((n-1.5f)*10,19+n*4,0);
            float t=(float)f.Progress(Time);
            if(f.Leg==HavenLeg.Queue)return lane;
            if(f.Leg==HavenLeg.Approach)
            {
                var above=end*At(0,6.4f,0);
                return t<.62f?lane.InterpolateWith(above,Ease(t/.62f)):above.InterpolateWith(end,Ease((t-.62f)/.38f));
            }
            // Above the local airlock the lane arcs over the pressure hulls.
            // The chart alone enlarges a ship in deep space, easing back to
            // the advertised physical footprint before an approach is possible.
            float u=Ease(t);
            var from=start.Origin;var to=lane.Origin;
            float length=from.DistanceTo(to);
            var lift=start.Basis.Y.Normalized();
            var down=lane.Basis.Y.Normalized();
            var cruise=start.InterpolateWith(lane,u);
            var p1=from+lift*(.48f*length);
            var p2=to+down*(.29f*length);
            if(f.From==0&&f.To==1)
            {
                // Do not climb through the underside of the rotating district.
                // First gain altitude off-axis, then join above the fixed piers.
                var radial=Port.Basis.X.Normalized()*(n%2==0?1:-1);
                var normal=(Port.Origin-Home).Normalized();
                float unit=Port.Basis.X.Length();
                var outer=Port.Origin+radial*unit*(42+n*3)+normal*unit*(17+n*2);
                if(u<.67f)
                    cruise.Origin=from.BezierInterpolate(from+normal*length*.22f+radial*unit*52,
                        outer-normal*unit*15,outer,u/.67f);
                else cruise.Origin=outer.BezierInterpolate(outer+normal*unit*12,to+down*unit*5,to,(u-.67f)/.33f);
            }
            else
            {
                var rise=Vector3.Up*(.26f*length);
                // Direct surface-to-colony departures peel away from the
                // station approach. This lane skirts the entire future wheel.
                if(f.From==1)
                {
                    // Depart radially to free the vertical inbound approach.
                    p1+=start.Basis.Z.Normalized()*(length*.68f);
                }
                if(f.From==0&&f.To>=2)p1+=Port.Basis.X*(f.To==2?-117:104);
                if(f.To==0&&f.From>=2)p2+=Port.Basis.X*(f.From==2?-117:104);
                cruise.Origin=from.BezierInterpolate(p1+rise,p2+rise,to,u);
            }
            if(Chart)
            {
                float k=Ease(Mathf.Min(t,1-t)/.28f);
                cruise=Scale(cruise,Mathf.Lerp(1,.112f/cruise.Basis.X.Length(),k));
            }
            return cruise;
        }
    }
}




