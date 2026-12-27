using System;
using System.Globalization;
using System.IO;
using System.Threading;

internal static class DisplayCheck
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static string Hint(QuotaSnapshot data, bool stale)
    {
        string text = TrayMeter.Hint(data, stale);
        Check(!String.IsNullOrWhiteSpace(text) && text.Length <= 63, "Tray hint length");
        return text;
    }

    [STAThread]
    static int Main()
    {
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        string path = Path.GetFullPath(Path.Combine("tests", "display-" + Guid.NewGuid().ToString("N") + ".txt"));
        try
        {
            var display = new MeterDisplay(path);
            Check(display.Mode == DisplayMode.Smart, "Default mode");
            File.WriteAllText(path, "unknown");
            display = new MeterDisplay(path);
            Check(display.Mode == DisplayMode.Smart, "Invalid preference");
            Check(!display.WantsTray(false, 0) && display.WantsTray(false, 1000), "Startup grace");
            Check(!display.WantsTray(true, 1100), "Hide tray when pet appears");
            display.LostPet(2000);
            Check(!display.WantsTray(false, 2000) && display.WantsTray(false, 3000), "Pet loss grace");
            Check(!display.WantsTray(true, 3100), "Return to pet");

            foreach (DisplayMode mode in new[] { DisplayMode.Tray, DisplayMode.Pet, DisplayMode.Smart })
            {
                Check(display.Select(mode) && display.Mode == mode, "Select " + mode);
                Check(new MeterDisplay(path).Mode == mode, "Persist " + mode);
                Check(display.NeedsQuota(true) && display.NeedsQuota(false) == (mode != DisplayMode.Pet),
                    "Quota refresh in " + mode);
                Check(display.WantsTray(true, 4000) == (mode == DisplayMode.Tray), "With pet in " + mode);
                if (mode != DisplayMode.Smart)
                    Check(display.WantsTray(false, 5000) == (mode == DisplayMode.Tray), "Without pet in " + mode);
            }

            var data = new QuotaSnapshot {
                ShortRemaining = 72, WeekRemaining = 46,
                ShortReset = new DateTime(2030, 5, 2, 8, 7, 0),
                WeekReset = new DateTime(2030, 12, 30, 23, 59, 0)
            };
            Check(TrayMeter.Number(null) == null && TrayMeter.Number(new QuotaSnapshot()) == null, "No quota");
            Check(TrayMeter.Number(new QuotaSnapshot { ShortRemaining = 100 }) == 100, "Only five hours");
            Check(TrayMeter.Number(new QuotaSnapshot { WeekRemaining = 0 }) == 0, "Only weekly, exhausted");
            Check(TrayMeter.Number(data) == 46, "Weekly lower");
            string fresh = Hint(data, false);
            Check(fresh.Contains("72") && fresh.Contains("46") && fresh.Contains("5/2 08:07")
                && fresh.Contains("12/30 23:59"), "Both percentages and reset times");
            Check(Hint(data, true) != fresh, "Stale reading");
            Check(Hint(null, false) != Hint(null, true), "Loading versus read failure");
            data.ShortRemaining = 3;
            Check(TrayMeter.Number(data) == 3, "Five-hour lower");
            data.ShortRemaining = data.WeekRemaining = 100;
            data.ShortReset = data.WeekReset;
            Check(Hint(data,false).Contains("100%") && Hint(data,true).Contains("重置"), "Longest hint");
            Console.WriteLine("Display checks passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        finally { File.Delete(path); }
    }
}
