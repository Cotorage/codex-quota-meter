// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Windows.Forms;

// A separate shell identifier for each window keeps the numbers legible at 16px.
internal sealed class TrayMeter : IDisposable
{
    internal readonly NotifyIcon ShortIcon=new NotifyIcon();
    internal readonly NotifyIcon WeekIcon=new NotifyIcon();
    readonly ContextMenuStrip menu;
    MeterText ui;
    TrayDetails details;
    QuotaSnapshot snapshot;
    bool stale, panelDark, shellDark;
    int iconSize;
    internal bool Visible {get {return ShortIcon.Visible || WeekIcon.Visible;}}
    internal bool DetailsVisible {get {return details!=null && details.Visible;}}

    internal TrayMeter(ContextMenuStrip menu,MeterText ui)
    {
        this.menu=menu;
        this.ui=ui;
        menu.Opening+=CloseDetails;
        ShortIcon.ContextMenuStrip=WeekIcon.ContextMenuStrip=menu;
        ShortIcon.MouseClick+=Clicked;
        WeekIcon.MouseClick+=Clicked;
    }
    void CloseDetails(object sender,System.ComponentModel.CancelEventArgs e)
    {
        if(DetailsVisible) details.Hide();
    }
    void Clicked(object sender,MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Left && !menu.Visible) ToggleDetails(Cursor.Position);
    }
    void ToggleDetails(Point point)
    {
        if(!Visible) return;
        if(details==null) details=new TrayDetails();
        details.Toggle(point,snapshot,stale,panelDark,ui);
    }

    internal void SetLanguage(MeterText value)
    {
        ui=value;
        if(ShortIcon.Visible) ShortIcon.Text=ui.TrayHint(snapshot,stale);
        if(WeekIcon.Visible) WeekIcon.Text=ui.TrayHint(snapshot,stale,true);
        if(DetailsVisible) details.UpdateReading(snapshot,stale,panelDark,ui);
    }

    // The transparent glyphs sit on Explorer, independent of the client's theme.
    static bool DarkTaskbar()
    {
        if(SystemInformation.HighContrast) return SystemColors.Window.GetBrightness()<0.5f;
        try {
            return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "SystemUsesLightTheme",0))==0;
        } catch(Exception) {return true;}
    }
    static int IconSize {get {return Math.Max(16,SystemInformation.SmallIconSize.Width);}}
    internal bool TaskbarChanged() {return shellDark!=DarkTaskbar() || iconSize!=IconSize;}

    void SetReading(NotifyIcon icon,int? value,bool weekly)
    {
        var previous=icon.Icon;
        icon.Text=ui.TrayHint(snapshot,stale,weekly);
        icon.Icon=TrayBadge.Create(iconSize,value,stale,shellDark,weekly);
        icon.Visible=true;
        if(previous!=null) previous.Dispose();
    }
    internal void Show(QuotaSnapshot data,bool stale,bool dark)
    {
        snapshot=data;this.stale=stale;panelDark=dark;
        shellDark=DarkTaskbar();iconSize=IconSize;
        int? hours=data==null?null:data.ShortRemaining;
        int? week=data==null?null:data.WeekRemaining;
        // Keep a single actionable placeholder while waiting for the first reading.
        if(hours.HasValue || !week.HasValue) SetReading(ShortIcon,hours,false);
        else ShortIcon.Visible=false;
        if(week.HasValue) SetReading(WeekIcon,week,true);
        else WeekIcon.Visible=false;
        if(DetailsVisible) details.UpdateReading(snapshot,stale,panelDark,ui);
    }
    internal void Notify(string message)
    {
        if(Visible) (ShortIcon.Visible?ShortIcon:WeekIcon).ShowBalloonTip(2500,ui.AppName,message,ToolTipIcon.Info);
    }
    internal void Hide()
    {
        if(DetailsVisible) details.Hide();
        ShortIcon.Visible=WeekIcon.Visible=false;
    }
    static void Release(NotifyIcon icon)
    {
        var image=icon.Icon;
        icon.ContextMenuStrip=null;
        icon.Dispose();
        if(image!=null) image.Dispose();
    }
    public void Dispose()
    {
        Hide();
        menu.Opening-=CloseDetails;
        if(details!=null) details.Dispose();
        Release(ShortIcon); Release(WeekIcon);
    }
}
