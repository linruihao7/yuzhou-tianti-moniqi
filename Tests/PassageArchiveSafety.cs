using System.Text.Json;
using System.Text.Json.Nodes;
using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string PassageArchiveIntegrity()
    {
        using var temp = new DiskCase();
        var w = new World(Seed, CivSettings.Passage);
        w.Step(230 * Year + 931);
        var original = temp.Store.Save(w, "原件 · 冰缘 🚀");
        var backupDigest = w.Digest();
        w.Step(Year);
        var updated = temp.Store.Save(w, "原件 · 第二年", original.Id, original.RevisionId);
        var last = w.Digest();
        var other = temp.Store.Save(w, "同日另存");
        string path = temp.Store.PathFor(updated.Id);
        string goodPath = temp.Store.PathFor(other.Id);
        var bytes = File.ReadAllBytes(path);
        var sibling = File.ReadAllBytes(goodPath);
        Check(bytes.Length >= 1024*1024 && sibling.Length >= 1024*1024, "两份独立大档");
        var book = new SaveStore(temp.Root);
        var slots = book.List().ToArray();
        Check(slots.Length == 3 && slots.All(s => s.Valid) && book.List().SequenceEqual(slots), "有主档、备份、另存，二次扫描顺序一致");
        var backup = slots.Single(s => s.IsBackup);
        Check(backup.RevisionId == original.RevisionId && book.Load(backup).Digest() == backupDigest, "原备份单独重演");
        Throws<InvalidDataException>(() => book.Load(original), "不得用旧修订替代新主档");
        var a = book.Load(updated);
        a.Step(Year);
        Check(book.Load(updated).Digest() == last && book.Load(other).Digest() == last, "每次加载独立");

        // Accept a whitespace change but check the entire regenerated state.
        var tree = JsonNode.Parse(bytes)!.AsObject();
        File.WriteAllText(path, tree.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Equal(last, book.Load(updated).Digest(), "空白和编码变化不影响规范校验");
        var digests = tree["State"]!["AnnualDigests"]!.AsArray();
        string final = digests[digests.Count-1]!.GetValue<string>();
        digests[digests.Count-1] = (final[0]=='A' ? "B" : "A") + final[1..];
        using (var doc = JsonDocument.Parse(tree.ToJsonString()))
            tree["Checksum"] = SaveStore.CalculateChecksum(doc.RootElement);
        File.WriteAllText(path, tree.ToJsonString());
        InvalidDataException? problem = null;
        try { book.Load(updated); }
        catch (InvalidDataException error) { problem = error; }
        Check(problem?.Message.Contains("快照与历史重演结果不符") == true, "重新封装后仍逐字核对尾部年报");
        var rejected = book.List();
        Check(rejected.Count == 3 && rejected.Single(s => s.Id == updated.Id && !s.IsBackup).Valid == false &&
            rejected.Count(s => s.Valid) == 2 && book.Load(backup).Digest() == backupDigest, "独立拒收损坏文件");

        File.WriteAllBytes(path, bytes);
        var stamp = File.GetLastWriteTimeUtc(path);
        Check(book.List().SequenceEqual(slots), "复原后目录一致");
        var altered = (byte[])bytes.Clone();
        altered[altered.Length/2] ^= 1;
        File.WriteAllBytes(path, altered);
        File.SetLastWriteTimeUtc(path, stamp);
        Throws<InvalidDataException>(() => book.Load(updated), "同长同时间不可绕过内容清查");
        Check(book.List().Count(s => !s.Valid) == 1, "损坏目录条目不能命中");
        File.WriteAllBytes(path, bytes.AsSpan(0, bytes.Length-71).ToArray());
        Check(book.List().Count(s => !s.Valid) == 1 && book.Load(other).Digest() == last &&
            File.ReadAllBytes(goodPath).SequenceEqual(sibling) && book.Load(backup).Digest() == backupDigest, "截断一份不污染另存及备份");
        return $"三份长历史跨修订校验，主档 {bytes.Length:N0} 字节。首读与复读一致，独立恢复备份。改写空白可读，年报重封、同长篡改和截断均被拒绝。";
    }
}
