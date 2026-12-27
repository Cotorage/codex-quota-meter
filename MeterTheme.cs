using System;
using System.IO;
using System.Text.RegularExpressions;

internal enum ThemeMode { Codex, System, Light, Dark }

internal sealed class MeterTheme
{
    readonly string preferencePath, configPath;
    readonly Func<bool> systemDark;
    DateTime lastWrite;
    long lastLength=-1;
    ThemeMode codexMode=ThemeMode.System;
    internal ThemeMode Mode { get; private set; }

    internal static MeterTheme ForCurrentUser()
    {
        var home=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(String.IsNullOrWhiteSpace(home))
            home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new MeterTheme(Path.Combine(local,"CodexQuotaMeter","theme.txt"),
            Path.Combine(home,"config.toml"),WindowsDark);
    }

    internal MeterTheme(string preferencePath,string configPath,Func<bool> systemDark)
    {
        this.preferencePath=preferencePath;
        this.configPath=configPath;
        this.systemDark=systemDark;
        Mode=ThemeMode.Codex;
        try {
            if(!File.Exists(preferencePath)) return;
            string saved=File.ReadAllText(preferencePath).Trim();
            if(Enum.IsDefined(typeof(ThemeMode),saved))
                Mode=(ThemeMode)Enum.Parse(typeof(ThemeMode),saved);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }

    internal bool Select(ThemeMode mode)
    {
        Mode=mode;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(preferencePath));
            File.WriteAllText(preferencePath,mode.ToString());
            return true;
        } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
    }

    internal bool IsDark()
    {
        ThemeMode effective=Mode==ThemeMode.Codex ? ReadCodex() : Mode;
        return effective==ThemeMode.Dark || (effective==ThemeMode.System && systemDark());
    }

    static bool WindowsDark()
    {
        try { return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0; }
        catch(Exception) { return false; }
    }

    ThemeMode ReadCodex()
    {
        // The desktop client rewrites config.toml on a settings change. Only
        // reopen a changed file, and never block the client from replacing it.
        try {
            var info=new FileInfo(configPath);
            if(!info.Exists) { lastLength=-1; return codexMode=ThemeMode.System; }
            if(info.LastWriteTimeUtc==lastWrite && info.Length==lastLength) return codexMode;
            using(var file=new FileStream(configPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(file)) codexMode=ReadAppearance(reader);
            lastWrite=info.LastWriteTimeUtc;
            lastLength=info.Length;
        } catch(IOException) { /* Retry a file being replaced on the next tick. */ }
          catch(UnauthorizedAccessException) { lastLength=-1; return codexMode=ThemeMode.System; }
        return codexMode;
    }

    // Only the desktop appearance matters. Terminal, code and project themes
    // are independent settings and must not influence the pet.
    static ThemeMode ReadAppearance(TextReader reader)
    {
        bool desktop=false;
        string line;
        while((line=reader.ReadLine())!=null) {
            line=line.TrimStart();
            if(line.StartsWith("[",StringComparison.Ordinal)) {
                if(desktop) break;
                desktop=Regex.IsMatch(line,@"^\[\s*(?:desktop|""desktop""|'desktop')\s*\]\s*(?:#.*)?$");
                continue;
            }
            if(!desktop) continue;
            var match=Regex.Match(line,@"^(?:appearanceTheme|""appearanceTheme""|'appearanceTheme')\s*=\s*([""'])(dark|light|system)\1\s*(?:#.*)?$");
            if(!match.Success) continue;
            switch(match.Groups[2].Value) {
                case "dark": return ThemeMode.Dark;
                case "light": return ThemeMode.Light;
                default: return ThemeMode.System;
            }
        }
        return ThemeMode.System;
    }
}
