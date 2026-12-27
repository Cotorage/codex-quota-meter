// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Shared alpha-composited surface for the attached bar and the tray flyout.
internal abstract class LayeredForm : Form
{
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr h, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    struct Blend { public byte op,flags,alpha,format; }
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,ref Point pos,ref Size size,IntPtr src,ref Point zero,int key,ref Blend blend,int flags);

    protected LayeredForm()
    {
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false; StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None; TopMost=true;
        Location=new Point(-3000,-3000); Size=new Size(120,34);
    }
    protected override CreateParams CreateParams
    {
        get { var p=base.CreateParams; p.ExStyle|=0x00080080; return p; } // layered tool window
    }
    protected void Present(Bitmap bmp,Point pos)
    {
        Size sz=bmp.Size;
        var zero=new Point();
        var blend=new Blend{alpha=255,format=1};
        var dc=GetDC(IntPtr.Zero);var src=CreateCompatibleDC(dc);
        var hb=bmp.GetHbitmap(Color.FromArgb(0));var old=SelectObject(src,hb);
        try {
            if(!UpdateLayeredWindow(Handle,dc,ref pos,ref sz,src,ref zero,0,ref blend,2))
                Program.Log("layer error "+Marshal.GetLastWin32Error());
        } finally { SelectObject(src,old); DeleteObject(hb); DeleteDC(src); ReleaseDC(IntPtr.Zero,dc); }
    }
    protected static GraphicsPath RoundBox(float x,float y,float w,float h,float r)
    {
        float d=Math.Min(2*r,Math.Min(w,h));
        var p=new GraphicsPath();
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
        p.CloseFigure();
        return p;
    }
    protected static void Pill(Graphics g,Color c,float x,float y,float w,float h,float r)
    {
        if(w<=0)return;
        using(var path=RoundBox(x,y,w,h,r))
        using(var brush=new SolidBrush(c))g.FillPath(brush,path);
    }
    protected static void Label(Graphics g,string text,Color c,string family,float size,float x,float center,bool right,FontStyle style=FontStyle.Regular,bool centered=false)
    {
        using(var font=new Font(family,size,style,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(c))
        using(var format=new StringFormat(StringFormat.GenericTypographic)){
            format.FormatFlags|=StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            format.Alignment=centered?StringAlignment.Center:right?StringAlignment.Far:StringAlignment.Near;
            format.LineAlignment=StringAlignment.Center;
            g.DrawString(text,font,ink,new PointF((float)Math.Round(x),(float)Math.Round(center)),format);
        }
    }
}
