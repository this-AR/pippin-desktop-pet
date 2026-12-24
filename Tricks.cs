using System;
using System.Drawing;
using System.Drawing.Drawing2D;

// Short, silent tricks for the eight 3D pets. Effects use the 160 x 160 pet tile.
public static class Tricks
{
    static float Clamp(float x) { return Math.Max(0, Math.Min(1, x)); }
    static float Pulse(float x) { return (float)Math.Sin(Math.PI * Clamp(x)); }
    static float Smooth(float x) { x = Clamp(x); return x * x * (3 - 2 * x); }
    static float Wave(float x) { return (float)Math.Sin(x * Math.PI * 2); }
    static int A(float x) { return (int)(255 * Clamp(x)); }

    public static void Pose(int id, float p, ref int yaw, ref int pitch, ref float bob, ref float roll)
    {
        p = Clamp(p);
        yaw = 2; pitch = 0; bob = 0; roll = 0;
        switch (id)
        {
            case 0: // A delighted nod as the flowers appear.
                pitch = p > .26f && p < .74f ? 2 : 0;
                bob = -2 * Pulse(p);
                roll = 3 * Wave(p * 1.5f);
                break;
            case 1: // Follow the yarn, then swat it.
                yaw = p < .38f ? 3 : p < .78f ? 1 : 2;
                pitch = p > .68f && p < .85f ? 2 : 0;
                bob = -4 * Pulse((p - .57f) / .34f);
                roll = 6 * Wave(p * 1.5f);
                break;
            case 2: // Look down at the berry, then savor it.
                pitch = p < .44f ? 2 : p < .77f ? 1 : 0;
                bob = 2 * Pulse(p);
                roll = 3 * Wave(p);
                break;
            case 3: // Two little bounces.
                bob = -7 * Math.Max(Pulse(p * 2), Pulse((p - .5f) * 2));
                pitch = p > .15f && p < .38f || p > .64f && p < .87f ? 1 : 0;
                roll = 5 * Wave(p * 2);
                break;
            case 4: // Wind up a sneeze, then recoil.
                yaw = p < .25f ? 2 : p < .39f ? 3 : p < .78f ? 4 : p < .9f ? 3 : 2;
                pitch = p < .48f ? 2 : p < .75f ? 1 : 0;
                bob = p > .46f ? -5 * Pulse((p - .46f) / .4f) : 2 * Pulse(p / .46f);
                roll = p > .48f ? -7 * Pulse((p - .48f) / .4f) : 0;
                break;
            case 5: // Rocket launch and gentle landing.
                pitch = p < .7f ? 1 : 0;
                bob = -7 * Pulse(p);
                roll = 6 * Wave(p);
                break;
            case 6: // Raise muzzle toward the moon.
                pitch = p > .24f && p < .86f ? 1 : 0;
                yaw = p > .4f && p < .68f ? 3 : 2;
                bob = -2 * Pulse(p);
                roll = -4 * Pulse(p);
                break;
            case 7: // Side-to-side dance.
                yaw = p < .22f ? 1 : p < .45f ? 3 : p < .68f ? 1 : p < .89f ? 3 : 2;
                bob = -3 * Math.Abs(Wave(p * 2));
                roll = 8 * Wave(p * 2);
                break;
        }
    }

    static Pen P(Color c, float w)
    {
        Pen p = new Pen(c, w); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
        p.LineJoin = LineJoin.Round; return p;
    }
    static void Ellipse(Graphics g, Color c, float x, float y, float w, float h)
    { using (Brush b = new SolidBrush(c)) g.FillEllipse(b, x, y, w, h); }
    static void Line(Graphics g, Color c, float width, float x1, float y1, float x2, float y2)
    { using (Pen p = P(c, width)) g.DrawLine(p, x1, y1, x2, y2); }
    static void Arc(Graphics g, Color c, float width, float x, float y, float w, float h, float start, float sweep)
    { using (Pen p = P(c, width)) g.DrawArc(p, x, y, w, h, start, sweep); }
    static void Poly(Graphics g, Color fill, Color edge, float width, params PointF[] pts)
    {
        using (GraphicsPath path = new GraphicsPath())
        {
            path.AddPolygon(pts);
            using (Brush b = new SolidBrush(fill)) g.FillPath(b, path);
            if (width > 0) using (Pen pen = P(edge, width)) g.DrawPath(pen, path);
        }
    }
    static void Star(Graphics g, float x, float y, float r, Color c)
    {
        PointF[] pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            float a = (float)(-Math.PI / 2 + i * Math.PI / 5);
            float d = i % 2 == 0 ? r : r * .43f;
            pts[i] = new PointF(x + (float)Math.Cos(a) * d, y + (float)Math.Sin(a) * d);
        }
        Poly(g, c, Color.FromArgb(190, 123, 102, 64), 1, pts);
    }
    static void Heart(Graphics g, float x, float y, float r, Color c)
    {
        using (GraphicsPath path = new GraphicsPath())
        {
            path.AddBezier(x, y + r, x - r * 1.4f, y + r * .1f, x - r, y - r, x, y - r * .25f);
            path.AddBezier(x, y - r * .25f, x + r, y - r, x + r * 1.4f, y + r * .1f, x, y + r);
            using (Brush b = new SolidBrush(c)) g.FillPath(b, path);
        }
    }
    static void Daisy(Graphics g, float x, float y, float size, float bloom)
    {
        if (bloom <= 0) return;
        float s = size * Smooth(bloom);
        Line(g, Color.FromArgb(90, 164, 101), 1.8f, x, 147, x, y + 3);
        for (int i = 0; i < 7; i++)
        {
            float a = (float)(Math.PI * 2 * i / 7);
            Ellipse(g, Color.FromArgb(251, 251, 232), x + (float)Math.Cos(a) * s * .58f - s * .24f,
                y + (float)Math.Sin(a) * s * .58f - s * .24f, s * .48f, s * .48f);
        }
        Ellipse(g, Color.FromArgb(246, 194, 80), x - s * .25f, y - s * .25f, s * .5f, s * .5f);
    }
    static void Note(Graphics g, float x, float y, float scale, Color c, bool doubleNote)
    {
        Ellipse(g, c, x - 5 * scale, y - 2 * scale, 9 * scale, 6 * scale);
        Line(g, c, 2 * scale, x + 3 * scale, y, x + 3 * scale, y - 18 * scale);
        if (doubleNote)
        {
            Line(g, c, 2 * scale, x + 3 * scale, y - 18 * scale, x + 16 * scale, y - 21 * scale);
            Line(g, c, 2 * scale, x + 16 * scale, y - 21 * scale, x + 16 * scale, y - 3 * scale);
            Ellipse(g, c, x + 8 * scale, y - 5 * scale, 9 * scale, 6 * scale);
        }
        else Poly(g, c, c, 0, new PointF(x + 3 * scale, y - 18 * scale), new PointF(x + 12 * scale, y - 15 * scale), new PointF(x + 4 * scale, y - 11 * scale));
    }

    public static void Draw(Graphics g, int id, float p)
    {
        if (g == null) return;
        p = Clamp(p);
        GraphicsState state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float appear = Smooth(p / .16f) * Smooth((1 - p) / .13f);
        if (appear <= 0) { g.Restore(state); return; }
        switch (id)
        {
            case 0:
                Daisy(g, 31, 127, 12, (p - .12f) / .3f);
                Daisy(g, 133, 124, 11, (p - .3f) / .3f);
                Daisy(g, 20, 137, 8, (p - .52f) / .23f);
                Star(g, 133, 65 - 10 * Pulse(p), 3.7f, Color.FromArgb(A(appear), 249, 219, 108));
                break;
            case 1:
                float yarnX = 127 - 54 * Smooth(p);
                float yarnY = 123 - 30 * Pulse(p) + 5 * Wave(p * 2);
                Arc(g, Color.FromArgb(A(appear), 170, 115, 127), 1.5f, yarnX - 9, yarnY - 21, 25, 26, 205, 165);
                Ellipse(g, Color.FromArgb(A(appear), 242, 151, 158), yarnX - 9, yarnY - 9, 18, 18);
                Arc(g, Color.FromArgb(A(appear), 185, 91, 116), 1.4f, yarnX - 6, yarnY - 6, 11, 11, 25, 170);
                Arc(g, Color.FromArgb(A(appear), 255, 219, 217), 1.3f, yarnX - 3, yarnY - 5, 9, 9, 210, 160);
                if (p > .63f) { Star(g, 122, 99, 5 * Pulse((p - .63f) / .3f), Color.FromArgb(255, 252, 219, 113)); }
                break;
            case 2:
                float berryX = 112 - 24 * Smooth((p - .12f) / .49f);
                float berryY = 117 - 24 * Smooth((p - .12f) / .49f);
                Poly(g, Color.FromArgb(A(appear), 228, 64, 91), Color.FromArgb(150, 144, 48, 60), 1,
                    new PointF(berryX - 8, berryY - 7), new PointF(berryX + 8, berryY - 7), new PointF(berryX + 5, berryY + 5), new PointF(berryX, berryY + 11), new PointF(berryX - 5, berryY + 5));
                Poly(g, Color.FromArgb(A(appear), 73, 152, 86), Color.Transparent, 0,
                    new PointF(berryX - 8, berryY - 7), new PointF(berryX - 2, berryY - 12), new PointF(berryX, berryY - 7), new PointF(berryX + 4, berryY - 12), new PointF(berryX + 8, berryY - 7));
                for (int i = 0; i < 3; i++) Ellipse(g, Color.FromArgb(A(appear), 255, 215, 123), berryX - 4 + i * 4, berryY - 1 + i % 2 * 4, 2, 2);
                if (p > .65f) Star(g, 122, 58, 4 * Pulse((p - .65f) / .32f), Color.FromArgb(255, 251, 205, 113));
                break;
            case 3:
                Heart(g, 31, 90 - 32 * p, 7 * appear, Color.FromArgb(245, 143, 169));
                Heart(g, 127, 83 - 29 * p, 6 * appear, Color.FromArgb(255, 176, 183));
                if (p > .45f) Heart(g, 141, 116 - 24 * (p - .45f), 4 * appear, Color.FromArgb(244, 123, 159));
                break;
            case 4:
                float burst = Pulse((p - .38f) / .42f);
                if (p > .38f && p < .8f)
                {
                    Poly(g, Color.FromArgb(A(burst), 255, 197, 66), Color.FromArgb(A(burst), 233, 112, 56), 1,
                        new PointF(104, 78), new PointF(130 + burst * 11, 77), new PointF(126, 87), new PointF(145 + burst * 7, 89), new PointF(125, 96));
                    Poly(g, Color.FromArgb(A(burst), 255, 233, 127), Color.Transparent, 0,
                        new PointF(120, 87), new PointF(136, 84), new PointF(127, 91));
                }
                Star(g, 137, 61 - 11 * p, 3.5f * appear, Color.FromArgb(255, 255, 194, 81));
                Star(g, 148, 76 + 5 * p, 2.6f * appear, Color.FromArgb(255, 237, 136, 70));
                Star(g, 128, 51 - 7 * p, 2.4f * appear, Color.FromArgb(255, 255, 221, 125));
                break;
            case 5:
                for (int i = 0; i < 3; i++)
                {
                    float x = 57 + i * 23;
                    float h = (16 + 10 * Pulse(p + i * .12f)) * appear;
                    Line(g, Color.FromArgb(A(appear * .65f), 89, 205, 239), 4, x, 130, x - 4, 130 + h);
                    Line(g, Color.FromArgb(A(appear), 243, 250, 255), 1.5f, x + 3, 134, x + 1, 134 + h * .6f);
                }
                Star(g, 25, 90 - 27 * p, 5 * appear, Color.FromArgb(255, 255, 223, 119));
                Star(g, 136, 102 - 41 * p, 4 * appear, Color.FromArgb(255, 255, 233, 153));
                break;
            case 6:
                float moonY = 55 - 24 * Smooth(p);
                using (GraphicsPath crescent = new GraphicsPath())
                using (Brush gold = new SolidBrush(Color.FromArgb(A(appear), 255, 206, 89)))
                {
                    crescent.AddBezier(132,moonY, 107,moonY, 111,moonY+34, 141,moonY+20);
                    crescent.AddBezier(141,moonY+20, 125,moonY+21, 121,moonY+6, 132,moonY);
                    g.FillPath(gold,crescent);
                }
                for (int i = 0; i < 3; i++)
                {
                    float x = 107 + i * 14;
                    Arc(g, Color.FromArgb(A(appear * .65f), 132, 146, 207), 1.3f, x, 69 + i * 6 - 8 * p, 9, 15, 180, 120);
                }
                Star(g, 105, 39, 2.7f * appear, Color.FromArgb(255, 250, 233, 179));
                break;
            case 7:
                Note(g, 25 + 6 * Wave(p), 66 - 24 * p, .8f * appear, Color.FromArgb(255, 145, 209, 226), true);
                Note(g, 130 - 5 * Wave(p), 84 - 34 * p, .7f * appear, Color.FromArgb(255, 243, 158, 195), false);
                Note(g, 137, 125 - 23 * p, .5f * appear, Color.FromArgb(255, 245, 218, 119), true);
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? 28 + i * 3 : 135 - i * 2;
                    float y = 123 - i * 17 - 19 * p;
                    using (Pen pen = P(Color.FromArgb(A(appear * .7f), 137, 211, 230), 1.4f)) g.DrawEllipse(pen, x, y, 5 + i, 5 + i);
                }
                break;
        }
        g.Restore(state);
    }
}
