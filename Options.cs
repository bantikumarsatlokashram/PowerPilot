namespace PowerPilot;

partial class Pilot
{
    void Settings()
    {
        var lang = Pick(["English", "हिन्दी"], c.Hindi ? 1 : 0);
        var theme = Pick([T("System", "सिस्टम"), T("Dark", "डार्क"), T("Light", "लाइट")], c.Theme);
        var clockMode = Pick(["12 h", "24 h"], c.Clock24 ? 1 : 0);
        var startup = Check(T("Start PowerPilot when I sign in", "लॉगिन पर PowerPilot शुरू करें"), Machine.Startup);
        var offline = Check(T("Allow scheduled power actions while signed out", "लॉगआउट में पावर शेड्यूल चलाएँ"), c.Offline);
        offline.IsEnabled = PilotService.Available;
        var warning = Pick(["10 s", "1 min", "5 min", "15 min", "30 min"], Array.IndexOf(new[] { 10, 60, 300, 900, 1800 }, c.Warning));
        var missed = Pick([T("Skip", "छोड़ें"), "5 min", "15 min", "60 min"], Array.IndexOf(new[] { 0, 5, 15, 60 }, c.Miss));
        var sound = Check(T("Play sound", "आवाज़"), c.Sound);
        var wav = Input(c.Wave);
        wav.IsReadOnly = true;
        var guard = Input(c.Protected);
        var watts = Input(c.Watt.ToString());
        var pin = new PasswordBox { Padding = new Thickness(8), MaxLength = 12 };
        var clear = Check(T("Remove PIN", "पिन हटाएँ"), false);
        var save = Btn(T("Apply settings", "सेटिंग सेव करें"), () =>
        {
            if (!Auth())
                return;
            if (pin.Password != "" && (pin.Password.Length < 4 || !pin.Password.All(char.IsDigit)))
                throw new Exception("Enter 4–12 digits.");
            int w = int.Parse(watts.Text);
            if (w < 1 || w > 5000)
                throw new Exception("1–5000 W");
            if (offline.IsChecked == true && !c.Offline && !Ask(T("Send up to 30 days of timed power events to the service? Signed-out actions run without tray alerts. Force is disabled.", "30 दिन तक के टाइम सेवा को भेजें? लॉगआउट पर बिना चेतावनी के सामान्य पावर कार्रवाई होगी।")))
                return;
            Machine.StartAtLogin(startup.IsChecked == true);
            c.Watt = w;
            c.Theme = theme.SelectedIndex;
            c.Clock24 = clockMode.SelectedIndex == 1;
            c.Hindi = lang.SelectedIndex == 1;
            c.Warning = new[] { 10, 60, 300, 900, 1800 }[warning.SelectedIndex];
            c.Miss = new[] { 0, 5, 15, 60 }[missed.SelectedIndex];
            c.Offline = offline.IsChecked == true && PilotService.Available;
            if (c.Offline)
                File.WriteAllText(Path.Combine(Store.Root, "offline.flag"), "1");
            c.Sound = sound.IsChecked == true;
            c.Wave = wav.Text;
            c.Protected = guard.Text;
            if (clear.IsChecked == true || pin.Password != "")
                c.SetPin(clear.IsChecked == true ? "" : pin.Password);
            Commit("Preferences updated");
            Theme();
            View();
            Info(T("Settings saved.", "सेटिंग सेव हो गई।"));
        }, "\uE74E", true);
        Add(Box(P(Head(T("Preferences", "पसंद")), Row(Field(T("Language", "भाषा"), lang), Field(T("Theme", "थीम"), theme), Field(T("Clock", "घड़ी"), clockMode)), startup, offline, Sub(PilotService.Available ? T("Service available • up to 30 days, no active user sessions.", "सेवा उपलब्ध • 30 दिन तक, सभी यूज़र लॉगआउट हों।") : T("Run Setup to install the signed-out service.", "लॉगआउट सेवा के लिए सेटअप चलाएँ।")),
         Row(Field(T("Countdown warning", "चेतावनी"), warning), Field(T("Catch up after resume", "वापस आने पर"), missed), Field(T("Idle power (W)", "खपत (वॉट)"), watts)),
         Field(T("Protect running processes • comma separated, e.g. blender, obs64", "इन ऐप के चलते शटडाउन रोकें जैसे blender, obs64"), guard),
         Pair(H(sound, Small("\uE74F", "Default", () => wav.Text = "")), Pair(wav, Small("\uE8B7", "WAV", () => { var b = new OpenFileDialog { Filter = "Wave|*.wav" }; if (b.ShowDialog() == true) wav.Text = b.FileName; })), true),
         M(Row(Field(T("Change edit PIN • optional", "नया पिन • वैकल्पिक"), pin), clear), 0, 14), save)));
        Add(Box(P(Head(T("Backup & restore", "बैकअप और रीस्टोर")), Sub(T("Includes preferences and schedules. Restored rules start disabled. PIN and file saving permissions stay local.", "सेटिंग और शेड्यूल की कॉपी। इंपोर्ट किए नियम बंद रहेंगे।")), Row(Btn(T("Export JSON", "एक्सपोर्ट"), Export), Btn(T("Restore JSON", "रीस्टोर"), Import)))));
    }
    void Export()
    {
        if (!Auth())
            return;
        var dlg = new SaveFileDialog { FileName = "PowerPilot.json", Filter = "JSON|*.json" };
        if (dlg.ShowDialog() != true)
            return;
        var clone = JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(c));
        clone.Pin = "";
        clone.Offline = false;
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(clone, new JsonSerializerOptions { WriteIndented = true }));
    }
    void Import()
    {
        if (!Auth())
            return;
        var dlg = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dlg.ShowDialog() != true)
            return;
        if (new FileInfo(dlg.FileName).Length > 5000000)
            throw new Exception("Invalid file");
        var n = JsonSerializer.Deserialize<Config>(File.ReadAllText(dlg.FileName));
        if (n.Items == null || n.Holidays == null || n.Items.Select(x => x.Id).Distinct().Count() != n.Items.Count || n.Theme < 0 || n.Theme > 2 || n.Protected == null || !new[] { 10, 60, 300, 900, 1800 }.Contains(n.Warning) || !new[] { 0, 5, 15, 60 }.Contains(n.Miss))
            throw new Exception("Invalid backup");
        foreach (var r in n.Items)
        {
            r.Validate();
            r.Enabled = false;
            r.Last = null;
            r.Skip = null;
        }
        if (!Ask(T("Replace schedules and preferences? All imported schedules will be off.", "मौजूदा सेटिंग और शेड्यूल बदलें? नए शेड्यूल बंद रहेंगे।")))
            return;
        n.Pin = c.Pin;
        n.SaveOffice = c.SaveOffice;
        n.Code = c.Code;
        n.Notes = c.Notes;
        n.Offline = false;
        n.Recovery = c.Recovery;
        n.Wave = c.Wave;
        n.Broadcast = c.Broadcast;
        n.Mac = c.Mac;
        c = n;
        Commit("Backup restored");
        Theme();
        View(1);
    }
    static string Author => typeof(Pilot).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false)
        .Cast<System.Reflection.AssemblyMetadataAttribute>()
        .Single(a=>a.Key=="Author").Value;

    void Help()
    {
        Add(Box(Pair(
            P(Head(T("About PowerPilot", "PowerPilot के बारे में")),
              H(Txt(T("Author", "लेखक"), 14, muted), M(Txt(Author, 14, ink, true), 10))),
            H(Badge("v1.2",accent),M(Btn(T("View on GitHub", "GitHub पर देखें"),
                () => Open("https://github.com/bantikumarsatlokashram/PowerPilot"), "\uE8A7"),12)))));
        foreach (var (a, b) in new[]{
   (T("Start here","शुरुआत"),T("Schedules → Workday pair sets morning Wake and evening Hibernate together. Set a backup folder in Auto save. Use Settings to start the tray agent at sign-in. Closing this window keeps it running.","शेड्यूल → काम के दिन से सुबह वेक और शाम हाइबरनेट चुनें। ऑटो सेव में फ़ोल्डर सेट करें। सेटिंग में लॉगिन पर शुरू करना चुनें। विंडो बंद करने पर एजेंट चलता रहेगा।")),
   (T("Protect your files","फ़ाइलें सुरक्षित रखें"),T("Safe cancels on detected unknown windows. Smart waits for review. Force may lose data even after saving. Only PowerPilot shutdown and restart requests trigger saving. Test Save now with copies first.","सुरक्षित मोड अनजान विंडो पर कार्रवाई रोकता है। स्मार्ट में समीक्षा करें। फ़ोर्स में फ़ाइलें खो सकती हैं। सिर्फ़ PowerPilot शटडाउन और रीस्टार्ट से पहले सेव करता है। पहले कॉपी पर जाँचें।")),
   (T("Activity rules","गतिविधि नियम"),T("Idle measures time without input. Low usage requires CPU below 10% and network below 32 KiB/s. App exit requires the agent to observe a running process first. These rules require the tray agent.","निष्क्रियता में कीबोर्ड और माउस देखे जाते हैं। कम उपयोग CPU 10% और नेटवर्क 32 KiB/s से कम है। ऐप बंद होने वाला नियम पहले ऐप चालू देखता है।")),
   (T("Energy estimate","ऊर्जा अनुमान"),Estimate()),
   (T("Local data","लोकल डेटा"),Store.Root+"\n"+T("The edit PIN protects the interface only. Back up your schedules before uninstalling.","पिन सिर्फ़ इंटरफ़ेस के लिए है। अनइंस्टॉल से पहले बैकअप लें।"))
  })
            Add(Box(P(Head(a), Txt(b, 14, muted))));
    }
    string Estimate()
    {
        var now = DateTime.Now;
        DateTime? off = null;
        double hours = 0;
        if (!c.Paused)
            foreach (var x in c.Range(now, now.AddDays(7)))
            {
                if (x.rule.Action is Act.Hibernate or Act.Sleep)
                    off ??= x.at;
                if (x.rule.Action == Act.Wake && off != null)
                {
                    hours += (x.at - off.Value).TotalHours;
                    off = null;
                }
            }
        return $"{hours:0.#} h  ×  {c.Watt} W  ≈  {hours * c.Watt / 1000:0.##} kWh\n" + T("Next 7 days of paired sleep / wake times, assuming zero sleep draw. Estimate only.", "अगले 7 दिन के स्लीप और वेक समय पर अनुमान। स्लीप में शून्य खपत मानी गई।");
    }
}
