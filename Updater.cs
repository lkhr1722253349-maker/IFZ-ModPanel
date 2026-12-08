using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

partial class ModPanel
{
    const string AssetName = "IFZ-ModPanel.exe";

    async Task CheckUpdates()
    {
        updateStatus.Text = "正在检查更新…";
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var client = new WebClient())
            {
                client.Encoding = System.Text.Encoding.UTF8;
                client.Headers[HttpRequestHeader.UserAgent] = "IFZ-ModPanel";
                string json = await client.DownloadStringTaskAsync(new Uri("https://api.github.com/repos/" + Repository + "/releases/latest"));
                var release = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                int version;
                if (!int.TryParse((string)release["tag_name"], out version))
                    throw new InvalidDataException("Release 版本号无效。");
                if (version <= VersionNumber) { updateStatus.Text = ""; return; }
                string digest = null;
                foreach (Dictionary<string, object> asset in (System.Collections.IEnumerable)release["assets"])
                    if ((string)asset["name"] == AssetName && asset.ContainsKey("digest")) digest = asset["digest"] as string;
                if (digest == null || !System.Text.RegularExpressions.Regex.IsMatch(digest, @"^sha256:[a-fA-F0-9]{64}$"))
                    throw new InvalidDataException("Release 缺少 SHA-256 校验值。");
                byte[] update = await client.DownloadDataTaskAsync(new Uri("https://github.com/" + Repository + "/releases/download/" + version + "/" + AssetName));
                using (var sha = SHA256.Create())
                    if (!string.Equals("sha256:" + BitConverter.ToString(sha.ComputeHash(update)).Replace("-", ""),
                        digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("下载校验失败。");
                SaveUpdate(update, version);
            }
        }
        catch (Exception error)
        {
            if (!IsDisposed) updateStatus.Text = "更新检查失败 · " + error.Message;
        }
    }
}

