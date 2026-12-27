// Optional Windows shell integration test. No changes to the desktop client,
// physical pointer, taskbar preferences or the user's stored display mode.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class TraySession
{
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    [StructLayout(LayoutKind.Sequential)]
    struct TrayId {public int size;public IntPtr hwnd;public uint id;public Guid guid;}
    [DllImport("shell32.dll")]
    static extern int Shell_NotifyIconGetRect(ref TrayId id,out Rectangle rect);

    static void Check(bool ok,string name)
    {
        if(!ok) throw new InvalidOperationException(name);
        Console.WriteLine("PASS: "+name);
    }
    static void Pump(int milliseconds)
    {
        var t=Stopwatch.StartNew();
        do { Application.DoEvents(); Thread.Sleep(10); } while(t.ElapsedMilliseconds<milliseconds);
    }
    // Only the test inspects the .NET Framework wrapper to verify registration
    // with Explorer. NotifyIcon.Visible alone describes the requested state.
    static object Field(object obj,string key)
    {
        return obj.GetType().GetFields(Fields).Single(f=>
            String.Equals(f.Name.TrimStart('_'),key,StringComparison.OrdinalIgnoreCase)).GetValue(obj);
    }
    static TrayId Identifier(NotifyIcon icon)
    {
        return new TrayId {size=Marshal.SizeOf(typeof(TrayId)),
            hwnd=((NativeWindow)Field(icon,"window")).Handle,id=Convert.ToUInt32(Field(icon,"id"))};
    }
    static bool Registered(TrayId id)
    {
        Rectangle rect;
        return Shell_NotifyIconGetRect(ref id,out rect)>=0;
    }
    [STAThread]
    static int Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var pref=Path.GetFullPath(Path.Combine("tests","display-"+Guid.NewGuid().ToString("N")+".txt"));
        var display=new MeterDisplay(pref);
        int reads=0;
        Func<QuotaSnapshot> read=()=>{
            int n=Interlocked.Increment(ref reads);
            return new QuotaSnapshot{ShortRemaining=72,WeekRemaining=n==1?46:15,Updated=DateTime.Now};
        };
        try {
            using(var quit=new AutoResetEvent(false))
            using(var host=new ManualResetEvent(false))
            using(var bar=new MeterForm(true,quit,desktop:host,display:display,readQuota:read)){
                var commands=bar.ContextMenuStrip.Items.OfType<ToolStripMenuItem>();
                var modes=commands.Single(m=>m.Text=="显示模式").DropDownItems.OfType<ToolStripMenuItem>().ToArray();
                Check(modes.Length==3 && modes[0].Checked,"Smart mode selected");
                bar.StartTracking();
                Pump(1550);
                Check(!bar.Visible && bar.TrayVisible && reads==1,"Cold start with no pet");
                var icon=(NotifyIcon)Field(Field(bar,"tray"),"tray");
                var id=Identifier(icon);
                Check(Registered(id) && icon.Text.Contains("46%"),"Explorer registration and initial tooltip");
                commands.Single(m=>m.Text=="刷新额度").PerformClick();
                Pump(350);
                Check(reads==2 && icon.Text.Contains("15%"),"Refresh from tray changes the reading");
                var rect=new Rectangle(70,90,330,40);
                bar.Follow(rect,96,"test");
                Pump(120);
                Check(bar.Visible && !bar.TrayVisible && !Registered(id),"Bar replaces tray");
                bar.Follow(Rectangle.Empty,96,"hidden");
                Pump(120);
                Check(!bar.Visible && !bar.TrayVisible,"No flicker on brief loss");
                Pump(1050);
                Check(!bar.Visible && bar.TrayVisible && Registered(id),"Tray after hiding");
                bar.Follow(rect,96,"test");
                Check(bar.Visible && !bar.TrayVisible,"Restore attached bar");
                modes[1].PerformClick();
                bar.Follow(rect,96,"stale");
                Check(!bar.Visible && bar.TrayVisible && Field(bar,"tracker")==null,"Fixed tray stops tracking");
                modes[2].PerformClick();
                Pump(1050);
                Check(!bar.Visible && !bar.TrayVisible,"Pet-only mode stays hidden");
                modes[0].PerformClick();
                Pump(150);
                Check(bar.TrayVisible && reads==2 && modes.Count(m=>m.Checked)==1,"Reuse snapshot across modes");
                host.Set();
                Pump(750);
                Check(!bar.TrayVisible && !Registered(id),"Tray unregistered on desktop exit");
            }
            return 0;
        } finally {File.Delete(pref);}
    }
}
