// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Globalization;

// Immutable per-language strings and formatting. Do not change the culture
// of the process, the CLI protocol or any of the stored preferences.
internal sealed class MeterText
{
    internal static readonly MeterText Chinese=new MeterText(false);
    internal static readonly MeterText English=new MeterText(true);
    internal readonly bool IsEnglish;
    MeterText(bool english) {IsEnglish=english;}
    string Pick(string zh,string en) {return IsEnglish?en:zh;}

    internal string Font {get{return Pick("Microsoft YaHei UI","Segoe UI");}}
    internal string AppName {get{return Pick("Codex 额度条","Codex Quota Meter");}}
    internal string Refresh {get{return Pick("刷新额度","Refresh quota");}}
    internal string Display {get{return Pick("显示模式","Display mode");}}
    internal string Theme {get{return Pick("主题","Theme");}}
    internal string FollowSystem {get{return Pick("跟随系统","Follow system");}}
    internal string Quit {get{return Pick("退出额度条","Quit");}}
    internal string DisplayName(DisplayMode mode)
    {
        switch(mode) {
            case DisplayMode.Smart: return Pick("智能模式","Smart");
            case DisplayMode.Tray: return Pick("托盘模式","System tray");
            default: return Pick("桌宠模式","Desktop pet");
        }
    }
    internal string ThemeName(ThemeMode mode)
    {
        switch(mode) {
            case ThemeMode.Codex: return Pick("跟随 Codex","Follow Codex");
            case ThemeMode.System: return FollowSystem;
            case ThemeMode.Light: return Pick("始终浅色","Always light");
            default: return Pick("始终深色","Always dark");
        }
    }
    internal string Diagnostics(bool restart)
    {
        return restart?Pick("重新记录 30 分钟诊断日志","Restart 30-minute diagnostic log")
                      :Pick("记录 30 分钟诊断日志","Log diagnostics for 30 minutes");
    }
    internal string DiagnosticStatus(bool started)
    {
        return started?Pick("已开始记录 30 分钟","Recording diagnostics for 30 minutes.")
                      :Pick("日志目录不可写","Cannot write to the log folder.");
    }
    internal string DisplayNotSaved {get{return Pick("已切换显示模式，本次选择未能保存","Display mode changed but could not be saved.");}}
    internal string ThemeNotSaved {get{return Pick("已切换主题，本次选择未能保存","Theme changed but could not be saved.");}}
    internal string LanguageNotSaved {get{return Pick("已切换语言，本次选择未能保存","Language changed but could not be saved.");}}

    internal string PanelTitle {get{return Pick("Codex 余量","Codex quota");}}
    internal string Period(bool weekly) {return weekly?Pick("每周","Weekly"):Pick("5 小时","5 hours");}
    internal string ShortWeek(bool dual) {return dual?Pick("周","1w"):Pick("每周","Week");}
    internal string BarStatus(bool failed)
    {
        return failed?Pick("额度暂不可用","Quota unavailable"):Pick("额度读取中…","Loading quota…");
    }
    internal string PanelStatus(bool failed)
    {
        return failed?Pick("额度暂不可用，右键可重试","Unavailable. Right-click to retry.")
                     :Pick("正在读取额度…","Loading quota…");
    }
    static string Time(DateTime t) {return t.ToString("HH:mm",CultureInfo.InvariantCulture);}
    string DateAndTime(DateTime t)
    {
        return t.ToString(Pick("M/d HH:mm","MMM d HH:mm"),CultureInfo.InvariantCulture);
    }
    internal string Updated(DateTime time,bool stale)
    {
        if(IsEnglish) return (stale?"Last read ":"Updated ")+Time(time);
        return Time(time)+(stale?" 旧值":" 更新");
    }
    internal string Reset(DateTime? reset,bool compact)
    {
        if(!reset.HasValue) return Pick("重置时间未知","Reset unknown");
        var t=reset.Value;
        string when=compact && t.Date==DateTime.Today?Time(t):DateAndTime(t);
        return IsEnglish?"Resets "+when:when+" 重置";
    }
    string Detail(string label,int? remaining,DateTime? reset,bool tray)
    {
        string gap=tray?" ":"   ";
        if(!remaining.HasValue) return label+gap+Pick(tray?"暂无数据":"暂未返回","Not reported");
        string result=label+gap+remaining.Value.ToString(CultureInfo.InvariantCulture)+"%";
        if(!reset.HasValue) return result;
        if(tray && IsEnglish) return result+" ↻ "+DateAndTime(reset.Value);
        return result+(tray?"  ":"   ")+Reset(reset,false);
    }
    internal string Tooltip(QuotaSnapshot data,bool stale,bool fixture)
    {
        if(data==null) return stale?Pick("读取失败，右键可重试","Could not load quota. Right-click to retry.")
                                  :Pick("正在读取 Codex 额度…","Loading Codex quota…");
        string title=fixture?Pick("模拟额度","Sample quota"):
            (stale?Pick("上次读数","Last reading"):Pick("剩余额度","Remaining quota"))+" · "+Time(data.Updated);
        return title+Environment.NewLine+Detail(Period(false),data.ShortRemaining,data.ShortReset,false)+
                     Environment.NewLine+Detail(Period(true),data.WeekRemaining,data.WeekReset,false);
    }
    internal string TrayHint(QuotaSnapshot data,bool stale,bool weekly=false)
    {
        // NotifyIcon.Text accepts 63 UTF-16 units. Both lines must fit even
        // with 100%, a two-digit day and a reset time on each line.
        if(data==null || (!data.ShortRemaining.HasValue && !data.WeekRemaining.HasValue))
            return stale?Pick("Codex 额度暂不可用，右键可重试","Codex quota unavailable. Right-click to retry.")
                        :Pick("Codex 额度读取中…","Loading Codex quota…");
        string shortLine=Detail("5h",data.ShortRemaining,data.ShortReset,true);
        string weekLine=Detail(Period(true),data.WeekRemaining,data.WeekReset,true);
        string title=(stale?Pick("Codex 旧值 ","Stale · "):Pick("Codex 剩余 ","Codex · "))+Time(data.Updated);
        return (weekly?weekLine+"\n"+shortLine:shortLine+"\n"+weekLine)+"\n"+title;
    }
}
