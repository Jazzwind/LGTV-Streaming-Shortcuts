// Windows x64 / .NET Framework. The worker runs as the interactive user.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static partial class Recovery
{
    static readonly string Programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static readonly string Bin = Path.Combine(Programs, "LGTV Companion");
    static readonly string Data = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.CommonApplicationData), "LGTV Companion");
    static readonly string SunLog = Path.Combine(Programs, @"Sunshine\config\sunshine.log");
    static readonly string LgLog = Path.Combine(Data, "log.txt");
    static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Binding = Path.Combine(Folder, "displays.txt");
    static readonly int Session = Process.GetCurrentProcess().SessionId;
    static string tv, monitor, hdmi;

    [DllImport("kernel32.dll")] static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(int flags, bool inherit, int access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);

    static bool Active()
    {
        if (Session <= 0 || WTSGetActiveConsoleSessionId() != Session) return false;
        IntPtr desktop = OpenInputDesktop(0, false, 1);
        if (desktop == IntPtr.Zero) return false;
        CloseDesktop(desktop);
        return true;
    }

    static void Log(string line)
    {
        try {
            string file = Path.Combine(Folder, "status.log");
            if (File.Exists(file) && new FileInfo(file).Length > 256000) File.WriteAllText(file, "");
            File.AppendAllText(file, DateTime.Now.ToString("s") + " " + line + Environment.NewLine);
        } catch (IOException) { }
          catch (UnauthorizedAccessException) { }
    }

    static bool Running(string name, bool local)
    {
        bool found = false;
        foreach (Process p in Process.GetProcessesByName(name)) using (p) {
            try { if (!local || p.SessionId == Session) found = true; }
            catch (InvalidOperationException) { }
        }
        return found;
    }

    static bool OwnDaemon() { return Running("LGTVdaemon", true); }

    static bool Match(string a, string b)
    {
        return !String.IsNullOrWhiteSpace(a) && String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    // Read the existing pairing locally. Never copy the JSON or print its contents.
    static bool Configured(bool setup)
    {
        var json = new JavaScriptSerializer().DeserializeObject(
            File.ReadAllText(Path.Combine(Data, "config.json"))) as Dictionary<string, object>;
        var device = (Dictionary<string, object>)json["Device1"];
        var options = (Dictionary<string, object>)json["LGTV Companion"];
        int port = Convert.ToInt32(device["SourceHdmiInput"]);
        if (!(bool)options["AdhereDisplayTopology"] || !(bool)options["RemoteStream"] ||
            (bool)options["RemoteStreamPowerOff"] || !(bool)device["Enabled"] ||
            !(bool)device["CheckHdmiInputWhenPoweringOff"] || port < 1 || port > 4 ||
            json.ContainsKey("Device2")) return false;

        string key = Convert.ToString(device["UniqueDeviceKey"]);
        if (!Display.Valid(key)) return false;
        if (setup) tv = key;
        hdmi = "com.webos.app.hdmi" + port;
        return Match(tv, key);
    }

    static void Native(bool start)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        dynamic task = service.GetFolder(@"\LGTV Companion").GetTask("LGTVC Run Daemon Task");
        dynamic actions = task.Definition.Actions;
        dynamic action = actions.Item(1);
        if (actions.Count != 1 || !task.Enabled ||
            !Match(((string)action.Path).Trim('"'), Path.Combine(Bin, "LGTVdaemon.exe")) ||
            (string)action.Arguments != "-run_hidden") throw new InvalidOperationException();
        if (start && Active() && !OwnDaemon()) {
            // TASK_RUN_USE_SESSION_ID. The vendor task manages its own old instance.
            task.RunEx(null, 4, Session, null);
            Log("Requested native daemon in active desktop");
        }
    }

    static string Output() { int error; return Output(out error); }

    static string Output(out int error)
    {
        string path = Display.Single(out error);
        if (Match(path, tv)) return "tv";
        if (Match(path, monitor)) return "monitor";
        return "unknown";
    }

    static string Tail(string path, int bytes)
    {
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
            int n = (int)Math.Min(f.Length, bytes);
            f.Seek(-n, SeekOrigin.End);
            byte[] data = new byte[n];
            int read = f.Read(data, 0, n);
            return Encoding.UTF8.GetString(data, 0, read);
        }
    }

    static bool Connected(string tail)
    {
        return tail.LastIndexOf("CLIENT CONNECTED", StringComparison.Ordinal) >
            tail.LastIndexOf("CLIENT DISCONNECTED", StringComparison.Ordinal);
    }

    static bool Stream()
    {
        return File.Exists(SunLog) && Connected(Tail(SunLog, 524288)) && Running("sunshine", false);
    }

    static string Query(string request, string key)
    {
        var psi = new ProcessStartInfo(Path.Combine(Bin, "LGTVcli.exe"), "-request " + request + " Device1") {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Bin, RedirectStandardOutput = true
        };
        using (var p = Process.Start(psi)) {
            var output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(5800)) {
                try { p.Kill(); } catch (InvalidOperationException) { }
                return "";
            }
            try {
                var obj = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(output.Result);
                var dev = (Dictionary<string, object>)obj["Device1"];
                var payload = (Dictionary<string, object>)dev["payload"];
                return Convert.ToString(payload[key]);
            } catch { return ""; }
        }
    }

    static string Decide(string output, bool stream, string power, bool pcInput)
    {
        if (output == "monitor")
            return (power == "Active" || power == "Screen Off") && pcInput ? "poweroff" : "";
        if (output != "tv") return "";
        if (stream) return power == "Active" && pcInput ? "screenoff" : "";
        if (power == "Screen Off" && !pcInput) return "";
        return power == "Active" ? "" : "screenon";
    }

    static bool Stable(string output, bool stream)
    {
        return Active() && output != "unknown" && Output() == output && Stream() == stream;
    }

    static string Reconcile(string output, bool stream)
    {
        if (!Stable(output, stream) || !Configured(false) || !OwnDaemon()) return "";
        string power = Query("com.webos.service.tvpower/power/getPowerState", "state");
        string input = hdmi;
        bool pcInput = false;
        if (power == "Active" || power == "Screen Off")
            pcInput = Match(Query("com.webos.applicationManager/getForegroundAppInfo", "appId"), input);

        string command = Decide(output, stream, power, pcInput);
        // A session, input mapping or projection mode can change while querying the TV.
        if (command != "" && Configured(false) && input == hdmi && Stable(output, stream)) {
            var psi = new ProcessStartInfo(Path.Combine(Bin, "LGTV Companion.exe"), "-" + command + " Device1") {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Bin
            };
            Process.Start(psi).Dispose();
            Log("Requested " + command + " for " + output + " streaming=" + stream);
            return command;
        }
        Log("Checked " + output + " streaming=" + stream + " reachable=" + (power != ""));
        return "";
    }

    static void Watch()
    {
        var retry = new Retry50();
        string observed = "";
        bool streaming = false, wasActive = false, repeat = false;
        long sunStamp = -1, lgStamp = -1;
        DateTime nextDaemon = DateTime.MinValue, due = DateTime.MaxValue;
        DateTime previous = DateTime.MinValue;
        int errors = 0;
        while (true) {
            Thread.Sleep(2000);
            try {
                DateTime now = DateTime.UtcNow;
                if (!Active()) {
                    retry.Reset();
                    if (WTSGetActiveConsoleSessionId() != Session || (now - previous).TotalSeconds > 10)
                        wasActive = false;
                    continue;
                }
                bool fresh = !wasActive || (now - previous).TotalSeconds > 30;
                previous = now;
                wasActive = true;
                if (fresh) {
                    retry.Reset();
                    observed = "";
                    sunStamp = -1;
                    nextDaemon = now.AddSeconds(2);
                    due = DateTime.MaxValue;
                    repeat = false;
                }
                if (now >= nextDaemon) {
                    nextDaemon = now.AddSeconds(12);
                    if (!OwnDaemon() && Configured(false)) {
                        nextDaemon = now.AddSeconds(45);
                        Native(true);
                        due = now.AddSeconds(11);
                        repeat = false;
                    }
                }

                int pathError;
                string current = Output(out pathError);
                long sun = File.GetLastWriteTimeUtc(SunLog).Ticks;
                long lg = File.GetLastWriteTimeUtc(LgLog).Ticks;
                bool stream = sun == sunStamp ? streaming : Stream();
                bool changed = current != observed, edge = stream != streaming;
                bool wake = false;
                if (lg != lgStamp && !fresh && current == "monitor" && File.Exists(LgLog)) {
                    string tail = Tail(LgLog, 2048).TrimEnd();
                    string line = tail.Substring(tail.LastIndexOf('\n') + 1);
                    wake = line.Contains("Power state is ON") || line.Contains("will power ON") ||
                        line.Contains("will be blanked");
                }
                // Delay the check so the native app can act first. Do not continuously
                // blank a picture the user has deliberately restored during a stream.
                if (changed || edge || fresh || wake) {
                    int wait = fresh ? 12 : (current == "monitor" ? 4 : 8);
                    if (stream && current == "tv" && (edge || fresh)) wait = 17;
                    if (changed || edge || fresh || due > now.AddSeconds(wait)) due = now.AddSeconds(wait);
                    observed = current;
                    streaming = stream;
                    repeat = false;
                    Log("Output=" + observed + " streaming=" + stream + " daemonHere=" + OwnDaemon());
                }
                sunStamp = sun;
                lgStamp = lg;
                if (retry.Step(current, pathError, stream)) {
                    due = DateTime.UtcNow.AddSeconds(4);
                    continue;
                }
                if (now >= due) {
                    due = DateTime.MaxValue;
                    if (observed != "unknown" && Reconcile(observed, streaming) == "poweroff" && !repeat) {
                        repeat = true;
                        due = DateTime.UtcNow.AddSeconds(9);
                    }
                }
                errors = 0;
            } catch (Exception ex) {
                retry.Reset();
                if (++errors <= 3) Log("Check error: " + ex.GetType().Name);
                if (errors >= 5) { wasActive = false; Thread.Sleep(12000); }
            }
        }
    }

    static bool Test()
    {
        return Decide("tv", true, "Active", true) == "screenoff" &&
            Decide("tv", true, "Screen Off", true) == "" &&
            Decide("tv", false, "Screen Off", true) == "screenon" &&
            Decide("tv", false, "", false) == "screenon" &&
            Decide("tv", false, "Active", true) == "" &&
            Decide("unknown", false, "Active", true) == "" &&
            Decide("monitor", true, "Screen Off", true) == "poweroff" &&
            Decide("monitor", false, "Active", true) == "poweroff" &&
            Decide("monitor", false, "Active", false) == "" &&
            Decide("monitor", false, "", false) == "" &&
            Decide("tv", true, "Active", false) == "" &&
            !Connected("CLIENT CONNECTED\nCLIENT DISCONNECTED") &&
            Connected("CLIENT DISCONNECTED\nCLIENT CONNECTED") &&
            !Display.Valid("") && !Match("", "");
    }

    static int Main(string[] args)
    {
        try {
            if (!Test() || !Retry50.Test()) return 21;
            if (args.Length == 1 && args[0] == "--test") return 0;
            if (args.Length == 1 && (args[0] == "--check" || args[0] == "--bind")) {
                if (!Active()) return 25;
                if (!Configured(true)) return 22;
                Native(false);
                string path = Display.Single();
                if (!Display.Valid(path) || Match(path, tv)) return 23;
                if (args[0] == "--bind")
                    File.WriteAllLines(Binding, new string[] {tv, path});
                return 0;
            }
            if (args.Length != 0) return 1;
            string[] pair = File.ReadAllLines(Binding);
            if (pair.Length != 2 || !Display.Valid(pair[0]) || !Display.Valid(pair[1]) ||
                Match(pair[0], pair[1])) return 26;
            tv = pair[0];
            monitor = pair[1];
            bool first;
            using (var gate = new Mutex(true, @"Local\LGTV-Session-Recovery-v1", out first)) {
                if (!first) return 0;
                Log("Started");
                Watch();
            }
            return 0;
        } catch { return 24; }
    }
}

// Single queries only active paths. Unknown, duplicate, extended and transient layouts
// yield no target. The x64 DISPLAYCONFIG_PATH_INFO structure is 72 bytes.
internal static partial class Display
{
    const uint ActivePaths = 2;
    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags, ref uint paths, IntPtr pathArray,
        ref uint modes, IntPtr modeArray, IntPtr topology);
    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(IntPtr header);

    public static bool Valid(string key)
    {
        return key != null && key.StartsWith(@"\\?\DISPLAY#", StringComparison.OrdinalIgnoreCase)
            && !key.Contains("\r") && !key.Contains("\n");
    }

    public static string Single() { int error; return Single(out error); }

    public static string Single(out int error)
    {
        uint paths, modes;
        error = GetDisplayConfigBufferSizes(ActivePaths, out paths, out modes);
        if (error != 0 || paths != 1)
            return "";
        IntPtr path = Marshal.AllocHGlobal(72);
        IntPtr mode = Marshal.AllocHGlobal(checked((int)(modes + 1) * 72));
        IntPtr info = Marshal.AllocHGlobal(420);
        try {
            error = QueryDisplayConfig(ActivePaths, ref paths, path, ref modes, mode, IntPtr.Zero);
            if (error != 0 || paths != 1) return "";
            return Name(path, info);
        } finally {
            Marshal.FreeHGlobal(path);
            Marshal.FreeHGlobal(mode);
            Marshal.FreeHGlobal(info);
        }
    }

    static string Name(IntPtr path, IntPtr info)
    {
        // DISPLAYCONFIG_TARGET_DEVICE_NAME: header, flags, EDID data,
        // connector index, 64 wide chars for the name, then the device path.
        Marshal.WriteInt32(info, 0, 2);
        Marshal.WriteInt32(info, 4, 420);
        Marshal.WriteInt64(info, 8, Marshal.ReadInt64(path, 20));
        Marshal.WriteInt32(info, 16, Marshal.ReadInt32(path, 28));
        if (DisplayConfigGetDeviceInfo(info) != 0) return "";
        return Marshal.PtrToStringUni(IntPtr.Add(info, 164), 128).Split('\0')[0];
    }
}
