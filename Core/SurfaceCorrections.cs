namespace Cosmos.Core;

public sealed partial class World
{
    // A lecture can only fill spare capacity in a year that already meets
    // the local project's gates. Do not award trust for unbookable points.
    private int LessonAllowance(DevelopmentState tech,Account[] towns)
    {
        if(towns.Any(a=>a.Choice.Kind=="Pioneer" && a.Outgoing>0))return 0;
        if(tech.ProjectId is StorageProject or IrrigationProject && tech.Progress==0 &&
            (tech.SurplusYears<2 || towns.Sum(a=>a.Harvest-a.Demand)<=0))return 0;
        var project=DescribeDevelopment(tech,towns.Sum(a=>a.Population),false);
        project=ResearchStaff(project,towns.Select(a=>a.Plan!));
        int own=AssessPractice(project,towns.Select(a=>(a.ToRow(0),a.Plan))).Points;
        return own==0?0:Math.Max(0,Math.Min(10,project.Required-project.Progress)-own);
    }

    // Use the same half-open settlement year as CloseEcology. A late
    // planting can still be visible when the next year's quota reopens.
    private bool AddedToLandscape(int patch,Influence kind,long end)=>_landEdits.Any(e=>
        e.Kind==kind && e.Patch==patch && e.Start>=end-YearSeconds && e.Start<end);

    public bool LandscapeLimitReached(int planet,int region,Influence k,int span)
    {
        if(!HasCorrections || !HasPaths || Geological || k is not (Influence.Woods or Influence.Vein) ||
           (uint)(planet-1)>=3 || (uint)region>=12 || span is <1 or >3)return false;
        long end=SocialEpoch+Year*YearSeconds;
        return AffectedRegions(planet,region,span).Any(i=>AddedToLandscape(Patch(planet,i),k,end));
    }
}
