using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

/// Hand-drawn extras around the character: speech bubble, Zzz, hearts, stars, tap marks. Canvas units, y up.
static class Effects
{
    static readonly Color White = Style.Rgb("FAFAF7");
    static readonly FontFamily Bubble = new[] { "Comic Sans MS", "Segoe Print", "Segoe UI Black", "Segoe UI" }.Select(n => { try { return new FontFamily(n); } catch (ArgumentException) { return null; } }).FirstOrDefault(f => f != null) ?? FontFamily.GenericSansSerif;

    /// The hand-written font only knows European letters, and GDI+ doesn't look for others by itself.
    static FontFamily BubbleFor(string s)
    {
        foreach (char c in s ?? "")
        {
            string n = c >= 0x3040 && c < 0x3100 ? "Yu Gothic UI" : c >= 0x2E80 && c < 0xA000 || c >= 0xFF00 && c < 0xFFEF ? (Lang.Now.code.StartsWith("ja") ? "Yu Gothic UI" : "Microsoft YaHei") : c >= 0xAC00 && c < 0xD7B0 ? "Malgun Gothic" : c >= 0x0900 && c < 0x0E00 ? "Nirmala UI" : c >= 0x0E00 && c < 0x0F00 ? "Leelawadee UI" : null;
            if (n == null) continue;
            lock (fonts) { if (!fonts.TryGetValue(n, out var f)) { try { f = new FontFamily(n); } catch (ArgumentException) { f = FontFamily.GenericSansSerif; } fonts[n] = f; } return f; }
        }
        return Bubble;
    }
    static readonly System.Collections.Generic.Dictionary<string, FontFamily> fonts = new System.Collections.Generic.Dictionary<string, FontFamily>();

    public static bool Active(Animator a) => a.toyShow > 0.02f || a.act == Act.leftPaw || a.act == Act.rightPaw || a.act == Act.bothPaws || a.act == Act.sleep || a.act == Act.meow || a.act == Act.purr || a.act == Act.fall;

    /// Drawn before the cat: the far side of the halo, and a burning tail right behind the head.
    public static void Behind(Graphics g, Animator a, RigFrame f, Style s)
    {
        if (!a.driven && a.toy == Plaything.vacuum && a.toyShow > 0.02f) { var st = g.Save(); g.TranslateTransform(Rig.OriginX, Rig.OriginY); Vacuum.Paint(g, a.heading + a.spin, a.toyShow, a.time); g.Restore(st); }
        if (s.animal == Animal.picture) return;
        if (s.halo) Halo(g, a, f, s, false);
        if (s.fireTail && f.tailBehind) Fire(g, a, f, s);
    }
    public static bool HasBehind(Animator a, Style s) => !a.driven && a.toy == Plaything.vacuum && a.toyShow > 0.02f || s.animal != Animal.picture && (s.halo || s.fireTail);

    static Color Mix(Color a, Color b, double t) => Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// A glowing ring. Half of it is behind the head and half in front.
    static void Halo(Graphics g, Animator a, RigFrame f, Style s, bool front)
    {
        double show = 1 - a.pose.tuck; if (f.halo == null || show < 0.03) return;
        var c = Style.Rgb(s.haloColor); int n = f.halo.Length; float mid = f.halo.Average(p => p.y);
        // Where it crosses from back to front
        int from = 0; for (int i = 0; i < n; i++) if ((f.halo[i].y < mid) == front && (f.halo[(i + n - 1) % n].y < mid) != front) from = i;
        var pts = Enumerable.Range(-1, n / 2 + 2).Select(i => f.halo[(from + i + n) % n]).Select(p => new PointF(p.x, p.y)).ToArray();
        void Ring(float w, Color k) { using (var p = new Pen(k, w) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts); }
        double beat = 0.85 + 0.15 * Math.Sin(a.time * 3);
        if (!front) foreach (float w in new[] { 15f, 11f, 8f }) using (var p = new Pen(Fade(c, 0.13 * beat * show), w) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, f.halo.Select(q => new PointF(q.x, q.y)).ToArray());
        Ring(4.6f, Fade(Mix(c, Color.FromArgb(120, 60, 0), 0.25), show)); Ring(3.5f, Fade(c, show)); Ring(1.4f, Fade(Mix(c, Color.White, 0.75), show));
    }

    /// Flames on the last part of the tail. Their size comes from the tail itself: how thick it is, and how long.
    static void Fire(Graphics g, Animator a, RigFrame f, Style s)
    {
        float t = a.time; int n = f.tail.Length; var c = Style.Rgb(s.fireColor);
        // Flames are left behind a little when the cat moves.
        double lx = Math.Max(-24, Math.Min(24, -a.wind.x * 0.075)), ly = Math.Max(-9, Math.Min(5, -a.wind.y * 0.04));
        var tongues = new System.Collections.Generic.List<(float x, float y, float r, float h, float p)>(); var tip = f.tail[n - 1];
        float R, high;      // of the big flame at the end
        if (n == 1)
        {   // a short tail burns all over
            R = 3 + f.tailR[0] * 0.8f; high = R * 3.6f;
            foreach (int side in new[] { -1, 1 }) tongues.Add((tip.x + side * R * 0.62f, tip.y, R * 0.66f, high * (side < 0 ? 0.62f : 0.55f), 3 + side));
            tongues.Add((tip.x, tip.y, R, high, 0));
        }
        else
        {
            int first = n / 2; float wide = f.tailR.Skip(first).Max(), size = 0.6f + 0.4f * s.tail;
            R = (f.tailR[n - 1] + Math.Min(wide, 4 + wide * 0.35f) * 0.85f + 0.8f) * size; high = R * 3.6f; high = Math.Min(high, Math.Max(16, (Rig.CanvasH - 6 - tip.y) / 1.25f));
            for (int i = first; i < n - 1; i++)
            {
                float at = (i - first) / (float)(n - 1 - first), r = (f.tailR[i] * 1.08f + 0.7f) * Math.Min(1, 0.45f + at * 2.2f), h = high * (0.24f + 0.5f * at);
                var q = f.tail[i]; tongues.Add((q.x, q.y, r, Math.Max(h, r * 1.5f), i * 1.7f));
                // A bushy tail gets small flames along its edges too
                if (r > 6 && i % 2 == 0) { var d = f.tail[i + 1]; float dx = d.x - q.x, dy = d.y - q.y, l = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy)), side = i % 4 == 0 ? 1 : -1; tongues.Add((q.x - dy / l * r * 0.62f * side, q.y + dx / l * r * 0.62f * side, r * 0.5f, r * 1.9f, i * 2.3f)); }
            }
            tongues.Add((tip.x, tip.y, R, high, 0));
        }
        float bulk = R / 7.4f;      // 1 for an ordinary cat
        void Tongue(float x, float y, float r, float h, float p, float k, Color col)
        {
            float beat = 1 + 0.16f * Sin(t * 13 + p * 3) + 0.09f * Sin(t * 23 + p); h *= beat * k; r *= k; y -= r * 0.15f;
            float sway = Sin(t * 8.5 + p * 2) * Math.Min(3.4f, r * 0.36f); var top = new PointF(x + sway + (float)lx * k * h / 27, y + h + (float)ly * k);
            using (var path = new GraphicsPath()) using (var b = new SolidBrush(col))
            {
                path.AddArc(x - r, y - r, 2 * r, 2 * r, 180, 180);
                path.AddBezier(new PointF(x + r, y), new PointF(x + r * 1.05f, y + h * 0.42f), new PointF(top.X + r * 0.1f - sway * 0.8f, top.Y - h * 0.32f), top);
                path.AddBezier(top, new PointF(top.X - r * 0.35f - sway * 0.8f, top.Y - h * 0.36f), new PointF(x - r * 1.1f, y + h * 0.42f), new PointF(x - r, y));
                path.CloseFigure(); g.FillPath(b, path);
            }
        }
        using (var glow = new GraphicsPath())
        {
            float r = (27 + Sin(t * 11) * 1.2f) * bulk, cx = tip.x + (float)lx * 0.3f, cy = tip.y + 8 * bulk; r = Math.Max(8, Math.Min(Math.Min(r, Rig.CanvasH - 1 - cy), Math.Min(Rig.CanvasW - 1 - cx, cx - 1))); glow.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
            using (var b = new PathGradientBrush(glow) { CenterColor = Fade(c, 0.34), SurroundColors = new[] { Fade(c, 0) } }) g.FillPath(b, glow);
        }
        foreach (var (k, col) in new[] { (1f, c), (0.7f, Mix(c, Color.FromArgb(255, 205, 40), 0.65)), (0.4f, Mix(c, Color.FromArgb(255, 250, 215), 0.92)) })
            foreach (var q in tongues) Tongue(q.x, q.y, q.r, q.h, q.p, k, col);
        for (int i = 0; i < 5; i++)     // sparks
        {
            float q = (t * 1.15f + i * 0.2f) % 1, side = Sin(i * 2.4 + Math.Floor(t * 1.15 + i * 0.2) * 1.9), r = 1.7f * (1 - q) * Math.Min(1.5f, 0.4f + 0.6f * bulk);
            using (var b = new SolidBrush(Fade(i % 2 == 0 ? c : Mix(c, Color.FromArgb(255, 205, 40), 0.7), 1.4 * (1 - q)))) g.FillEllipse(b, tip.x + side * (5 + 7 * q) * bulk + (float)lx * (0.6f + q) - r, tip.y + (14 + 30 * q) * Math.Min(1.4f, bulk) + (float)ly * q - r, 2 * r, 2 * r);
        }
    }

    /// Sets up `g` so that canvas units, y up, land on the picture.
    public static void Setup(Graphics g, int h, float scale, float ox = 0, float oy = 0)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.ResetTransform(); g.TranslateTransform(-ox * scale, h + oy * scale); g.ScaleTransform(scale, -scale);
    }
    static float Sin(double x) => (float)Math.Sin(x);
    static float Cos(double x) => (float)Math.Cos(x);
    static Color Fade(Color c, double k) => Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, k))), c);
    static Color Grey(double w, double k) => Fade(Color.FromArgb((int)(w * 255), (int)(w * 255), (int)(w * 255)), k);

    public static void Draw(Graphics g, Animator a, RigFrame f, Style s, bool bones = false)
    {
        float t = a.t, hx = f.head.x, hy = f.head.y, top = f.earTop.y; var accent = Style.Rgb(s.accent);
        if (s.animal != Animal.picture)
        {
            if (s.fireTail && !f.tailBehind) Fire(g, a, f, s);
            if (s.halo) Halo(g, a, f, s, true);
        }
        if (a.toyShow > 0.02f) Toys.Draw(g, a);
        switch (a.act)
        {
            case Act.leftPaw: case Act.rightPaw: case Act.bothPaws:
            {
                float k = (t - 0.09f) / 0.3f; if (k <= 0 || k >= 1) break;
                double way = Math.Atan2(Math.Sin(a.heading) * 0.42, Math.Cos(a.heading));
                for (int i = -2; i <= 2; i++)
                {
                    double q = way + i * 0.5; float r0 = 9 + 7 * k, r1 = r0 + 7 * (1 - k * 0.6f), ux = Cos(q), uy = Sin(q) * 0.75f;
                    Line(g, new[] { new PointF(f.paw.x + ux * r0, f.paw.y + uy * r0), new PointF(f.paw.x + ux * r1, f.paw.y + uy * r1) }, Grey(0.1, 1 - k), 1.7f, Fade(White, 0.8 * (1 - k)));
                }
                break;
            }
            case Act.sleep when t > 1.2f:
                for (int i = 0; i < 3; i++)
                {
                    float k = ((t - 1.2f) / 2.7f + i / 3f) % 1;
                    Text(g, "Z", hx + 12 + 17 * k + Sin(k * 7) * 2, top + 2 + 36 * k, 9 + 9 * k, Grey(0.15, Math.Min(1, k * 6) * (1 - k)), White, 0.15f);
                }
                break;
            case Act.meow:
            {
                float pop = Math.Min(1, t / 0.13f), fade = Math.Max(0, (t - 0.88f) / 0.22f), size = (0.62f + 0.5f * a.loudness) * (pop < 1 ? pop * 1.12f : 1) * (1 - fade * 0.35f), al = 1 - fade;
                if (size <= 0.05f) break;
                float left = Math.Cos(a.heading) > 0.2 ? 1 : -1, w = Math.Max(60, Width(s.Says, 23) + 28), half = w / 2 * size;
                float x = Math.Min(Math.Max(hx + left * 26, half + 4), Rig.CanvasW - half - 4), y = Math.Min(top + 24, Rig.CanvasH - 21);
                var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(size, size);
                foreach (var (dx, dy, r) in new[] { (-left * 14, -24f, 4.2f), (-left * 18, -32f, 2.6f) }) Oval(g, new RectangleF(dx - r, dy - r * 0.85f, 2 * r, 1.7f * r), 2, al);
                g.RotateTransform((Sin(t * 18) * 0.02f + 0.02f) * 57.3f);
                Oval(g, new RectangleF(-w / 2, -17, w, 34), 3, al);
                Text(g, s.Says, 0, 0, 23, Grey(0.04, al), null, 0.03f); g.Restore(st);
                break;
            }
            case Act.purr:
            {
                for (int i = 0; i < 4; i++)
                {
                    float k = t / 1.5f - i * 0.16f; if (k <= 0 || k >= 1) continue;
                    Heart(g, hx + (i % 2 == 0 ? 1 : -1) * (17 + i * 4) + Sin(k * 8) * 2, top - 8 + 34 * k, 5.5f + i % 3 * 1.6f, Fade(accent, 1 - k * k), Fade(White, 1 - k * k));
                }
                float v = Sin(t * 45);
                foreach (int side in new[] { -1, 1 }) for (int i = 0; i < 2; i++)
                    {
                        float x = 120 + side * ((i == 0 ? 46 : 51) + v), c = x + side * 10 / 3f;
                        using (var p = Round(Grey(0.45, i == 0 ? 0.75 : 0.35), 1.6f)) g.DrawBezier(p, x, 82, c, 89.3f, c, 96.7f, x, 104);
                    }
                break;
            }
            case Act.fall when t > 0.8f:
            {
                double fade = Math.Min(1, (t - 0.8) * 5) * Math.Min(1, Math.Max(0, (2.6 - t) * 4));
                for (int i = 0; i < 5; i++) { double q = i / 5.0 * 2 * Math.PI + t * 4; Star(g, hx + Cos(q) * 23, hy + 27 + Sin(q) * 7, 4.2f - Sin(q), Fade(accent, fade), Fade(White, fade)); }
                break;
            }
        }
        if (!bones) return;
        var cols = new[] { "E8536B", "4FB3E0", "E8536B", "4FB3E0", "9A6BE8", "E5B437", "62D08C", "62D08C" };
        for (int i = 0; i < f.bones.Count; i++)
        {
            var col = Style.Rgb(cols[i % 8]); var pts = f.bones[i].Select(p => new PointF(p.x, p.y)).ToArray();
            Line(g, pts, col, 1.3f, null);
            using (var p = new Pen(col, 0.7f)) foreach (var q in pts) { g.FillEllipse(Brushes.White, q.X - 1.5f, q.Y - 1.5f, 3, 3); g.DrawEllipse(p, q.X - 1.5f, q.Y - 1.5f, 3, 3); }
        }
    }

    static Pen Round(Color c, float w) => new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    static void Line(Graphics g, PointF[] p, Color c, float w, Color? halo)
    {
        if (halo is Color h) using (var q = Round(h, w + 2.4f)) g.DrawLines(q, p);
        using (var q = Round(c, w)) g.DrawLines(q, p);
    }
    static void Oval(Graphics g, RectangleF r, float w, float al)
    {
        using (var b = new SolidBrush(Fade(Color.White, al))) g.FillEllipse(b, r);
        using (var p = new Pen(Grey(0.04, al), w)) g.DrawEllipse(p, r);
        if (r.Width > 30) using (var p = new Pen(Grey(0.04, al), w * 0.55f)) { var q = r; q.Inflate(0.6f, -1); q.Offset(1.1f, -0.8f); g.DrawEllipse(p, q); }
    }
    static float Width(string s, float size) { using (var p = new GraphicsPath()) { p.AddString(s, BubbleFor(s), (int)FontStyle.Bold, size, new PointF(0, 0), StringFormat.GenericTypographic); return p.GetBounds().Width; } }
    static void Text(Graphics g, string s, float x, float y, float size, Color c, Color? halo, float tilt)
    {
        if (string.IsNullOrEmpty(s) || c.A == 0) return;
        using (var p = new GraphicsPath())
        {
            p.AddString(s, BubbleFor(s), (int)FontStyle.Bold, size, new PointF(0, 0), StringFormat.GenericTypographic);
            var b = p.GetBounds(); var st = g.Save();
            g.TranslateTransform(x, y); g.RotateTransform(tilt * 57.3f); g.ScaleTransform(1, -1); g.TranslateTransform(-b.X - b.Width / 2, -b.Y - b.Height / 2);
            if (halo is Color h) using (var q = Round(Fade(h, c.A / 255.0 * 0.9), size * 0.2f)) g.DrawPath(q, p);
            using (var q = new SolidBrush(c)) g.FillPath(q, p);
            g.Restore(st);
        }
    }
    static void Shape(Graphics g, GraphicsPath p, Color c, Color halo) { using (var q = Round(halo, 2.4f)) g.DrawPath(q, p); using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    static void Heart(Graphics g, float x, float y, float r, Color c, Color halo)
    {
        PointF Q(float a, float b) => new PointF(x + a * r, y + b * r);
        using (var p = new GraphicsPath()) { p.AddBezier(Q(0, -0.9f), Q(-1.5f, 0.1f), Q(-0.8f, 1.25f), Q(0, 0.5f)); p.AddBezier(Q(0, 0.5f), Q(0.8f, 1.25f), Q(1.5f, 0.1f), Q(0, -0.9f)); p.CloseFigure(); Shape(g, p, c, halo); }
    }
    static void Star(Graphics g, float x, float y, float r, Color c, Color halo)
    {
        using (var p = new GraphicsPath())
        {
            p.AddPolygon(Enumerable.Range(0, 10).Select(i => { double q = i / 10.0 * 2 * Math.PI + Math.PI / 2; float k = i % 2 == 0 ? r : r * 0.48f; return new PointF(x + Cos(q) * k, y + Sin(q) * k); }).ToArray());
            Shape(g, p, c, halo);
        }
    }
}
