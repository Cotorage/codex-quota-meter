using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;

internal static class TrayBadge
{
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    // FromHandle borrows the HICON. Clone before releasing it so the caller
    // can dispose its own icon independently of both temporary objects.
    internal static Icon Create(int size, int? percent, bool stale, bool dark)
    {
        using (var image = Draw(size, percent, stale, dark))
        {
            IntPtr handle = image.GetHicon();
            try
            {
                using (var borrowed = Icon.FromHandle(handle))
                    return (Icon)borrowed.Clone();
            }
            finally { DestroyIcon(handle); }
        }
    }

    static Color Surface(int? percent, bool stale, bool dark)
    {
        if (stale || !percent.HasValue)
            return dark ? Color.FromArgb(190, 198, 210) : Color.FromArgb(84, 96, 113);
        if (percent <= 10)
            return dark ? Color.FromArgb(255, 149, 137) : Color.FromArgb(182, 57, 42);
        if (percent <= 20)
            return dark ? Color.FromArgb(255, 203, 114) : Color.FromArgb(169, 96, 0);
        return dark ? Color.FromArgb(158, 175, 255) : Color.FromArgb(64, 94, 214);
    }

    internal static Bitmap Draw(int size, int? percent, bool stale, bool dark)
    {
        var image = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        try
        {
            using (var g = Graphics.FromImage(image))
            using (var background = new SolidBrush(Surface(percent, stale, dark)))
            using (var ink = new SolidBrush(dark ? Color.FromArgb(19, 27, 42) : Color.White))
            using (var body = new GraphicsPath())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.ScaleTransform(size / 16f, size / 16f);
                body.AddArc(0, 0, 8, 8, 180, 90);
                body.AddArc(8, 0, 8, 8, 270, 90);
                body.AddArc(8, 8, 8, 8, 0, 90);
                body.AddArc(0, 8, 8, 8, 90, 90);
                body.CloseFigure();
                g.FillPath(background, body);
                if (percent.HasValue)
                {
                    int value = Math.Max(0, Math.Min(100, percent.Value));
                    Numerals(g, ink, value.ToString(CultureInfo.InvariantCulture), stale);
                    if (stale)
                    {
                        using (var dot = new SolidBrush(Color.FromArgb(226, 152, 43)))
                            g.FillEllipse(dot, 6.5f, 0.5f, 3, 3);
                    }
                }
                else if (stale)
                    g.FillRectangle(ink, 4, 7, 8, 2);
                else
                    for (int x = 3; x <= 11; x += 4) g.FillEllipse(ink, x, 7, 2, 2);
            }
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    // Fit the actual glyph outlines, excluding font padding and baseline
    // space. At 100 the three digits must share only 14 logical pixels.
    static void Numerals(Graphics g, Brush ink, string text, bool stale)
    {
        using (var path = new GraphicsPath())
        using (var family = new FontFamily("Segoe UI"))
        using (var format = StringFormat.GenericTypographic)
        {
            path.AddString(text, family, (int)FontStyle.Bold, 100, PointF.Empty, format);
            var bounds = path.GetBounds();
            float height = text.Length == 3 ? 9 : 10;
            float width = Math.Min(14, bounds.Width * height / bounds.Height);
            float left = (16 - width) / 2;
            float top = (16 - height) / 2 + (stale ? 1 : 0);
            float sx = width / bounds.Width, sy = height / bounds.Height;
            using (var fit = new Matrix(sx, 0, 0, sy, left - bounds.Left * sx, top - bounds.Top * sy))
                path.Transform(fit);
            g.FillPath(ink, path);
        }
    }
}
