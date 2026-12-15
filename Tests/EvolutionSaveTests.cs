using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string EvolutionSaves()
    {
        using var disk = new DiskCase();
        // 故意在非整年时刻播种，覆盖贯穿存档、年结与重放的社会纪元偏移。
        Action<World>[] stages =
        [
            w => w.Step(113),
            w => Submit(w, w.PreviewSeed(2, 4)),
            w => w.Step(3 * Million - 1),
            w => w.Step(1),
            w =>
            {
                Check(w.Geological, "进入智慧判定前仍应处于地质时代");
                w.Step(Limit - w.Seconds);
                Check(!w.Geological && w.Seconds == w.SocietyStart, "播种后应在首城停表");
            },
            w => w.Step(3 * Year),
            w => Submit(w, w.PreviewInspire(0)),
            w => Submit(w, w.PreviewSignal(2, w.Settlements.Single().RegionId, 1)),
            w => w.Step(Year - 1),
            w => w.Step(1)
        ];
        void Complete(World world, int next)
        {
            for (int j = next; j < stages.Length; j++) stages[j](world);
            world.RunTo(world.SocietyStart + 30 * Year);
        }
        var control = IsolatedCape();
        Complete(control, 0);
        Equal(30, control.Reports.Count, "跨纪元社会年数");
        Equal(113L, control.SocietyStart % Year, "非整年首城秒差");
        Check(control.Development(0).Workshop, "社会三十年内已建成工坊");
        var branch = IsolatedCape();
        for (int i = 0; i < stages.Length; i++)
        {
            stages[i](branch);
            string label = $"跨纪元断点 {i+1}";
            var slot = disk.Store.Save(branch, label);
            var loaded = new SaveStore(disk.Root).Load(slot);
            SameState(branch, loaded, $"{label} 读回");
            SameState(branch, Timeline.ReplayAt(control, slot.Seconds, slot.NextCommandId - 1), $"{label} 同秒回放");
            if (i == 3)
            {
                var fork = disk.Store.Fork(slot, "使生态退化");
                var divergent = disk.Store.Load(fork);
                SameState(branch, divergent, "跨纪元分支点");
                Submit(divergent, divergent.PreviewOrbit(2, .70));
                divergent.Step(Million);
                Equal(LifeStage.Microbes, divergent.Life(2).Stage, "独立分支的复杂生态退化");
                SameState(branch, disk.Store.Load(slot), "分支未写回原档");
            }
            Complete(loaded, i + 1);
            SameState(control, loaded, $"{label} 续跑");
        }
        var steps = Timeline.Steps(control);
        var origin = steps.Single(e => e.Kind == "Settle");
        Equal(control.SocietyStart, origin.Seconds, "年表定居时刻");
        var preceding = Timeline.ReplayAt(control, origin.Seconds - 1);
        var established = Timeline.ReplayAt(control, origin);
        Check(preceding.Geological && !established.Geological && established.Reports.Count == 0,
            "定居前一秒和首城当秒必须跨越两个时代");
        Check(steps.Any(p => p.Kind == "Seed" && p.IsCommand)
           && steps.Any(p => p.Kind == "Inspire" && p.IsCommand), "重放包含播种、启迪指令");
        var industrial = steps.Last(p => p.Kind == "Complete");
        Check(Timeline.ReplayAt(control, industrial).Development(0).Workshop, "年表研发完工当秒已建成工坊");
        var ahead = Timeline.Copy(established);
        ahead.Step(30 * Year);
        var aligned = Comparison.Compare(preceding, ahead, true);
        Check(aligned.Aligned && aligned.Differences.Count == 0, "对齐可越过首城");
        SameState(ahead, aligned.Left, "跨纪元同刻对齐");
        var refused = Comparison.Compare(Winter('A'), preceding, true);
        Check(!refused.Aligned && refused.Message.Contains("社会年"), "拒绝跨数百万个社会年对齐");
        Equal(origin.Seconds - 1, preceding.Seconds, "对齐不得改变早期原档");
        return "在第 113 秒播种，跨越复杂生态、首城与科研年结。10 个独立磁盘断点分别读回，逐年核对至第 30 年，与同秒指令回放一致。另存的退化分支不改原档。前后相隔一秒的两种时代可对齐，跨数百万社会年的请求被拒绝。";
    }
}
