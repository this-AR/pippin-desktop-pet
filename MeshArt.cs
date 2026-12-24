using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

internal static class MeshArt
{
    const int Cell = 208;
    static readonly object Sync = new object();
    static readonly Assembly Resources = Assembly.GetExecutingAssembly();
    static readonly string[] Names = new string[8];
    static string iconName;
    static bool checkedNames;
    static Bitmap atlas, icons;
    static Stream atlasStream, iconStream;
    static int atlasId = -1;

    static void FindNames()
    {
        if (checkedNames) return;
        checkedNames = true;
        foreach (string name in Resources.GetManifestResourceNames())
        {
            if (name.EndsWith("icons.png", StringComparison.OrdinalIgnoreCase)) iconName = name;
            for (int i = 0; i < 8; i++)
                if (name.EndsWith("pet" + i + ".png", StringComparison.OrdinalIgnoreCase)) Names[i] = name;
        }
    }

    public static bool Available
    {
        get
        {
            lock (Sync)
            {
                FindNames();
                if (iconName == null) return false;
                for (int i = 0; i < 8; i++) if (Names[i] == null) return false;
                return true;
            }
        }
    }

    static bool LoadIcons()
    {
        FindNames();
        if (icons != null) return true;
        if (iconName == null) return false;
        Stream stream = null; Bitmap bitmap = null;
        try
        {
            stream = Resources.GetManifestResourceStream(iconName);
            if (stream == null) return false;
            bitmap = new Bitmap(stream);
            if (bitmap.Width < 1280 || bitmap.Height < 160) return false;
            icons = bitmap; iconStream = stream; return true;
        }
        catch { return false; }
        finally { if (icons != bitmap) { if (bitmap != null) bitmap.Dispose(); if (stream != null) stream.Dispose(); } }
    }

    static bool LoadAtlas(int id)
    {
        FindNames();
        if (id < 0 || id >= 8) return false;
        if (atlas != null && atlasId == id) return true;
        if (atlas != null) { atlas.Dispose(); atlas = null; }
        if (atlasStream != null) { atlasStream.Dispose(); atlasStream = null; }
        atlasId = -1;
        if (Names[id] == null) return false;
        Stream stream = null; Bitmap bitmap = null;
        try
        {
            stream = Resources.GetManifestResourceStream(Names[id]);
            if (stream == null) return false;
            bitmap = new Bitmap(stream);
            if (bitmap.Width < Cell * 5 || bitmap.Height < Cell * 3) return false;
            atlas = bitmap; atlasStream = stream; atlasId = id; return true;
        }
        catch { return false; }
        finally { if (atlas != bitmap) { if (bitmap != null) bitmap.Dispose(); if (stream != null) stream.Dispose(); } }
    }

    public static void Preview(Graphics g, int id)
    {
        if (g == null || id < 0 || id >= 8) return;
        lock (Sync)
        {
            if (!LoadIcons()) return;
            GraphicsState state = g.Save();
            try
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(icons, new Rectangle(0, 0, 160, 160),
                    new Rectangle(id * 160, 0, 160, 160), GraphicsUnit.Pixel);
            }
            finally { g.Restore(state); }
        }
    }

    public static void Draw(Graphics g, float seconds, string action, float progress, bool left, int id)
    {
        if (g == null || id < 0 || id >= 8) return;
        lock (Sync)
        {
            if (!LoadAtlas(id)) return;
            string pose = (action ?? "idle").ToLowerInvariant();
            float t = Math.Max(0, Math.Min(1, progress));
            float bob = (float)Math.Sin(seconds * (2.25f + id * .15f)) * (1.1f + id % 3 * .3f);
            float roll = (float)Math.Sin(seconds * (1.1f + id * .11f)) * 1.4f;
            int yaw = 2, pitch = 0;
            if (pose == "sleep") { pitch = 2; roll = -5; bob = 2; }
            else if (pose == "wave") { yaw = 3; pitch = 1; roll += (float)Math.Sin(t * Math.PI * 5) * 5; }
            else if (pose == "love") { yaw = 3; pitch = 1; bob -= (float)Math.Sin(t * Math.PI) * 5; }
            else if (pose == "hop") { pitch = 1; bob -= (float)Math.Sin(t * Math.PI) * 12; roll += (float)Math.Sin(t * Math.PI * 2) * 4; }
            else if (pose == "trick") Tricks.Pose(id, t, ref yaw, ref pitch, ref bob, ref roll);
            else
            {
                yaw = (int)Math.Round(2 + 1.65f * Math.Sin(seconds * (.38f + id * .045f) + id * 1.7f));
                if (Math.Sin(seconds * (.25f + id * .03f) + id) > .94f) pitch = 1;
            }
            yaw = Math.Max(0, Math.Min(4, yaw));
            pitch = Math.Max(0, Math.Min(2, pitch));
            GraphicsState canvas = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.Bilinear;
                if (left) { g.TranslateTransform(160, 0); g.ScaleTransform(-1, 1); }
                GraphicsState pet = g.Save();
                try
                {
                    g.TranslateTransform(80, 81 + bob); g.RotateTransform(roll);
                    g.DrawImage(atlas, new RectangleF(-70, -70, 140, 140),
                        new Rectangle(yaw * Cell, pitch * Cell, Cell, Cell), GraphicsUnit.Pixel);
                }
                finally { g.Restore(pet); }
                if (pose == "trick") Tricks.Draw(g, id, t);
                else if (pose == "love")
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float p = (t + i * .33f) % 1;
                        DrawHeart(g, 100 + i * 12 + (float)Math.Sin(p * 6 + i) * 7, 72 - p * 55,
                            5 + i, Color.FromArgb((int)(210 * (1 - p)), 239, 124, 150));
                    }
                }
                else if (pose == "sleep")
                {
                    using (Font font = new Font("Segoe UI", 11, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (Brush brush = new SolidBrush(Color.FromArgb(160, 122, 164, 151)))
                        for (int i = 0; i < 3; i++)
                        {
                            float p = (seconds * .25f + i * .34f) % 1;
                            g.DrawString("z", font, brush, 107 + p * 25 + i * 4, 62 - p * 42);
                        }
                }
                else if (pose == "wave")
                {
                    using (Pen pen = new Pen(Color.FromArgb(115, 234, 160, 113), 2))
                    {
                        float swish = (float)Math.Sin(t * Math.PI * 5) * 3;
                        g.DrawArc(pen, 115 + swish, 54, 13, 19, -70, 90);
                        g.DrawArc(pen, 120 + swish, 49, 16, 28, -70, 80);
                    }
                }
            }
            finally { g.Restore(canvas); }
        }
    }

    static void DrawHeart(Graphics g, float x, float y, float scale, Color color)
    {
        using (GraphicsPath path = new GraphicsPath())
        using (Brush brush = new SolidBrush(color))
        {
            path.AddBezier(x, y + scale * .7f, x - scale * 1.5f, y, x - scale * .4f, y - scale, x, y - scale * .25f);
            path.AddBezier(x, y - scale * .25f, x + scale * .4f, y - scale, x + scale * 1.5f, y, x, y + scale * .7f);
            g.FillPath(brush, path);
        }
    }
}
