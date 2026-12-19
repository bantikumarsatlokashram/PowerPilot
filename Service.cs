using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
namespace PowerPilot;

public record Job(DateTime At, Act Action, bool AC);
class PilotService : ServiceBase
{
    const string Key = @"SOFTWARE\PowerPilot";
    const string Pipe = "PowerPilot.Schedules.1";
    readonly object gate = new();
    List<Job> jobs = new();
    CancellationTokenSource stop = new();
    public PilotService()
    {
        ServiceName = "PowerPilotAgent";
    }
    public static string Owner => Registry.LocalMachine.OpenSubKey(Key)?.GetValue("Owner") as string;
    public static bool Available => Owner == Machine.Sid;
    public static void Enroll()
    {
        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            throw new Exception("Administrator required.");
        using var k = Registry.LocalMachine.CreateSubKey(Key);
        k.SetValue("Owner", Machine.Sid);
        k.DeleteValue("Plan", false);
    }
    public static List<Job> Plan(Config s, DateTime now) => s.Offline && !s.Paused ?
     s.Range(now, now.AddDays(30)).Where(x => x.rule.Action <= Act.Wake).Select(x => new Job(x.at, x.rule.Action, x.rule.AC)).Take(1000).ToList() : new();
    public static void Sync(Config c)
    {
        if (Machine.Test || !Available)
            return;
        using var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        pipe.Connect(1200);
        using var timeout = new CancellationTokenSource(3000);
        var data = JsonSerializer.SerializeToUtf8Bytes(Plan(c, DateTime.Now));
        pipe.WriteAsync(BitConverter.GetBytes(data.Length), timeout.Token).AsTask().GetAwaiter().GetResult();
        pipe.WriteAsync(data, timeout.Token).AsTask().GetAwaiter().GetResult();
        byte[] ok = new byte[1];
        pipe.ReadExactlyAsync(ok, timeout.Token).AsTask().GetAwaiter().GetResult();
        if (ok[0] != 1)
            throw new Exception("Service rejected schedule");
    }
    protected override void OnStart(string[] args)
    {
        try
        {
            jobs = JsonSerializer.Deserialize<List<Job>>(Registry.LocalMachine.OpenSubKey(Key)?.GetValue("Plan") as string ?? "[]");
        }
        catch { }
        Task.Run(Listen);
        Task.Run(Loop);
    }
    protected override void OnStop()
    {
        stop.Cancel();
        Machine.Timer(null);
    }
    void Persist()
    {
        using var k = Registry.LocalMachine.OpenSubKey(Key, true);
        k.SetValue("Plan", JsonSerializer.Serialize(jobs));
    }
    async Task Listen()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var acl = new PipeSecurity();
                acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
                acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
                acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(Owner), PipeAccessRights.ReadWrite, AccessControlType.Allow));
                using var pipe = NamedPipeServerStreamAcl.Create(Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, acl);
                await pipe.WaitForConnectionAsync(stop.Token);
                using var ct = new CancellationTokenSource(5000);
                byte[] size = new byte[4];
                await pipe.ReadExactlyAsync(size, ct.Token);
                int n = BitConverter.ToInt32(size);
                if (n < 2 || n > 131072)
                    continue;
                byte[] data = new byte[n];
                await pipe.ReadExactlyAsync(data, ct.Token);
                var incoming = JsonSerializer.Deserialize<List<Job>>(data);
                if (incoming.Count > 1000 || incoming.Any(j => j == null || !Enum.IsDefined(j.Action) || j.Action > Act.Wake || j.At > DateTime.Now.AddDays(31)))
                    continue;
                lock (gate)
                {
                    jobs = incoming;
                    Persist();
                }
                await pipe.WriteAsync(new byte[] { 1 }, ct.Token);
            }
            catch { await Task.Delay(1000); }
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Session
    {
        public int id; public IntPtr station; public int state;
    }
    [DllImport("wtsapi32.dll")] static extern bool WTSEnumerateSessionsW(IntPtr h, int a, int v, out IntPtr ptr, out int count);
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr h, int id, int info, out IntPtr name, out int length);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr ptr);
    static bool Nobody()
    {
        if (!WTSEnumerateSessionsW(0, 0, 1, out var buf, out int count))
            return false;
        try
        {
            for (int i = 0; i < count; i++)
            {
                var session = Marshal.PtrToStructure<Session>(buf + i * Marshal.SizeOf<Session>());
                if (session.id == 0 || session.state == 6)
                    continue;
                if (!WTSQuerySessionInformationW(0, session.id, 5, out var name, out int len))
                    return false;
                try
                {
                    if (!string.IsNullOrEmpty(Marshal.PtrToStringUni(name)))
                        return false;
                }
                finally { WTSFreeMemory(name); }
            }
            return true;
        }
        finally { WTSFreeMemory(buf); }
    }
    async Task Loop()
    {
        DateTime? armed = null;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                lock (gate)
                {
                    var now = DateTime.Now;
                    var due = jobs.Where(j => j.At <= now).OrderBy(j => j.At).LastOrDefault();
                    if (due != null)
                    {
                        jobs.RemoveAll(j => j.At <= now);
                        Persist();
                    }
                    DateTime? next = jobs.Where(j => j.Action == Act.Wake).Select(j => (DateTime?)j.At).Min();
                    if (next != armed)
                    {
                        Machine.Timer(next);
                        armed = next;
                    }
                    if (due != null && due.Action < Act.Wake && (now - due.At).TotalSeconds < 20 && (!due.AC || Machine.Plugged) && Nobody())
                        Machine.Run(due.Action, false, null);
                }
            }
            catch { }
            await Task.Delay(2000);
        }
    }
}
