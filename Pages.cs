using System.Net.NetworkInformation;
namespace PowerPilot;

partial class Pilot
{
    void Open(string file) => Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
    void Recovery()
    {
        var office = Check(T("Word, Excel and PowerPoint", "वर्ड, एक्सेल और पावरपॉइंट"), c.SaveOffice);
        var backup = Check(T("Back up existing Office files before saving", "सेव करने से पहले पुरानी Office फ़ाइल की कॉपी बनाएँ"), c.Backup);
        var notes = Check(T("Notepad • text recovery copy", "नोटपैड • टेक्स्ट कॉपी"), c.Notes);
        var code = Check(T("VS Code • optional extension required", "VS Code • एक्सटेंशन ज़रूरी"), c.Code);
        var dir = Input(c.Recovery);
        dir.IsReadOnly = true;
        var pick = Small("\uE8B7", "Browse", () => { var b = new OpenFolderDialog(); if (b.ShowDialog() == true) dir.Text = b.FolderName; });
        var apply = Btn(T("Save choices", "सेव करें"), () =>
        {
            if (!Auth())
                return;
            Directory.CreateDirectory(dir.Text);
            c.Recovery = dir.Text;
            c.SaveOffice = office.IsChecked == true;
            c.Backup = backup.IsChecked == true;
            c.Notes = notes.IsChecked == true;
            c.Code = code.IsChecked == true;
            Commit("Auto save preferences updated");
            View();
            Info(T("Saved.", "सेव हो गया।"));
        }, "\uE74E", true);
        var run = Btn(T("Save now", "अभी सेव करें"), async () =>
        {
            if (saving || busy || !Auth() || !Ask(T("Run the saved choices? This can change open files.", "अभी सेव करें? इससे खुली फ़ाइलें बदल सकती हैं।")))
                return;
            var list = await SaveNow();
            Info(list.Count == 0 ? T("No supported apps found.", "कोई समर्थित ऐप नहीं मिला।") : string.Join("\n", list.Take(12).Select(r => r.App + " • " + r.Detail)));
            View();
        }, "\uE792");
        Add(Box(P(Head(T("Before shutdown or restart", "शटडाउन या रीस्टार्ट से पहले")), Sub(T("Applies to PowerPilot actions. Existing local documents are saved in place. Untitled work goes to the recovery folder.", "PowerPilot के शटडाउन पर पुरानी फ़ाइलें उनकी जगह और नई फ़ाइलें रिकवरी फ़ोल्डर में सेव होंगी।")), office, backup, notes, code, Sub(T("Notepad copies only the visible editor. In VS Code choose Extensions → Install from VSIX and select PowerPilot.vsix, then reload. Check other tabs. Copies may contain private text.", "नोटपैड के दिख रहे एडिटर की कॉपी बनती है। VS Code में Extensions → Install from VSIX से PowerPilot.vsix जोड़ें और फिर खोलें। अन्य टैब जाँचें।")), Field(T("Recovery folder", "रिकवरी फ़ोल्डर"), Pair(dir, pick)), Row(apply, run, Btn(T("Open folder", "फ़ोल्डर खोलें"), () => { Directory.CreateDirectory(c.Recovery); Open(c.Recovery); }, "\uE8B7")))));
        Add(Head(T("Save history", "सेव रिकॉर्ड")), 4);
        Logs(true);
    }
    string TimerName(int n) => n switch { 1 => T("Enabled", "चालू"), 0 => T("Disabled", "बंद"), 2 => T("Important only", "केवल ज़रूरी"), _ => T("Unknown", "अज्ञात") };
    const string Guide = "https://download.gigabyte.com/FileList/Manual/mb_manual_intel800-bios_e_v2.pdf#page=18";
    void Hardware()
    {
        bool giga = Machine.Board.Contains("Z890", StringComparison.OrdinalIgnoreCase) && Machine.Board.Contains("Gigabyte", StringComparison.OrdinalIgnoreCase);
        int ac = Machine.TimerSetting(true);
        Add(Box(P(Head(T("Sleep & hibernate", "स्लीप और हाइबरनेट")), Txt(Machine.Board, 14, ink, true),
         M(H(Badge("AC  •  " + TimerName(ac), ac == 1 ? green : amber), M(Badge(T("Battery", "बैटरी") + "  •  " + TimerName(Machine.TimerSetting(false))), 9), M(Badge("S3  " + (Machine.Capability(5) ? "✓" : "—") + "   S4  " + (Machine.Capability(6) && Machine.Capability(8) ? "✓" : "—")), 9)), 0, 12, 0, 7),
         Sub(T("A wake timer cannot boot a fully shut down PC. ", "स्लीप या हाइबरनेट से जगाने के लिए वेक चुनें। बंद पीसी BIOS से चालू होगा। ") + wakeStatus),
         Row(Btn(T("Set Power ON time", "पावर ऑन समय चुनें"), () => Edit(null, Act.Wake), "\uE706", true), Btn(T("Check timers", "टाइमर जाँचें"), () => { Machine.Wake(DateTime.Now.AddHours(1), true); Info(T("Task definition validated. Real wake requires a sleep test. AC setting • ", "टास्क सही है। असली वेक टेस्ट के लिए स्लीप ज़रूरी है। AC • ") + TimerName(ac)); }, "\uE73E"), Btn(T("Power options", "पावर सेटिंग"), () => Open(Path.Combine(Environment.SystemDirectory, "powercfg.cpl")), "\uE713")))));
        Add(Box(P(Pair(Head(T("Full shutdown • BIOS / UEFI", "पूरी तरह बंद पीसी • BIOS")), Badge(T("Manual setup", "मैन्युअल सेटअप"), amber)),
         Sub(giga ? T("Gigabyte Z890  /  Press Del at boot → Advanced Mode → Settings → Platform Power. Check ErP is disabled. Enable Resume by Alarm, select a day and enter the hour, minute and second. Save with F10. Keep mains power connected.", "स्टार्ट पर Del → Advanced Mode → Settings → Platform Power। ErP बंद हो। Resume by Alarm चालू कर दिन और समय भरें। F10 से सेव करें। बिजली चालू रखें।") : T("Check RTC Alarm support in the motherboard manual.", "मदरबोर्ड की गाइड में RTC Alarm देखें।")),
         Sub(T("BIOS reminders are planning notes. PowerPilot cannot write or verify this alarm. For weekdays use Hibernate + Wake.", "BIOS रिमाइंडर से BIOS नहीं बदलता। सोमवार से शुक्रवार के लिए हाइबरनेट और वेक चुनें।")),
         Row(Btn(T("Add reminder", "रिमाइंडर"), () => Edit(null, Act.Alarm), "\uE823"), giga ? Btn(T("Gigabyte guide ↗", "Gigabyte गाइड ↗"), () => Open(Guide)) : Btn(T("Workday pair", "काम के दिन"), PairDialog)))));
        var mac = Input(c.Mac);
        var ip = Input(c.Broadcast);
        var nics = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.GetPhysicalAddress().GetAddressBytes().Length == 6).DistinctBy(n => n.GetPhysicalAddress()).Select(x => x.Name + "   " + x.GetPhysicalAddress());
        Add(Box(P(Head(T("Wake on LAN • sender", "LAN से दूसरे पीसी को जगाएँ")), Sub(T("Run on a second, awake PC on the same network. Enable Wake on LAN on the receiving PC. Local adapters\n", "इसे उसी नेटवर्क पर चालू दूसरे कंप्यूटर पर सेट करें। लक्ष्य में Wake on LAN चालू हो। इस पीसी के एडैप्टर\n") + string.Join("\n", nics)),
         Row(Field(T("Target MAC", "लक्ष्य MAC"), mac), Field("IPv4 broadcast • UDP 9", ip)), Row(Btn(T("Save target", "लक्ष्य सेव"), () =>
         {
             if (!Auth())
                 return;
             Machine.Packet(mac.Text.Trim());
             if (System.Net.IPAddress.Parse(ip.Text.Trim()).AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                 throw new Exception("Use IPv4");
             c.Mac = mac.Text.Trim();
             c.Broadcast = ip.Text.Trim();
             Commit("LAN target saved");
             Info("Saved");
         }, "", true), Btn(T("Send to saved PC", "सेव पीसी को भेजें"), () => { if (Auth() && Ask("Send to " + c.Mac + "?")) { Machine.Run(Act.Lan, false, c); Info("Packet sent. Check the target PC."); } }), Btn(T("Schedule LAN", "LAN शेड्यूल"), () => Edit(null, Act.Lan))))));
    }
    void Logs(bool saves)
    {
        var logs = Store.Logs(saves);
        if (logs.Count == 0)
            Add(Box(Sub(T("Nothing recorded yet.", "अभी कोई रिकॉर्ड नहीं।"))));
        foreach (var l in logs)
            Add(Box(Pair(M(P(Txt(l[1], 13, accent, true), Txt(l[0], 11, muted)), 0, 0, 20), Txt(l[2], 13), true), 12), 7);
    }
    void History()
    {
        Add(Pair(Txt(T("Latest 200 events • local time", "हाल की 200 घटनाएँ"), 14, muted), Btn(T("Refresh", "रीफ़्रेश"), () => View(), "\uE72C")));
        Logs(false);
    }
}


