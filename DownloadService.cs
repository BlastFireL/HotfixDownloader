using System.Buffers.Binary;
using System.Net.Http;
using System.Text.Json;
using System.Security.Cryptography;

namespace HotfixStudio.Core;

public enum ResourceKind { Asb, Design, Lua }
public record DownloadRequest(string AssetBundleUrl, string ExResourceUrl, string LuaUrl, string Platform, string OutputDirectory, bool Asb, bool Design, bool Lua, int Concurrency = 4);
public record DownloadItem(string Url, string RelativePath, long? Size = null, string? Md5 = null);
public record DownloadPlan(IReadOnlyList<DownloadItem> Items, string OutputDirectory);
public record DownloadProgress(int Completed, int Total, long BytesTransferred, string CurrentFile, int Skipped = 0);
public record DownloadResult(int Completed, int Skipped, long BytesTransferred);

public sealed class DownloadService
{
    private readonly Action<string> log;
    private readonly HttpClient http;
    private const int ManifestLimit = 32 * 1024 * 1024;
    private static readonly HttpClient SharedHttp = new() { Timeout = Timeout.InfiniteTimeSpan };
    public DownloadService(Action<string> log) : this(log, SharedHttp) { }
    public DownloadService(Action<string> log, HttpClient client) { this.log = log; http = client; }

    public async Task<DownloadPlan> BuildPlanAsync(DownloadRequest request, CancellationToken token)
    {
        if (request.Platform != "Windows" && request.Platform != "Android" && request.Platform != "iOS") throw new ArgumentException("Unsupported platform");
        var items = new List<DownloadItem>();
        string Root(string url) { var u = new Uri(url.TrimEnd('/')); if (u.Scheme is not ("http" or "https")) throw new ArgumentException("Resource URL must use HTTP or HTTPS"); return u.AbsoluteUri.TrimEnd('/') + "/client/" + request.Platform; }
        void Add(string url, string folder, long? size = null, byte[]? manifest = null) { var name = Uri.UnescapeDataString(new Uri(url).Segments.Last()); ValidateName(name); items.Add(new(url, folder + "/" + name, size, manifest is null ? null : Convert.ToHexString(MD5.HashData(manifest)))); }
        if (request.Asb && !string.IsNullOrWhiteSpace(request.AssetBundleUrl))
        {
            string root = Root(request.AssetBundleUrl), url = root + "/Archive/M_ArchiveV.bytes";
            var data = await Manifest(url, token); Add(url, "Asb", data.Length, data);
            string? baseAssets = null;
            foreach (var line in System.Text.Encoding.UTF8.GetString(data).Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var json = JsonDocument.Parse(line); var obj = json.RootElement;
                string Get(string key) => obj.EnumerateObject().FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase)).Value.ValueKind == JsonValueKind.String ? obj.EnumerateObject().First(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase)).Value.GetString()! : "";
                if (!Get("FileName").StartsWith("M_BlockV", StringComparison.Ordinal)) continue;
                if (Get("BaseAssetsDownloadUrl") is { Length: > 0 } next) { ValidateName(next); baseAssets = next; }
                string hash = Get("ContentHash"); ValidateHash(hash);
                string indexUrl = root + "/Block/BlockV_" + hash + ".bytes"; var index = await Manifest(indexUrl, token); Add(indexUrl, "Asb", index.Length, index);
                var reader = new Reader(index); reader.Skip(20); int count = reader.Le32(); reader.Skip(4); reader.Count(count, 24);
                for (int i = 0; i < count; i++)
                {
                    string blockHash = reader.Hash(true); var flags = reader.Bytes(4); int size = reader.Le32(); if (size < 0) throw new InvalidDataException("Negative block size");
                    string blockRoot = root;
                    if ((flags[2] >> 4) == 0 && baseAssets != null) blockRoot = Root(request.AssetBundleUrl.TrimEnd('/')[..(request.AssetBundleUrl.TrimEnd('/').LastIndexOf('/') + 1)] + baseAssets);
                    Add(blockRoot + "/Block/" + blockHash + ".block", "Asb", size);
                }
            }
        }
        foreach (var (enabled, baseUrl, prefix, folder) in new[] { (request.Design, request.ExResourceUrl, "Design", "DesignData"), (request.Lua, request.LuaUrl, "Lua", "Lua") })
        {
            if (!enabled || string.IsNullOrWhiteSpace(baseUrl)) continue;
            string root = Root(baseUrl), url = root + "/M_" + prefix + "V.bytes"; var data = await Manifest(url, token); Add(url, folder, data.Length);
            var header = new Reader(data); header.Skip(28); string hash = header.Hash(true);
            string indexUrl = root + "/" + prefix + "V_" + hash + ".bytes"; var index = await Manifest(indexUrl, token); Add(indexUrl, folder, index.Length);
            foreach (var entry in ParseIndex(index, prefix == "Design")) Add(root + "/" + (entry.Language == null ? "" : entry.Language + "/") + entry.Hash + ".bytes", folder, entry.Size);
        }
        var unique = items.DistinctBy(i => i.Url).ToList();
        if (unique.GroupBy(i => i.RelativePath, StringComparer.OrdinalIgnoreCase).Any(g => g.Select(i => i.Url).Distinct().Count() > 1)) throw new InvalidDataException("Two resource URLs use the same output filename");
        if (unique.Count == 0) throw new InvalidDataException("No resources found for the selected categories");
        log($"清单解析完成：{unique.Count} 个文件"); return new(unique, Path.GetFullPath(request.OutputDirectory));
    }

    private async Task<byte[]> Manifest(string url, CancellationToken token)
    {
        log("读取清单：" + url);
        using var response = await Request(url, token); response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > ManifestLimit) throw new InvalidDataException("Manifest exceeds 32 MB limit: " + url);
        using var stream = await response.Content.ReadAsStreamAsync(token); using var result = new MemoryStream(); var buffer = new byte[65536];
        int n; while ((n = await ReadWithTimeout(stream, buffer, token)) > 0) { if (result.Length + n > ManifestLimit) throw new InvalidDataException("Manifest exceeds 32 MB limit: " + url); await result.WriteAsync(buffer.AsMemory(0, n), token); }
        return result.ToArray();
    }

    public async Task<DownloadResult> DownloadAsync(DownloadPlan plan, int concurrency, IProgress<DownloadProgress> progress, CancellationToken token, bool skipExistingAsb = true)
    {
        if (concurrency is < 1 or > 256) throw new ArgumentOutOfRangeException(nameof(concurrency));
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(plan.OutputDirectory); int completed = 0, skipped = 0; long transferred = 0;
        long lastReport = Environment.TickCount64 - 150;
        void ReportBytes(string currentFile)
        {
            long now = Environment.TickCount64, previous = Volatile.Read(ref lastReport);
            if (now - previous >= 150 && Interlocked.CompareExchange(ref lastReport, now, previous) == previous)
                progress.Report(new(Volatile.Read(ref completed), plan.Items.Count, Volatile.Read(ref transferred), currentFile, Volatile.Read(ref skipped)));
        }
        string stampFile = Path.Combine(plan.OutputDirectory, ".hotfix-completed.json");
        Dictionary<string, Stamp> stamps;
        try { stamps = JsonSerializer.Deserialize<Dictionary<string, Stamp>>(await File.ReadAllTextAsync(stampFile, token)) ?? []; }
        catch (Exception ex) when (ex is IOException or JsonException) { stamps = []; }
        using var stampGate = new SemaphoreSlim(1, 1);
        await Parallel.ForEachAsync(plan.Items, new ParallelOptions { MaxDegreeOfParallelism = concurrency, CancellationToken = token }, async (item, ct) =>
        {
            string target = Path.GetFullPath(Path.Combine(plan.OutputDirectory, item.RelativePath)); string root = Path.GetFullPath(plan.OutputDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Output path escapes directory");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            bool isAsb = item.RelativePath.Replace('\\', '/').StartsWith("Asb/", StringComparison.OrdinalIgnoreCase);
            bool stamped = false;
            await stampGate.WaitAsync(ct);
            try
            {
                var file = new FileInfo(target);
                if ((!isAsb || skipExistingAsb) && stamps.TryGetValue(item.RelativePath, out var stamp) && stamp.Url == item.Url && file.Exists && file.Length == stamp.Length
                    && file.LastWriteTimeUtc.Ticks == stamp.ModifiedUtc && (item.Size == null || item.Size == file.Length))
                {
                    stamped = true;
                }
            }
            finally { stampGate.Release(); }
            bool reusable = stamped;
            if (stamped && item.Md5 is not null)
                reusable = await MatchesExistingAsync(item, target, ct);
            else if (!stamped && isAsb && skipExistingAsb && !File.Exists(target + ".aria2"))
                reusable = await MatchesExistingAsync(item, target, ct);
            if (reusable)
            {
                Interlocked.Increment(ref skipped);
                int done = Interlocked.Increment(ref completed);
                ReportBytes(item.RelativePath);
                if (done == plan.Items.Count) progress.Report(new(done, plan.Items.Count, Volatile.Read(ref transferred), item.RelativePath, Volatile.Read(ref skipped)));
                return;
            }
            string part = target + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        using var response = await Request(item.Url, ct); response.EnsureSuccessStatusCode();
                        using var source = await response.Content.ReadAsStreamAsync(ct); await using var destination = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true);
                        using var md5 = item.Md5 == null ? null : IncrementalHash.CreateHash(HashAlgorithmName.MD5);
                        long received = 0; byte[] buffer = new byte[65536]; int n;
                        while ((n = await ReadWithTimeout(source, buffer, ct)) > 0) { await destination.WriteAsync(buffer.AsMemory(0, n), ct); md5?.AppendData(buffer, 0, n); received += n; Interlocked.Add(ref transferred, n); ReportBytes(item.RelativePath); }
                        if (item.Size is long expected && expected != received) throw new InvalidDataException($"Size mismatch: {item.RelativePath}: expected {expected}, got {received}");
                        if (response.Content.Headers.ContentLength is long contentLength && received != contentLength) throw new InvalidDataException("Incomplete HTTP body");
                        if (md5 != null && !Convert.ToHexString(md5.GetHashAndReset()).Equals(item.Md5, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("MD5 mismatch: " + item.RelativePath);
                        await destination.DisposeAsync(); ct.ThrowIfCancellationRequested(); File.Move(part, target, true);
                        await stampGate.WaitAsync(ct);
                        try
                        {
                            var file = new FileInfo(target); stamps[item.RelativePath] = new(item.Url, file.Length, file.LastWriteTimeUtc.Ticks);
                            string temporary = stampFile + ".tmp"; await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(stamps), ct); File.Move(temporary, stampFile, true);
                        }
                        finally { stampGate.Release(); }
                        int done = Interlocked.Increment(ref completed); progress.Report(new(done, plan.Items.Count, Volatile.Read(ref transferred), item.RelativePath, Volatile.Read(ref skipped))); break;
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested && attempt < 3) { log($"重试 {item.RelativePath} ({attempt}/3)：{ex.Message}"); await Task.Delay(attempt * 300, ct); }
                }
            }
            finally { if (File.Exists(part)) File.Delete(part); }
        });
        log($"下载完成：跳过已有文件 {skipped:N0} 个，本次下载 {completed - skipped:N0} 个。");
        return new(completed, skipped, transferred);
    }

    private static async Task<bool> MatchesExistingAsync(DownloadItem item, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (item.Size is not long expected || expected < 0) return false;
        try
        {
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
            if (file.Length != expected) return false;
            if (item.Md5 is not null)
                return Convert.ToHexString(await MD5.HashDataAsync(file, token)).Equals(item.Md5, StringComparison.OrdinalIgnoreCase);
            // Hash-named ASB blocks can be adopted from another downloader by exact manifest length.
            // Mutable index names need the digest of the freshly fetched manifest, never length alone.
            string name = Path.GetFileName(path);
            return name.Length == 38 && name.EndsWith(".block", StringComparison.OrdinalIgnoreCase) && name[..32].All(Uri.IsHexDigit);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private record Entry(string Hash, long Size, string? Language);
    private record Stamp(string Url, long Length, long ModifiedUtc);
    private async Task<HttpResponseMessage> Request(string url, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try { return await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new TimeoutException("HTTP response timeout: " + url); }
    }
    private static async Task<int> ReadWithTimeout(Stream stream, byte[] buffer, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token); timeout.CancelAfter(TimeSpan.FromSeconds(45));
        try { return await stream.ReadAsync(buffer, timeout.Token); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new TimeoutException("HTTP transfer idle timeout"); }
    }
    private static List<Entry> ParseIndex(byte[] data, bool design)
    {
        try { return ParseIndexLayout(data, design, 8); }
        catch (InvalidDataException) { return ParseIndexLayout(data, design, 4); }
    }
    private static List<Entry> ParseIndexLayout(byte[] data, bool design, int nameWidth)
    {
        var reader = new Reader(data); reader.Skip(8); int count = reader.Be32(), dataCount = reader.Be32(); reader.Count(count, 32);
        if (count > 10000) throw new InvalidDataException("Too many index files");
        var visited = new HashSet<(int, int)>(); int budget = 200000;
        var pending = new Stack<(int Number, int Position, EntryNode? Node)>(); pending.Push((0, reader.Position, null));
        while (pending.TryPop(out var state))
        {
            var (number, position, node) = state;
            if (--budget < 0) throw new InvalidDataException("Index parsing complexity limit exceeded");
            if (number == count)
            {
                if (data.Length - position is not (>= 0 and <= 16)) continue;
                var result = new List<Entry>(); for (var current = node; current != null; current = current.Previous) result.Add(current.Value); result.Reverse(); return result;
            }
            if (!visited.Add((number, position))) continue;
            try
            {
                var r = new Reader(data, position); r.Skip(nameWidth); string hash = r.Hash(false); long size = r.Be64(); int entries = r.Be32(); r.Count(entries, nameWidth + 8);
                if (size < 0 || (design && entries > dataCount)) continue;
                long offset = 0; bool valid = true; for (int i = 0; i < entries; i++) { r.Skip(nameWidth); uint length = unchecked((uint)r.Be32()), actualOffset = unchecked((uint)r.Be32()); if (actualOffset != offset) valid = false; offset += length; }
                if (!valid || offset != size) continue;
                // Consume recognized language tags before accepting trailing padding.
                int preferredTags = design && r.Position + 4 <= data.Length && data[r.Position] == 0 && data[r.Position + 1] == 2
                    && System.Text.Encoding.ASCII.GetString(data, r.Position + 2, 2) is "en" or "cn" or "kr" or "jp" ? 4 : -1;
                foreach (int tags in (design ? Enumerable.Range(0, 9) : new[] { nameWidth == 8 ? 3 : 1 }).OrderByDescending(t => t == preferredTags ? -1 : t))
                {
                    if (r.Position + tags > data.Length) continue;
                    string? language = null;
                    for (int i = 0; i + 3 < tags; i++) if (data[r.Position + i] == 0 && data[r.Position + i + 1] == 2) { string s = System.Text.Encoding.ASCII.GetString(data, r.Position + i + 2, 2); if (s is "en" or "cn" or "kr" or "jp") language = s; break; }
                    pending.Push((number + 1, r.Position + tags, new(new(hash, size, language), node)));
                }
            }
            catch (InvalidDataException) { }
        }
        throw new InvalidDataException("Invalid resource index layout");
    }
    private record EntryNode(Entry Value, EntryNode? Previous);
    private static void ValidateName(string name) { if (string.IsNullOrEmpty(name) || name is "." or ".." || name.IndexOfAny(['/', '\\', ':', '\r', '\n']) >= 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new InvalidDataException("Unsafe filename"); }
    private static void ValidateHash(string hash) { if (hash.Length != 32 || hash.Any(c => !Uri.IsHexDigit(c))) throw new InvalidDataException("Invalid manifest hash"); }
    private sealed class Reader(byte[] data, int position = 0)
    {
        public int Position = position;
        public void Skip(int length) { if (length < 0 || Position > data.Length - length) throw new InvalidDataException("Truncated manifest"); Position += length; }
        public byte[] Bytes(int length) { int p = Position; Skip(length); return data[p..Position]; }
        public int Le32() => BinaryPrimitives.ReadInt32LittleEndian(Bytes(4));
        public int Be32() => BinaryPrimitives.ReadInt32BigEndian(Bytes(4));
        public long Be64() => BinaryPrimitives.ReadInt64BigEndian(Bytes(8));
        public void Count(int count, int minimumSize) { if (count < 0 || count > (data.Length - Position) / minimumSize) throw new InvalidDataException("Invalid manifest entry count"); }
        public string Hash(bool reverseWords) { byte[] hash = Bytes(16); if (reverseWords) for (int i = 0; i < 16; i += 4) Array.Reverse(hash, i, 4); return Convert.ToHexString(hash).ToLowerInvariant(); }
    }
}
