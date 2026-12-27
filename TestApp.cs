using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("SpanBar Test")]
[assembly: AssemblyProduct("SpanBar Test")]
[assembly: AssemblyDescription("Temporary windows for testing taskbar layouts")]
[assembly: AssemblyVersion("1.5.0.0")]

internal static class TestApp {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static readonly Color Ink = Color.FromArgb(20, 25, 36);
    static readonly Color Mint = Color.FromArgb(112, 236, 198);
    static readonly Color Grey = Color.FromArgb(185, 197, 216);
    static readonly Color[] Palette = {
        Mint, Color.FromArgb(159, 186, 255), Color.FromArgb(255, 192, 133),
        Color.FromArgb(195, 162, 255), Color.FromArgb(255, 154, 175)
    };

    static Icon Badge(string number, Color color) {
        using (var bmp = new Bitmap(64,64))
        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Segoe UI",number.Length > 2 ? 26 : 38,FontStyle.Bold,GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(Ink))
        using (var fmt = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center }) {
            g.Clear(color);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(number,font,brush,new RectangleF(-2,-2,68,66),fmt);
            var h = bmp.GetHicon();
            try { using (var original = Icon.FromHandle(h)) return (Icon)original.Clone(); }
            finally { DestroyIcon(h); }
        }
    }

    sealed class Sample : Form {
        readonly int number;
        readonly Color color;
        readonly Icon badge;
        protected override bool ShowWithoutActivation { get { return true; } }
        public Sample(int id) {
            number = id;
            color = Palette[(id - 1) % Palette.Length];
            Text = "SpanBar Test   /   Window " + id.ToString("00");
            Icon = badge = Badge(id.ToString(),color);
            ClientSize = new Size(420,236);
            MinimumSize = new Size(260,180);
            BackColor = Ink;
            WindowState = FormWindowState.Minimized;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = DoubleBuffered = ResizeRedraw = true;
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g = e.Graphics;
            int w=ClientSize.Width, h=ClientSize.Height;
            if (w < 1 || h < 1) return;
            using (var shade = new LinearGradientBrush(ClientRectangle,Ink,Color.FromArgb(color.R/3,color.G/3,color.B/3),30f))
                g.FillRectangle(shade, ClientRectangle);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            using (var font = new Font("Segoe UI",Math.Max(12,Math.Min(w/3,h/2)),FontStyle.Bold,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,number.ToString("00"),font,new Rectangle(0,0,w,h*4/5),color,flags);
            TextRenderer.DrawText(g,"SPANBAR    /    TEST WINDOW",SystemFonts.MessageBoxFont,new Rectangle(0,h*7/10,w,h/6),Color.White,flags);
        }
        protected override void Dispose(bool disposing) {
            base.Dispose(disposing);
            if (disposing && badge != null) badge.Dispose();
        }
    }

    sealed class Controller : Form {
        const int Limit = 100;
        readonly Dictionary<int,Sample> samples = new Dictionary<int,Sample>();
        readonly Label count;
        readonly Button one, ten, batch, clear;
        public Controller() {
            Text="SpanBar Test";
            AutoScaleDimensions = new SizeF(96F,96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(480,316);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ink;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Caption("SPANBAR    /    TASKBAR TEST",24,20,430,22,9,Mint,true);
            count = Caption("",22,46,442,47,22,Color.White,true);
            Caption("Add minimised windows to try overflow, previews and dragging.\r\nPress the Windows key to check where Start opens.",24,100,438,55,10,Grey,false);
            one = ActionButton("+1 window",24,164,122,false,delegate { Add(1); });
            ten = ActionButton("+10 windows",156,164,138,false,delegate { Add(10); });
            batch = ActionButton("+40 windows",304,164,152,true,delegate { Add(40); });
            clear = ActionButton("Close test windows",24,218,432,false,delegate { CloseSamples(); });
            Caption("Quit to close all test windows.",24,278,238,24,9,Grey,false);
            var link = ActionButton(StartLinks.Label(Text),265,269,191,false,delegate(object sender,EventArgs e) {
                StartLinks.Toggle(Text,"Open temporary windows to test SpanBar");
                ((Button)sender).Text=StartLinks.Label(Text);
            });
            link.Height=32;
            link.Font=new Font("Segoe UI",9,FontStyle.Regular);
            link.BackColor=Ink;
            link.ForeColor=Mint;
            link.FlatAppearance.MouseOverBackColor=Color.FromArgb(43,53,72);
            FormClosing += delegate { CloseSamples(); };
            UpdateCount();
        }
        Label Caption(string text,int x,int y,int w,int h,float size,Color color,bool bold) {
            var label = new Label { Text=text, Bounds=new Rectangle(x,y,w,h), ForeColor=color,
                Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular) };
            Controls.Add(label);
            return label;
        }
        Button ActionButton(string text,int x,int y,int w,bool highlight,EventHandler action) {
            var button = new Button { Text=text,Bounds=new Rectangle(x,y,w,42),FlatStyle=FlatStyle.Flat,
                Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,
                BackColor=highlight?Mint:Color.FromArgb(43,53,72),ForeColor=highlight?Ink:Color.White };
            button.FlatAppearance.BorderSize=0;
            button.Click+=action;
            Controls.Add(button);
            return button;
        }
        void UpdateCount() {
            int n=samples.Count;
            count.Text=n+" test window"+(n==1?"":"s");
            one.Enabled=n<Limit;
            ten.Enabled=n<=Limit-10;
            batch.Enabled=n<=Limit-40;
            clear.Enabled=n>0;
        }
        void Add(int amount) {
            for (int i=0; i<amount && samples.Count<Limit; i++) {
                int id=1;
                while (samples.ContainsKey(id)) id++;
                var window = new Sample(id);
                samples.Add(id,window);
                window.FormClosed += delegate { samples.Remove(id); UpdateCount(); };
                window.Show();
            }
            UpdateCount();
        }
        void CloseSamples() {
            foreach (var sample in new List<Sample>(samples.Values)) sample.Close();
        }
    }
    [STAThread] static void Main(string[] args) {
        if (args.Length==1 && args[0]=="--add-to-start") {
            try { StartLinks.Write(StartLinks.For("SpanBar Test"),"","Open temporary windows to test SpanBar",true); }
            catch { Environment.ExitCode=1; }
            return;
        }
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var main = new Controller()) Application.Run(main);
    }
}
