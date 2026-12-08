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
        string stage = NewHelperDirectory();
        string next = Path.Combine(stage, AssetName);
        File.WriteAllBytes(next, data);
        RunAfterClose("--replace", stage, next);
    }

    static string NewHelperDirectory()
    {
        return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "IFZ-ModPanel-" + Guid.NewGuid().ToString("N"))).FullName;
    }

    void RunAfterClose(string mode, string stage, string next)
    {
        string target = Application.ExecutablePath;
        string helper = Path.Combine(stage, "Maintenance.exe");
        File.Copy(target, helper);
        string quote = ((char)34).ToString();
        string args = mode + " " + Process.GetCurrentProcess().Id + " " + quote + target + quote;
        if (next != null) args += " " + quote + next + quote;
        using (Process.Start(new ProcessStartInfo(helper, args) { WorkingDirectory = stage, UseShellExecute = false })) { }
        Close();
    }

    static void WaitForLauncherExit(string value)
    {
        int pid = int.Parse(value);
        Process original = null;
        try { original = Process.GetProcessById(pid); }
        catch (ArgumentException) { }
        if (original != null)
            using (original)
                if (!original.WaitForExit(15000)) throw new IOException(HubName + " 尚未退出。");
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



