using System.Buffers.Binary;
using System.Text;
using StarRailHotfix;
using HotfixStudio.Core;

// Construct representative records in memory; no client files are distributed.
byte[] beta = VersionRecord(17099110, "4.7.51", "testseed", legacy: false);
// The actual seed must be hexadecimal, just as it is in BinaryVersion.
byte[] current = VersionRecord(17099110, "4.7.51", "0123456789", legacy: false);
Check(!ContainsNineZeros(current), "new numeric header has no old nine-zero delimiter");
Check(GameConfigReader.ReadVersion(current) == ("CNBETAWin4.7.51", "0123456789"), "4.7.51 numeric header");
byte[] legacy = VersionRecord(16695325, "4.6.51", "abcdef0123", legacy: true);
Check(GameConfigReader.ReadVersion(legacy) == ("CNBETAWin4.6.51", "abcdef0123"), "legacy numeric header");
ExpectInvalid(beta, "non-hexadecimal seed");
ExpectInvalid(current[..^10], "truncated version record");

string? gameDirectory = Option("--game");
if (args.Contains("--online") && gameDirectory is null)
    throw new ArgumentException("--online requires --game <client-directory>");
if (gameDirectory is not null)
{
    var config = GameConfigReader.Read(gameDirectory);
    Console.WriteLine($"Client: {config.Version}; Seed: {config.Seed}; Dispatch: {config.Dispatch}");
    if (args.Contains("--online"))
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var client = new HotfixClient(Console.WriteLine);
        var regions = await client.QueryRegionsAsync(config.Dispatch, config.Version, timeout.Token);
        Console.WriteLine("Regions: " + string.Join(", ", regions.Select(r => r.Name)));
        var hotfix = await client.FetchAsync(regions[0], config.Version, config.Seed, timeout.Token);
        string verification = Path.GetFullPath(Option("--out") ?? Path.Combine("artifacts", "verification"));
        Directory.CreateDirectory(verification);
        await File.WriteAllTextAsync(Path.Combine(verification, "hotfix.json"), hotfix.ToJson());
        var downloader = new DownloadService(Console.WriteLine);
        var plan = await downloader.BuildPlanAsync(new(hotfix.assetBundleUrl, hotfix.exResourceUrl,
            hotfix.luaUrl, "Windows", Path.Combine(verification, "sample-download"), true, true, true), timeout.Token);
        Console.WriteLine("PLAN: " + plan.Items.Count + " files; " + string.Join(", ", plan.Items
            .GroupBy(i => i.RelativePath.Split('/')[0]).Select(g => g.Key + "=" + g.Count())));
        var sample = plan.Items.First(i => i.RelativePath.EndsWith(".block", StringComparison.OrdinalIgnoreCase)
            && i.Size is > 0 and < 1048576);
        await downloader.DownloadAsync(new([sample], plan.OutputDirectory), 1,
            new Progress<DownloadProgress>(), timeout.Token);
        Check(new FileInfo(Path.Combine(plan.OutputDirectory, sample.RelativePath)).Length == sample.Size,
            "small ASB sample download");
    }
}

string? Option(string flag)
{
    int index = Array.IndexOf(args, flag);
    if (index < 0) return null;
    if (index + 1 >= args.Length || args[index + 1].StartsWith("--"))
        throw new ArgumentException($"{flag} requires a value");
    return args[index + 1];
}

static byte[] VersionRecord(uint revision, string version, string seed, bool legacy)
{
    using var stream = new MemoryStream();
    WriteString(stream, "BetaLive");
    WriteNumber(stream, revision);
    foreach (uint part in version.Split('.').Select(uint.Parse)) WriteNumber(stream, part);
    for (int i = 0; i < 5; i++)
    {
        stream.Write(new byte[8]);
        WriteNumber(stream, legacy ? 16695325U : revision);
    }
    WriteString(stream, "20261106-0428");
    WriteString(stream, "BETA");
    WriteString(stream, "StartAsset");
    WriteString(stream, "StartDesignData");
    WriteString(stream, seed);
    WriteString(stream, $"20261106-0428-BetaLive-{revision}-CNBETAWin{version}-CnCb");
    return stream.ToArray();
}
static void WriteNumber(Stream stream, uint number)
{
    Span<byte> data = stackalloc byte[4];
    BinaryPrimitives.WriteUInt32BigEndian(data, number);
    stream.Write(data);
}
static void WriteString(Stream stream, string text)
{
    byte[] bytes = Encoding.UTF8.GetBytes(text);
    Span<byte> length = stackalloc byte[2];
    BinaryPrimitives.WriteUInt16BigEndian(length, checked((ushort)bytes.Length));
    stream.Write(length);
    stream.Write(bytes);
}
static bool ContainsNineZeros(byte[] data)
{
    int count = 0;
    foreach (byte value in data)
    {
        count = value == 0 ? count + 1 : 0;
        if (count == 9) return true;
    }
    return false;
}
static void ExpectInvalid(byte[] data, string name)
{
    try { GameConfigReader.ReadVersion(data); }
    catch (InvalidDataException) { Console.WriteLine("PASS: " + name); return; }
    throw new Exception("Expected a read error: " + name);
}
static void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    Console.WriteLine("PASS: " + name);
}
