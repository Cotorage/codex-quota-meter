using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

// Read-only. Only inspect the small toolbar in a topmost pet surface.
// No title / text / value properties, input injection or screen capture.
internal sealed class PetTracker
{
    delegate bool EnumProc(IntPtr hwnd, IntPtr userData);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr userData);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll", EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr hwnd, int index);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int size);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int key, out int value, int size);

    readonly bool simulation;
    readonly int desktopPid;
    readonly Action<Rectangle,int,string> publish;
    readonly IPetPointer pointer;
    readonly DragMotion motion=new DragMotion();
    Rectangle observed;
    bool wasDown;
    long nextVisible,fastUntil,hiddenSince=-1,movingSince;
    int pushed;
    readonly Action<string> log;
    volatile bool stopped;
    IntPtr surface;
    IntPtr hiddenSurface;
    int dpi = 96;
    AutomationElement toolbar;
    Rectangle last;
    int lastDpi;
    long lastAttempt;
    long nextProbe;
    int probes, scans;
    readonly Stopwatch timer = Stopwatch.StartNew();

    internal PetTracker(bool simulation, Action<Rectangle,int,string> publish, Action<string> log, IPetPointer input=null, int desktopPid=0)
    {
        this.simulation=simulation; this.publish=publish; this.log=log;
        this.desktopPid=desktopPid;
        pointer=input ?? (simulation?null:new DesktopPointer());
    }
    internal void Start()
    {
        Thread thread = new Thread(Watch) { IsBackground=true, Name="Pet location" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }
    internal void Stop() { stopped=true; }

    bool Visible(IntPtr h)
    {
        if(h==IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return false;
        int hidden;
        return DwmGetWindowAttribute(h,14,out hidden,4)!=0 || hidden==0;
    }

    // Locate the desktop app for manual launches, including hidden windows.
    internal static DesktopHost FindDesktop()
    {
        DesktopHost host=null;
        var cls=new StringBuilder(128);
        EnumWindows(delegate(IntPtr h,IntPtr unused) {
            if(GetClassName(h,cls,cls.Capacity)==0 || cls.ToString()!="Chrome_WidgetWin_1") return true;
            int pid;
            GetWindowThreadProcessId(h,out pid);
            host=DesktopHost.Open(pid);
            return host==null;
        },IntPtr.Zero);
        return host;
    }

    bool Candidate(IntPtr h)
    {
        if(!IsWindowVisible(h) || (GetStyle(h,-20)&8)==0) return false;
        var cls=new StringBuilder(128);
        GetClassName(h,cls,cls.Capacity);
        if(simulation ? !cls.ToString().StartsWith("WindowsForms10.Window.",StringComparison.Ordinal)
                      : cls.ToString()!="Chrome_WidgetWin_1") return false;
        int pid;
        GetWindowThreadProcessId(h,out pid);
        if(desktopPid!=0) return pid==desktopPid && Visible(h);
        using(var p=Process.GetProcessById(pid))
        {
            string name=p.ProcessName;
            if(simulation) return name=="PetFixture" && Visible(h);
            return (name.Equals("ChatGPT",StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("Codex",StringComparison.OrdinalIgnoreCase)) && Visible(h);
        }
    }

    static int ReadDpi(IntPtr h)
    {
        try { return Math.Max(96,(int)GetDpiForWindow(h)); }
        catch(EntryPointNotFoundException) { return 96; }
    }
    static Rectangle Rect(System.Windows.Rect r)
    {
        if(r.IsEmpty || r.Width<=0 || r.Height<=0) return Rectangle.Empty;
        return Rectangle.FromLTRB((int)Math.Round(r.Left),(int)Math.Round(r.Top),
            (int)Math.Round(r.Right),(int)Math.Round(r.Bottom));
    }
    bool IsToolbarSize(Rectangle r)
    {
        double w=r.Width*96.0/dpi, h=r.Height*96.0/dpi;
        return w>=300 && w<=364 && h>=32 && h<=52;
    }
    AutomationElement FindToolbar(IntPtr h)
    {
        var root=AutomationElement.FromHandle(h);
        var req=new CacheRequest();
        req.Add(AutomationElement.BoundingRectangleProperty);
        req.Add(AutomationElement.ControlTypeProperty);
        req.Add(AutomationElement.IsOffscreenProperty);
        var types=new OrCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Group),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Pane),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
        AutomationElementCollection found;
        using(req.Activate()) found=root.FindAll(TreeScope.Descendants,types);
        foreach(AutomationElement group in found)
        {
            var kind=group.Cached.ControlType;
            if(kind!=ControlType.Group && kind!=ControlType.Pane) continue;
            var box=Rect(group.Cached.BoundingRectangle);
            if(!IsToolbarSize(box) || group.Cached.IsOffscreen) continue;
            // The composer extends off-screen on the right even in compact mode.
            // Its true toolbar is centered in that rectangle, not in its visible clip.
            int buttons=0;
            bool edit=false;
            foreach(AutomationElement sub in found)
            {
                var r=Rect(sub.Cached.BoundingRectangle);
                if(r.IsEmpty || !box.Contains(r)) continue;
                if(sub.Cached.ControlType==ControlType.Edit) edit=true;
                if(sub.Cached.ControlType==ControlType.Button && r.Width<=dpi*.52) buttons++;
            }
            if(edit && buttons>=1) return group;
        }
        return null;
    }

    void Locate()
    {
        scans++;
        EnumWindows(delegate(IntPtr h,IntPtr unused)
        {
            try
            {
                if(!Candidate(h)) return true;
                dpi=ReadDpi(h);
                var found=FindToolbar(h);
                if(found==null) return true;
                surface=h; toolbar=found;hiddenSurface=IntPtr.Zero;
                log("acquired dpi="+dpi);
                return false;
            }
            catch(Exception) { return true; } // A window can disappear while being enumerated.
        },IntPtr.Zero);
    }

    void Update(Rectangle bounds,string source)
    {
        if(last==bounds && lastDpi==dpi) return;
        last=bounds;lastDpi=dpi;
        if(source=="pointer")pushed++;
        publish(bounds,dpi,source);
    }
    void EndDrag(long now,string reason)
    {
        if(motion.Dragging) log("drag-end reason="+reason+" ms="+(now-motion.Started)+" updates="+pushed);
        motion.Release(now);
        nextProbe=0;
        fastUntil=now+500;
    }
    void Disconnect(string reason)
    {
        if(surface!=IntPtr.Zero) {
            long now=timer.ElapsedMilliseconds;
            if(motion.Armed) EndDrag(now,"hidden");
            log("lost reason="+reason);
            hiddenSurface=surface;
            hiddenSince=now;
            lastAttempt=now;
        }
        motion.Reset(); observed=Rectangle.Empty;
        wasDown=false;fastUntil=nextVisible=0;
        surface=IntPtr.Zero; toolbar=null;
        Update(Rectangle.Empty,"hidden");
    }
    int Sample(long now)
    {
        if(surface!=IntPtr.Zero && now>=nextVisible) {
            if(!Visible(surface)) { Disconnect("window");return 80; }
            nextVisible=now+56;
        }
        if(toolbar==null)
        {
            bool recent=hiddenSince>=0 && now-hiddenSince<8000;
            // A hidden pet normally keeps the same native window. Check its
            // visibility cheaply, allowing a slower scan for a replacement.
            bool stillHidden=hiddenSurface!=IntPtr.Zero && !Visible(hiddenSurface);
            int delay=stillHidden?1200:(recent?140:580);
            if(now-lastAttempt>=delay) {
                lastAttempt=now;
                Locate(); nextProbe=0;
            }
            if(toolbar==null)return recent?75:200;
        }

        Point pt=Point.Empty;
        bool down=false;
        bool gotPoint=pointer!=null && pointer.Read(out pt,out down);
        bool near=gotPoint && DragMotion.Near(observed,pt,dpi);
        if(gotPoint && down && !wasDown && near)
        {
            bool direct=DragMotion.OnPet(observed,pt,dpi) && pointer.OnSurface(surface,pt);
            motion.Arm(observed,pt,dpi,now,direct);
            pushed=0;
            nextProbe=now;
        }
        wasDown=gotPoint && down;
        if(motion.Armed && !wasDown) EndDrag(now,"release");

        if(now>=nextProbe)
        {
            probes++;
            dpi=ReadDpi(surface);
            Rectangle b=Rect(toolbar.Current.BoundingRectangle);
            if(!IsToolbarSize(b) || toolbar.Current.IsOffscreen) {
                Disconnect("toolbar");return 80;
            }
            if(!observed.IsEmpty && b!=observed)fastUntil=now+350;
            observed=b;
            motion.Observe(b);
            if(motion.Dragging && !motion.Confirmed && now-movingSince>370) {
                // A click on another overlay control must not pull the bar away.
                EndDrag(now,"unconfirmed");
            }
            int interval=motion.Dragging?108:motion.Armed?24:
                motion.Settling?24:simulation?24:now<fastUntil?30:460;
            nextProbe=now+interval;
        }
        bool moving=motion.Dragging;
        if(motion.Armed && motion.Move(pt))
        {
            if(!moving) {
                movingSince=now;
                log("drag-start direct="+motion.Direct+" threshold_ms="+(now-motion.Started));
            }
            Update(motion.Projected,"pointer");
        }
        else if(motion.Settling)
        {
            Rectangle corrected;
            if(motion.Correct(observed,now,out corrected))
                log("settle ms="+(now-motion.Released)+" dx="+(observed.X-motion.Projected.X)+" dy="+(observed.Y-motion.Projected.Y));
            Update(corrected,"settle");
        }
        else Update(observed,"uia");

        if(motion.Armed || motion.Settling)return 10;
        if(simulation || near || now<fastUntil)return 15;
        return 40;
    }
    void Watch()
    {
        long report=0;
        lastAttempt=-2000;
        using(var wait=new MotionWait())
        {
            log("timer precise="+wait.Precise+" drag_period_ms=10");
            while(!stopped)
            {
                long now=timer.ElapsedMilliseconds;
                int delay;
                try { delay=Sample(now); }
                catch(Exception ex) { Disconnect(ex.GetType().Name); delay=100; }
                if(now>=report)
                {
                    log("watch attached="+(toolbar!=null)+" reads="+probes+" scans="+scans);
                    report=now+10000;
                }
                // Include time spent acquiring UIA bounds in the frame budget.
                wait.Wait((int)Math.Max(2,delay-(timer.ElapsedMilliseconds-now)));
            }
        }
    }
}
