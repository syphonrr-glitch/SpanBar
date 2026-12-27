using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep the standard menu's keyboard, screen reader, scrolling and dismissal
// behaviour. Paint each row with its own window icon, even for a pinned app.
internal sealed class MoreMenu : ContextMenuStrip {
    readonly float scale;
    readonly Color ink, muted, hover, edge, accent;
    readonly Font label, title;
    int U(int n) { return (int)Math.Round(scale*n); }
    public MoreMenu(bool light, int barHeight, int count) {
        scale = Math.Max(.85f,barHeight/48f);
        ShowImageMargin = ShowCheckMargin = false;
        MinimumSize = new Size(U(300),0);
        MaximumSize = new Size(U(300),U(532));
        ShowItemToolTips = true;
        AccessibleName = "More windows";
        Padding = new Padding(U(5),U(5),U(5),U(6));
        BackColor = light ? Color.FromArgb(249,249,249) : Color.FromArgb(43,43,43);
        ink = light ? Color.FromArgb(27,27,27) : Color.FromArgb(251,251,251);
        muted = light ? Color.FromArgb(94,94,94) : Color.FromArgb(197,197,197);
        hover = light ? Color.FromArgb(234,234,234) : Color.FromArgb(62,62,62);
        edge = light ? Color.FromArgb(207,207,207) : Color.FromArgb(78,78,78);
        accent = light ? Color.FromArgb(0,103,192) : Color.FromArgb(96,205,255);
        label = new Font("Segoe UI",14*scale,FontStyle.Regular,GraphicsUnit.Pixel);
        title = new Font("Segoe UI Semibold",12*scale,FontStyle.Regular,GraphicsUnit.Pixel);
        Renderer = new Surface(this);
        Items.Add(new Row(this,"More windows",null,count));
    }
    public void AddWindow(string name, Bitmap icon, EventHandler choose) {
        var row = new Row(this,name,icon,0);
        row.Click += choose;
        Items.Add(row);
    }
    public void OpenAt(Rectangle button, Rectangle screen) {
        MaximumSize = new Size(U(300),Math.Min(U(532),Math.Max(U(120),button.Top-screen.Top-U(16))));
        int x = Math.Max(screen.Left+U(8),Math.Min(button.Left-U(150)+button.Width/2,screen.Right-U(308)));
        Show(new Point(x,button.Top-U(8)),ToolStripDropDownDirection.AboveRight);
    }
    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if (disposing) { label.Dispose(); title.Dispose(); }
    }
    static GraphicsPath Round(Rectangle rect,int r) {
        var path=new GraphicsPath();
        int d=Math.Min(Math.Min(rect.Width,rect.Height),r*2);
        path.AddArc(rect.Left,rect.Top,d,d,180,90);
        path.AddArc(rect.Right-d,rect.Top,d,d,270,90);
        path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
        path.AddArc(rect.Left,rect.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e);
        if (Width>10 && Height>10 && scale>0)
            using (var outline=Round(ClientRectangle,U(9))) Region=new Region(outline);
    }
    sealed class Surface : ToolStripProfessionalRenderer {
        readonly MoreMenu menu;
        public Surface(MoreMenu m) { menu=m; }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
            e.Graphics.Clear(menu.BackColor);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
            var g=e.Graphics;
            if (menu.Width<10 || menu.Height<10) return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using (var p=new Pen(menu.edge))
            using (var path=Round(new Rectangle(0,0,menu.Width-1,menu.Height-1),menu.U(9))) g.DrawPath(p,path);
        }
    }
    sealed class Row : ToolStripMenuItem {
        readonly MoreMenu menu;
        readonly Bitmap logo;
        readonly string caption;
        readonly int count;
        public Row(MoreMenu m,string text,Bitmap icon,int total) {
            menu=m; caption=text; logo=icon; count=total;
            Text=text.Replace("&","&&"); AccessibleName=text;
            Enabled=count==0;
            AutoSize=false;
            Size=new Size(m.U(292),m.U(Enabled?40:32));
            Margin=new Padding(m.U(4),0,m.U(4),0);
            if (Enabled && TextRenderer.MeasureText(text,m.label).Width>m.U(235)) ToolTipText=text;
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            var m=menu;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
            int pad=m.U(11);
            if (count>0) {
                var rect=new Rectangle(pad,0,Width-2*pad,Height);
                TextRenderer.DrawText(g,caption,m.title,rect,m.muted,flags);
                TextRenderer.DrawText(g,count.ToString(),m.title,rect,m.muted,flags|TextFormatFlags.Right);
                return;
            }
            if (Selected || Pressed) {
                using (var brush=new SolidBrush(m.hover))
                using (var path=Round(new Rectangle(0,1,Width-1,Height-2),m.U(5))) g.FillPath(brush,path);
                using (var bar=new SolidBrush(m.accent))
                using (var path=Round(new Rectangle(0,(Height-m.U(16))/2,m.U(3),m.U(16)),m.U(2))) g.FillPath(bar,path);
            }
            int icon=m.U(22);
            if (logo!=null) {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo,new Rectangle(pad,(Height-icon)/2,icon,icon));
            }
            int x=pad+icon+m.U(12);
            TextRenderer.DrawText(g,caption,m.label,new Rectangle(x,0,Width-x-pad,Height),m.ink,flags);
        }
    }
}
