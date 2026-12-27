// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

internal enum LanguageMode { System, Chinese, English }

internal sealed class MeterLanguage
{
    readonly string path;
    readonly Func<string> systemLanguage;
    internal LanguageMode Mode { get; private set; }
    internal bool English { get; private set; }

    [DllImport("kernel32.dll")]
    static extern ushort GetUserDefaultUILanguage();

    static string WindowsLanguage()
    {
        // The user's display language can differ from the regional date/number format.
        try { return CultureInfo.GetCultureInfo(GetUserDefaultUILanguage()).Name; }
        catch(CultureNotFoundException) { return CultureInfo.CurrentUICulture.Name; }
    }

    internal static MeterLanguage ForCurrentUser()
    {
        return new MeterLanguage(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexQuotaMeter","language.txt"),WindowsLanguage);
    }

    internal MeterLanguage(string preferenceFile,Func<string> systemLanguage)
    {
        path=preferenceFile;
        this.systemLanguage=systemLanguage;
        Mode=LanguageMode.System;
        try {
            if(File.Exists(path)) {
                string value=File.ReadAllText(path).Trim();
                if(Enum.IsDefined(typeof(LanguageMode),value))
                    Mode=(LanguageMode)Enum.Parse(typeof(LanguageMode),value);
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        Refresh();
    }

    internal bool Select(LanguageMode mode)
    {
        Mode=mode;
        Refresh();
        if(String.IsNullOrEmpty(path)) return false;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path,mode.ToString());
            return true;
        } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
    }

    internal bool Refresh()
    {
        bool previous=English;
        if(Mode==LanguageMode.System) {
            string name=systemLanguage() ?? "";
            English=!(name.Equals("zh",StringComparison.OrdinalIgnoreCase) ||
                      name.StartsWith("zh-",StringComparison.OrdinalIgnoreCase));
        } else English=Mode==LanguageMode.English;
        return previous!=English;
    }
}
