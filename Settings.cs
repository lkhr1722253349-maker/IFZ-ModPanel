using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

partial class ModPanel
{
    void ShowSettings()
    {
        SelectPage(3);
        var rows = Rows("设置");
        AddSettingLink(rows, "启动器发布", ReleaseUrl);
        AddSettingLink(rows, "社区模组仓库", "https://github.com/" + CommunityRepo);
        var card = new MaterialRow { ColumnCount = 1, Dock = DockStyle.Top, Height = UiPixels(98),
            Padding = new Padding(UiPixels(10), UiPixels(7), UiPixels(10), UiPixels(7)),
            Margin = new Padding(0, UiPixels(9), 0, 0), BackColor = Surface, Fill = Rail };
        card.Controls.Add(new Label { Text = "将面板和已启用、已停用的 MOD 移入回收站。",
            Dock = DockStyle.Fill, ForeColor = Color.Gainsboro, BackColor = Rail,
            Height = UiPixels(31), Padding = new Padding(UiPixels(8), 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var uninstall = ConfirmButton("卸载 IFZ Mod Hub 与已安装的 MOD", "确认卸载 IFZ Mod Hub 与已安装的 MOD", StartUninstall);
        uninstall.Dock = DockStyle.Fill;
        uninstall.Height = UiPixels(39);
        uninstall.Margin = new Padding(0, UiPixels(3), 0, UiPixels(3));
        card.Controls.Add(uninstall, 0, 1);
        rows.Controls.Add(card);
    }

    void AddSettingLink(TableLayoutPanel rows, string title, string url)
    {
        var row = new MaterialRow { ColumnCount = 1, Dock = DockStyle.Top, Height = UiPixels(75),
            Padding = new Padding(UiPixels(11), UiPixels(5), UiPixels(11), UiPixels(5)),
            Margin = new Padding(0, 0, 0, UiPixels(7)), BackColor = Surface, Fill = Rail };
        row.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Height = UiPixels(26),
            BackColor = Rail, ForeColor = ForeColor, Padding = new Padding(UiPixels(7), 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        var link = Button(url, delegate { Process.Start(url); });
        link.Dock = DockStyle.Fill;
        link.Height = UiPixels(28);
        link.TextAlign = ContentAlignment.MiddleLeft;
        link.Padding = new Padding(UiPixels(6), 0, 0, 0);
        link.ForeColor = Accent;
        link.FlatAppearance.BorderSize = 0;
        link.AccessibleName = title + " " + url;
        row.Controls.Add(link, 0, 1);
        rows.Controls.Add(row);
    }

    static void RecycleFile(string path)
    {
        if (!File.Exists(path)) return;
        RejectLinkedPath(path);
        FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
    }

    static bool IsHubFilename(string name)
    {
        return name.Equals("IFZModHub.exe", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("MOD面板.exe", StringComparison.OrdinalIgnoreCase);
    }

    void StartUninstall()
    {
        RequireClosed();
        if (communityInstalling) throw new InvalidOperationException("请等待当前 MOD 安装完成。");
        string target = Application.ExecutablePath;
        if (!IsHubFilename(Path.GetFileName(target)) || !File.Exists(Path.Combine(Root, "Infection Free Zone.exe")))
            throw new InvalidOperationException("请从游戏目录运行面板后卸载。");
        RunAfterClose("--uninstall", NewHelperDirectory(), null);
    }

    static IEnumerable<string> UninstallablePlugins(string dir)
    {
        if (!Directory.Exists(dir)) yield break;
        RejectLinkedPath(dir);
        foreach (string file in Directory.EnumerateFiles(dir))
            if ((file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                file.EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase)) &&
                (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
                yield return file;
        foreach (string child in Directory.EnumerateDirectories(dir))
            if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                foreach (string file in UninstallablePlugins(child))
                    yield return file;
    }

    static void RemoveInstalledHub(string requested)
    {
        string target = Path.GetFullPath(requested);
        string game = Path.GetDirectoryName(target);
        if (!IsHubFilename(Path.GetFileName(target)) || !File.Exists(target) ||
            !File.Exists(Path.Combine(game, "Infection Free Zone.exe")))
            throw new IOException("无法确认面板所在的游戏目录。");
        RejectLinkedPath(game);
        RejectLinkedPath(target);
        if (AssemblyName.GetAssemblyName(target).Name != "IFZModHub")
            throw new IOException("目标程序不是此版本的 IFZ Mod Hub。");
        if (GameRunning()) throw new InvalidOperationException("请退出游戏后再卸载。");

        string loader = Path.Combine(game, "BepInEx");
        string config = Path.Combine(loader, "config");
        RejectLinkedPath(loader);
        RejectLinkedPath(config);
        var files = UninstallablePlugins(Path.Combine(loader, "plugins")).ToArray();
        foreach (string file in files) RecycleFile(file);
        RecycleFile(Path.Combine(config, "ling.ifz.buildinglimits.cfg"));
        RecycleFile(target + ".previous");
        RecycleFile(target);
    }

    static void FinishUninstall(string[] args)
    {
        try
        {
            WaitForLauncherExit(args[1]);
            RemoveInstalledHub(args[2]);
        }
        catch (Exception error)
        {
            MessageBox.Show("卸载未完成\n" + error.Message, HubName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
