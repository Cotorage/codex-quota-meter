// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class TrayDetails : LayeredForm
{
    const int Pad=12, WidthDip=256, HeightDip=134;
    Point anchor, dismissedAt;
    int dpi, dismissedTick;
    bool lostFocus;

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    static int MonitorDpi(Point p)
    {
        uint x,y;
        return GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0 ? Math.Max(96,(int)x) : 96;
    }

    internal TrayDetails()
    {
        Deactivate+=(s,e)=>{
            if(!Visible || Disposing) return;
            lostFocus=true; dismissedTick=Environment.TickCount; dismissedAt=Cursor.Position;
            Hide();
        };
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){e.Handled=true;Hide();}};
        FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
    }
    internal void Toggle(Point point,QuotaSnapshot data,bool stale,bool dark,MeterText ui)
    {
        if(Visible){Hide();return;}
        // A second click on the tray can deactivate this window before MouseClick.
        bool justClosed=lostFocus && unchecked((uint)(Environment.TickCount-dismissedTick))<350 &&
            Math.Abs(point.X-dismissedAt.X)<5 && Math.Abs(point.Y-dismissedAt.Y)<5;
        lostFocus=false;
        if(justClosed) return;
        anchor=point; dpi=MonitorDpi(point);
        UpdateReading(data,stale,dark,ui);
        Show(); Activate();
    }
    internal void UpdateReading(QuotaSnapshot data,bool stale,bool dark,MeterText ui)
    {
        Text=ui.PanelTitle;
        AccessibleName=ui.Tooltip(data,stale,false);
        using(var image=Draw(data,dpi,stale,dark,ui)) {
            Rectangle work=Screen.FromPoint(anchor).WorkingArea;
            Present(image,Place(anchor,work,image.Size,dpi));
        }
    }
    internal static Point Place(Point p,Rectangle work,Size size,int dpi)
    {
        int gap=(int)Math.Round(6*dpi/96.0);
        int left=p.X-size.Width/2;
        int top=p.Y-size.Height-gap;
        if(top<work.Top) top=p.Y+gap;
        return new Point(Math.Max(work.Left,Math.Min(left,work.Right-size.Width)),
                         Math.Max(work.Top,Math.Min(top,work.Bottom-size.Height)));
    }

    internal static Bitmap Draw(QuotaSnapshot data,int dpi,bool stale,bool dark,MeterText ui)
    {
        float s=dpi/96f;
        int? shortPct=data==null?null:data.ShortRemaining,weekPct=data==null?null:data.WeekRemaining;
        bool dual=shortPct.HasValue && weekPct.HasValue;
        bool empty=!shortPct.HasValue && !weekPct.HasValue;
        int width=dual?WidthDip:204,height=empty?80:HeightDip;
        var bmp=new Bitmap((int)Math.Ceiling((width+Pad*2)*s),(int)Math.Ceiling((height+Pad*2)*s),PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bmp)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(Pad*s,Pad*s);
            g.PixelOffsetMode=PixelOffsetMode.Half;
            for(int i=9;i>=1;i--) {
                float r=i*s;
                Pill(g,Color.FromArgb((10-i)*(dark?2:1),16,20,23),-r,3*s-r,
                     width*s+2*r,height*s+2*r,14*s+r);
            }
            Pill(g,dark?Color.FromArgb(33,33,33):Color.White,0,0,width*s,height*s,14*s);
            var ink=dark?Color.FromArgb(250,250,250):Color.FromArgb(25,26,28);
            var muted=dark?Color.FromArgb(184,186,190):Color.FromArgb(103,107,113);
            Label(g,ui.PanelTitle,ink,ui.Font,13*s,16*s,22*s,false,FontStyle.Bold);
            if(empty) {
                Label(g,ui.PanelStatus(stale),muted,ui.Font,12*s,16*s,53*s,false);
                return bmp;
            }
            Label(g,ui.Updated(data.Updated,stale),muted,ui.Font,11*s,(width-16)*s,22*s,true);
            for(int i=0;i<2;i++) {
                bool weekly=i==1;
                int? value=weekly?weekPct:shortPct;
                if(!value.HasValue) continue;
                int pct=Math.Max(0,Math.Min(100,value.Value));
                float x=(dual && weekly?138:16)*s,railWidth=(dual?102:width-32)*s;
                Label(g,ui.Period(weekly),ink,ui.Font,12*s,x,51*s,false);
                string number=pct.ToString(CultureInfo.InvariantCulture);
                Color numeral=stale?muted:TrayBadge.Foreground(pct,false,dark);
                Label(g,number,numeral,"Segoe UI Semibold",23*s,x,77*s,false);
                Label(g,"%",numeral,"Segoe UI",14*s,x+(number.Length*13+1)*s,80*s,false);
                float top=(float)Math.Round(95*s),thickness=(float)Math.Round(3*s);
                Pill(g,dark?Color.FromArgb(65,65,66):Color.FromArgb(233,235,238),x,top,railWidth,thickness,thickness/2);
                Pill(g,stale?muted:TrayBadge.Accent(weekly,dark),x,top,railWidth*pct/100f,thickness,thickness/2);
                var reset=weekly?data.WeekReset:data.ShortReset;
                Label(g,ui.Reset(reset,true),muted,ui.Font,11*s,x,112*s,false);
            }
        }
        return bmp;
    }
}
