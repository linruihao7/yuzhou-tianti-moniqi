using Cosmos.Core;
using Godot;
using System.Collections.Generic;

public partial class VistaSpace
{
    private sealed class ChartAssembly
    {
        public readonly Node3D Root=new();
        public readonly List<MeshInstance3D> Parts=[];
        public LakePart Kind;
        public int Index;
    }
    private readonly List<ChartAssembly> _lakeFleet=[];
    private readonly Dictionary<(LakeKit.Form,int),ArrayMesh> _lakeShapes=[];
    private readonly Dictionary<(bool,bool),ShaderMaterial> _lakeFinish=[];
    private void ClearLake()
    {
        foreach(var b in _lakeFleet)b.Root.Visible=false;
    }
    private void PositionLake(World w)
    {
        if(!_inSystem||w.Lake is not {} p||_registry==null)return;
        var basis=_localFrames[3].Orthonormalized();
        var sun=basis.Transposed()*SurveyLight;
        var planet=new Transform3D(basis.Scaled(Vector3.One*(Sizes[3]/LakeKit.Radius)),_positions[3]);
        int i=0;
        foreach(var item in p.Assets)
        {
            if(i==_lakeFleet.Count)
            {
                var pool=new ChartAssembly();
                _registry.AddChild(pool.Root);_lakeFleet.Add(pool);
            }
            var b=_lakeFleet[i++];
            b.Root.Transform=planet;b.Root.Visible=true;
            b.Kind=item.Kind;b.Index=item.Index;
            int slot=0;
            foreach(var (form,pose,variant) in LakeKit.Distant(p,item,w.Seconds,sun))
            {
                if(slot==b.Parts.Count)
                {
                    var part=new MeshInstance3D{CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
                    b.Root.AddChild(part);b.Parts.Add(part);
                }
                var node=b.Parts[slot++];
                if(!_lakeShapes.TryGetValue((form,variant),out var mesh))
                    _lakeShapes.Add((form,variant),mesh=OrbitalModels.LakeMesh(form,0,variant));
                bool shadow=pose.Origin.Dot(sun)<0 && pose.Origin.Cross(sun).LengthSquared()<LakeKit.Radius*LakeKit.Radius;
                if(!_lakeFinish.TryGetValue((item.Powered,shadow),out var mat))
                {
                    _lakeFinish.Add((item.Powered,shadow),mat=LakeKit.ChartMaterial(item.Powered,shadow));
                    mat.SetShaderParameter("sun",SurveyLight);
                }
                if(node.Mesh!=mesh)node.Mesh=mesh;
                if(node.MaterialOverride!=mat)node.MaterialOverride=mat;
                node.Transform=pose;node.Visible=true;
            }
            for(;slot<b.Parts.Count;slot++)b.Parts[slot].Visible=false;
        }
    }
    internal Vector2 LakeChartProbe()
    {
        // Probe real mesh surfaces in the shared camera. This is only invoked
        // by the automated chart check, never during ordinary frames.
        foreach(var b in _lakeFleet)
        {
            if(!b.Root.IsVisibleInTree())continue;
            foreach(var m in b.Parts)
            {
                if(!m.Visible)continue;
                var point=_cameraFrame.Transposed()*(m.GlobalTransform*m.Mesh.GetAabb().GetCenter()-_cameraOrigin);
                if(point.Z>=0)continue;
                var pixel=ToScreen(point);
                if(pixel.X<2||pixel.Y<2||pixel.X>=Size.X-2||pixel.Y>=Size.Y-2)continue;
                for(int j=0;j<9;j++)
                {
                    var probe=pixel+new Vector2(j%3-1,j/3-1)*.3f;
                    if(PickLake(probe)==(b.Kind,b.Index))return probe;
                }
            }
        }
        return new(-1,-1);
    }
    internal (LakePart Kind,int Index)? PickLake(Vector2 pixel)
    {
        if(!_inSystem||_lakeFleet.Count==0)return null;
        var ray=Ray(pixel);var direction=_cameraFrame*ray;
        float best=IceBlock(ray);
        (LakePart,int)? selected=null;
        foreach(var b in _lakeFleet)
        {
            float d=OrbitalModels.Hit(b.Root,_cameraOrigin,direction);
            if(d>=best)continue;
            selected=(b.Kind,b.Index);best=d;
        }
        if(!selected.HasValue)return null;
        if(_haven!=null&&_haven.Root.IsVisibleInTree()&&_haven.Pick(_cameraOrigin,direction,out _)<best)return null;
        if(_forge!=null&&_forge.Root.IsVisibleInTree()&&_forge.Pick(_cameraOrigin,direction,out _)<best)return null;
        return selected;
    }
}
