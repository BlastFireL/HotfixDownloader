using System.Text;
using HotfixStudio.Core;

namespace HotfixStudio;

internal static class ResourceListExport
{
    // Match the download queue exactly: one basename per item, including its manifest files.
    internal static async Task WriteAsync(DownloadPlan plan, string path, CancellationToken token)
    {
        string fullPath = Path.GetFullPath(path);
        string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var names = plan.Items.Select(item => Path.GetFileName(item.RelativePath.Replace('\\', '/')));
            await File.WriteAllLinesAsync(temporary, names, new UTF8Encoding(false), token);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
