namespace Cosmos.Core;

/// <summary>Urban milestones are a read model over the research and orbital ledgers.
/// The three economic tiers remain part of the format-4 replay contract.</summary>
public static class CityAges
{
    public const int Classical = 12, Medieval = 26;
    public static readonly IReadOnlyList<string> Names = Array.AsReadOnly(new[]
        { "原始部落", "农耕村落", "古典城邦", "中世纪城镇", "工业城市", "现代都市", "未来都市", "星际文明" });
    public static readonly IReadOnlyList<string> Gates = Array.AsReadOnly(new[]
        { "首次定居", "仓储或灌溉", "工坊 12 点", "工坊 26 点", "建成工坊", "掌握通信", "轨道工程", "中继站入轨" });

    private static readonly string[] PathTitles=["原始部落","农耕村落","古典城邦","中世纪城镇","工业城市","现代都市","航天准备","近地轨道"];
    private static readonly string[] PathGoals=["定居","水利与储粮","市集交换","师徒传承","机械动力","通信普及","轨道工程","首次入轨"];
    public static string Title(World w,int age)=>w.HasPaths?PathTitles[age]:Names[age];
    public static string Goal(World w,int age)=>w.HasOrbital && age==7?"中继站入轨":w.HasPaths?PathGoals[age]:Gates[age];

    public static int At(World world, int civ)
    {
        var d = world.Development(civ);
        if (!world.Civilizations[civ].Alive) return -1;
        if (d.OrbitalEngineering)
        {
            var station = world.Station(world.HomePlanet(civ));
            var name = world.Civilizations[civ].Name;
            // Maintenance outages do not demolish a skyline. A later occupant of the
            // same simulation slot does not inherit its predecessor's spaceport.
            bool launched = station.LaunchYear > 0 && (station.OwnerId == civ && station.OwnerName == name ||
                station.PartnerId == civ && station.PartnerName == name);
            return launched ? 7 : 6;
        }
        if (d.Communication) return 5;
        if (d.Workshop) return 4;
        if (!d.Irrigation && !d.Storage) return 0;
        if(world.HasPaths)return d.ProjectId switch{6=>1,7=>2,_=>3};
        return d.Progress >= Medieval ? 3 : d.Progress >= Classical ? 2 : 1;
    }

    public static string Name(World world, int civ)
    {
        int age = At(world,civ);
        return age < 0 ? world.Development(civ).Stage : Title(world,age);
    }

    public static string Next(World world, int civ)
    {
        var d = world.Development(civ);
        if(world.HasPaths)return world.FrozenEra(civ)?"保持本时代，居民照常生活":At(world,civ)==7?world.SpaceMilestone(civ):d.Next;
        return At(world,civ) switch
        {
            0 => $"建成{d.Project}后，进入农耕村落",
            1 => $"工坊达到 {Classical} 点后，进入古典城邦",
            2 => $"工坊达到 {Medieval} 点后，进入中世纪城镇",
            3 => "工坊建成后，进入工业城市",
            4 => d.Observatory ? "掌握通信后，进入现代都市" : "先建观测台，掌握通信后进入现代都市",
            5 => "完成轨道工程后，进入未来都市",
            6 => "参与建成中继站，发射后进入星际文明",
            7 => world.Station(world.HomePlanet(civ)).Active ? "回到太空可以查看中继站的轨道" : "中继站已离线，城市保留原有建筑",
            _ => d.Next
        };
    }

    public static int FoundingStyle(World world, Settlement place)
    {
        int civ=place.CivId;
        int start=world.Primordial ? 0 : world.Settings.Interstellar ? 6 : world.Settings.Cooperation ? 4 : 1;
        string name=world.Civilizations[civ].Name;
        // A colony may be younger than the parent civilisation. Recover the technology
        // at its own most recent foundation rather than inventing historic cottages.
        long founded=world.LastFoundation(place,name,world.SocialEpoch);
        if(founded<0) return Math.Min(start,At(world,civ));
        var station=world.Station(place.PlanetId);
        if(At(world,civ)==7 && world.OrbitHistory.Any(e=>e.Kind=="Launch" && e.Seconds<=founded &&
            e.Year==station.LaunchYear && e.PlanetId==place.PlanetId && (e.CivId==civ || e.PartnerId==civ))) return 7;
        foreach(var e in world.DevelopmentHistory)
        {
            if(e.Seconds>founded) break;
            if(e.Seconds<world.SocialEpoch || e.CivId!=civ || e.CivName!=name) continue;
            if(e.Kind=="Complete")
                start=Math.Max(start,e.ProjectId switch { 0 or 1=>1,6=>2,7=>3,2 or 3=>4,4=>5,5=>6,_=>0 });
            // Expansion also records the workshop balance after mid-year inspiration,
            // even when a shortage stopped research that winter.
            else if((!world.HasPaths || e.Seconds<=world.PathStart) && e.ProjectId==2 && e.Kind is "Research" or "Expand")
                start=Math.Max(start,e.Progress>=Medieval ? 3 : e.Progress>=Classical ? 2 : 1);
        }
        return Math.Min(start,At(world,civ));
    }

    // Normal callers inspect the last year. Buildings can request their entire local history.
    public static long? ChangedAt(World world, int civ, int age, long? since = null)
    {
        if (age <= 0) return null;
        var start = Math.Max(world.SocialEpoch, since ?? world.Seconds - World.YearSeconds);
        if (age == 7)
        {
            for (int i=world.OrbitHistory.Count-1; i>=0; --i)
            {
                var e = world.OrbitHistory[i];
                if (e.Seconds < start) break;
                if (e.Kind == "Launch" && (e.CivId == civ || e.PartnerId == civ)
                    && e.PlanetId == world.HomePlanet(civ)) return e.Seconds;
            }
            return null;
        }
        int threshold = age == 2 ? Classical : Medieval;
        if (age is 2 or 3)
            for (int i=world.Events.Count-1; i>=0; --i)
            {
                var e = world.Events[i];
                if (e.Seconds < start) break;
                if (e.Kind == "Inspire" && e.CivId == civ && e.ProjectId == 2 &&
                    e.OldValue < threshold && e.Value >= threshold) return e.Seconds;
            }
        for (int i=world.DevelopmentHistory.Count-1; i>=0; --i)
        {
            var e = world.DevelopmentHistory[i];
            if (e.Seconds < start) break;
            if (e.CivId != civ || e.CivName != world.Civilizations[civ].Name) continue;
            if ((!world.HasPaths || e.Seconds<=world.PathStart) && age is 2 or 3 && e.Kind == "Research" && e.ProjectId == 2 &&
                e.OldProgress < threshold && e.Progress >= threshold) return e.Seconds;
            if (e.Kind == "Complete" && (age switch { 1 => e.ProjectId is 0 or 1,
                2 => e.ProjectId==6, 3=>e.ProjectId==7, 4 => e.ProjectId == 2, 5 => e.ProjectId == 4, 6 => e.ProjectId == 5, _ => false }))
                return e.Seconds;
        }
        return null;
    }
}
