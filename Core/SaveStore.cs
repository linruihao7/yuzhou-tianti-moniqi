using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Cosmos.Core;

/// <summary>一个目录对应一套槽位。文件名只使用独立编号，中文名和重名均是安全的显示属性。</summary>
public sealed partial class SaveStore
{
    private readonly string _directory;
    private readonly ConcurrentDictionary<string, VerifiedEntry> _catalog = new();
    // Keep inputs only. No mutable World, annual ledger or open file handle
    // survives the initial full verification. A byte change forces Decode.
    private sealed record VerifiedEntry(string Hash,SaveSlot Slot,CivSettings Settings,WorldEvent[] Inputs,string Digest)
    {
        public static VerifiedEntry From(string hash,(SaveSlot Slot,World World) decoded) =>
            new(hash,decoded.Slot,decoded.World.Settings,
                decoded.World.Events.Where(e=>e.CommandId.HasValue).ToArray(),decoded.World.Digest());

        public World Replay()
        {
            var world=Timeline.ReplayCommands(Slot.Seed,Settings,Inputs,Slot.Seconds,
                expectedEpoch:Slot.SocietyStart,expectedReports:Slot.SettledYears);
            world.SetMetadata(Slot.BranchId,Slot.ParentId,Slot.ParentRevisionId,Slot.OpeningRadius);
            world.Paused=Slot.Paused;
            if(world.Digest()!=Digest || world.NextCommandId!=Slot.NextCommandId)
                throw new InvalidDataException("已校验档案的事件重演不一致。原档已保留。");
            return world;
        }
    }
    private DateTimeOffset _lastWrite;
    public string MaintenanceWarning { get; private set; } = "";

    public SaveStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = Path.GetFullPath(directory);
    }

    private static string NewId() => Guid.NewGuid().ToString("N");
    private static bool IsId(string? id) => Guid.TryParseExact(id, "N", out var value)
        && value != Guid.Empty && id == value.ToString("N");
    private static bool IsName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 48) return false;
        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsControl(name[i])) return false;
            if (!char.IsSurrogate(name[i])) continue;
            // 名称被截断时不能悄悄将半个字符替换成 U+FFFD 后覆写。
            if (!char.IsSurrogatePair(name, i)) return false;
            i++;
        }
        return true;
    }

    public string PathFor(string id, bool backup = false)
    {
        if (!IsId(id)) throw new ArgumentException("无效存档编号。", nameof(id));
        return Path.Combine(_directory, id + (backup ? ".json.bak" : ".json"));
    }

    public SaveSlot Save(World world, string name, string? slotId = null, string? expectedRevisionId = null) =>
        Write(world, name, slotId, "Manual", expectedRevisionId);

    public SaveSlot Save(World world,string name,string? slotId,string? expectedRevisionId,string? havenFocus,
        string? lakeFocus=null,string? emberFocus=null) =>
        Write(world,name,slotId,"Manual",expectedRevisionId,havenFocus,lakeFocus,emberFocus);

    public SaveSlot Snapshot(World world, string name) => Write(world, name, null, "Auto");

    /// <summary>从指定修订单独创建分支，备份恢复采用同一条路径，原槽与备份均不回写。</summary>
    public SaveSlot Fork(string parentId, string name, bool backup = false) =>
        ForkFrom(Read(parentId, backup), name);

    public SaveSlot Fork(SaveSlot expected, string name) => ForkFrom(Read(expected), name);

    // Cross-directory recovery always forks the exact backup revision, using
    // its own rules. Never replace a missing or damaged file in the old store.
    public SaveSlot RecoverNamedBackup(SaveStore source, SaveSlot expected, string name)
    {
        var verified = source.Read(expected);
        if (!verified.Slot.IsBackup || verified.Slot.Kind == "Auto")
            throw new InvalidDataException("请选择命名档或分支的有效备份。");
        try { source.Read(expected.Id, false); }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException)
        {
            return ForkFrom(verified, name);
        }
        throw new InvalidDataException("原主档可用，已跳过旧备份。");
    }

    /// <summary>Read and verify the old slot without touching it. A mid-season
    /// harvest has no verifiable natural opening balance, so require a cut
    /// between seasons. Replay past years under M7.2, including their digests.</summary>
    public SaveSlot ImportEcology(SaveStore source, SaveSlot expected, string name)
    {
        var (parent, prior) = source.Read(expected);
        if (parent.Rules != World.RuleVersion || prior.Geological ||
            (prior.Seconds - prior.SocialEpoch) % World.YearSeconds != 0)
            throw new InvalidDataException("请用 0.9.11 在聚落年初另存一份。年中已采资源没有期初记录，原档已保留。");
        var settings = prior.Settings with { Ecological = true, LegacyYears = prior.Reports.Count };
        var world = Timeline.ReplayCommands(prior.Seed, settings, prior.Events,
            prior.Seconds, expectedEpoch: prior.SocietyStart, expectedReports: prior.Reports.Count);
        if (!world.Ecological || !prior.AnnualDigests.SequenceEqual(world.AnnualDigests)
            || !prior.Settlements.SequenceEqual(world.Settlements) || prior.NextCommandId != world.NextCommandId)
            throw new InvalidDataException("新版分支与旧历史不一致，请用 0.9.11 打开。原档已保留。");
        world.SetMetadata(NewId(), parent.Id, parent.RevisionId, prior.OpeningRadius);
        return Write(world, name, null, "Branch");
    }

    // A verified ecological world retains all previous settlements, stocks, commands
    // and land balances. The new schedule begins after the last old annual digest.
    public SaveSlot ImportFrontier(SaveStore source, SaveSlot expected, string name)
    {
        var (parent, old) = source.Read(expected);
        if (parent.Rules != World.EcologyRules || old.Geological || old.Settlements.Count == 0 ||
            (old.Seconds - old.SocialEpoch) % World.YearSeconds != 0)
            throw new InvalidDataException("请在资源版完成年结后于年初暂停另存。原文件已保留。");
        var rules = old.Settings with { Frontier = true, FrontierYears = old.Reports.Count };
        var copy = Timeline.ReplayCommands(old.Seed, rules, old.Events, old.Seconds,
            expectedEpoch: old.SocietyStart, expectedReports: old.Reports.Count);
        if (!copy.Frontier || !old.AnnualDigests.SequenceEqual(copy.AnnualDigests) ||
            !old.Settlements.SequenceEqual(copy.Settlements) || old.NextCommandId != copy.NextCommandId ||
            !old.Civilizations.SequenceEqual(copy.Civilizations))
            throw new InvalidDataException("聚落、历史或资源分支起点不一致，保留原档。");
        copy.SetMetadata(NewId(), parent.Id, parent.RevisionId, old.OpeningRadius);
        return Write(copy, name, null, "Branch");
    }

    private SaveSlot ForkFrom((SaveSlot Slot, World World) source, string name)
    {
        var (parent, world) = source;
        world.SetMetadata(NewId(), parent.Id, parent.RevisionId, world.OpeningRadius);
        return Write(world, name, null, "Branch",havenFocus:parent.HavenFocus,lakeFocus:parent.LakeFocus,emberFocus:parent.EmberFocus);
    }

    public World Load(string id, bool backup = false) => Read(id, backup).World;
    public World Load(SaveSlot expected) => Read(expected).World;

    private static InvalidDataException RevisionConflict() =>
        new("所选存档已更改。请刷新目录后重新选择，或将当前世界另存到新槽。");

    private (SaveSlot Slot, World World) Read(SaveSlot expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var result = Read(expected.Id, expected.IsBackup);
        // 对同一份已校验字节同时核对修订并取世界，避免检查后再打开文件读到其他修订。
        if (!expected.Valid || result.Slot.Id != expected.Id || result.Slot.IsBackup != expected.IsBackup
            || result.Slot.RevisionId != expected.RevisionId) throw RevisionConflict();
        return result;
    }

    private (SaveSlot Slot, World World) Read(string id, bool backup)
    {
        string path = PathFor(id, backup);
        if (CheckedEntry(path, true) is { } entry)
            return (entry.Slot, entry.Replay());
        var bytes=ReadBytes(path);
        if(bytes.Length<1024*1024)return Decode(bytes,id,backup);
        var hash=Convert.ToHexString(SHA256.HashData(bytes));
        var result=Decode(bytes,id,backup);
        _catalog[path]=VerifiedEntry.From(hash,result);
        return result;
    }

    private static void CheckRegularFile(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("存档指向外部链接，已停止读取。");
    }

    private static byte[] ReadBytes(string path)
    {
        CheckRegularFile(path);
        return File.ReadAllBytes(path);
    }

    // A content hash is still required on a hit, even with the same size and
    // timestamps. Avoid allocating another whole file just to verify it.
    private VerifiedEntry? CheckedEntry(string path, bool largeOnly)
    {
        if (!_catalog.TryGetValue(path, out var value)) return null;
        CheckRegularFile(path);
        using var input = File.OpenRead(path);
        if (largeOnly && input.Length < 1024 * 1024) return null;
        return value.Hash == Convert.ToHexString(SHA256.HashData(input)) ? value : null;
    }

    /// <summary>失效主档及孤立备份均可见。仅复用内容逐字节未变的目录信息，不缓存 World。</summary>
    public IReadOnlyList<SaveSlot> List()
    {
        if (!Directory.Exists(_directory)) return Array.Empty<SaveSlot>();
        var files = new List<(string Path, string Id, bool Backup)>();
        long largest = 0;
        int large = 0;
        foreach (var item in new DirectoryInfo(_directory).EnumerateFiles("*.json*"))
        {
            string file = item.Name;
            bool backup = file.EndsWith(".json.bak", StringComparison.Ordinal);
            if (!backup && !file.EndsWith(".json", StringComparison.Ordinal)) continue;
            string id = file[..^(backup ? 9 : 5)];
            if (!IsId(id)) continue;
            files.Add((item.FullName, id, backup));
            // File info is only a scheduling hint. If the file changed since
            // enumeration, Inspect below owns its independent error message.
            try
            {
                if ((item.Attributes & FileAttributes.ReparsePoint) == 0 && item.Length >= 1024 * 1024)
                {
                    large++;
                    largest = Math.Max(largest, item.Length);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        var found = new SaveSlot[files.Count];
        void Inspect(int i)
        {
            var (path, id, backup) = files[i];
            try
            {
                var cached = CheckedEntry(path, false);
                if (cached == null)
                {
                    var data = ReadBytes(path);
                    string hash = Convert.ToHexString(SHA256.HashData(data));
                    cached = VerifiedEntry.From(hash, Decode(data, id, backup));
                    _catalog[path] = cached;
                }
                found[i] = cached.Slot;
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                found[i] = new SaveSlot
                {
                    Id = id, Name = $"无法读取 · {id[..8]}", IsBackup = backup, Error = ex.Message
                };
            }
        }

        // Replay only independent slots concurrently. Each inspector still
        // hashes the file, checks the snapshot and owns its own mutable world.
        // Keep directory order for ties and limit peak live data to two reads.
        bool CanReadPair()
        {
            if (large < 2 || Environment.ProcessorCount < 4) return false;
            var memory = GC.GetGCMemoryInfo();
            long free = Math.Min(memory.HighMemoryLoadThresholdBytes, memory.TotalAvailableMemoryBytes)
                        - memory.MemoryLoadBytes;
            // Allow headroom for both JSON trees, replay state and temporary
            // collections. Never change any simulation or validation setting.
            return free >= 512L * 1024 * 1024 && largest <= free / 48;
        }
        if (CanReadPair())
            Parallel.For(0, files.Count, new ParallelOptions { MaxDegreeOfParallelism = 2 }, Inspect);
        else
            for (int i = 0; i < files.Count; i++) Inspect(i);
        return found.OrderByDescending(s => s.SavedAt).ThenBy(s => s.Id, StringComparer.Ordinal).ToArray();
    }

    private SaveSlot Write(World world, string name, string? slotId, string kind, string? expectedRevisionId = null,
        string? havenFocus = null, string? lakeFocus = null, string? emberFocus = null)
    {
        MaintenanceWarning = "";
        ArgumentNullException.ThrowIfNull(world);
        world.RequireRootTimeline();
        if(havenFocus!=null && !ValidHavenFocus(world,havenFocus))
            throw new ArgumentException("旋城观察目标与家谱或航次不符。",nameof(havenFocus));
        if(lakeFocus!=null && (havenFocus!=null || !ValidLakeFocus(world,lakeFocus)))
            throw new ArgumentException("湖岸观察目标或视角无效。",nameof(lakeFocus));
        if(emberFocus!=null && (havenFocus!=null || lakeFocus!=null || !ValidEmberFocus(world,emberFocus)))
            throw new ArgumentException("重光观察目标或视角无效。",nameof(emberFocus));
        if (slotId == null && expectedRevisionId != null)
            throw new ArgumentException("指定修订时必须同时提供存档编号。", nameof(slotId));
        if (!IsName(name)) throw new ArgumentException("存档名需为 1 至 48 个字符，不能含断开的字符、换行或仅含空白。", nameof(name));
        string id = slotId ?? NewId();
        string path = PathFor(id);
        string backup = PathFor(id, true);
        Directory.CreateDirectory(_directory);
        // 同时启动两份客户端时，禁止两次写入交叉替换主档与备份。
        using var gate = new FileStream(Path.Combine(_directory, ".cosmos.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (slotId != null)
        {
            var current = Read(id, false).Slot;
            if (expectedRevisionId != null && current.RevisionId != expectedRevisionId) throw RevisionConflict();
            if (current.Kind == "Auto" || current.BranchId != world.BranchId)
                throw new InvalidOperationException("不能覆盖自动快照或其他分支。请另存到新槽。");
            if (File.Exists(backup) && Read(id, true).Slot.BranchId != current.BranchId)
                throw new InvalidDataException("现有备份属于不同分支，已保留。请另存到新槽。");
            kind = current.Kind;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now <= _lastWrite) now = _lastWrite.AddTicks(1);
        var data = Encode(world, name, id, kind, now,havenFocus,lakeFocus,emberFocus);
        string temporary = Path.Combine(_directory, "." + NewId() + ".tmp");
        bool ownsTemp = false;
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                ownsTemp = true;
                output.Write(data);
                output.Flush(flushToDisk: true);
            }
            // 先读回临时文件并在独立世界校验全部历史，失败不会动现有主档。
            var stored = ReadBytes(temporary);
            if (!stored.AsSpan().SequenceEqual(data)) throw new IOException("写盘内容与目标不同，请另存。");
            var verified = Decode(stored, id, false);
            var slot = verified.Slot;
            if (slotId == null) File.Move(temporary, path, overwrite: false);
            else File.Replace(temporary, path, backup);
            ownsTemp = false;
            _lastWrite = now;
            _catalog[path] = VerifiedEntry.From(Convert.ToHexString(SHA256.HashData(stored)),verified);
            if (kind == "Auto")
            {
                // 新快照已提交。旧快照只在本次清理成功时移除，失败后下次快照会重新尝试。
                try { TrimSnapshots(id); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                           or InvalidDataException or System.Security.SecurityException)
                {
                    MaintenanceWarning = "新快照已保存。部分旧快照未能清理，下次自动重试。" + ex.Message;
                }
            }
            return slot;
        }
        finally
        {
            if (ownsTemp) File.Delete(temporary);
        }
    }

    private void TrimSnapshots(string newestId)
    {
        var obsolete = List().Where(s => s.Valid && s.Kind == "Auto" && !s.IsBackup && s.Id != newestId)
            .Skip(9);
        foreach (var slot in obsolete)
        {
            string path = PathFor(slot.Id);
            // 删除前再次核对完整内容，外部替换过、损坏或不兼容的文件均不参与轮换。
            if (!_catalog.TryGetValue(path, out var cache) || cache.Slot != slot
                || Convert.ToHexString(SHA256.HashData(ReadBytes(path))) != cache.Hash) continue;
            File.Delete(path);
            _catalog.TryRemove(path, out _);
        }
    }
}
