using System;
using System.Drawing;
using System.Drawing.Imaging;

static class RenderTest
{
    private sealed class Sample
    {
        internal readonly QuotaSnapshot Data;
        internal readonly bool Stale;

        internal Sample(int? shortPct, int? weekPct, bool stale = false)
        {
            if (shortPct.HasValue || weekPct.HasValue)
                Data = new QuotaSnapshot { ShortRemaining = shortPct, WeekRemaining = weekPct };
            Stale = stale;
        }
    }

    public static void Main()
    {
        var weekly = new Sample(null, 88);
        var dual = new Sample(72, 46);
        var warning = new Sample(8, 17);
        foreach(var ui in new[]{MeterText.Chinese,MeterText.English}) {
            var suffix=ui.IsEnglish?"-en.png":".png";
            SaveSheet(@"tests\render"+suffix, new[] { 96, 120, 144, 192 }, new[] {
                weekly, dual, new Sample(100, 100), warning, new Sample(null, 0),
                new Sample(72, 46, true), new Sample(null, null), new Sample(null, null, true),
                new Sample(100, null),new Sample(null, 100)
            },ui);
            SaveSheet(@"tests\frost-preview"+suffix, new[] { 192 }, new[] { weekly, dual, warning },ui);
            CheckPanel(ui,suffix);
        }
    }

    private static void CheckPanel(MeterText ui,string suffix)
    {
        var demo = new QuotaSnapshot {
            ShortRemaining=72, WeekRemaining=46, Updated=DateTime.Today.AddHours(18).AddMinutes(34),
            ShortReset=DateTime.Today.AddHours(21).AddMinutes(40), WeekReset=new DateTime(2030,1,3,16,2,0)
        };
        using(var sheet=new Bitmap(600,206))
        using(var g=Graphics.FromImage(sheet)){
            for(int i=0;i<2;i++) {
                bool dark=i==1;
                using(var bg=new SolidBrush(dark?Color.FromArgb(48,51,54):Color.FromArgb(233,235,237)))
                using(var strip=new SolidBrush(dark?Color.FromArgb(37,37,38):Color.FromArgb(246,246,246)))
                using(var details=TrayDetails.Draw(demo,96,false,dark,ui))
                using(var a=TrayBadge.Draw(16,72,false,dark,false))
                using(var b=TrayBadge.Draw(16,46,false,dark,true)) {
                    g.FillRectangle(bg,i*300,0,300,206);
                    g.FillRectangle(strip,i*300,164,300,42);
                    g.DrawImageUnscaled(details,i*300+10,6);
                    g.DrawImageUnscaled(a,i*300+129,177);
                    g.DrawImageUnscaled(b,i*300+155,177);
                }
            }
            sheet.Save(@"tests\tray-pair"+suffix, ImageFormat.Png);
        }
        var work=new Rectangle(-1920,0,1920,1040);
        foreach(int dpi in new[]{96,120,144,192})
        foreach(var sample in new[]{new Sample(100,100),new Sample(0,null),new Sample(null,46,true),
                                    new Sample(null,null,true),new Sample(null,null)})
        using(var panel=TrayDetails.Draw(sample.Data,dpi,sample.Stale,false,ui)) {
            if(panel.GetPixel(0,0).A!=0 || panel.GetPixel(panel.Width/2,panel.Height/2).A!=255)
                throw new InvalidOperationException("Panel opacity mismatch");
            foreach(var point in new[]{new Point(-1910,5),new Point(-2,1070),new Point(-500,500)}) {
                var pos=TrayDetails.Place(point,work,panel.Size,dpi);
                if(!work.Contains(new Rectangle(pos,panel.Size))) throw new InvalidOperationException("Panel off monitor");
            }
        }
    }

    private static void CheckNeutralSurface(Bitmap bar, int dpi, bool dark)
    {
        // Sample the weekly bar above the rail, eight logical pixels inside the body.
        Color c = bar.GetPixel(bar.Width / 2, (int)Math.Round(9 * dpi / 96.0));
        int spread = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
        if (c.A != 255 || spread > 1)
            throw new InvalidOperationException(string.Format(
                "Expected an opaque neutral surface at {0} DPI ({1}), got #{2:X8}.",
                dpi, dark ? "dark" : "light", c.ToArgb()));
    }

    private static void SaveSheet(string path, int[] dpis, Sample[] samples,MeterText ui)
    {
        // Each half shows the same DPI sequence, first on light, then on dark.
        const int margin = 20, columnGap = 18, rowGap = 14;
        var images = new Bitmap[2, dpis.Length, samples.Length];
        var widths = new int[dpis.Length];
        var heights = new int[samples.Length];
        try
        {
            for (int theme = 0; theme < 2; theme++)
            for (int col = 0; col < dpis.Length; col++)
            for (int row = 0; row < samples.Length; row++)
            {
                var sample = samples[row];
                var bar = MeterForm.DrawBar(sample.Data, dpis[col], theme == 1, sample.Stale,ui);
                images[theme, col, row] = bar;
                if (sample.Data != null && !sample.Data.ShortRemaining.HasValue && sample.Data.WeekRemaining == 88)
                    CheckNeutralSurface(bar, dpis[col], theme == 1);
                widths[col] = Math.Max(widths[col], bar.Width);
                heights[row] = Math.Max(heights[row], bar.Height);
            }

            int half = 2 * margin + (widths.Length - 1) * columnGap;
            int height = 2 * margin + (heights.Length - 1) * rowGap;
            foreach (int w in widths) half += w;
            foreach (int h in heights) height += h;
            using (var sheet = new Bitmap(2 * half, height, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(sheet))
                using (var dark = new SolidBrush(Color.FromArgb(56, 56, 56)))
                {
                    g.Clear(Color.FromArgb(232, 232, 232));
                    g.FillRectangle(dark, half, 0, half, height);
                    for (int theme = 0; theme < 2; theme++)
                    {
                        int x = theme * half + margin;
                        for (int col = 0; col < widths.Length; col++)
                        {
                            int y = margin;
                            for (int row = 0; row < heights.Length; row++)
                            {
                                var bar = images[theme, col, row];
                                g.DrawImageUnscaled(bar, x + (widths[col] - bar.Width) / 2,
                                    y + (heights[row] - bar.Height) / 2);
                                y += heights[row] + rowGap;
                            }
                            x += widths[col] + columnGap;
                        }
                    }
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }
        finally
        {
            foreach (Bitmap bar in images)
                if (bar != null) bar.Dispose();
        }
    }
}
