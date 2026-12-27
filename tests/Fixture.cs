// Standalone moving UIA target for the quota follower. No input is synthesized.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed class PetFixture : Form
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private readonly Panel bar = new Panel();
    private readonly Label state = new Label();
    private readonly Stopwatch clock = new Stopwatch();
    private readonly Timer timer = new Timer { Interval = 33 };
    private readonly StreamWriter csv;
    private readonly bool stepped;
    private double nextY;
    private static readonly Point Start = new Point(20, 120);
    private int phase;

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }

    private PetFixture(StreamWriter output,bool stepped)
    {
        csv = output;
        this.stepped=stepped;
        Text = "PetFixture";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(100, 100, 650, 640);
        ShowInTaskbar = false;
        TopMost = true;
        TransparencyKey = BackColor = Color.Magenta;

        bar.Name = "PetToolbar";
        bar.AccessibleName = "PetToolbar";
        bar.AccessibleRole = AccessibleRole.Grouping;
        bar.Bounds = new Rectangle(Start, new Size(330, 40));
        bar.BackColor = Color.FromArgb(227, 236, 248);
        Controls.Add(bar);
        state.Bounds = new Rectangle(7, 8, 105, 24);
        state.TextAlign = ContentAlignment.MiddleLeft;
        state.Text = "Fixture - idle";
        bar.Controls.Add(state);
        AddButton("A", 115, 10, 20);
        // The two right-hand icons sit over the input in the observed toolbar.
        AddButton("B", 156, 11, 18);
        AddButton("C", 196, 11, 18);
        bar.Controls.Add(new TextBox {
            AccessibleName = "Fixture input", AutoSize = false, ReadOnly = true,
            TabStop = false, Bounds = new Rectangle(143, 10, 72, 20)
        });
        timer.Tick += Tick;
    }

    private void AddButton(string text, int x, int y, int size)
    {
        bar.Controls.Add(new Button {
            Text = text, TabStop = false, Bounds = new Rectangle(x, y, size, size)
        });
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        clock.Start();
        Record("show");
        Record("idle");
        timer.Start();
    }

    private void Record(string what)
    {
        Point p = bar.PointToScreen(new Point(bar.Width / 2, bar.Height));
        csv.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{0:O},{1},{2},{3}", DateTime.UtcNow, what, p.X, p.Y));
    }

    private void Tick(object sender, EventArgs e)
    {
        double t = clock.Elapsed.TotalSeconds;
        if (t < 8) return;
        if (t < 20)
        {
            if (phase == 0) { phase = 1; state.Text = "Fixture - moving"; }
            double angle = (t - 8) * Math.PI / 3;
            int y=bar.Top;
            if(!stepped || t>=nextY) {
                y=300-(int)Math.Round(180*Math.Cos(2*angle));
                nextY=t+.15;
            }
            bar.Location = new Point(160 - (int)Math.Round(140 * Math.Cos(angle)),y);
            Record("move");
        }
        else if (t < 24)
        {
            if (phase >= 2) return;
            phase = 2;
            Hide();
            Record("hide");
        }
        else if (t < 29)
        {
            if (phase >= 3) return;
            phase = 3;
            bar.Location = Start;
            state.Text = "Fixture - restored";
            Show();
            Record("restore");
        }
        else
        {
            timer.Stop();
            Record("exit");
            Close();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length < 1 || args.Length>2) return 2;
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var writer = new StreamWriter(args[0], false, new UTF8Encoding(false)))
        {
            writer.AutoFlush = true;
            writer.WriteLine("utc,event,centerX,bottomY");
            using (var form = new PetFixture(writer,args.Length==2 && args[1]=="--stepped")) Application.Run(form);
        }
        return 0;
    }
}
