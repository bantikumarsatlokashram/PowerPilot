using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
namespace PowerPilot;

partial class Pilot
{
    DateTime? nextTime; DateTime monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
    void Add(FrameworkElement e, int gap = 16) => body.Children.Add(M(e, 0, 0, 0, gap));
    Viewbox Sky()
    {
        var canvas = new Canvas { Width = 900, Height = 195, ClipToBounds = true, Background = new LinearGradientBrush(B("#242052").Color, B("#6556C9").Color, 12) };
        void Paint(string path, string color)
        {
            canvas.Children.Add(new Path { Data = Geometry.Parse(path), Fill = B(color) });
        }
        var glow = new Ellipse { Width = 660, Height = 320, Fill = new RadialGradientBrush(B("#EEACD2").Color, B("#005954ED").Color) };
        Canvas.SetLeft(glow, 182);
        Canvas.SetTop(glow, -19);
        canvas.Children.Add(glow);
        Random rng = new(39);
        for (int i = 0; i < 76; i++)
        {
            double r = i % 6 == 0 ? 2.4 : 1.4;
            var star = new Ellipse { Width = r, Height = r, Fill = Brushes.White, Opacity = rng.NextDouble() * .8 + .2 };
            Canvas.SetLeft(star, rng.Next(235, 896));
            Canvas.SetTop(star, rng.Next(8, 120));
            canvas.Children.Add(star);
        }
        Paint("M 435,78 A 35,35 0 1 1 505,78 A 35,35 0 1 1 435,78", "#FFF0CF");
        Paint("M 0,150 L 120,145 245,129 281,137 340,103 363,112 414,85 448,97 489,81 520,98 572,64 620,97 647,92 692,114 731,99 900,125 900,200 0,200 Z", "#7566C0");
        Paint("M 0,172 L 184,132 246,144 308,114 340,119 370,106 420,135 502,105 513,108 591,86 620,101 639,98 724,138 900,100 900,200 0,200 Z", "#5547AA");
        Paint("M 0,159 L 112,144 180,156 235,145 315,160 384,130 416,137 473,128 510,122 555,131 633,103 701,123 818,135 900,119 900,200 0,200 Z", "#3D3787");
        Paint("M 0,174 Q 120,142 213,169 T 410,165 Q 490,154 552,145 T 715,146 L 900,114 900,200 0,200 Z", "#302C72");
        for (int x = 280; x < 700; x += rng.Next(3, 9))
        {
            int y = (int)(182 + Math.Sin(x / 55d) * 9) - (x - 280) / 12;
            int h = rng.Next(8, 29);
            Paint($"M{x},{y - h} l-4,{h} 8,0 Z", "#282560");
        }
        Paint("M0,180 L234,169 301,178 393,181 457,184 516,176 590,160 674,145 798,138 900,121 900,200 0,200Z", "#282560");
        canvas.Children.Add(new Rectangle { Width = 900, Height = 195, Fill = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 0), GradientStops = new() { new(B("#F0242052").Color, 0), new(B("#00242052").Color, .44), new(B("#00392E91").Color, .59), new(B("#DB332B80").Color, 1) } } });
        return new Viewbox { Child = canvas, Stretch = Stretch.Fill };
    }
    void UpdateClock()
    {
        if (clock == null)
            return;
        var now = DateTime.Now;
        clock.Text = Time(now);
        date.Text = now.ToString("dddd, d MMMM yyyy", culture);
        var left = nextTime.HasValue ? nextTime.Value - now : TimeSpan.Zero;
        if (left < TimeSpan.Zero)
            left = TimeSpan.Zero;
        count.Text = !nextTime.HasValue ? "—  —" : left.Days > 0 ? $"{left.Days}d {left.Hours}h" : left.ToString(@"hh\:mm\:ss");
        double a = 2 * Math.PI * Math.Clamp(nextTime.HasValue ? left.TotalDays : 1, .001, .99999);
        var f = new PathFigure { StartPoint = new Point(69, 5) };
        f.Segments.Add(new ArcSegment(new Point(69 + 64 * Math.Sin(a), 69 - 64 * Math.Cos(a)), new Size(64, 64), 0, a > Math.PI, SweepDirection.Clockwise, true));
        arc.Data = new PathGeometry([f]);
    }
    void Home()
    {
        var events = c.Paused ? [] : c.Upcoming(DateTime.Now).ToList();
        var first = events.FirstOrDefault();
        nextTime = first.rule == null ? null : first.at;
        var hero = new Grid { Height = 195 };
        hero.Children.Add(Sky());
        clock = Txt("", 49, "White", true);
        date = Txt("", 15, "#ECEBFF");
        count = Txt("", 21, "White", true);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        var info = P(Txt(T("LOCAL TIME", "स्थानीय समय"), 12, "#D6D4FF", true), clock, date);
        info.VerticalAlignment = VerticalAlignment.Center;
        hero.Children.Add(M(info, 30));
        var ring = new Grid { Width = 138, Height = 138, HorizontalAlignment = HorizontalAlignment.Right };
        ring.Children.Add(new Ellipse { Stroke = B("#448F98FF"), StrokeThickness = 6, Margin = new Thickness(5), Fill = B("#44232154") });
        arc = new Path { Stroke = B(nextTime == null ? "#AFABFF" : "#7FFFE4"), StrokeThickness = 6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        ring.Children.Add(arc);
        var cap = Txt(first.rule == null ? T("No timer", "टाइमर नहीं") : actions[(int)first.rule.Action], 12, "#E5E4FF", true);
        cap.HorizontalAlignment = HorizontalAlignment.Center;
        var ci = P(cap, M(count, 0, 3));
        ci.VerticalAlignment = VerticalAlignment.Center;
        ring.Children.Add(ci);
        hero.Children.Add(M(ring, 0, 0, 32));
        hero.SizeChanged += (_, _) => hero.Clip = new RectangleGeometry(new Rect(0, 0, hero.ActualWidth, 195), 18, 18);
        Add(hero);
        Border Metric(Act a, string name, string val, string hint, Action click)
        {
            string color = Hue(a);
            var box = Box(P(H(Sym(Glyph(a), color, 17), M(Txt(name, 13, muted, true), 9)), M(Txt(val, 22, ink, true), 0, 9), M(Txt(hint, 12, muted), 0, 3)), 17);
            box.Cursor = System.Windows.Input.Cursors.Hand;
            box.MouseLeftButtonUp += (_, _) => Guard(click);
            return box;
        }
        Border NewMetric(Act a, string label)
        {
            var ev = events.FirstOrDefault(x => x.rule.Action == a);
            return Metric(a, label, ev.rule == null ? T("Not set", "तय नहीं") : Time(ev.at), ev.rule == null ? T("Set a time  →", "समय चुनें  →") : Day(ev.at), () => Edit(ev.rule, a));
        }
        Add(Row(NewMetric(Act.Shutdown, T("Next shutdown", "अगला शटडाउन")), NewMetric(Act.Wake, T("Next Power ON", "अगला पावर ऑन")),
         Metric(Act.Lock, T("Active schedules", "सक्रिय शेड्यूल"), (c.Paused ? 0 : c.Items.Count(r => r.Enabled && (r.IsCondition || r.Next(DateTime.Now, c.Holidays) != null))).ToString(), T("Manage schedules  →", "शेड्यूल देखें  →"), () => View(1)),
         Metric(Act.Hibernate, T("Auto save", "ऑटो सेव"), c.SaveOffice || c.Code || c.Notes ? T("Enabled", "चालू") : T("Off", "बंद"), T("Choose apps  →", "ऐप चुनें  →"), () => View(3))));
        var quick = Enum.GetValues<Act>().Where(a => a is Act.Shutdown or Act.Restart or Act.Sleep or Act.Hibernate or Act.Lock).Select(a => (FrameworkElement)Btn(actions[(int)a], () => Quick(a), Glyph(a), false, Hue(a))).ToArray();
        Add(Box(P(Pair(Head(T("Quick actions", "तुरंत कार्रवाई")), M(Btn(T("Countdown", "टाइमर"), Countdown, "\uE916", false, accent), 0, -5, 0, 9)), Row(quick)), 16));
        var ws = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
        Add(Box(P(Pair(Head(T("This week", "इस सप्ताह")), M(Btn(T("Open planner  →", "प्लान खोलें  →"), () => { monday = ws; View(2); }, "", false, accent), 0, -4, 0, 9)), Week(ws, false)), 16));
        Add(Pair(Txt(T("Wake timers on AC", "AC पर वेक टाइमर") + "   •   " + TimerName(Machine.TimerSetting(true)), 13, muted), Btn(T("Power on setup", "पावर ऑन सेटअप"), () => View(4), "\uE945")));
    }
    UniformGrid Week(DateTime start, bool full)
    {
        return Row(Enumerable.Range(0, 7).Select(i =>
        {
            var day = start.AddDays(i);
            bool today = day == DateTime.Today;
            var p = P(Txt(week[i] + "  " + day.Day, 13, today ? accent : muted, true));
            var events = c.Range(day, day.AddDays(1).AddTicks(-1)).ToList();
            if (c.Holidays.Contains(day))
                p.Children.Add(M(Txt(T("Holiday", "छुट्टी"), 12, amber), 0, 10));
            else if (events.Count == 0)
                p.Children.Add(M(Txt("—", 14, muted), 0, 8));
            foreach (var x in events.Take(full ? 100 : 2))
            {
                var t = Txt((full ? actions[(int)x.rule.Action] + "\n" : "") + Time(x.at), 12, c.Paused ? muted : Hue(x.rule.Action), true);
                t.ToolTip = x.rule.Name;
                t.Cursor = System.Windows.Input.Cursors.Hand;
                t.MouseLeftButtonUp += (_, e) => { e.Handled = true; Guard(() => Edit(x.rule)); };
                p.Children.Add(M(t, 0, 9));
            }
            if (full)
            {
                var plus = Small("\uE710", "Add", () => Edit(null, Act.Hibernate, day));
                plus.HorizontalAlignment = HorizontalAlignment.Left;
                p.Children.Add(M(plus, 0, 16));
            }
            return Box(p, 9, today ? tint : soft, 10, false);
        }).ToArray());
    }
    void Planner()
    {
        Add(Pair(Txt($"{monday:d MMM yyyy}   –   {monday.AddDays(6):d MMM yyyy}", 19, ink, true), H(Small("\uE76B", "Previous", () => { monday = monday.AddDays(-7); View(); }), M(Btn(T("Today", "आज"), () => { monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7)); View(); }), 5), Small("\uE76C", "Next", () => { monday = monday.AddDays(7); View(); }))));
        Add(Week(monday, true));
        Add(Sub(T("Select a time to edit it. Conditional rules appear under Schedules. Past runs are in Activity.", "समय बदलने के लिए उस पर क्लिक करें। शर्तों वाले नियम शेड्यूल में और पुराने रन गतिविधि में मिलेंगे।")));
        var cal = new System.Windows.Controls.Calendar { SelectionMode = CalendarSelectionMode.MultipleRange, DisplayDate = monday, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.White, Foreground = Brushes.Black };
        foreach (var date in c.Holidays)
            cal.SelectedDates.Add(date);
        var pick = Btn(T("Save exceptions", "छुट्टियाँ सेव करें"), () => { if (!Auth()) return; c.Holidays = cal.SelectedDates.ToHashSet(); Commit("Holiday calendar updated"); View(); }, "", true);
        Add(Box(Pair(cal, M(P(Head(T("Holiday exceptions", "छुट्टियाँ")), Sub(T("Ctrl + click dates to exclude them from all automatic rules. BIOS alarms are separate.", "Ctrl दबाकर तारीखें चुनें। उन दिनों कोई स्वचालित नियम नहीं चलेगा। BIOS अलार्म अलग है।")), pick), 24), true)));
    }
}


