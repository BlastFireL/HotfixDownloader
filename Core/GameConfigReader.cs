using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace StarRailHotfix;

internal static class GameConfigReader
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static GameConfig Read(string gameDirectory, Func<string, string>? translate = null)
    {
        string streamingAssets = Path.Combine(gameDirectory, "StarRail_Data", "StreamingAssets");
        byte[] binaryVersion = File.ReadAllBytes(Path.Combine(streamingAssets, "BinaryVersion.bytes"));
        byte[] clientConfig = File.ReadAllBytes(Path.Combine(streamingAssets, "ClientConfig.bytes"));
        var (version, seed) = ReadVersion(binaryVersion, translate);

        int end = clientConfig.Length;
        while (end > 0 && clientConfig[end - 1] == 0) end--;
        if (end == 0) throw new InvalidDataException(Translate(translate, "ClientConfig.bytes 为空。"));
        int start = end - 1;
        while (start >= 0 && clientConfig[start] != 0) start--;
        int lengthOffset = start + 1;
        if (lengthOffset >= end || clientConfig[lengthOffset] > end - lengthOffset - 1)
            throw new InvalidDataException(Translate(translate, "游戏配置字符串长度损坏。"));
        string dispatch = StrictUtf8.GetString(clientConfig, lengthOffset + 1, clientConfig[lengthOffset]);
        HotfixClient.ValidateUrl(dispatch, translate);
        return new GameConfig(dispatch, version, seed);
    }

    internal static (string Version, string Seed) ReadVersion(byte[] data, Func<string, string>? translate = null)
    {
        if (!TryReadString(data, 0, out string branch, out int headerEnd))
            throw new InvalidDataException(Translate(translate, "BinaryVersion.bytes 的分支名称损坏或不完整。"));

        // Strings use a big-endian UInt16 byte length. The numeric header between
        // the branch and build records is not a zero-delimited section: a build
        // revision above 0x00ffffff removes the old apparent nine-zero separator.
        // Locate adjacent seed/build strings instead of depending on those bytes.
        var buildPattern = new Regex(@"^\d{8}-\d{4}-" + Regex.Escape(branch)
            + @"-\d+-(?<version>[^\s-]+)-.+$", RegexOptions.CultureInvariant);
        for (int offset = headerEnd; offset <= data.Length - 4; offset++)
        {
            if (!TryReadString(data, offset, out string seed, out int next)
                || !seed.All(Uri.IsHexDigit)
                || !TryReadString(data, next, out string build, out _)) continue;
            Match match = buildPattern.Match(build);
            if (match.Success) return (match.Groups["version"].Value, seed);
        }
        throw new InvalidDataException(Translate(translate, $"BinaryVersion.bytes 中找不到分支 {branch} 的版本与 Dispatch Seed。"));
    }

    private static string Translate(Func<string, string>? translate, string message) => translate?.Invoke(message) ?? message;

    private static bool TryReadString(byte[] data, int offset, out string value, out int next)
    {
        value = "";
        next = offset;
        if (offset < 0 || offset > data.Length - 2) return false;
        int length = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset, 2));
        if (length == 0 || length > data.Length - offset - 2) return false;
        try { value = StrictUtf8.GetString(data, offset + 2, length); }
        catch (DecoderFallbackException) { return false; }
        if (value.Any(char.IsControl)) return false;
        next = offset + 2 + length;
        return true;
    }
}
