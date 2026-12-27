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
        SaveSheet(@"tests\render.png", new[] { 96, 120, 144, 192 }, new[] {
            weekly, dual, new Sample(100, 100), warning, new Sample(null, 0),
            new Sample(72, 46, true), new Sample(null, null), new Sample(null, null, true),
            new Sample(100, null)
        });
        SaveSheet(@"tests\frost-preview.png", new[] { 192 }, new[] { weekly, dual, warning });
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

    private static void SaveSheet(string path, int[] dpis, Sample[] samples)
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
                var bar = MeterForm.DrawBar(sample.Data, dpis[col], theme == 1, sample.Stale);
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
