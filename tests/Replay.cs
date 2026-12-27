using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

// Tests have a private input source. They never interact with the desktop pet,
// change the real mouse position, press a key or invoke a desktop control.
internal sealed class PointerReplay:IPetPointer
{
    readonly DateTimeOffset epoch;
    internal PointerReplay(DateTimeOffset start) {epoch=start;}
    public bool OnSurface(IntPtr surface,Point p){return true;}
    public bool Read(out Point p,out bool down)
    {
        double t=(DateTimeOffset.UtcNow-epoch).TotalSeconds;
        double phase=Math.Max(0,Math.Min(12,t-8))*Math.PI/3;
        p=new Point(425-(int)Math.Round(140*Math.Cos(phase)),350-(int)Math.Round(180*Math.Cos(2*phase)));
        // End slightly ahead of the toolbar. The last few samples intentionally
        // contain a small offset, testing reconciliation just before hiding.
        if(t>=18.7)p.Offset(12,-8);
        down=t>7.96 && t<19.70;
        return true;
    }

    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Unit()
    {
        var m=new DragMotion();
        var start=new Rectangle(120,220,330,40);
        var pt=new Point(285,170);
        Check(DragMotion.Near(start,pt,96) && DragMotion.OnPet(start,pt,96),"hit");
        Check(!DragMotion.Near(start,new Point(0,0),96),"distant");
        m.Arm(start,pt,96,0,true);
        Check(!m.Move(new Point(287,171)),"noise");
        m.Observe(new Rectangle(155,220,330,40));
        Check(m.Move(new Point(320,109)) && m.Projected.Top==159 && m.Projected.Left==155,"stale Y");
        m.Release(140);
        Rectangle actual;
        Check(!m.Correct(start,156,out actual) && actual.Y==159,"stale release");
        Check(!m.Correct(start,365,out actual) && actual.Y>159 && actual.Y<220,"easing");
        Check(m.Correct(start,425,out actual) && actual==start,"settled");
        m.Arm(start,pt,144,600,false);
        Check(!m.Move(new Point(410,220)),"background drag");
        m.Observe(new Rectangle(124,220,330,40));
        Check(m.Move(new Point(410,220)),"confirmed fallback");
        m.Reset();
        Check(!m.Dragging && !m.Armed && !m.Settling,"hidden");
        m.Arm(start,pt,96,800,true);
        m.Release(920);
        Check(!m.Settling,"click");
    }
    [STAThread] static int Main(string[] args)
    {
        Unit();
        if(args.Length==0){Console.WriteLine("11 motion checks passed");return 0;}
        if(args.Length!=2)return 2;
        DateTimeOffset start;
        using(var reader=new StreamReader(new FileStream(args[0],FileMode.Open,FileAccess.Read,FileShare.ReadWrite))) {
            reader.ReadLine();
            start=DateTimeOffset.Parse(reader.ReadLine().Split(',')[0]);
        }
        if(!Program.StartLog(args[1]))return 3;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset))
        using(var bar=new MeterForm(true,stop,new PointerReplay(start)))
        using(var timeout=new System.Windows.Forms.Timer{Interval=31000}) {
            timeout.Tick+=(s,e)=>stop.Set();
            timeout.Start();bar.StartTracking();Application.Run();
        }
        Program.Log("stop");return 0;
    }
}
