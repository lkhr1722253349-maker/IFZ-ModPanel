using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;

using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class ModPanel
{
    const string CommunityRepo = "lkhr1722253349-maker/IFZ-Mod-Repository";
    const string CatalogUrl = "https://api.github.com/repos/" + CommunityRepo + "/contents/catalog.json?ref=main";
    const string SubmitUrl = "https://github.com/" + CommunityRepo + "/issues/new?template=submit-mod.yml";
    const int ArchiveLimit = 24 * 1024 * 1024;
    const int CatalogLimit = 512 * 1024;
    static readonly HttpClient CommunityHttp = new HttpClient {
        Timeout = TimeSpan.FromSeconds(25), MaxResponseContentBufferSize = ArchiveLimit
    };
    static readonly Regex DirectoryName = new Regex(@"\A[A-Za-z0-9_-]{1,64}\z", RegexOptions.CultureInvariant);
    static readonly Regex DllName = new Regex(@"\A[A-Za-z0-9_.-]{1,96}\.dll\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex ReleasePath = new Regex(@"\A/[^/]+/[^/]+/releases/download/[^/]+/[^/]+\.zip\z", RegexOptions.IgnoreCase);
    static readonly Regex Sha256 = new Regex(@"\A[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);

    sealed class LocalChecksum
    {
        public long Length;
        public DateTime Modified;
        public string Value;
    }

    readonly Dictionary<string, LocalChecksum> installedChecksums =
        new Dictionary<string, LocalChecksum>(StringComparer.OrdinalIgnoreCase);
    bool communitySelected;
    bool catalogLoading;
    bool communityInstalling;
    string communityMessage;
    ModCatalog catalog;

    public sealed class ModCatalog
    {
        public int schemaVersion { get; set; }
        public CatalogMod[] mods { get; set; }
    }

    public sealed class CatalogMod
    {
        public string id { get; set; }
        public string title { get; set; }
        public string description { get; set; }
        public string version { get; set; }
        public string folder { get; set; }
        public string file { get; set; }
        public string author { get; set; }
        public string gameVersion { get; set; }
        public string loader { get; set; }
        public string license { get; set; }
        public string sourceUrl { get; set; }
        public string downloadUrl { get; set; }
        public string sha256 { get; set; }
        public string dllSha256 { get; set; }
        public string[] dependencies { get; set; }
    }

    void ShowModPage()
    {
        if (communitySelected) ShowCommunity();
        else ShowMods();
    }

    void AddModTabs(TableLayoutPanel rows)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = UiPixels(51),
            WrapContents = false, Margin = new Padding(0, 0, 0, UiPixels(6)) };
        var installed = Button("已安装", ShowMods);
        var online = Button("社区仓库", delegate {
            ShowCommunity();
            if (catalog == null && !catalogLoading) RefreshCommunity();
        });
        var refresh = Button("刷新", RefreshCommunity);
        var submit = Button("投稿 MOD", delegate { System.Diagnostics.Process.Start(SubmitUrl); });
        foreach (var item in new[] { installed, online, refresh, submit })
        {
            item.Size = new Size(UiPixels(104), UiPixels(37));
            item.Margin = new Padding(0, 0, UiPixels(7), 0);
            item.FlatAppearance.BorderSize = 0;
        }
        var active = communitySelected ? online : installed;
        active.BackColor = Color.FromArgb(53, 70, 109);
        active.ForeColor = Accent;
        bar.Controls.Add(installed);
        bar.Controls.Add(online);
        if (communitySelected)
        {
            refresh.Enabled = !catalogLoading && !communityInstalling;
            bar.Controls.Add(refresh);
            bar.Controls.Add(submit);
        }
        else { refresh.Dispose(); submit.Dispose(); }
        rows.Controls.Add(bar);
    }

    void ShowCommunity()
    {
        communitySelected = true;
        SelectPage(1);
        var rows = Rows("社区仓库");
        AddModTabs(rows);
        if (!string.IsNullOrEmpty(communityMessage))
            rows.Controls.Add(new Label { Text = communityMessage, Dock = DockStyle.Top,
                Height = UiPixels(40), ForeColor = Yellow, AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft });
        if (catalog == null) return;
        foreach (var mod in catalog.mods) AddCommunityCard(rows, mod);
    }

    void RedrawCommunity()
    {
        if (!IsDisposed && selectedPage == 1 && communitySelected) ShowCommunity();
    }

    void AddCommunityCard(TableLayoutPanel rows, CatalogMod mod)
    {
        var card = new MaterialRow { ColumnCount = 2, Dock = DockStyle.Top, Height = UiPixels(124),
            Padding = new Padding(UiPixels(15), UiPixels(8), UiPixels(12), UiPixels(8)),
            Margin = new Padding(0, 0, 0, UiPixels(7)), BackColor = Surface, Fill = Rail };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiPixels(134)));
        var caption = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3,
            RowStyles = { new RowStyle(SizeType.Percent, 31), new RowStyle(SizeType.Percent, 36), new RowStyle(SizeType.Percent, 33) },
            BackColor = Rail, Margin = Padding.Empty };
        caption.Controls.Add(CommunityLabel(mod.title + "  ·  " + mod.version, ForeColor));
        caption.Controls.Add(CommunityLabel(mod.description, Color.Gainsboro));
        string meta = mod.author + "  ·  " + mod.loader + "  ·  " + mod.gameVersion;
        if (mod.dependencies.Length != 0) meta += "  ·  依赖 " + string.Join(", ", mod.dependencies);
        caption.Controls.Add(CommunityLabel(meta, Color.Silver));
        card.Controls.Add(caption, 0, 0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, BackColor = Rail, Margin = Padding.Empty };
        string dll = PluginPath(mod);
        bool installed = File.Exists(dll) || File.Exists(dll + ".disabled");
        string versionStamp = ReadInstalledHash(dll);
        bool latest = installed && SameHash(versionStamp, mod.dllSha256);
        string label = !installed ? "安装此MOD" : latest ? "已安装最新版" : "已安装旧版";
        var install = Button(label, delegate { if (!latest) InstallCommunityMod(mod); });
        install.Enabled = !communityInstalling && !catalogLoading;
        install.BackColor = !installed ? Color.FromArgb(48, 79, 139)
            : latest ? Color.FromArgb(27, 76, 54) : Color.FromArgb(89, 65, 22);
        install.ForeColor = !installed ? Color.FromArgb(224, 235, 255)
            : latest ? Color.FromArgb(159, 233, 184) : Color.FromArgb(255, 223, 146);
        if (latest)
        {
            install.TabStop = false;
            install.Cursor = Cursors.Default;
            install.AccessibleDescription = "已安装目录中的当前版本。";
        }
        else if (installed) install.AccessibleDescription = "点击下载安装仓库版本。";
        install.FlatAppearance.BorderSize = 0;
        var source = Button("源码", delegate { System.Diagnostics.Process.Start(mod.sourceUrl); });
        source.FlatAppearance.BorderSize = 0;
        foreach (var item in new[] { install, source })
        {
            item.Size = new Size(UiPixels(125), UiPixels(36));
            item.Margin = new Padding(0, 0, 0, UiPixels(4));
            actions.Controls.Add(item);
        }
        card.Controls.Add(actions, 1, 0);
        rows.Controls.Add(card);
    }

    Label CommunityLabel(string text, Color colour)
    {
        return new Label { Text = text, Dock = DockStyle.Fill, AutoEllipsis = true,
            ForeColor = colour, BackColor = Rail, TextAlign = ContentAlignment.MiddleLeft };
    }

    async void RefreshCommunity()
    {
        if (catalogLoading || communityInstalling) return;
        catalogLoading = true;
        communityMessage = "正在获取社区目录…";
        RedrawCommunity();
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            byte[] bytes = await FetchCommunityFile(CatalogUrl, CatalogLimit, true);
            ModCatalog next = ParseCatalog(bytes);
            catalog = next;
            communityMessage = next.mods.Length == 0 ? "暂时没有上架的 MOD。" : null;
        }
        catch (Exception error) { communityMessage = "获取列表失败 · " + error.Message; }
        finally { catalogLoading = false; RedrawCommunity(); }
    }

    static async Task<byte[]> FetchCommunityFile(string uri, int limit, bool catalogRequest = false)
    {
        using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
        {
            request.Headers.UserAgent.ParseAdd("IFZModHub");
            if (catalogRequest)
                request.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
            using (var response = await CommunityHttp.SendAsync(request))
        {
                response.EnsureSuccessStatusCode();
                byte[] data = await response.Content.ReadAsByteArrayAsync();
                if (data.Length == 0 || data.Length > limit) throw new InvalidDataException("下载文件大小无效。");
                return data;
            }
        }
    }

    static ModCatalog ParseCatalog(byte[] data)
    {
        var parser = new JavaScriptSerializer { MaxJsonLength = CatalogLimit };
        var result = parser.Deserialize<ModCatalog>(System.Text.Encoding.UTF8.GetString(data).TrimStart('\uFEFF'));
        if (result == null || result.schemaVersion != 1 || result.mods == null)
            throw new InvalidDataException("目录版本不受支持。");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in result.mods)
        {
            Uri download;
            Uri source;
            Version parsed;
            if (mod == null || !DirectoryName.IsMatch(mod.id ?? "") || !DirectoryName.IsMatch(mod.folder ?? "") ||
                !DllName.IsMatch(mod.file ?? "") || IsDeviceName(mod.folder) || IsDeviceName(mod.file) ||
                string.IsNullOrWhiteSpace(mod.title) ||
                !Version.TryParse(mod.version, out parsed) || !Sha256.IsMatch(mod.sha256 ?? "") ||
                !Sha256.IsMatch(mod.dllSha256 ?? "") ||
                !Uri.TryCreate(mod.downloadUrl, UriKind.Absolute, out download) || !IsGitHubUrl(download) ||
                !ReleasePath.IsMatch(download.AbsolutePath) ||
                !Uri.TryCreate(mod.sourceUrl, UriKind.Absolute, out source) || !IsGitHubUrl(source) ||
                !ids.Add(mod.id) || !targets.Add(mod.folder + "/" + mod.file))
                throw new InvalidDataException("目录中存在无效或重复的模组。");
            mod.dependencies = mod.dependencies ?? new string[0];
        }
        return result;
    }

    static bool IsDeviceName(string name)
    {
        return Regex.IsMatch(name.Split('.')[0], @"\A(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    static bool IsGitHubUrl(Uri uri)
    {
        return uri.Scheme == Uri.UriSchemeHttps && uri.Host == "github.com" && uri.IsDefaultPort && uri.UserInfo.Length == 0;
    }

    static string PluginPath(CatalogMod mod)
    {
        return Path.Combine(Plugins, mod.folder, mod.file);
    }

    string ReadInstalledHash(string dll)
    {
        try
        {
            if (!File.Exists(dll)) dll += ".disabled";
            var file = new FileInfo(dll);
            if (!file.Exists || file.Length > ArchiveLimit ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0) return "";
            LocalChecksum cached;
            if (installedChecksums.TryGetValue(dll, out cached) &&
                cached.Length == file.Length && cached.Modified == file.LastWriteTimeUtc) return cached.Value;
            string value;
            using (var sha = SHA256.Create())
            using (var input = file.OpenRead())
                value = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            installedChecksums[dll] = new LocalChecksum { Length = file.Length, Modified = file.LastWriteTimeUtc, Value = value };
            return value;
        }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
    }

    static string Hash(byte[] data)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    static bool SameHash(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    static byte[] ReadCommunityDll(CatalogMod mod, byte[] data)
    {
        if (!SameHash(Hash(data), mod.sha256)) throw new InvalidDataException("ZIP 校验失败。");
        using (var memory = new MemoryStream(data, false))
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Read))
        {
            if (zip.Entries.Count != 1 || zip.Entries[0].FullName != mod.file ||
                zip.Entries[0].Length < 1 || zip.Entries[0].Length > ArchiveLimit)
                throw new InvalidDataException("ZIP 必须只包含目录中登记的 DLL。");
            using (var input = zip.Entries[0].Open())
            using (var dll = new MemoryStream())
            {
                var buffer = new byte[8192];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (dll.Length + read > ArchiveLimit) throw new InvalidDataException("解压后的文件过大。");
                    dll.Write(buffer, 0, read);
                }
                byte[] output = dll.ToArray();
                if (!SameHash(Hash(output), mod.dllSha256)) throw new InvalidDataException("DLL 校验失败。");
                return output;
            }
        }
    }


    async void InstallCommunityMod(CatalogMod mod)
    {
        if (communityInstalling || catalogLoading) return;
        communityInstalling = true;
        try
        {
            RequireClosed();
            foreach (string prerequisite in mod.dependencies)
            {
                var dependency = catalog.mods.FirstOrDefault(x => string.Equals(x.id, prerequisite, StringComparison.OrdinalIgnoreCase));
                if (dependency == null || !File.Exists(PluginPath(dependency)))
                    throw new InvalidOperationException("请先安装并启用依赖 " + prerequisite + "。");
            }
            communityMessage = "正在下载并校验 " + mod.title + "…";
            RedrawCommunity();
            byte[] bytes = await FetchCommunityFile(mod.downloadUrl, ArchiveLimit);
            byte[] dll = await Task.Run(() => ReadCommunityDll(mod, bytes));
            if (IsDisposed) return;
            RequireClosed();
            InstallPluginFile(mod, dll);
            communityMessage = "已安装 " + mod.title + " " + mod.version + "。";
        }
        catch (Exception error) { communityMessage = "安装失败 · " + error.Message; }
        finally { communityInstalling = false; RedrawCommunity(); }
    }

    static void RejectLinkedPath(string path)
    {
        if ((File.Exists(path) || Directory.Exists(path)) &&
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("模组目录或文件是链接，无法安装。");
    }

    void InstallPluginFile(CatalogMod mod, byte[] dll)
    {
        string active = PluginPath(mod);
        string disabled = active + ".disabled";
        string dir = Path.GetDirectoryName(active);
        RejectLinkedPath(Path.GetDirectoryName(Plugins));
        RejectLinkedPath(Plugins);
        RejectLinkedPath(dir);
        RejectLinkedPath(active);
        RejectLinkedPath(disabled);
        if (File.Exists(active) && File.Exists(disabled))
            throw new IOException("同时发现已启用和停用的副本，请先在已安装列表处理重复文件。");
        string target = File.Exists(disabled) ? disabled : active;
        Directory.CreateDirectory(dir);
        string pending = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(pending, dll);
            if (File.Exists(target)) File.Replace(pending, target, null);
            else File.Move(pending, target);
            installedChecksums.Remove(target);
        }
        finally { File.Delete(pending); }
    }
}



