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
    static bool IconState(TrayMeter tray,TrayId shortId,TrayId weekId,bool hasShort,bool hasWeek)
    {
        return tray.ShortIcon.Visible==hasShort && tray.WeekIcon.Visible==hasWeek &&
            Registered(shortId)==hasShort && Registered(weekId)==hasWeek;
    }
    static bool BothHints(TrayMeter tray,string shortValue,string weekValue)
    {
        string a=tray.ShortIcon.Text,b=tray.WeekIcon.Text;
        return a.StartsWith("5h",StringComparison.Ordinal) && b.StartsWith("每周",StringComparison.Ordinal)
            && a.Contains(shortValue) && a.Contains(weekValue) && b.Contains(shortValue) && b.Contains(weekValue);
    }
    // Exercise both MouseClick subscriptions without moving the user's pointer.
    static void ClickIcon(NotifyIcon icon)
    {
        typeof(NotifyIcon).GetMethod("OnMouseClick",Fields).Invoke(icon,
            new object[]{new MouseEventArgs(MouseButtons.Left,1,0,0,0)});
        Pump(100);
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
            if(n==3) return new QuotaSnapshot{WeekRemaining=88,Updated=DateTime.Now};
            if(n==4) return new QuotaSnapshot{ShortRemaining=37,Updated=DateTime.Now};
            return new QuotaSnapshot{ShortRemaining=72,WeekRemaining=n==2?15:46,Updated=DateTime.Now};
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
                var tray=(TrayMeter)Field(bar,"tray");
                var shortId=Identifier(tray.ShortIcon);
                var weekId=Identifier(tray.WeekIcon);
                Check(shortId.hwnd!=weekId.hwnd || shortId.id!=weekId.id,"Distinct shell identifiers");
                Check(IconState(tray,shortId,weekId,true,true) && BothHints(tray,"72%","46%"),
                    "Both Explorer icons and initial tooltips");
                var refresh=commands.Single(m=>m.Text=="刷新额度");
                refresh.PerformClick(); Pump(350);
                Check(reads==2 && BothHints(tray,"72%","15%"),"Refresh updates both tooltips");
                refresh.PerformClick(); Pump(350);
                Check(reads==3 && IconState(tray,shortId,weekId,false,true) &&
                    tray.WeekIcon.Text.StartsWith("每周",StringComparison.Ordinal) && tray.WeekIcon.Text.Contains("88%"),
                    "Weekly only removes the five-hour icon");
                refresh.PerformClick(); Pump(350);
                shortId=Identifier(tray.ShortIcon);
                Check(reads==4 && IconState(tray,shortId,weekId,true,false) &&
                    tray.ShortIcon.Text.StartsWith("5h",StringComparison.Ordinal) && tray.ShortIcon.Text.Contains("37%"),
                    "Five-hour only removes the weekly icon");
                refresh.PerformClick(); Pump(350);
                weekId=Identifier(tray.WeekIcon);
                Check(reads==5 && IconState(tray,shortId,weekId,true,true) && BothHints(tray,"72%","46%"),
                    "Both quotas return after single-quota readings");
                ClickIcon(tray.ShortIcon);
                Check(tray.DetailsVisible,"Five-hour icon opens details");
                ClickIcon(tray.ShortIcon);
                Check(!tray.DetailsVisible,"Second click closes details");
                ClickIcon(tray.WeekIcon);
                Check(tray.DetailsVisible,"Weekly icon opens details");
                var rect=new Rectangle(70,90,330,40);
                bar.Follow(rect,96,"test");
                Pump(120);
                Check(bar.Visible && !bar.TrayVisible && !tray.DetailsVisible &&
                    IconState(tray,shortId,weekId,false,false),"Bar replaces both icons and closes details");
                bar.Follow(Rectangle.Empty,96,"hidden");
                Pump(120);
                Check(!bar.Visible && !bar.TrayVisible,"No flicker on brief loss");
                Pump(1050);
                shortId=Identifier(tray.ShortIcon);
                weekId=Identifier(tray.WeekIcon);
                Check(!bar.Visible && bar.TrayVisible && IconState(tray,shortId,weekId,true,true),"Tray after hiding");
                bar.Follow(rect,96,"test");
                Check(bar.Visible && !bar.TrayVisible,"Restore attached bar");
                modes[1].PerformClick();
                bar.Follow(rect,96,"stale");
                Check(!bar.Visible && bar.TrayVisible && Field(bar,"tracker")==null,"Fixed tray stops tracking");
                modes[2].PerformClick();
                Pump(1050);
                Check(!bar.Visible && !bar.TrayVisible && IconState(tray,shortId,weekId,false,false),
                    "Pet-only mode stays hidden");
                modes[0].PerformClick();
                Pump(150);
                shortId=Identifier(tray.ShortIcon);
                weekId=Identifier(tray.WeekIcon);
                Check(bar.TrayVisible && reads==5 && modes.Count(m=>m.Checked)==1 &&
                    IconState(tray,shortId,weekId,true,true) && BothHints(tray,"72%","46%"),"Reuse snapshot across modes");
                ClickIcon(tray.WeekIcon);
                Check(tray.DetailsVisible,"Open details before host exit");
                host.Set();
                Pump(750);
                Check(!bar.TrayVisible && !tray.DetailsVisible && !Registered(shortId) && !Registered(weekId),
                    "Both icons and details removed on desktop exit");
            }
            return 0;
        } catch(Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        } finally {File.Delete(pref);}
    }
}
