// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;

internal enum DisplayMode { Smart, Tray, Pet }

internal sealed class MeterDisplay
{
    readonly string path;
    // Allow the initial toolbar lookup to finish without flashing a tray icon.
    long trayAfter=750;
    internal DisplayMode Mode { get; private set; }

    internal static MeterDisplay ForCurrentUser()
    {
        return new MeterDisplay(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexQuotaMeter","display.txt"));
    }

    internal MeterDisplay(string preferenceFile)
    {
        path=preferenceFile;
        Mode=DisplayMode.Smart;
        try {
            if(!File.Exists(path)) return;
            string value=File.ReadAllText(path).Trim();
            if(Enum.IsDefined(typeof(DisplayMode),value))
                Mode=(DisplayMode)Enum.Parse(typeof(DisplayMode),value);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }

    internal bool Select(DisplayMode mode)
    {
        Mode=mode;
        trayAfter=0; // Always honor explicit choices immediately.
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path,mode.ToString());
            return true;
        } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
    }

    internal void LostPet(long nowMs) { trayAfter=nowMs+450; }
    internal bool WantsTray(bool hasPet,long nowMs)
    {
        return Mode==DisplayMode.Tray || (Mode==DisplayMode.Smart && !hasPet && nowMs>=trayAfter);
    }
    internal bool NeedsQuota(bool hasPet) {return hasPet || Mode!=DisplayMode.Pet;}
}
