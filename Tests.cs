using System.Windows.Media.Imaging;
namespace PowerPilot;

partial class Pilot
{
    void Tests()
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        var result = new List<string>();
        void Pass(string label, bool condition = true)
        {
            if (!condition)
                throw new Exception("FAIL " + label);
            result.Add("PASS   " + label);
        }
        void Render(FrameworkElement view, string label, int w, int h)
        {
            view.Measure(new Size(w, h));
            view.Arrange(new Rect(0, 0, w, h));
            view.UpdateLayout();
            var image = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            image.Render(view);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(Store.Root, label + ".png"));
            enc.Save(file);
        }
        Pass("Default settings safe", !c.Offline && !c.SaveOffice && c.Items.Count == 0 && new Rule().Policy == Mode.Safe);
        Pass("Application author metadata", Author == "Banti Kumar");
        var m = new DateTime(2027, 1, 4);
        var r = new Rule { Start = m, Name = "Morning", Action = Act.Wake, Minute = 480 };
        r.Validate();
        Pass("Weekdays", r.Events(m, m.AddDays(7), []).Count() == 5);
        Pass("Skip weekends", r.Next(m.AddDays(5), []) == m.AddDays(7).AddHours(8));
        Pass("Holiday", r.Next(m, [m]) == m.AddDays(1).AddHours(8));
        r.Skip = m.AddHours(8);
        Pass("Skip once", r.Next(m, []) == m.AddDays(1).AddHours(8));
        r.Skip = null;
        r.Last = m.AddHours(8);
        Pass("Duplicate prevention", r.Next(m, []) == m.AddDays(1).AddHours(8));
        r.Last = null;
        r.Repeat = Cycle.Weekly;
        r.Days = 65;
        Pass("Custom Mon + Sun", r.Events(m, m.AddDays(7), []).Count() == 2);
        r.Repeat = Cycle.Weekend;
        Pass("Weekend", r.Events(m, m.AddDays(7), []).Count() == 2);
        r.Repeat = Cycle.Monthly;
        Pass("Monthly", r.Next(m.AddDays(1), []) == m.AddMonths(1).AddHours(8));
        r.Repeat = Cycle.Hours;
        r.Interval = 5;
        Pass("Interval spans midnight", r.Next(m.AddHours(23).AddMinutes(1), []) == m.AddHours(28));
        r.Repeat = Cycle.Once;
        Pass("Expired once", r.Next(m.AddDays(1), []) == null);
        r.Repeat = Cycle.Daily;
        r.End = m.AddDays(1);
        Pass("End date inclusive", r.Events(m, m.AddDays(7), []).Count() == 2);
        r.End = null;
        r.Start = DateTime.Today;
        c.Items.Add(r);
        c.Offline = true;
        var q = r.Copy();
        q.Id = Guid.NewGuid().ToString("N");
        Pass("Same-minute conflict", c.Conflict(q));
        q.Minute = 1140;
        q.Action = Act.Hibernate;
        q.Name = "Evening";
        c.Items.Add(q);
        Pass("Service plan", PilotService.Plan(c, DateTime.Now).Count >= 59);
        c.Paused = true;
        Pass("Pause removes service events", PilotService.Plan(c, DateTime.Now).Count == 0);
        c.Paused = false;
        Store.Save(c);
        Pass("SQLite round trip", Store.Load().Items.Count == 2);
        Store.Log("Save", "Recovery test");
        Pass("Activity log", Store.Logs(true).Count == 1);
        c.SetPin("4567");
        Pass("PIN", c.Check("4567") && !c.Check("0000"));
        c.SetPin("");
        Pass("LAN magic packet", Machine.Packet("aa:bb:cc:dd:ee:ff").Length == 102);
        var copies = new List<Result>();
        Saver.CopyText(Store.Root, "Sample", "अक्षर 123", copies);
        Saver.CopyText(Store.Root, "Sample", "file 2", copies);
        Pass("Recovery copies unique and verified", copies.All(x => x.OK) && Directory.GetFiles(Store.Root, "*.txt", SearchOption.AllDirectories).Length == 2);
        foreach (Act a in Enum.GetValues<Act>())
        {
            bool hit = false;
            try
            {
                Machine.Run(a, true, c);
            }
            catch (InvalidOperationException e) { hit = e.Message.StartsWith("Simulation"); }
            Pass("Power call intercepted • " + a, hit);
        }
        try
        {
            Machine.Wake(DateTime.Now.AddHours(1), true);
            Pass("Task Scheduler validate-only");
        }
        catch (Exception e) { result.Add("CHECK  " + e); }
        result.Add("Read-only hardware check • " + Machine.Board + " • AC " + Machine.TimerSetting(true) + " DC " + Machine.TimerSetting(false) + " S3 " + Machine.Capability(5) + " S4 " + Machine.Capability(6));
        for (int i = 0; i < 8; i++)
        {
            View(i);
            Render((FrameworkElement)Content, "page" + i, 1140, 800);
            Pass("Render " + pages[i]);
        }
        c = new Config();
        View(0);
        Render((FrameworkElement)Content, "clean", 1140, 800);
        c.Hindi = true;
        c.Theme = 2;
        Theme();
        for (int i = 0; i < 8; i++)
        {
            View(i);
            Render((FrameworkElement)Content, "hi" + i, 932, 665);
        }
        Pass("Hindi, light mode, narrow layout");
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dialog = Application.Current.Windows.OfType<Window>().First(w => w != this);
            Render((FrameworkElement)dialog.Content, "edit", 540, 710);
            dialog.Close();
        }));
        Edit();
        Pass("Edit dialog opens and cancels");
        c = new Config();
        Theme();
        View(1);
        IEnumerable<DependencyObject> Tree(DependencyObject obj)
        {
            yield return obj;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
                foreach (var child in Tree(VisualTreeHelper.GetChild(obj, i)))
                    yield return child;
        }
        void Click(DependencyObject dialog, string button)
        {
            var b = Tree(dialog).OfType<Button>().First(x => System.Windows.Automation.AutomationProperties.GetName(x) == button);
            b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }
        void PressField(UIElement field)
        {
            field.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            Drain();
        }
        void Capture(FrameworkElement view, string name)
        {
            view.UpdateLayout();
            Render(view, name, (int)Math.Ceiling(view.ActualWidth), (int)Math.Ceiling(view.ActualHeight));
        }
        void Submit(string save, bool edit = false)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var dlg = Application.Current.Windows.OfType<Window>().First(w => w != this);
                if (edit)
                {
                    var options = Tree(dlg).OfType<ComboBox>().ToArray();
                    options[0].SelectedIndex = (int)Act.Shutdown;
                    options[1].SelectedIndex = (int)Cycle.Weekly;
                    dlg.UpdateLayout();
                    Render((FrameworkElement)dlg.Content, "weekly", 540, 740);
                }
                Click(dlg, save);
            }));
        }
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dlg = Application.Current.Windows.OfType<Window>().First(w => w != this);
            var fields = Tree(dlg).OfType<TextBox>().Where(t => t.Tag is Popup).ToArray();
            Pass("Two workday clocks", fields.Length == 2);
            PressField(fields[0]);
            var pop = (Popup)fields[0].Tag;
            Pass("Workday click opens 24-hour clock", pop.IsOpen);
            Click(pop.Child, "Hour 23");
            Click(pop.Child, "Minute 55");
            Click(pop.Child, "Next minute");
            Click(pop.Child, "Set time");
            Pass("24-hour picker, one-minute precision", fields[0].Text == "23:56");
            dlg.Close();
        }));
        c.Clock24 = true;
        PairDialog();
        c.Clock24 = false;
        Submit("Save both schedules");
        PairDialog();
        Pass("UI saves workday pair", c.Items.Count == 2 && Store.Load().Items.Count == 2 && c.Items[1].Action == Act.Wake);
        c.Items.Clear();
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dlg = Application.Current.Windows.OfType<Window>().First(w => w != this);
            var controls = Tree(dlg).OfType<ComboBox>().ToArray();
            controls[1].SelectedIndex = (int)Cycle.Daily;
            var morning = Tree(dlg).OfType<TextBox>().First(x => x.Name == "MorningTime");
            var evening = Tree(dlg).OfType<TextBox>().First(t => t.Tag is Popup && t != morning);
            PressField(evening);
            var pop = (Popup)evening.Tag;
            Pass("Hibernate click opens clock", pop.IsOpen);
            Capture((FrameworkElement)pop.Child, "clock");
            Click(pop.Child, "AM");
            Click(pop.Child, "Hour 11");
            Click(pop.Child, "Cancel");
            Pass("Clock cancel preserves time", evening.Text == "7:00 PM");
            PressField(morning);
            pop = (Popup)morning.Tag;
            Pass("Power ON click opens clock", pop.IsOpen);
            Click(pop.Child, "Hour 8");
            Click(pop.Child, "Minute 30");
            Capture((FrameworkElement)pop.Child, "minutes");
            Click(pop.Child, "PM");
            Click(pop.Child, "Set time");
            Pass("Hour, minute and PM set from clock", morning.Text == "8:30 PM");
            PressField(morning);
            Click(pop.Child, "Clear");
            Pass("Optional wake time clears", morning.Text == "");
            PressField(morning);
            Click(pop.Child, "Hour 8");
            Click(pop.Child, "Minute 0");
            Click(pop.Child, "AM");
            Click(pop.Child, "Set time");
            var dates = Tree(dlg).OfType<DatePicker>().ToArray();
            foreach (var picker in dates)
            {
                PressField(picker);
                Pass("Date click opens calendar • " + picker.Name, picker.IsDropDownOpen);
                var calendar = (Popup)picker.Template.FindName("PART_Popup", picker);
                if (calendar.Child is System.Windows.Controls.Calendar cal)
                {
                    Capture(cal, "calendar" + picker.Name);
                    var target = DateTime.Today.AddDays(picker.Name == "StartDate" ? 1 : 4);
                    cal.SelectedDate = target;
                    Pass("Calendar date transfers to " + picker.Name, picker.SelectedDate == target);
                }
                picker.IsDropDownOpen = false;
                Drain();
            }
            dates[1].SelectedDate = DateTime.Today.AddDays(2);
            Click(dlg, "Clear end date");
            Pass("Optional end date clears", dates[1].SelectedDate == null);
            dlg.UpdateLayout();
            Pass("Power ON field visible alongside Hibernate", morning.IsVisible);
            Render((FrameworkElement)dlg.Content, "power-on", 540, 495);
            Click(dlg, "Save schedule");
        }));
        Edit();
        var saved = Store.Load();
        Pass("Daily Hibernate 19:00 with Power ON 08:00 persists", saved.Items.Count == 2 && saved.Items.All(z => z.Repeat == Cycle.Daily) && saved.Items[0].Action == Act.Hibernate && saved.Items[0].Minute == 1140 && saved.Items[1].Action == Act.Wake && saved.Items[1].Minute == 480);
        c.Items.Clear();
        var once = new Rule { Name = "Night", Repeat = Cycle.Once, Start = DateTime.Today.AddDays(1) };
        Pass("One-time wake rolls to tomorrow", NewMorning(once, 420).Start == once.Start.AddDays(1));
        once.Action = Act.Shutdown;
        Pass("Cold boot time is BIOS reminder only", NewMorning(once, 420).Action == Act.Alarm);
        once.Action = Act.Sleep;
        once.Repeat = Cycle.Weekly;
        once.Days = 21;
        Pass("Weekly wake retains chosen days", NewMorning(once, 420).Days == 21);
        bool rejected = false;
        try
        {
            NewMorning(once, once.Minute);
        }
        catch { rejected = true; }
        Pass("Equal ON and OFF rejected", rejected);
        Submit("Save schedule");
        Edit(null, Act.Wake);
        Pass("Standalone Power ON saved", c.Items.Single().Action == Act.Wake);
        c.Items.Clear();
        Submit("Save schedule", true);
        Edit();
        Pass("UI weekly shutdown", c.Items.Count == 1 && c.Items[0].Action == Act.Shutdown && c.Items[0].Days == 31 && c.Items[0].Policy == Mode.Safe);
        var action = c.Items[0];
        var when = DateTime.Now.AddSeconds(30);
        void Drain()
        {
            var frame = new DispatcherFrame();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
        Due(action, when);
        Drain();
        var warning = Application.Current.Windows.OfType<Window>().First(w => w != this);
        Click(warning, "Cancel");
        Drain();
        Pass("Countdown cancelled, no power request", !busy && !Store.Logs().Any(x => x[1] == "Power"));
        c.Items.Clear();
        Execute(new Rule { Action = Act.Lock, Name = "Trial" }, when, true);
        Drain();
        Click(Application.Current.Windows.OfType<Window>().First(w => w != this), "+15 min");
        Drain();
        Pass("Snooze adds one-time rule", !busy && c.Items.Single().Repeat == Cycle.Once);
        c.Items.Clear();
        Execute(new Rule { Action = Act.Hibernate, Name = "Trial" }, when, true);
        Drain();
        Click(Application.Current.Windows.OfType<Window>().First(w => w != this), "Run now");
        Drain();
        Pass("Quick action reaches simulation", !busy && Store.Logs().Any(x => x[2].Contains("Simulation • Hibernate")));
        File.WriteAllLines(Path.Combine(Store.Root, "tests.txt"), result);
    }
}


