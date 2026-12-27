// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

// The form owns the data and the menu. This class owns just the shell icon.
internal sealed class TrayMeter : IDisposable
{
    readonly NotifyIcon tray=new NotifyIcon();
    Icon image;
    internal bool Visible {get {return tray.Visible;}}

    internal TrayMeter(ContextMenuStrip menu)
    {
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=(s,e)=>{
            if(e.Button==MouseButtons.Left && tray.Visible && !menu.Visible)
                menu.Show(Cursor.Position);
        };
    }

    internal static int? Number(QuotaSnapshot data)
    {
        if(data==null) return null;
        if(!data.ShortRemaining.HasValue) return data.WeekRemaining;
        if(!data.WeekRemaining.HasValue) return data.ShortRemaining;
        return Math.Min(data.ShortRemaining.Value,data.WeekRemaining.Value);
    }

    static string Detail(string name,int? percent,DateTime? reset)
    {
        if(!percent.HasValue) return name+" 暂无数据";
        return name+" "+percent.Value.ToString(CultureInfo.InvariantCulture)+"%"+
            (reset.HasValue?"  "+reset.Value.ToString("M/d HH:mm",CultureInfo.InvariantCulture)+" 重置":"");
    }

    internal static string Hint(QuotaSnapshot data,bool stale)
    {
        // .NET Framework NotifyIcon.Text allows at most 63 UTF-16 characters.
        if(data==null) return stale?"Codex 额度暂不可用，右键可重试":"Codex 额度读取中…";
        string title="Codex "+(stale?"旧值 ":"剩余 ")+data.Updated.ToString("HH:mm",CultureInfo.InvariantCulture);
        return title+"\n"+Detail("5h",data.ShortRemaining,data.ShortReset)+
            "\n"+Detail("周",data.WeekRemaining,data.WeekReset);
    }

    internal void Show(QuotaSnapshot data,bool stale,bool dark)
    {
        int size=Math.Max(16,SystemInformation.SmallIconSize.Width);
        Icon next=TrayBadge.Create(size,Number(data),stale,dark);
        var previous=image;
        tray.Text=Hint(data,stale);
        tray.Icon=next;
        image=next;
        tray.Visible=true;
        if(previous!=null) previous.Dispose();
    }
    internal void Notify(string message)
    {
        if(Visible) tray.ShowBalloonTip(2500,"Codex 额度条",message,ToolTipIcon.Info);
    }
    internal void Hide() {tray.Visible=false;}
    public void Dispose()
    {
        tray.Visible=false;
        tray.ContextMenuStrip=null;
        tray.Dispose();
        if(image!=null){image.Dispose();image=null;}
    }
}
