using Cosmos.Core;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string ArchiveInputSafety()
    {
        using var disk = new DiskCase();
        var store = disk.Store;
        var world = new World(0);
        Submit(world, world.PreviewSignal(2, 0, 0));
        world.Step(Year);
        var before = world.Digest();
        var slot = store.Save(world, "零种子 🪐");
        Equal(slot.Name, store.List().Single().Name, "合法的增补字符跨读档保留");
        var path = store.PathFor(slot.Id);
        var good = File.ReadAllBytes(path);
        var sibling = store.Save(world, "另一份有效档");
        foreach (var badName in new[] { "星\ud83e", "\ude90轨", "晚\0风", "第\t一年" })
            Throws<ArgumentException>(() => store.Save(world, badName, slot.Id), "无效名称被拒绝");
        Check(File.ReadAllBytes(path).SequenceEqual(good) && !File.Exists(store.PathFor(slot.Id, true)),
            "名称有误时不能轮换主档与备份");

        int rejected = 0;
        void Reject(string label, byte[] bad)
        {
            File.WriteAllBytes(path, bad);
            Throws<InvalidDataException>(() => store.Load(slot), label);
            Throws<InvalidDataException>(() => store.Save(world, "拒绝写穿", slot.Id), label);
            var list = store.List();
            Equal(2, list.Count, $"{label} 受损文件不隐藏，也不新增档案");
            var broken = list.Single(s => s.Id == slot.Id);
            Check(!broken.Valid && broken.Error.Length > 0, $"{label} 未说明原因");
            Check(list.Single(s => s.Id == sibling.Id).Valid, $"{label} 其他槽位受影响");
            Check(File.ReadAllBytes(path).SequenceEqual(bad), $"{label} 不能改写故障文件");
            Equal(before, world.Digest(), $"{label} 当前世界不变");
            rejected++;
        }
        void Reseal(string label, Action<JsonObject> mutate)
        {
            var json = JsonNode.Parse(good)!.AsObject();
            mutate(json);
            using var doc = JsonDocument.Parse(json.ToJsonString());
            json["Checksum"] = SaveStore.CalculateChecksum(doc.RootElement);
            Reject(label, JsonSerializer.SerializeToUtf8Bytes(json));
        }

        Reject("零字节", []);
        Reject("根节点非对象", "[]"u8.ToArray());
        Reject("非法 UTF-8", [0x7B, 0x22, 0xFC, 0x22, 0x3A, 0x31, 0x7D]);
        Reject("过深嵌套", Encoding.UTF8.GetBytes(new string('[', 70) + new string(']', 70)));
        Reject("额外尾段", [.. good, 123, 125]);
        // 空缺的零种子、重复字段都可能产生表面上正确的重演结果。
        Reseal("缺失种子", j => j.Remove("Seed"));
        var duplicate = Encoding.UTF8.GetString(good).Replace("\"Seed\":0,", "\"Seed\":0,\"Seed\":0,");
        using (var doc = JsonDocument.Parse(duplicate))
        {
            var old = doc.RootElement.GetProperty("Checksum").GetString()!;
            Reject("重复种子", Encoding.UTF8.GetBytes(duplicate.Replace(old, SaveStore.CalculateChecksum(doc.RootElement))));
        }
        Reseal("未知字段", j => j["Unknown"] = true);
        Reseal("替代的未知字段", j => { j.Remove("Seed"); j["Unknown"] = 0; });
        Reseal("修订自指", j =>
        {
            j["Kind"] = "Branch";
            j["ParentId"] = sibling.Id;
            j["ParentRevisionId"] = slot.RevisionId;
        });
        Reseal("空名", j => j["Name"] = null);
        Reseal("日期无效", j => j["SavedAt"] = "2026-02-30");
        Reseal("空设置", j => j["State"]!["Settings"] = null);
        Reseal("缺年报", j => j["State"]!["Reports"]![0] = null);
        Reseal("社会时刻越界", j => j["State"]!["Seconds"] = long.MaxValue);
        Reseal("空指令", j => j["State"]!["Events"]![1] = null);
        Reseal("越界光序", j => j["State"]!["Events"]![1]!["Pattern"] = 3);
        Reseal("伪造项目", j => j["State"]!["Events"]![1]!["Kind"] = "Unknown");
        Reseal("伪造口述", j => j["State"]!["Events"]![1]!["Observations"]![0]!["Year"] = -1);
        File.WriteAllBytes(path, good);
        Equal(before, store.Load(slot).Digest(), "恢复有效原件后重载");
        return $"在两个独立档位中验证 {rejected} 种损坏或异常输入。故障槽可见并说明原因，读取、覆盖均被拒绝。另一槽仍可用。另测四种含断开字符或控制符的名称，失败不轮换备份。";
    }

    private static string ArchiveCompatibility()
    {
        using var disk = new DiskCase();
        var slot = BrokenWinter(disk.Store);
        var store = new SaveStore(disk.Root);
        var main = store.PathFor(slot.Id);
        var backup = store.PathFor(slot.Id, true);
        var corrupt = File.ReadAllBytes(main);
        var original = File.ReadAllBytes(backup);
        Check(store.List().Single(s => !s.IsBackup) is { Valid: false } bad && bad.Error.Contains("备份"),
            "主档截断时应说明备份入口");
        var recovered = store.Fork(store.List().Single(s => s.IsBackup), "回滚副本");
        var restored = store.Load(recovered);
        var row = Row(restored.FinishYear(), 0, 0);
        Equal(240, row.Outgoing, "备份续跑迁出");
        Equal(34, row.Shortage, "备份续跑缺口");
        CheckHistory(restored);
        Check(File.ReadAllBytes(main).SequenceEqual(corrupt) && File.ReadAllBytes(backup).SequenceEqual(original),
            "续跑保持故障主档与有效备份");
        File.WriteAllBytes(backup, []);
        Throws<InvalidDataException>(() => store.Fork(slot.Id, "不能派生", true), "主档和备份同时损坏");
        Check(store.List().Count(s => !s.Valid) == 2 && store.Load(recovered).Seconds == 0,
            "双坏档不应妨碍已恢复的分支");

        var samples = Path.Combine(AppContext.BaseDirectory, "M7样本");
        using var historical = new DiskCase();
        var source = historical.Store;
        var saved = new List<SaveSlot>();
        foreach (string line in File.ReadAllLines(Path.Combine(samples, "SHA256.txt")))
        {
            var parts = line.Split("  ", StringSplitOptions.RemoveEmptyEntries);
            Equal(2, parts.Length, "M7 样本校验表");
            string id = Path.GetFileNameWithoutExtension(parts[1]);
            var bytes = File.ReadAllBytes(Path.Combine(samples, id + ".json"));
            Equal(parts[0], Convert.ToHexString(SHA256.HashData(bytes)), "M7 样本摘要");
            File.WriteAllBytes(source.PathFor(id), bytes);
            saved.Add(source.List().Single(s => s.Id == id && s.Valid));
        }
        Equal(2, saved.Count, "M7 样档数量");
        var start = saved.Single(s => s.Seconds == 275);
        var end = saved.Single(s => s.Seconds == Year + 1274);
        var replay = source.Load(source.Fork(start, "M8 续跑"));
        replay.RunTo(end.Seconds);
        var result = source.Load(end);
        SameState(result, replay, "M7 已送达样档续跑至 M7 已回信时刻");
        Equal(1, replay.RadioHistory.Count(e => e.Kind == "Receive"), "兼容读档无重复回信");
        Equal(275L, source.Load(start).Seconds, "派生保留原始时刻");
        return $"白湾主档截断 71 字节，备份另建分支推进一年。缺粮 {row.Shortage}，迁出 {row.Outgoing}，历史可追溯，故障主档和备份均未改写。两档均损坏时拒绝再次派生。M7 两份格式 4 样档校验通过，送达档派生后续跑至回信时刻，逐项一致且只收到一次回信。";
    }

    private static string CooperativeCentury()
    {
        var daily = Partnership();
        var fast = Partnership();
        fast.Paused = false;
        fast.Advance(100 * Year);
        int food = 0;
        for (int year = 0; year < 100; year++)
        {
            for (int day = 0; day < 365; day++)
            {
                daily.Step(Day);
                _ = daily.Position(day % 5);
                _ = daily.Climate(day % 3 + 1, day % 12);
            }
            var report = daily.Reports[year];
            VerifyFoodLedger(report);
            food += report.Rows.Sum(r => r.FoodReceived);
            Equal(food, daily.Relations.FoodTotal, $"第 {year + 1} 年累计援粮");
            Equal(daily.AnnualDigests[year], fast.AnnualDigests[year], $"第 {year + 1} 年摘要");
            foreach (var civ in report.Civilizations)
            {
                var rows = report.Rows.Where(r => r.CivId == civ.Id);
                Equal(rows.Sum(r => r.Outgoing), rows.Sum(r => r.Incoming), $"第 {year + 1} 年迁徙守恒");
                Equal(rows.Sum(r => r.Remaining), civ.Stock, $"第 {year + 1} 年库存汇总");
                Check(civ.Stock >= 0 && rows.All(r => r.Remaining >= 0), "禁止负库存");
            }
        }
        Check(food >= 9, "百年样本应真实发生互助");
        SameState(daily, fast, "双城逐日与单次百年快进");
        return $"双城合作预设逐日推进，交替读取天体与区域，对照一次百年快进。100 条摘要逐年一致，累计援粮 {food}，逐年核对收支、迁出迁入和库存。";
    }
}
