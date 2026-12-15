using Godot;
using System.IO;
using System.Threading.Tasks;

public partial class Main
{
    private static bool FinishProofPath(string path) => Path.GetFileNameWithoutExtension(path) is
        "09-集光板" or "08-背架" or "07-受光面" or "10-旋转城" or "11-环带" or
        "15-住区" or "16-栈桥" or "17-舱壁" or "04-航行" or "11-锁定" or "14-装配" or
        "24-舾装" or "04-探路船" or "09-探测器";

    private async Task CaptureFinishPair(string path)
    {
        // Same camera, pose, light and clock. Only the shared finish changes.
        string digest=_world.Digest();
        bool playing=_helio?.IsProcessing()??false;
        _helio?.SetProcess(false);
        async Task Record(bool plain,string file)
        {
            SpaceFinish.ReferenceFrame(plain);
            for(int n=0;n<3;n++)
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var frame=GetViewport().GetTexture().GetImage();
            Check(frame.SavePng(file)==Error.Ok,"surface pair write");
        }
        try
        {
            await Record(true,Path.ChangeExtension(path,"plain.png"));
            await Record(false,path);
            Check(digest==_world.Digest(),"material changed simulation");
            GD.Print($"FINISH_PAIR {Path.GetFileName(path)} world={digest}");
        }
        finally
        {
            SpaceFinish.ReferenceFrame(false);
            _helio?.SetProcess(playing);
        }
    }
}

internal sealed partial class HavenKit
{
    internal void InspectSurface(int ring,int sector)
    {
        var pose=_rig.Bodies[new(Part.Module,ring)].Pose*Turn(sector*Mathf.Tau/Sectors(ring))*At(0,0,RingRadius(ring));
        var target=pose*new Vector3(0,.25f,ring==1?.73f:3.2f);
        var v=pose.Basis*(ring switch{0=>new Vector3(-5.6f,7.8f,10.5f),1=>new Vector3(2.7f,3.1f,7.2f),_=>new Vector3(6,6,7.4f)});
        Camera.Fov=ring==1?28:32;
        Camera.Transform=new(Basis.LookingAt(-v.Normalized(),Vector3.Up),target+v);
        Camera.Near=.062f;
        _sky.Position=target+v;
        _sun.DirectionalShadowMaxDistance=129;
        Illuminate(_rig.Sun);
    }
}
