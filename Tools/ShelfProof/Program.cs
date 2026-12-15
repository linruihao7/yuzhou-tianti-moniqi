using Cosmos.Core;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Console.OutputEncoding = Encoding.UTF8;
if(args.Length != 2) throw new ArgumentException("需要项目目录与全新隔离目录。");
string root = Path.GetFullPath(args[0]);
string work = Path.GetFullPath(args[1]);
string source = Path.Combine(root, "Reports");
if(!File.Exists(Path.Combine(root, "Core", "Chapters.cs")) ||
   !work.StartsWith(Path.Combine(root, ".local") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
   Directory.Exists(work)) throw new InvalidOperationException("只在独立的全新试验目录中接续样档。");
Directory.CreateDirectory(work);
using var process = Process.GetCurrentProcess();
process.PriorityClass = ProcessPriorityClass.BelowNormal;

string[] tags = ["流畅版", "资源版", "拓荒版", "外交版", "家族版", "贸易版", "灾害版", "远航版"];
int[] sizes = [4, 3, 4, 28, 32, 32, 64, 84];
string Hash(string file)
{
    using var input = File.OpenRead(file);
    return Convert.ToHexString(SHA256.HashData(input));
}
void Ensure(bool test, string text)
{
    if(!test) throw new InvalidDataException(text);
}
int total = 0, transfers = 0, pending = 0, continued = 0;
using var rows = new StreamWriter(Path.Combine(work, "存档兼容.csv"), false, new UTF8Encoding(true)) { AutoFlush = true };
rows.WriteLine("来源,原规则,格式,档案,模拟秒,原档摘要,原件SHA256,原件未改,处理方式,继承年数,当前规则,新分支摘要,续跑到秒,续跑摘要,重演一致");
Console.WriteLine($"SHELF edition={World.EditionName} version={World.BuildVersion} chapter={World.ReleaseChapter} rules={Chapter.Rules(World.ReleaseChapter)}");
for(int n = 0; n < tags.Length; n++)
{
    string tag = tags[n];
    string dir = Path.Combine(source, n==0 ? "资源版-旧档基准" : tag+"-对账");
    string fixtures = Path.Combine(work, tag, "旧档");
    Directory.CreateDirectory(fixtures);
    string expected = n switch { 0 => World.RuleVersion, 1 => World.EcologyRules, 2 => World.FrontierRules, _ => Chapter.Rules(n) };
    var originals = new Dictionary<string, (string Path, string Hash)>();
    foreach(string file in Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories).Order())
    {
        string id = Path.GetFileNameWithoutExtension(file);
        if(!Guid.TryParseExact(id, "N", out _)) continue;
        string target = Path.Combine(fixtures, Path.GetFileName(file));
        File.Copy(file, target, false);
        originals.Add(id, (file, Hash(file)));
    }
    var old = new SaveStore(fixtures);
    var slots = old.List();
    Ensure(slots.Count == sizes[n] && originals.Count == sizes[n], $"{tag} 样档数量不符");
    int count = 0, skipped = 0;
    foreach(var slot in slots)
    {
        string label = tag + " " + slot.Id + " " + slot.Name;
        Ensure(slot.Valid && slot.Rules == expected && slot.Format == 4+n && !slot.IsBackup, $"旧档不可读 {label} {slot.Error}");
        var (initial, checksum) = originals[slot.Id];
        var loaded = old.Load(slot);
        var digest = loaded.Digest();
        using(var saved = JsonDocument.Parse(File.ReadAllBytes(initial)))
        {
            string? recorded = saved.RootElement.GetProperty("State").GetProperty("Digest").GetString();
            Ensure(digest == recorded && loaded.Seconds == slot.Seconds && loaded.NextCommandId == slot.NextCommandId,
                $"原档重演摘要不符 {label}");
        }
        bool eligible = n > 0 && n < 7 && slot.Kind != "Auto" && !slot.Geological &&
                        (slot.Seconds-slot.SocialEpoch)%World.YearSeconds == 0 && loaded.Settlements.Count > 0;
        var branch = new SaveStore(Path.Combine(work, tag, slot.Id));
        World play = loaded;
        string action = n switch { 0 => "旧规则核对", 7 => "本版继续", _ => "保留原档" };
        if(eligible)
        {
            var next = branch.ImportChapter(old,slot,"接续 · "+slot.Id[..8]);
            var world = branch.Load(next);
            Ensure(next.Kind == "Branch" && next.ParentId == slot.Id && next.ParentRevisionId == slot.RevisionId &&
                next.Id != slot.Id && next.BranchId != slot.BranchId && next.Rules == Chapter.Rules(7) && next.Format == 11 &&
                world.Phase == World.ReleaseChapter && world.Seconds == loaded.Seconds && world.Paused &&
                world.NextCommandId == slot.NextCommandId && world.AnnualDigests.SequenceEqual(loaded.AnnualDigests) &&
                world.Settlements.SequenceEqual(loaded.Settlements) && world.Civilizations.SequenceEqual(loaded.Civilizations),
                $"年初场景与历史接续不符 {label}");
            action = "年初新分支";
            play = world;
            transfers++; count++;
        }
        else if(n > 0 && n < 7 && slot.Kind != "Auto")
        {
            bool rejected = false;
            try { branch.ImportChapter(old, slot, "不可接续"); }
            catch(InvalidDataException){ rejected = true; }
            Ensure(rejected && branch.List().Count == 0, $"年中或无聚落不得改用新规则 {label}");
            pending++; skipped++;
        }
        int inherited = play.Reports.Count;
        string before = play.Digest();
        string active = eligible ? Chapter.Rules(7) : slot.Rules;
        // Continue each world exactly two years. Compare the first resumed
        // year boundary, the final state and the next command after reloading.
        long end = play.Seconds + 2 * World.YearSeconds;
        play.RunTo(end);
        var again = eligible ? branch.Load(branch.List().Single()) : old.Load(slot);
        again.RunTo(end-1);
        again.RunTo(end);
        Ensure(again.Digest() == play.Digest() && again.AnnualDigests.SequenceEqual(play.AnnualDigests) &&
            again.NextCommandId == play.NextCommandId && again.Seconds == end, $"接续后重演不同 {label}");
        Ensure(Hash(initial) == checksum && Hash(old.PathFor(slot.Id)) == checksum, $"源文件或读取副本被写入 {label}");
        string result = play.Digest();
        rows.WriteLine($"{tag},{slot.Rules},{slot.Format},{slot.Id},{slot.Seconds},{digest},{checksum},True,{action},{inherited},{active},{before},{end},{result},True");
        total++; continued++;
    }
    Console.WriteLine($"SOURCE_OK edition={tag} format={n+4} checked={slots.Count} imported={count} retained={skipped}");
}
Ensure(total==sizes.Sum() && transfers>0 && pending>0 && continued==total, "接续覆盖不足");
Console.WriteLine($"COMPATIBILITY_OK checked={total} imported={transfers} original_rules={pending} replay={continued} years={continued*2} preserved=True");
