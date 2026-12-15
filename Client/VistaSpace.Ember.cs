using Cosmos.Core;
using Godot;

public partial class VistaSpace
{
    private EmberKit.Chart? _emberChart;
    private void PositionEmber(World world)
    {
        if(!_inSystem||_registry==null||world.Ember==null)return;
        _emberChart??=new EmberKit.Chart(_registry);
        _emberChart.Sync(world,new Transform3D(Basis.Identity.Scaled(Vector3.One*Sizes[0]),_positions[0]));
    }

    internal int PickEmber(Vector2 pixel)
    {
        if(!_inSystem||_emberChart==null||_registry is not {Visible:true})return -1;
        var ray=Ray(pixel);
        var direction=_cameraFrame*ray;
        float best=IceBlock(ray);
        int id=_emberChart.Pick(_cameraOrigin,direction,ref best);
        if(id<0)return -1;
        if(_haven!=null&&_haven.Root.IsVisibleInTree()&&_haven.Pick(_cameraOrigin,direction,out _)<best)return -1;
        if(_forge!=null&&_forge.Root.IsVisibleInTree()&&_forge.Pick(_cameraOrigin,direction,out _)<best)return -1;
        return id;
    }

    internal Vector2 EmberChartProbe()=>_emberChart==null?new(-1,-1):_emberChart.Probe(_observer)*Size/(Vector2)_scene.Size;
}
