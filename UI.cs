global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Controls.Primitives;
global using System.Windows.Threading;
global using System.Globalization;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.IO.Path;
namespace PowerPilot;

partial class Pilot : Window
{
    Config c;
    string T(string en, string hi) => c.Hindi ? hi : en;
    static SolidColorBrush B(string color)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        b.Freeze();
        return b;
    }
    bool dark;
    string bg, side, card, edge, ink, muted, soft, tint, accent, green, red, amber;
    const string violet = "#6555E8";
    string[] actions => c.Hindi ? ["शटडाउन", "रीस्टार्ट", "स्लीप", "हाइबरनेट", "पावर ऑन (वेक)", "लॉक", "LAN से जगाएँ", "BIOS अलार्म"] : ["Shutdown", "Restart", "Sleep", "Hibernate", "Power ON (Wake)", "Lock", "Wake on LAN", "BIOS reminder"];
    string[] repeats => c.Hindi ? ["एक बार", "रोज़", "सोम – शुक्र", "शनि और रवि", "सप्ताह के दिन चुनें", "मासिक", "हर कुछ घंटे", "निष्क्रिय होने पर", "ऐप बंद होने पर", "CPU और नेटवर्क शांत"] : ["Once", "Every day", "Working days", "Weekends", "Weekly • custom days", "Monthly", "Every X hours", "After idle time", "When an app exits", "Low CPU & network"];
    string[] modes => c.Hindi ? ["सुरक्षित", "स्मार्ट", "फ़ोर्स"] : ["Safe", "Smart", "Force"];
    string[] week => c.Hindi ? ["सोम", "मंगल", "बुध", "गुरु", "शुक्र", "शनि", "रवि"] : ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
    string[] pages => c.Hindi ? ["डैशबोर्ड", "शेड्यूल", "साप्ताहिक प्लान", "ऑटो सेव", "पावर ऑन", "गतिविधि", "सेटिंग्स", "मदद"] : ["Dashboard", "Schedules", "Weekly planner", "Auto save", "Power on", "Activity", "Settings", "Help"];
    string[] icons = ["\uE80F", "\uE823", "\uE787", "\uE74E", "\uE945", "\uE81C", "\uE713", "\uE897"];
    string Glyph(Act a) => new[] { "\uE7E8", "\uE777", "\uE708", "\uE74C", "\uE706", "\uE72E", "\uE968", "\uE823" }[(int)a];
    string Hue(Act a) => a switch { Act.Shutdown => red, Act.Wake or Act.Lan => green, Act.Restart or Act.Alarm => amber, _ => accent };
    CultureInfo culture => CultureInfo.GetCultureInfo(c.Hindi ? "hi-IN" : "en-US");
    string Time(DateTime d) => d.ToString(c.Clock24 ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
    string Day(DateTime d) => d.Date == DateTime.Today ? T("Today", "आज") : d.Date == DateTime.Today.AddDays(1) ? T("Tomorrow", "कल") : d.ToString("ddd, d MMM", culture);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr win, int attr, ref int value, int size);
    void Theme()
    {
        dark = c.Theme == 1 || c.Theme == 0 && (int)(Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")?.GetValue("AppsUseLightTheme") ?? 0) == 0;
        (bg, side, card, edge, ink, muted, soft, tint, accent, green, red, amber) = dark ?
         ("#0C1020", "#101527", "#161D32", "#293149", "#F2F4FD", "#A6B0CB", "#202940", "#292754", "#ACA2FF", "#55DEBF", "#FF8A9E", "#FFD18B") :
         ("#F3F5FC", "#FAFBFF", "#FFFFFF", "#DDE3F0", "#172038", "#596783", "#EEF1FA", "#EAE7FF", "#5946CD", "#087760", "#BF3456", "#925407");
        Background = B(bg);
        Foreground = B(ink);
        int v = dark ? 1 : 0;
        DwmSetWindowAttribute(new WindowInteropHelper(this).EnsureHandle(), 20, ref v, 4);
        Resources.Clear();
        Resources[SystemColors.WindowBrushKey] = B(card);
        Resources[SystemColors.WindowTextBrushKey] = B(ink);
        Resources[SystemColors.ControlBrushKey] = B(soft);
        Resources[SystemColors.ControlTextBrushKey] = B(ink);
        Resources[SystemColors.HighlightBrushKey] = B(violet);
        Resources[SystemColors.HighlightTextBrushKey] = Brushes.White;
        Resources[typeof(Button)] = XamlReader.Parse("""
   <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="Button">
   <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
   <Border Name="b" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}" CornerRadius="9" BorderThickness="1" BorderBrush="Transparent">
   <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center"/></Border>
   <ControlTemplate.Triggers>
   <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#8482FF"/><Setter TargetName="b" Property="Opacity" Value="0.86"/></Trigger>
   <Trigger Property="IsPressed" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.62"/></Trigger>
   <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#998AFF"/></Trigger>
   <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.4"/></Trigger>
   </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
   """);
    }
    static StackPanel P(params UIElement[] elements)
    {
        var s = new StackPanel();
        foreach (var e in elements)
            if (e != null)
                s.Children.Add(e);
        return s;
    }
    static StackPanel H(params UIElement[] elements)
    {
        var s = P(elements);
        s.Orientation = Orientation.Horizontal;
        return s;
    }
    static TEl M<TEl>(TEl e, double l = 0, double t = 0, double r = 0, double b = 0) where TEl : FrameworkElement
    {
        e.Margin = new Thickness(l, t, r, b);
        return e;
    }
    static Grid Pair(UIElement a, UIElement b, bool leftFixed = false)
    {
        var g = new Grid();
        var star = new GridLength(1, GridUnitType.Star);
        g.ColumnDefinitions.Add(new()
        {
            Width = leftFixed ? GridLength.Auto : star
        });
        g.ColumnDefinitions.Add(new()
        {
            Width = leftFixed ? star : GridLength.Auto
        });
        Grid.SetColumn(b, 1);
        g.Children.Add(a);
        g.Children.Add(b);
        return g;
    }
    static UniformGrid Row(params FrameworkElement[] children)
    {
        var g = new UniformGrid { Rows = 1, Columns = children.Length, Margin = new Thickness(-6, 0, -6, 0) };
        foreach (var e in children)
        {
            M(e, 6, 0, 6, e.Margin.Bottom);
            g.Children.Add(e);
        }
        return g;
    }
    TextBlock Txt(string s, double size = 14, string color = null, bool bold = false) => new() { Text = s, FontSize = size, Foreground = B(color ?? ink), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    TextBlock Sym(string s, string color = null, double size = 18)
    {
        var t = Txt(s, size, color);
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.TextWrapping = TextWrapping.NoWrap;
        return t;
    }
    Border Box(UIElement child, double pad = 18, string fill = null, double radius = 15, bool line = true) => new() { Child = child, Padding = new Thickness(pad), Background = B(fill ?? card), CornerRadius = new CornerRadius(radius), BorderBrush = B(edge), BorderThickness = new Thickness(line ? 1 : 0) };
    Border Badge(string s, string col = null)
    {
        var b = Box(Txt(s, 12, col ?? muted, true), 0, soft, 7, false);
        b.Padding = new Thickness(10, 5, 10, 5);
        b.VerticalAlignment = VerticalAlignment.Center;
        b.HorizontalAlignment = HorizontalAlignment.Left;
        return b;
    }
    Button Btn(string s, Action fn, string glyph = "", bool primary = false, string color = null)
    {
        var col = color ?? (primary ? "#FFFFFF" : ink);
        var b = new Button { Background = B(primary ? violet : soft), Foreground = B(col), Padding = new Thickness(14, 9, 14, 9), HorizontalContentAlignment = HorizontalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand, MinHeight = 37 };
        b.Content = H(glyph == "" ? null : M(Sym(glyph, col, 16), 0, 0, s == "" ? 0 : 9), Txt(s, 13, col, true));
        b.Click += (_, _) => Guard(fn);
        System.Windows.Automation.AutomationProperties.SetName(b, s);
        return b;
    }
    Button Small(string glyph, string tip, Action fn, string color = null)
    {
        var b = Btn("", fn, glyph, false, color ?? muted);
        b.ToolTip = tip;
        b.Padding = new Thickness(9, 6, 9, 6);
        b.MinHeight = 31;
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        return M(b, 5);
    }
    TextBlock Sub(string text) => M(Txt(text, 13, muted), 0, 5, 0, 12);
    TextBlock Head(string s) => M(Txt(s, 18, null, true), 0, 0, 0, 12);
    StackPanel Field(string label, FrameworkElement el) => M(P(M(Txt(label, 13, muted, true), 0, 0, 0, 6), el), 0, 0, 0, 12);
    TextBox Input(string value) => new() { Text = value ?? "", Padding = new Thickness(10, 8, 10, 8), Background = B(bg), BorderBrush = B(edge), Foreground = B(ink), CaretBrush = B(ink), FontSize = 14, MinHeight = 37, VerticalContentAlignment = VerticalAlignment.Center };
    CheckBox Check(string text, bool value) => M(new CheckBox { Content = Txt(text, 14), IsChecked = value, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand }, 0, 6, 0, 8);
    ComboBox Pick(string[] opts, int ix)
    {
        var b = new ComboBox { ItemsSource = opts, SelectedIndex = ix, FontSize = 14, MinHeight = 38, Padding = new Thickness(10, 6, 10, 6), Foreground = B(ink), Background = B(soft), BorderBrush = B(edge) };
        b.Template = (ControlTemplate)XamlReader.Parse("""
   <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="ComboBox">
   <Grid><ToggleButton Focusable="False" IsChecked="{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}" ClickMode="Press">
   <ToggleButton.Template><ControlTemplate TargetType="ToggleButton"><Border CornerRadius="7" Background="{DynamicResource {x:Static SystemColors.ControlBrushKey}}" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"/></ControlTemplate></ToggleButton.Template></ToggleButton>
   <TextBlock Text="{TemplateBinding SelectionBoxItem}" Margin="12,0,25,0" VerticalAlignment="Center" IsHitTestVisible="False"/>
   <TextBlock Text="⌄" Margin="0,0,11,5" HorizontalAlignment="Right" VerticalAlignment="Center" IsHitTestVisible="False"/>
   <Popup Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False">
   <Border MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" Background="{TemplateBinding Background}" CornerRadius="6" Padding="5">
   <ScrollViewer MaxHeight="320"><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate>
   """);
        var style = new Style(typeof(ComboBoxItem));
        style.Setters.Add(new Setter(ForegroundProperty, B(ink)));
        style.Setters.Add(new Setter(PaddingProperty, new Thickness(10, 7, 10, 7)));
        b.ItemContainerStyle = style;
        return b;
    }
    Window Dialog(string name, double width = 530)
    {
        var d = new Window { Title = name + "   •   PowerPilot", Width = width, SizeToContent = SizeToContent.Height, MaxHeight = SystemParameters.WorkArea.Height - 35, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = B(bg), Foreground = B(ink), FontFamily = FontFamily, Resources = Resources, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false };
        if (IsVisible)
            d.Owner = this;
        d.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) d.Close(); };
        return d;
    }
    ScrollViewer Scroll(UIElement e) => new() { Content = e, Background = B(bg), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    bool Ask(string text) => MessageBox.Show(text, "PowerPilot", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    void Info(string text) => MessageBox.Show(text, "PowerPilot", MessageBoxButton.OK, MessageBoxImage.Information);
    void Guard(Action a)
    {
        try
        {
            a();
        }
        catch (Exception e) { Store.Log("Error", e.Message); Info(e.Message); }
    }
    bool Auth()
    {
        if (string.IsNullOrEmpty(c.Pin))
            return true;
        var p = new PasswordBox { Padding = new Thickness(9) };
        var d = Dialog("PIN", 340);
        var ok = Btn(T("Unlock", "खोलें"), () => { if (c.Check(p.Password)) d.DialogResult = true; else Info("Incorrect PIN"); }, "", true);
        ok.IsDefault = true;
        d.Content = M(P(Head(T("Enter edit PIN", "पिन डालें")), p, M(ok, 0, 16)), 24, 24, 24, 24);
        return d.ShowDialog() == true;
    }
    int page; StackPanel body; TextBlock clock, count, date; System.Windows.Shapes.Path arc; ScrollViewer contentView;
    void View(int i = -1)
    {
        if (i >= 0)
            page = i;
        clock = null;
        arc = null;
        var nav = P();
        nav.Width = 182;
        var logo = new Image { Source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()), Height = 37, Width = 37 };
        nav.Children.Add(M(H(logo, M(Txt("PowerPilot", 21, null, true), 10)), 6, 6, 0, 32));
        for (int j = 0; j < 8; j++)
        {
            int k = j;
            if (j == 6)
                nav.Children.Add(M(new Separator { Background = B(edge) }, 4, 15, 4, 15));
            var b = Btn(pages[j], () => View(k), icons[j], false, page == j ? accent : muted);
            b.Background = B(page == j ? tint : "Transparent");
            b.Padding = new Thickness(14, 12, 6, 12);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            nav.Children.Add(M(b, 0, 1, 0, 3));
        }
        var rail = new DockPanel();
        var foot = P(M(H(Sym("\uE770", muted, 16), M(Txt(Environment.MachineName, 12, muted, true), 8)), 6, 8), M(Txt("PowerPilot    /    v1.2", 11, muted), 6, 8));
        foot.Width = 182;
        DockPanel.SetDock(foot, Dock.Bottom);
        rail.Children.Add(foot);
        rail.Children.Add(nav);
        var left = Box(rail, 16, side, 0);
        left.BorderThickness = new Thickness(0, 0, 1, 0);
        body = P();
        var title = Pair(Txt(pages[page], 27, null, true), H(Badge(c.Paused ? T("●  Paused", "●  रुका है") : T("●  PC online", "●  पीसी चालू"), c.Paused ? amber : green), M(Btn(T("New schedule", "नया शेड्यूल"), () => Edit(), "\uE710", true), 14)));
        body.Children.Add(M(title, 0, 0, 0, 21));
        switch (page)
        {
            case 0:
                Home();
                break;
            case 1:
                ListPage();
                break;
            case 2:
                Planner();
                break;
            case 3:
                Recovery();
                break;
            case 4:
                Hardware();
                break;
            case 5:
                History();
                break;
            case 6:
                Settings();
                break;
            default:
                Help();
                break;
        }
        contentView = Scroll(M(body, 28, 23, 28, 30));
        var shell = Pair(left, contentView, true);
        shell.Background = B(bg);
        Content = shell;
        UpdateClock();
        if (!Machine.Test)
            body.BeginAnimation(OpacityProperty, new DoubleAnimation(.5, 1, TimeSpan.FromMilliseconds(160)));
    }
}





