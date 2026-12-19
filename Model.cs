global using System;
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Diagnostics;
global using System.Runtime.InteropServices;
global using System.Text.Json;
global using System.Threading.Tasks;
global using Microsoft.Win32;
global using Forms = System.Windows.Forms;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
namespace PowerPilot;

public enum Act
{
    Shutdown, Restart, Sleep, Hibernate, Wake, Lock, Lan, Alarm
}
public enum Cycle
{
    Once, Daily, Working, Weekend, Weekly, Monthly, Hours, Idle, Exit, Quiet
}
public enum Mode
{
    Safe, Smart, Force
}
public class Rule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public Act Action { get; set; } = Act.Hibernate;
    public Cycle Repeat { get; set; } = Cycle.Working;
    public Mode Policy
    {
        get; set;
    }
    public DateTime Start { get; set; } = DateTime.Today;
    public DateTime? End
    {
        get; set;
    }
    public int Minute { get; set; } = 1140;
    public int Days { get; set; } = 31;
    public int Interval { get; set; } = 1;
    public string ProcessName { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public DateTime? Skip
    {
        get; set;
    }
    public DateTime? Last
    {
        get; set;
    }
    public bool AC
    {
        get; set;
    }
    public bool IsCondition => Repeat >= Cycle.Idle;
    public bool Closing => Action == Act.Shutdown || Action == Act.Restart;
    public bool On(DateTime d)
    {
        if (d.Date < Start.Date || d.Date > End?.Date)
            return false;
        int n = ((int)d.DayOfWeek + 6) % 7;
        return Repeat switch
        {
            Cycle.Once => d.Date == Start.Date,
            Cycle.Working => n < 5,
            Cycle.Weekend => n >= 5,
            Cycle.Weekly => (Days & (1 << n)) != 0,
            Cycle.Monthly => d.Day == Start.Day,
            _ => true
        };
    }
    public IEnumerable<DateTime> Events(DateTime from, DateTime to, HashSet<DateTime> excluded)
    {
        if (!Enabled || IsCondition || to < Start.Date)
            yield break;
        var first = Start.Date.AddMinutes(Minute);
        for (var d = from.Date < Start.Date ? Start.Date : from.Date; d <= to.Date; d = d.AddDays(1))
        {
            if (d > End?.Date || Repeat == Cycle.Once && d > Start.Date)
                yield break;
            if (!On(d) || excluded.Contains(d))
                continue;
            int step = Repeat == Cycle.Hours ? Interval * 60 : 1440;
            int t = Repeat == Cycle.Hours ? ((int)((first - d).TotalMinutes % step) + step) % step : Minute;
            for (; t < 1440; t += step)
            {
                var x = d.AddMinutes(t);
                if (x >= first && x >= from && x <= to && x != Skip && !(x <= Last) && !TimeZoneInfo.Local.IsInvalidTime(x))
                    yield return x;
            }
        }
    }
    public DateTime? Next(DateTime from, HashSet<DateTime> excluded) => Events(from, (from > Start ? from : Start).AddDays(740), excluded).Cast<DateTime?>().FirstOrDefault();
    public Rule Copy() => JsonSerializer.Deserialize<Rule>(JsonSerializer.Serialize(this));
    public void Validate()
    {
        if (!Enum.IsDefined(Action) || !Enum.IsDefined(Repeat) || !Enum.IsDefined(Policy) || Minute < 0 || Minute >= 1440 || Interval < 1 || Interval > 1440 ||
         (Repeat == Cycle.Hours && Interval > 24) || Start.Year < 2000 || Start.Year > 2099 || End?.Year > 2099 || End?.Date < Start.Date || Days < 0 || Days > 127 || Repeat == Cycle.Weekly && Days == 0 ||
         string.IsNullOrWhiteSpace(Name) || Name.Length > 80 || ProcessName == null || Repeat == Cycle.Exit && string.IsNullOrWhiteSpace(ProcessName) ||
         IsCondition && (Action == Act.Wake || Action == Act.Alarm) || !Guid.TryParseExact(Id, "N", out _))
            throw new Exception("Check name, days, date range, action and interval.");
    }
}
public class Config
{
    public List<Rule> Items { get; set; } = new();
    public HashSet<DateTime> Holidays { get; set; } = new();
    public bool Paused
    {
        get; set;
    }
    public bool Hindi
    {
        get; set;
    }
    public int Theme { get; set; } = 1;
    public bool Clock24
    {
        get; set;
    }
    public bool SaveOffice
    {
        get; set;
    }
    public bool Backup { get; set; } = true;
    public bool Notes
    {
        get; set;
    }
    public bool Code
    {
        get; set;
    }
    public bool Sound { get; set; } = true;
    public string Wave { get; set; } = "";
    public bool Offline
    {
        get; set;
    }
    public int Warning { get; set; } = 60;
    public int Miss
    {
        get; set;
    }
    public string Protected { get; set; } = "";
    public string Recovery { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PowerPilot", "AutoSaved");
    public string Mac { get; set; } = "";
    public string Broadcast { get; set; } = "255.255.255.255";
    public int Watt { get; set; } = 60;
    public string Pin { get; set; } = "";
    public string Hash(string pin, string salt) => Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(pin, Convert.FromHexString(salt), 200000, HashAlgorithmName.SHA256, 32));
    public void SetPin(string pin)
    {
        var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        Pin = pin == "" ? "" : salt + Hash(pin, salt);
    }
    public bool Check(string pin) => Pin == "" || Pin == Pin[..32] + Hash(pin, Pin[..32]);
    public IEnumerable<(Rule rule, DateTime at)> Upcoming(DateTime from) => Items.Select(r => (rule: r, at: r.Next(from, Holidays))).Where(x => x.at.HasValue).Select(x => (x.rule, at: x.at.Value)).OrderBy(x => x.at);
    public IEnumerable<(Rule rule, DateTime at)> Range(DateTime from, DateTime to) => Items.SelectMany(r => r.Events(from, to, Holidays).Select(at => (rule: r, at))).OrderBy(x => x.at);
    public bool Conflict(Rule r)
    {
        if (!r.Enabled || r.IsCondition || r.Action >= Act.Lan)
            return false;
        var from = r.Start > DateTime.Today ? r.Start : DateTime.Today;
        var to = from.AddDays(370);
        var a = r.Events(from, to, Holidays).ToHashSet();
        return Items.Any(z => z.Id != r.Id && z.Action < Act.Lan && z.Events(from, to, Holidays).Any(a.Contains));
    }
}
static class Store
{
    public static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PowerPilot");
    static SqliteConnection db;
    public static void Open()
    {
        Directory.CreateDirectory(Root);
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(Root, "Pilot.db"), Pooling = false }.ToString());
        db.Open();
        Cmd("create table if not exists config(id integer primary key,data text);create table if not exists log(id integer primary key,stamp text,kind text,info text);").ExecuteNonQuery();
    }
    static SqliteCommand Cmd(string sql, params string[] args)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        for (int i = 0; i < args.Length; i++)
            c.Parameters.AddWithValue("@p" + i, args[i]);
        return c;
    }
    public static Config Load() => JsonSerializer.Deserialize<Config>(Cmd("select data from config where id=1").ExecuteScalar() as string ?? "{}");
    public static void Save(Config s) => Cmd("insert or replace into config values(1,@p0)", JsonSerializer.Serialize(s)).ExecuteNonQuery();
    public static void Log(string kind, string info) => Cmd("insert into log(stamp,kind,info) values(@p0,@p1,@p2);delete from log where id<=(select max(id)-3000 from log)", DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss"), kind, info).ExecuteNonQuery();
    public static List<string[]> Logs(bool saves = false)
    {
        using var reader = Cmd("select stamp,kind,info from log " + (saves ? "where kind='Save' " : "") + "order by id desc limit 200").ExecuteReader();
        var list = new List<string[]>();
        while (reader.Read())
            list.Add([reader.GetString(0), reader.GetString(1), reader.GetString(2)]);
        return list;
    }
}
