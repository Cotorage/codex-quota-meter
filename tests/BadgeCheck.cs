using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class BadgeCheck
{
    [DllImport("user32.dll")]
    static extern int GetGuiResources(IntPtr process, int flags);

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static readonly int[] Sizes = { 16, 20, 24, 32, 48 };
    static readonly int?[] Samples = { 100, 98, 88, 72, 21, 20, 17, 11, 10, 8, 1, 0, null, null, 88, 100 };

    static void Verify(Bitmap image, int size, int? value, bool stale, bool dark)
    {
        Check(image.Size == new Size(size, size), "Wrong bitmap size");
        Check(image.GetPixel(0, 0).A == 0, "Opaque corner");
        var surface = image.GetPixel(0, size / 2);
        Check(surface.A == 255, "Translucent background");
        if (stale || !value.HasValue)
            Check(Math.Abs(surface.B - surface.R) < 40, "Expected gray placeholder or stale reading");
        else if (value <= 10)
            Check(surface.R > surface.G && surface.G - surface.B < 30, "Expected red");
        else if (value <= 20)
            Check(surface.R > surface.G && surface.G - surface.B > 50, "Expected orange");
        else Check(surface.B > surface.R, "Expected blue");
        int ink = 0;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var c = image.GetPixel(x, y);
            if (c.A == 255 && (dark ? c.G < 70 : c.G > 210)) ink++;
        }
        Check(ink >= (value.HasValue ? 8 : 3), "Missing foreground: " + value);
    }

    static void Main()
    {
        const int cell = 64;
        int half = cell * Sizes.Length;
        using (var sheet = new Bitmap(cell * Samples.Length, 2 * half))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(238, 238, 238));
            using (var tray = new SolidBrush(Color.FromArgb(36, 36, 36)))
                g.FillRectangle(tray, 0, half, sheet.Width, half);
            for (int mode = 0; mode < 2; mode++)
            for (int row = 0; row < Sizes.Length; row++)
            for (int col = 0; col < Samples.Length; col++)
            {
                int size = Sizes[row], pad = (cell - size) / 2;
                bool dark = mode == 1, stale = col >= Samples.Length - 3;
                int? value = Samples[col];
                using (var image = TrayBadge.Draw(size, value, stale, dark))
                    Verify(image, size, value, stale, dark);
                using (var icon = TrayBadge.Create(size, value, stale, dark))
                {
                    Check(icon.Size == new Size(size, size), "Wrong icon size");
                    g.DrawIconUnstretched(icon, new Rectangle(col * cell + pad,
                        mode * half + row * cell + pad, size, size));
                }
            }
            sheet.Save(@"tests\tray-preview.png", ImageFormat.Png);
        }
        // HICONs count as USER objects. No taskbar or shell registration is needed.
        using (var process = System.Diagnostics.Process.GetCurrentProcess())
        {
            int initial = GetGuiResources(process.Handle, 1);
            for (int i = 0; i <= 100; i++)
                using (var icon = TrayBadge.Create(16, i, false, false))
                    Check(icon.Handle != IntPtr.Zero, "Invalid HICON");
            Check(GetGuiResources(process.Handle, 1) <= initial + 1, "Leaked HICON handles");
        }
        Console.WriteLine("Tray badge checks passed.");
    }
}
