namespace PowerPilot;

partial class Pilot
{
    void ListPage()
    {
        Add(Pair(P(Head(T("Power ON time", "पावर ऑन का समय")), Txt(T("Wake this PC from Hibernate or Sleep.", "इस पीसी को हाइबरनेट या स्लीप से जगाएँ।"), 13, muted)), Btn(T("Set Power ON time", "पावर ऑन समय चुनें"), () => Edit(null, Act.Wake), "\uE706", true)));
        Add(Pair(Txt(T("All schedules", "सभी शेड्यूल") + "   ·   " + c.Items.Count, 18, null, true), H(Btn(T("Workday pair", "काम के दिन"), PairDialog, "\uE787", false, accent), M(Btn(c.Paused ? T("Resume", "फिर शुरू") : T("Pause all", "सब रोकें"), Pause, c.Paused ? "\uE768" : "\uE769"), 8))));
        if (c.Items.Count == 0)
            Add(Box(P(Head(T("Plan your workweek", "सप्ताह की योजना बनाएँ")), Sub(T("Create a morning wake and an evening hibernation together, or add an individual schedule. No actions run until you save one.", "सुबह जगाने और शाम को हाइबरनेट के समय एक साथ चुनें। सेव करने के बाद ही शेड्यूल चलेगा।")), Btn(T("Set up working days", "सोम से शुक्र सेट करें"), PairDialog, "\uE710", true)), 25));
        foreach (var r in c.Items.OrderByDescending(r => r.Enabled).ThenBy(r => r.Minute))
        {
            var at = r.Next(DateTime.Now, c.Holidays);
            var when = r.IsCondition ? r.Repeat == Cycle.Exit ? r.ProcessName : r.Interval + " min" : Time(DateTime.Today.AddMinutes(r.Minute));
            var details = repeats[(int)r.Repeat] + (r.Repeat == Cycle.Weekly ? "  " + string.Join(" ", week.Where((_, i) => (r.Days & (1 << i)) != 0)) : "");
            var title = P(Txt(r.Name, 16, null, true), M(Txt(actions[(int)r.Action] + "   •   " + details + (r.Closing ? "   •   " + modes[(int)r.Policy] : ""), 12, muted), 0, 4));
            var timer = P(Txt(when, 16, null, true), M(Txt(!r.Enabled ? T("Disabled", "बंद") : at.HasValue ? Day(at.Value) : r.IsCondition ? T("Conditional", "शर्त पर") : T("Finished", "पूरा"), 12, muted), 0, 4));
            timer.Width = 120;
            var tools = H(Small(r.Enabled ? "\uE73E" : "\uE739", T("Enable / disable", "चालू / बंद"), () => { if (!Auth()) return; if (!r.Enabled && !ConfirmRule(r)) return; r.Enabled = !r.Enabled; Commit("Toggled " + r.Name); View(); }, r.Enabled ? green : muted),
             Small("\uE70F", T("Edit", "बदलें"), () => Edit(r)), Small("\uE8C8", T("Duplicate", "कॉपी"), () => { var dupe = r.Copy(); dupe.Id = Guid.NewGuid().ToString("N"); dupe.Name += " 2"; Edit(dupe); }),
             Small("\uE893", T("Skip next", "अगली बार छोड़ें"), () => { if (!Auth()) return; if (at == null) { Info(T("No upcoming timed event.", "अगला समय नहीं है।")); return; } r.Skip = at; Commit("Skipped " + r.Name + " " + at); View(); }),
             Small("\uE74D", T("Delete", "हटाएँ"), () => { if (Auth() && Ask(T("Delete schedule? ", "शेड्यूल हटाएँ? ") + r.Name)) { c.Items.Remove(r); Commit("Deleted " + r.Name); View(); } }, red));
            Add(Box(Pair(Pair(M(Sym(Glyph(r.Action), Hue(r.Action), 23), 0, 0, 16), title, true), H(timer, tools)), 17), 10);
        }
        Add(Sub(T("Wake runs from sleep or hibernation. A BIOS reminder only records a time for manual firmware setup.", "वेक स्लीप या हाइबरनेट से काम करता है। BIOS रिमाइंडर सिर्फ़ मैन्युअल सेटअप का समय दिखाता है।")));
    }
    void Pause()
    {
        if (!Auth())
            return;
        c.Paused = !c.Paused;
        Commit(c.Paused ? "Paused" : "Resumed");
        View();
    }
    bool ConfirmRule(Rule r)
    {
        if (r.Closing && r.Policy == Mode.Force && !Ask(T("Force mode can discard unsaved work in every running app, including other sessions. Allow forced closure for this rule?", "फ़ोर्स मोड में दूसरे यूज़र सहित सभी ऐप का बिना सेव हुआ काम खो सकता है। इस नियम के लिए अनुमति दें?")))
            return false;
        if (r.Action == Act.Lan)
        {
            Machine.Packet(c.Mac);
            System.Net.IPAddress.Parse(c.Broadcast);
        }
        return true;
    }
    int ParseTime(string value)
    {
        if (!DateTime.TryParseExact(value.Trim(), new[] { "H:mm", "HH:mm", "h:mm tt", "hh:mm tt" }, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var d))
            throw new Exception(T("Enter a time like 08:00 or 7:30 PM.", "08:00 या 7:30 PM जैसा समय लिखें।"));
        return d.Hour * 60 + d.Minute;
    }
    void PairDialog()
    {
        if (!Auth())
            return;
        var d = Dialog(T("Workday pair", "काम के दिन"));
        var on = Input(Time(DateTime.Today.AddHours(8)));
        var off = Input(Time(DateTime.Today.AddHours(19)));
        var action = Pick([actions[3], actions[2], actions[0]], 0);
        var note = Sub(T("Wake requires sleep or hibernation. With shutdown, configure the BIOS separately or schedule a LAN sender.", "वेक के लिए स्लीप या हाइबरनेट ज़रूरी है। शटडाउन चुनने पर BIOS या LAN अलग से सेट करें।"));
        var save = Btn(T("Save both schedules", "दोनों सेव करें"), () =>
        {
            var a = new Rule { Action = action.SelectedIndex == 0 ? Act.Hibernate : action.SelectedIndex == 1 ? Act.Sleep : Act.Shutdown, Minute = ParseTime(off.Text), Name = T("End of workday", "काम समाप्त") };
            var b = new Rule { Action = a.Action == Act.Shutdown ? Act.Alarm : Act.Wake, Minute = ParseTime(on.Text), Name = T("Start of workday", "काम शुरू") };
            if (a.Minute == b.Minute || c.Conflict(a) || c.Conflict(b))
                throw new Exception("Conflicting times.");
            if (a.Action == Act.Shutdown && !Ask(T("Morning will be a reminder only. Firmware setup is required and may not support weekdays. Continue?", "सुबह के लिए सिर्फ़ रिमाइंडर बनेगा। BIOS में सेटअप ज़रूरी है। आगे बढ़ें?")))
                return;
            c.Items.AddRange([a, b]);
            Commit("Workday pair created");
            d.Close();
            View(1);
        }, "\uE74E", true);
        d.Content = M(P(Head(T("Monday to Friday", "सोमवार से शुक्रवार")), Row(Field(T("Morning • turn on", "सुबह चालू"), ClockField(on, 480)), Field(T("Evening • finish", "शाम बंद"), ClockField(off, 1140))), Field(T("Evening action", "शाम का काम"), action), note, save), 24, 24, 24, 24);
        d.ShowDialog();
    }
    Rule NewMorning(Rule r, int minute)
    {
        if (minute == r.Minute)
            throw new Exception(T("Choose different times for the two actions.", "दोनों समय अलग रखें।"));
        var next = r.Copy();
        next.Id = Guid.NewGuid().ToString("N");
        next.Minute = minute;
        next.Policy = Mode.Safe;
        next.AC = false;
        next.Action = r.Action == Act.Shutdown ? Act.Alarm : Act.Wake;
        if (r.Repeat == Cycle.Once && minute < r.Minute)
            next.Start = r.Start.AddDays(1);
        next.Name = actions[(int)next.Action] + " · " + r.Name[..Math.Min(r.Name.Length, 48)];
        next.Validate();
        if (next.Enabled && next.Next(DateTime.Now, c.Holidays) == null)
            throw new Exception(T("No upcoming Power ON time in this date range.", "इस अवधि में आगे का पावर ऑन समय चुनें।"));
        if (c.Conflict(next))
            throw new Exception(T("A schedule already uses this Power ON time. Leave it blank to keep the existing schedule.", "इस समय पर दूसरा शेड्यूल है। पुराना रखना है तो पावर ऑन का समय खाली छोड़ें।"));
        return next;
    }
    void Edit(Rule src = null, Act initial = Act.Hibernate, DateTime? date = null)
    {
        if (!Auth())
            return;
        var r = src?.Copy() ?? new Rule { Action = initial, Start = date ?? DateTime.Today, Repeat = date == null ? Cycle.Working : Cycle.Once, Minute = initial == Act.Wake ? 480 : 1140 };
        bool exists = c.Items.Any(z => z.Id == r.Id);
        var d = Dialog(exists ? T("Edit schedule", "शेड्यूल बदलें") : T("New schedule", "नया शेड्यूल"), 560);
        var name = Input(r.Name);
        var act = Pick(actions, (int)r.Action);
        var rep = Pick(repeats, (int)r.Repeat);
        var mode = Pick(modes, (int)r.Policy);
        var time = Input(Time(DateTime.Today.AddMinutes(r.Minute)));
        var every = Input(r.Interval.ToString());
        var process = Input(r.ProcessName);
        var start = CalendarField(r.Start, "StartDate");
        var end = CalendarField(r.End, "EndDate");
        var clearEnd = Small("\uE711", T("Clear end date", "अंतिम तारीख हटाएँ"), () => { end.SelectedDate = null; end.Text = ""; });
        var days = week.Select((s, i) => Check(s, (r.Days & (1 << i)) != 0)).ToArray();
        var weekly = Row(days);
        var ac = Check(T("Only on AC power", "केवल AC पावर पर"), r.AC);
        var enabled = Check(T("Enabled", "चालू"), r.Enabled);
        var step = Field("", every);
        var pro = Field(T("Process name, e.g. blender", "ऐप का नाम जैसे blender"), process);
        var pol = Field(T("Shutdown policy", "शटडाउन मोड"), mode);
        var msg = Sub("");
        var tm = Field(T("Local time", "स्थानीय समय"), ClockField(time, r.Minute));
        var morning = Input("");
        morning.Name = "MorningTime";
        var placeholder = M(Txt(T("e.g. 8:00 AM", "जैसे 8:00 AM"), 14, muted), 12);
        placeholder.IsHitTestVisible = false;
        var slot = new Grid();
        slot.Children.Add(ClockField(morning, 480, true));
        slot.Children.Add(placeholder);
        var onField = Field("", slot);
        var times = Row(tm, onField);
        var hint = Sub("");
        var onLabel = (TextBlock)onField.Children[0];
        onLabel.Foreground = B(green);
        void Explain()
        {
            placeholder.Visibility = morning.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            bool bios = act.SelectedIndex == (int)Act.Shutdown;
            hint.Text = bios ? T("Full shutdown requires BIOS setup. The second time only creates a BIOS reminder.", "शटडाउन के बाद BIOS सेटअप ज़रूरी है। दूसरा समय केवल BIOS रिमाइंडर बनाएगा।")
                : rep.SelectedIndex == (int)Cycle.Once ? T("An earlier Power ON time wakes the PC the next day.", "पहले का पावर ऑन समय अगले दिन पीसी जगाएगा।")
                : T("Both times use the selected days. Leave Power ON blank for a single action.", "दोनों समय चुने हुए दिनों पर लागू होंगे। सिर्फ़ एक काम के लिए पावर ऑन खाली छोड़ें।");
        }
        morning.TextChanged += (_, _) => Explain();
        var finish = Field(T("End date • optional", "अंतिम तारीख • वैकल्पिक"), Pair(end, clearEnd));
        void Show(FrameworkElement x, bool show) => x.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        void Refresh()
        {
            var x = (Act)act.SelectedIndex;
            var y = (Cycle)rep.SelectedIndex;
            Show(weekly, y == Cycle.Weekly);
            Show(pol, x <= Act.Restart);
            bool pair = (x is Act.Hibernate or Act.Sleep or Act.Shutdown) && y <= Cycle.Monthly;
            Show(times, y < Cycle.Idle);
            times.Columns = pair ? 2 : 1;
            Show(onField, pair);
            Show(hint, pair);
            onLabel.Text = x == Act.Shutdown ? T("Power ON • BIOS note only", "पावर ऑन • सिर्फ़ BIOS नोट") : exists ? T("Add Power ON time (optional)", "पावर ऑन समय जोड़ें (वैकल्पिक)") : T("Power ON time (optional)", "पावर ऑन समय (वैकल्पिक)");
            ((TextBlock)tm.Children[0]).Text = x switch
            {
                Act.Wake => T("Power ON time", "पावर ऑन समय"),
                Act.Hibernate => T("Hibernate time", "हाइबरनेट समय"),
                Act.Sleep => T("Sleep time", "स्लीप समय"),
                Act.Shutdown => T("Shutdown time", "शटडाउन समय"),
                _ => T("Local time", "स्थानीय समय")
            };
            Explain();
            Show(finish, y != Cycle.Once);
            Show(step, y == Cycle.Hours || y == Cycle.Idle || y == Cycle.Quiet);
            Show(pro, y == Cycle.Exit);
            Show(ac, x != Act.Alarm && x != Act.Wake);
            ((TextBlock)step.Children[0]).Text = y == Cycle.Hours ? T("Every X hours (1–24)", "हर X घंटे (1–24)") : T("Minutes (1–1440)", "मिनट (1–1440)");
            msg.Text = x switch
            {
                Act.Alarm => T("Reminder only. Set the actual power-on time manually in BIOS. Weekdays may be unavailable.", "सिर्फ़ रिमाइंडर। वास्तविक समय BIOS में अलग से सेट करें।"),
                Act.Wake => T("Wakes this PC from sleep or hibernation. For a full shutdown, see Power on.", "स्लीप या हाइबरनेट से जगाएँ। शटडाउन के लिए पावर ऑन देखें।"),
                Act.Lan => T("Sends a magic packet to the target in Power on. This sender must be awake.", "पावर ऑन में दिए पीसी को पैकेट भेजता है। भेजने वाला पीसी चालू रखें।"),
                Act.Shutdown or Act.Restart => mode.SelectedIndex switch { 2 => T("Force can discard unsaved files after the warning.", "फ़ोर्स मोड से काम खो सकता है।"), 1 => T("Review unresolved saves. No response cancels the action.", "सेव में समस्या पर पुष्टि ज़रूरी है।"), _ => T("Cancel if a save fails or an unverified window remains.", "सेव की पुष्टि न होने पर रद्द करें।") },
                _ => T("Uses local Windows time. Holiday exceptions apply.", "Windows का स्थानीय समय। छुट्टियाँ लागू होंगी।")
            };
        }
        act.SelectionChanged += (_, _) =>
        {
            if (act.SelectedIndex == (int)Act.Wake && !exists && time.Text == Time(DateTime.Today.AddHours(19)))
                time.Text = string.IsNullOrWhiteSpace(morning.Text) ? Time(DateTime.Today.AddHours(8)) : morning.Text;
            Refresh();
        };
        rep.SelectionChanged += (_, _) => Refresh();
        mode.SelectionChanged += (_, _) => Refresh();
        Refresh();
        var save = Btn(T("Save schedule", "शेड्यूल सेव करें"), () =>
        {
            r.Action = (Act)act.SelectedIndex;
            r.Repeat = (Cycle)rep.SelectedIndex;
            r.Policy = r.Closing ? (Mode)mode.SelectedIndex : Mode.Safe;
            r.Name = string.IsNullOrWhiteSpace(name.Text) ? actions[(int)r.Action] + " · " + repeats[(int)r.Repeat] : name.Text.Trim();
            r.Start = start.SelectedDate ?? throw new Exception("Choose start date.");
            r.End = r.Repeat == Cycle.Once ? null : end.SelectedDate;
            r.Enabled = enabled.IsChecked == true;
            r.AC = ac.IsChecked == true && ac.IsVisible;
            r.Minute = r.IsCondition ? 0 : ParseTime(time.Text);
            r.Days = days.Select((b, i) => b.IsChecked == true ? 1 << i : 0).Sum();
            r.ProcessName = System.IO.Path.GetFileNameWithoutExtension(process.Text.Trim());
            r.Interval = step.IsVisible ? int.Parse(every.Text) : 1;
            r.Skip = null;
            r.Last = null;
            r.Validate();
            if (!r.IsCondition && r.Enabled && r.Next(DateTime.Now, c.Holidays) == null)
                throw new Exception(T("No future time. Check dates, days and holidays.", "आगे का समय चुनें।"));
            if (c.Conflict(r))
                throw new Exception(T("Another power event uses this time. Change it first.", "इस समय पर दूसरा नियम है। समय बदलें।"));
            Rule paired = null;
            if (onField.Visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(morning.Text))
            {
                paired = NewMorning(r, ParseTime(morning.Text));
                if (paired.Action == Act.Alarm && !Ask(T("Power ON after shutdown needs a separate BIOS alarm. Save this time as a reminder only?", "शटडाउन के बाद BIOS अलार्म अलग से लगाना होगा। सिर्फ़ रिमाइंडर सेव करें?")))
                    return;
            }
            if (r.Enabled && !ConfirmRule(r))
                return;
            c.Items.RemoveAll(x => x.Id == r.Id);
            c.Items.Add(r);
            if (paired != null)
                c.Items.Add(paired);
            Commit("Saved " + r.Name);
            d.Close();
            View(1);
        }, "\uE74E", true);
        d.Content = Scroll(M(P(Head(T("Schedule details", "शेड्यूल की जानकारी")), Field(T("Name • optional", "नाम • वैकल्पिक"), name), Row(Field(T("Action", "कार्य"), act), Field(T("Repeat", "दोहराएँ"), rep)), weekly, step, pro, times, hint, Row(Field(T("Start date", "शुरू की तारीख"), start), finish), pol, msg, Row(enabled, ac), M(Row(Btn(T("Cancel", "रद्द करें"), d.Close), save), 0, 12)), 24, 20, 24, 24));
        d.ShowDialog();
    }
    void Countdown()
    {
        if (!Auth())
            return;
        var d = Dialog(T("Countdown", "टाइमर"), 400);
        var minutes = Input("30");
        var act = Pick(actions.Take(4).ToArray(), 0);
        var b = Btn(T("Start timer", "शुरू करें"), () =>
        {
            int n = int.Parse(minutes.Text);
            if (n < 1 || n > 1440)
                throw new Exception("1–1440 minutes");
            var at = DateTime.Now.AddMinutes(n);
            if (at.Second > 0)
                at = at.AddMinutes(1);
            var r = new Rule { Start = at.Date, Action = (Act)act.SelectedIndex, Minute = at.Hour * 60 + at.Minute, Name = T("Countdown", "टाइमर"), Repeat = Cycle.Once };
            if (c.Paused || c.Conflict(r))
                throw new Exception("Paused or conflicting schedule.");
            c.Items.Add(r);
            Commit("Countdown set");
            d.Close();
            View(0);
        }, "", true);
        d.Content = M(P(Field(T("Action", "कार्य"), act), Field(T("Minutes • rounded up to next minute", "मिनट • अगले पूरे मिनट तक"), minutes), b), 22, 22, 22, 22);
        d.ShowDialog();
    }
}



