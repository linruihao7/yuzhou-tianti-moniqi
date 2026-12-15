using Cosmos.Core;
using System;
using System.Linq;

public partial class Main
{
    // This draft belongs to the two "从部落开始" entry points only. The current
    // world, save slots and all other stories keep their original seed.
    private const int DefaultTribeSeed = 20261212;
    private int TribeSeed { get; set; } = DefaultTribeSeed;
    private string TribeStyle { get; set; } = CityArchitecture.OpeningStyle(DefaultTribeSeed);

    private bool SelectTribeSeed(int seed,bool changeStyle=false)
    {
        if (seed <= 0) return false;
        var probe = new World(seed, PrimordialOpening.Rules);
        // Step stops on the first settlement, just as Leap(2) does on starting.
        probe.Step(30 * World.MillionYears);
        if (probe.Geological || probe.Settlements.FirstOrDefault(s => s.Population > 0)
            is not { PlanetId: 2, RegionId: 0 } || !probe.Climate(2,0).Habitable) return false;
        var settlement=probe.Settlements.First(s=>s.Population>0);
        string style=CityArchitecture.Tradition(0,new CityArchitecture(probe,settlement).Theme);
        if(changeStyle && TribeStyle==style) return false;
        TribeStyle=style;
        TribeSeed = seed;
        return true;
    }

    private void RollTribeSeed()
    {
        // Never advance one of the simulation's replayable random streams.
        for (int attempt = 0; attempt < 16; attempt++)
        {
            int seed = Random.Shared.Next(1,100_000_000);
            if (seed != TribeSeed && seed != DefaultTribeSeed && seed != _world.Seed &&
                SelectTribeSeed(seed,true)) return;
        }
        // Known founders keep the button bounded even with an unlucky draw.
        foreach (int seed in new[] {20261211,20261213,20261214,987654,42,88888888})
            if (seed!=TribeSeed && seed!=_world.Seed && SelectTribeSeed(seed,true)) return;
    }
}
