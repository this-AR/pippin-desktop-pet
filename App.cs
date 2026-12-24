using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

internal static class App
{
    [STAThread]
    private static void Main()
    {
        bool first;
        using (Mutex mutex = new Mutex(true, "Local\\PippinDesktopCompanion", out first))
        {
            if (!first) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PetWindow(null));
        }
    }
}

internal sealed class PetWindow : Form
{
    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x8000000;
    private const int WM_NCHITTEST = 0x84;
    private const int WM_HOTKEY = 0x312;
    private const int HTTRANSPARENT = -1;
    private const int MOD_ALT = 1 | 0x4000; // MOD_NOREPEAT
    private const int VK_SPACE = 0x20;
    private const int VK_M = 0x4D;
    private const int HOTKEY_TOGGLE = 1;
    private const int HOTKEY_PROFILE = 2;

    [StructLayout(LayoutKind.Sequential)] private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; public POINT(int a, int b) { x = a; y = b; } }
    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; public SIZE(int a, int b) { cx = a; cy = b; } }
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dst, ref POINT dstPoint, ref SIZE size, IntPtr src, ref POINT srcPoint, int colorKey, ref BLENDFUNCTION blend, int flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hwnd, int id, int modifiers, int key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);

    private readonly System.Windows.Forms.Timer timer;
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu;
    private Bitmap surface;
    private string petName = "Pippin";
    private int petSize = 160, design = Art.HasMeshy ? 3 : 0;
    private bool roam = true, paused, hidden, left;
    private string toggleKeys, profileKeys;
    private bool toggleHotkey, profileHotkey, dragging, editing;
    private Point dragOrigin, windowOrigin, destination;
    private string action = "idle";
    private double actionStart, nextAction, nextMove;
    private readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
    private readonly Random random = new Random();
    private readonly string settingsPath;
    private ToolStripMenuItem showItem, stayItem, pauseItem;

    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE; return p; }
    }

    public PetWindow(string testPath)
    {
        settingsPath = testPath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pippin\\settings.xml");
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Magenta;
        Size = new Size(petSize, petSize);
        LoadSettings();
        surface = new Bitmap(petSize, petSize, PixelFormat.Format32bppPArgb);
        menu = new ContextMenuStrip();
        showItem = new ToolStripMenuItem("Hide Pippin", null, delegate { ToggleVisible(); });
        menu.Items.Add(showItem);
        menu.Items.Add(new ToolStripMenuItem("Profile...", null, delegate { OpenProfile(); }));
        stayItem = new ToolStripMenuItem("Stay here", null, delegate { roam = !roam; stayItem.Checked = !roam; destination = Location; nextMove = watch.Elapsed.TotalSeconds + 2; SaveSettings(); });
        stayItem.Checked = !roam;
        menu.Items.Add(stayItem);
        pauseItem = new ToolStripMenuItem("Pause animation", null, delegate { paused = !paused; pauseItem.Checked = paused; timer.Enabled = !paused && !hidden; SaveSettings(); DrawFrame(); });
        pauseItem.Checked = paused;
        menu.Items.Add(pauseItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { Close(); }));
        tray = new NotifyIcon();
        string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Pippin.ico");
        try { tray.Icon = File.Exists(iconPath) ? new Icon(iconPath) : Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { tray.Icon = SystemIcons.Application; }
        tray.Text = petName.Substring(0, Math.Min(63, petName.Length));
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { if (hidden) ToggleVisible(); else OpenProfile(); };
        tray.Visible = true;
        timer = new System.Windows.Forms.Timer();
        timer.Interval = 50;
        timer.Tick += delegate { Tick(); };
        MouseDown += PetMouseDown;
        MouseMove += PetMouseMove;
        MouseUp += PetMouseUp;
        SystemEvents.DisplaySettingsChanged += DisplayChanged;
        nextAction = 4;
        nextMove = 3;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ClampToScreen();
        destination = Location;
        toggleKeys = BindShortcut(HOTKEY_TOGGLE, VK_SPACE, "Space");
        profileKeys = BindShortcut(HOTKEY_PROFILE, VK_M, "M");
        toggleHotkey = toggleKeys != null;
        profileHotkey = profileKeys != null;
        showItem.ShortcutKeyDisplayString = toggleKeys ?? "";
        ((ToolStripMenuItem)menu.Items[1]).ShortcutKeyDisplayString = profileKeys ?? "";
        if (toggleKeys != "Alt+Space" || profileKeys != "Alt+M")
        {
            tray.BalloonTipTitle = "Pippin shortcuts";
            tray.BalloonTipText = ShortcutHelp();
            tray.ShowBalloonTip(6000);
        }
        DrawFrame();
        timer.Enabled = !paused && !hidden;
    }

    private string BindShortcut(int id, int key, string label)
    {
        if (RegisterHotKey(Handle, id, MOD_ALT, key)) return "Alt+" + label;
        if (RegisterHotKey(Handle, id, MOD_ALT | 4, key)) return "Alt+Shift+" + label;
        return null;
    }

    private string ShortcutHelp()
    {
        return "Show or hide    " + (toggleKeys ?? "Use the tray menu") +
            "\nOpen profile    " + (profileKeys ?? "Use the tray menu");
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HOTKEY_TOGGLE) ToggleVisible();
            if (id == HOTKEY_PROFILE) OpenProfile();
            return;
        }
        if (m.Msg == WM_NCHITTEST && surface != null)
        {
            int packed = m.LParam.ToInt32();
            Point pt = PointToClient(new Point((short)(packed & 0xffff), (short)((packed >> 16) & 0xffff)));
            if (pt.X < 0 || pt.Y < 0 || pt.X >= petSize || pt.Y >= petSize || surface.GetPixel(pt.X, pt.Y).A < 30)
            { m.Result = (IntPtr)HTTRANSPARENT; return; }
        }
        base.WndProc(ref m);
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    private void DrawFrame()
    {
        if (hidden || !IsHandleCreated || surface == null) return;
        using (Graphics g = Graphics.FromImage(surface))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.ScaleTransform(petSize / 160f, petSize / 160f);
            float progress = (float)Math.Min(1, (watch.Elapsed.TotalSeconds - actionStart) / ActionDuration());
            Art.Draw(g, paused ? 0 : (float)watch.Elapsed.TotalSeconds, paused ? "idle" : action, progress, left, design);
        }
        IntPtr screen = IntPtr.Zero, mem = IntPtr.Zero, bits = IntPtr.Zero, old = IntPtr.Zero;
        try
        {

            mem = CreateCompatibleDC(screen);
            bits = surface.GetHbitmap(Color.FromArgb(0));
            old = SelectObject(mem, bits);
            POINT src = new POINT(0, 0), dst = new POINT(Left, Top);
            SIZE sz = new SIZE(petSize, petSize);
            BLENDFUNCTION blend = new BLENDFUNCTION(); blend.SourceConstantAlpha = 255; blend.AlphaFormat = 1;
            UpdateLayeredWindow(Handle, screen, ref dst, ref sz, mem, ref src, 0, ref blend, 2);
        }
        finally
        {
            if (mem != IntPtr.Zero && old != IntPtr.Zero) SelectObject(mem, old);
            if (bits != IntPtr.Zero) DeleteObject(bits);
            if (mem != IntPtr.Zero) DeleteDC(mem);

        }
    }

    private double ActionDuration() { return action == "trick" ? 2.4 : action == "love" ? 1.5 : action == "hop" ? 0.8 : action == "wave" ? 1.3 : action == "sleep" ? 4 : 2; }
    private void Tick()
    {
        double now = watch.Elapsed.TotalSeconds;
        if (!paused && !dragging && !editing && !menu.Visible)
        {
            if (action != "idle" && now - actionStart >= ActionDuration()) action = "idle";
            if (action == "idle" && now >= nextAction)
            {
                int choice = random.Next(5);
                action = choice == 0 ? "sleep" : choice == 1 ? "wave" : choice == 2 ? "hop" : choice == 3 ? "love" : "trick";
                actionStart = now;
                nextAction = now + 6 + random.NextDouble() * 8;
            }
            if (roam && action != "sleep" && action != "trick")
            {
                if (now >= nextMove) { PickDestination(); nextMove = now + 5 + random.NextDouble() * 8; }
                int dx = destination.X - Left, dy = destination.Y - Top;
                if (Math.Abs(dx) + Math.Abs(dy) > 2)
                {
                    left = dx < 0;
                    Location = new Point(Left + Math.Sign(dx) * Math.Min(2, Math.Abs(dx)), Top + Math.Sign(dy) * Math.Min(1, Math.Abs(dy)));
                }
            }
        }
        DrawFrame();
    }

    private void PickDestination()
    {
        Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
        int minX = area.Left, maxX = Math.Max(minX, area.Right - petSize);
        int minY = area.Top, maxY = Math.Max(minY, area.Bottom - petSize);
        destination = new Point(random.Next(minX, maxX + 1), random.Next(minY, maxY + 1));
    }

    private void ClampToScreen()
    {
        Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
        int x = Left, y = Top;

        Location = new Point(Math.Max(area.Left, Math.Min(x, area.Right - petSize)), Math.Max(area.Top, Math.Min(y, area.Bottom - petSize)));
    }

    private void DisplayChanged(object sender, EventArgs e)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { BeginInvoke(new Action(delegate { DisplayChanged(sender, e); })); return; }
        ClampToScreen(); destination = Location; DrawFrame();
    }
    private void PetMouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
        if (e.Button != MouseButtons.Left) return;
        dragging = true; dragOrigin = Cursor.Position; windowOrigin = Location; Capture = true;
    }
    private void PetMouseMove(object sender, MouseEventArgs e)
    {
        if (!dragging) return;
        Point p = Cursor.Position;
        Location = new Point(windowOrigin.X + p.X - dragOrigin.X, windowOrigin.Y + p.Y - dragOrigin.Y);
        DrawFrame();
    }
    private void PetMouseUp(object sender, MouseEventArgs e)
    {
        if (!dragging) return;
        dragging = false; Capture = false;
        bool click = Math.Abs(Cursor.Position.X - dragOrigin.X) + Math.Abs(Cursor.Position.Y - dragOrigin.Y) < 6;
        ClampToScreen(); destination = Location;
        if (click && !paused) { action = "trick"; actionStart = watch.Elapsed.TotalSeconds; nextAction = actionStart + 4; }
        SaveSettings(); DrawFrame();
    }

    private void ToggleVisible()
    {
        hidden = !hidden;
        if (hidden) { dragging = false; Capture = false; timer.Stop(); Hide(); showItem.Text = "Show Pippin"; }
        else { Show(); DrawFrame(); timer.Enabled = !paused && !hidden; showItem.Text = "Hide Pippin"; }
    }

    private void OpenProfile()
    {
        if (editing) return;
        editing = true;
        try
        {
            string shortcuts = ShortcutHelp();
            ProfileResult result = Profile.ShowEditor(petName, action == "sleep" ? "Sleepy" : action == "trick" ? "Playful" : action == "love" ? "Happy" : "Content", petSize, roam, paused, shortcuts, design);
            if (result == null) return;
            petName = string.IsNullOrWhiteSpace(result.Name) ? "Pippin" : result.Name.Trim();
            petSize = result.Size == 112 || result.Size == 208 ? result.Size : 160;
            if (design != result.Design) { action = "idle"; nextAction = watch.Elapsed.TotalSeconds + 3; }
            design = Art.Valid(result.Design) ? result.Design : 0;
            roam = result.Roam; stayItem.Checked = !roam; paused = result.Paused;
            pauseItem.Checked = paused; timer.Enabled = !paused && !hidden;
            Text = petName;
            tray.Text = petName.Length > 63 ? petName.Substring(0, 63) : petName;
            Size = new Size(petSize, petSize);
            surface.Dispose(); surface = new Bitmap(petSize, petSize, PixelFormat.Format32bppPArgb);
            ClampToScreen(); destination = Location; SaveSettings(); DrawFrame();
        }
        finally { editing = false; }
    }

    private void LoadSettings()
    {
        if (!File.Exists(settingsPath)) { Rectangle a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Right - petSize - 35, a.Bottom - petSize - 25); return; }
        try
        {
            XmlDocument doc = new XmlDocument(); doc.XmlResolver = null; doc.Load(settingsPath);
            XmlElement root = doc.DocumentElement;
            petName = root.GetAttribute("name"); if (string.IsNullOrWhiteSpace(petName)) petName = "Pippin";
            int n; bool b;
            if (int.TryParse(root.GetAttribute("size"), out n) && (n == 112 || n == 160 || n == 208)) petSize = n;
            if (int.TryParse(root.GetAttribute("design"), out n) && Art.Valid(n)) design = n;
            if (bool.TryParse(root.GetAttribute("roam"), out b)) roam = b;
            if (bool.TryParse(root.GetAttribute("paused"), out b)) paused = b;

            int x, y;
            if (int.TryParse(root.GetAttribute("x"), out x) && int.TryParse(root.GetAttribute("y"), out y)) Location = new Point(x, y);
            Size = new Size(petSize, petSize);
        }
        catch { Rectangle a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Right - petSize - 35, a.Bottom - petSize - 25); }
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
            XmlDocument doc = new XmlDocument(); XmlElement root = doc.CreateElement("Pippin"); doc.AppendChild(root);
            root.SetAttribute("name", petName); root.SetAttribute("size", petSize.ToString());
            root.SetAttribute("design", design.ToString());
            root.SetAttribute("roam", roam.ToString()); root.SetAttribute("paused", paused.ToString());
            root.SetAttribute("x", Left.ToString()); root.SetAttribute("y", Top.ToString());
            doc.Save(settingsPath);
        }
        catch { }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SaveSettings(); timer.Stop(); timer.Dispose();
        SystemEvents.DisplaySettingsChanged -= DisplayChanged;
        if (toggleHotkey) UnregisterHotKey(Handle, HOTKEY_TOGGLE);
        if (profileHotkey) UnregisterHotKey(Handle, HOTKEY_PROFILE);
        tray.Visible = false; tray.Dispose(); menu.Dispose(); surface.Dispose();
        base.OnFormClosed(e);
    }
}
