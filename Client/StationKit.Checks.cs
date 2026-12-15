using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class StationKit
{
    // Deliberately separate from Pose. The functional test and model board
    // can validate the active LOD without adding an audit to every game frame.
    internal string Check()
    {
        int triangles=0;
        float error=0;
        var hulls=new HashSet<int>();
        var channels=new Dictionary<int,Aabb>();
        for(int i=0;i<_count;i++)
        {
            var p=_pieces[i];
            var mesh=p.Mesh!;
            var box=mesh.GetAabb();
            if(!p.Pose.IsFinite() || p.Pose.Basis.Determinant()<=0 || !p.Node.Visible ||
                box.Size.X<=0 || box.Size.Y<=0 || box.Size.Z<=0 ||
                p.Node.CastShadow!=GeometryInstance3D.ShadowCastingSetting.On)
                throw new InvalidOperationException($"invalid station mesh {p.Id} {p.Form} {box}");
            int corners=mesh.SurfaceGetArrayIndexLen(0);
            if(corners<3 || corners%3!=0) throw new InvalidOperationException($"empty mesh {p.Form}");
            triangles+=corners/3;
            if(p.Form is Form.Hull or Form.Keel)
            {
                if(!hulls.Add(p.Variant)) throw new InvalidOperationException($"duplicated station cargo {p.Variant}");
                if(!_sections.ContainsKey(p.Id)) continue;
                var slot=Seats[p.Id];
                error=Mathf.Max(error,p.Pose.Origin.DistanceTo(slot.Origin));
                error=Mathf.Max(error,p.Pose.Basis.Y.DistanceTo(slot.Basis.Y));
                if(p.Id!=0) channels.Add(p.Id,p.Pose*box);
            }
            if(p.Form==Form.Hatch && p.Id!=0)
                error=Mathf.Max(error,(p.Pose*new Vector3(0,box.End.Y,0)).DistanceTo(Seats[p.Id].Origin));
        }
        foreach(var pair in _locked)
        {
            var ship=_traffic[pair.Value];
            error=Mathf.Max(error,ship.Origin.DistanceTo(Docks[pair.Key]));
            error=Mathf.Max(error,ship.Basis.Z.DistanceTo(pair.Key==0?Vector3.Back:Vector3.Forward));
        }
        if(error>.0005f || _gripError>.0005f)
            throw new InvalidOperationException($"station joint drift {error}, {_gripError}");

        // Probe the measured pressure bodies in three build orders. Their
        // channels exclude the intentional latches around each contact plane.
        int comparisons=0;
        foreach(var order in Orders)
        {
            for(int i=0;i<order.Length;i++)
            {
                if(!channels.TryGetValue(order[i],out var a)) continue;
                for(int j=0;j<i;j++)
                {
                    if(!channels.TryGetValue(order[j],out var b)) continue;
                    comparisons++;
                    if(a.Grow(-.005f).Intersects(b.Grow(-.005f)))
                        throw new InvalidOperationException($"station channel conflict {order[i]}/{order[j]} {a} {b}");
                }
            }
        }
        return FormattableString.Invariant($"style={Style} marks={_marks} lod={_lod} pieces={_count} triangles={triangles} sections={_sections.Count} traffic={_traffic.Count} locked={_locked.Count} arm={_usingArm} grip={_gripError:F6} seat={error:F6} orders=3 channelPairs={comparisons}");
    }
    private static readonly int[][] Orders=[[1,2,3,4,5,6],[5,6,1,3,4,2],[4,2,6,1,5,3]];
}
