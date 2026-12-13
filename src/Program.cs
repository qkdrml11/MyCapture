using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("내캡처")]
[assembly: System.Reflection.AssemblyProduct("내캡처")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]

namespace MyCapture
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;

        public static void MakeDpiAware()
        {
            try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return; } catch { }
            try { SetProcessDPIAware(); } catch { }
        }
    }

    static class Settings
    {
        const string Key = @"Software\MyCapture";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static object Get(string name, object def)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k == null ? def : (k.GetValue(name) ?? def);
        }
        static void Set(string name, object v)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Key)) k.SetValue(name, v);
        }

        public static string SaveDir
        {
            get
            {
                var def = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "내캡처");
                return (string)Get("SaveDir", def);
            }
            set { Set("SaveDir", value); }
        }
        public static bool AutoSave
        {
            get { return (int)Get("AutoSave", 1) != 0; }
            set { Set("AutoSave", value ? 1 : 0); }
        }
        public static bool FirstRunDone
        {
            get { return (int)Get("FirstRunDone", 0) != 0; }
            set { Set("FirstRunDone", value ? 1 : 0); }
        }
        static string RunValue { get { return "\"" + Application.ExecutablePath + "\" /startup"; } }

        // 자동 실행은 작업 스케줄러(로그온 시)로 등록한다. 시작프로그램(Run)은 앞 프로그램들이
        // 끝날 때까지 순서를 기다려서 1분 넘게 늦어질 수 있음. 작업 등록이 막힌 PC에서만 Run을 쓴다.
        const string TaskName = "MyCapture";
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        static readonly byte[] Enabled = { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        static bool Schtasks(string args)
        {
            try
            {
                var exe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                using (var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }))
                    return p.WaitForExit(10000) && p.ExitCode == 0;
            }
            catch { return false; }
        }

        static bool TaskExists() { return Schtasks("/Query /TN " + TaskName); }

        static bool CreateTask()
        {
            string user = System.Security.SecurityElement.Escape(System.Security.Principal.WindowsIdentity.GetCurrent().Name);
            string exe = System.Security.SecurityElement.Escape(Application.ExecutablePath);
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<Triggers><LogonTrigger><UserId>" + user + "</UserId></LogonTrigger></Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + exe + "</Command><Arguments>/startup</Arguments></Exec></Actions></Task>";
            string tmp = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
                return Schtasks("/Create /F /TN " + TaskName + " /XML \"" + tmp + "\"");
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        static bool RunEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                if (k == null || k.GetValue("MyCapture") == null) return false;
            using (var a = Registry.CurrentUser.OpenSubKey(ApprovedKey))
            {
                var b = a == null ? null : a.GetValue("MyCapture") as byte[];
                return b == null || b.Length == 0 || (b[0] & 1) == 0; // 홀수면 작업관리자에서 끈 상태
            }
        }

        static void SetRun(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            using (var a = Registry.CurrentUser.CreateSubKey(ApprovedKey))
            {
                if (on) { k.SetValue("MyCapture", RunValue); a.SetValue("MyCapture", Enabled, RegistryValueKind.Binary); }
                else { k.DeleteValue("MyCapture", false); a.DeleteValue("MyCapture", false); }
            }
        }

        public static bool StartWithWindows
        {
            get { return RunEnabled() || TaskExists(); }
            set
            {
                if (value)
                {
                    bool task = CreateTask();
                    Set("TaskPath", task ? Application.ExecutablePath : "");
                    SetRun(!task);
                }
                else
                {
                    if (TaskExists()) Schtasks("/Delete /F /TN " + TaskName);
                    SetRun(false);
                }
            }
        }

        // 예전 버전(Run 방식)에서 넘어왔거나 프로그램 위치를 옮겼으면 다시 등록
        public static void FixStartupPath()
        {
            bool task = TaskExists();
            if (RunEnabled() || (task && (string)Get("TaskPath", "") != Application.ExecutablePath)) StartWithWindows = true;
        }
    }
    // ───────────── 영역 선택 오버레이 ─────────────
    class Overlay : Form
    {
        readonly Bitmap shot, dim;
        readonly Rectangle vs;
        Point start, cur;
        bool dragging;
        Rectangle lastPaint = Rectangle.Empty;
        public Rectangle Result = Rectangle.Empty; // 화면(가상) 좌표 기준 X, 비트맵 기준 좌표

        public Overlay(Bitmap shot, Rectangle vs)
        {
            this.shot = shot; this.vs = vs;
            dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(dim))
            {
                g.DrawImageUnscaled(shot, 0, 0);
                using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, 0, 0, dim.Width, dim.Height);
            }
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = vs;
            TopMost = true;
            ShowInTaskbar = false;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            cur = PointToClient(Cursor.Position);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = vs; // DPI 보정 방지용 재지정
            Activate(); Native.SetForegroundWindow(Handle);
        }

        Rectangle Sel()
        {
            int x1 = Math.Min(start.X, cur.X), y1 = Math.Min(start.Y, cur.Y);
            int x2 = Math.Max(start.X, cur.X), y2 = Math.Max(start.Y, cur.Y);
            return Rectangle.FromLTRB(x1, y1, x2 + 1, y2 + 1);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {   // 엔터/스페이스: 커서가 있는 모니터 전체
                var scr = Screen.FromPoint(Cursor.Position).Bounds;
                Result = new Rectangle(scr.X - vs.X, scr.Y - vs.Y, scr.Width, scr.Height);
                DialogResult = DialogResult.OK; Close();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; Close(); return; }
            if (e.Button != MouseButtons.Left) return;
            dragging = true; start = cur = e.Location;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            cur = e.Location;
            var r = Dirty();
            Invalidate(Rectangle.Union(r, lastPaint));
            lastPaint = r;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false; cur = e.Location;
            var r = Sel();
            if (r.Width < 4 || r.Height < 4) { Invalidate(); return; } // 너무 작으면 무시 (클릭 실수)
            Result = r;
            DialogResult = DialogResult.OK; Close();
        }

        Rectangle Dirty()
        {
            // 십자선(드래그 전) 또는 선택 영역 + 크기 라벨이 그려질 부분
            if (!dragging) return ClientRectangle;
            var r = Sel(); r.Inflate(4, 4);
            r = Rectangle.Union(r, LabelRect(Sel()));
            r.Inflate(2, 2);
            return r;
        }

        Rectangle LabelRect(Rectangle s)
        {
            var size = new Size(150, 26);
            int y = s.Top - size.Height - 6; if (y < 0) y = s.Top + 6;
            return new Rectangle(s.Left, y, size.Width, size.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var clip = e.ClipRectangle;
            g.DrawImage(dim, clip, clip, GraphicsUnit.Pixel);

            if (dragging)
            {
                var s = Sel();
                g.DrawImage(shot, s, s, GraphicsUnit.Pixel);
                using (var p = new Pen(Color.FromArgb(0, 174, 255), 1)) g.DrawRectangle(p, s.X, s.Y, s.Width - 1, s.Height - 1);
                // 모서리 점
                using (var b = new SolidBrush(Color.FromArgb(0, 174, 255)))
                    foreach (var pt in new[] { new Point(s.Left, s.Top), new Point(s.Right - 1, s.Top), new Point(s.Left, s.Bottom - 1), new Point(s.Right - 1, s.Bottom - 1) })
                        g.FillRectangle(b, pt.X - 3, pt.Y - 3, 6, 6);
                DrawLabel(g, LabelRect(s), s.Width + " × " + s.Height);
            }
            else
            {
                using (var p = new Pen(Color.FromArgb(160, 0, 174, 255), 1) { DashStyle = DashStyle.Dash })
                {
                    g.DrawLine(p, 0, cur.Y, Width, cur.Y);
                    g.DrawLine(p, cur.X, 0, cur.X, Height);
                }
                DrawLabel(g, new Rectangle(cur.X + 16, cur.Y + 16, 260, 26), "드래그해서 영역 선택 · ESC 취소");
            }
        }

        void DrawLabel(Graphics g, Rectangle r, string text)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var f = new Font("맑은 고딕", 9.5f))
            {
                var sz = g.MeasureString(text, f);
                var box = new Rectangle(r.X, r.Y, (int)sz.Width + 14, r.Height);
                using (var b = new SolidBrush(Color.FromArgb(220, 20, 20, 24))) g.FillRectangle(b, box);
                g.DrawString(text, f, Brushes.White, box.X + 7, box.Y + (box.Height - sz.Height) / 2);
            }
        }

        protected override void Dispose(bool disposing) { if (disposing) dim.Dispose(); base.Dispose(disposing); }
    }

    // ───────────── 캡처 후 미리보기 알림 ─────────────
    class Toast : Form
    {
        readonly string file;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 3500 };

        public Toast(Bitmap img, string file)
        {
            this.file = file;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(28, 28, 32);
            float scale = DeviceDpi / 96f;
            int w = (int)(300 * scale), thumbH = (int)(150 * scale), pad = (int)(10 * scale);

            var pic = new PictureBox
            {
                Image = (Bitmap)img.Clone(), SizeMode = PictureBoxSizeMode.Zoom,
                Bounds = new Rectangle(pad, pad, w - pad * 2, thumbH), BackColor = Color.FromArgb(40, 40, 46), Cursor = Cursors.Hand
            };
            var text = "복사됨  ·  " + img.Width + "×" + img.Height + (file != null ? "\n저장 폴더 열기" : "\n(자동 저장 꺼짐)");
            var font = new Font("맑은 고딕", 9f);
            // 글자 크기를 실제로 재서 칸 높이를 정한다 (배율 125%·150% 모니터에서 아랫줄 잘림 방지)
            int textH = TextRenderer.MeasureText(text, font, new Size(w - pad * 2, int.MaxValue), TextFormatFlags.WordBreak).Height + pad / 2;
            var lbl = new Label
            {
                Text = text, ForeColor = Color.Gainsboro, Font = font, AutoSize = false,
                Bounds = new Rectangle(pad, pad * 2 + thumbH, w - pad * 2, textH), Cursor = Cursors.Hand
            };
            Controls.Add(pic); Controls.Add(lbl);
            ClientSize = new Size(w, pad * 3 + thumbH + textH);
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Right - Width - pad * 2, wa.Bottom - Height - pad * 2);

            EventHandler open = (s, e) => { OpenFolder(); Close(); };
            pic.Click += open; lbl.Click += open; Click += open;
            timer.Tick += (s, e) => { if (!Bounds.Contains(Cursor.Position)) Close(); };
            timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        void OpenFolder()
        {
            if (file != null && File.Exists(file)) Process.Start("explorer.exe", "/select,\"" + file + "\"");
            else Process.Start("explorer.exe", "\"" + Settings.SaveDir + "\"");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Color.FromArgb(0, 174, 255))) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // ───────────── 트레이 + 단축키 ─────────────
    class App : Form
    {
        const int HK_REGION = 1, HK_PRTSC = 2, HK_FULL = 3;
        readonly NotifyIcon tray;
        bool busy;
        Toast lastToast;
        string hotkeyInfo;
        readonly ToolStripMenuItem startupItem;
        readonly bool quiet;

        public App(bool quiet)
        {
            this.quiet = quiet;
            ShowInTaskbar = false; WindowState = FormWindowState.Minimized; FormBorderStyle = FormBorderStyle.FixedToolWindow;
            Opacity = 0;

            var menu = new ContextMenuStrip();
            menu.Items.Add("영역 캡처", null, (s, e) => BeginInvoke(new Action(CaptureRegion))).Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add("전체 화면 캡처", null, (s, e) => BeginInvoke(new Action(CaptureFull)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("저장 폴더 열기", null, (s, e) => { Directory.CreateDirectory(Settings.SaveDir); Process.Start("explorer.exe", "\"" + Settings.SaveDir + "\""); });
            menu.Items.Add("저장 폴더 바꾸기...", null, (s, e) => ChangeFolder());
            var auto = new ToolStripMenuItem("파일로도 자동 저장") { Checked = Settings.AutoSave, CheckOnClick = true };
            auto.CheckedChanged += (s, e) => Settings.AutoSave = auto.Checked;
            menu.Items.Add(auto);
            startupItem = new ToolStripMenuItem("윈도우 시작할 때 실행") { Checked = Settings.StartWithWindows, CheckOnClick = true };
            startupItem.Click += (s, e) => { Settings.StartWithWindows = startupItem.Checked; startupItem.Checked = Settings.StartWithWindows; };
            menu.Items.Add(startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("종료", null, (s, e) => { tray.Visible = false; Application.Exit(); });

            tray = new NotifyIcon { Icon = MakeIcon(), Visible = true, ContextMenuStrip = menu, Text = "내캡처" };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) BeginInvoke(new Action(CaptureRegion)); };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Hide();
            var keys = new System.Collections.Generic.List<string>();
            if (Native.RegisterHotKey(Handle, HK_REGION, Native.MOD_CONTROL | Native.MOD_SHIFT | Native.MOD_NOREPEAT, (uint)Keys.C)) keys.Add("Ctrl+Shift+C 영역");
            if (Native.RegisterHotKey(Handle, HK_PRTSC, Native.MOD_NOREPEAT, (uint)Keys.PrintScreen)) keys.Add("PrtSc 영역");
            if (Native.RegisterHotKey(Handle, HK_FULL, Native.MOD_CONTROL | Native.MOD_SHIFT | Native.MOD_NOREPEAT, (uint)Keys.A)) keys.Add("Ctrl+Shift+A 전체");
            hotkeyInfo = keys.Count > 0 ? string.Join(", ", keys) : "단축키 등록 실패 (다른 프로그램이 사용 중)";
            tray.Text = Trim63("내캡처 - " + hotkeyInfo);

            Settings.FixStartupPath();
            if (!Settings.FirstRunDone)
            {
                Settings.FirstRunDone = true;
                if (!Settings.StartWithWindows)
                {
                    var ans = MessageBox.Show(
                        "내캡처를 설치해 주셔서 감사합니다!\n\n" +
                        "컴퓨터를 켤 때 내캡처가 자동으로 실행되게 할까요?\n" +
                        "(나중에 트레이 아이콘 오른쪽 클릭 → '윈도우 시작할 때 실행'에서 바꿀 수 있습니다)",
                        "내캡처", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1,
                        MessageBoxOptions.DefaultDesktopOnly);
                    if (ans == DialogResult.Yes) Settings.StartWithWindows = true;
                }
            }
            startupItem.Checked = Settings.StartWithWindows;

            // 컴퓨터 켤 때 자동 실행된 경우엔 알림 없이 조용히 대기
            if (!quiet)
                tray.ShowBalloonTip(3000, "내캡처 실행 중", hotkeyInfo + "\n트레이 아이콘 클릭해도 캡처됩니다.", ToolTipIcon.Info);
        }

        static string Trim63(string s) { return s.Length > 63 ? s.Substring(0, 63) : s; }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HK_FULL) CaptureFull(); else CaptureRegion();
                return;
            }
            base.WndProc(ref m);
        }

        static Bitmap Grab(out Rectangle vs)
        {
            vs = SystemInformation.VirtualScreen;
            var bmp = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(vs.X, vs.Y, 0, 0, vs.Size, CopyPixelOperation.SourceCopy);
            return bmp;
        }

        void CaptureRegion()
        {
            if (busy) return; busy = true;
            try
            {
                if (lastToast != null && !lastToast.IsDisposed) lastToast.Close();
                Rectangle vs;
                using (var shot = Grab(out vs))
                using (var ov = new Overlay(shot, vs))
                {
                    if (ov.ShowDialog() != DialogResult.OK || ov.Result.IsEmpty) return;
                    var r = Rectangle.Intersect(ov.Result, new Rectangle(0, 0, shot.Width, shot.Height));
                    if (r.Width < 1 || r.Height < 1) return;
                    using (var crop = shot.Clone(r, PixelFormat.Format32bppArgb)) Deliver(crop);
                }
            }
            catch (Exception ex) { tray.ShowBalloonTip(3000, "캡처 실패", ex.Message, ToolTipIcon.Error); }
            finally { busy = false; }
        }

        void CaptureFull()
        {
            if (busy) return; busy = true;
            try
            {
                var scr = Screen.FromPoint(Cursor.Position).Bounds;
                using (var bmp = new Bitmap(scr.Width, scr.Height, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(scr.Location, Point.Empty, scr.Size);
                    Deliver(bmp);
                }
            }
            catch (Exception ex) { tray.ShowBalloonTip(3000, "캡처 실패", ex.Message, ToolTipIcon.Error); }
            finally { busy = false; }
        }

        void Deliver(Bitmap img)
        {
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetImage(img); break; }
                catch (ExternalException) { Thread.Sleep(80); }
            }
            string file = null;
            if (Settings.AutoSave)
            {
                Directory.CreateDirectory(Settings.SaveDir);
                file = Path.Combine(Settings.SaveDir, "캡처_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                int n = 2;
                while (File.Exists(file)) file = Path.Combine(Settings.SaveDir, "캡처_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + (n++) + ".png");
                img.Save(file, ImageFormat.Png);
            }
            lastToast = new Toast(img, file);
            lastToast.Show();
        }

        void ChangeFolder()
        {
            using (var d = new FolderBrowserDialog { Description = "캡처를 저장할 폴더", SelectedPath = Settings.SaveDir })
                if (d.ShowDialog() == DialogResult.OK) Settings.SaveDir = d.SelectedPath;
        }

        static Icon MakeIcon()
        {
            using (var b = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var bg = new SolidBrush(Color.FromArgb(0, 140, 230))) g.FillEllipse(bg, 1, 1, 30, 30);
                    using (var p = new Pen(Color.White, 3f))
                    {
                        g.DrawLines(p, new[] { new Point(9, 13), new Point(9, 9), new Point(13, 9) });
                        g.DrawLines(p, new[] { new Point(19, 9), new Point(23, 9), new Point(23, 13) });
                        g.DrawLines(p, new[] { new Point(9, 19), new Point(9, 23), new Point(13, 23) });
                        g.DrawLines(p, new[] { new Point(19, 23), new Point(23, 23), new Point(23, 19) });
                    }
                }
                IntPtr h = b.GetHicon();
                var ico = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return ico;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Native.UnregisterHotKey(Handle, HK_REGION); Native.UnregisterHotKey(Handle, HK_PRTSC); Native.UnregisterHotKey(Handle, HK_FULL);
            tray.Dispose();
            base.OnFormClosed(e);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool quiet = Array.Exists(args, a => a.Equals("/startup", StringComparison.OrdinalIgnoreCase));
            bool created;
            using (var mtx = new Mutex(true, "MyCapture_SingleInstance", out created))
            {
                if (!created && quiet) return;
                if (!created) { MessageBox.Show("내캡처가 이미 실행 중입니다.\n작업표시줄 오른쪽 트레이 아이콘을 확인하세요.", "내캡처"); return; }
                Native.MakeDpiAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new App(quiet));
            }
        }
    }
}
