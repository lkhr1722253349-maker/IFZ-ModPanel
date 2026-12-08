using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

partial class ModPanel
{
    bool saveDeleting;

    static string SaveBridgePath
    {
        get { return Path.Combine(Plugins, SaveBridgeProtocol.PluginFolder, SaveBridgeProtocol.PluginFile); }
    }

    void PrepareSaveBridge()
    {
        if (!File.Exists(Path.Combine(Root, "Infection Free Zone.exe")) ||
            !File.Exists(Path.Combine(Root, "BepInEx", "core", "BepInEx.dll")) ||
            File.Exists(SaveBridgePath) || GameRunning())
            return;
        string directory = Path.GetDirectoryName(SaveBridgePath);
        RejectLinkedPath(Path.Combine(Root, "BepInEx"));
        RejectLinkedPath(Plugins);
        RejectLinkedPath(directory);
        Directory.CreateDirectory(directory);
        using (var bridge = Assembly.GetExecutingAssembly().GetManifestResourceStream(SaveBridgeProtocol.ResourceName))
        {
            if (bridge == null) throw new IOException("启动器缺少原生删档组件。");
            string pending = SaveBridgePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(pending, FileMode.CreateNew)) bridge.CopyTo(output);
                if (!File.Exists(SaveBridgePath)) File.Move(pending, SaveBridgePath);
            }
            finally { File.Delete(pending); }
        }
    }

    async void DeleteSelectedSave(DirectoryInfo item)
    {
        if (saveDeleting) return;
        saveDeleting = true;
        try
        {
            RejectLinkedPath(item.FullName);
            if (GameRunning())
            {
                if (!File.Exists(SaveBridgePath))
                    throw new InvalidOperationException("请退出游戏，再用面板启动一次以加载原生删档组件。");
                await RequestNativeSaveDeletion(item);
            }
            else
            {
                FileSystem.DeleteDirectory(item.FullName, UIOption.OnlyErrorDialogs,
                    RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            }

            if (!IsDisposed && !Directory.Exists(item.FullName)) RemoveSaveRow(item.FullName);
        }
        catch (Exception error)
        {
            if (!IsDisposed)
                MessageBox.Show(this, error.Message, "删除存档", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { saveDeleting = false; }
    }

    static async Task RequestNativeSaveDeletion(DirectoryInfo item)
    {
        string info = Path.Combine(item.FullName, "info.json");
        if (!File.Exists(info)) throw new IOException("此存档已变动，请重新打开存档页。");
        string bridge = Path.Combine(Path.GetDirectoryName(Saves), SaveBridgeProtocol.DirectoryName);
        RejectLinkedPath(bridge);
        Directory.CreateDirectory(bridge);
        string key = Path.Combine(bridge, Guid.NewGuid().ToString("N"));
        string ask = key + ".ask";
        string pending = key + ".tmp";
        string response = key + ".result";
        try
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(SaveBridgeProtocol.ExpirySeconds);
            File.WriteAllLines(pending, new[] { "1", deadline.Ticks.ToString(CultureInfo.InvariantCulture),
                File.GetLastWriteTimeUtc(info).Ticks.ToString(CultureInfo.InvariantCulture), item.Name });
            File.Move(pending, ask);

            while (DateTime.UtcNow < deadline.AddSeconds(2))
            {
                if (File.Exists(response))
                {
                    switch (File.ReadAllText(response))
                    {
                        case "deleted": return;
                        case "window": throw new InvalidOperationException("请在游戏内打开包含这份存档的加载游戏列表，再从面板删除。");
                        case "changed": throw new IOException("存档已变动，请重新打开存档页并核对。");
                        case "expired": throw new IOException("游戏处理请求超时，请重试。");
                        case "invalid": throw new IOException("保存目录或删档请求无效。");
                        default: throw new IOException("游戏未能删除这份存档。");
                    }
                }
                await Task.Delay(200);
            }
            throw new IOException("未收到游戏反馈，请查看存档是否仍在。首次使用请用面板重新启动游戏。");
        }
        finally
        {
            File.Delete(pending);
            File.Delete(ask);
            File.Delete(response);
        }
    }

    void RemoveSaveRow(string path)
    {
        if (selectedPage != 2 || content.Controls.Count == 0) return;
        var scroll = content.Controls[0] as ScrollableControl;
        if (scroll == null || scroll.Controls.Count == 0) return;
        var rows = scroll.Controls[0];
        Control match = null;
        foreach (Control row in rows.Controls)
            if (string.Equals(row.Tag as string, path, StringComparison.OrdinalIgnoreCase))
            { match = row; break; }
        if (match == null) return;
        var offset = scroll.AutoScrollPosition;
        match.Dispose();
        scroll.AutoScrollPosition = new System.Drawing.Point(-offset.X, -offset.Y);
    }
}
