using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class BadgeCheck
{
    [DllImport("user32.dll")]
    static extern int GetGuiResources(IntPtr process, int flags);
    [DllImport("user32.dll")]
    static extern bool DrawIconEx(IntPtr dc, int left, int top, IntPtr icon, int width, int height,
        int animationStep, IntPtr background, int flags);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateSolidBrush(int rgb);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr handle);

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    sealed class Sample
    {
        internal readonly int? Short, Week;
        internal readonly bool Stale;
        internal Sample(int? shortValue, int? weekValue, bool stale = false)
        {
            Short = shortValue;
            Week = weekValue;
            Stale = stale;
        }
    }

    static readonly int[] Sizes = { 16, 20, 24, 32, 48 };
    static readonly Sample[] Samples = {
        new Sample(null, 98), new Sample(100, 100), new Sample(72, 46),
        new Sample(21, 20), new Sample(11, 10), new Sample(8, 17),
        new Sample(1, 0), new Sample(88, null), new Sample(null, null),
        new Sample(null, null, true), new Sample(100, 8, true)
    };

    static void Verify(Bitmap image, int size, int? value, bool stale, bool dark, bool weekly)
    {
        Check(image.Size == new Size(size, size), "Wrong bitmap size");
        Check(image.GetPixel(0, 0).A == 0 && image.GetPixel(size / 2, 0).A == 0 &&
              image.GetPixel(size / 2, size - 1).A == 0, "Expected transparent background");
        int yLine = size * 14 / 16;
        Color line = image.GetPixel(size / 2, yLine);
        int expected = weekly ? (dark ? 0x7bd7c6 : 0x157d76) : (dark ? 0x9eb2ff : 0x3f65d2);
        Check(line.A == 255 && (line.ToArgb() & 0xffffff) == expected, "Incorrect underline");
        if (stale && value.HasValue)
        {
            var dot = image.GetPixel(size * 13 / 16, yLine);
            Check(dot.R > dot.G && dot.G > dot.B, "Missing stale marker");
        }
        int coverage = 0;
        Color ink = Color.Transparent;
        for (int y = 0; y < size * 12 / 16; y++)
        for (int x = 0; x < size; x++)
        {
            var c = image.GetPixel(x, y);
            coverage += c.A;
            if (c.A > ink.A) ink = c;
        }
        Check(coverage >= 255 * (value.HasValue ? 8 : 3), "Missing foreground: " + value);
        if (stale || !value.HasValue)
            Check(ink.B > ink.R + 10 && ink.B < ink.R + 40, "Expected gray placeholder or stale reading");
        else if (value <= 10)
            Check(ink.R > ink.G && ink.G - ink.B < 30, "Expected red");
        else if (value <= 20)
            Check(ink.R > ink.G && ink.G - ink.B > 50, "Expected orange");
        else Check(dark ? ink.G >= 245 : ink.G < 35, "Low contrast numerals");
    }

    static void Render(Graphics g, int x, int y, int size, int? value, bool stale, bool dark, bool weekly)
    {
        using (var image = TrayBadge.Draw(size, value, stale, dark, weekly))
            Verify(image, size, value, stale, dark, weekly);
        using (var icon = TrayBadge.Create(size, value, stale, dark, weekly))
        {
            Check(icon.Size == new Size(size, size), "Wrong icon size");
            // Render the native HICON directly. The GDI+ icon-to-bitmap conversion
            // can premultiply edge pixels twice, making white numerals look thin.
            IntPtr dc = g.GetHdc();
            IntPtr background = CreateSolidBrush(dark ? 0x242424 : 0xeeeeee);
            try
            {
                const int DI_NORMAL = 3;
                Check(DrawIconEx(dc, x - size / 2, y - size / 2, icon.Handle, size, size,
                    0, background, DI_NORMAL), "Could not draw HICON");
            }
            finally { DeleteObject(background); g.ReleaseHdc(dc); }
        }
    }

    static void Main()
    {
        const int columnWidth = 116, rowHeight = 66;
        int half = rowHeight * Sizes.Length;
        using (var sheet = new Bitmap(columnWidth * Samples.Length, 2 * half, PixelFormat.Format32bppRgb))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(238, 238, 238));
            using (var tray = new SolidBrush(Color.FromArgb(36, 36, 36)))
                g.FillRectangle(tray, 0, half, sheet.Width, half);
            for (int mode = 0; mode < 2; mode++)
            for (int row = 0; row < Sizes.Length; row++)
            for (int col = 0; col < Samples.Length; col++)
            {
                var sample = Samples[col];
                int size = Sizes[row], x = col * columnWidth + columnWidth / 2;
                int y = mode * half + row * rowHeight + rowHeight / 2;
                int offset = sample.Short.HasValue && sample.Week.HasValue ? size / 2 + 5 : 0;
                if (sample.Short.HasValue)
                    Render(g, x - offset, y, size, sample.Short, sample.Stale, mode == 1, false);
                if (sample.Week.HasValue || !sample.Short.HasValue)
                    Render(g, x + offset, y, size, sample.Week, sample.Stale, mode == 1, true);
            }
            sheet.Save(@"tests\tray-preview.png", ImageFormat.Png);
        }
        // HICONs count as USER objects. No taskbar or shell registration is needed.
        using (var process = System.Diagnostics.Process.GetCurrentProcess())
        {
            int initial = GetGuiResources(process.Handle, 1);
            for (int i = 0; i <= 100; i++)
                using (var icon = TrayBadge.Create(16, i, false, false, i % 2 == 0))
                    Check(icon.Handle != IntPtr.Zero, "Invalid HICON");
            Check(GetGuiResources(process.Handle, 1) <= initial + 1, "Leaked HICON handles");
        }
        Console.WriteLine("Tray badge checks passed.");
    }
}
