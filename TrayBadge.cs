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
    internal static Icon Create(int size, int? percent, bool stale, bool dark, bool weekly)
    {
        using (var image = Draw(size, percent, stale, dark, weekly))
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

    internal static Color Accent(bool weekly, bool dark)
    {
        if (weekly) return dark ? Color.FromArgb(123, 215, 198) : Color.FromArgb(21, 125, 118);
        return dark ? Color.FromArgb(158, 178, 255) : Color.FromArgb(63, 101, 210);
    }

    internal static Color Foreground(int? percent, bool stale, bool dark)
    {
        if (stale || !percent.HasValue)
            return dark ? Color.FromArgb(170, 178, 190) : Color.FromArgb(98, 110, 125);
        if (percent <= 10)
            return dark ? Color.FromArgb(255, 149, 137) : Color.FromArgb(182, 57, 42);
        if (percent <= 20)
            return dark ? Color.FromArgb(255, 203, 114) : Color.FromArgb(169, 96, 0);
        return dark ? Color.FromArgb(250, 250, 250) : Color.FromArgb(25, 26, 28);
    }

    internal static Bitmap Draw(int size, int? percent, bool stale, bool dark, bool weekly)
    {
        var image = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        try
        {
            using (var g = Graphics.FromImage(image))
            using (var ink = new SolidBrush(Foreground(percent, stale, dark)))
            using (var line = new Pen(Accent(weekly, dark), 2))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.ScaleTransform(size / 16f, size / 16f);

                // Color identifies the window even when the number is a warning.
                // Reserve the last few pixels of a stale reading for the amber dot.
                bool marked = stale && percent.HasValue;
                line.StartCap = line.EndCap = LineCap.Round;
                g.DrawLine(line, 2, 14, marked ? 10 : 14, 14);
                if (marked)
                {
                    using (var dot = new SolidBrush(dark ? Color.FromArgb(255, 203, 114)
                                                         : Color.FromArgb(184, 104, 0)))
                        g.FillEllipse(dot, 12, 12.5f, 3, 3);
                }
                if (percent.HasValue)
                {
                    int value = Math.Max(0, Math.Min(100, percent.Value));
                    Numerals(g, ink, value.ToString(CultureInfo.InvariantCulture));
                }
                else if (stale)
                    g.FillRectangle(ink, 4, 5, 8, 2);
                else
                    for (int x = 3; x <= 11; x += 4) g.FillEllipse(ink, x, 5, 2, 2);
            }
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    // Fit the actual glyph outlines, excluding font padding and baseline
    // space. Give 100 an extra pixel of width so both zeroes stay open.
    static void Numerals(Graphics g, Brush ink, string text)
    {
        using (var path = new GraphicsPath())
        using (var family = new FontFamily("Segoe UI Semibold"))
        using (var format = StringFormat.GenericTypographic)
        {
            path.AddString(text, family, (int)FontStyle.Regular, 100, PointF.Empty, format);
            var bounds = path.GetBounds();
            float height = text.Length == 3 ? 9 : 10;
            float width = Math.Min(text.Length == 3 ? 15 : 14, bounds.Width * height / bounds.Height);
            float left = (16 - width) / 2;
            float top = 11 - height;
            float sx = width / bounds.Width, sy = height / bounds.Height;
            using (var fit = new Matrix(sx, 0, 0, sy, left - bounds.Left * sx, top - bounds.Top * sy))
                path.Transform(fit);
            g.FillPath(ink, path);
        }
    }
}
