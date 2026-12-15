using Godot;
using H = HavenKit.Form;
using F = ForgeKit.Form;
using I = IceKit.Form;

// The rig owns assembly transforms and removable loads. These keys identify
// only the rigid frames built in Art/Space/flotilla.py, shared across worlds.
internal static class SpaceFleet
{
    internal static ArrayMesh? Civil(H id,int lod,int style,int variant) =>
        id is H.Liner or H.Freighter ? SpaceArt.Get($"F{id}_{style}",lod) : null;

    internal static ArrayMesh Shuttle(int lod,int style,int variant) =>
        SpaceArt.Get($"FShuttle_{style}",lod);

    internal static ArrayMesh? Foundry(F form,int lod,int style) =>
        form is F.Carrier or F.Keel or F.Bridge or F.Drives
            ? SpaceArt.Get($"F{form}_{style%3}",lod) : null;

    internal static ArrayMesh? Ice(I form,int lod,int style) => form switch
    {
        I.Bus or I.Descent => SpaceArt.Get($"F{form}_{style}",lod),
        I.Probe => SpaceArt.Get("FScanner_0",lod),
        I.Ascent => SpaceArt.Get("FAscent_0",lod),
        _ => null
    };
}
