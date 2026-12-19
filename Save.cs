using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;
namespace PowerPilot;

record Result(string App, string Detail, bool OK = true);
static class Saver
{
    [DllImport("oleaut32.dll", PreserveSig = false)] static extern void GetActiveObject(ref Guid cls, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    public static string Unique(string dir, string app, string name)
    {
        var path = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd"), app);
        Directory.CreateDirectory(path);
        return Path.Combine(path, DateTime.Now.ToString("HHmmss_fff") + "_" + Guid.NewGuid().ToString("N")[..8] + "_" + name);
    }
    static void Office(string app, string prog, string ext, int fmt, Config s, List<Result> log, CancellationToken cancel)
    {
        Guid cls = Type.GetTypeFromProgID(prog + ".Application", true).GUID;
        GetActiveObject(ref cls, 0, out object obj);
        dynamic host = obj;
        dynamic docs = app switch
        {
            "Word" => host.Documents,
            "Excel" => host.Workbooks,
            _ => host.Presentations
        };
        int n = docs.Count;
        for (int i = n; i >= 1; i--)
        {
            cancel.ThrowIfCancellationRequested();
            try
            {
                dynamic d = docs[i];
                if (Convert.ToBoolean(d.Saved))
                {
                    log.Add(new(app, (string)d.Name + " • unchanged"));
                    continue;
                }
                if (Convert.ToBoolean(d.ReadOnly))
                {
                    log.Add(new(app, (string)d.Name + " • read only", false));
                    continue;
                }
                string path = d.Path;
                if (string.IsNullOrWhiteSpace(path))
                {
                    if (Convert.ToBoolean(d.HasVBProject))
                        throw new Exception("Macro content • choose a format manually.");
                    string newName = Unique(s.Recovery, app, "Untitled." + ext);
                    cancel.ThrowIfCancellationRequested();
                    if (app == "Word")
                        d.SaveAs2(newName, fmt);
                    else
                        d.SaveAs(newName, fmt);
                    if (!File.Exists(newName))
                        throw new Exception("File creation not verified");
                }
                else
                {
                    string full = d.FullName;
                    if (!File.Exists(full))
                        throw new Exception("Cloud or inaccessible file • save manually");
                    if (s.Backup)
                        File.Copy(full, Unique(s.Recovery, app, Path.GetFileName(full)), false);
                    cancel.ThrowIfCancellationRequested();
                    d.Save();
                }
                string saved = d.FullName;
                bool ok = Convert.ToBoolean(d.Saved) && File.Exists(saved) && new FileInfo(saved).Length > 0;
                log.Add(new(app, (ok ? "Saved • " : "Unverified • ") + saved, ok));
            }
            catch (Exception e) { log.Add(new(app, e.Message, false)); }
        }
        if (n == 0)
            log.Add(new(app, "No editable documents found", false));
    }
    public static void CopyText(string dir, string app, string value, List<Result> log)
    {
        var path = Unique(dir, app, "Recovery.txt");
        File.WriteAllText(path, value);
        log.Add(new(app, "Text copy • " + path, File.ReadAllText(path) == value));
    }
    static void Notepad(IntPtr window, Config s, List<Result> log)
    {
        var root = AutomationElement.FromHandle(window);
        var doc = root.FindFirst(TreeScope.Descendants, new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document), new PropertyCondition(AutomationElement.ClassNameProperty, "Edit")));
        if (doc == null || !doc.TryGetCurrentPattern(TextPattern.Pattern, out var p))
            throw new Exception("No readable editor");
        string value = ((TextPattern)p).DocumentRange.GetText(-1);
        if (value.Length > 0)
            CopyText(s.Recovery, "Notepad", value, log);
        log.Add(new("Notepad", "Check other tabs and original files before shutdown.", false));
    }
    static void Code(Config c, List<Result> log, CancellationToken token)
    {
        var dir = Path.Combine(Store.Root, "Bridge");
        var clients = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.ready").Where(f => DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromSeconds(12)).ToArray() : [];
        if (clients.Length == 0)
            throw new Exception("Install the PowerPilot VS Code extension and reload the editor.");
        foreach (var file in clients)
        {
            var id = Guid.NewGuid().ToString("N");
            var response = Path.Combine(dir, id + ".json");
            File.WriteAllText(file + ".request", id);
            for (int t = 0; t < 80 && !File.Exists(response); t++)
            {
                token.ThrowIfCancellationRequested();
                Thread.Sleep(100);
            }
            if (!File.Exists(response))
                throw new Exception("Editor did not respond");
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllText(response));
                foreach (var item in json.RootElement.EnumerateArray())
                {
                    if (item.TryGetProperty("text", out var txt))
                        CopyText(c.Recovery, "VS Code", txt.GetString(), log);
                    log.Add(new("VS Code", item.GetProperty("detail").GetString(), item.GetProperty("ok").GetBoolean()));
                }
            }
            finally { File.Delete(response); }
        }
        log.Add(new("VS Code", "Only connected windows checked. Review other editors.", false));
    }
    public static Task<List<Result>> Run(Config s, CancellationToken token)
    {
        var tcs = new TaskCompletionSource<List<Result>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var log = new List<Result>();
            try
            {
                foreach (var (exe, app, prog, ext, fmt) in new[] { ("WINWORD", "Word", "Word", "docx", 16), ("EXCEL", "Excel", "Excel", "xlsx", 51), ("POWERPNT", "PowerPoint", "PowerPoint", "pptx", 24), ("notepad", "Notepad", "", "", 0), ("Code", "VS Code", "", "", 0) })
                {
                    token.ThrowIfCancellationRequested();
                    var processes = Process.GetProcessesByName(exe).Where(p => p.SessionId == Process.GetCurrentProcess().SessionId).ToArray();
                    if (processes.Length == 0)
                        continue;
                    try
                    {
                        if (app == "VS Code" && s.Code)
                            Code(s, log, token);
                        else if (app == "Notepad" && s.Notes)
                        {
                            foreach (var p in processes)
                                if (p.MainWindowHandle != 0)
                                    Notepad(p.MainWindowHandle, s, log);
                            if (!log.Any(x => x.App == app))
                                log.Add(new(app, "No accessible window", false));
                        }
                        else if (prog != "" && s.SaveOffice)
                        {
                            Office(app, prog, ext, fmt, s, log, token);
                            if (processes.Length > 1)
                                log.Add(new(app, "Multiple instances • check other windows", false));
                        }
                        else
                            log.Add(new(app, "Auto save is off • check work manually", false));
                    }
                    catch (Exception e) { log.Add(new(app, e.Message, false)); }
                }
                tcs.TrySetResult(log);
            }
            catch (Exception e) { tcs.TrySetException(e); }
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return tcs.Task;
    }
}
