using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

internal static partial class Recovery
{
    // Optional workaround. Error 50 alone cannot tell us which output the user requested.
    sealed class Retry50
    {
        static readonly string Flag = Path.Combine(Folder, "retry50.flag");
        readonly Stopwatch clock = Stopwatch.StartNew();
        long last = -1, baseline = -1, firstError = -1, lastError = -1, fallback = -1;
        long cooldown, deadline;

        public void Reset()
        {
            last = baseline = firstError = lastError = fallback = -1;
            deadline = 0; // Keep the cooldown across desktop changes.
        }

        enum Action { Skip, Hold, Wake, CheckPower }

        Action Tick(long now, string output, int error, bool eligible)
        {
            if (!eligible || (last >= 0 && now - last > 9000)) {
                Reset();
                return Action.Skip;
            }
            last = now;
            if (deadline != 0) {
                if (now < deadline && output == "monitor") return Action.CheckPower;
                Reset();
                return Action.Skip;
            }
            if (now < cooldown) return Action.Skip;
            if (error == 50 && baseline >= 0 && now - baseline >= 6000 && fallback < 0) {
                if (firstError < 0) firstError = now;
                lastError = now;
                if (now - firstError > 35000) Reset();
                return Action.Skip;
            }
            if (output != "monitor") {
                Reset();
                return Action.Skip;
            }
            if (firstError < 0) {
                if (baseline < 0) baseline = now;
                return Action.Skip;
            }
            if (fallback < 0) {
                if (lastError - firstError < 5000 || now - firstError > 35000) {
                    Reset();
                    return Action.Skip;
                }
                fallback = now;
            }
            // Avoid racing the native standby request when Windows restores the monitor.
            if (now - fallback < 5500) return Action.Hold;
            Reset();
            last = now;
            cooldown = now + 120000;
            deadline = now + 30000;
            return Action.Wake;
        }

        bool Ready()
        {
            return File.Exists(Flag) && Active() && OwnDaemon() && Configured(false) &&
                File.Exists(SunLog) && !Stream() && Display.Pair(tv, monitor) &&
                Output() == "monitor" && clock.ElapsedMilliseconds < deadline;
        }

        // True defers the ordinary monitor standby check. Never queue multiple attempts.
        public bool Step(string output, int error, bool stream)
        {
            if (!File.Exists(Flag) || stream) { Reset(); return false; }
            bool pending = deadline != 0;
            bool pair = (error == 50 || output == "monitor") && Display.Pair(tv, monitor);
            Action action = Tick(clock.ElapsedMilliseconds, output, error, pair);
            if (action == Action.Skip) {
                if (pending) Log("Retry50 stopped: timeout or display change");
                return false;
            }
            if (action == Action.Hold) return true;
            if (!Ready()) { Reset(); return false; }
            if (action == Action.Wake) {
                Process.Start(new ProcessStartInfo(Path.Combine(Bin, "LGTV Companion.exe"), "-poweron Device1") {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Bin
                }).Dispose();
                Log("Retry50 requested wake");
                return true;
            }
            if (Query("com.webos.service.tvpower/power/getPowerState", "state") != "Active") return true;
            int result = Display.External(false);
            if (result != 0) Log("Retry50 validation failed code=" + result);
            else if (Ready()) Log("Retry50 second screen request result=" + Display.External(true));
            Reset();
            return true;
        }

        // Synthetic two-second samples. No TV commands or display APIs.
        public static bool Test()
        {
            for (int scenario = 0; scenario < 10; scenario++) {
                var retry = new Retry50();
                int wakes = 0, checks = 0;
                for (int i = 0; i < 50; i++) {
                    int t = i % 28;
                    string output = t < 5 || t >= 14 ? "monitor" : "unknown";
                    if (scenario == 1 && t < 5 || scenario == 2 && t >= 14) output = "tv";
                    if (scenario == 3 && t >= 7) output = "monitor";
                    if (scenario == 4 && t >= 14) output = "unknown";
                    if (scenario == 5 && t == 15) output = "unknown";
                    if (scenario == 6 && t == 8) retry.Reset();
                    int error = output == "unknown" ? (scenario == 7 ? 122 : 50) : 0;
                    Action a = retry.Tick(i * 2000, output, error,
                        !(scenario == 8 && t == 10 || scenario == 9 && t == 16));
                    if (a == Action.Wake && (++wakes != 1 || i != 17)) return false;
                    if (a == Action.CheckPower) checks++;
                }
                if (wakes != (scenario == 0 ? 1 : 0) || checks != (scenario == 0 ? 14 : 0)) return false;
            }
            return true;
        }
    }
}

internal static partial class Display
{
    [DllImport("user32.dll")]
    static extern int SetDisplayConfig(uint paths, IntPtr p, uint modes, IntPtr m, uint flags);

    internal static int External(bool apply)
    {
        const uint ExternalTopology = 8, Validate = 64, Apply = 128;
        return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, ExternalTopology | (apply ? Apply : Validate));
    }

    // QDC_ALL_PATHS may enumerate several routes to one target. Reject any
    // available target outside the two local bindings, including unresolved ones.
    internal static bool Pair(string tv, string monitor)
    {
        const uint AllPaths = 1;
        uint paths, modes;
        if (GetDisplayConfigBufferSizes(AllPaths, out paths, out modes) != 0 ||
            paths < 2 || paths > 16384 || modes > 65536) return false;
        IntPtr p = Marshal.AllocHGlobal((int)paths * 72);
        IntPtr m = Marshal.AllocHGlobal((int)(modes + 1) * 72);
        IntPtr info = Marshal.AllocHGlobal(420);
        try {
            if (QueryDisplayConfig(AllPaths, ref paths, p, ref modes, m, IntPtr.Zero) != 0) return false;
            bool foundTV = false, foundMonitor = false;
            for (int i = 0; i < paths; i++) {
                IntPtr path = IntPtr.Add(p, i * 72);
                if (Marshal.ReadInt32(path, 60) == 0) continue;
                string key = Name(path, info);
                if (String.Equals(key, tv, StringComparison.OrdinalIgnoreCase)) foundTV = true;
                else if (String.Equals(key, monitor, StringComparison.OrdinalIgnoreCase)) foundMonitor = true;
                else return false;
            }
            return foundTV && foundMonitor;
        } finally {
            Marshal.FreeHGlobal(p);
            Marshal.FreeHGlobal(m);
            Marshal.FreeHGlobal(info);
        }
    }
}
