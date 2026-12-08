using System;
using System.Collections.Concurrent;
using System.IO;
using BepInEx;
using UnityEngine;

[BepInPlugin("ling.ifz.savebridge", "IFZ Mod Hub Save Bridge", "1.0.0")]
public sealed class IFZSaveBridge : BaseUnityPlugin
{
    readonly ConcurrentQueue<string> requests = new ConcurrentQueue<string>();
    FileSystemWatcher watcher;
    string saves;

    void Awake()
    {
        string data = Application.persistentDataPath;
        saves = Path.Combine(data, "Saves");
        string queue = Directory.CreateDirectory(Path.Combine(data, SaveBridgeProtocol.DirectoryName)).FullName;
        if ((File.GetAttributes(queue) & FileAttributes.ReparsePoint) != 0)
        {
            Logger.LogWarning("Save bridge queue is linked; refusing to watch it.");
            return;
        }
        watcher = new FileSystemWatcher(queue, "*.ask") { NotifyFilter = NotifyFilters.FileName };
        watcher.Created += delegate (object sender, FileSystemEventArgs args) { Enqueue(args.FullPath); };
        watcher.Renamed += delegate (object sender, RenamedEventArgs args) { Enqueue(args.FullPath); };
        watcher.EnableRaisingEvents = true;
        Logger.LogInfo("Save bridge ready");
    }

    void OnDestroy()
    {
        if (watcher != null) watcher.Dispose();
    }

    void Enqueue(string path)
    {
        if (SaveBridgeProtocol.IsRequest(path) && requests.Count < 32) requests.Enqueue(path);
    }

    void Update()
    {
        string ask;
        if (!requests.TryDequeue(out ask)) return;
        string work = Path.ChangeExtension(ask, ".work");
        try { File.Move(ask, work); }
        catch (IOException) { return; }
        string result = "failed";
        try
        {
            if ((File.GetAttributes(work) & FileAttributes.ReparsePoint) == 0)
                result = SaveBridgeProtocol.ProcessRequest(work, saves, VisibleInLoadScreen, LoadSaveElement.DeleteSave);
        }
        catch (Exception error) { Logger.LogWarning(error); }
        string temp = Path.ChangeExtension(ask, ".out");
        try
        {
            File.WriteAllText(temp, result);
            File.Move(temp, Path.ChangeExtension(ask, ".result"));
        }
        catch (IOException error) { Logger.LogWarning(error); }
        finally
        {
            try { File.Delete(work); File.Delete(temp); }
            catch (IOException error) { Logger.LogWarning(error); }
        }
    }

    static bool VisibleInLoadScreen(string target)
    {
        foreach (var row in UnityEngine.Object.FindObjectsByType<LoadSaveElement>(FindObjectsSortMode.None))
            if (row.isActiveAndEnabled && !string.IsNullOrEmpty(row.DirPath) &&
                string.Equals(Path.GetFullPath(row.DirPath), target, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}


