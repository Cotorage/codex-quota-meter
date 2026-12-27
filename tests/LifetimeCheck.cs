using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

internal static class LifetimeCheck
{
    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool desktopOk = Check(true);
        bool manualOk = Check(false);
        return desktopOk && manualOk ? 0 : 1;
    }

    static bool Check(bool hostExit)
    {
        string name = hostExit ? "desktop exit" : "manual quit";
        // An independent watchdog also catches a stalled UI message loop.
        using (var watchdog = new System.Threading.Timer(_ => {
            Console.Error.WriteLine("{0}: timed out", name);
            Environment.Exit(2);
        }, null, 5000, Timeout.Infinite))
        using (var desktop = new ManualResetEvent(false))
        using (var quit = new AutoResetEvent(false))
        using (var bar = new MeterForm(true, quit, desktop: desktop))
        using (var signal = new System.Windows.Forms.Timer { Interval = 1100 })
        {
            bool everVisible = false;
            var latency = new Stopwatch();
            bar.VisibleChanged += (s, e) => { if (bar.Visible) everVisible = true; };
            // Remain hidden through two 500 ms checks before signaling.
            signal.Tick += (s, e) => {
                signal.Stop();
                latency.Start();
                if (hostExit) desktop.Set(); else quit.Set();
            };
            bar.StartTracking();
            signal.Start();
            Application.Run();
            bool stayedAlive = latency.IsRunning;
            latency.Stop();
            bool desktopSignaled = desktop.WaitOne(0);
            // Allow 250 ms for timer jitter and message-loop teardown.
            bool ok = stayedAlive && !everVisible && latency.ElapsedMilliseconds <= 750
                && desktopSignaled == hostExit;
            Console.WriteLine("{0}: {1}, stayedAlive={2}, everVisible={3}, exitMs={4}, desktopSignaled={5}",
                name, ok ? "PASS" : "FAIL", stayedAlive, everVisible, latency.ElapsedMilliseconds, desktopSignaled);
            return ok;
        }
    }
}
