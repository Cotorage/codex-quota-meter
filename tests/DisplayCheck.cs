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
        string text = MeterText.Chinese.TrayHint(data, stale);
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
            Check(Hint(new QuotaSnapshot {ShortRemaining=100},false).StartsWith("5h 100%"),"Only five hours");
            Check(MeterText.Chinese.TrayHint(new QuotaSnapshot {WeekRemaining=0},false,true).StartsWith("每周 0%"),"Weekly exhausted");
            string fresh = Hint(data, false);
            Check(fresh.Contains("72") && fresh.Contains("46") && fresh.Contains("5/2 08:07")
                && fresh.Contains("12/30 23:59"), "Both percentages and reset times");
            Check(Hint(data, true) != fresh, "Stale reading");
            Check(Hint(null, false) != Hint(null, true), "Loading versus read failure");
            Check(fresh.StartsWith("5h") && MeterText.Chinese.TrayHint(data,false,true).StartsWith("每周"),"Hovered quota first");
            data.ShortRemaining = data.WeekRemaining = 100;
            data.ShortReset = data.WeekReset;
            Check(Hint(data,false).Contains("100%") && Hint(data,true).Contains("重置"), "Longest hint");
            var en=MeterText.English;
            foreach(var text in new[]{MeterText.Chinese,en})
            foreach(bool stale in new[]{false,true})
            foreach(bool weekly in new[]{false,true})
            foreach(var reading in new[]{data,null,new QuotaSnapshot{WeekRemaining=0},new QuotaSnapshot{ShortRemaining=100}}) {
                string hint=text.TrayHint(reading,stale,weekly);
                Check(hint.Length>0 && hint.Length<=63,"Bilingual tray hint length: "+hint);
                if(reading==data && text==en) {
                    Check(hint.StartsWith(weekly?"Weekly 100%":"5h 100%") && hint.Contains("Dec 30 23:59"),
                        "English tray reset times and hover order");
                }
            }
            Check(en.Tooltip(data,false,false).Contains("Resets Dec 30 23:59"), "English pet tooltip");
            Check(en.Tooltip(data,true,false).StartsWith("Last reading"),"Stale pet tooltip");
            Check(en.TrayHint(null,true).Contains("Right-click") && en.Tooltip(null,false,false).Contains("Loading"),
                "English failure and loading messages");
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
