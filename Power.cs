using System.Security.Principal;
using System.Net.NetworkInformation;
using System.Net;
using System.Net.Sockets;
namespace PowerPilot;

static class Machine
{
    public static bool Test;
    public static string Exe => Environment.ProcessPath;
    public static string Sid => WindowsIdentity.GetCurrent().User.Value;
    public static string Label => "PowerPilot-Wake-" + Sid;
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Startup => (Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue("PowerPilot") as string)?.Contains(Exe, StringComparison.OrdinalIgnoreCase) == true;
    public static void StartAtLogin(bool on)
    {
        if (Test)
            return;
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
            k.SetValue("PowerPilot", "\"" + Exe + "\" --tray");
        else if (Startup)
            k.DeleteValue("PowerPilot", false);
    }
    public static string Board
    {
        get
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            return $"{k?.GetValue("BaseBoardManufacturer")}  {k?.GetValue("BaseBoardProduct")}  •  BIOS {k?.GetValue("BIOSVersion")}";
        }
    }
    [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities([Out] byte[] caps);
    public static bool Capability(int index)
    {
        byte[] b = new byte[256];
        return GetPwrCapabilities(b) && b[index] != 0;
    }
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr user, out IntPtr guid);
    [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, IntPtr plan, ref Guid group, ref Guid item, out uint val);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr plan, ref Guid group, ref Guid item, out uint val);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr ptr);
    public static int TimerSetting(bool ac)
    {
        if (PowerGetActiveScheme(0, out var p) != 0)
            return -1;
        try
        {
            Guid g = new("238c9fa8-0aad-41ed-83f4-97be242c8f20"), i = new("bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d");
            uint v;
            var e = ac ? PowerReadACValueIndex(0, p, ref g, ref i, out v) : PowerReadDCValueIndex(0, p, ref g, ref i, out v);
            return e == 0 ? (int)v : -1;
        }
        finally { LocalFree(p); }
    }
    public static bool Plugged => Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Online;
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input i);
    struct Input
    {
        public uint len, time;
    }
    public static double Idle()
    {
        Input i = new()
        {
            len = 8
        };
        return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.time) / 60000d : 0;
    }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    static long idle, total, bytes, last;
    public static bool Quiet()
    {
        if (!GetSystemTimes(out long i, out long k, out long u))
            return false;
        long b = 0;
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            var s = n.GetIPStatistics();
            b += s.BytesReceived + s.BytesSent;
        }
        var now = Environment.TickCount64;
        bool q = last > 0 && now - last < 15000 && i - idle > (k + u - total) * .9 && Math.Abs(b - bytes) < 32 * 1024 * (now - last) / 1000;
        (idle, total, bytes, last) = (i, k + u, b, now);
        return q;
    }
    public static byte[] Packet(string address)
    {
        byte[] m = PhysicalAddress.Parse(address.Replace(':', '-').ToUpperInvariant()).GetAddressBytes();
        if (m.Length != 6)
            throw new Exception("Enter a 6-byte MAC address.");
        return Enumerable.Repeat((byte)255, 6).Concat(Enumerable.Range(0, 16).SelectMany(_ => m)).ToArray();
    }
    public static void Run(Act a, bool force, Config c)
    {
        if (Test)
            throw new InvalidOperationException("Simulation • " + a + " • " + force);
        if (a == Act.Lan)
        {
            using var client = new UdpClient() { EnableBroadcast = true };
            var p = Packet(c.Mac);
            client.Send(p, p.Length, new IPEndPoint(IPAddress.Parse(c.Broadcast), 9));
            return;
        }
        if (a == Act.Lock)
        {
            if (!LockWorkStation())
                throw new Exception("Lock failed.");
            return;
        }
        if (a == Act.Sleep || a == Act.Hibernate)
        {
            if (!Forms.Application.SetSuspendState(a == Act.Sleep ? Forms.PowerState.Suspend : Forms.PowerState.Hibernate, false, false))
                throw new Exception("Windows declined " + a);
            return;
        }
        if (a != Act.Shutdown && a != Act.Restart)
            throw new Exception("No local power action.");
        using var proc = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), (a == Act.Shutdown ? "/s" : "/r") + " /t 0" + (force ? " /f" : "")) { UseShellExecute = false, CreateNoWindow = true });
        if (proc.WaitForExit(5000) && proc.ExitCode != 0)
            throw new Exception("Windows error " + proc.ExitCode);
    }
    static dynamic Scheduler()
    {
        dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        s.Connect();
        return s;
    }
    public static string Wake(DateTime? next, bool validate = false)
    {
        if (Test && !validate)
            return "Simulation";
        dynamic s = Scheduler();
        dynamic root = s.GetFolder(@"\");
        if (!next.HasValue)
        {
            try
            {
                root.DeleteTask(Label, 0);
            }
            catch (COMException e) when ((uint)e.HResult == 0x80070002) { }
            catch (FileNotFoundException) { }
            return "";
        }
        dynamic d = s.NewTask(0);
        d.RegistrationInfo.Description = "PowerPilot • Wake this computer and refresh the next timer.";
        d.Principal.UserId = Sid;
        d.Principal.LogonType = 3;
        d.Settings.WakeToRun = true;
        d.Settings.Enabled = true;
        d.Settings.DisallowStartIfOnBatteries = false;
        d.Settings.StopIfGoingOnBatteries = false;
        d.Settings.ExecutionTimeLimit = "PT0S";
        d.Settings.AllowDemandStart = true;
        dynamic tr = d.Triggers.Create(1);
        tr.StartBoundary = next.Value.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        dynamic a = d.Actions.Create(0);
        a.Path = Exe;
        a.Arguments = "--tray";
        root.RegisterTaskDefinition(Label, d, validate ? 1 : 6, Sid, null, 3, null);
        return "Windows Task Scheduler";
    }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateWaitableTimer(IntPtr attrs, bool manual, string name);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetWaitableTimer(IntPtr timer, ref long time, int period, IntPtr apc, IntPtr arg, bool wake);
    [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    static IntPtr timer;
    public static void Timer(DateTime? at)
    {
        if (Test)
            return;
        if (timer != IntPtr.Zero)
        {
            CancelWaitableTimer(timer);
            CloseHandle(timer);
            timer = IntPtr.Zero;
        }
        if (at == null)
            return;
        timer = CreateWaitableTimer(0, false, null);
        long ft = at.Value.ToUniversalTime().ToFileTimeUtc();
        if (!SetWaitableTimer(timer, ref ft, 0, 0, 0, true) || Marshal.GetLastWin32Error() == 50)
            throw new Exception("Wake timer unavailable");
    }
}
