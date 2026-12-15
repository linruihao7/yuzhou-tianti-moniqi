using System.Buffers;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cosmos.Core;

/// <summary>槽位 Id 不变，每次成功写入产生新的 RevisionId。父档同时标记来源槽和来源修订。</summary>
public sealed record SaveSlot
{
    public int Format { get; init; }
    public string Rules { get; init; } = "";
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? HavenFocus { get; init; }
    public string? LakeFocus { get; init; }
    public string? EmberFocus { get; init; }
    public string Kind { get; init; } = "";
    public string RevisionId { get; init; } = "";
    public string BranchId { get; init; } = "";
    public string ParentId { get; init; } = "";
    public string ParentRevisionId { get; init; } = "";
    public bool IsBackup { get; init; }
    public DateTimeOffset SavedAt { get; init; }
    public int Seed { get; init; }
    public long Seconds { get; init; }
    public long NextCommandId { get; init; }
    public long SocietyStart { get; init; }
    public long SocialEpoch { get; init; }
    public bool Geological => SocialEpoch < 0;
    public int SettledYears { get; init; }
    public int Year => SettledYears + 1;
    public int Day => (int)((Seconds - Math.Max(0, SocialEpoch)) / World.DaySeconds % 365) + 1;
    public bool Paused { get; init; }
    public double OpeningRadius { get; init; } = 1;
    public string Error { get; init; } = "";
    public bool Valid => Error.Length == 0;
}

public sealed partial class SaveStore
{
    public const int FormatVersion = 4;
    public const int EcologyFormat = 5;
    public const int FrontierFormat = 6;
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private sealed record DiskSave(int FormatVersion, string RuleVersion, int Seed, string Id,
        string Name, string Kind, string RevisionId, string BranchId, string ParentId,
        string ParentRevisionId, DateTimeOffset SavedAt, JsonElement State, string Checksum)
    {
        // Presentation metadata is covered by the file checksum but never
        // participates in simulation replay, the name, or the world digest.
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public string? HavenFocus { get; init; }
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public string? LakeFocus { get; init; }
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public string? EmberFocus { get; init; }
    }

    private static bool ValidEmberFocus(World world,string focus)
    {
        if(world.Ember is not {} program || focus.Length>100 || !focus.StartsWith("重光 ",StringComparison.Ordinal))return false;
        var fields=focus[3..].Split(' ');
        if(fields.Length!=9)return false;
        Span<int> values=stackalloc int[9];
        for(int i=0;i<values.Length;i++)
            if(!int.TryParse(fields[i],System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture,out values[i]))return false;
        // View, part, permanent array index, yaw, pitch, zoom, normalized
        // pan and page. Camera values are in thousandths, independent of DPI.
        if(values[0] is <0 or >4 || values[2] is <0 or >=10000 || values[3] is <-6300 or >6300 ||
            values[4] is <-1571 or >1571 || values[5] is <250 or >4000 || values[6] is <-380 or >380 ||
            values[7] is <-380 or >380 || values[8] is <0 or >7)return false;
        // Match the address at this tick, including a retired hull or ruined
        // dock. A future colony or a collector outside the ledger is invalid.
        int index=values[2];
        return values[1] switch
        {
            0 or 9 or 12=>index==0,
            1=>index<3,
            2=>index<program.Collectors.Count && program.Collectors[index].Index==index,
            3=>index<program.Builders.Count && program.Builders[index].Id!=0,
            4 or 10=>index==0 && program.Dock.Built>0,
            5=>index<program.Relays.Count && program.Relays[index].Built>0,
            6=>index==0?program.Scout!=null:index==1 && program.ThirdScout!=null,
            7=>index==0?program.Ark!=null:index==1 && program.Evacuees!=null,
            8=>index==0 && program.Founded>0,
            11=>index==0?program.Freighter!=null:index<=program.Flights.Count &&
                program.Flights[index-1].Kind is EmberTrip.Freight or EmberTrip.Supply,
            13=>index==0 && program.Return!=null,
            _=>false
        };
    }

    private static bool ValidLakeFocus(World world,string focus)
    {
        if(world.Lake==null || focus.Length>80 || !focus.StartsWith("湖岸 ",StringComparison.Ordinal))return false;
        var fields=focus[3..].Split(' ');
        if(fields.Length!=7)return false;
        Span<int> values=stackalloc int[7];
        for(int i=0;i<values.Length;i++)
            if(!int.TryParse(fields[i],System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture,out values[i]))return false;
        // View, part, segment, page and three camera coordinates in thousandths.
        return values[0] is >=0 and <=3 && values[1] is >=0 and <=11 && values[2] is >=0 and <=127 &&
            values[3] is >=0 and <=5 && values[4] is >=-6300 and <=6300 &&
            values[5] is >=-1520 and <=1520 && values[6] is >=350 and <=4000;
    }

    private static bool ValidHavenFocus(World world,string focus)
    {
        if(world.Haven==null || focus.Length>100 || !focus.StartsWith("旋城 ",StringComparison.Ordinal))return false;
        var fields=focus[3..].Split(' ');
        if(fields.Length!=8)return false;
        Span<int> values=stackalloc int[8];
        for(int i=0;i<values.Length;i++)
            if(!int.TryParse(fields[i],System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out values[i]))return false;
        return world.Haven.Person(values[0])!=null && (values[1]==0 || world.Haven.Flight(values[1])!=null) &&
            values[5]<=1 && values[7]<world.Haven.Sites.Count;
    }

    /// <summary>对完整 JSON 做 SHA-256。对象顺序保持不变，Checksum 值置空，忽略排版空白。</summary>
    public static string CalculateChecksum(JsonElement root) => WriteCanonical(root, 0, out _);

    // Keep the canonical State slice already generated by the checksum pass.
    // The replay below still checks the full snapshot, including old formats.
    private static string WriteCanonical(JsonElement root, int length, out ReadOnlyMemory<byte> state)
    {
        var buffer = new ArrayBufferWriter<byte>(Math.Min(length, 64 * 1024 * 1024) + 4096);
        int start = 0, size = 0;
        using (var writer = new Utf8JsonWriter(buffer, new() { Encoder = Json.Encoder }))
        {
            writer.WriteStartObject();
            foreach (var property in root.EnumerateObject())
            {
                if (property.NameEquals("Checksum")) writer.WriteString("Checksum", "");
                else if (property.NameEquals("State"))
                {
                    writer.WritePropertyName("State");
                    start = checked((int)(writer.BytesCommitted + writer.BytesPending));
                    property.Value.WriteTo(writer);
                    size = checked((int)(writer.BytesCommitted + writer.BytesPending - start));
                }
                else property.WriteTo(writer);
            }
            writer.WriteEndObject();
        }
        state = buffer.WrittenMemory.Slice(start, size);
        return Convert.ToHexString(SHA256.HashData(buffer.WrittenSpan));
    }

    private static byte[] Encode(World world, string name, string id, string kind, DateTimeOffset now,
        string? havenFocus, string? lakeFocus,string? emberFocus)
    {
        var data = new DiskSave(world.HasCouncil ? Chapter.Format(world.Phase) : world.Settings.Frontier ? FrontierFormat : world.Settings.Ecological ? EcologyFormat : FormatVersion,
            world.HasCouncil ? world.Rules : world.Settings.Frontier ? World.FrontierRules : world.Settings.Ecological ? World.EcologyRules : World.RuleVersion, world.Seed, id, name, kind, NewId(),
            world.BranchId, world.ParentId, world.ParentRevisionId, now,
            JsonSerializer.SerializeToElement(world.Capture(), Json), "") { HavenFocus=havenFocus, LakeFocus=lakeFocus, EmberFocus=emberFocus };
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data, Json)));
        return JsonSerializer.SerializeToUtf8Bytes(data with { Checksum = hash }, Json);
    }

    private static (SaveSlot Slot, World World) Decode(byte[] bytes, string id, bool backup)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            int format = root.GetProperty("FormatVersion").GetInt32();
            string rules = root.GetProperty("RuleVersion").GetString() ?? throw new InvalidDataException("缺少存档规则版本。");
            if (!(format == FormatVersion && rules is World.RuleVersion or World.PreviousRules) &&
                !(format == EcologyFormat && rules == World.EcologyRules) &&
                !(format == FrontierFormat && rules == World.FrontierRules) && !Chapter.Matches(format,rules))
            {
                string? version = rules switch
                {
                    "M4.1" => "0.4.0", "M5.1" => "0.5.0", "M6.1" => "0.6.0", "M7.1" => "0.9.8",
                    "V1.0" => "0.9.18", "R1.0" => "0.9.20", "R1.1" => "0.9.21", "S1.0" => "0.10.0",
                    "S1.1" => "0.10.1", "S2.0" => "0.11.0", "S3.0" => "0.12.0", "S4.0" => "0.13.0",
                    "S5.0" => "0.14.0", "S6.0" => "0.15.0", "S7.0" => "0.16.0",
                    _ => null
                };
                string advice = version == null ? "请使用原版本对应构建。" : $"请用白湾寒潮 {version} 打开，原档已保留。";
                throw new InvalidDataException($"存档版本不兼容。原档格式 {format}、规则 {rules}。{advice}当前 {World.BuildVersion} 支持扩展格式 7 至 {Chapter.Format(World.ReleaseChapter)}，以及格式 {FrontierFormat}、规则 {World.FrontierRules}，格式 {EcologyFormat}、规则 {World.EcologyRules} 及格式 {FormatVersion}、规则 {World.RuleVersion}。");
            }

            // 13 个字段全部必需，格式 19、20、21 起分别支持旋城、湖岸和重光。只接受一个焦点。
            // State 由本次 JsonDocument 持有，避免为读头再次解析、复制数十 MB 的历史。
            string Text(string key) => root.GetProperty(key).GetString() ?? throw new InvalidDataException("存档头存在空字段。");
            string? focus=format>=19 && root.TryGetProperty("HavenFocus",out _)?Text("HavenFocus"):null;
            string? lake=format>=20 && root.TryGetProperty("LakeFocus",out _)?Text("LakeFocus"):null;
            string? ember=format>=21 && root.TryGetProperty("EmberFocus",out _)?Text("EmberFocus"):null;
            int selected=(focus==null?0:1)+(lake==null?0:1)+(ember==null?0:1);
            if (selected>1 || root.EnumerateObject().Count()!=13+selected)
                throw new InvalidDataException("存档头字段缺失、重复或未知，原档已保留。");
            var file = new DiskSave(format, rules, root.GetProperty("Seed").GetInt32(), Text("Id"),
                Text("Name"), Text("Kind"), Text("RevisionId"), Text("BranchId"), Text("ParentId"),
                Text("ParentRevisionId"), root.GetProperty("SavedAt").GetDateTimeOffset(),
                root.GetProperty("State"), Text("Checksum"));
            if (file.Checksum.Length != 64 || file.Checksum != WriteCanonical(root, bytes.Length, out var canonical))
                throw new InvalidDataException("存档完整性校验失败，原档已保留。请尝试上一份有效备份。");
            if (!IsId(file.Id) || file.Id != id || !IsId(file.RevisionId) || !IsId(file.BranchId)
                || file.Kind is not ("Manual" or "Auto" or "Branch") || !IsName(file.Name)
                || file.SavedAt == default || file.ParentId == id || file.ParentRevisionId == file.RevisionId
                || !(file.ParentId == "" && file.ParentRevisionId == ""
                     || IsId(file.ParentId) && IsId(file.ParentRevisionId))
                || file.Kind == "Branch" && file.ParentId == "")
                throw new InvalidDataException("存档头中的名称、档号或分支来源无效。");
            var world = Restore(file, canonical);
            if(focus!=null && !ValidHavenFocus(world,focus))
                throw new InvalidDataException("旋城观察目标与家谱或航次不符。原档已保留。");
            if(lake!=null && !ValidLakeFocus(world,lake))
                throw new InvalidDataException("湖岸观察目标或视角无效。原档已保留。");
            if(ember!=null && !ValidEmberFocus(world,ember))
                throw new InvalidDataException("重光观察目标或视角无效。原档已保留。");
            var slot = new SaveSlot
            {
                Format = format, Rules = rules, Id = file.Id, Name = file.Name, Kind = file.Kind, RevisionId = file.RevisionId,
                ParentId = file.ParentId, ParentRevisionId = file.ParentRevisionId, BranchId = file.BranchId,
                SavedAt = file.SavedAt, Seed = file.Seed, Seconds = world.Seconds, IsBackup = backup,
                SocietyStart = world.SocietyStart, SocialEpoch = world.SocialEpoch, SettledYears = world.Reports.Count,
                Paused = world.Paused, OpeningRadius = world.OpeningRadius, NextCommandId = world.NextCommandId,
                HavenFocus=focus, LakeFocus=lake, EmberFocus=ember
            };
            return (slot, world);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException
                                   or ArgumentException or OverflowException or FormatException)
        {
            throw new InvalidDataException("存档不完整或数值无效，原文件已保留。可尝试读取备份。", ex);
        }
    }

    private static World Restore(DiskSave file, ReadOnlyMemory<byte> canonical)
    {
        var state = file.State;
        var settings = state.GetProperty("Settings").Deserialize<CivSettings>(Json)
            ?? throw new InvalidDataException("存档缺失初始文明参数。");
        long seconds = state.GetProperty("Seconds").GetInt64();
        var reports = state.GetProperty("Reports");
        int years = reports.GetArrayLength();
        var chapter=settings.History;
        if ((chapter==null)!=(file.FormatVersion<=FrontierFormat) ||
            (chapter!=null && (chapter.Number!=file.FormatVersion-4 || chapter.AfterYears>years)) ||
            settings.Frontier != (file.FormatVersion>=FrontierFormat) || settings.FrontierYears > years ||
            settings.Ecological != (file.FormatVersion>=EcologyFormat) || settings.LegacyYears > years)
            throw new InvalidDataException("生态起算年或规则标记与存档不符。原文件已保留。");
        double radius = state.GetProperty("OpeningRadius").GetDouble();
        long epoch = state.GetProperty("SocietyStart").GetInt64();
        long social = state.GetProperty("SocialEpoch").GetInt64();
        if (seconds < 0 || seconds >= (long)int.MaxValue * World.YearSeconds || epoch < -1 || epoch > seconds || (!settings.Primordial && epoch != 0)
            || social < -1 || social > seconds || (epoch < 0 && (social >= 0 || years > 0))
            || (social >= 0 && (social < epoch || (seconds - social) / World.YearSeconds != years)) || radius is < .45 or > 2
            || state.GetProperty("AnnualDigests").GetArrayLength() != years
            || reports.EnumerateArray().Any(r => r.ValueKind != JsonValueKind.Object))
            throw new InvalidDataException("存档时钟、年报数量或开局轨道有误。");

        var events = state.GetProperty("Events").Deserialize<WorldEvent[]>(Json)
            ?? throw new InvalidDataException("存档缺少指令与天象记录。");
        long prior = 0, command = 1;
        for (int i = 0; i < events.Length; i++)
        {
            var e = events[i];
            if (e is null || e.Id != i + 1L || e.Seconds < prior || e.Seconds > seconds
                || (e.Kind == "Natural" ? e.CommandId != null : e.CommandId != command++))
                throw new InvalidDataException("事件时刻倒退、指令重复或编号缺失。");
            prior = e.Seconds;
        }
        if (state.GetProperty("Scheduler").GetProperty("NextCommandId").GetInt64() != command)
            throw new InvalidDataException("下一条指令编号与历史不一致。");

        // 包括在途与待议消息在内的演化可由种子和命令流唯一重建。只返回重建的独立对象，不复用磁盘上的
        // 可变集合。回算校验包括同秒操作顺序、历年因果、寒潮滞回、口述衰减和本年已入账赠粮。
        World Replay(bool legacy)
        {
            var copy = Timeline.ReplayWithRules(file.Seed, settings, events, seconds, long.MaxValue, epoch, years, legacy);
            copy.SetMetadata(file.BranchId, file.ParentId, file.ParentRevisionId, radius);
            copy.Paused = state.GetProperty("Paused").GetBoolean();
            return copy;
        }
        bool old = file.RuleVersion == World.PreviousRules;
        var world = Replay(old);
        if (state.GetProperty("Digest").GetString() != world.Digest() ||
            !(old ? canonical.Span.SequenceEqual(PreviousSnapshot(world)) : MatchesSnapshot(world, canonical)))
            throw new InvalidDataException("快照与历史重演结果不符，无法验证人口、粮食、时钟或事件引用。原档已保留。");
        if (!old) return world;

        // Only the exact, verified M7.1 history can be used for migration. Re-run
        // in a separate current world so no legacy state affects the next year.
        var upgraded = Replay(false);
        if (!canonical.Span.SequenceEqual(PreviousSnapshot(upgraded, state)))
            throw new InvalidDataException("新版经济规则会改变这份历史。请用 0.9.8 打开，原档已保留。");
        return upgraded;
    }

    // Compare the independent replay as UTF-8 blocks, not a second copy of the
    // entire save. The serializer uses a small reusable buffer for a Stream.
    private static bool MatchesSnapshot(World world, ReadOnlyMemory<byte> canonical)
    {
        using var check = new SnapshotCheck(canonical);
        JsonSerializer.Serialize(check, world.Capture(), Json);
        return check.Complete;
    }

    private sealed class SnapshotCheck(ReadOnlyMemory<byte> source) : Stream
    {
        private int _offset;
        public bool Complete => _offset == source.Length;
        public override void Write(ReadOnlySpan<byte> data)
        {
            if (_offset < 0) return;
            _offset = source.Span[_offset..].StartsWith(data) ? _offset + data.Length : -1;
        }
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Flush() { }
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override bool CanRead => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    // Write a reconstructed world in the M7.1 shape. The first pass compares
    // every old byte, including every annual digest. The second pass compares
    // all shared fields under the old, already verified version-specific hashes.
    private static byte[] PreviousSnapshot(World world, JsonElement? verified = null)
    {
        var snapshot = JsonSerializer.SerializeToElement(world.Capture(), Json);
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes, new() { Encoder = Json.Encoder }))
        {
            writer.WriteStartObject();
            foreach (var field in snapshot.EnumerateObject())
            {
                if (field.NameEquals("IndustryState")) continue;
                if (verified is { } old && (field.NameEquals("Digest") || field.NameEquals("AnnualDigests")))
                {
                    writer.WritePropertyName(field.Name);
                    old.GetProperty(field.Name).WriteTo(writer);
                }
                else field.WriteTo(writer);
            }
            writer.WriteEndObject();
        }
        return bytes.ToArray();
    }
}
