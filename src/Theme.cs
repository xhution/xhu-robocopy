// XHU Robocopy – tema och egna kontroller i xhu-stil (svart, lime, rundade hörn).
// Skrivet i C# 5 så att det går att bygga med kompilatorn som följer med Windows.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Xhu
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(10, 10, 10);
        public static readonly Color Panel = Color.FromArgb(20, 20, 20);
        public static readonly Color Raised = Color.FromArgb(30, 30, 30);
        public static readonly Color Input = Color.FromArgb(14, 14, 14);
        public static readonly Color Line = Color.FromArgb(46, 46, 46);
        public static readonly Color Text = Color.FromArgb(246, 246, 246);
        public static readonly Color Muted = Color.FromArgb(160, 160, 160);
        public static readonly Color Off = Color.FromArgb(120, 120, 120);
        public static readonly Color Lime = Color.FromArgb(191, 255, 0);
        public static readonly Color LimeHot = Color.FromArgb(212, 255, 77);
        public static readonly Color LimeDim = Color.FromArgb(40, 52, 8);
        public static readonly Color Amber = Color.FromArgb(255, 200, 80);
        public static readonly Color Red = Color.FromArgb(255, 110, 110);
        public static float Scale = 1f;

        public static int S(int value) { return (int)Math.Round(value * Scale); }
        public static Font F(float px, bool bold) { return new Font("Segoe UI", px * Scale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        public static Font Black(float px) { return new Font("Segoe UI Black", px * Scale, FontStyle.Regular, GraphicsUnit.Pixel); }
        public static Font Mono(float px) { return new Font("Consolas", px * Scale, FontStyle.Regular, GraphicsUnit.Pixel); }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = Math.Max(1, radius * 2);
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void DarkTitle(Form form)
        {
            int on = 1;
            try { DwmSetWindowAttribute(form.Handle, 20, ref on, 4); }
            catch (Exception) { }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string id);

        // Mörka rullningslister i Windows 10 och 11.
        public static void DarkScroll(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch (Exception) { }
        }

        public static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        }

        public static string Human(double n)
        {
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (n >= 1024 && i < 4) { n /= 1024; i++; }
            return i == 0 ? ((long)n) + " B" : n.ToString(n >= 100 ? "0" : "0.0") + " " + u[i];
        }

        public static string Time(TimeSpan t)
        {
            if (t.TotalSeconds < 60) return Math.Max(0, (int)t.TotalSeconds) + " s";
            if (t.TotalHours < 1) return (int)t.TotalMinutes + " min " + t.Seconds + " s";
            return (int)t.TotalHours + " h " + t.Minutes + " min";
        }
    }

    // Rundat kort. Barnkontroller ritas ovanpå kortets färg.
    class Card : Panel
    {
        public string Title;
        public string Note;
        public Card(string title)
        {
            Title = title;
            BackColor = Theme.Panel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(Theme.S(18), Theme.S(title == null ? 16 : 44), Theme.S(18), Theme.S(16));
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(14)))
            {
                using (SolidBrush b = new SolidBrush(Theme.Panel)) g.FillPath(b, p);
                using (Pen pen = new Pen(Theme.Line)) g.DrawPath(pen, p);
            }
            if (Title != null)
                using (Font f = Theme.Black(11.5f))
                    TextRenderer.DrawText(g, Title.ToUpperInvariant(), f, new Point(Theme.S(18), Theme.S(17)), Theme.Lime, TextFormatFlags.NoPrefix);
            if (Note != null)
                using (Font f = Theme.F(12.5f, false))
                    TextRenderer.DrawText(g, Note, f, new Rectangle(Theme.S(150), Theme.S(14), Width - Theme.S(168), Theme.S(20)), Theme.Muted,
                        TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    class XhuButton : Button
    {
        public bool Primary;
        public bool Danger;
        bool hot, down;

        public XhuButton(string text, bool primary)
        {
            Text = text;
            Primary = primary;
            AccessibleName = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.F(14, true);
            Cursor = Cursors.Hand;
            TextAlign = ContentAlignment.MiddleCenter;
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            Color fill, text = Theme.Text, edge = Color.Empty;
            if (Primary) { fill = hot && !down ? Theme.LimeHot : Theme.Lime; text = Theme.Back; }
            else if (Danger) { fill = hot ? Color.FromArgb(70, 24, 24) : Color.FromArgb(46, 20, 20); edge = Theme.Red; text = Theme.Red; }
            else { fill = hot && !down ? Color.FromArgb(40, 40, 40) : Theme.Raised; edge = hot ? Theme.Lime : Theme.Line; }
            if (!Enabled) { fill = Theme.Raised; text = Theme.Off; edge = Theme.Line; }
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath p = Theme.Round(r, Theme.S(9)))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (edge != Color.Empty) using (Pen pen = new Pen(edge)) g.DrawPath(pen, p);
                if (Focused && ShowFocusCues) using (Pen pen = new Pen(Primary ? Theme.Text : Theme.Lime, Theme.S(2))) g.DrawPath(pen, p);
            }
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(8), 0, Width - Theme.S(16), Height), text, flags);
        }
    }

    // Modern på/av-knapp med rubrik och förklaring under.
    class XhuToggle : CheckBox
    {
        public string Note;
        bool hot;

        public XhuToggle(string text, string note, bool on)
        {
            Text = text;
            Note = note;
            Checked = on;
            AccessibleName = text;
            AccessibleDescription = note;
            AutoSize = false;
            UseMnemonic = false;
            Font = Theme.F(14, true);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        public int Ideal { get { return Theme.S(Note == null ? 30 : 46); } }
        protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            int w = Theme.S(38), h = Theme.S(22);
            Rectangle track = new Rectangle(1, Theme.S(Note == null ? 4 : 5), w, h);
            Color fill = !Enabled ? (Checked ? Color.FromArgb(78, 102, 10) : Theme.Raised) : Checked ? Theme.Lime : Color.FromArgb(52, 52, 52);
            using (GraphicsPath p = Theme.Round(track, h / 2))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (hot && Enabled) using (Pen pen = new Pen(Theme.Lime)) g.DrawPath(pen, p);
                if (Focused && ShowFocusCues) using (Pen pen = new Pen(Theme.Text, Theme.S(2))) g.DrawPath(pen, p);
            }
            int k = h - Theme.S(6);
            int kx = Checked ? track.Right - k - Theme.S(3) : track.X + Theme.S(3);
            using (SolidBrush b = new SolidBrush(!Enabled ? Theme.Off : Checked ? Theme.Back : Theme.Text))
                g.FillEllipse(b, kx, track.Y + Theme.S(3), k, k);
            int x = track.Right + Theme.S(12);
            TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, Theme.S(4), Width - x, Theme.S(22)), Enabled ? Theme.Text : Theme.Off, flags | TextFormatFlags.VerticalCenter);
            if (Note != null)
                using (Font small = Theme.F(12.5f, false))
                    TextRenderer.DrawText(g, Note, small, new Rectangle(x, Theme.S(26), Width - x, Theme.S(20)), Enabled ? Theme.Muted : Theme.Off, flags);
        }
    }

    // Valbar ruta i en grupp (som radioknappar, fast som kort).
    class XhuTile : Control
    {
        public string Title, Desc, Glyph;
        public bool Selected;
        public bool Warn;
        public event EventHandler Picked;
        bool hot;

        public XhuTile(string glyph, string title, string desc)
        {
            Glyph = glyph; Title = title; Desc = desc;
            AccessibleName = title;
            AccessibleDescription = desc;
            AccessibleRole = AccessibleRole.RadioButton;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }
        public void SetSelected(bool on) { Selected = on; AccessibleDescription = (on ? "Vald. " : "") + Desc; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnClick(EventArgs e) { Focus(); if (Picked != null) Picked(this, e); base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { if (Picked != null) Picked(this, e); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            Rectangle r = new Rectangle(1, 1, Width - 3, Height - 3);
            Color accent = Warn ? Theme.Amber : Theme.Lime;
            Color fill = Selected ? (Warn ? Color.FromArgb(48, 38, 12) : Theme.LimeDim) : hot ? Color.FromArgb(34, 34, 34) : Theme.Raised;
            using (GraphicsPath p = Theme.Round(r, Theme.S(11)))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                using (Pen pen = new Pen(Selected ? accent : hot || Focused ? Color.FromArgb(90, 90, 90) : Theme.Line, Selected ? Theme.S(2) : 1)) g.DrawPath(pen, p);
            }
            Color tc = Enabled ? Theme.Text : Theme.Off;
            using (Font gf = Theme.F(18, false))
                TextRenderer.DrawText(g, Glyph, gf, new Point(Theme.S(12), Theme.S(10)), Selected ? accent : tc, TextFormatFlags.NoPrefix);
            using (Font tf = Theme.F(14, true))
                TextRenderer.DrawText(g, Title, tf, new Rectangle(Theme.S(42), Theme.S(12), Width - Theme.S(50), Theme.S(22)), Selected ? accent : tc,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            using (Font df = Theme.F(12.5f, false))
                TextRenderer.DrawText(g, Desc, df, new Rectangle(Theme.S(12), Theme.S(40), Width - Theme.S(22), Height - Theme.S(46)), Enabled ? Theme.Muted : Theme.Off,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
    }

    // Flikar som en rad med piller.
    class XhuTabs : Control
    {
        public readonly List<string> Items = new List<string>();
        public int Index;
        public event EventHandler Changed;
        int hot = -1;
        readonly List<Rectangle> rects = new List<Rectangle>();

        public XhuTabs()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            TabStop = true;
            Font = Theme.F(13.5f, true);
        }
        void Layout_(Graphics g)
        {
            rects.Clear();
            int x = 0;
            foreach (string s in Items)
            {
                int w = TextRenderer.MeasureText(g, s, Font).Width + Theme.S(28);
                rects.Add(new Rectangle(x, 0, w, Height - 1));
                x += w + Theme.S(6);
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            Layout_(g);
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle r = rects[i];
                bool on = i == Index;
                using (GraphicsPath p = Theme.Round(r, r.Height / 2))
                {
                    using (SolidBrush b = new SolidBrush(on ? Theme.Lime : i == hot ? Color.FromArgb(40, 40, 40) : Theme.Raised)) g.FillPath(b, p);
                    if (!on) using (Pen pen = new Pen(Theme.Line)) g.DrawPath(pen, p);
                    if (on && Focused && ShowFocusCues) using (Pen pen = new Pen(Theme.Text, Theme.S(2))) g.DrawPath(pen, p);
                }
                TextRenderer.DrawText(g, Items[i], Font, r, on ? Theme.Back : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
        int Hit(Point p) { for (int i = 0; i < rects.Count; i++) if (rects[i].Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); int h = Hit(e.Location); if (h >= 0) Pick(h); base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left && Index > 0) Pick(Index - 1);
            if (e.KeyCode == Keys.Right && Index < Items.Count - 1) Pick(Index + 1);
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        public void Pick(int i) { Index = i; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
    }

    // Tjock rundad förloppsindikator. -1 = pågår utan känd längd.
    class XhuProgress : Control
    {
        double value;
        int phase;
        public Color Color_ = Theme.Lime;
        readonly Timer timer = new Timer();

        public XhuProgress()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            timer.Interval = 30;
            timer.Tick += delegate { phase = (phase + 2) % 140; Invalidate(); };
        }
        public void Set(double fraction)
        {
            value = fraction;
            timer.Enabled = fraction < 0;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Theme.Round(r, Height / 2))
            {
                using (SolidBrush b = new SolidBrush(Theme.Raised)) g.FillPath(b, p);
                Region old = g.Clip;
                g.SetClip(p);
                using (SolidBrush b = new SolidBrush(Color_))
                {
                    if (value < 0) g.FillRectangle(b, Width * (phase - 40) / 100, 0, Width * 40 / 100, Height);
                    else if (value > 0) g.FillRectangle(b, 0, 0, (int)(Width * Math.Min(1, value)), Height);
                }
                g.Clip = old;
            }
        }
    }

    // Liten graf över hastigheten.
    class SpeedGraph : Control
    {
        readonly List<double> pts = new List<double>();
        public SpeedGraph()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }
        public void Clear() { pts.Clear(); Invalidate(); }
        public void Add(double v) { pts.Add(v); if (pts.Count > 120) pts.RemoveAt(0); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            using (Pen grid = new Pen(Color.FromArgb(30, 30, 30)))
                for (int i = 1; i < 4; i++) g.DrawLine(grid, 0, Height * i / 4, Width, Height * i / 4);
            if (pts.Count < 2) return;
            double max = 1;
            foreach (double v in pts) max = Math.Max(max, v);
            PointF[] line = new PointF[pts.Count];
            float step = (Width - 2f) / 119f;
            float x0 = Width - 1 - step * (pts.Count - 1);
            for (int i = 0; i < pts.Count; i++)
                line[i] = new PointF(x0 + i * step, (float)(Height - 3 - (Height - 8) * pts[i] / max));
            using (GraphicsPath area = new GraphicsPath())
            {
                area.AddLines(line);
                area.AddLine(line[line.Length - 1], new PointF(line[line.Length - 1].X, Height));
                area.AddLine(new PointF(line[line.Length - 1].X, Height), new PointF(line[0].X, Height));
                area.CloseFigure();
                using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, Width, Height + 1), Color.FromArgb(90, 191, 255, 0), Color.FromArgb(0, 191, 255, 0), 90f))
                    g.FillPath(b, area);
            }
            using (Pen pen = new Pen(Theme.Lime, Theme.S(2))) g.DrawLines(pen, line);
            using (Font f = Theme.F(11.5f, false))
            {
                string label = "topp " + Theme.Human(max) + "/s";
                Size sz = TextRenderer.MeasureText(label, f);
                Rectangle lr = new Rectangle(Width - sz.Width - Theme.S(10), 0, sz.Width + Theme.S(8), sz.Height + Theme.S(2));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(200, Parent == null ? Theme.Back : Parent.BackColor))) g.FillRectangle(b, lr);
                TextRenderer.DrawText(g, label, f, lr, Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    // Textruta med rundad ram i temat.
    class XhuInput : Panel
    {
        public readonly TextBox Box = new TextBox();
        bool focus;
        public XhuInput(string cue)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Theme.Input;
            Box.ForeColor = Theme.Text;
            Box.Font = Theme.F(14, false);
            Box.GotFocus += delegate { focus = true; Invalidate(); };
            Box.LostFocus += delegate { focus = false; Invalidate(); };
            Controls.Add(Box);
            Cue = cue;
        }
        string cue;
        public string Cue { get { return cue; } set { cue = value; SetCue(); } }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        void SetCue() { if (cue == null || !Box.IsHandleCreated) return; try { SendMessage(Box.Handle, 0x1501, (IntPtr)1, cue); } catch (Exception) { } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Box.HandleCreated += delegate { SetCue(); }; SetCue(); }
        public override string Text { get { return Box.Text; } set { Box.Text = value; } }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int h = Box.PreferredHeight;
            Box.SetBounds(Theme.S(11), (Height - h) / 2, Width - Theme.S(22), h);
        }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Box.BackColor = Theme.Input; Invalidate(); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9)))
            {
                using (SolidBrush b = new SolidBrush(Theme.Input)) g.FillPath(b, p);
                using (Pen pen = new Pen(focus ? Theme.Lime : Theme.Line)) g.DrawPath(pen, p);
            }
        }
    }

    // Siffra med − och + (i stället för Windows grå NumericUpDown).
    class XhuNumber : Control
    {
        public int Value, Min, Max, Step;
        public string Unit;
        public string ZeroText;     // visas i stället för 0, t.ex. "Av" eller "Alla"
        public event EventHandler Changed;
        int hot = 0;

        public XhuNumber(int value, int min, int max, int step, string unit)
        {
            Value = value; Min = min; Max = max; Step = step; Unit = unit;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }
        public void Set(int v) { Value = Math.Max(Min, Math.Min(Max, v)); Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) Set(Value + Step);
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) Set(Value - Step);
            base.OnKeyDown(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { if (Focused) Set(Value + (e.Delta > 0 ? Step : -Step)); base.OnMouseWheel(e); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = e.X < Height ? -1 : e.X > Width - Height ? 1 : 0; if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = 0; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (Enabled) { if (e.X < Height) Set(Value - Step); else if (e.X > Width - Height) Set(Value + Step); }
            base.OnMouseDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(9)))
            {
                using (SolidBrush b = new SolidBrush(Theme.Input)) g.FillPath(b, p);
                using (Pen pen = new Pen(Focused ? Theme.Lime : Theme.Line)) g.DrawPath(pen, p);
            }
            Color tc = Enabled ? Theme.Text : Theme.Off;
            using (Font f = Theme.F(18, true))
            {
                TextRenderer.DrawText(g, "−", f, new Rectangle(0, 0, Height, Height), hot < 0 && Enabled ? Theme.Lime : tc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "+", f, new Rectangle(Width - Height, 0, Height, Height), hot > 0 && Enabled ? Theme.Lime : tc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            using (Font f = Theme.F(14, true))
                TextRenderer.DrawText(g, Value == 0 && ZeroText != null ? ZeroText : Value + (Unit != null ? " " + Unit : ""),
                    f, new Rectangle(Height, 0, Width - Height * 2, Height), tc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // Litet piller (t.ex. "ADMINISTRATÖR").
    class Pill : Control
    {
        public Color Accent = Theme.Lime;
        public Pill(string text) { Text = text; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Font = Theme.Black(11); TabStop = false; }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), (Height - 1) / 2))
            using (Pen pen = new Pen(Accent)) g.DrawPath(pen, p);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    // Mörka menyer.
    class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Raised; } }
        public override Color MenuItemSelected { get { return Theme.LimeDim; } }
        public override Color MenuItemBorder { get { return Theme.Lime; } }
        public override Color MenuBorder { get { return Theme.Line; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Raised; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Raised; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Raised; } }
        public override Color SeparatorDark { get { return Theme.Line; } }
        public override Color SeparatorLight { get { return Theme.Line; } }
    }

    // Mörk dialog: rubrik, text, valfri textruta och knappar.
    class XhuDialog : Form
    {
        readonly int width = Theme.S(500);
        readonly int pad = Theme.S(24);
        int y;
        public XhuInput Input;

        public XhuDialog(string title, string body, bool warn)
        {
            Text = "XHU Robocopy";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            y = pad;
            AddText(title, Theme.F(20, true), warn ? Theme.Amber : Theme.Text);
            if (body != null) AddText(body, Theme.F(14.5f, false), Theme.Muted);
        }
        void AddText(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text; l.Font = font; l.ForeColor = color; l.UseMnemonic = false;
            int w = width - pad * 2;
            int h = TextRenderer.MeasureText(text, font, new Size(w - Theme.S(6), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + Theme.S(4);
            l.SetBounds(pad, y, w, h);
            Controls.Add(l);
            y += h + Theme.S(8);
        }
        public void AddInput(string value)
        {
            Input = new XhuInput(null);
            Input.Text = value;
            Input.SetBounds(pad, y, width - pad * 2, Theme.S(38));
            Controls.Add(Input);
            y += Theme.S(48);
        }
        public DialogResult Ask(IWin32Window owner, string yes, string no)
        {
            y += Theme.S(8);
            int right = width - pad;
            right = AddButton(yes, true, DialogResult.Yes, right);
            if (no != null) AddButton(no, false, DialogResult.Cancel, right);
            ClientSize = new Size(width, y + Theme.S(40) + pad);
            Theme.DarkTitle(this);
            if (Input != null) Shown += delegate { Input.Box.Focus(); Input.Box.SelectAll(); };
            return ShowDialog(owner);
        }
        int AddButton(string text, bool primary, DialogResult result, int right)
        {
            XhuButton b = new XhuButton(text, primary);
            b.DialogResult = result;
            int w = TextRenderer.MeasureText(text, b.Font).Width + Theme.S(40);
            b.SetBounds(right - w, y, w, Theme.S(40));
            Controls.Add(b);
            if (primary) AcceptButton = b;
            if (result == DialogResult.Cancel) CancelButton = b;
            return right - w - Theme.S(10);
        }
        public static bool Confirm(IWin32Window owner, string title, string body, string yes)
        {
            using (XhuDialog d = new XhuDialog(title, body, true)) return d.Ask(owner, yes, "Avbryt") == DialogResult.Yes;
        }
        public static void Info(IWin32Window owner, string title, string body)
        {
            using (XhuDialog d = new XhuDialog(title, body, false)) d.Ask(owner, "OK", null);
        }
    }
}
