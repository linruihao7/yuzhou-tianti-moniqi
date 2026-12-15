using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Main
{
    private void CheckMapLabels(bool fields)
    {
        int count=fields?9:2;
        for(int n=0;n<count;n++)
        {
            string key=(fields?"field":"region")+n;
            // The list on the right uses the same action. Require the actual
            // in-map chip and test its coordinates against the final HUD.
            var matches=_zones.Where(z=>z.Id==key && (!fields || z.Rect.End.X<=Size.X-366)).ToArray();
            Check(matches.Length==1,"map label "+key);
            var rect=matches[0].Rect;
            Check(rect.Position.Y>=76 && rect.End.Y<=Size.Y-82 && rect.Size.X>38,"complete label "+key);
            Check(VistaHit(rect.GetCenter())==key,"unobstructed map button "+key);
            Check(!_labelMasks.Any(mask=>mask!=rect && mask.Intersects(rect.Grow(5))),"clear label "+key);
        }
        GD.Print($"MAP_LABELS_OK width={Size.X} fields={fields} count={count} large={_largeType}");
    }

    private async Task CheckSurfaceGuides(string folder)
    {
        CheckMapLabels(true);
        await CheckLargeLabels(folder,true);
        Check(_land.ShoalCount==4,"four shoals found safe routes");
        int fish=0,points=0;
        var terrain=_land.Terrain!;
        void Wet(Vector2 from,Vector2 to,float radius)
        {
            var normal=(to-from).Normalized().Orthogonal();
            for(int step=0;step<=8;step++)
            for(int side=-1;side<=1;side++)
            {
                var point=from.Lerp(to,step/8f)+normal*(side*radius);
                Check(terrain.At(point) is VistaLand.Survey.Solid or VistaLand.Survey.Freshwater,"fish in water");
                points++;
            }
        }
        for(int s=0;s<_land.ShoalCount;s++)
        for(int i=0;i<VistaLand.ShoalSize;i++)
        {
            var prior=_land.FishAt(s,i,0);
            for(int step=0;step<700;step++)
            {
                var here=_land.FishAt(s,i,step*.1f);
                Check(here.Head.DistanceSquaredTo(prior.Head)<6.25f,"continuous shoal path");
                Wet(here.Head,here.Tail,1.35f);
                Wet(here.Tail,here.Fin,.75f);
                prior=here;
                fish++;
            }
        }
        GD.Print($"SHORE_OK shoals={_land.ShoalCount} poses={fish} water_samples={points} ashore=0");
    }

    private Task CheckTwinGuides(string folder)=>CheckLargeLabels(folder,false);

    private async Task CheckLargeLabels(string folder,bool fields)
    {
        var before=(_largeType,_hideHud,_look,_scaleLand);
        try
        {
            _largeType=true;
            _hideHud=false;
            if(!fields){_look=HomeView;_scaleLand=.97f;}
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await Capture(Path.Combine(folder,fields?"设施大字.png":"双城大字.png"));
            CheckMapLabels(fields);
        }
        finally
        {
            (_largeType,_hideHud,_look,_scaleLand)=before;
            RefreshScene();
        }
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
    }
}
