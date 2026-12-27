using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

internal static class ThemeCheck
{
    static int revision;

    static void Configure(string path, string contents)
    {
        File.WriteAllText(path, contents);
        // Distinct timestamps even on filesystems with coarse time resolution.
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.Date.AddDays(-1).AddMinutes(++revision));
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [STAThread]
    static int Main()
    {
        string dir = Path.GetFullPath(Path.Combine("tests", "theme-check-" + Guid.NewGuid().ToString("N")));
        string pref = Path.Combine(dir, "theme.txt");
        string languagePath = Path.Combine(dir, "language.txt");
        string config = Path.Combine(dir, "config.toml");
        Directory.CreateDirectory(dir);
        try
        {
            bool dark = false;
            Func<bool> system = () => dark;
            var theme = new MeterTheme(pref, config, system);
            Check(theme.Mode == ThemeMode.Codex && !File.Exists(pref), "First run must follow Codex");
            File.WriteAllText(pref, "invalid");
            Check(new MeterTheme(pref, config, system).Mode == ThemeMode.Codex, "Invalid preference");
            Check(!theme.IsDark(), "Missing config should use light system");
            dark = true;
            Configure(config, "[other]\nappearanceTheme = \"light\"\n");
            Check(theme.IsDark(), "Unrelated section must be ignored");
            Configure(config, "[desktop]\nappearanceTheme = 'light'\n[other]\nappearanceTheme = \"dark\"\n");
            Check(!theme.IsDark(), "Codex single-quoted light");
            Configure(config, "[desktop]\nappearanceTheme = \"system\"\n");
            Check(theme.IsDark(), "Codex system dark");
            dark = false;
            Check(!theme.IsDark(), "Codex system changed without a file write");
            Configure(config, "[desktop]\n# appearanceTheme = 'dark'\n[desktop.editor]\nappearanceTheme = 'dark'\n");
            Check(!theme.IsDark(), "Ignore comments and nested sections");
            Configure(config, " [desktop] # appearance\n  appearanceTheme = 'dark' # override\n");
            Check(theme.IsDark(), "Whitespace and inline comments");
            File.Delete(config);
            Check(!theme.IsDark(), "Deleted config must not retain the override");
            Configure(config, "[desktop]\nappearanceTheme = \"dark\"\n");
            Check(theme.IsDark(), "Codex double-quoted dark");

            var language = new MeterLanguage(languagePath, () => "zh-CN");
            using (var quit = new AutoResetEvent(false))
            using (var bar = new MeterForm(false, quit, theme: theme,
                display: new MeterDisplay(Path.Combine(dir,"display.txt")), language: language))
            {
                var menu = bar.ContextMenuStrip.Items.OfType<ToolStripMenuItem>().Single(m => m.Text == "主题");
                var choices = menu.DropDownItems.OfType<ToolStripMenuItem>().ToArray();
                var labels = new[] { "跟随 Codex", "跟随系统", "始终浅色", "始终深色" };
                var modes = new[] { ThemeMode.Codex, ThemeMode.System, ThemeMode.Light, ThemeMode.Dark };
                Check(choices.Select(m => m.Text).SequenceEqual(labels), "Theme menu order");
                Check(choices[0].Checked && choices.Count(m => m.Checked) == 1, "Default selection");
                foreach (int i in new[] { 1, 2, 3, 0 })
                {
                    dark = i == 2;
                    choices[i].PerformClick();
                    Check(theme.Mode == modes[i] && theme.IsDark() == (i == 0 || i == 3), labels[i]);
                    for (int j = 0; j < choices.Length; j++)
                        Check(choices[j].Checked == (i == j), "Exclusive check: " + labels[i]);
                    var restored = new MeterTheme(pref, config, system);
                    Check(restored.Mode == modes[i] && restored.IsDark() == theme.IsDark(), "Persist: " + labels[i]);
                    if (modes[i] == ThemeMode.System)
                    {
                        dark = true;
                        Check(theme.IsDark(), "Direct system mode follows changes");
                    }
                }
                var commands = bar.ContextMenuStrip.Items.OfType<ToolStripMenuItem>();
                var languages = commands.Single(m => m.Text == "语言 / Language").DropDownItems.OfType<ToolStripMenuItem>().ToArray();
                Check(languages.Select(m => m.Text).SequenceEqual(new[]{"跟随系统","简体中文","English"}),"Language menu");
                languages[2].PerformClick();
                Check(bar.Text == "Codex Quota Meter" && menu.Text == "Theme" && languages[0].Text == "Follow system",
                    "English title and menu");
                Check(choices.Select(m=>m.Text).SequenceEqual(new[]{"Follow Codex","Follow system","Always light","Always dark"}),
                    "Translate theme items in place");
                Check(commands.Any(m=>m.Text=="Log diagnostics for 30 minutes"),"English diagnostics");
                Check(choices[0].Checked && theme.Mode==ThemeMode.Codex,"Language keeps the theme");
                languages[0].PerformClick();
                Check(menu.Text=="主题" && choices.Select(m=>m.Text).SequenceEqual(labels),"Return to system language");
            }
            Console.WriteLine("Theme checks passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        finally
        {
            File.Delete(pref);
            File.Delete(languagePath);
            File.Delete(config);
            Directory.Delete(dir);
        }
    }
}
