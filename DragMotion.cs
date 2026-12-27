using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

// The desktop implementation only reads current state. Tests can replay an
// isolated sequence without moving the system cursor or injecting clicks.
internal interface IPetPointer
{
    bool Read(out Point point, out bool down);
    bool OnSurface(IntPtr surface, Point point);
}

internal sealed class DesktopPointer : IPetPointer
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flag);

    public bool Read(out Point point,out bool down)
    {
        down=(GetAsyncKeyState(1)&0x8000)!=0;
        return GetCursorPos(out point);
    }
    public bool OnSurface(IntPtr surface,Point point)
    {
        IntPtr hit=WindowFromPoint(point);
        return hit==surface || GetAncestor(hit,2)==surface;
    }
}

internal sealed class DragMotion
{
    public bool Armed {get;private set;}
    public bool Dragging {get;private set;}
    public bool Settling {get;private set;}
    public Rectangle Origin {get;private set;}
    public Rectangle Projected {get;private set;}
    public long Started {get;private set;}
    public long Released {get;private set;}
    public bool Confirmed {get;private set;}
    public bool Direct {get;private set;}
    Point start;
    int threshold;
    public static bool Near(Rectangle bar, Point p, int dpi)
    {
        if(bar.IsEmpty)return false;
        int cx=bar.Left+bar.Width/2;
        return Math.Abs(p.X-cx)<=dpi*1.55 && p.Y>=bar.Top-dpi*2.8 && p.Y<=bar.Bottom+12;
    }
    public static bool OnPet(Rectangle bar,Point p,int dpi)
    {
        return Math.Abs(p.X-(bar.Left+bar.Width/2))<=dpi*.75 &&
               p.Y>=bar.Top-dpi*1.65 && p.Y<=bar.Top+3;
    }
    public void Arm(Rectangle bar,Point p,int dpi,long now,bool direct)
    {
        Origin=Projected=bar;
        start=p;
        Started=now;
        Direct=direct;
        threshold=Math.Max(3,(int)Math.Round(3*dpi/96.0));
        Armed=true; Confirmed=Dragging=Settling=false;
    }
    public void Observe(Rectangle bar)
    {
        // A point over transparent parts or a toolbar control is not a pet
        // drag unless the actual toolbar has started moving too.
        if(Armed && (Math.Abs(bar.X-Origin.X)>=2 || Math.Abs(bar.Y-Origin.Y)>=2))
            Confirmed=true;
    }
    public bool Move(Point p)
    {
        if(!Armed || (!Direct && !Confirmed))return false;
        int dx=p.X-start.X,dy=p.Y-start.Y;
        if(!Dragging && Math.Max(Math.Abs(dx),Math.Abs(dy))<threshold)return false;
        Dragging=true;
        var b=Origin;
        b.Offset(dx,dy);
        Projected=b;
        return true;
    }
    public void Release(long now)
    {
        Released=now;
        Settling=Dragging;
        Armed=Dragging=false;
    }
    public void Reset(){Armed=Dragging=Settling=Confirmed=Direct=false;}

    public bool Correct(Rectangle bar,long now,out Rectangle result)
    {
        // The accessibility provider can deliver a fresh X with an old Y.
        // Hold the last pointer position briefly, then ease to the real
        // toolbar instead of jumping back to the stale Y on button up.
        long age=now-Released;
        int dx=bar.X-Projected.X,dy=bar.Y-Projected.Y;
        if(age<175 && Math.Max(Math.Abs(dx),Math.Abs(dy))>4) {
            result=Projected;
            return false;
        }
        if(age>=275 || (Math.Abs(dx)<=4 && Math.Abs(dy)<=4)) {
            result=bar;
            Settling=false;
            return true;
        }
        double f=Math.Min(1.0,(age-175)/100.0);
        f=f*f*(3-2*f);
        result=new Rectangle(Projected.X+(int)Math.Round(dx*f),Projected.Y+(int)Math.Round(dy*f),bar.Width,bar.Height);
        return false;
    }
}

// Only request short precise waits on the tracking thread. No process-wide
// timer resolution changes, spin waiting or global mouse hooks.
internal sealed class MotionWait : IDisposable
{
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr CreateWaitableTimerEx(IntPtr attributes,string name,uint flags,uint access);
    [DllImport("kernel32.dll")]
    static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,uint limit);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    IntPtr handle;
    internal MotionWait()
    {
        try { handle=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002); }
        catch(EntryPointNotFoundException) {}
    }
    internal bool Precise { get {return handle!=IntPtr.Zero;} }
    internal void Wait(int delay)
    {
        if(handle!=IntPtr.Zero && delay<=16) {
            long due=-10000L*Math.Max(1,delay);
            if(SetWaitableTimer(handle,ref due,0,IntPtr.Zero,IntPtr.Zero,false)
               && WaitForSingleObject(handle,60)!=0xffffffff)return;
        }
        Thread.Sleep(Math.Max(1,delay));
    }
    public void Dispose(){if(handle!=IntPtr.Zero){CloseHandle(handle);handle=IntPtr.Zero;}}
}
