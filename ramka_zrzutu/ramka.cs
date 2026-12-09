// Ramka zrzutu: przezroczysta ramka na ekranie, zrzut obszaru pod nia (PNG + schowek).
// Kompilowane przez Add-Type w ramka.ps1 (C# 5, .NET Framework 4.x, bez instalacji).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace RamkaZrzutu
{
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X; public int Y; public POINT(int x, int y) { X = x; Y = y; } }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    public static class Win
    {
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr ChildWindowFromPointEx(IntPtr parent, POINT p, uint flags);
        [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

        const uint GW_HWNDNEXT = 2;
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;
        const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
        const uint CWP_SKIPINVISIBLE = 1, CWP_SKIPTRANSPARENT = 4;

        public static Rectangle ToRect(RECT r) { return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom); }

        public static string ClassOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(256);
            GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }

        static bool IsCloaked(IntPtr h)
        {
            int v;
            try { if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out v, 4) == 0) return v != 0; } catch { }
            return false;
        }

        // Widoczne granice okna (bez niewidocznych ramek do zmiany rozmiaru w Windows 10/11).
        public static Rectangle VisibleBounds(IntPtr h)
        {
            RECT r;
            try { if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) == 0) return ToRect(r); } catch { }
            GetWindowRect(h, out r);
            return ToRect(r);
        }

        static IntPtr DeepestChild(IntPtr top, Point pt)
        {
            IntPtr cur = top;
            for (int i = 0; i < 32; i++)
            {
                POINT cp = new POINT(pt.X, pt.Y);
                ScreenToClient(cur, ref cp);
                IntPtr c = ChildWindowFromPointEx(cur, cp, CWP_SKIPINVISIBLE | CWP_SKIPTRANSPARENT);
                if (c == IntPtr.Zero || c == cur) break;
                cur = c;
            }
            return cur;
        }

        // Najwyzsze (w kolejnosci Z) widoczne okno pod punktem, z pominieciem wlasnych okien.
        // deep = true: najglebsze okno potomne (np. sam obszar strony w przegladarce).
        public static bool FindRectAt(Point pt, bool deep, ICollection<IntPtr> skip, out Rectangle rect)
        {
            rect = Rectangle.Empty;
            IntPtr h = GetTopWindow(IntPtr.Zero);
            int guard = 0;
            while (h != IntPtr.Zero && guard++ < 5000)
            {
                if (!skip.Contains(h) && IsWindowVisible(h) && !IsIconic(h) && !IsCloaked(h))
                {
                    int ex = GetWindowLong(h, GWL_EXSTYLE);
                    bool clickThrough = (ex & WS_EX_TRANSPARENT) != 0 && (ex & WS_EX_LAYERED) != 0;
                    if (!clickThrough)
                    {
                        Rectangle r = VisibleBounds(h);
                        if (r.Width > 0 && r.Height > 0 && r.Contains(pt))
                        {
                            string cls = ClassOf(h);
                            if (cls == "Progman" || cls == "WorkerW")
                            {
                                r = Screen.FromPoint(pt).Bounds;
                            }
                            else if (deep)
                            {
                                IntPtr c = DeepestChild(h, pt);
                                if (c != h)
                                {
                                    RECT cr; GetWindowRect(c, out cr);
                                    Rectangle r2 = ToRect(cr);
                                    r2.Intersect(r);
                                    if (r2.Width > 0 && r2.Height > 0) r = r2;
                                }
                            }
                            r.Intersect(SystemInformation.VirtualScreen);
                            if (r.Width > 0 && r.Height > 0) { rect = r; return true; }
                        }
                    }
                }
                h = GetWindow(h, GW_HWNDNEXT);
            }
            return false;
        }
    }

    public class Hotkey
    {
        public uint Mods; public uint Vk; public string Text;
        public static Hotkey Parse(string s)
        {
            Hotkey k = new Hotkey(); k.Text = s.Trim();
            foreach (string part0 in s.Split('+'))
            {
                string part = part0.Trim();
                string p = part.ToLowerInvariant();
                if (p == "") continue;
                if (p == "ctrl" || p == "control") k.Mods |= 2;
                else if (p == "alt") k.Mods |= 1;
                else if (p == "shift") k.Mods |= 4;
                else if (p == "win") k.Mods |= 8;
                else k.Vk = (uint)(Keys)Enum.Parse(typeof(Keys), part, true);
            }
            if (k.Vk == 0) throw new Exception("Brak klawisza w skrocie: " + s);
            return k;
        }
    }

    public class Settings
    {
        public string Dir;
        public string Folder = "zrzuty";
        public string KeyCapture = "Ctrl+Shift+F9";
        public string KeyWindow = "Ctrl+Shift+F10";
        public string KeyElement = "Ctrl+Shift+F11";
        public string KeyToggle = "Ctrl+Shift+F12";
        public string Prefix = "zrzut";

        string IniPath { get { return Path.Combine(Dir, "ramka.ini"); } }
        string PosPath { get { return Path.Combine(Dir, "ramka_pozycja.txt"); } }

        public string FolderFull
        {
            get { return Path.IsPathRooted(Folder) ? Folder : Path.Combine(Dir, Folder); }
        }

        public static Settings Load(string dir)
        {
            Settings s = new Settings(); s.Dir = dir;
            if (!File.Exists(s.IniPath)) s.WriteDefaultIni();
            foreach (string line0 in File.ReadAllLines(s.IniPath, Encoding.UTF8))
            {
                string line = line0.Trim();
                if (line == "" || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim();
                if (k == "folder") s.Folder = v;
                else if (k == "prefiks") s.Prefix = v;
                else if (k == "skrot_zrzut") s.KeyCapture = v;
                else if (k == "skrot_okno") s.KeyWindow = v;
                else if (k == "skrot_element") s.KeyElement = v;
                else if (k == "skrot_pokaz_ukryj") s.KeyToggle = v;
            }
            return s;
        }

        void WriteDefaultIni()
        {
            string t =
                "# Ustawienia ramki zrzutu. Zmiany dzialaja po ponownym uruchomieniu.\r\n" +
                "# Folder na zrzuty (sciezka wzgledna liczy sie od folderu ramki).\r\n" +
                "folder=" + Folder + "\r\n" +
                "# Poczatek nazwy pliku: <prefiks>_RRRR-MM-DD_GG-MM-SS.png\r\n" +
                "prefiks=" + Prefix + "\r\n" +
                "# Skroty globalne: Ctrl, Alt, Shift, Win + klawisz (np. F9, PrintScreen, Pause).\r\n" +
                "# Uwaga: Ctrl+Alt+litera to w polskim ukladzie AltGr (polskie znaki), lepiej unikac.\r\n" +
                "skrot_zrzut=" + KeyCapture + "\r\n" +
                "skrot_okno=" + KeyWindow + "\r\n" +
                "skrot_element=" + KeyElement + "\r\n" +
                "skrot_pokaz_ukryj=" + KeyToggle + "\r\n";
            File.WriteAllText(IniPath, t, new UTF8Encoding(false));
        }

        public Rectangle LoadRect()
        {
            try
            {
                if (File.Exists(PosPath))
                {
                    string[] p = File.ReadAllText(PosPath).Trim().Split(',');
                    Rectangle r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                    Rectangle vis = r; vis.Intersect(SystemInformation.VirtualScreen);
                    if (r.Width >= 8 && r.Height >= 8 && vis.Width >= 40 && vis.Height >= 40) return r;
                }
            }
            catch { }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(800, wa.Width / 2), h = Math.Min(600, wa.Height / 2);
            return new Rectangle(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2, w, h);
        }

        public void SaveRect(Rectangle r)
        {
            try { File.WriteAllText(PosPath, r.X + "," + r.Y + "," + r.Width + "," + r.Height); } catch { }
        }
    }

    // Prawie niewidoczna warstwa na caly ekran na czas wskazywania okna: lapie klikniecie,
    // zeby nie trafilo do aplikacji pod spodem.
    class PickOverlay : Form
    {
        public PickOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            Opacity = 0.01;
            Cursor = Cursors.Cross;
            KeyPreview = true;
        }
        protected override bool ShowWithoutActivation { get { return false; } }
    }

    public class FrameForm : Form
    {
        static readonly Color KeyColor = Color.FromArgb(255, 0, 255);
        static readonly Color ColNormal = Color.FromArgb(255, 140, 0);
        static readonly Color ColOk = Color.FromArgb(40, 200, 70);
        static readonly Color ColPick = Color.FromArgb(0, 170, 255);

        const int WM_NCHITTEST = 0x84, WM_HOTKEY = 0x312, WM_DPICHANGED = 0x2E0;
        const int HTCLIENT = 1, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13,
                  HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        const int ID_CAPTURE = 1, ID_WINDOW = 2, ID_ELEMENT = 3, ID_TOGGLE = 4;

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        readonly Settings settings;
        readonly bool testMode;
        float scale = 1f;
        int B = 5, S = 26;
        Font font;
        Color borderColor = ColNormal;
        string status = "";
        readonly System.Windows.Forms.Timer statusTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer flashTimer = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer pickTimer = new System.Windows.Forms.Timer();
        PickOverlay overlay;
        Rectangle pickStart;
        readonly List<string> hotkeyErrors = new List<string>();

        class Btn { public string Text; public Rectangle R; public Action Act; }
        readonly List<Btn> buttons = new List<Btn>();

        public FrameForm(Settings s, bool test)
        {
            settings = s; testMode = test;
            Text = "Ramka zrzutu";
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false; MinimizeBox = true;
            TopMost = true;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = KeyColor;
            TransparencyKey = KeyColor;
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            statusTimer.Interval = 4000;
            statusTimer.Tick += delegate { statusTimer.Stop(); status = ""; Invalidate(); };
            flashTimer.Interval = 350;
            flashTimer.Tick += delegate { flashTimer.Stop(); borderColor = ColNormal; Invalidate(); };
            pickTimer.Interval = 30;
            pickTimer.Tick += delegate { PickTick(); };

            buttons.Add(new Btn { Text = "Zrzut", Act = delegate { DoCapture(); } });
            buttons.Add(new Btn { Text = "Wskaż okno", Act = delegate { StartPick(); } });
            buttons.Add(new Btn { Text = "Folder", Act = delegate { OpenFolder(); } });
            buttons.Add(new Btn { Text = "?", Act = delegate { ShowHelp(); } });
            buttons.Add(new Btn { Text = "×", Act = delegate { Close(); } });

            UpdateScale(96);
        }

        // ---------- geometria ----------

        void UpdateScale(int dpi)
        {
            scale = dpi / 96f;
            B = Math.Max(3, (int)Math.Round(5 * scale));
            S = Math.Max(18, (int)Math.Round(26 * scale));
            if (font != null) font.Dispose();
            font = new Font("Segoe UI", 12f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            MinimumSize = new Size(2 * B + 8, S + B + 8);
        }

        public Rectangle CaptureRect()
        {
            Rectangle b = Bounds;
            return new Rectangle(b.X + B, b.Y + S, b.Width - 2 * B, b.Height - S - B);
        }

        public void SetCaptureRect(Rectangle r)
        {
            if (r.Width < 8) r.Width = 8;
            if (r.Height < 8) r.Height = 8;
            Bounds = new Rectangle(r.X - B, r.Y - S, r.Width + 2 * B, r.Height + S + B);
            Invalidate();
        }

        void LayoutButtons(Graphics g)
        {
            int pad = (int)(8 * scale), gap = (int)(3 * scale), x = ClientSize.Width - B;
            int top = (int)(3 * scale), h = S - 2 * top;
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                Size ts = TextRenderer.MeasureText(g, buttons[i].Text, font);
                int w = ts.Width + pad;
                x -= w;
                buttons[i].R = new Rectangle(x, top, w, h);
                x -= gap;
            }
        }

        Btn ButtonAt(Point p)
        {
            foreach (Btn b in buttons) if (b.R.Contains(p) && b.R.X >= B) return b;
            return null;
        }

        // ---------- okno ----------

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.Style |= 0x00020000; /* WS_MINIMIZEBOX */ return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dpi = 96;
            try { dpi = (int)Win.GetDpiForWindow(Handle); } catch { }
            if (dpi <= 0) dpi = 96;
            UpdateScale(dpi);
            if (!testMode) RegisterHotkeys();
        }

        void RegisterHotkeys()
        {
            Reg(ID_CAPTURE, settings.KeyCapture);
            Reg(ID_WINDOW, settings.KeyWindow);
            Reg(ID_ELEMENT, settings.KeyElement);
            Reg(ID_TOGGLE, settings.KeyToggle);
            if (hotkeyErrors.Count > 0) SetStatus("Zajęte skróty: " + string.Join(", ", hotkeyErrors.ToArray()), 10000);
        }

        void Reg(int id, string text)
        {
            try
            {
                Hotkey k = Hotkey.Parse(text);
                if (!Win.RegisterHotKey(Handle, id, k.Mods | 0x4000 /* MOD_NOREPEAT */, k.Vk)) hotkeyErrors.Add(text);
            }
            catch { hotkeyErrors.Add(text); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!testMode) settings.SaveRect(CaptureRect());
            for (int i = 1; i <= 4; i++) Win.UnregisterHotKey(Handle, i);
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST)
            {
                long lp = m.LParam.ToInt64();
                Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                m.Result = (IntPtr)HitTest(p);
                return;
            }
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == ID_CAPTURE) DoCapture();
                else if (id == ID_WINDOW) SnapAtCursor(false);
                else if (id == ID_ELEMENT) SnapAtCursor(true);
                else if (id == ID_TOGGLE) { if (Visible) Hide(); else { Show(); Activate(); } }
                return;
            }
            if (m.Msg == WM_DPICHANGED)
            {
                Rectangle keep = CaptureRect();
                UpdateScale(m.WParam.ToInt32() & 0xFFFF);
                SetCaptureRect(keep);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        int HitTest(Point p)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            int c = (int)(18 * scale);
            bool l = p.X < B, r = p.X >= w - B, t = p.Y < Math.Max(2, B / 2), bo = p.Y >= h - B;
            if (l || r)
            {
                if (p.Y < c) return l ? HTTOPLEFT : HTTOPRIGHT;
                if (p.Y >= h - c) return l ? HTBOTTOMLEFT : HTBOTTOMRIGHT;
                return l ? HTLEFT : HTRIGHT;
            }
            if (t || bo)
            {
                if (p.X < c) return t ? HTTOPLEFT : HTBOTTOMLEFT;
                if (p.X >= w - c) return t ? HTTOPRIGHT : HTBOTTOMRIGHT;
                return t ? HTTOP : HTBOTTOM;
            }
            if (p.Y < S) return ButtonAt(p) != null ? HTCLIENT : HTCAPTION;
            return HTCLIENT;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            Btn b = ButtonAt(e.Location);
            if (b != null) b.Act();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            using (SolidBrush br = new SolidBrush(borderColor))
            {
                g.FillRectangle(br, 0, 0, w, S);
                g.FillRectangle(br, 0, 0, B, h);
                g.FillRectangle(br, w - B, 0, B, h);
                g.FillRectangle(br, 0, h - B, w, B);
            }
            LayoutButtons(g);
            int textRight = w - B;
            using (SolidBrush bb = new SolidBrush(Color.FromArgb(35, 35, 35)))
            {
                foreach (Btn b in buttons)
                {
                    if (b.R.X < B) continue;
                    g.FillRectangle(bb, b.R);
                    TextRenderer.DrawText(g, b.Text, font, b.R, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    textRight = Math.Min(textRight, b.R.X);
                }
            }
            Rectangle cr = CaptureRect();
            string label = cr.Width + " × " + cr.Height;
            if (status != "") label += "   " + status;
            Rectangle tr = new Rectangle(B + (int)(4 * scale), 0, Math.Max(0, textRight - B - (int)(8 * scale)), S);
            TextRenderer.DrawText(g, label, font, tr, Color.Black,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            bool shift = (keyData & Keys.Shift) != 0, ctrl = (keyData & Keys.Control) != 0;
            int step = ctrl ? 10 : 1;
            Rectangle r = CaptureRect();
            if (k == Keys.Left) { if (shift) r.Width -= step; else r.X -= step; }
            else if (k == Keys.Right) { if (shift) r.Width += step; else r.X += step; }
            else if (k == Keys.Up) { if (shift) r.Height -= step; else r.Y -= step; }
            else if (k == Keys.Down) { if (shift) r.Height += step; else r.Y += step; }
            else if (k == Keys.Enter || k == Keys.Space) { DoCapture(); return true; }
            else return base.ProcessCmdKey(ref msg, keyData);
            SetCaptureRect(r);
            return true;
        }

        void SetStatus(string s, int ms)
        {
            status = s;
            statusTimer.Stop(); statusTimer.Interval = ms; statusTimer.Start();
            Invalidate();
        }

        // ---------- przyciaganie do okien ----------

        List<IntPtr> OwnHandles()
        {
            List<IntPtr> l = new List<IntPtr>();
            l.Add(Handle);
            if (overlay != null && overlay.IsHandleCreated) l.Add(overlay.Handle);
            return l;
        }

        public bool SnapAtCursor(bool deep)
        {
            POINT p; Win.GetCursorPos(out p);
            Rectangle r;
            if (Win.FindRectAt(new Point(p.X, p.Y), deep, OwnHandles(), out r))
            {
                SetCaptureRect(r);
                SetStatus(deep ? "dopasowano do elementu" : "dopasowano do okna", 2500);
                return true;
            }
            return false;
        }

        void StartPick()
        {
            if (overlay != null) return;
            pickStart = CaptureRect();
            overlay = new PickOverlay();
            overlay.Bounds = SystemInformation.VirtualScreen;
            overlay.MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) EndPick(true); else EndPick(false);
            };
            overlay.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) EndPick(false);
                else if (e.KeyCode == Keys.Enter) EndPick(true);
            };
            overlay.Show();
            overlay.Activate();
            BringToFront();
            borderColor = ColPick;
            SetStatus("najedź na okno i kliknij (Shift: element, Esc: anuluj)", 60000);
            pickTimer.Start();
        }

        void PickTick()
        {
            bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
            POINT p; Win.GetCursorPos(out p);
            Rectangle r;
            if (Win.FindRectAt(new Point(p.X, p.Y), shift, OwnHandles(), out r) && r != CaptureRect())
                SetCaptureRect(r);
            if (overlay != null) BringToFront();
        }

        void EndPick(bool accept)
        {
            pickTimer.Stop();
            if (overlay != null) { PickOverlay o = overlay; overlay = null; o.Close(); o.Dispose(); }
            borderColor = ColNormal;
            if (!accept) { SetCaptureRect(pickStart); SetStatus("anulowano", 2000); }
            else SetStatus("dopasowano", 2000);
            Activate();
        }

        // ---------- zrzut ----------

        public string DoCapture()
        {
            Rectangle r = CaptureRect();
            if (r.Width < 1 || r.Height < 1) return null;
            if (overlay != null) EndPick(true);
            try
            {
                string dir = settings.FolderFull;
                Directory.CreateDirectory(dir);
                string name = settings.Prefix + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png";
                string path = Path.Combine(dir, name);
                int n = 2;
                while (File.Exists(path)) { path = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + "_" + n + ".png"); n++; }

                using (Bitmap bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                        g.CopyFromScreen(r.Location, Point.Empty, r.Size, CopyPixelOperation.SourceCopy);
                    bmp.Save(path, ImageFormat.Png);
                    CopyToClipboard(bmp);
                }
                borderColor = ColOk; flashTimer.Stop(); flashTimer.Start();
                SetStatus("zapisano " + Path.GetFileName(path) + " i skopiowano", 4000);
                return path;
            }
            catch (Exception ex)
            {
                SetStatus("BŁĄD: " + ex.Message, 10000);
                return null;
            }
        }

        static void CopyToClipboard(Bitmap bmp)
        {
            DataObject d = new DataObject();
            d.SetData(DataFormats.Bitmap, true, bmp);
            MemoryStream png = new MemoryStream();
            bmp.Save(png, ImageFormat.Png);
            d.SetData("PNG", false, png);
            Clipboard.SetDataObject(d, true, 10, 100);
        }

        void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(settings.FolderFull);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + settings.FolderFull + "\"");
            }
            catch (Exception ex) { SetStatus("BŁĄD: " + ex.Message, 8000); }
        }

        void ShowHelp()
        {
            string t =
                "Ramka zrzutu\n\n" +
                "Ustaw ramkę nad tym, co chcesz zrzucić. Zrzut obejmuje tylko wnętrze (bez ramki i paska), " +
                "zapisuje PNG do folderu i kopiuje obraz do schowka (wklejasz Ctrl+V).\n\n" +
                "Myszą: przeciągnij pasek, żeby przesunąć; ciągnij krawędź lub róg, żeby zmienić rozmiar. " +
                "Wnętrze jest przezroczyste i klikalne (klikasz aplikację pod spodem).\n\n" +
                "Wskaż okno: ramka chodzi za oknem pod kursorem, klik zatwierdza. " +
                "Z wciśniętym Shift łapie element okna (np. sam obszar strony w przeglądarce). Esc anuluje.\n\n" +
                "Skróty globalne (działają też przy ukrytej ramce):\n" +
                "  " + settings.KeyCapture + "  zrzut\n" +
                "  " + settings.KeyWindow + "  dopasuj do okna pod kursorem\n" +
                "  " + settings.KeyElement + "  dopasuj do elementu pod kursorem\n" +
                "  " + settings.KeyToggle + "  pokaż / ukryj ramkę\n\n" +
                "Gdy ramka jest aktywna: strzałki przesuwają o 1 px (z Ctrl o 10), " +
                "Shift+strzałki zmieniają rozmiar, Enter lub spacja robi zrzut.\n\n" +
                "Folder: " + settings.FolderFull + "\nUstawienia: ramka.ini";
            MessageBox.Show(this, t, "Ramka zrzutu – pomoc", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // Okno ze wzorem do samotestu: niebieskie tlo, czerwony lewy gorny rog, zielony prawy dolny.
    class PatternForm : Form
    {
        public PatternForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(20, 90, 200);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            e.Graphics.FillRectangle(Brushes.Red, 0, 0, 30, 30);
            using (SolidBrush g = new SolidBrush(Color.FromArgb(0, 255, 0))) e.Graphics.FillRectangle(g, w - 30, h - 30, 30, 30);
        }
    }

    public static class App
    {
        public static int Run(string dir, bool test)
        {
            try
            {
                if (!Win.SetProcessDpiAwarenessContext(new IntPtr(-4))) Win.SetProcessDPIAware();
            }
            catch { try { Win.SetProcessDPIAware(); } catch { } }
            Application.EnableVisualStyles();

            Settings s = Settings.Load(dir);
            if (test) return SelfTest(s);

            bool created;
            using (Mutex mx = new Mutex(true, "RamkaZrzutu_jedna_instancja", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Ramka zrzutu już działa (sprawdź pasek zadań).", "Ramka zrzutu");
                    return 0;
                }
                FrameForm f = new FrameForm(s, false);
                f.Show();
                f.SetCaptureRect(s.LoadRect());
                Application.Run(f);
            }
            return 0;
        }

        static void Pump(int ms)
        {
            DateTime end = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(15); }
        }

        static int SelfTest(Settings s)
        {
            List<string> log = new List<string>();
            int fails = 0;
            Action<bool, string> check = delegate(bool ok, string what)
            {
                log.Add((ok ? "OK    " : "BLAD  ") + what);
                if (!ok) fails++;
            };
            s.Folder = Path.Combine(s.FolderFull, "test");
            s.Prefix = "samotest";

            PatternForm pat = new PatternForm();
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Rectangle pr = new Rectangle(wa.X + 200, wa.Y + 150, 421, 263);
            pat.Show(); pat.Bounds = pr;
            FrameForm f = new FrameForm(s, true);
            f.Show();
            f.SetCaptureRect(new Rectangle(wa.X + 50, wa.Y + 60, 300, 200));
            Pump(800);

            log.Add("DPI ramki: " + Win.GetDpiForWindow(f.Handle) + ", okno wzoru: " + pat.Bounds);

            Rectangle found;
            Point inside = new Point(pr.X + pr.Width / 2, pr.Y + pr.Height / 2);
            bool ok = Win.FindRectAt(inside, false, new List<IntPtr> { f.Handle }, out found);
            check(ok && found == pr, "wykrycie okna pod punktem: " + found + " (oczekiwane " + pr + ")");

            f.SetCaptureRect(found);
            Pump(600);
            check(f.CaptureRect() == pr, "ramka dopasowana do okna: " + f.CaptureRect());

            string path = f.DoCapture();
            check(path != null && File.Exists(path), "zapis PNG: " + path);
            if (path != null && File.Exists(path))
            {
                using (Bitmap b = new Bitmap(path))
                {
                    check(b.Width == pr.Width && b.Height == pr.Height, "rozmiar zrzutu " + b.Width + "x" + b.Height);
                    Color tl = b.GetPixel(0, 0), br = b.GetPixel(b.Width - 1, b.Height - 1), mid = b.GetPixel(b.Width / 2, b.Height / 2);
                    check(tl.R > 200 && tl.G < 60 && tl.B < 60, "lewy gorny piksel czerwony (bez ramki, bez przesuniecia): " + tl);
                    check(br.G > 200 && br.R < 60 && br.B < 60, "prawy dolny piksel zielony: " + br);
                    check(Math.Abs(mid.R - 20) < 12 && Math.Abs(mid.G - 90) < 12 && Math.Abs(mid.B - 200) < 12, "srodek niebieski (wzor, nie ramka): " + mid);
                    bool orange = false;
                    for (int x = 0; x < b.Width; x++)
                    {
                        Color c = b.GetPixel(x, 0);
                        if (c.R > 230 && c.G > 120 && c.G < 160 && c.B < 30) orange = true;
                    }
                    check(!orange, "brak koloru ramki w gornym wierszu zrzutu");
                }
            }

            Pump(200);
            bool clipOk = false;
            try
            {
                Image ci = Clipboard.GetImage();
                clipOk = ci != null && ci.Width == pr.Width && ci.Height == pr.Height;
                IDataObject d = Clipboard.GetDataObject();
                check(d != null && d.GetDataPresent("PNG"), "schowek ma format PNG (do wklejania w przegladarce)");
            }
            catch (Exception ex) { log.Add("schowek: " + ex.Message); }
            check(clipOk, "schowek ma obraz o rozmiarze zrzutu");

            Point mouseBefore = Cursor.Position;
            Cursor.Position = inside;
            Pump(100);
            ok = f.SnapAtCursor(false);
            check(ok && f.CaptureRect() == pr, "dopasowanie do okna pod kursorem (skrot): " + f.CaptureRect());
            Cursor.Position = mouseBefore;

            f.Close(); pat.Close();
            log.Add(fails == 0 ? "WYNIK: wszystko OK" : "WYNIK: bledy: " + fails);
            string report = string.Join("\r\n", log.ToArray());
            File.WriteAllText(Path.Combine(s.Dir, "samotest_wynik.txt"), report, new UTF8Encoding(false));
            Console.WriteLine(report);
            return fails == 0 ? 0 : 1;
        }
    }
}
