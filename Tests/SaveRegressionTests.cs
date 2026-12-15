using Cosmos.Core;
using System.Text;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string DiskContinuations()
    {
        using var disk = new DiskCase();
        (long At, string Label)[] cuts =
        [
            (0, "开局"),
            (37, "岬海调远后"),
            (149, "白湾首次目击后"),
            (740, "重复发光与 C 赐粮后"),
            (Year - 1, "首次收成与迁徙前一秒"),
            (Year, "首次年结后"),
            (Year + 5, "跨年目击后"),
            (2 * Year - 1, "次年收成前一秒"),
            (2 * Year, "C 迁徙与星光恢复后"),
            (6 * Year + 135, "年中调光后")
        ];
        void AdvanceCut(World world, int i, bool assisted)
        {
            world.Step(cuts[i].At - world.Seconds);
            switch (i)
            {
                case 1: Submit(world, world.PreviewOrbit(2, 1.08)); break;
                case 2: Submit(world, world.PreviewSignal(2, 0, 1)); break;
                case 3:
                    Submit(world, world.PreviewSignal(2, 0, 1));
                    if (assisted) Submit(world, world.PreviewAid(0, 0, 60));
                    break;
                case 6:
                    Submit(world, world.PreviewSignal(2, 0, 1));
                    Submit(world, world.PreviewSignal(2, 4, 2));
                    break;
                case 9: Submit(world, world.PreviewLight(1.03)); break;
            }
        }

        var prefixes = new string[2, cuts.Length];
        var ends = new List<string>();
        foreach (bool assisted in new[] { false, true })
        {
            int variant = assisted ? 1 : 0;
            string label = assisted ? "C" : "B";
            // 不间断的参照世界从不传入 SaveStore。
            var baseline = Winter('A');
            for (int i = 0; i < cuts.Length; i++) AdvanceCut(baseline, i, assisted);
            baseline.Step(10 * Year - baseline.Seconds);
            var bay = Row(baseline.Reports[0], 0, 0);
            Equal(assisted ? 0 : 240, bay.Outgoing, $"{label} 首年迁出");
            Equal(assisted ? 26 : 0, bay.Remaining, $"{label} 首年白湾余粮");
            Equal(92, Row(baseline.Reports[0], 1, 1).Remaining, $"{label} 首年石脊余粮");
            Equal(assisted ? 240 : 0, Row(baseline.Reports[1], 0, 0).Outgoing, $"{label} 次年迁出");
            ends.Add($"{label} 局终点摘要 {baseline.Digest()}");
            var active = Winter('A');
            for (int i = 0; i < cuts.Length; i++)
            {
                AdvanceCut(active, i, assisted);
                var tag = $"{label} 断点 {i+1} {cuts[i].Label}";
                var before = active.Digest();
                var slot = disk.Store.Save(active, tag);
                Check(new FileInfo(disk.Store.PathFor(slot.Id)).Length > 0, $"{tag} 磁盘存档不存在");
                var reader = new SaveStore(disk.Root);
                var loaded = reader.Load(slot.Id);
                SameState(active, loaded, $"{tag} 原位读回");
                prefixes[variant, i] = loaded.Digest()[..12];
                for (int j = i + 1; j < cuts.Length; j++) AdvanceCut(loaded, j, assisted);
                loaded.Step(10 * Year - loaded.Seconds);
                SameState(baseline, loaded, $"{tag} 续跑十年终点");
                CheckHistory(loaded);
                Equal(assisted ? 60 : 0, loaded.Reports.Sum(y => y.Rows.Sum(r => r.Aid)), $"{tag} 援粮总账");
                Equal(before, active.Digest(), $"{tag} 原世界被副本改写");
                Equal(before, reader.Load(slot.Id).Digest(), $"{tag} 副本续跑不覆盖磁盘原档");
            }
        }
        var table = new StringBuilder();
        table.AppendLine("固定人口。同一组输入，分别在下列时刻另存命名档，重建读档器，读回后执行剩余操作至第 10 年末。两局共 20 份真实磁盘存档，逐年核对摘要、世界指令、历史事件编号与顺序、完整账本和口述。")
            .AppendLine().AppendLine("| 断点 | 模拟秒 | 保存位置 | B 读回摘要前 12 位 | C 读回摘要前 12 位 |")
            .AppendLine("|---:|---:|---|---|---|");
        for (int i = 0; i < cuts.Length; i++)
        {
            Equal(i < 3, prefixes[0,i] == prefixes[1,i], $"断点 {i+1} 应在首次赠粮后才分歧");
            table.AppendLine($"| {i+1} | {cuts[i].At:N0} | {cuts[i].Label} | {prefixes[0,i]} | {prefixes[1,i]} |");
        }
        return table.AppendLine().AppendLine("B 首年迁出 240 人，C 首年补入 60 粮后余 26，迁徙推迟至次年。两局石脊首年各余 92。")
            .AppendLine().Append(string.Join("\n\n", ends)).ToString();
    }

    private static string InterruptedSequence()
    {
        using var disk = new DiskCase();
        var world = Winter('A', true);
        world.Step(17);
        Submit(world, world.PreviewOrbit(2, 1.08));
        var first = Submit(world, world.PreviewSignal(2, 0, 1));
        var slot = disk.Store.Save(world, "第 17 秒 · 第 2 条指令后");
        var loaded = new SaveStore(disk.Root).Load(slot.Id);
        Equal(3L, loaded.NextCommandId, "同秒恢复指令号");
        Equal(first.Observations.Single(), loaded.Memories.Single(), "同秒恢复口述");
        foreach (var branch in new[] { world, loaded })
        {
            Submit(branch, branch.PreviewAid(0, 0, 60));
            Equal(0, Submit(branch, branch.PreviewSignal(2, 0, 1)).Observations.Count, "跨读档同秒重复目击去重");
            branch.Step(1);
            Submit(branch, branch.PreviewSignal(2, 0, 1));
        }
        SameState(world, loaded, "同秒余下指令");
        var second = disk.Store.Save(loaded, "同年重复记录");
        var next = new SaveStore(disk.Root).Load(second.Id);
        foreach (var branch in new[] { world, next })
        {
            branch.Step(30 * Year - 1);
            Check(!branch.IsFaded(branch.Memories.Single()), "最近重复目击时间应保留");
            branch.Step(1);
            Check(branch.IsFaded(branch.Memories.Single()), "读回后应在同一秒衰减");
            var observation = Submit(branch, branch.PreviewSignal(2, 0, 1)).Observations.Single();
            Check(!observation.Anomaly && observation.PreviousYear == 0, "衰减后不得误报跨年异常");
            branch.FinishYear();
        }
        SameState(world, next, "跨 30 年口述衰减");
        var saved = disk.Store.Save(next, "长期对照");
        SameState(world, new SaveStore(disk.Root).Load(saved.Id), "长期历史再读回");
        return "在第 17 秒两条指令之间落盘，同秒接续赐粮和发光。复读时年内去重仍有效，距末次实际目击满 30 年后才衰减。第 31 年末再次读回与连续参照局一致。";
    }
}
