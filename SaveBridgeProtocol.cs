using System;
using System.Globalization;
using System.IO;

internal static class SaveBridgeProtocol
{
    public const string DirectoryName = "IFZModHubBridge";
    public const string PluginFolder = "IFZSaveBridge";
    public const string PluginFile = "IFZSaveBridge.dll";
    public const string ResourceName = "IFZSaveBridge.dll";
    public const int ExpirySeconds = 8;

    public static bool IsRequest(string path)
    {
        Guid id;
        return Path.GetExtension(path) == ".ask" &&
            Guid.TryParseExact(Path.GetFileNameWithoutExtension(path), "N", out id);
    }

    public static string ProcessRequest(string request, string saves, Func<string, bool> visible, Action<string> remove)
    {
        if (new FileInfo(request).Length > 1024) return "invalid";
        string[] fields = File.ReadAllLines(request);
        long expiration;
        long stamp;
        if (fields.Length != 4 || fields[0] != "1" ||
            !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out expiration) ||
            !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out stamp))
            return "invalid";
        long now = DateTime.UtcNow.Ticks;
        if (expiration < now || expiration > now + TimeSpan.FromSeconds(ExpirySeconds + 2).Ticks) return "expired";

        string name = fields[3];
        if (name.Length == 0 || name == "." || name == ".." || Path.GetFileName(name) != name ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return "invalid";
        string root = Path.GetFullPath(saves);
        string target = Path.GetFullPath(Path.Combine(root, name));
        if (!string.Equals(Path.GetDirectoryName(target), root, StringComparison.OrdinalIgnoreCase))
            return "invalid";
        string info = Path.Combine(target, "info.json");
        if (!File.Exists(info) || File.GetLastWriteTimeUtc(info).Ticks != stamp) return "changed";
        if (HasLinkedItem(root, target)) return "invalid";
        if (!visible(target)) return "window";
        remove(target);
        return Directory.Exists(target) ? "failed" : "deleted";
    }

    static bool HasLinkedItem(string root, string directory)
    {
        if (IsLink(root) || IsLink(directory)) return true;
        var folders = new System.Collections.Generic.Stack<string>();
        folders.Push(directory);
        while (folders.Count > 0)
            foreach (string item in Directory.EnumerateFileSystemEntries(folders.Pop()))
            {
                FileAttributes attributes = File.GetAttributes(item);
                if ((attributes & FileAttributes.ReparsePoint) != 0) return true;
                if ((attributes & FileAttributes.Directory) != 0) folders.Push(item);
            }
        return false;
    }

    static bool IsLink(string item)
    {
        return (File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0;
    }
}
