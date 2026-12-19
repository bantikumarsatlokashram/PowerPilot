using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Automation;
namespace PowerPilot;

partial class Pilot
{
    DatePicker CalendarField(DateTime? value, string name)
    {
        var picker = new DatePicker
        {
            Name = name,
            SelectedDate = value,
            MinHeight = 38,
            FontSize = 14,
            Padding = new Thickness(4),
            Background = B(soft),
            Foreground = B(ink),
            DisplayDateStart = new DateTime(2000, 1, 1),
            DisplayDateEnd = new DateTime(2099, 12, 31),
            Cursor = Cursors.Hand,
            FirstDayOfWeek = DayOfWeek.Monday,
            Language = System.Windows.Markup.XmlLanguage.GetLanguage(c.Hindi ? "hi-IN" : CultureInfo.CurrentCulture.IetfLanguageTag)
        };
        var dayStyle = new Style(typeof(CalendarDayButton));
        dayStyle.Setters.Add(new Setter(WidthProperty, 34d));
        dayStyle.Setters.Add(new Setter(HeightProperty, 30d));
        dayStyle.Setters.Add(new Setter(FontSizeProperty, 14d));
        var calendarStyle = new Style(typeof(System.Windows.Controls.Calendar));
        calendarStyle.Setters.Add(new Setter(System.Windows.Controls.Calendar.CalendarDayButtonStyleProperty, dayStyle));
        calendarStyle.Setters.Add(new Setter(FontSizeProperty, 15d));
        calendarStyle.Setters.Add(new Setter(BackgroundProperty, Brushes.White));
        calendarStyle.Setters.Add(new Setter(ForegroundProperty, Brushes.Black));
        picker.CalendarStyle = calendarStyle;
        // The native icon already toggles the calendar. Extend that action to the entire text area.
        picker.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (picker.IsDropDownOpen || picker.Template.FindName("PART_Button", picker) is Button b && b.IsMouseOver)
                return;
            e.Handled = true;
            picker.Focus();
            picker.IsDropDownOpen = !picker.IsDropDownOpen;
        };
        picker.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F4 || e.Key == Key.Space)
            {
                e.Handled = true;
                picker.IsDropDownOpen = !picker.IsDropDownOpen;
            }
        };
        return picker;
    }

    Grid ClockField(TextBox input, int fallback, bool optional = false)
    {
        var host = new Grid();
        input.Padding = new Thickness(10, 8, 36, 8);
        input.Cursor = Cursors.Hand;
        input.ToolTip = T("Click to pick a time • Tab to type", "घड़ी खोलने के लिए क्लिक करें • लिखने के लिए Tab");
        host.Children.Add(input);
        var icon = M(Sym("\uE823", accent, 17), 0, 0, 12);
        icon.HorizontalAlignment = HorizontalAlignment.Right;
        icon.IsHitTestVisible = false;
        host.Children.Add(icon);
        var pop = new Popup { PlacementTarget = input, Placement = PlacementMode.Bottom, VerticalOffset = 3, StaysOpen = false, AllowsTransparency = true };
        host.Children.Add(pop);
        input.Tag = pop;
        var panel = Box(null, 14, card, 16);
        panel.Width = 292;
        panel.Focusable = true;
        System.Windows.Documents.TextElement.SetFontFamily(panel, FontFamily);
        pop.Child = panel;
        int h = 0, m = 0;
        bool minute = false;
        var dial = new Canvas { Width = 236, Height = 236, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand };
        var instruction = Txt("", 13, muted, true);
        Button hour = null, minutes = null, am = null, pm = null;
        hour = Btn("", () => { minute = false; Draw(); });
        minutes = Btn("", () => { minute = true; Draw(); });
        am = Btn("AM", () => { h %= 12; Draw(); });
        pm = Btn("PM", () => { h = h % 12 + 12; Draw(); });
        var adjust = H(Small("\uE738", T("Previous minute", "एक मिनट कम"), () => Step(-1)), Small("\uE710", T("Next minute", "एक मिनट आगे"), () => Step(1)));
        void Step(int delta)
        {
            minute = true;
            m = (m + delta + 60) % 60;
            Draw();
        }
        void Close()
        {
            pop.IsOpen = false;
            input.Focus();
            input.SelectAll();
        }
        void Set()
        {
            input.Text = Time(DateTime.Today.AddHours(h).AddMinutes(m));
            Close();
        }
        void Style(Button b, string text, bool active, string name, double size)
        {
            b.Background = B(active ? violet : soft);
            b.Content = Txt(text, size, active ? "#FFFFFF" : ink, true);
            b.Padding = new Thickness(8, 3, 8, 3);
            b.MinHeight = 38;
            AutomationProperties.SetName(b, name);
        }
        void Place(FrameworkElement element, double x, double y, double width, double height)
        {
            element.Width = width;
            element.Height = height;
            Canvas.SetLeft(element, x - width / 2);
            Canvas.SetTop(element, y - height / 2);
            dial.Children.Add(element);
        }
        Point Polar(double angle, double radius) => new(118 + Math.Sin(angle) * radius, 118 - Math.Cos(angle) * radius);
        void SelectValue(int value)
        {
            if (minute)
                m = value;
            else
            {
                h = c.Clock24 ? value : h / 12 * 12 + value % 12;
                minute = true;
            }
            Draw();
        }
        void Draw()
        {
            int displayed = c.Clock24 ? h : (h + 11) % 12 + 1;
            Style(hour, displayed.ToString("00"), !minute, "Hours", 21);
            Style(minutes, m.ToString("00"), minute, "Minutes", 21);
            Style(am, "AM", h < 12, "AM", 13);
            Style(pm, "PM", h >= 12, "PM", 13);
            instruction.Text = minute ? T("Select minute", "मिनट चुनें") : T("Select hour", "घंटा चुनें");
            dial.Children.Clear();
            Place(new Ellipse { Fill = B(bg) }, 118, 118, 236, 236);
            for (int i = 0; i < 60; i++)
            {
                var pt = Polar(i * Math.PI / 30, 112);
                double r = i % 5 == 0 ? 3 : 1.6;
                Place(new Ellipse { Fill = B(i % 5 == 0 ? muted : edge) }, pt.X, pt.Y, r, r);
            }
            double angle = minute ? m * Math.PI / 30 : h * Math.PI / 6;
            var end = Polar(angle, !minute && c.Clock24 && h >= 12 ? 60 : 92);
            dial.Children.Add(new Line { X1 = 118, Y1 = 118, X2 = end.X, Y2 = end.Y, Stroke = B(violet), StrokeThickness = 2.6 });
            Place(new Ellipse { Fill = B(violet) }, 118, 118, 10, 10);
            Place(new Ellipse { Fill = B(violet) }, end.X, end.Y, minute && m % 5 != 0 ? 12 : 31, minute && m % 5 != 0 ? 12 : 31);
            for (int i = 0; i < (!minute && c.Clock24 ? 24 : 12); i++)
            {
                int value = minute ? i * 5 : (!c.Clock24 && i == 0 ? 12 : i);
                var pt = Polar(i * Math.PI / 6, i >= 12 ? 60 : 92);
                bool selected = value == (minute ? m : displayed);
                var label = Txt(value.ToString(minute || c.Clock24 ? "00" : "0"), i >= 12 ? 12 : 14, selected ? "#FFFFFF" : i >= 12 ? muted : ink, true);
                label.TextAlignment = TextAlignment.Center;
                var hit = new Button { Content = label, Background = Brushes.Transparent, Padding = new Thickness(0), Cursor = Cursors.Hand, Focusable = false };
                AutomationProperties.SetName(hit, (minute ? "Minute " : "Hour ") + value);
                hit.Click += (_, e) => { e.Handled = true; SelectValue(value); };
                // Minute labels leave room for all sixty tick positions around the rim.
                Place(hit, pt.X, pt.Y, minute ? 22 : 30, minute ? 20 : 30);
            }
        }
        dial.MouseLeftButtonDown += (_, e) =>
        {
            var p = e.GetPosition(dial);
            double dx = p.X - 118, dy = p.Y - 118, dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 24 || dist > 119)
                return;
            double turns = Math.Atan2(dx, -dy) / (2 * Math.PI) + 1;
            int v = minute ? (int)Math.Round(turns * 60) % 60 : (int)Math.Round(turns * 12) % 12 + (c.Clock24 && dist < 76 ? 12 : 0);
            e.Handled = true;
            SelectValue(v);
        };
        var readout = H(hour, M(Txt(":", 22, muted, true), 5, 0, 5), minutes);
        hour.Width = 54;
        minutes.Width = 54;
        am.Width = 47;
        pm.Width = 47;
        var top = Pair(readout, c.Clock24 ? Badge("24 h", accent) : H(am, M(pm, 5)));
        var cancel = Btn(T("Cancel", "रद्द करें"), Close);
        var ok = Btn(T("Set time", "समय चुनें"), Set, "", true);
        var clear = Btn(T("Clear", "हटाएँ"), () => { input.Text = ""; Close(); }, "", false, muted);
        foreach (var b in new[] { cancel, ok, clear })
            b.Padding = new Thickness(4, 6, 4, 6);
        panel.Child = P(top, M(Pair(instruction, adjust), 2, 8, 2, 6), dial, M(optional ? Row(clear, cancel, ok) : Row(cancel, ok), 0, 12));
        panel.PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Escape:
                    Close();
                    break;
                case Key.Enter:
                    Set();
                    break;
                case Key.Left:
                    minute = false;
                    Draw();
                    break;
                case Key.Right:
                    minute = true;
                    Draw();
                    break;
                case Key.Up:
                case Key.Down:
                    int n = e.Key == Key.Up ? 1 : -1;
                    if (minute)
                        Step(n);
                    else
                    {
                        h = (h + n + 24) % 24;
                        Draw();
                    }
                    break;
                default:
                    return;
            }
            e.Handled = true;
        };
        void OpenClock()
        {
            int initial = fallback;
            if (!string.IsNullOrWhiteSpace(input.Text))
            {
                try
                {
                    initial = ParseTime(input.Text);
                }
                catch (Exception) { initial = fallback; }
            }
            h = initial / 60;
            m = initial % 60;
            minute = false;
            input.Focus();
            input.SelectAll();
            Draw();
            pop.IsOpen = true;
        }
        pop.Opened += (_, _) => panel.Focus();
        input.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; OpenClock(); };
        input.PreviewKeyDown += (_, e) => { if (e.Key == Key.F4 || e.Key == Key.Down) { e.Handled = true; OpenClock(); } };
        input.Unloaded += (_, _) => pop.IsOpen = false;
        return host;
    }
}

