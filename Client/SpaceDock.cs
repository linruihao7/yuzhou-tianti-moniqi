using Godot;
using S = StationKit.Form;
using F = ForgeKit.Form;

// Asset keys are also the Blender library names in Art/Space/drydock.py.
// Resolve only on a kit cache miss. Repeated cargo bays share one indexed
// surface per design, regardless of occupancy, material state or berth ID.
internal static class SpaceDock
{
    internal static ArrayMesh? Station(S form,int style,int slot,int marks,int lod)
    {
        string? key=form switch
        {
            S.Keel => $"DKeel_{(style==4 && (marks&1)!=0 ? 6 : style)}",
            S.Hatch => "DHatch",
            S.Hull when slot is >=1 and <=6 => $"DHull_{slot}",
            S.Rails => slot switch {0=>"DRails_0",4=>"DRails_4",_=>"DRails_1"},
            S.Wing => $"DWing_{4*style+(marks&3)}",
            S.Instrument => slot==3 ? "DScope" : "DDish",
            S.Bearing => slot==1 ? "DBearing_1" : "DBearing_0",
            S.Rotor => $"DWheel_{slot}",
            S.Yard => "DYard",
            _ => null
        };
        return key is null ? null : SpaceArt.Get(key,lod);
    }

    internal static ArrayMesh? Industry(F form,int lod,int style)
    {
        string? key=form switch
        {
            F.Quarry or F.Furnace or F.Pump or F.Slip or F.Blade or F.Bay or F.Crate
                => $"D{form}_{style%3}",
            F.Pad or F.Tower or F.Terminal or F.Climber or F.Depot or F.HotRing or
            F.Farm or F.Gantry or F.Hub or F.Dock or F.Rotor => $"D{form}",
            _ => null
        };
        return key is null ? null : SpaceArt.Get(key,lod);
    }
}
