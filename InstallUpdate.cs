using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

partial class ModPanel
{
    void SaveUpdate(byte[] data, int version)
    {
        if (IsDisposed) return;
        if (GameRunning())
        {
            updateStatus.Text = "发现版本 " + version + "。退出游戏后重新打开面板即可更新。";
            return;
        }
        string stage = Path.Combine(Path.GetTempPath(), "IFZ-ModPanel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        File.WriteAllBytes(Path.Combine(stage, AssetName), data);
        string helper = Path.Combine(stage, "Update.exe");
        File.Copy(Application.ExecutablePath, helper);
        string target = Application.ExecutablePath;
        string args = String.Format("--replace {0} \"{1}\" \"{2}\"",
            Process.GetCurrentProcess().Id, target, Path.Combine(stage, AssetName));
        Process.Start(new ProcessStartInfo(helper, args) { WorkingDirectory = stage, UseShellExecute = false });
        Close();
    }

    static void ReplaceLauncher(string[] args)
    {
        string target = args[2];
        string next = args[3];
        string pending = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Process previous = null;
            try { previous = Process.GetProcessById(int.Parse(args[1])); }
            catch (ArgumentException) { }
            if (previous != null)
                using (previous)
                    if (!previous.WaitForExit(15000)) throw new IOException(HubName + " 尚未退出。");
            File.Copy(next, pending);
            File.Replace(pending, target, target + ".previous");
            File.Delete(next);
            Process.Start(new ProcessStartInfo(target) { WorkingDirectory = Path.GetDirectoryName(target) });
        }
        catch (Exception error)
        {
            MessageBox.Show("更新未完成\n" + error.Message, HubName);
        }
        finally { File.Delete(pending); }
    }
}


