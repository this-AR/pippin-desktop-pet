using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml;

internal static class Smoke
{
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    private const int WM_HOTKEY = 0x312;
    private static PetWindow pet;
    private static Timer stepper;
    private static Stopwatch elapsed;
    private static Process process;
    private static TimeSpan startCpu;
    private static string settings, screenshot;
    private static int phase;
    private static bool edited, hiddenStopped, restored, moved;
    private static Point startPoint;

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string folder = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "PippinSmoke");
        Directory.CreateDirectory(folder);
        settings = Path.Combine(folder, "settings.xml");
        screenshot = Path.Combine(folder, "profile.png");
        if (File.Exists(settings)) File.Delete(settings);
        process = Process.GetCurrentProcess();
        startCpu = process.TotalProcessorTime;
        pet = new PetWindow(settings);
        pet.Shown += delegate { Start(); };
        try
        {
            Application.Run(pet);
            CheckPersistence();
            using (PetWindow reopened = new PetWindow(settings))
            {
                Assert(Field<string>(reopened, "petName") == "Mochi", "name reload");
                Assert(Field<int>(reopened, "petSize") == 208, "size reload");
                Assert(Field<int>(reopened, "design") == 7, "design reload");
                Assert(!Field<bool>(reopened, "roam"), "movement reload");
                Assert(Field<bool>(reopened, "paused"), "pause reload");
            }
            Assert(edited && hiddenStopped && restored && moved, "event coverage");
            Console.WriteLine("PASS; screenshot=" + screenshot);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex);
            return 1;
        }
    }

    private static void Start()
    {
        elapsed = Stopwatch.StartNew();
        startPoint = pet.Location;
        Console.WriteLine("Toggle=" + Field<string>(pet, "toggleKeys") + " Profile=" + Field<string>(pet, "profileKeys"));
        stepper = new Timer();
        stepper.Interval = 100;
        stepper.Tick += Step;
        stepper.Start();
    }

    private static void Step(object sender, EventArgs e)
    {
        double t = elapsed.Elapsed.TotalSeconds; if (t > 12) Environment.Exit(2);
        if (phase == 0 && t >= 1)
        {
            Assert(Art.HasMeshy, "Embedded Meshy artwork");
            PostMessage(pet.Handle, WM_HOTKEY, (IntPtr)1, IntPtr.Zero);
            phase = 1;
        }
        if (phase == 1 && t >= 1.2)
        {
            hiddenStopped = Field<bool>(pet, "hidden") && !Field<Timer>(pet, "timer").Enabled;
            PostMessage(pet.Handle, WM_HOTKEY, (IntPtr)1, IntPtr.Zero);
            phase = 2;
        }
        if (phase == 2 && t >= 1.5)
        {
            restored = !Field<bool>(pet, "hidden") && Field<Timer>(pet, "timer").Enabled;
            phase = 3;
        }
        if (phase == 3 && t >= 3.8)
        {
            moved = pet.Location != startPoint;
            Console.WriteLine("movement=" + moved + "; from=" + startPoint + "; to=" + pet.Location);
            PostMessage(pet.Handle, WM_HOTKEY, (IntPtr)2, IntPtr.Zero);
            phase = 4;
        }
        if (phase == 4 && t >= 4)
        {
            Form profile = null;
            foreach (Form form in Application.OpenForms) if (form != pet && form.Text == "Pippin's profile") profile = form;
            if (profile != null)
            {
                try
                {
                    using (Bitmap bitmap = new Bitmap(profile.Width, profile.Height))
                    {
                        profile.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                        bitmap.Save(screenshot);
                    }
                    TextBox name = Find<TextBox>(profile, "Companion name");
                    ComboBox look = Find<ComboBox>(profile, "Companion look");
                    RadioButton large = Find<RadioButton>(profile, "Large companion size");
                    CheckBox roam = Find<CheckBox>(profile, "Let my pet wander");
                    CheckBox pause = Find<CheckBox>(profile, "Pause animation");
                    Assert(name != null && look != null && large != null && roam != null && pause != null, "profile controls");
                    name.Text = "Mochi"; Assert(look.Items.Count == 8, "eight choices");
                    for (int i = 0; i < 8; ++i) {
                        look.SelectedIndex = i;
                        profile.Refresh();
                        Assert(look.Text == Art.Names[i], "design preview");
                    }
                     large.Checked = true; roam.Checked = false; pause.Checked = true;
                    Button save = null;
                    foreach (Control c in profile.Controls) if (c is Button && c.Text == "&Save") save = (Button)c;
                    Assert(save != null, "save button");
                    save.PerformClick();
                    edited = true;
                    phase = 5;
                }
                catch (Exception ex) { Console.Error.WriteLine(ex); stepper.Stop(); pet.Close(); }
            }
        }
        if (phase == 5 && t >= 6.3)
        {
            stepper.Stop(); stepper.Dispose();
            process.Refresh();
            double cpu = (process.TotalProcessorTime - startCpu).TotalSeconds / elapsed.Elapsed.TotalSeconds / Environment.ProcessorCount * 100;
            Console.WriteLine("private MiB=" + (process.PrivateMemorySize64 / 1048576.0).ToString("F1") +
                "; working MiB=" + (process.WorkingSet64 / 1048576.0).ToString("F1") + "; total CPU %=" + cpu.ToString("F2"));
            using (Bitmap probe = new Bitmap(160,160))
            using (Graphics g = Graphics.FromImage(probe))
            {
                for (int k=0;k<32;k++)
                {
                    g.Clear(Color.Transparent);
                    Art.Draw(g,0,"trick",.55f,false,k%8);
                    Assert(probe.GetPixel(80,80).A>100, "pet visible");
                    if(k%8==7) {
                        process.Refresh();
                        Console.WriteLine("After "+(k+1)+" changes, private MiB="+(process.PrivateMemorySize64/1048576.0).ToString("F1"));
                    }
                }
            }
            pet.Close();
        }
    }

    private static T Field<T>(object target, string name)
    {
        return (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    private static T Find<T>(Control parent, string accessible) where T : Control
    {
        foreach (Control c in parent.Controls)
        {
            if (c is T && (c.AccessibleName == accessible || c.Text == accessible)) return (T)c;
            T nested = Find<T>(c, accessible);
            if (nested != null) return nested;
        }
        return null;
    }

    private static void CheckPersistence()
    {
        Assert(File.Exists(settings), "settings file");
        XmlDocument doc = new XmlDocument(); doc.Load(settings);
        Assert(doc.DocumentElement.GetAttribute("name") == "Mochi", "saved name");
        Assert(doc.DocumentElement.GetAttribute("size") == "208", "saved size");
        Assert(doc.DocumentElement.GetAttribute("design") == "7", "saved design");
        Assert(File.Exists(screenshot), "profile screenshot");
    }

    private static void Assert(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException(description);
    }
}
