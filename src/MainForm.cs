// XHU Robocopy – huvudfönstret: välj vad, hur och när, se förloppet och resultatet.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Xhu
{
    // Liten ruta med rubrik och värde, t.ex. "HASTIGHET  112 MB/s".
    class StatBox : Control
    {
        public string Caption;
        string value = "–";
        public Color Accent = Theme.Text;
        public StatBox(string caption) { Caption = caption; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
        public string Value { get { return value; } set { if (this.value != value) { this.value = value; AccessibleName = Caption + ": " + value; Invalidate(); } } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Smooth(g);
            g.Clear(Parent == null ? Theme.Back : Parent.BackColor);
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Theme.S(10)))
            using (SolidBrush b = new SolidBrush(Theme.Raised)) g.FillPath(b, p);
            using (Font f = Theme.Black(10.5f))
                TextRenderer.DrawText(g, Caption.ToUpperInvariant(), f, new Point(Theme.S(12), Theme.S(9)), Theme.Muted, TextFormatFlags.NoPrefix);
            float px = 16.5f;
            while (px > 12 && TextRenderer.MeasureText(value, Theme.F(px, true)).Width > Width - Theme.S(20)) px -= 0.5f;
            using (Font f = Theme.F(px, true))
                TextRenderer.DrawText(g, value, f, new Rectangle(Theme.S(12), Theme.S(26), Width - Theme.S(20), Theme.S(26)), Accent,
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
        }
    }

    class MainForm : Form
    {
        const string Version = "2.0.0";
        readonly bool admin;
        readonly string dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XHU", "Robocopy");
        string ProfileDir { get { return Path.Combine(dataDir, "Profiler"); } }
        string LastFile { get { return Path.Combine(dataDir, "senast.txt"); } }

        // ----- kontroller
        readonly Panel header = new Panel();
        readonly PictureBox logo = new PictureBox();
        readonly Pill adminPill = new Pill("");
        readonly XhuButton profilesBtn = new XhuButton("Profiler  ▾", false);
        readonly ContextMenuStrip profileMenu = new ContextMenuStrip();
        readonly Panel left = new Panel();
        readonly Panel right = new Panel();

        readonly Card whereCard = new Card("Vad ska kopieras");
        readonly XhuInput src = new XhuInput("Källa – mappen du kopierar från (dra hit en mapp)");
        readonly XhuInput dst = new XhuInput("Mål – mappen du kopierar till (skapas om den saknas)");
        readonly XhuButton srcBtn = new XhuButton("Bläddra", false);
        readonly XhuButton dstBtn = new XhuButton("Bläddra", false);
        readonly XhuButton swapBtn = new XhuButton("⇅", false);
        readonly Label srcInfo = new Label(), dstInfo = new Label();

        readonly Card modeCard = new Card("Läge");
        readonly XhuTile modeCopy = new XhuTile("⧉", "Kopiera", "Lägger till och uppdaterar. Raderar ingenting. Säkrast.");
        readonly XhuTile modeMirror = new XhuTile("⇄", "Spegla", "Målet blir exakt som källan. Extra filer i målet raderas.");
        readonly XhuTile modeMove = new XhuTile("➜", "Flytta", "Kopierar och tar sedan bort filerna i källan.");

        readonly Card replaceCard = new Card("Om filen redan finns i målet");
        readonly XhuTile repChanged = new XhuTile("↻", "Om den har ändrats", "Ersätter när storlek eller datum skiljer sig. Rekommenderas.");
        readonly XhuTile repNewer = new XhuTile("⬆", "Bara om källan är nyare", "Nyare filer i målet behålls. Bra för att slå ihop mappar.");
        readonly XhuTile repAlways = new XhuTile("⟳", "Ersätt alltid", "Skriver över allt, även filer som redan är likadana.");
        readonly XhuTile repNever = new XhuTile("⊘", "Ersätt aldrig", "Kopierar bara filer som saknas. Inget i målet ändras.");

        readonly Card advCard = new Card("Fler inställningar");
        readonly XhuTabs tabs = new XhuTabs();
        readonly Panel[] pages = new Panel[4];

        // Prestanda
        readonly XhuToggle tBackup = new XhuToggle("Backup-läge", "/B – läser skyddade filer, t.ex. i Windows.old", true);
        readonly XhuToggle tRestart = new XhuToggle("Återuppta vid avbrott", "/Z – fortsätter mitt i stora filer om nätverket bryts", false);
        readonly XhuToggle tUnbuf = new XhuToggle("Snabbare för stora filer", "/J – utan cache, bra för filmer, ISO och spel", false);
        readonly XhuNumber nThreads = new XhuNumber(16, 1, 128, 1, "samtidigt");
        readonly XhuNumber nRetry = new XhuNumber(1, 0, 100, 1, "försök");
        readonly XhuNumber nWait = new XhuNumber(1, 0, 120, 1, "s");
        readonly XhuNumber nIpg = new XhuNumber(0, 0, 2000, 10, "ms");

        // Innehåll
        readonly XhuToggle tEmpty = new XhuToggle("Tomma mappar", "/E – annars /S, som hoppar över tomma mappar", true);
        readonly XhuToggle tSec = new XhuToggle("Behörigheter (NTFS)", "/COPY:DATS – vem som får läsa och skriva", false);
        readonly XhuToggle tOwner = new XhuToggle("Ägare och granskning", "/COPYALL – allt om filen (kräver admin)", false);
        readonly XhuToggle tDirTime = new XhuToggle("Mappars datum", "/DCOPY:DAT – mapparna får samma datum som i källan", true);
        readonly XhuToggle tJunction = new XhuToggle("Hoppa över genvägsmappar", "/XJ – rekommenderas, annars kan den fastna i en loop", true);
        readonly XhuToggle tSymlink = new XhuToggle("Symboliska länkar som länkar", "/SL – kopierar länken, inte det den pekar på", false);
        readonly XhuToggle tHidden = new XhuToggle("Hoppa över dolda och systemfiler", "/XA:SH", false);
        readonly XhuToggle tTree = new XhuToggle("Bara mappstrukturen", "Skapar alla mappar men kopierar inga filer", false);
        readonly XhuNumber nLevels = new XhuNumber(0, 0, 64, 1, "nivåer");

        // Filter
        readonly XhuInput fInclude = new XhuInput("Bara dessa filer, t.ex. *.jpg *.mp4 (tomt = alla)");
        readonly XhuInput fExFiles = new XhuInput("Hoppa över filer, t.ex. *.tmp pagefile.sys");
        readonly XhuInput fExDirs = new XhuInput("Hoppa över mappar, t.ex. node_modules \"System Volume Information\"");
        readonly XhuNumber nMaxAge = new XhuNumber(0, 0, 36500, 1, "dagar");
        readonly XhuNumber nMinAge = new XhuNumber(0, 0, 36500, 1, "dagar");
        readonly XhuNumber nMinSize = new XhuNumber(0, 0, 1000000, 1, "MB");
        readonly XhuNumber nMaxSize = new XhuNumber(0, 0, 10000000, 100, "MB");

        // Efteråt
        readonly XhuToggle tOpen = new XhuToggle("Öppna målet när det är klart", null, false);
        readonly XhuToggle tSound = new XhuToggle("Spela ett ljud när det är klart", null, true);
        readonly XhuToggle tShutdown = new XhuToggle("Stäng av datorn när det är klart", "Med 60 sekunders nedräkning som du kan avbryta", false);
        readonly XhuToggle tMonitor = new XhuToggle("Bevaka källan", "/MON:1 /MOT:1 – kopierar nya ändringar varje minut tills du trycker Stoppa", false);

        // Höger: förlopp
        readonly Card progCard = new Card(null);
        readonly Label status = new Label(), detail = new Label(), percent = new Label(), current = new Label();
        readonly XhuProgress bar = new XhuProgress();
        readonly StatBox sFiles = new StatBox("Filer"), sData = new StatBox("Data"), sSpeed = new StatBox("Hastighet"),
                         sEta = new StatBox("Tid kvar"), sTime = new StatBox("Tid gått"), sErr = new StatBox("Fel");
        readonly SpeedGraph graph = new SpeedGraph();
        readonly XhuToggle tTest = new XhuToggle("Testkörning", "Visar vad som skulle hända – inget kopieras", false);
        readonly XhuButton startBtn = new XhuButton("▶  Starta", true);
        readonly XhuButton pauseBtn = new XhuButton("❚❚  Pausa", false);
        readonly XhuButton stopBtn = new XhuButton("■  Stoppa", false);

        readonly Card cmdCard = new Card("Kommandot");
        readonly TextBox cmd = new TextBox();
        readonly XhuButton copyCmd = new XhuButton("Kopiera", false);

        readonly Card logCard = new Card("Logg");
        readonly XhuTabs logTabs = new XhuTabs();
        readonly RichTextBox log = new RichTextBox();
        readonly XhuButton openLog = new XhuButton("Loggfil", false);
        readonly XhuButton openDst = new XhuButton("Öppna målet", false);

        readonly List<string> allLines = new List<string>();
        int shown;
        readonly List<string> errLines = new List<string>();
        readonly ToolTip tip = new ToolTip();

        // ----- körning
        Process proc;
        string phase = "";                // "count", "copy" eller ""
        string logPath;
        long logPos;
        string partial = "";
        long totalBytes, totalFiles, doneBytes, doneFiles, lastBytes;
        DateTime started, lastSample;
        TimeSpan pausedFor;
        DateTime pausedAt;
        bool paused, cancelled;
        readonly List<long[]> rows = new List<long[]>();
        readonly Timer tick = new Timer();
        int mode;                         // 0 kopiera, 1 spegla, 2 flytta
        int replace;                      // 0 ändrad, 1 nyare, 2 alltid, 3 aldrig

        [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr h);
        [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr h);

        public MainForm()
        {
            admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            Text = "XHU Robocopy";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.F(14, false);
            ClientSize = new Size(Theme.S(1260), Theme.S(880));
            MinimumSize = new Size(Theme.S(1060), Theme.S(720));
            StartPosition = FormStartPosition.CenterScreen;
            AllowDrop = true;
            KeyPreview = true;
            DoubleBuffered = true;
            try { using (Stream s = Theme.Resource("xhu.ico")) Icon = new Icon(s); } catch (Exception) { }

            BuildHeader();
            BuildLeft();
            BuildRight();
            Controls.Add(left);
            Controls.Add(right);
            Controls.Add(header);

            tick.Interval = 250;
            tick.Tick += delegate { Tick(); };
            Resize += delegate { DoLayout(); };
            Load += delegate { Theme.DarkTitle(this); Theme.DarkScroll(left); Theme.DarkScroll(log); Theme.DarkScroll(cmd); LoadSettings(LastFile, true); DoLayout(); Refresh_(); ResetProgress(); };
            FormClosing += OnClosing_;
            DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e) { DropOn(src, e); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Control && e.KeyCode == Keys.Enter && startBtn.Enabled) Start(); };
        }

        // ============================================================ bygga

        Label MakeLabel(string text, float px, bool bold, Color color)
        {
            Label l = new Label();
            l.Text = text; l.Font = Theme.F(px, bold); l.ForeColor = color; l.BackColor = Color.Transparent;
            l.UseMnemonic = false; l.AutoEllipsis = true;
            return l;
        }

        void BuildHeader()
        {
            header.BackColor = Theme.Back;
            try { using (Stream s = Theme.Resource("logo.png")) logo.Image = Image.FromStream(s); } catch (Exception) { }
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            header.Controls.Add(logo);
            Label brand = MakeLabel("XHU GAMING", 11.5f, true, Theme.Lime);
            brand.Font = Theme.Black(11.5f);
            brand.Name = "brand";
            Label title = MakeLabel("Robocopy", 26, true, Theme.Text);
            title.Font = Theme.Black(26);
            title.Name = "title";
            Label ver = MakeLabel("version " + Version, 12, false, Theme.Muted);
            ver.Name = "ver";
            header.Controls.Add(brand); header.Controls.Add(title); header.Controls.Add(ver);

            adminPill.Text = admin ? "ADMINISTRATÖR" : "STARTA SOM ADMIN";
            adminPill.Accent = admin ? Theme.Lime : Theme.Amber;
            if (!admin)
            {
                adminPill.Cursor = Cursors.Hand;
                tip.SetToolTip(adminPill, "Starta om som administratör för backup-läget och skyddade filer");
                adminPill.Click += delegate { RestartAsAdmin(); };
            }
            header.Controls.Add(adminPill);

            profilesBtn.Click += delegate { BuildProfileMenu(); profileMenu.Show(profilesBtn, new Point(0, profilesBtn.Height + Theme.S(4))); };
            profileMenu.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            profileMenu.ForeColor = Theme.Text;
            profileMenu.Font = Theme.F(14, false);
            header.Controls.Add(profilesBtn);
            tip.SetToolTip(profilesBtn, "Spara och hämta dina inställningar, t.ex. \"Windows.old till USB\"");
        }

        void BuildLeft()
        {
            left.AutoScroll = true;
            left.BackColor = Theme.Back;

            // Vad
            srcInfo.ForeColor = dstInfo.ForeColor = Theme.Muted;
            srcInfo.Font = dstInfo.Font = Theme.F(12.5f, false);
            srcInfo.AutoEllipsis = dstInfo.AutoEllipsis = true;
            srcInfo.BackColor = dstInfo.BackColor = Color.Transparent;
            whereCard.Controls.AddRange(new Control[] { src, srcBtn, srcInfo, swapBtn, dst, dstBtn, dstInfo });
            srcBtn.Click += delegate { Pick(src); };
            dstBtn.Click += delegate { Pick(dst); };
            swapBtn.Font = Theme.F(18, true);
            tip.SetToolTip(swapBtn, "Byt plats på källa och mål");
            swapBtn.Click += delegate { string t = src.Text; src.Text = dst.Text; dst.Text = t; };
            foreach (XhuInput i in new[] { src, dst })
            {
                XhuInput box = i;
                box.Box.AllowDrop = true;
                box.Box.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
                box.Box.DragDrop += delegate(object s, DragEventArgs e) { DropOn(box, e); };
                box.Box.TextChanged += delegate { Refresh_(); };
            }
            left.Controls.Add(whereCard);

            // Läge
            modeCard.Controls.AddRange(new Control[] { modeCopy, modeMirror, modeMove });
            modeMirror.Warn = modeMove.Warn = true;
            XhuTile[] mt = { modeCopy, modeMirror, modeMove };
            for (int i = 0; i < mt.Length; i++) { int k = i; mt[i].Picked += delegate { SetMode(k); }; }
            left.Controls.Add(modeCard);

            // Ersätt
            replaceCard.Controls.AddRange(new Control[] { repChanged, repNewer, repAlways, repNever });
            XhuTile[] rt = { repChanged, repNewer, repAlways, repNever };
            for (int i = 0; i < rt.Length; i++) { int k = i; rt[i].Picked += delegate { SetReplace(k); }; }
            left.Controls.Add(replaceCard);

            // Fler inställningar
            tabs.Items.AddRange(new[] { "Prestanda", "Innehåll", "Filter", "Efteråt" });
            tabs.Changed += delegate { for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == tabs.Index; DoLayout(); };
            advCard.Controls.Add(tabs);
            for (int i = 0; i < pages.Length; i++) { pages[i] = new Panel(); pages[i].BackColor = Theme.Panel; pages[i].Visible = i == 0; advCard.Controls.Add(pages[i]); }

            if (!admin)
            {
                tBackup.Checked = false; tBackup.Enabled = false;
                tBackup.Note = "/B – starta som administratör (pillret uppe till höger) för att använda";
                tOwner.Enabled = false;
            }
            nIpg.ZeroText = "Av";
            nLevels.ZeroText = "Alla";
            nMaxAge.ZeroText = nMinAge.ZeroText = "Ingen gräns";
            nMinSize.ZeroText = nMaxSize.ZeroText = "Ingen gräns";
            pages[0].Controls.AddRange(new Control[] { tBackup, tRestart, tUnbuf });
            AddNumber(pages[0], nThreads, "Samtidiga filer", "/MT – fler går fortare med många små filer");
            AddNumber(pages[0], nRetry, "Försök igen vid fel", "/R – hur många gånger en fil som inte går försöks igen");
            AddNumber(pages[0], nWait, "Vänta mellan försöken", "/W");
            AddNumber(pages[0], nIpg, "Skona nätverket", "/IPG – paus mellan block, gör kopieringen långsammare");
            pages[1].Controls.AddRange(new Control[] { tEmpty, tDirTime, tJunction, tSec, tOwner, tSymlink, tHidden, tTree });
            AddNumber(pages[1], nLevels, "Hur djupt", "/LEV – antal mappnivåer");
            pages[2].Controls.AddRange(new Control[] { fInclude, fExFiles, fExDirs });
            AddNumber(pages[2], nMaxAge, "Bara nyare än", "/MAXAGE – filer som är högst så här gamla");
            AddNumber(pages[2], nMinAge, "Bara äldre än", "/MINAGE – filer som är minst så här gamla");
            AddNumber(pages[2], nMinSize, "Minsta storlek", "/MIN");
            AddNumber(pages[2], nMaxSize, "Största storlek", "/MAX");
            pages[3].Controls.AddRange(new Control[] { tOpen, tSound, tShutdown, tMonitor });
            left.Controls.Add(advCard);

            foreach (XhuToggle t in new[] { tBackup, tRestart, tUnbuf, tEmpty, tSec, tOwner, tDirTime, tJunction, tSymlink, tHidden, tTree, tOpen, tSound, tShutdown, tMonitor, tTest })
                t.CheckedChanged += delegate { Refresh_(); };
            foreach (XhuNumber n in new[] { nThreads, nRetry, nWait, nIpg, nLevels, nMaxAge, nMinAge, nMinSize, nMaxSize })
                n.Changed += delegate { Refresh_(); };
            foreach (XhuInput i in new[] { fInclude, fExFiles, fExDirs })
                i.Box.TextChanged += delegate { Refresh_(); };
            tOwner.CheckedChanged += delegate { if (tOwner.Checked) tSec.Checked = true; };
            tSec.CheckedChanged += delegate { if (!tSec.Checked) tOwner.Checked = false; };
            nIpg.Changed += delegate { nThreads.Enabled = nIpg.Value == 0; };

            SetMode(0); SetReplace(0);
        }

        void AddNumber(Panel page, XhuNumber n, string title, string note)
        {
            Label t = MakeLabel(title, 14, true, Theme.Text);
            Label d = MakeLabel(note, 12.5f, false, Theme.Muted);
            t.Tag = n; d.Tag = n;
            n.Tag = new Label[] { t, d };
            n.AccessibleName = title;
            page.Controls.Add(t); page.Controls.Add(d); page.Controls.Add(n);
        }

        void BuildRight()
        {
            right.BackColor = Theme.Back;
            status.Font = Theme.F(21, true); status.ForeColor = Theme.Text;
            detail.Font = Theme.F(13.5f, false); detail.ForeColor = Theme.Muted;
            percent.Font = Theme.Black(40); percent.ForeColor = Theme.Lime; percent.TextAlign = ContentAlignment.MiddleRight;
            current.Font = Theme.F(12.5f, false); current.ForeColor = Theme.Muted;
            foreach (Label l in new[] { status, detail, percent, current }) { l.BackColor = Color.Transparent; l.UseMnemonic = false; l.AutoEllipsis = true; }
            progCard.Controls.AddRange(new Control[] { status, detail, percent, bar, sFiles, sData, sSpeed, sEta, sTime, sErr, current, graph, tTest, startBtn, pauseBtn, stopBtn });
            startBtn.Font = Theme.F(16, true);
            stopBtn.Danger = true;
            startBtn.Click += delegate { Start(); };
            pauseBtn.Click += delegate { TogglePause(); };
            stopBtn.Click += delegate { Stop(); };
            tip.SetToolTip(startBtn, "Ctrl+Enter");
            right.Controls.Add(progCard);

            cmd.ReadOnly = true; cmd.Multiline = true; cmd.WordWrap = true;
            cmd.BorderStyle = BorderStyle.None; cmd.BackColor = Theme.Panel; cmd.ForeColor = Theme.Lime; cmd.Font = Theme.Mono(12.5f);
            cmd.ScrollBars = ScrollBars.None;
            cmdCard.Controls.AddRange(new Control[] { cmd, copyCmd });
            copyCmd.Click += delegate { try { Clipboard.SetText(cmd.Text); copyCmd.Text = "Kopierat ✔"; } catch (Exception) { } };
            right.Controls.Add(cmdCard);

            logTabs.Items.AddRange(new[] { "Allt", "Bara fel" });
            logTabs.Font = Theme.F(12.5f, true);
            logTabs.Changed += delegate { RedrawLog(); };
            log.ReadOnly = true; log.BorderStyle = BorderStyle.None; log.BackColor = Color.FromArgb(13, 13, 13);
            log.ForeColor = Color.FromArgb(190, 190, 190); log.Font = Theme.Mono(12); log.WordWrap = false; log.DetectUrls = false;
            logCard.Controls.AddRange(new Control[] { logTabs, log, openLog, openDst });
            openLog.Click += delegate { if (logPath != null && File.Exists(logPath)) Process.Start("notepad.exe", Quote(logPath)); else { Directory.CreateDirectory(dataDir); Process.Start("explorer.exe", Quote(dataDir)); } };
            openDst.Click += delegate { string p = Clean(dst.Text); if (p != "" && Directory.Exists(p)) Process.Start("explorer.exe", Quote(p)); };
            right.Controls.Add(logCard);
        }

        // ============================================================ layout

        void DoLayout()
        {
            if (ClientSize.Width == 0) return;
            SuspendLayout();
            int m = Theme.S(20), gap = Theme.S(14);
            int W = ClientSize.Width, H = ClientSize.Height;
            int hh = Theme.S(78);
            header.SetBounds(0, 0, W, hh);
            logo.SetBounds(m, Theme.S(14), Theme.S(52), Theme.S(52));
            header.Controls["brand"].SetBounds(m + Theme.S(64), Theme.S(16), Theme.S(200), Theme.S(18));
            header.Controls["title"].SetBounds(m + Theme.S(62), Theme.S(32), Theme.S(220), Theme.S(40));
            header.Controls["ver"].SetBounds(m + Theme.S(240), Theme.S(46), Theme.S(140), Theme.S(20));
            int pw = TextRenderer.MeasureText(adminPill.Text, adminPill.Font).Width + Theme.S(28);
            profilesBtn.SetBounds(W - m - Theme.S(130), Theme.S(22), Theme.S(130), Theme.S(38));
            adminPill.SetBounds(profilesBtn.Left - gap - pw, Theme.S(29), pw, Theme.S(26));

            int rw = Math.Max(Theme.S(430), Math.Min(Theme.S(520), (W - m * 2) * 42 / 100));
            int lw = W - m * 2 - gap - rw;
            left.SetBounds(m - Theme.S(2), hh, lw + Theme.S(2) + Theme.S(4), H - hh - m);
            right.SetBounds(m + lw + gap, hh, rw, H - hh - m);

            LayoutLeft(lw - SystemInformation.VerticalScrollBarWidth - Theme.S(4));   // plats för rullningslisten hela tiden
            LayoutRight(rw, H - hh - m);
            ResumeLayout();
        }

        void LayoutLeft(int w)
        {
            int gap = Theme.S(14), y = -left.VerticalScroll.Value + Theme.S(2), x = Theme.S(2);
            int pad = Theme.S(18), iw = w - pad * 2;

            // Vad
            int bw = Theme.S(96), sh = Theme.S(40);
            int cy = Theme.S(44);
            src.SetBounds(pad, cy, iw - bw - Theme.S(8), sh); srcBtn.SetBounds(pad + iw - bw, cy, bw, sh);
            srcInfo.SetBounds(pad + Theme.S(4), cy + sh + Theme.S(4), iw - Theme.S(56), Theme.S(18));
            swapBtn.SetBounds(pad + iw - Theme.S(40), cy + sh + Theme.S(4), Theme.S(40), Theme.S(30));
            cy += sh + Theme.S(36);
            dst.SetBounds(pad, cy, iw - bw - Theme.S(8), sh); dstBtn.SetBounds(pad + iw - bw, cy, bw, sh);
            dstInfo.SetBounds(pad + Theme.S(4), cy + sh + Theme.S(4), iw, Theme.S(18));
            whereCard.SetBounds(x, y, w, cy + sh + Theme.S(32));
            y += whereCard.Height + gap;

            // Läge – tre i rad
            int th = Theme.S(96), tg = Theme.S(10), tw = (iw - tg * 2) / 3;
            modeCopy.SetBounds(pad, Theme.S(44), tw, th);
            modeMirror.SetBounds(pad + tw + tg, Theme.S(44), tw, th);
            modeMove.SetBounds(pad + (tw + tg) * 2, Theme.S(44), iw - (tw + tg) * 2, th);
            modeCard.SetBounds(x, y, w, Theme.S(44) + th + Theme.S(18));
            y += modeCard.Height + gap;

            // Ersätt – 2×2
            int rh = Theme.S(84), rw2 = (iw - tg) / 2;
            repChanged.SetBounds(pad, Theme.S(44), rw2, rh); repNewer.SetBounds(pad + rw2 + tg, Theme.S(44), iw - rw2 - tg, rh);
            repAlways.SetBounds(pad, Theme.S(44) + rh + tg, rw2, rh); repNever.SetBounds(pad + rw2 + tg, Theme.S(44) + rh + tg, iw - rw2 - tg, rh);
            replaceCard.SetBounds(x, y, w, Theme.S(44) + rh * 2 + tg + Theme.S(18));
            y += replaceCard.Height + gap;

            // Fler inställningar
            tabs.SetBounds(pad, Theme.S(44), iw, Theme.S(34));
            int ph = 0;
            for (int i = 0; i < pages.Length; i++)
            {
                int h = LayoutPage(pages[i], iw);
                pages[i].SetBounds(pad, Theme.S(92), iw, h);
                if (i == tabs.Index) ph = h;
            }
            advCard.SetBounds(x, y, w, Theme.S(92) + ph + Theme.S(16));
            y += advCard.Height + gap;
            left.AutoScrollMinSize = new Size(0, y + left.VerticalScroll.Value);
        }

        int LayoutPage(Panel p, int w)
        {
            int y = 0, col = (w - Theme.S(16)) / 2;
            List<Control> toggles = new List<Control>(), inputs = new List<Control>(), numbers = new List<Control>();
            foreach (Control c in p.Controls)
            {
                if (c is XhuToggle) toggles.Add(c);
                else if (c is XhuInput) inputs.Add(c);
                else if (c is XhuNumber) numbers.Add(c);
            }
            // på/av två och två
            for (int i = 0; i < toggles.Count; i++)
            {
                XhuToggle t = (XhuToggle)toggles[i];
                int cx = (i % 2) * (col + Theme.S(16));
                t.SetBounds(cx, y, col, Theme.S(48));
                if (i % 2 == 1 || i == toggles.Count - 1) y += Theme.S(56);
            }
            foreach (Control c in inputs) { c.SetBounds(0, y, w, Theme.S(40)); y += Theme.S(50); }
            if (inputs.Count > 0 || toggles.Count > 0) y += numbers.Count > 0 ? Theme.S(6) : 0;
            int nw = Theme.S(190);
            for (int i = 0; i < numbers.Count; i++)
            {
                XhuNumber n = (XhuNumber)numbers[i];
                Label[] l = (Label[])n.Tag;
                int cx = (i % 2) * (col + Theme.S(16));
                l[0].SetBounds(cx, y, col, Theme.S(20));
                l[1].SetBounds(cx, y + Theme.S(20), col, Theme.S(18));
                n.SetBounds(cx, y + Theme.S(42), Math.Min(nw, col), Theme.S(38));
                if (i % 2 == 1 || i == numbers.Count - 1) y += Theme.S(92);
            }
            return y;
        }

        void LayoutRight(int w, int h)
        {
            int pad = Theme.S(20), gap = Theme.S(14), iw = w - pad * 2;
            // förlopp
            int y = Theme.S(18);
            percent.SetBounds(pad + iw - Theme.S(150), y - Theme.S(6), Theme.S(150), Theme.S(56));
            status.SetBounds(pad, y, iw - Theme.S(150), Theme.S(30));
            detail.SetBounds(pad, y + Theme.S(32), iw - Theme.S(150), Theme.S(20));
            y += Theme.S(62);
            bar.SetBounds(pad, y, iw, Theme.S(14));
            y += Theme.S(26);
            int sw = (iw - Theme.S(16)) / 3, sh = Theme.S(58);
            StatBox[] st = { sFiles, sData, sSpeed, sEta, sTime, sErr };
            for (int i = 0; i < st.Length; i++)
                st[i].SetBounds(pad + (i % 3) * (sw + Theme.S(8)), y + (i / 3) * (sh + Theme.S(8)), i % 3 == 2 ? iw - (sw + Theme.S(8)) * 2 : sw, sh);
            y += sh * 2 + Theme.S(16);
            graph.SetBounds(pad, y, iw, Theme.S(64));
            y += Theme.S(70);
            current.SetBounds(pad, y, iw, Theme.S(20));
            y += Theme.S(30);
            tTest.SetBounds(pad, y, iw, Theme.S(48));
            y += Theme.S(56);
            int bh = Theme.S(48), small = Theme.S(118);
            stopBtn.SetBounds(pad + iw - small, y, small, bh);
            pauseBtn.SetBounds(pad + iw - small * 2 - Theme.S(8), y, small, bh);
            startBtn.SetBounds(pad, y, iw - small * 2 - Theme.S(16), bh);
            y += bh + Theme.S(18);
            progCard.SetBounds(0, 0, w, y);

            // kommando
            int cy = progCard.Bottom + gap;
            int ch = Theme.S(44) + Theme.S(64) + Theme.S(14);
            cmd.SetBounds(pad, Theme.S(42), iw - Theme.S(100), Theme.S(64));
            copyCmd.SetBounds(pad + iw - Theme.S(90), Theme.S(42), Theme.S(90), Theme.S(34));
            cmdCard.SetBounds(0, cy, w, ch);

            // logg – resten
            int ly = cmdCard.Bottom + gap;
            int lh = Math.Max(Theme.S(150), h - ly);
            logTabs.SetBounds(pad + Theme.S(56), Theme.S(12), Theme.S(180), Theme.S(28));
            openDst.SetBounds(pad + iw - Theme.S(120), Theme.S(10), Theme.S(120), Theme.S(32));
            openLog.SetBounds(openDst.Left - Theme.S(98), Theme.S(10), Theme.S(90), Theme.S(32));
            log.SetBounds(Theme.S(12), Theme.S(52), w - Theme.S(24), lh - Theme.S(64));
            logCard.SetBounds(0, ly, w, lh);
        }

        // ============================================================ val

        void SetMode(int k)
        {
            mode = k;
            modeCopy.SetSelected(k == 0); modeMirror.SetSelected(k == 1); modeMove.SetSelected(k == 2);
            Refresh_();
        }

        void SetReplace(int k)
        {
            replace = k;
            repChanged.SetSelected(k == 0); repNewer.SetSelected(k == 1); repAlways.SetSelected(k == 2); repNever.SetSelected(k == 3);
            Refresh_();
        }

        static string Clean(string p)
        {
            p = (p ?? "").Trim().Trim('"');
            if (Regex.IsMatch(p, "^[A-Za-z]:$")) p += "\\";
            if (p.Length > 3 && p.EndsWith("\\")) p = p.TrimEnd('\\');
            return p;
        }

        static string Quote(string a)
        {
            if (a == "" || a.IndexOfAny(new[] { ' ', '\t', '"' }) >= 0)
            {
                a = Regex.Replace(a, @"(\\+)$", "$1$1");
                return "\"" + a + "\"";
            }
            return a;
        }

        static List<string> Words(string s)
        {
            List<string> o = new List<string>();
            foreach (Match m in Regex.Matches(s ?? "", "\"([^\"]+)\"|(\\S+)"))
                o.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
            return o;
        }

        // Robocopys argument från alla val.
        List<string> BuildArgs(bool countOnly, string logFile)
        {
            List<string> a = new List<string>();
            a.Add(Clean(src.Text)); a.Add(Clean(dst.Text));
            List<string> inc = Words(fInclude.Text);
            if (tTree.Checked) inc.Clear();
            a.AddRange(inc);
            string sub = tEmpty.Checked ? "/E" : "/S";
            if (mode == 1) a.Add("/MIR");
            else if (mode == 2) { a.Add("/MOVE"); a.Add(sub); }
            else a.Add(sub);
            if (nLevels.Value > 0) a.Add("/LEV:" + nLevels.Value);

            // om filen redan finns
            if (replace == 1) a.Add("/XO");
            else if (replace == 2) { a.Add("/IS"); a.Add("/IT"); }
            else if (replace == 3) { a.Add("/XC"); a.Add("/XN"); a.Add("/XO"); }

            if (tBackup.Checked && admin) a.Add(tRestart.Checked ? "/ZB" : "/B");
            else if (tRestart.Checked) a.Add("/Z");
            if (tUnbuf.Checked) a.Add("/J");
            if (tOwner.Checked && admin) a.Add("/COPYALL");
            else a.Add(tSec.Checked ? "/COPY:DATS" : "/COPY:DAT");
            if (tDirTime.Checked) a.Add("/DCOPY:DAT");
            if (tJunction.Checked) a.Add("/XJ");
            if (tSymlink.Checked) a.Add("/SL");
            if (tHidden.Checked) a.Add("/XA:SH");
            if (nIpg.Value > 0) a.Add("/IPG:" + nIpg.Value); else a.Add("/MT:" + nThreads.Value);
            a.Add("/R:" + nRetry.Value); a.Add("/W:" + nWait.Value);
            if (nMaxAge.Value > 0) a.Add("/MAXAGE:" + nMaxAge.Value);
            if (nMinAge.Value > 0) a.Add("/MINAGE:" + nMinAge.Value);
            if (nMinSize.Value > 0) a.Add("/MIN:" + ((long)nMinSize.Value * 1048576));
            if (nMaxSize.Value > 0) a.Add("/MAX:" + ((long)nMaxSize.Value * 1048576));
            List<string> xf = Words(fExFiles.Text);
            if (tTree.Checked) xf = new List<string> { "*" };
            if (xf.Count > 0) { a.Add("/XF"); a.AddRange(xf); }
            List<string> xd = Words(fExDirs.Text);
            if (xd.Count > 0) { a.Add("/XD"); a.AddRange(xd); }
            if (tMonitor.Checked && !countOnly && !tTest.Checked) { a.Add("/MON:1"); a.Add("/MOT:1"); }
            if (countOnly || tTest.Checked) a.Add("/L");
            a.Add("/BYTES"); a.Add("/NP"); a.Add("/NDL"); a.Add("/FP");
            if (countOnly) { a.Add("/NFL"); a.Add("/NJH"); }
            if (logFile != null) { a.Add("/UNILOG:" + logFile); a.Add("/TEE"); }
            return a;
        }

        static string Join(List<string> a)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string s in a) { if (sb.Length > 0) sb.Append(' '); sb.Append(Quote(s)); }
            return sb.ToString();
        }

        void Refresh_()
        {
            if (!IsHandleCreated) return;
            cmd.Text = "robocopy " + Join(BuildArgs(false, null));
            copyCmd.Text = "Kopiera";
            srcInfo.Text = DriveText(src.Text, true);
            dstInfo.Text = DriveText(dst.Text, false);
            whereCard.Note = mode == 1 ? "Spegla raderar extra filer i målet" : mode == 2 ? "Flytta tar bort filerna i källan" : null;
            whereCard.Invalidate();
            if (phase == "") startBtn.Text = tTest.Checked ? "▶  Testkör" : tMonitor.Checked ? "▶  Starta bevakning" : "▶  Starta";
        }

        string DriveText(string path, bool isSrc)
        {
            string p = Clean(path);
            if (p == "") return isSrc ? "Tips: dra en mapp hit, eller tryck Bläddra." : "";
            try
            {
                if (isSrc && !Directory.Exists(p)) return "⚠ Mappen finns inte";
                string root = Path.GetPathRoot(p);
                if (root != null && root.StartsWith("\\\\")) return "Nätverksmapp · " + root;
                if (root != null)
                {
                    DriveInfo d = new DriveInfo(root);
                    if (d.IsReady)
                        return (isSrc ? "" : Directory.Exists(p) ? "Finns · " : "Skapas · ") + d.Name.TrimEnd('\\') + " " +
                            (d.VolumeLabel == "" ? "" : "(" + d.VolumeLabel + ") ") + Theme.Human(d.AvailableFreeSpace) + " ledigt av " + Theme.Human(d.TotalSize) +
                            " · " + d.DriveFormat;
                }
            }
            catch (Exception) { }
            return "";
        }

        void Pick(XhuInput box)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = box == src ? "Välj mappen du vill kopiera från" : "Välj mappen du vill kopiera till";
                d.ShowNewFolderButton = true;
                string cur = Clean(box.Text);
                if (cur != "" && Directory.Exists(cur)) d.SelectedPath = cur;
                if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.SelectedPath;
            }
        }

        void DropOn(XhuInput box, DragEventArgs e)
        {
            string[] f = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (f == null || f.Length == 0) return;
            string p = f[0];
            if (!Directory.Exists(p)) p = Path.GetDirectoryName(p);
            box.Text = p;
        }

        // ============================================================ profiler

        Dictionary<string, string> Snapshot()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            d["src"] = src.Text; d["dst"] = dst.Text;
            d["mode"] = mode.ToString(); d["replace"] = replace.ToString();
            foreach (KeyValuePair<string, Control> kv in Settable())
            {
                if (kv.Value is XhuToggle) d[kv.Key] = ((XhuToggle)kv.Value).Checked ? "1" : "0";
                else if (kv.Value is XhuNumber) d[kv.Key] = ((XhuNumber)kv.Value).Value.ToString();
                else if (kv.Value is XhuInput) d[kv.Key] = kv.Value.Text;
            }
            return d;
        }

        Dictionary<string, Control> Settable()
        {
            Dictionary<string, Control> m = new Dictionary<string, Control>();
            m["backup"] = tBackup; m["restart"] = tRestart; m["unbuf"] = tUnbuf; m["threads"] = nThreads; m["retry"] = nRetry; m["wait"] = nWait; m["ipg"] = nIpg;
            m["empty"] = tEmpty; m["sec"] = tSec; m["owner"] = tOwner; m["dirtime"] = tDirTime; m["junction"] = tJunction; m["symlink"] = tSymlink;
            m["hidden"] = tHidden; m["tree"] = tTree; m["levels"] = nLevels;
            m["include"] = fInclude; m["exfiles"] = fExFiles; m["exdirs"] = fExDirs; m["maxage"] = nMaxAge; m["minage"] = nMinAge; m["minsize"] = nMinSize; m["maxsize"] = nMaxSize;
            m["open"] = tOpen; m["sound"] = tSound; m["monitor"] = tMonitor;
            return m;
        }

        void Apply(Dictionary<string, string> d)
        {
            string v;
            if (d.TryGetValue("src", out v)) src.Text = v;
            if (d.TryGetValue("dst", out v)) dst.Text = v;
            int i;
            if (d.TryGetValue("mode", out v) && int.TryParse(v, out i)) SetMode(Math.Max(0, Math.Min(2, i)));
            if (d.TryGetValue("replace", out v) && int.TryParse(v, out i)) SetReplace(Math.Max(0, Math.Min(3, i)));
            foreach (KeyValuePair<string, Control> kv in Settable())
            {
                if (!d.TryGetValue(kv.Key, out v)) continue;
                if (kv.Value is XhuToggle) { XhuToggle t = (XhuToggle)kv.Value; if (t.Enabled) t.Checked = v == "1"; }
                else if (kv.Value is XhuNumber && int.TryParse(v, out i)) ((XhuNumber)kv.Value).Set(i);
                else if (kv.Value is XhuInput) kv.Value.Text = v;
            }
            Refresh_();
        }

        void SaveSettings(string file)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, string> kv in Snapshot())
                    sb.Append(kv.Key).Append('=').Append((kv.Value ?? "").Replace("\r", " ").Replace("\n", " ")).Append("\r\n");
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        void LoadSettings(string file, bool first)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            try
            {
                if (File.Exists(file))
                    foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0) d[line.Substring(0, eq)] = line.Substring(eq + 1);
                    }
            }
            catch (Exception) { }
            if (first && d.Count == 0)
            {
                fExFiles.Text = "pagefile.sys hiberfil.sys swapfile.sys DumpStack.log.tmp";
                fExDirs.Text = "\"$Recycle.Bin\" \"System Volume Information\"";
                if (Directory.Exists("C:\\Windows.old")) src.Text = "C:\\Windows.old";
            }
            Apply(d);
        }

        void BuildProfileMenu()
        {
            profileMenu.Items.Clear();
            string[] files = new string[0];
            try { if (Directory.Exists(ProfileDir)) files = Directory.GetFiles(ProfileDir, "*.txt"); } catch (Exception) { }
            Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
            if (files.Length == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("Inga sparade profiler än");
                none.Enabled = false; none.ForeColor = Theme.Muted;
                profileMenu.Items.Add(none);
            }
            ToolStripMenuItem del = new ToolStripMenuItem("Ta bort profil");
            del.ForeColor = Theme.Text;
            foreach (string f in files)
            {
                string file = f, name = Path.GetFileNameWithoutExtension(f);
                ToolStripMenuItem it = new ToolStripMenuItem("●  " + name);
                it.ForeColor = Theme.Text;
                it.Click += delegate { LoadSettings(file, false); status.Text = "Profilen " + name + " är vald"; };
                profileMenu.Items.Add(it);
                ToolStripMenuItem d = new ToolStripMenuItem(name);
                d.ForeColor = Theme.Text;
                d.Click += delegate
                {
                    if (XhuDialog.Confirm(this, "Ta bort profilen " + name + "?", "Bara profilen tas bort, inga filer.", "Ta bort"))
                        try { File.Delete(file); } catch (Exception) { }
                };
                del.DropDownItems.Add(d);
            }
            profileMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem save = new ToolStripMenuItem("Spara som profil …");
            save.ForeColor = Theme.Lime;
            save.Click += delegate { SaveProfile(); };
            profileMenu.Items.Add(save);
            if (files.Length > 0) { del.DropDown.BackColor = Theme.Raised; profileMenu.Items.Add(del); }
            ToolStripMenuItem reset = new ToolStripMenuItem("Återställ alla inställningar");
            reset.ForeColor = Theme.Text;
            reset.Click += delegate
            {
                if (!XhuDialog.Confirm(this, "Återställ alla inställningar?", "Källa och mål behålls.", "Återställ")) return;
                string s = src.Text, d = dst.Text;
                Apply(Defaults());
                src.Text = s; dst.Text = d;
            };
            profileMenu.Items.Add(reset);
        }

        Dictionary<string, string> Defaults()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            d["mode"] = "0"; d["replace"] = "0";
            d["backup"] = admin ? "1" : "0"; d["restart"] = "0"; d["unbuf"] = "0"; d["threads"] = "16"; d["retry"] = "1"; d["wait"] = "1"; d["ipg"] = "0";
            d["empty"] = "1"; d["sec"] = "0"; d["owner"] = "0"; d["dirtime"] = "1"; d["junction"] = "1"; d["symlink"] = "0"; d["hidden"] = "0"; d["tree"] = "0"; d["levels"] = "0";
            d["include"] = ""; d["exfiles"] = "pagefile.sys hiberfil.sys swapfile.sys DumpStack.log.tmp"; d["exdirs"] = "\"$Recycle.Bin\" \"System Volume Information\"";
            d["maxage"] = "0"; d["minage"] = "0"; d["minsize"] = "0"; d["maxsize"] = "0"; d["open"] = "0"; d["sound"] = "1"; d["monitor"] = "0";
            return d;
        }

        void SaveProfile()
        {
            string suggestion = "";
            string s = Clean(src.Text), d = Clean(dst.Text);
            if (s != "" && d != "") suggestion = (Path.GetFileName(s) == "" ? s.TrimEnd('\\', ':') : Path.GetFileName(s)) + " till " + (Path.GetFileName(d) == "" ? d.TrimEnd('\\', ':') : Path.GetFileName(d));
            using (XhuDialog dlg = new XhuDialog("Spara som profil", "Allt sparas: källa, mål, läge och alla inställningar.", false))
            {
                dlg.AddInput(suggestion);
                if (dlg.Ask(this, "Spara", "Avbryt") != DialogResult.Yes) return;
                string name = Regex.Replace(dlg.Input.Text.Trim(), "[\\\\/:*?\"<>|]", "_");
                if (name == "") return;
                SaveSettings(Path.Combine(ProfileDir, name + ".txt"));
                status.Text = "Profilen " + name + " är sparad";
            }
        }

        // ============================================================ köra

        void Lock(bool running)
        {
            foreach (Control c in new Control[] { src, dst, srcBtn, dstBtn, swapBtn, modeCopy, modeMirror, modeMove, repChanged, repNewer, repAlways, repNever, tTest, profilesBtn })
                c.Enabled = !running;
            foreach (Panel p in pages) p.Enabled = !running;
            startBtn.Enabled = !running;
            pauseBtn.Enabled = running;
            stopBtn.Enabled = running;
            pauseBtn.Text = "❚❚  Pausa";
        }

        void ResetProgress()
        {
            status.Text = "Redo"; status.ForeColor = Theme.Text;
            detail.Text = "Välj källa och mål, och tryck Starta.";
            percent.Text = "";
            bar.Color_ = Theme.Lime; bar.Set(0);
            foreach (StatBox s in new[] { sFiles, sData, sSpeed, sEta, sTime, sErr }) { s.Value = "–"; s.Accent = Theme.Text; }
            current.Text = "";
            graph.Clear();
            Lock(false);
        }

        void Start()
        {
            string s = Clean(src.Text), d = Clean(dst.Text);
            if (s == "" || d == "") { XhuDialog.Info(this, "Välj källa och mål", "Båda behövs innan du kan starta."); return; }
            if (!Directory.Exists(s)) { XhuDialog.Info(this, "Källan finns inte", s); return; }
            string fs, fd;
            try { fs = Path.GetFullPath(s).TrimEnd('\\') + "\\"; fd = Path.GetFullPath(d).TrimEnd('\\') + "\\"; }
            catch (Exception ex) { XhuDialog.Info(this, "Sökvägen går inte att använda", ex.Message); return; }
            if (string.Equals(fs, fd, StringComparison.OrdinalIgnoreCase)) { XhuDialog.Info(this, "Källa och mål är samma mapp", "Välj ett annat mål."); return; }
            if (fd.StartsWith(fs, StringComparison.OrdinalIgnoreCase))
            { XhuDialog.Info(this, "Målet ligger inuti källan", "Då skulle den kopiera in i sig själv. Välj ett mål utanför källan."); return; }
            if (!tTest.Checked)
            {
                if (mode == 1 && Directory.Exists(d) &&
                    !XhuDialog.Confirm(this, "Spegla raderar i målet", "Allt i\n" + d + "\nsom inte finns i källan kommer att raderas.\n\nTips: gör en testkörning först om du är osäker.", "Spegla")) return;
                if (mode == 2 &&
                    !XhuDialog.Confirm(this, "Flytta tar bort i källan", "Filerna i\n" + s + "\ntas bort när de är kopierade.", "Flytta")) return;
                if (replace == 2 &&
                    !XhuDialog.Confirm(this, "Ersätt alltid", "Alla filer som redan finns i målet skrivs över, även nyare.", "Fortsätt")) return;
            }
            SaveSettings(LastFile);
            allLines.Clear(); errLines.Clear(); log.Clear(); shown = 0;
            AddLine("XHU Robocopy " + Version + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            AddLine(cmd.Text);
            AddLine("");
            ResetProgress();
            Lock(true);
            cancelled = false; paused = false; pausedFor = TimeSpan.Zero;
            totalBytes = totalFiles = doneBytes = doneFiles = lastBytes = 0;
            started = lastSample = DateTime.Now;
            status.Text = "Räknar filer …";
            detail.Text = "Går igenom källan för att kunna visa hur långt det är kvar.";
            bar.Set(-1);
            if (tTest.Checked || tMonitor.Checked) { phase = "copy"; Run(false); }
            else { phase = "count"; Run(true); }
            tick.Start();
        }

        void Run(bool countOnly)
        {
            Directory.CreateDirectory(dataDir);
            logPath = Path.Combine(dataDir, "robocopy-" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + (countOnly ? "-raknar" : "") + ".log");
            logPos = 0; partial = ""; rows.Clear();
            ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "robocopy.exe"), Join(BuildArgs(countOnly, logPath)));
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;    // läses inte – loggfilen (UTF-16) ger rätt å, ä och ö
            try
            {
                proc = Process.Start(psi);
                proc.OutputDataReceived += delegate { };
                proc.BeginOutputReadLine();
            }
            catch (Exception ex)
            {
                tick.Stop(); phase = "";
                XhuDialog.Info(this, "Kunde inte starta robocopy", ex.Message);
                ResetProgress();
            }
        }

        static readonly Regex RxFile = new Regex(@"\t\s*(\d+)\t((?:[A-Za-z]:\\|\\\\).*)$");
        static readonly Regex RxRow = new Regex(@"^\s*[^\d:]{2,30}:\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s*$");
        static readonly Regex RxErr = new Regex(@"\(0x[0-9A-Fa-f]{8}\)");

        List<string> ReadNew()
        {
            List<string> lines = new List<string>();
            if (logPath == null || !File.Exists(logPath)) return lines;
            try
            {
                using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length <= logPos) return lines;
                    fs.Position = logPos;
                    long len = Math.Min(fs.Length - logPos, 8 * 1024 * 1024);
                    byte[] buf = new byte[len];
                    int n = fs.Read(buf, 0, buf.Length);
                    n -= n % 2;
                    logPos += n;
                    string text = partial + Encoding.Unicode.GetString(buf, 0, n);
                    text = text.TrimStart('\uFEFF');
                    string[] parts = text.Split('\n');
                    partial = parts[parts.Length - 1];
                    for (int i = 0; i < parts.Length - 1; i++) lines.Add(parts[i].TrimEnd('\r'));
                }
            }
            catch (Exception) { }
            return lines;
        }

        void HandleLines(List<string> lines)
        {
            foreach (string l in lines)
            {
                Match m = RxRow.Match(l);
                if (m.Success)
                {
                    long[] r = new long[6];
                    for (int i = 0; i < 6; i++) r[i] = long.Parse(m.Groups[i + 1].Value);
                    rows.Add(r);
                }
                if (phase != "copy") continue;
                Match f = RxFile.Match(l);
                if (f.Success) { doneFiles++; doneBytes += long.Parse(f.Groups[1].Value); current.Text = f.Groups[2].Value.Trim(); }
                if (RxErr.IsMatch(l)) { errLines.Add(Pretty(l).Trim()); sErr.Value = errLines.Count.ToString(); sErr.Accent = Theme.Red; }
                AddLine(l);
            }
        }

        static string Pretty(string l)
        {
            Match f = RxFile.Match(l);
            if (!f.Success) return l.Replace('\t', ' ').TrimEnd();
            string kind = l.Substring(0, f.Index).Trim();
            if (kind.Length > 14) kind = kind.Substring(0, 14);
            return kind.PadRight(14) + Theme.Human(long.Parse(f.Groups[1].Value)).PadLeft(9) + "   " + f.Groups[2].Value.Trim();
        }

        void AddLine(string l)
        {
            l = Pretty(l);
            allLines.Add(l);
            if (allLines.Count > 20000) allLines.RemoveRange(0, 5000);
            if (logTabs.Index == 0 || RxErr.IsMatch(l))
            {
                log.SelectionStart = log.TextLength;
                log.SelectionColor = RxErr.IsMatch(l) ? Theme.Red : l.StartsWith("robocopy ") ? Theme.Lime : Color.FromArgb(190, 190, 190);
                log.AppendText(l + "\n");
                if (++shown > 6000) { log.Select(0, log.GetFirstCharIndexFromLine(2000)); log.ReadOnly = false; log.SelectedText = ""; log.ReadOnly = true; shown -= 2000; }
                log.SelectionStart = log.TextLength;
                log.ScrollToCaret();
            }
        }

        void RedrawLog()
        {
            log.Clear();
            shown = 0;
            List<string> src_ = logTabs.Index == 0 ? allLines : errLines;
            int from = Math.Max(0, src_.Count - 4000);
            StringBuilder sb = new StringBuilder();
            for (int i = from; i < src_.Count; i++) sb.Append(src_[i]).Append('\n');
            log.Text = src_.Count == 0 && logTabs.Index == 1 ? "Inga fel än 👍\n" : sb.ToString();
            log.SelectionStart = log.TextLength;
            log.ScrollToCaret();
        }

        void Tick()
        {
            HandleLines(ReadNew());
            if (proc != null && proc.HasExited)
            {
                System.Threading.Thread.Sleep(120);
                HandleLines(ReadNew());
                if (partial != "") { HandleLines(new List<string> { partial }); partial = ""; }
                int code = proc.ExitCode;
                proc.Dispose(); proc = null;
                if (phase == "count" && !cancelled)
                {
                    if (rows.Count >= 3) { totalFiles = rows[1][1]; totalBytes = rows[2][1]; }
                    AddLine("Att kopiera: " + totalFiles + " filer, " + Theme.Human(totalBytes) + (rows.Count >= 2 ? " · " + rows[1][2] + " är redan likadana" : ""));
                    AddLine("");
                    phase = "copy";
                    doneBytes = doneFiles = lastBytes = 0;
                    started = lastSample = DateTime.Now; pausedFor = TimeSpan.Zero;
                    if (totalFiles == 0 && mode != 1) { phase = "copy"; }
                    Run(false);
                }
                else Finish(code);
                return;
            }
            ShowProgress();
        }

        void ShowProgress()
        {
            if (phase == "count") { bar.Set(-1); return; }
            if (paused) return;
            TimeSpan el = DateTime.Now - started - pausedFor;
            sTime.Value = Theme.Time(el);
            if ((DateTime.Now - lastSample).TotalSeconds >= 1)
            {
                double dt = (DateTime.Now - lastSample).TotalSeconds;
                graph.Add((doneBytes - lastBytes) / dt);
                lastBytes = doneBytes; lastSample = DateTime.Now;
            }
            double speed = el.TotalSeconds > 1 ? doneBytes / el.TotalSeconds : 0;
            sSpeed.Value = Theme.Human(speed) + "/s";
            if (tMonitor.Checked && !tTest.Checked)
            {
                status.Text = "Bevakar källan"; detail.Text = "Kopierar nya ändringar varje minut. Tryck Stoppa för att sluta.";
                bar.Set(-1); percent.Text = "";
                sFiles.Value = doneFiles.ToString("N0"); sData.Value = Theme.Human(doneBytes); sEta.Value = "∞";
                return;
            }
            double frac = totalBytes > 0 ? Math.Min(1, (double)doneBytes / totalBytes) : totalFiles > 0 ? Math.Min(1, (double)doneFiles / totalFiles) : (tTest.Checked ? -1 : 0);
            bar.Set(frac);
            percent.Text = frac >= 0 ? ((int)(frac * 100)).ToString() + " %" : "";
            status.Text = tTest.Checked ? "Testkör …" : mode == 2 ? "Flyttar …" : mode == 1 ? "Speglar …" : "Kopierar …";
            detail.Text = Clean(src.Text) + "  →  " + Clean(dst.Text);
            sFiles.Value = totalFiles > 0 ? doneFiles.ToString("N0") + " / " + totalFiles.ToString("N0") : doneFiles.ToString("N0");
            sData.Value = totalBytes > 0 ? Theme.Human(doneBytes) + " / " + Theme.Human(totalBytes) : Theme.Human(doneBytes);
            sEta.Value = speed > 0 && totalBytes > doneBytes ? Theme.Time(TimeSpan.FromSeconds((totalBytes - doneBytes) / speed)) : "–";
            Text = frac >= 0 && !tTest.Checked ? ((int)(frac * 100)) + " % · XHU Robocopy" : "XHU Robocopy";
        }

        void Finish(int code)
        {
            tick.Stop();
            phase = "";
            Lock(false);
            Text = "XHU Robocopy";
            TimeSpan el = DateTime.Now - started - pausedFor;
            long[] files = rows.Count >= 2 ? rows[1] : null;
            long[] bytes = rows.Count >= 3 ? rows[2] : null;
            sTime.Value = Theme.Time(el);
            sEta.Value = "–";
            current.Text = "";
            if (files != null)
            {
                sFiles.Value = files[1].ToString("N0") + (files[2] > 0 ? " · " + files[2].ToString("N0") + " likadana" : "");
                sErr.Value = files[4].ToString("N0"); sErr.Accent = files[4] > 0 ? Theme.Red : Theme.Lime;
            }
            if (bytes != null) sData.Value = Theme.Human(bytes[1]);
            if (bytes != null && el.TotalSeconds > 0.5) sSpeed.Value = Theme.Human(bytes[1] / el.TotalSeconds) + "/s";

            if (cancelled)
            {
                status.Text = "Stoppad"; status.ForeColor = Theme.Amber;
                detail.Text = "Det som hann kopieras ligger kvar. Tryck Starta så fortsätter den där den var.";
                bar.Color_ = Theme.Amber; bar.Set(totalBytes > 0 ? (double)doneBytes / totalBytes : 0);
            }
            else if (code >= 8)
            {
                status.Text = "Klart, men vissa filer gick inte"; status.ForeColor = Theme.Red;
                detail.Text = "Se fliken Bara fel i loggen. Låsta systemfiler går ofta inte att kopiera och behövs sällan.";
                bar.Color_ = Theme.Red; bar.Set(1); percent.Text = "!";
                percent.ForeColor = Theme.Red;
            }
            else
            {
                status.ForeColor = Theme.Lime;
                status.Text = tTest.Checked ? "Testkörningen är klar" : code == 0 ? "Allt var redan kopierat" : "Klart ✔";
                detail.Text = tTest.Checked ? "Ingenting kopierades. Loggen visar vad som skulle ha hänt." :
                    (code & 2) != 0 && mode != 1 ? "Klart. Det finns extra filer i målet som inte finns i källan (de lämnades kvar)." :
                    (code & 4) != 0 ? "Klart. Vissa filer skilde sig åt och behölls som de var." : "Allt gick bra.";
                bar.Color_ = Theme.Lime; bar.Set(1); percent.Text = "100 %"; percent.ForeColor = Theme.Lime;
            }
            AddLine("");
            AddLine("Klar med kod " + code + " (" + CodeText(code) + "). Hela loggen: " + logPath);
            if (logTabs.Index == 1) RedrawLog();
            if (!cancelled)
            {
                if (tSound.Checked) System.Media.SystemSounds.Asterisk.Play();
                if (tOpen.Checked && !tTest.Checked) { string p = Clean(dst.Text); if (Directory.Exists(p)) Process.Start("explorer.exe", Quote(p)); }
                FlashWindow();
                if (tShutdown.Checked && !tTest.Checked && code < 8) Shutdown();
            }
            percent.ForeColor = status.ForeColor == Theme.Amber ? Theme.Amber : percent.ForeColor;
        }

        static string CodeText(int code)
        {
            if (code == 0) return "inget behövde kopieras";
            if (code >= 16) return "allvarligt fel – inget kopierades";
            List<string> p = new List<string>();
            if ((code & 1) != 0) p.Add("filer kopierades");
            if ((code & 2) != 0) p.Add("extra filer i målet");
            if ((code & 4) != 0) p.Add("vissa filer skilde sig åt");
            if ((code & 8) != 0) p.Add("vissa filer gick inte att kopiera");
            return string.Join(", ", p.ToArray());
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
        void FlashWindow()
        {
            if (Form.ActiveForm == this) return;
            FLASHWINFO f = new FLASHWINFO();
            f.cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)); f.hwnd = Handle; f.dwFlags = 3 | 12; f.uCount = 5;
            try { FlashWindowEx(ref f); } catch (Exception) { }
        }

        void Shutdown()
        {
            try { Process.Start("shutdown.exe", "/s /t 60 /c \"XHU Robocopy är klar. Datorn stängs av om 60 sekunder.\""); } catch (Exception) { return; }
            using (XhuDialog d = new XhuDialog("Datorn stängs av om 60 sekunder", "Kopieringen är klar.", true))
                if (d.Ask(this, "Avbryt avstängningen", null) == DialogResult.Yes)
                    try { Process.Start("shutdown.exe", "/a"); } catch (Exception) { }
        }

        void TogglePause()
        {
            if (proc == null || proc.HasExited) return;
            try
            {
                if (!paused) { NtSuspendProcess(proc.Handle); paused = true; pausedAt = DateTime.Now; pauseBtn.Text = "▶  Fortsätt"; status.Text = "Pausad"; status.ForeColor = Theme.Amber; }
                else { NtResumeProcess(proc.Handle); paused = false; pausedFor += DateTime.Now - pausedAt; pauseBtn.Text = "❚❚  Pausa"; status.ForeColor = Theme.Text; }
            }
            catch (Exception) { }
        }

        void Stop()
        {
            if (proc == null || proc.HasExited) return;
            cancelled = true;
            try { if (paused) NtResumeProcess(proc.Handle); proc.Kill(); } catch (Exception) { }
        }

        void OnClosing_(object s, FormClosingEventArgs e)
        {
            if (proc != null && !proc.HasExited)
            {
                if (!XhuDialog.Confirm(this, "Kopieringen pågår", "Vill du stoppa den och stänga?", "Stoppa och stäng")) { e.Cancel = true; return; }
                Stop();
            }
            SaveSettings(LastFile);
        }

        public void ShowDemo()
        {
            src.Text = "C:\\Windows.old"; dst.Text = "E:\\Backup GT72";
            srcInfo.Text = "C: (Windows) 412 GB ledigt av 931 GB · NTFS"; dstInfo.Text = "Skapas · E: (Samsung T7) 1.4 TB ledigt av 1.8 TB · exFAT";
            Lock(true); tick.Stop();
            status.Text = "Kopierar …"; detail.Text = "C:\\Windows.old  →  E:\\Backup GT72";
            percent.Text = "62 %"; bar.Set(0.62);
            sFiles.Value = "48 213 / 77 904"; sData.Value = "21.4 GB / 34.5 GB"; sSpeed.Value = "186 MB/s";
            sEta.Value = "1 min 12 s"; sTime.Value = "1 min 58 s"; sErr.Value = "2"; sErr.Accent = Theme.Red;
            current.Text = "C:\\Windows.old\\Users\\Joachim\\Pictures\\Tävling 2026\\IMG_4411.JPG";
            Random r = new Random(4);
            for (int i = 0; i < 118; i++) graph.Add(1.5e8 + 6e7 * Math.Sin(i / 7.0) + r.Next(0, 40000000));
            string[] demo = {
                "\t    Ny fil  \t\t    482113\tC:\\Windows.old\\Users\\Joachim\\Documents\\Träningsprogram.xlsx",
                "\t    Ny fil  \t\t   3312004\tC:\\Windows.old\\Users\\Joachim\\Pictures\\IMG_4409.JPG",
                "\t    Ny fil  \t\t   2981117\tC:\\Windows.old\\Users\\Joachim\\Pictures\\IMG_4410.JPG",
                "2026/12/28 21:14:02 FEL 5 (0x00000005) Filen kopieras C:\\Windows.old\\Windows\\System32\\config\\SAM",
                "\t    Ny fil  \t\t   3510092\tC:\\Windows.old\\Users\\Joachim\\Pictures\\Tävling 2026\\IMG_4411.JPG" };
            AddLine("XHU Robocopy " + Version + " · 2026-12-28 21:12"); AddLine(cmd.Text); AddLine("");
            foreach (string l in demo) { AddLine(l); if (RxErr.IsMatch(l)) errLines.Add(Pretty(l)); }
        }

        public void ShowTab(int i)
        {
            tabs.Pick(i);
            left.AutoScrollPosition = new Point(0, 10000);
            DoLayout();
        }

        void RestartAsAdmin()
        {
            if (proc != null) return;
            SaveSettings(LastFile);
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                Close();
            }
            catch (Exception) { /* användaren sa nej */ }
        }
    }

    // Visningsläge för skärmbilder: XHU-Robocopy.exe --demo

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f;
            MainForm f = new MainForm();
            if (Array.IndexOf(args, "--demo") >= 0) f.Shown += delegate { f.ShowDemo(); };
            int t = Array.IndexOf(args, "--tab");
            if (t >= 0 && t + 1 < args.Length) { int n = int.Parse(args[t + 1]); f.Shown += delegate { f.ShowTab(n); }; }
            Application.Run(f);
        }
    }
}
