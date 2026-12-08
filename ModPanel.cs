using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class ModPanel : Form
{
    const int VersionNumber = 12;
    const string HubName = "IFZ Mod Hub";
    const string Repository = "lkhr1722253349-maker/IFZ-ModPanel";
    const string ReleaseUrl = "https://github.com/" + Repository + "/releases/latest";
    static readonly string Root = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
    static readonly string Plugins = Path.Combine(Root, @"BepInEx\plugins");
    static readonly string Config = Path.Combine(Root, @"BepInEx\config\ling.ifz.buildinglimits.cfg");
    static readonly string Saves = Path.GetFullPath(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        @"..\LocalLow\JutsuGames\Infection Free Zone\Saves"));
    static readonly Color Surface = Color.FromArgb(20, 22, 27);
    static readonly Color Rail = Color.FromArgb(30, 33, 40);
    static readonly Color Accent = Color.FromArgb(181, 204, 255);
    static readonly Color Border = Color.FromArgb(103, 110, 126);
    static readonly Color Yellow = Color.FromArgb(245, 206, 104);
    static readonly Color Red = Color.FromArgb(255, 132, 133);
    const int CanvasWidth = 1000;
    const int CanvasHeight = 620;
    readonly Panel canvas = new Panel { BackColor = Surface };
    Panel sidebar;
    Label sidebarTitle;
    Label versionLabel;
    Panel versionRule;
    readonly Dictionary<string, Font> uiFonts = new Dictionary<string, Font>();
    Font bodyFont;
    Font headingFont;
    Font brandFont;
    Font supportingFont;
    double uiScale = 1;
    int selectedPage;
    bool buildingOptionsExpanded;
    Button pendingConfirmation;
    string pendingCaption;
    Button gameButton;
    readonly Timer gameMonitor = new Timer { Interval = 1000 };
    readonly Timer resizeTimer = new Timer { Interval = 110 };
    readonly Button[] navigation = new Button[4];
    readonly Panel content = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
    readonly Label updateStatus = new Label { Dock = DockStyle.Bottom, Height = 30, ForeColor = Yellow, Padding = new Padding(14,0,0,0) };

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 4 && args[0] == "--replace") { ReplaceLauncher(args); return; }
        if (args.Length == 3 && args[0] == "--uninstall") { FinishUninstall(args); return; }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new ModPanel());
    }

    ModPanel()
    {
        Text = HubName + " · 无感染区";

        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(CanvasWidth, CanvasHeight);
        MinimumSize = new Size(790, 455);
        StartPosition = FormStartPosition.CenterScreen;

        BackColor = Surface;
        ForeColor = Color.FromArgb(233, 234, 241);
        sidebar = new Panel { Dock = DockStyle.Left, BackColor = Rail };
        sidebarTitle = new SidebarTitle { Dock = DockStyle.Top, Text = HubName,
            TextAlign = ContentAlignment.MiddleLeft };
        versionRule = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.White };
        versionLabel = new Label { Dock = DockStyle.Bottom, Text = "Version " + VersionNumber,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White };
        sidebar.Controls.Add(versionRule);
        sidebar.Controls.Add(versionLabel);
        navigation[0] = Button("主页", ShowHome);
        navigation[1] = Button("MOD", ShowModPage);
        navigation[2] = Button("存档", ShowSaves);
        navigation[3] = Button("设置", ShowSettings);
        for (int index = navigation.Length - 1; index >= 0; index--)
        {
            var item = navigation[index];
            item.Dock = DockStyle.Top;
            item.TextAlign = ContentAlignment.MiddleLeft;


            sidebar.Controls.Add(item);
        }
        sidebar.Controls.Add(sidebarTitle);
        canvas.Controls.Add(content); canvas.Controls.Add(updateStatus); canvas.Controls.Add(sidebar);
        Controls.Add(canvas);
        updateStatus.BackColor = Surface;
        UpdateCanvas(true);
        Resize += delegate {
            resizeTimer.Stop();
            resizeTimer.Start();
        };
        resizeTimer.Tick += delegate {
            resizeTimer.Stop();
            RunAction(delegate { UpdateCanvas(false); });
        };
        ResizeEnd += delegate {
            resizeTimer.Stop();
            RunAction(delegate { UpdateCanvas(false); });
        };
        gameMonitor.Tick += delegate { RefreshGameButton(); };
        Shown += async delegate {
            gameMonitor.Start();
            await CheckUpdates();
        };
        Disposed += delegate {
            resizeTimer.Dispose();
            gameMonitor.Dispose();
            foreach (var font in uiFonts.Values) font.Dispose();
        };
    }

    Button Button(string text, Action click)
    {
        var button = new MaterialButton { Text = text, Height = 46, Width = 135, FlatStyle = FlatStyle.Flat,
            BackColor = Rail, ForeColor = Color.WhiteSmoke, Cursor = Cursors.Hand };
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 55, 60);
        button.Click += delegate {
            if (pendingConfirmation != button) ResetConfirmation();
            RunAction(click);
        };
        return button;
    }

    void RunAction(Action action)
    {
        try { action(); }
        catch (Exception error) { MessageBox.Show(this, error.Message, "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    void SelectPage(int selected)
    {
        selectedPage = selected;
        for (int index = 0; index < navigation.Length; index++)
        {
            var item = navigation[index];
            item.ForeColor = index == selected ? Accent : Color.WhiteSmoke;
            item.FlatAppearance.BorderSize = 0;
            item.FlatAppearance.BorderColor = Accent;
            item.BackColor = index == selected ? Color.FromArgb(53, 70, 109) : Rail;
        }
    }

    void ShowHome()
    {
        SelectPage(0);
        foreach (var old in content.Controls.Cast<Control>().ToArray()) old.Dispose();
        var stage = new Panel { Dock = DockStyle.Fill, Padding = new Padding(UiPixels(24)), BackColor = Surface };
        var center = new HeroPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1,
            BackColor = Color.FromArgb(32, 36, 47), Unit = uiScale };
        gameButton = Button("启动游戏", ToggleGame);
        gameButton.Anchor = AnchorStyles.None;
        gameButton.Size = new Size(UiPixels(232), UiPixels(62));
        gameButton.FlatAppearance.BorderSize = 0;
        center.Controls.Add(gameButton, 0, 0);
        stage.Controls.Add(center);
        content.Controls.Add(stage);
        RefreshGameButton();
    }

    int UiPixels(int logicalPixels)
    {
        return (int)Math.Round(logicalPixels * uiScale);
    }

    Font UiFont(string family, int pixels)
    {
        int size = Math.Max(1, UiPixels(pixels));
        string key = family + "/" + size;
        Font font;
        if (!uiFonts.TryGetValue(key, out font))
        {
            font = new Font(family, size, GraphicsUnit.Pixel);
            uiFonts.Add(key, font);
        }
        return font;
    }

    void UpdateCanvas(bool force)
    {
        if (ClientSize.Width < 1 || ClientSize.Height < 1 || WindowState == FormWindowState.Minimized) return;
        double scale = Math.Min(ClientSize.Width / (double)CanvasWidth, ClientSize.Height / (double)CanvasHeight);
        int w = (int)Math.Round(CanvasWidth * scale);
        int h = (int)Math.Round(CanvasHeight * scale);
        canvas.Bounds = new Rectangle((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
        if (!force && Math.Abs(uiScale - scale) < 0.006) return;

        var scroll = content.Controls.OfType<ScrollableControl>().FirstOrDefault();
        double offset = scroll == null ? 0 : -scroll.AutoScrollPosition.Y / uiScale;
        uiScale = scale;
        canvas.SuspendLayout();
        sidebar.SuspendLayout();
        try
        {
            ResetConfirmation();
            bodyFont = UiFont("Microsoft YaHei UI", 14);
            headingFont = UiFont("Microsoft YaHei UI Light", 32);
            brandFont = UiFont("Segoe UI", 23);
            supportingFont = UiFont("Microsoft YaHei UI", 13);
            canvas.Font = bodyFont;
            sidebar.Width = UiPixels(218);
            sidebar.Padding = new Padding(UiPixels(13), 0, UiPixels(13), UiPixels(10));
            sidebarTitle.Height = UiPixels(95);
            sidebarTitle.Padding = new Padding(UiPixels(14), 0, UiPixels(5), 0);
            sidebarTitle.Font = brandFont;
            versionRule.Height = Math.Max(1, UiPixels(1));
            versionLabel.Height = UiPixels(29);
            updateStatus.Height = UiPixels(27);
            updateStatus.Padding = new Padding(UiPixels(16), 0, 0, 0);
            foreach (var item in navigation)
            {
                item.Height = UiPixels(53);
                item.Padding = new Padding(UiPixels(22), 0, 0, 0);
            }
            if (selectedPage == 1) ShowModPage();
            else if (selectedPage == 2) ShowSaves();
            else if (selectedPage == 3) ShowSettings();
            else ShowHome();
        }
        finally
        {
            sidebar.ResumeLayout(true);
            canvas.ResumeLayout(true);
        }
        var nextScroll = content.Controls.OfType<ScrollableControl>().FirstOrDefault();
        if (nextScroll != null && offset > 0) nextScroll.AutoScrollPosition = new Point(0, (int)Math.Round(offset * uiScale));
    }

    void RefreshGameButton()
    {
        if (selectedPage != 0 || WindowState == FormWindowState.Minimized || gameButton == null || gameButton.IsDisposed) return;
        bool running = GameRunning();
        string label = running ? "停止运行" : "启动游戏";
        if (gameButton.Text == label && gameButton.BackColor != Rail) return;
        gameButton.Text = label;
        gameButton.BackColor = running ? Color.FromArgb(84, 38, 44) : Color.FromArgb(174, 198, 255);
        gameButton.ForeColor = running ? Color.FromArgb(255, 204, 206) : Color.FromArgb(18, 38, 75);
        gameButton.FlatAppearance.MouseOverBackColor = running
            ? Color.FromArgb(105, 48, 55) : Color.FromArgb(197, 215, 255);
    }

    void ToggleGame()
    {
        var games = Process.GetProcessesByName("Infection Free Zone");
        try
        {
            if (games.Length == 0)
            {
                Process.Start("steam://rungameid/1465460");
                return;
            }
            bool requested = false;
            foreach (var game in games)
                if (!game.HasExited && game.CloseMainWindow()) requested = true;
            if (!requested && GameRunning())
                throw new InvalidOperationException("游戏窗口目前无法关闭，请在游戏内退出。");
        }
        finally
        {
            foreach (var game in games) game.Dispose();
            RefreshGameButton();
        }
    }

    static bool GameRunning()
    {
        var games = Process.GetProcessesByName("Infection Free Zone");
        foreach (var game in games) game.Dispose();
        return games.Length != 0;
    }

    void RequireClosed()
    {
        if (GameRunning()) throw new InvalidOperationException("请退出游戏后再修改 MOD。");
    }

    void SetEnabled(string path, bool enabled)
    {
        RequireClosed();
        var normal = path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
            ? path.Substring(0, path.Length - ".disabled".Length) : path;
        File.Move(enabled ? normal + ".disabled" : normal, enabled ? normal : normal + ".disabled");
    }

    void ShowMods()
    {
        SelectPage(1);
        communitySelected = false;
        var rows = Rows("已安装 MOD");
        AddModTabs(rows);
        if (!Directory.Exists(Plugins)) return;
        foreach (var path in Directory.EnumerateFiles(Plugins, "*", SearchOption.AllDirectories)
            .Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                        p.EndsWith(".dll.disabled", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p))
        {
            string name = Path.GetFileName(path);
            bool enabled = name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
            bool flat = name.StartsWith("IFZFlatTerrain.dll", StringComparison.OrdinalIgnoreCase);
            bool limits = name.StartsWith("IFZBuildingLimits.dll", StringComparison.OrdinalIgnoreCase);
            string label = flat ? "关闭地形高低起伏" : limits ? "建筑限制补丁" : name.Replace(".dll.disabled", "").Replace(".dll", "");
            string version;
            try { version = AssemblyName.GetAssemblyName(path).Version.ToString(); }
            catch { version = ""; }
            string details = (new FileInfo(path).Length / 1024.0).ToString("0.0") + " KB";
            if (version.Length != 0) details += "   " + version;
            MaterialButton disclosure = null;
            Control areaOption = null;
            Control splitOption = null;
            if (limits)
            {
                disclosure = (MaterialButton)Button(">", delegate {
                    buildingOptionsExpanded = !buildingOptionsExpanded;
                    areaOption.Visible = buildingOptionsExpanded;
                    splitOption.Visible = buildingOptionsExpanded;
                    UpdateDisclosure(disclosure, buildingOptionsExpanded);
                });
                disclosure.FlatAppearance.BorderSize = 0;
                UpdateDisclosure(disclosure, buildingOptionsExpanded);
            }
            Row(rows, label, details, enabled ? "已启用" : "已停用", delegate {
                SetEnabled(path, !enabled); ShowMods();
            }, delegate {
                RequireClosed();

                RejectLinkedPath(path);
                RecycleFile(path);
                if (limits)
                {
                    RecycleFile(Config);
                    buildingOptionsExpanded = false;
                }
                ShowMods();
            }, enabled, leading: disclosure, reserveLeading: true);
            if (limits)
            {
                areaOption = AddSwitch(rows, "解除自建建筑占地面积上限", "Construction", "RemoveFootprintCap", enabled);
                splitOption = AddSwitch(rows, "放宽房屋分割限制", "Splitting", "AllowSmallOrComplexParts", enabled);
                areaOption.Visible = buildingOptionsExpanded;
                splitOption.Visible = buildingOptionsExpanded;
            }
        }
    }

    static void UpdateDisclosure(MaterialButton button, bool expanded)
    {
        button.DisclosureExpanded = expanded;
        button.AccessibleName = expanded ? "折叠建筑限制选项" : "展开建筑限制选项";
        button.Invalidate();
    }

    Control AddSwitch(TableLayoutPanel rows, string label, string section, string key, bool pluginEnabled)
    {
        string current = File.Exists(Config) ? File.ReadAllText(Config) : "";
        var pattern = new Regex(@"(?im)^([ \t]*" + key + @"[ \t]*=[ \t]*)(true|false)[ \t]*$");
        var found = pattern.Match(current.Replace("\r", ""));
        bool enabled = !found.Success || bool.Parse(found.Groups[2].Value);
        return Row(rows, "    " + label, "", enabled && pluginEnabled ? "已启用" : "已停用", delegate {
            RequireClosed();
            if (!pluginEnabled) throw new InvalidOperationException("请先启用建筑限制补丁。");
            current = File.Exists(Config) ? File.ReadAllText(Config).Replace("\r", "") : "";
            string next = enabled ? "false" : "true";
            if (pattern.IsMatch(current)) current = pattern.Replace(current, "${1}" + next);
            else {
                var heading = new Regex(@"(?m)^\[" + section + @"\][ \t]*$");
                current = heading.IsMatch(current) ? heading.Replace(current, "$0\n" + key + " = " + next, 1)
                    : current.TrimEnd() + "\n\n[" + section + "]\n" + key + " = " + next + "\n";
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Config));
            string temp = Config + "." + Guid.NewGuid().ToString("N");
            try {
                File.WriteAllText(temp, current);
                if (File.Exists(Config)) File.Replace(temp, Config, null); else File.Move(temp, Config);
            } finally { File.Delete(temp); }
            ShowMods();
        }, null, enabled && pluginEnabled);
    }
    void ResetConfirmation()
    {
        if (pendingConfirmation == null) return;
        pendingConfirmation.Text = pendingCaption;
        pendingConfirmation.BackColor = Rail;
        pendingConfirmation.ForeColor = Red;
        pendingConfirmation.FlatAppearance.BorderColor = Border;
        pendingConfirmation = null;
        pendingCaption = null;
    }

    Button ConfirmButton(string caption, string confirmation, Action remove)
    {
        Button button = null;
        button = Button(caption, delegate {
            if (GameRunning()) throw new InvalidOperationException("请退出游戏后再操作。");
            if (pendingConfirmation == button)
            {
                ResetConfirmation();
                remove();
                return;
            }
            pendingConfirmation = button;
            pendingCaption = caption;
            button.Text = confirmation;
            button.BackColor = Color.FromArgb(54, 31, 34);
            button.FlatAppearance.BorderColor = Red;
        });
        button.ForeColor = Red;
        button.AccessibleDescription = "再次点击确认。点击其他按钮取消。";
        return button;
    }

    void ShowSaves()
    {
        SelectPage(2);
        var rows = Rows("本机存档");
        if (!Directory.Exists(Saves)) { Row(rows, "尚未找到本机存档", "", "", null, null, false); return; }
        AddSaveDirectory(rows);
        if (File.Exists(Path.Combine(Saves, "steam_autocloud.vdf")))
            rows.Controls.Add(new Label { Text = "删除只影响本机。Steam 云同步可能恢复已删除的存档。",
                Dock = DockStyle.Top, Height = UiPixels(34), ForeColor = Yellow, AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft });
        foreach (var item in new DirectoryInfo(Saves).EnumerateDirectories()
            .Where(d => File.Exists(Path.Combine(d.FullName, "info.json"))).OrderByDescending(d => d.LastWriteTime))
        {
            Control row = null;
            row = Row(rows, item.Name, item.LastWriteTime.ToString("yyyy-MM-dd HH:mm"), "打开",
                delegate { Process.Start(item.FullName); }, delegate {
                    if ((new DirectoryInfo(item.FullName).Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("无法通过面板删除链接目录。");
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(item.FullName,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
                        Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
                    if (!Directory.Exists(item.FullName))
                    {
                        var scroll = (ScrollableControl)rows.Parent;
                        var offset = scroll.AutoScrollPosition;
                        row.Dispose();
                        scroll.AutoScrollPosition = new Point(-offset.X, -offset.Y);
                    }
                }, false, true);
        }
    }

    void AddSaveDirectory(TableLayoutPanel rows)
    {
        var folder = new MaterialRow {
            ColumnCount = 2, Dock = DockStyle.Top, Height = UiPixels(40),
            Margin = new Padding(0, 0, 0, UiPixels(10)), BackColor = Surface, Fill = Rail
        };
        folder.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        folder.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiPixels(87)));
        var address = new TextBox {
            Text = Saves, ReadOnly = true, BorderStyle = BorderStyle.None,
            AccessibleName = "存档目录地址", BackColor = Rail, ForeColor = Color.Gainsboro,
            Font = supportingFont, Margin = new Padding(UiPixels(12), 0, UiPixels(6), 0),
            Anchor = AnchorStyles.Left | AnchorStyles.Right
        };
        address.MouseDown += delegate { ResetConfirmation(); };
        var open = Button("打开", delegate { Process.Start(Saves); });
        open.Dock = DockStyle.Fill;
        open.FlatAppearance.BorderSize = 0;
        open.ForeColor = Accent;
        folder.Controls.Add(address, 0, 0);
        folder.Controls.Add(open, 1, 0);
        rows.Controls.Add(folder);
    }

    TableLayoutPanel Rows(string title)
    {
        foreach (var old in content.Controls.Cast<Control>().ToArray()) old.Dispose();
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(UiPixels(35), UiPixels(5), UiPixels(35), UiPixels(22)) };
        var rows = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        rows.Controls.Add(new Label { Text = title, Height = UiPixels(88), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = headingFont, ForeColor = ForeColor });
        scroll.Controls.Add(rows);
        content.Controls.Add(scroll);
        return rows;
    }

    Control Row(TableLayoutPanel rows, string name, string detail, string action, Action click, Action remove, bool enabled, bool saveDelete = false, Button leading = null, bool reserveLeading = false)
    {
        var row = new MaterialRow { ColumnCount = 4, Dock = DockStyle.Top, Height = UiPixels(60), Padding = new Padding(UiPixels(9), 0, UiPixels(3), 0),
            Margin = new Padding(0,0,0,UiPixels(5)), BackColor = Surface, Fill = Rail };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiPixels(151)));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiPixels(87)));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiPixels(93)));
        var nameLabel = new Label { Text = name, AutoEllipsis = true, Dock = DockStyle.Fill, BackColor = Rail, Margin = new Padding(0, UiPixels(3), 0, UiPixels(3)),
            Padding = new Padding(UiPixels(16),0,0,0), TextAlign = ContentAlignment.MiddleLeft };
        if (reserveLeading)
        {
            var identity = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Rail };
            identity.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiPixels(39)));
            identity.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            nameLabel.Padding = Padding.Empty;
            if (leading != null)
            {
                leading.Anchor = AnchorStyles.None;
                leading.Size = new Size(UiPixels(34), UiPixels(34));
                leading.Margin = Padding.Empty;
                identity.Controls.Add(leading, 0, 0);
            }
            identity.Controls.Add(nameLabel, 1, 0);
            row.Controls.Add(identity, 0, 0);
        }
        else row.Controls.Add(nameLabel, 0, 0);
        if (!string.IsNullOrEmpty(detail)) row.Controls.Add(new Label { Text = detail, AutoEllipsis = true, Dock = DockStyle.Fill, BackColor = Rail, Margin = new Padding(0, UiPixels(3), 0, UiPixels(3)),
            ForeColor = Color.LightGray, TextAlign = ContentAlignment.MiddleLeft }, 1, 0);
        if (click != null)
        {
            var state = Button(action, click);
            state.Dock = DockStyle.Fill;
            state.Margin = new Padding(4, UiPixels(11), 4, UiPixels(11));
            state.BackColor = enabled ? Color.FromArgb(47, 63, 97) : Rail;
            if (enabled) { state.ForeColor = Accent; state.FlatAppearance.BorderSize = 0; }
            row.Controls.Add(state, 2, 0);
        }
        if (remove != null) { var delete = saveDelete ? ConfirmButton("删除", "确认删除", remove) : ConfirmButton("卸载", "确认卸载", remove); delete.Dock = DockStyle.Fill; delete.Margin = new Padding(4, UiPixels(11), UiPixels(10), UiPixels(11)); delete.ForeColor = Red; row.Controls.Add(delete, 3, 0); }
        rows.Controls.Add(row);
        return row;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        int dark = 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
    }

    static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 1) { path.AddRectangle(bounds); return path; }
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }



    sealed class HeroPanel : TableLayoutPanel
    {
        public double Unit { get; set; }
        protected override void OnPaintBackground(PaintEventArgs args)
        {
            var g = args.Graphics;
            g.Clear(Surface);
            if (Width < 4 || Height < 4) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var clip = Rounded(ClientRectangle, (int)(34 * Unit)))
            using (var fill = new SolidBrush(BackColor))
            {
                g.FillPath(fill, clip);
                var state = g.Save();
                g.SetClip(clip);
                var size = (int)(330 * Unit);
                using (var blue = new SolidBrush(Color.FromArgb(40, 54, 86)))
                    g.FillEllipse(blue, Width - size * 2 / 3, -size / 2, size, size);
                using (var gold = new SolidBrush(Color.FromArgb(58, 49, 47)))
                    g.FillEllipse(gold, -size * 3 / 4, Height - size * 2 / 3, size, size);
                using (var line = new Pen(Color.FromArgb(74, 94, 139), (float)(2 * Unit)))
                    g.DrawEllipse(line, Width - size * 3 / 4, -size * 2 / 5, size, size);
                g.Restore(state);
            }
        }
    }

    sealed class SidebarTitle : Label
    {
        protected override void OnPaint(PaintEventArgs args)
        {
            var line = new Rectangle(Padding.Left, 0,
                Math.Max(0, Width - Padding.Horizontal), Height);
            TextRenderer.DrawText(args.Graphics, Text, Font, line, ForeColor,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    sealed class MaterialRow : TableLayoutPanel
    {
        public Color Fill { get; set; }
        protected override void OnPaintBackground(PaintEventArgs args)
        {
            base.OnPaintBackground(args);
            if (Width < 2 || Height < 2) return;
            args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(ClientRectangle, (int)(14 * args.Graphics.DpiX / 96F)))
            using (var brush = new SolidBrush(Fill))
                args.Graphics.FillPath(brush, shape);
        }
    }

    sealed class MaterialButton : Button
    {
        bool hovered;
        public bool? DisclosureExpanded { get; set; }
        protected override void OnMouseEnter(EventArgs args)
        {
            base.OnMouseEnter(args);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs args)
        {
            base.OnMouseLeave(args);
            hovered = false;
            Invalidate();
        }

        string Icon()
        {
            switch (Text)
            {
                case "主页": return "\uE80F";
                case "MOD": return "\uE71D";
                case "存档": return "\uE8B7";
                case "设置": return "\uE713";
                case "启动游戏": return "\uE768";
                case "停止运行": return "\uE71A";
                default: return "";
            }
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            var graphics = args.Graphics;
            graphics.Clear(Parent is MaterialRow ? ((MaterialRow)Parent).Fill : Parent == null ? Surface : Parent.BackColor);
            if (Width < 4 || Height < 4) return;
            float scale = Font.Unit == GraphicsUnit.Pixel ? Font.Size / 14F : Font.SizeInPoints / 10.5F;
            int gap = (int)(7 * scale);
            int iconWidth = (int)(19 * scale);
            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(bounds, Height / 2))
            using (var fill = new SolidBrush(BackColor))
            {
                graphics.FillPath(fill, shape);
                if (hovered || Focused && ShowFocusCues)
                    using (var highlight = new SolidBrush(Color.FromArgb(20, ForeColor)))
                        graphics.FillPath(highlight, shape);
                if (FlatAppearance.BorderSize > 0 || Focused && ShowFocusCues)
                    using (var outline = new Pen(Focused && ShowFocusCues ? Accent : FlatAppearance.BorderColor))
                        graphics.DrawPath(outline, shape);
            }

            if (DisclosureExpanded.HasValue)
            {
                var transform = graphics.Save();
                graphics.TranslateTransform(Width / 2F, Height / 2F);
                if (DisclosureExpanded.Value) graphics.RotateTransform(90);
                using (var pen = new Pen(ForeColor, Math.Max(1.5F, 1.8F * scale)) {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    graphics.DrawLines(pen, new[] {
                        new PointF(-3 * scale, -5 * scale), new PointF(2 * scale, 0),
                        new PointF(-3 * scale, 5 * scale)
                    });
                graphics.Restore(transform);
                return;
            }

            var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            string icon = Icon();
            if (icon.Length == 0 && TextAlign != ContentAlignment.MiddleLeft)
            {
                TextRenderer.DrawText(graphics, Text, Font, Rectangle.Inflate(bounds, -gap, 0),
                    Enabled ? ForeColor : Color.Gray, flags | TextFormatFlags.HorizontalCenter);
                return;
            }
            int textWidth = TextRenderer.MeasureText(graphics, Text, Font, new Size(10000, Height), flags).Width;
            int left = TextAlign == ContentAlignment.MiddleLeft ? Padding.Left
                : Math.Max(gap, (Width - textWidth - (icon.Length == 0 ? 0 : iconWidth + gap)) / 2);
            if (icon.Length != 0)
            {
                using (var iconFont = new Font("Segoe MDL2 Assets", 16F * scale, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(graphics, icon, iconFont, new Rectangle(left, 0, iconWidth, Height), ForeColor, flags);
                left += iconWidth + gap;
            }
            TextRenderer.DrawText(graphics, Text, Font, new Rectangle(left, 0, Math.Max(0, Width - left - gap), Height),
                Enabled ? ForeColor : Color.Gray, flags);
        }
    }
}












