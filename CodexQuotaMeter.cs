// Copyright (C) 2026 Cotorage
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Codex Quota Meter")]
[assembly: System.Reflection.AssemblyProduct("Codex Quota Meter")]
[assembly: System.Reflection.AssemblyVersion("0.3.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.3.1.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("0.3.1-preview.1")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (C) 2026 Cotorage · GPL-3.0-only")]

internal static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static readonly object sync = new object();
    static readonly Stopwatch diagnosticsTime=new Stopwatch();
    const int Minutes=30;
    static long lastFlush;
    static StreamWriter log;
    internal static bool Diagnostics { get { return log!=null; } }
    internal static bool StartLog(string file)
    {
        lock(sync) {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
                var stream=new StreamWriter(new FileStream(file,FileMode.Append,FileAccess.Write,FileShare.ReadWrite));
                if(log!=null) log.Dispose();
                log=stream;
                diagnosticsTime.Restart();
                lastFlush=0;
                Log("diagnostics duration_min="+Minutes+" until_local="+DateTime.Now.AddMinutes(Minutes).ToString("yyyy-MM-ddTHH:mm:ss"));
                return true;
            } catch(IOException) {return false;} catch(UnauthorizedAccessException) {return false;}
        }
    }
    internal static void Log(string msg)
    {
        lock(sync) {
            if(log==null) return;
            try {
                if(diagnosticsTime.Elapsed.TotalMinutes>=Minutes) {
                    log.WriteLine(DateTime.UtcNow.ToString("o")+" diagnostics-end reason=duration");
                    log.Dispose(); log=null; return;
                }
                log.WriteLine(DateTime.UtcNow.ToString("o")+" "+msg);
                // Buffer position samples. Flush on events, including release and hide.
                if(!msg.StartsWith("follow ",StringComparison.Ordinal) || diagnosticsTime.ElapsedMilliseconds-lastFlush>=250) {
                    log.Flush(); lastFlush=diagnosticsTime.ElapsedMilliseconds;
                }
            }
            catch(IOException) { log=null; }
        }
    }
    [STAThread]
    static void Main(string[] args)
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
        catch(EntryPointNotFoundException) { SetProcessDPIAware(); }
        bool fixture=Array.IndexOf(args,"--fixture")>=0;
        string key=@"Local\CodexQuotaMeter.v1"+(fixture?".test":"");
        if(Array.IndexOf(args,"--quit")>=0) {
            EventWaitHandle quit;
            if(EventWaitHandle.TryOpenExisting(key+".quit",out quit)) using(quit) quit.Set();
            return;
        }
        bool created;
        using(var instance=new Mutex(true,key,out created))
        {
            if(!created) {
                // A manual relaunch offers a way back from Pet mode with a hidden pet.
                // Scheduled activations must not pop up a menu.
                EventWaitHandle show;
                if(args.Length==0 && EventWaitHandle.TryOpenExisting(key+".menu",out show))
                    using(show) show.Set();
                return;
            }
            int idx=Array.IndexOf(args,"--log");
            if(idx>=0 && idx+1<args.Length)StartLog(args[idx+1]);
            Log("start pid="+Process.GetCurrentProcess().Id+" processors="+Environment.ProcessorCount);
            using(var desktop=fixture?null:DesktopHost.Resolve(args))
            using(var quit=new EventWaitHandle(false,EventResetMode.AutoReset,key+".quit"))
            using(var showMenu=new EventWaitHandle(false,EventResetMode.AutoReset,key+".menu"))
            {
                if(!fixture && desktop==null) { Log("stop reason=no-desktop"); return; }
                if(desktop!=null) Log("desktop pid="+desktop.Pid);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using(var bar=new MeterForm(fixture,quit,desktop:desktop){MenuRequest=showMenu}) {
                    bar.StartTracking();
                    Application.Run();
                }
            }
            Log("stop");
            lock(sync) { if(log!=null) { log.Dispose();log=null; } }
        }
    }
}

internal sealed class MeterForm:LayeredForm
{
    PetTracker tracker;
    readonly IPetPointer input;
    readonly MeterDisplay display;
    readonly Func<QuotaSnapshot> readQuota;
    TrayMeter tray;
    internal EventWaitHandle MenuRequest;
    internal bool TrayVisible {get {return tray!=null && tray.Visible;}}
    readonly EventWaitHandle quit;
    readonly WaitHandle desktop;
    readonly MeterTheme theme;
    readonly MeterLanguage language;
    MeterText ui;
    Action<MeterText> translateMenu;
    long nextThemeCheck;
    readonly bool fixture;
    readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
    readonly ToolTip tip=new ToolTip{InitialDelay=220,AutoPopDelay=12000,ReshowDelay=100};
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly ToolStripMenuItem refresh;
    readonly ToolStripLabel summary=new ToolStripLabel(){TextAlign=ContentAlignment.MiddleLeft,Visible=false};
    Rectangle anchor;
    int dpi=96;
    bool closing,loading,failed;
    const long RefreshIntervalMs=60000;
    long nextReadMs;
    QuotaSnapshot data;
    bool dark;
    bool expired;
    DateTime logAt=DateTime.MinValue;
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    long ms;
    TimeSpan cpu;
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr insert,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get { var p=base.CreateParams; p.ExStyle|=0x08000000; return p; } // no activate
    }
    internal MeterForm(bool fixture,EventWaitHandle quit,IPetPointer input=null,WaitHandle desktop=null,
                       MeterTheme theme=null,MeterDisplay display=null,Func<QuotaSnapshot> readQuota=null,
                       MeterLanguage language=null)
    {
        this.fixture=fixture; this.quit=quit; this.desktop=desktop;
        this.language=language ?? (fixture?null:MeterLanguage.ForCurrentUser());
        this.theme=fixture?null:(theme ?? MeterTheme.ForCurrentUser());
        this.input=input;
        this.readQuota=readQuota;
        if(!fixture && readQuota==null) this.readQuota=QuotaReader.Read;
        this.display=display ?? (fixture?null:MeterDisplay.ForCurrentUser());
        var rule=new ToolStripSeparator(){Visible=false};
        menu.Items.Add(summary);
        menu.Items.Add(rule);
        menu.Opening+=(s,e)=>{
            CheckLanguage();
            summary.Text=TipText();
            summary.Visible=rule.Visible=!Visible;
        };
        refresh=Command(t=>t.Refresh);
        menu.Items.Add(refresh);
        refresh.Click+=(s,e)=>RefreshData();
        if(this.display!=null) {
            var modes=Command(t=>t.Display);
            AddMode(modes,DisplayMode.Smart);
            AddMode(modes,DisplayMode.Tray);
            AddMode(modes,DisplayMode.Pet);
            menu.Items.Add(modes);
        }
        if(!fixture) {
            var themes=Command(t=>t.Theme);
            AddTheme(themes,ThemeMode.Codex);
            AddTheme(themes,ThemeMode.System);
            AddTheme(themes,ThemeMode.Light);
            AddTheme(themes,ThemeMode.Dark);
            menu.Items.Add(themes);
        }
        if(this.language!=null) {
            // Leave both language names readable even after an accidental switch.
            var languages=new ToolStripMenuItem("语言 / Language");
            AddLanguage(languages,Command(t=>t.FollowSystem),LanguageMode.System);
            AddLanguage(languages,new ToolStripMenuItem("简体中文"),LanguageMode.Chinese);
            AddLanguage(languages,new ToolStripMenuItem("English"),LanguageMode.English);
            menu.Items.Add(languages);
        }
        if(!fixture) {
            var diagnostic=Command(t=>t.Diagnostics(Program.Diagnostics));
            menu.Items.Add(diagnostic);
            menu.Opening+=(s,e)=>{diagnostic.Text=ui.Diagnostics(Program.Diagnostics);};
            diagnostic.Click+=(s,e)=>{
                string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "CodexQuotaMeter","Logs","live-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".log");
                bool ok=Program.StartLog(file);
                Notify(ui.DiagnosticStatus(ok));
            };
        }
        var exit=Command(t=>t.Quit);
        exit.Click+=(s,e)=>Finish();
        menu.Items.Add(exit);
        ApplyLanguage();
        ContextMenuStrip=menu;
        MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)tip.Show(TipText(),this,0,-76,6000);};
        clock.Interval=500;clock.Tick+=(s,e)=>Tick();
        if(fixture && readQuota==null) data=new QuotaSnapshot{ShortRemaining=72,WeekRemaining=46,Updated=DateTime.Now};
    }
    internal void StartTracking()
    {
        var handle=Handle;
        clock.Start();
        ApplyMode();
    }
    ToolStripMenuItem Command(Func<MeterText,string> label)
    {
        var item=new ToolStripMenuItem();
        translateMenu+=t=>item.Text=label(t);
        return item;
    }
    void AddLanguage(ToolStripMenuItem parent,ToolStripMenuItem item,LanguageMode mode)
    {
        item.Checked=language.Mode==mode;
        item.Click+=(s,e)=>{
            bool saved=language.Select(mode);
            foreach(ToolStripMenuItem sibling in parent.DropDownItems) sibling.Checked=sibling==item;
            ApplyLanguage();
            if(!saved) Notify(ui.LanguageNotSaved);
        };
        parent.DropDownItems.Add(item);
    }
    void CheckLanguage()
    {
        if(language!=null && language.Refresh()) ApplyLanguage();
    }
    void ApplyLanguage()
    {
        var next=language!=null && language.English?MeterText.English:MeterText.Chinese;
        if(ui==next) return;
        ui=next;
        Text=ui.AppName;
        translateMenu(ui);
        summary.Text=TipText();
        // Reuse the current reading without restarting the tracker or the CLI.
        if(tray!=null) tray.SetLanguage(ui);
        if(Visible) {tip.Hide(this);PaintBar();}
    }
    void AddMode(ToolStripMenuItem parent,DisplayMode mode)
    {
        var item=Command(t=>t.DisplayName(mode));
        item.Checked=display.Mode==mode;
        item.Click+=(s,e)=>{
            bool saved=display.Select(mode);
            foreach(ToolStripMenuItem sibling in parent.DropDownItems) sibling.Checked=sibling==item;
            if(clock.Enabled) ApplyMode();
            if(!saved) Notify(ui.DisplayNotSaved);
        };
        parent.DropDownItems.Add(item);
    }
    void Notify(string message)
    {
        if(TrayVisible) tray.Notify(message);
        else if(Visible) tip.Show(message,this,0,-40,2500);
    }
    void ApplyMode()
    {
        var mode=display==null?DisplayMode.Pet:display.Mode;
        Program.Log("display mode="+mode);
        if(mode==DisplayMode.Tray) {
            StopTracker();
            HidePet();
        } else if(tracker==null) {
            var host=desktop as DesktopHost;
            PetTracker next=null;
            next=new PetTracker(fixture,(r,d,source)=>Post(()=>{
                // A queued position from a stopped watcher must not resurrect the bar.
                if(next==tracker) Follow(r,d,source);
            }),Program.Log,input,host==null?0:host.Pid);
            tracker=next;
            tracker.Start();
        }
        UpdateDisplay(true);
    }
    void StopTracker()
    {
        if(tracker!=null){tracker.Stop();tracker=null;}
    }
    void Post(Action action)
    {
        try { if(!closing && !IsDisposed) BeginInvoke(action); }
        catch(InvalidOperationException) {}
    }
    void Finish()
    {
        closing=true;clock.Stop();StopTracker();
        if(tray!=null) tray.Hide();
        Hide();Application.ExitThread();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) {
            StopTracker();
            if(tray!=null){tray.Dispose();tray=null;}
            clock.Dispose();tip.Dispose();menu.Dispose();
        }
        base.Dispose(disposing);
    }
    void AddTheme(ToolStripMenuItem parent,ThemeMode mode)
    {
        var item=Command(t=>t.ThemeName(mode));
        item.Checked=theme.Mode==mode;
        item.Click+=(s,e)=>{
            bool saved=theme.Select(mode);
            foreach(ToolStripMenuItem sibling in parent.DropDownItems) sibling.Checked=sibling==item;
            if(UpdateTheme()) UpdateDisplay(true);
            if(!saved) Notify(ui.ThemeNotSaved);
        };
        parent.DropDownItems.Add(item);
    }
    bool UpdateTheme()
    {
        nextThemeCheck=elapsed.ElapsedMilliseconds+2000;
        if(theme==null) return false;
        bool newDark=theme.IsDark();
        if(dark==newDark) return false;
        dark=newDark;
        return true;
    }
    void Tick()
    {
        if(quit.WaitOne(0)){Finish();return;}
        if(desktop!=null && desktop.WaitOne(0)){Program.Log("desktop exited");Finish();return;}
        if(MenuRequest!=null && MenuRequest.WaitOne(0) && !menu.Visible) menu.Show(Cursor.Position);
        var now=DateTime.Now;
        if(now>=logAt)
        {
            if(Program.Diagnostics) using(var p=Process.GetCurrentProcess()){
                long t=elapsed.ElapsedMilliseconds;
                var c=p.TotalProcessorTime;
                Program.Log(String.Format(CultureInfo.InvariantCulture,"stats ms={0} cpu_ms={1:F3} ws_mb={2:F2} private_mb={3:F2} handles={4} shown={5}",
                    t-ms,(c-cpu).TotalMilliseconds,p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0,p.HandleCount,Visible));
                ms=t;cpu=c;
                if(Visible) Program.Log("self visible="+IsWindowVisible(Handle)+" hit="+(WindowFromPoint(new Point(Left+Width/2,Top+Height/2))==Handle)+" bounds="+Bounds);
            }
            logAt=now.AddSeconds(5);
        }
        UpdateDisplay(false);
    }
    // Both surfaces share one snapshot, one retry deadline and one active query.
    void UpdateDisplay(bool redraw)
    {
        if(closing) return;
        long timing=elapsed.ElapsedMilliseconds;
        bool hasPet=!anchor.IsEmpty;
        bool wantTray=display!=null && display.WantsTray(hasPet,timing);
        if(!wantTray && TrayVisible) {
            tray.Hide();
            Program.Log("tray hide");
        }
        bool active=display==null ? hasPet : display.NeedsQuota(hasPet);
        if(!active) return;
        if(redraw || timing>=nextThemeCheck) {
            if(timing>=nextThemeCheck) CheckLanguage();
            if(UpdateTheme()) redraw=true;
            if(wantTray && TrayVisible && tray.TaskbarChanged()) redraw=true;
        }
        var now=DateTime.Now;
        bool past=data!=null && (data.ShortReset<=now || data.WeekReset<=now);
        if(!expired && past) {expired=true; nextReadMs=timing; redraw=true;}
        if(wantTray && (!TrayVisible || redraw)){
            if(!TrayVisible) Program.Log("tray show");
            if(tray==null) tray=new TrayMeter(menu,ui);
            tray.Show(data,failed||expired,dark);
        } else if(hasPet && redraw) PaintBar();
        if(readQuota!=null && !loading && timing>=nextReadMs) RefreshData();
    }
    void RefreshData()
    {
        if(loading || readQuota==null || closing) return;
        long startedMs=elapsed.ElapsedMilliseconds;
        loading=true;refresh.Enabled=false;
        ThreadPool.QueueUserWorkItem(delegate{
            QuotaSnapshot result=null;
            var watch=Stopwatch.StartNew();
            try { result=readQuota(); }
            catch(Exception ex){Program.Log("quota error "+ex.GetType().Name);}
            Program.Log("quota success="+(result!=null)+" ms="+watch.ElapsedMilliseconds+
                (result==null?"":" has5h="+result.ShortRemaining.HasValue+" hasWeek="+result.WeekRemaining.HasValue));
            Post(delegate{
                if(closing)return;
                loading=false;refresh.Enabled=true;
                failed=result==null;
                if(result!=null) { data=result;expired=data.ShortReset<=DateTime.Now || data.WeekReset<=DateTime.Now; }
                // Keep successful reads one minute apart regardless of CLI latency.
                // Give failed or stale replies a full minute before retrying.
                nextReadMs=(failed||expired?elapsed.ElapsedMilliseconds:startedMs)+RefreshIntervalMs;
                UpdateDisplay(true);
            });
        });
    }
    void HidePet()
    {
        anchor=Rectangle.Empty;
        if(Visible){menu.Close();tip.Hide(this);Hide();Program.Log("hide");}
    }
    internal void Follow(Rectangle rect,int scale,string source)
    {
        if(closing || tracker==null)return;
        bool redraw=!Visible || dpi!=scale;
        if(rect.IsEmpty)
        {
            if(display!=null && !anchor.IsEmpty) display.LostPet(elapsed.ElapsedMilliseconds);
            HidePet();
            return;
        }
        anchor=rect; dpi=scale;
        if(redraw) UpdateDisplay(true);
        else
        {
            var point=Position(Size);
            // Preserve z-order on the fast path instead of reordering all topmost windows.
            SetWindowPos(Handle,new IntPtr(-1),point.X,point.Y,0,0,source=="pointer"?0x15u:0x11u);
        }
        if(!Visible) {
            Show();
            SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x53);
            Program.Log("show");
        }
        if(Program.Diagnostics)Program.Log("follow "+(anchor.Left+anchor.Width/2)+" "+anchor.Bottom+" "+Left+" "+Top+" "+Width+" "+Height+" source="+source);
    }
    Point Position(Size sz)
    {
        var center=new Point(anchor.Left+anchor.Width/2,anchor.Top+anchor.Height/2);
        var work=Screen.FromPoint(center).WorkingArea;
        int gap=(int)Math.Round(4*dpi/96.0);
        int left=center.X-sz.Width/2,top=anchor.Bottom+gap;
        if(top+sz.Height>work.Bottom)
        {
            // Dock beside the controls when there is no room below the pet.
            left=center.X-(int)(65*dpi/96.0)-sz.Width;
            if(left<work.Left)left=center.X+(int)(65*dpi/96.0);
            top=center.Y-sz.Height/2;
        }
        return new Point(Math.Min(work.Right-sz.Width,Math.Max(work.Left,left)),Math.Min(work.Bottom-sz.Height,Math.Max(work.Top,top)));
    }
    string TipText()
    {
        return ui.Tooltip(data,failed||expired,fixture);
    }
    void PaintBar()
    {
        if(anchor.IsEmpty || closing)return;
        AccessibleName=TipText();
        tip.SetToolTip(this,AccessibleName);
        using(var bmp=DrawBar(data,dpi,dark,failed||expired,ui)) Present(bmp,Position(bmp.Size));
    }
    // Keep the opaque toolbar face and its soft shadow inside one cached layer.
    // Moving the window still requires only SetWindowPos.
    const int ShadowSide=5, ShadowTop=1, ShadowBottom=6;
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x84 && IsHandleCreated) { // WM_NCHITTEST: leave the shadow click-through
            var p=PointToClient(new Point(unchecked((int)m.LParam.ToInt64())));
            float s=dpi/96f;
            if(p.X<ShadowSide*s || p.X>=ClientSize.Width-ShadowSide*s ||
               p.Y<ShadowTop*s || p.Y>=ClientSize.Height-ShadowBottom*s) {
                m.Result=new IntPtr(-1);
                return;
            }
        }
        base.WndProc(ref m);
    }
    static void Surface(Graphics g,float width,float height,float s,bool dark)
    {
        float r=15*s;
        // An opaque neutral face keeps desktop and shadow tints out of the fill.
        for(int i=4;i>=0;i--) {
            float spread=i*s;
            Pill(g,Color.FromArgb((5-i)*(dark?4:2),24,24,24),-spread,2*s-spread,
                 width+2*spread,height+2*spread,r+spread);
        }
        Pill(g,dark?Color.FromArgb(33,33,33):Color.White,0,0,width,height,r);
    }
    static void Rail(Graphics g,float x,float y,float width,float scale,int percent,Color accent,bool dark)
    {
        float thickness=(float)Math.Round(3*scale);
        float top=(float)Math.Round(y-thickness/2);
        x=(float)Math.Round(x);width=(float)Math.Round(width);
        Pill(g,dark?Color.FromArgb(45,201,219,245):Color.FromArgb(33,43,72,99),
            x,top,width,thickness,thickness/2);
        if(percent<=0)return;
        float fill=width*percent/100f;
        var tint=dark?Color.FromArgb(108,124,232):Color.FromArgb(145,200,255);
        var start=percent<=20?accent:Color.FromArgb((3*accent.R+tint.R)/4,(3*accent.G+tint.G)/4,(3*accent.B+tint.B)/4);
        using(var brush=new LinearGradientBrush(new PointF(x-1,top),new PointF(x+fill+1,top),start,accent))
        using(var path=RoundBox(x,top,fill,thickness,thickness/2)){
            g.FillPath(brush,path);
        }
    }
    internal static Bitmap DrawBar(QuotaSnapshot d,int dpi,bool dark,bool stale,MeterText ui)
    {
        int? shortPct=d==null?null:d.ShortRemaining,weekPct=d==null?null:d.WeekRemaining;
        bool dual=shortPct.HasValue && weekPct.HasValue;
        float s=dpi/96f;
        int width=(int)Math.Round((dual?122:120)*s),height=(int)Math.Round((dual?38:30)*s);
        int pad=(int)Math.Round(ShadowSide*s),top=(int)Math.Round(ShadowTop*s);
        var bmp=new Bitmap(width+2*pad,height+top+(int)Math.Ceiling(ShadowBottom*s),PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bmp)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(pad,top);
            g.PixelOffsetMode=PixelOffsetMode.Half;
            Surface(g,width,height,s,dark);
            var text=dark?Color.FromArgb(244,247,252):Color.FromArgb(23,32,48);
            var sub=dark?Color.FromArgb(197,205,219):Color.FromArgb(71,83,101);
            if(!shortPct.HasValue && !weekPct.HasValue) {
                Label(g,ui.BarStatus(stale),sub,ui.Font,11*s,width/2f,height/2f,false,centered:true);
            }
            for(int i=0;i<2;i++){
                int? value=i==0?shortPct:weekPct;
                if(!value.HasValue) continue;
                int v=Math.Max(0,Math.Min(value.Value,100));
                Color accent=i==0?(dark?Color.FromArgb(158,175,255):Color.FromArgb(64,94,214)):
                    (dark?Color.FromArgb(140,192,255):Color.FromArgb(35,102,202));
                if(v<=20)accent=dark?Color.FromArgb(255,203,114):Color.FromArgb(169,96,0);
                if(v<=10)accent=dark?Color.FromArgb(255,149,137):Color.FromArgb(182,57,42);
                var numeral=stale?sub:(v<=20?accent:text);
                float x=(dual?11+56*i:12)*s;
                float right=dual?x+44*s:width-12*s;
                float cy=dual?14*s:height/2f;
                bool compact=dual && v==100;
                Label(g,i==0?"5h":ui.ShortWeek(dual),sub,i==0 || ui.IsEnglish?"Segoe UI Semibold":ui.Font,
                    (s==1 && !compact?12:11)*s,x,cy,false);
                Label(g,v.ToString(CultureInfo.InvariantCulture),numeral,"Segoe UI Semibold",
                    (compact?12:14)*s,right-9*s,cy,true);
                Label(g,"%",numeral,"Segoe UI",(compact?10:10.5f)*s,right,cy+1*s,true);
                float bx=dual?x:(i==0?34:ui.IsEnglish?48:44)*s;
                float bw=dual?44*s:right-bx-(v==100?42:v<10?27:35)*s;
                Rail(g,bx,dual?28.5f*s:height/2f,bw,s,v,stale?sub:accent,dark);
            }
            if(stale && d!=null) Pill(g,Color.FromArgb(226,152,43),width/2f-2*s,2*s,4*s,4*s,2*s);
        }
        return bmp;
    }
}
