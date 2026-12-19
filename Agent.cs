using System.Threading;
using System.ServiceProcess;
using System.Media;
namespace PowerPilot;

partial class Pilot
{
    System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(Machine.Exe);
    Forms.NotifyIcon tray;
    DispatcherTimer pulse;
    DateTime lastScan = DateTime.Now.AddSeconds(-2), lastSync = DateTime.MinValue;
    Dictionary<string, bool> monitors = new();
    DateTime quietSince = DateTime.Now;
    bool busy, saving, quit;
    string wakeStatus = "";
    EventWaitHandle signal;
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--startup"))
        {
            Machine.StartAtLogin(true);
            return 0;
        }
        if (args.Contains("--service"))
        {
            ServiceBase.Run(new PilotService());
            return 0;
        }
        if (args.Contains("--enroll"))
        {
            PilotService.Enroll();
            return 0;
        }
        if (args.Contains("--cleanup"))
        {
            try
            {
                Machine.StartAtLogin(false);
                Machine.Wake(null);
            }
            catch { }
            return 0;
        }
        Machine.Test = args.Contains("--test");
        if (Machine.Test)
            Store.Root = Path.Combine(Environment.CurrentDirectory, "test-" + Guid.NewGuid().ToString("N")[..7]);
        try
        {
            using var m = new Mutex(true, @"Local\PowerPilot." + Machine.Sid + (Machine.Test ? ".Test" : ""), out bool mine);
            if (!mine)
            {
                if (!args.Contains("--tray") && !Machine.Test && EventWaitHandle.TryOpenExisting(@"Local\PowerPilot.Show." + Machine.Sid, out var h))
                {
                    h.Set();
                    if (!EventWaitHandle.TryOpenExisting(@"Local\PowerPilot.V12." + Machine.Sid, out var version))
                        MessageBox.Show("An earlier PowerPilot version is still running. Finish any open edits, then right-click the PowerPilot system tray icon and choose Exit agent. Open version 1.2 again for the time and date pickers.", "PowerPilot 1.2");
                    version?.Dispose();
                }
                return 0;
            }
            Store.Open();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (!Machine.Test)
                app.DispatcherUnhandledException += (_, e) => { e.Handled = true; Store.Log("Error", e.Exception.Message); MessageBox.Show(e.Exception.Message, "PowerPilot"); };
            var w = new Pilot();
            app.MainWindow = w;
            if (Machine.Test)
            {
                w.Tests();
                return 0;
            }
            using var versionSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PowerPilot.V12." + Machine.Sid);
            w.Start(args.Contains("--tray"));
            app.Run();
            GC.KeepAlive(m);
            return 0;
        }
        catch (Exception e) { if (Machine.Test) File.WriteAllText("failure.txt", e.ToString()); else MessageBox.Show(e.Message, "PowerPilot"); return 1; }
    }
    Pilot()
    {
        c = Store.Load();
        Title = "PowerPilot";
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Nirmala UI");
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = Math.Min(1160, SystemParameters.WorkArea.Width - 20);
        Height = Math.Min(842, SystemParameters.WorkArea.Height - 20);
        MinWidth = Math.Min(945, Width);
        MinHeight = Math.Min(620, Height);
        UseLayoutRounding = true;
        Theme();
        View();
    }
    void Start(bool hidden)
    {
        signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PowerPilot.Show." + Machine.Sid);
        tray = new Forms.NotifyIcon { Icon = icon, Text = "PowerPilot", Visible = true };
        tray.DoubleClick += (_, _) => Reveal();
        TrayMenu();
        Closing += (_, e) => { if (!quit) { e.Cancel = true; Hide(); } };
        Application.Current.SessionEnding += (_, _) => { quit = true; tray.Dispose(); };
        if (!hidden)
            Show();
        Sync();
        Store.Log("Agent", "PowerPilot started");
        pulse = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        pulse.Tick += (_, _) => { try { if (signal.WaitOne(0)) Reveal(); UpdateClock(); Tick(); } catch (Exception e) { Store.Log("Error", e.Message); } };
        pulse.Start();
    }
    void Reveal()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }
    void TrayMenu()
    {
        if (tray == null)
            return;
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(T("Open PowerPilot", "PowerPilot खोलें"), null, (_, _) => Reveal());
        menu.Items.Add(c.Paused ? T("Resume", "फिर चालू") : T("Pause all", "सब रोकें"), null, (_, _) => Guard(Pause));
        menu.Items.Add(T("Exit agent", "बंद करें"), null, (_, _) =>
        {
            if (busy || saving || !Auth() || !Ask(T("Stop the tray agent? Signed-in actions will be missed until it starts again. Windows wake tasks and the signed-out service remain configured.", "ट्रे एजेंट बंद करें? लॉगिन वाले कार्य छूट सकते हैं। वेक टास्क और सेवा अलग से चालू रहेंगे।")))
                return;
            quit = true;
            tray.Dispose();
            Application.Current.Shutdown();
        });
        var old = tray.ContextMenuStrip;
        tray.ContextMenuStrip = menu;
        if (old != null)
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(old.Dispose));
    }
    void Notice(string text)
    {
        if (tray != null)
            tray.ShowBalloonTip(6000, "PowerPilot", text, Forms.ToolTipIcon.Info);
    }
    void Sync()
    {
        lastSync = DateTime.Now;
        var next = c.Paused ? null : c.Items.Where(r => r.Action == Act.Wake).Select(r => r.Next(DateTime.Now, c.Holidays)).Min();
        try
        {
            Machine.Timer(null);
            if (next != null || File.Exists(Path.Combine(Store.Root, "wake.flag")))
            {
                wakeStatus = Machine.Wake(next);
                if (next != null)
                    File.WriteAllText(Path.Combine(Store.Root, "wake.flag"), "1");
                else
                    File.Delete(Path.Combine(Store.Root, "wake.flag"));
            }
            else
                wakeStatus = "";
        }
        catch (Exception e)
        {
            Store.Log("Wake", e.Message);
            try
            {
                Machine.Timer(next);
                wakeStatus = next != null ? "Agent timer • keep PowerPilot running" : "Check Windows Task Scheduler";
            }
            catch (Exception err) { wakeStatus = err.Message; }
            Notice(wakeStatus);
        }
        try
        {
            PilotService.Sync(c);
        }
        catch (Exception e) { Store.Log("Service", e.Message); if (c.Offline || File.Exists(Path.Combine(Store.Root, "offline.flag"))) Info(T("Signed-out schedule sync failed. The previous plan may still run. ", "सेवा सिंक नहीं हुई। पुराना प्लान चल सकता है। ") + e.Message); }
        TrayMenu();
    }
    void Commit(string message)
    {
        Store.Save(c);
        Store.Log("Settings", message);
        Sync();
    }
    void Toast(string text)
    {
        Store.Log("Agent", text);
        Notice(text);
    }
    bool MonitorRule(Rule r, DateTime now)
    {
        bool was = monitors.GetValueOrDefault(r.Id);
        bool yes = r.Repeat switch
        {
            Cycle.Idle => Machine.Idle() >= r.Interval,
            Cycle.Quiet => now - quietSince >= TimeSpan.FromMinutes(r.Interval),
            _ => Process.GetProcessesByName(r.ProcessName).Length != 0
        };
        monitors[r.Id] = yes;
        return r.Repeat == Cycle.Exit ? !yes && was : yes && !was;
    }
    HashSet<string> alerts = new();
    void Tick()
    {
        var now = DateTime.Now;
        if (alerts.Count > 10000)
            alerts.Clear();
        if ((now - lastSync).TotalHours >= 6 || now < lastSync)
            Sync();
        if (now.Date != lastScan.Date && page == 0)
            View();
        if ((now - lastScan).TotalSeconds < 1 && now >= lastScan)
            return;
        var from = lastScan.AddTicks(1);
        lastScan = now;
        if (c.Paused)
            return;
        if (from > now || now - from > TimeSpan.FromSeconds(15))
        {
            var oldest = now.AddMinutes(-c.Miss);
            if (c.Miss == 0 || from > now)
                from = now.AddSeconds(-2);
            else if (from < oldest)
                from = oldest;
            quietSince = now;
            Sync();
        }
        if (c.Items.Any(r => r.Enabled && r.Repeat == Cycle.Quiet) && !Machine.Quiet())
            quietSince = now;
        foreach (var r in c.Items.Where(r => r.Enabled).ToList())
        {
            if (r.IsCondition)
            {
                if (!r.On(now) || c.Holidays.Contains(now.Date) || !MonitorRule(r, now))
                    continue;
                if (r.Last.HasValue && (now - r.Last.Value).TotalMinutes < 1)
                    continue;
                Due(r, now);
                continue;
            }
            var at = r.Next(from, c.Holidays);
            if (at == null)
                continue;
            var secs = (at.Value - now).TotalSeconds;
            if (r.Action < Act.Wake && secs > 0)
            {
                foreach (int seconds in new[] { 1800, 900, 300, 60, 10 })
                    if (secs <= seconds && secs > seconds - 3 && alerts.Add(r.Id + at.Value.Ticks + ":" + seconds))
                        Notice(r.Name + " • " + actions[(int)r.Action] + " • " + Time(at.Value));
            }
            int lead = r.Action <= Act.Hibernate || r.Action == Act.Lock ? c.Warning : 0;
            if (secs <= lead && (!(busy || saving) || secs <= 0))
                Due(r, at.Value);
        }
    }
    void Due(Rule r, DateTime at)
    {
        r.Last = at;
        Store.Save(c);
        Sync();
        if (page <= 2)
            View();
        if (r.Action is Act.Wake or Act.Alarm)
        {
            Toast(r.Name + (r.Action == Act.Wake ? " • PC awake" : " • BIOS reminder only"));
            return;
        }
        if (r.AC && !Machine.Plugged)
        {
            Toast(r.Name + " • skipped on battery");
            return;
        }
        if (busy || saving)
        {
            Toast(r.Name + " • skipped during another action");
            return;
        }
        if (r.Action == Act.Lan)
        {
            Machine.Run(r.Action, false, c);
            Toast(r.Name + " • magic packet sent");
            return;
        }
        Execute(r, at, false);
    }
    void Quick(Act a)
    {
        if (!Auth() || busy || saving)
            return;
        if (Ask(T("Start a 10-second countdown for ", "10 सेकंड का टाइमर शुरू करें • ") + actions[(int)a] + "?"))
            Execute(new Rule { Action = a, Name = actions[(int)a] }, DateTime.Now.AddSeconds(10), true);
    }
    bool Blocked() => c.Protected.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(s => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(s)).Length > 0);
    void Sound()
    {
        if (!c.Sound || Machine.Test)
            return;
        try
        {
            if (File.Exists(c.Wave))
                new SoundPlayer(c.Wave).Play();
            else
                SystemSounds.Exclamation.Play();
        }
        catch { }
    }
    async Task<List<Result>> SaveNow()
    {
        if (saving)
            throw new Exception("Save already running");
        saving = true;
        var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var save = Saver.Run(c, cancel.Token);
        try
        {
            var log = await save.WaitAsync(cancel.Token);
            foreach (var row in log)
                Store.Log("Save", row.App + " • " + row.Detail);
            return log;
        }
        catch (Exception e)
        {
            Store.Log("Save", "Unverified • " + e.Message);
            return [new("Save", "Timeout or error • " + e.Message, false)];
        }
        finally
        {
            if (save.IsCompleted)
                saving = false;
            else
                _ = save.ContinueWith(_ => Dispatcher.InvokeAsync(() => saving = false));
        }
    }
    IEnumerable<string> Unverified()
    {
        foreach (var p in Process.GetProcesses())
        {
            string name = null;
            try
            {
                if (p.Id == Environment.ProcessId || p.MainWindowHandle == 0 || p.SessionId != Process.GetCurrentProcess().SessionId)
                    continue;
                var n = p.ProcessName.ToLowerInvariant();
                if (n is "explorer" or "shellexperiencehost" or "startmenuexperiencehost" or "searchhost" or "textinputhost")
                    continue;
                if (c.SaveOffice && n is ("winword" or "excel" or "powerpnt"))
                    continue;
                name = p.ProcessName;
            }
            catch { }
            if (name != null)
                yield return name;
        }
    }
    void Delay(Rule r, int minutes)
    {
        var when = DateTime.Now.AddMinutes(minutes);
        if (when.Second != 0)
            when = when.AddMinutes(1);
        var z = r.Copy();
        z.Name = "↻ " + r.Name;
        z.Id = Guid.NewGuid().ToString("N");
        z.Repeat = Cycle.Once;
        z.Last = z.Skip = z.End = null;
        z.Minute = when.Hour * 60 + when.Minute;
        z.Start = when.Date;
        z.Enabled = true;
        if (c.Conflict(z) || c.Holidays.Contains(z.Start))
            throw new Exception("Snooze time conflicts with another schedule or holiday.");
        c.Items.Add(z);
        Commit("Snoozed until " + when);
        View();
    }
    async void Execute(Rule r, DateTime at, bool quick)
    {
        if (busy)
            return;
        busy = true;
        Window d = null;
        DispatcherTimer tick = null;
        try
        {
            bool force = r.Closing && r.Policy == Mode.Force;
            if (Blocked())
            {
                Toast("Skipped • protected process running");
                return;
            }
            d = Dialog("PowerPilot", 490);
            d.Topmost = true;
            d.ShowInTaskbar = true;
            var label = Txt("", 31, null, true);
            var status = Sub(force ? T("Force enabled • unsaved work may be lost.", "फ़ोर्स चालू है। काम खो सकता है।") : r.Name);
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var go = Btn(T("Run now", "अभी करें"), () => done.TrySetResult(true), "", true);
            var cancel = Btn(T("Cancel", "रद्द करें"), () => d.Close());
            var choices = Row(new[] { 5, 15, 30, 60 }.Select(n => Btn("+" + n + " min", () => { Delay(r, n); d.Close(); })).ToArray());
            d.Content = M(P(Head(actions[(int)r.Action] + (r.Closing ? " • " + modes[(int)r.Policy] : "")), label, status, choices, M(Row(cancel, go), 0, 14)), 24, 24, 24, 24);
            bool closed = false;
            d.Closed += (_, _) => { closed = true; done.TrySetResult(false); };
            bool Valid() => quick || (!c.Paused && c.Items.Contains(r) && r.Enabled);
            var until = at > DateTime.Now.AddSeconds(8) ? at : DateTime.Now.AddSeconds(r.IsCondition ? c.Warning : 10);
            void Count()
            {
                var remain = until - DateTime.Now;
                label.Text = remain.TotalSeconds <= 0 ? "00:00" : remain.ToString(@"mm\:ss");
                if (!Valid() || remain.TotalSeconds < -15 || r.Repeat == Cycle.Idle && Machine.Idle() < r.Interval || r.Repeat == Cycle.Quiet && DateTime.Now - quietSince < TimeSpan.FromMinutes(r.Interval))
                    done.TrySetResult(false);
                else if (remain.TotalSeconds <= 0)
                    done.TrySetResult(true);
            }
            tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            tick.Tick += (_, _) => Count();
            Count();
            tick.Start();
            d.Show();
            d.Activate();
            Sound();
            if (!await done.Task)
            {
                Toast("Cancelled • " + r.Name);
                return;
            }
            tick.Stop();
            go.IsEnabled = false;
            choices.IsEnabled = false;
            if (r.Closing)
            {
                label.Text = T("Checking files…", "फ़ाइलें जाँच रहे हैं…");
                var log = await SaveNow();
                if (closed || !Valid())
                    return;
                var issues = log.Where(t => !t.OK).Select(t => t.App + " • " + t.Detail).Concat(Unverified().Distinct()).ToList();
                if (issues.Count > 0)
                {
                    var text = string.Join("\n", issues.Take(8));
                    Store.Log("Review", text);
                    if (r.Policy == Mode.Safe)
                    {
                        Toast(T("Cancelled • check open apps", "रद्द • ऐप जाँचें"));
                        d.Close();
                        Info(T("Safe mode cancelled the action. Review these apps:\n", "सुरक्षित मोड में कार्रवाई रुकी। ये ऐप जाँचें\n") + text);
                        return;
                    }
                    if (r.Policy == Mode.Smart)
                    {
                        d.Topmost = false;
                        label.Text = T("Review files", "फ़ाइलें जाँचें");
                        status.Text = text;
                        var choice = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                        d.Closed += (_, _) => choice.TrySetResult(0);
                        d.Content = Scroll(M(P(Head(label.Text), Sub(status.Text), Btn(T("Continue without force", "बिना फ़ोर्स जारी रखें"), () => choice.TrySetResult(1)), M(Btn(T("Force anyway • possible data loss", "फ़ोर्स करें • काम खो सकता है"), () => { if (Ask("Force close all applications?")) choice.TrySetResult(2); }, "", false, red), 0, 8), M(Btn(T("Delay 15 min", "15 मिनट बाद"), () => { Delay(r, 15); d.Close(); }), 0, 8), M(Btn(T("Cancel", "रद्द करें"), d.Close), 0, 8)), 20, 20, 20, 20));
                        if (await Task.WhenAny(choice.Task, Task.Delay(120000)) != choice.Task || choice.Task.Result == 0)
                            return;
                        force = choice.Task.Result == 2;
                    }
                }
            }
            if (closed || !Valid() || Blocked() || r.AC && !Machine.Plugged)
                return;
            d.Close();
            Store.Log("Power", r.Name + " • requested " + r.Action + (force ? " • force" : ""));
            Machine.Run(r.Action, force, c);
        }
        catch (Exception e) { Toast("Stopped • " + e.Message); }
        finally { tick?.Stop(); if (d != null && d.IsVisible) d.Close(); busy = false; }
    }
}



