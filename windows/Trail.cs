using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using static M;

/// What the character leaves behind while it runs.
enum Trail { none, stars, ribbon, paws, snow }

/// Everything of a trail that is still visible. Works in points, y up.
sealed class Wake
{
    sealed class Bit { public P2 p; public double vx, vy, age, life; public float r, turn, spin; public bool light; }
    readonly List<Bit> bits = new List<Bit>(); readonly List<(P2 p, double t)> path = new List<(P2, double)>();
    // Snow: a small patch wherever a paw comes down, and the print left in it when the paw moves on.
    sealed class Print { public P2 p; public double age; public float turn, seed, size = 1; }
    sealed class Rut { public P2 a, b; public double age; }                    // a stretch of snow ploughed by a braced paw
    const double Melt = 1.3;          // as long as a paw print lasts
    readonly List<Print> prints = new List<Print>(); readonly Print[] under = new Print[4];
    readonly List<Rut> ruts = new List<Rut>(); readonly P2?[] plough = new P2?[2]; readonly P2[] heap = new P2[2], heapAt = new P2[2];    // which way it is dragged, and each braced paw seen from the cat
    double piled; P2 stands;                               // how much snow is heaped up (0 to 1), and where the cat is
    bool ploughing;
    readonly bool[] raised = new bool[2];    // a front paw lifted to strike
    const double Stride = 30;       // the widest gap between prints while running, in rig units
    double gap;                     // how far it has gone since the last print
    Trail kind; string colour = "FFD23F"; double clock, owed, unit = 1; bool left;
    const double Fresh = 0.42;      // how long the ribbon is, in seconds
    public bool Empty => bits.Count == 0 && path.Count < 2 && prints.Count == 0 && ruts.Count == 0;
    public void Clear() { bits.Clear(); path.Clear(); prints.Clear(); ruts.Clear(); Array.Clear(under, 0, 4); Array.Clear(plough, 0, 2); Array.Clear(raised, 0, 2); ploughing = false; piled = 0; owed = gap = 0; }

    /// `feet`: where the cat stands. `move`: its speed. `drift` carries everything along, for the preview, where the cat runs on the spot. `k`: points per rig unit.
    public void Step(double dt, Style s, P2 feet, double k, P2 move, P2 drift = default, List<V3> soles = null, Act act = Act.idle, float heading = 0)
    {
        var now = s.animal == Animal.picture ? Trail.none : s.trail; if (now != kind) { Clear(); kind = now; }
        clock += dt; unit = k; colour = s.trailColor;
        foreach (var b in bits) { b.age += dt; double f = Math.Exp(-2.5 * dt); b.vx *= f; b.vy *= f; b.p.x += (b.vx + drift.x) * dt; b.p.y += (b.vy + drift.y) * dt; b.turn += b.spin * (float)dt; }
        bits.RemoveAll(b => b.age > b.life);
        for (int i = 0; i < path.Count; i++) path[i] = (new P2(path[i].p.x + drift.x * dt, path[i].p.y + drift.y * dt), path[i].t);
        path.RemoveAll(q => clock - q.t > Fresh);
        foreach (var q in prints) { q.age += dt; q.p.x += drift.x * dt; q.p.y += drift.y * dt; }
        prints.RemoveAll(q => q.age > Melt);
        foreach (var q in ruts) { q.age += dt; q.a.x += drift.x * dt; q.a.y += drift.y * dt; q.b.x += drift.x * dt; q.b.y += drift.y * dt; }
        ruts.RemoveAll(q => q.age > Melt);
        for (int i = 0; i < 2; i++) if (plough[i] is P2 last) plough[i] = new P2(last.x + drift.x * dt, last.y + drift.y * dt);
        double speed = hypot(move.x, move.y) / k, went = speed * dt;
        if (kind == Trail.none) return;
        if (went > 700) { Clear(); return; }                        // jumped to another screen
        if (kind == Trail.ribbon) { if (speed > 45 || path.Count > 0 && speed > 12) path.Add((new P2(feet.x, feet.y + 25 * k), clock)); return; }
        if (kind == Trail.snow) { Tread(dt, feet, k, move, speed, soles, act, heading); return; }
        if (speed < 70) return;
        owed += went / (kind == Trail.paws ? 19 : 8.5);
        while (owed >= 1)
        {
            owed--; double u = random(0, 1); var at = new P2(feet.x - move.x * dt * u, feet.y - move.y * dt * u);
            if (kind == Trail.paws)
            {
                left = !left; double n = speed * k; P2 way = new P2(move.x / n, move.y / n);
                bits.Add(new Bit { p = new P2(at.x - way.y * (left ? 7 : -7) * k, at.y + way.x * (left ? 4 : -4) * k), life = 1.3, r = 5.2f, turn = (float)Math.Atan2(way.y / 0.55, way.x) });
            }
            else bits.Add(new Bit { p = new P2(at.x + random(-13, 13) * k, at.y + random(6, 48) * k), vx = move.x * 0.12 + random(-16, 16) * k, vy = move.y * 0.12 + random(-20, 12) * k, life = random(0.45, 0.95), r = (float)random(3.2, 7.4), turn = (float)random(-0.5, 0.5), spin = (float)random(-2.5, 2.5), light = random(0, 1) < 0.35 });
        }
    }

    void Tread(double dt, P2 feet, double k, P2 move, double speed, List<V3> soles, Act act, float heading)
    {
        ploughing = false; stands = feet; if (soles == null) return;
        bool tapping = act == Act.leftPaw || act == Act.rightPaw || act == Act.bothPaws, dragging = act == Act.drag && speed > 15;
        int before = prints.Count; double went = gap;
        for (int i = 0; i < 4 && i < soles.Count; i++)
        {
            var s = soles[i]; var at = new P2(feet.x + (s.x - Rig.OriginX) * k, feet.y + (s.y - Rig.OriginY) * k);
            if (i < 2)
            {
                // A tap: the paw goes up, and where it slaps down it leaves a deeper print, moving or not.
                if (tapping && (act == Act.bothPaws || act == (i == 0 ? Act.leftPaw : Act.rightPaw)))
                {
                    if (s.z > 11) raised[i] = true;
                    else if (raised[i] && s.z <= 8.5f)
                    {
                        raised[i] = false; under[i] = new Print { p = at, size = 1.4f, turn = (float)Math.Atan2(Math.Sin(heading) * 0.42, Math.Cos(heading)), seed = (float)random(0, 6.28) }; prints.Add(under[i]);
                        for (int n = 0; n < 5; n++) Fleck(at, k);
                    }
                    continue;
                }
                raised[i] = false;
                // Dragging: the braced front paws plough two furrows, with a little snow heaped up ahead of them.
                if (dragging)
                {
                    // A hand never moves a mouse quite straight, and the heap sits far out in front, so where it goes and where the paw is are eased.
                    double v = hypot(move.x, move.y), turn = piled > 0 ? 1 - Math.Exp(-5 * dt) : 1, settle = piled > 0 ? 1 - Math.Exp(-10 * dt) : 1;
                    double wx = heap[i].x + (move.x / v - heap[i].x) * turn, wy = heap[i].y + (move.y / v - heap[i].y) * turn, wl = Math.Max(0.001, hypot(wx, wy)); heap[i] = new P2(wx / wl, wy / wl);
                    heapAt[i] = new P2(heapAt[i].x + (at.x - feet.x - heapAt[i].x) * settle, heapAt[i].y + (at.y - feet.y - heapAt[i].y) * settle);
                    ploughing = true; under[i] = null;
                    if (!(plough[i] is P2 from) || hypot(at.x - from.x, at.y - from.y) > 90 * k) plough[i] = at;
                    else if (hypot(at.x - from.x, at.y - from.y) >= 6 * k)
                    {
                        ruts.Add(new Rut { a = from, b = at }); plough[i] = at;
                        if (random(0, 1) < 0.35) Fleck(new P2(at.x + heap[i].x * 15 * k, at.y + heap[i].y * 15 * k), k);
                    }
                    continue;
                }
                plough[i] = null;
            }
            if (s.z > 8.5f) { under[i] = null; continue; }          // in the air
            if (speed < 25 || under[i] != null && hypot(at.x - under[i].p.x, at.y - under[i].p.y) < 20 * k) continue;
            var near = prints.FindLast(q => q.age < 0.6 && hypot(at.x - q.p.x, (at.y - q.p.y) * 1.7) < 15 * k); if (near != null) { under[i] = near; continue; }     // a hind paw lands where the fore paw was
            under[i] = new Print { p = at, turn = (float)Math.Atan2(move.y, move.x), seed = (float)random(0, 6.28) }; prints.Add(under[i]);
            if (speed > 170) for (int n = 0; n < 2; n++) Fleck(at, k);      // running throws a little of it up
        }
        // The heap grows and settles instead of popping in and out when the drag stops and starts.
        piled = Math.Max(0, Math.Min(1, piled + (ploughing ? dt / 0.12 : -dt / 0.25)));
        // A running paw comes down so seldom for the ground it covers that the line of prints would break. Fill it in.
        if (speed <= 170) { gap = 0; return; }
        if (prints.Count > before) { gap = 0; return; }
        double far = hypot(move.x, move.y); P2 way = new P2(move.x / far, move.y / far);
        gap = went + far * dt;
        while (gap >= Stride * k)
        {
            gap -= Stride * k; left = !left; double side = (left ? 7 : -7) * k;
            prints.Add(new Print { p = new P2(feet.x - way.x * gap - way.y * side, feet.y - way.y * gap + way.x * side * 0.55), turn = (float)Math.Atan2(move.y, move.x), seed = (float)random(0, 6.28) });
        }
    }

    void Fleck(P2 at, double k) => bits.Add(new Bit { p = new P2(at.x + random(-6, 6) * k, at.y + random(2, 8) * k), vx = random(-35, 35) * k, vy = random(15, 55) * k, life = random(0.35, 0.65), r = (float)random(2.2, 4), turn = (float)random(0, 3), spin = (float)random(-3, 3) });

    /// The snow itself, for the painter that also draws the powers.
    public List<Spark> Snow()
    {
        if (kind != Trail.snow) return null; var l = new List<Spark>(); var c = Style.Rgb("8FB8E6");     // snow keeps its own colour; this one edges the flakes
         float k = (float)unit;
        void Add(P2 p, float r, Glow g, float turn, float a) => l.Add(new Spark { ax = (float)p.x, ay = (float)p.y, bx = (float)p.x, by = (float)p.y, ra = r, rb = r, r = c.R / 255f, g = c.G / 255f, b = c.B / 255f, a = a, turn = turn, kind = g });
        void Line(P2 from, P2 to, float r, string hex, float a) { var t = Style.Rgb(hex); l.Add(new Spark { ax = (float)from.x, ay = (float)from.y, bx = (float)to.x, by = (float)to.y, ra = r, rb = r, r = t.R / 255f, g = t.G / 255f, b = t.B / 255f, a = a, kind = Glow.bank }); }
        // Furrows are built in layers over all their stretches, so no stretch leaves a seam on the next: the blue edge, the
        // bank of snow, then the groove. They melt by narrowing, which keeps the joints from showing as beads.
        foreach (var (hex, wide, lasts) in new[] { ("99BDE3", 5.6f, 0.5f), ("F7FAFF", 4.3f, 0.5f), ("B3CFEF", 2.3f, 0.45f), ("8FB4E2", 1.3f, 0.4f) })
            foreach (var q in ruts) { float left = clamp01((float)((Melt - q.age) / lasts)); if (left > 0) Line(q.a, q.b, wide * k * (0.3f + 0.7f * left), hex, clamp01(left * 3)); }
        foreach (var q in prints)                                   // all the patches first, so that none covers a print
            Add(q.p, 9 * q.size * k * (float)(0.55 + 0.45 * min(1, (float)(q.age / 0.09))), Glow.drift, q.seed, clamp01((float)((Melt - q.age) / 0.5)));
        foreach (var q in prints) if (q.age > 0.06) Add(q.p, 6 * q.size * k, Glow.print, q.turn, clamp01((float)((Melt - q.age) / 0.45)));
        if (piled > 0) for (int i = 0; i < 2; i++)                  // snow pushed up in front of each braced paw, clear of the cat's outline
        {
            P2 way = heap[i], from = new P2(stands.x + heapAt[i].x, stands.y + heapAt[i].y); float a = (float)piled, big = k * (0.6f + 0.4f * a); P2 Ahead(double f, double side) => new P2(from.x + (way.x * f - way.y * side) * k, from.y + (way.y * f + way.x * side) * 0.6 * k);     // the floor is seen at a slant
            double out_ = i == 0 ? 1 : -1;
            Add(Ahead(13, 4 * out_), 6.5f * big, Glow.drift, 4 + i, a); Add(Ahead(14, -3 * out_), 5 * big, Glow.drift, 2.2f, a); Add(Ahead(8, 0), 11.5f * big, Glow.drift, 1.3f + i, a);
        }
        foreach (var b in bits) Add(b.p, b.r * k, Glow.flake, b.turn, clamp01((float)((1 - b.age / b.life) * 2)));
        return l;
    }

    /// Drops the oldest parts until the rest fits in a picture `most` points wide and high.
    public bool Bounds(double most, out double l, out double r, out double b, out double t)
    {
        double x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9, m = 16 * unit;
        bool Fits(P2 p) { double a = Math.Min(x0, p.x - m), c = Math.Max(x1, p.x + m), d = Math.Min(y0, p.y - m), e = Math.Max(y1, p.y + m); if (c - a > most || e - d > most) return false; x0 = a; x1 = c; y0 = d; y1 = e; return true; }
        for (int i = path.Count - 1; i >= 0; i--) if (!Fits(path[i].p)) { path.RemoveRange(0, i + 1); break; }
        if (piled > 0) for (int i = 0; i < 2; i++) Fits(new P2(stands.x + heapAt[i].x + heap[i].x * 26 * unit, stands.y + heapAt[i].y + heap[i].y * 26 * unit));
        for (int i = ruts.Count - 1; i >= 0; i--) if (!Fits(ruts[i].a) || !Fits(ruts[i].b)) { ruts.RemoveRange(0, i + 1); break; }
        for (int i = prints.Count - 1; i >= 0; i--) if (!Fits(prints[i].p)) { prints.RemoveRange(0, i + 1); break; }
        for (int i = bits.Count - 1; i >= 0; i--) if (!Fits(bits[i].p)) { bits.RemoveRange(0, i + 1); break; }
        l = x0; r = x1; b = y0; t = y1; return !Empty;
    }

    public void Draw(Graphics g)
    {
        var c = Style.Rgb(colour); float k = (float)unit;
        if (path.Count > 2)
        {
            Band(g, Color.FromArgb(70, c), 25 * k); Band(g, c, 15 * k); Band(g, Mix(c, Color.White, 0.6f), 6 * k);
        }
        foreach (var b in bits) if (kind != Trail.snow)
        {
            float q = (float)(b.age / b.life), x = (float)b.p.x, y = (float)b.p.y;
            if (kind == Trail.paws) Paw(g, x, y, b.r * k, b.turn, Color.FromArgb((int)(215 * clamp01((1 - q) * 1.6f)), c));
            else Twinkle(g, x, y, b.r * k * (1 - q * q) * min(1, q * 9), b.turn, b.light ? Mix(c, Color.White, 0.65f) : c);
        }
    }
    static Color Mix(Color a, Color b, float t) => Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    /// The path as one shape that gets thinner towards its end.
    void Band(Graphics g, Color c, float width)
    {
        var pts = new List<(PointF p, float w)>();
        foreach (var (p, t) in path)
        {
            var q = new PointF((float)p.x, (float)p.y); if (pts.Count > 0 && hypot(q.X - pts[pts.Count - 1].p.X, q.Y - pts[pts.Count - 1].p.Y) < 1.5f) continue;
            pts.Add((q, width / 2 * (float)Math.Pow(1 - (clock - t) / Fresh, 0.8)));
        }
        int n = pts.Count; if (n < 3) return; var a = new PointF[n]; var b = new PointF[n];
        for (int i = 0; i < n; i++)
        {
            PointF from = pts[Math.Max(0, i - 1)].p, to = pts[Math.Min(n - 1, i + 1)].p; float dx = to.X - from.X, dy = to.Y - from.Y, d = max(0.001f, hypot(dx, dy)), w = max(0, pts[i].w);
            a[i] = new PointF(pts[i].p.X - dy / d * w, pts[i].p.Y + dx / d * w); b[i] = new PointF(pts[i].p.X + dy / d * w, pts[i].p.Y - dx / d * w);
        }
        using (var p = new GraphicsPath(FillMode.Winding)) using (var f = new SolidBrush(c)) { p.AddPolygon(a.Concat(b.Reverse()).ToArray()); g.FillPath(f, p); }
    }
    static void Twinkle(Graphics g, float x, float y, float r, float turn, Color c)
    {
        if (r < 0.3f) return; var pts = new PointF[8];
        for (int i = 0; i < 8; i++) { float q = turn + i * PI / 4, l = i % 2 == 0 ? r : r * 0.34f; pts[i] = new PointF(x + sin(q) * l, y + cos(q) * l); }
        using (var p = new GraphicsPath()) using (var n = new Pen(Style.Rgb("FAFAF7"), r * 0.34f) { LineJoin = LineJoin.Round }) using (var b = new SolidBrush(c)) { p.AddPolygon(pts); g.DrawPath(n, p); g.FillPath(b, p); }
    }
    static void Paw(Graphics g, float x, float y, float r, float turn, Color c)
    {
        if (c.A == 0) return; var st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(1, 0.55f); g.RotateTransform(turn * 57.29578f);
        using (var b = new SolidBrush(c))
        {
            g.FillEllipse(b, -r * 0.75f, -r * 0.72f, r * 1.25f, r * 1.44f);
            foreach (var (u, v) in new[] { (0.6f, 0.95f), (1.12f, 0.36f), (1.12f, -0.36f), (0.6f, -0.95f) }) g.FillEllipse(b, r * (u - 0.32f), r * (v - 0.29f), r * 0.64f, r * 0.58f);
        }
        g.Restore(st);
    }
    /// For the tiles in the settings.
    public static Bitmap Picture(Trail kind, string colour, int px)
    {
        var b = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b))
        {
            Effects.Setup(g, px, px / 38f); var c = Style.Rgb(colour);
            if (kind == Trail.none) using (var n = new Pen(Color.FromArgb(90, 0, 0, 0), 1.7f)) { g.DrawEllipse(n, 9.9f, 9.9f, 18.2f, 18.2f); g.DrawLine(n, 12.6f, 12.6f, 25.4f, 25.4f); }
            else if (kind == Trail.stars) { Twinkle(g, 25, 23, 9, 0.1f, c); Twinkle(g, 11, 13, 6, -0.2f, c); Twinkle(g, 11, 28, 4, 0.3f, Mix(c, Color.White, 0.5f)); }
            else if (kind == Trail.paws) { Paw(g, 9, 11, 5, 0.5f, c); Paw(g, 18, 24, 5, 0.5f, c); Paw(g, 28, 17, 5, 0.5f, c); }
            else if (kind == Trail.snow)
            {
                var w = new Wake { kind = Trail.snow, colour = colour, unit = 0.7 };
                w.prints.Add(new Print { p = new P2(12, 13), age = 0.5, turn = 0.7f, seed = 1 }); w.prints.Add(new Print { p = new P2(26, 25), age = 0.2, turn = 0.7f, seed = 4 });
                g.Flush(); var data = b.LockBits(new Rectangle(0, 0, px, px), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                Powers.Paint(data.Scan0, px, px, w.Snow(), px / 38f, 0, 0); b.UnlockBits(data);
            }
            else { var w = new Wake { clock = 1, colour = colour, unit = 0.42 }; for (int i = 0; i <= 12; i++) w.path.Add((new P2(4 + i * 2.4, 19 + 6 * Math.Sin(i * 0.5)), 1 - Fresh * (12 - i) / 12.0 * 0.98)); w.Draw(g); }
        }
        return b;
    }
}

/// The layer right under the cat, for things that stay where they are while the cat moves on: its trail, the vacuum and what a hero leaves behind.
sealed class Floor : IDisposable
{
    Layer win; bool shown; int w, h;
    public readonly Wake wake = new Wake(); public readonly Powers powers = new Powers();
    public bool Busy => shown;

    /// `S`: pixels per point.
    public void Step(double dt, Follower f, Style s, double k, double S, double alpha, Layer cat)
    {
        wake.Step(dt, s, f.pos, k, f.speed, default, f.anim.soles, f.anim.act, f.anim.heading + f.anim.spin);
        double turn = f.anim.heading; powers.Step(dt, s, f.pos, k, f.anim.act, f.cue, new P2(f.pos.x + Math.Cos(turn) * 33 * k, f.pos.y + Math.Sin(turn) * 14 * k), default, alpha < 0.3);
        var sparks = powers.Empty ? null : powers.Sparks(s, k);
        bool any = wake.Bounds(1000, out double l, out double r, out double b, out double t);
        if (f.vacuum.Seen) { var v = f.vacuum.pos; double m = 50 * k; l = any ? Math.Min(l, v.x - m) : v.x - m; r = any ? Math.Max(r, v.x + m) : v.x + m; b = any ? Math.Min(b, v.y - m) : v.y - m; t = any ? Math.Max(t, v.y + m) : v.y + m; any = true; }
        if (sparks != null && sparks.Count > 0)
        {   // Far behind a very fast cat nobody misses the last bit of it
            if (!any) { l = b = 1e9; r = t = -1e9; } double x0 = l, x1 = r, y0 = b, y1 = t; Powers.Bounds(sparks, ref x0, ref x1, ref y0, ref y1); any = true;
            l = Math.Min(l, Math.Max(x0, f.pos.x - 520)); r = Math.Max(r, Math.Min(x1, f.pos.x + 520)); b = Math.Min(b, Math.Max(y0, f.pos.y - 520)); t = Math.Max(t, Math.Min(y1, f.pos.y + 520)); if (r - l < 1 || t - b < 1) { r = Math.Max(r, l + 1); t = Math.Max(t, b + 1); }
        }
        if (!any || alpha < 0.01) { if (shown) { win.Show(false); shown = false; } return; }
        if (win == null) win = new Layer(false);
        int left = (int)Math.Floor(l * S), top = (int)Math.Floor(-t * S), nw = (int)Math.Ceiling(r * S) - left + 1, nh = (int)Math.Ceiling(-b * S) - top + 1;
        // A new picture for every size would be slow, so sizes go in steps and small changes keep the old one.
        if (nw > w || nh > h || nw + 384 < w || nh + 384 < h) { w = (nw + 127) / 128 * 128; h = (nh + 127) / 128 * 128; }
        var c = win.Canvas(w, h); c.Clear();
        using (var g = Graphics.FromImage(c.bmp))
        {
            Effects.Setup(g, h, (float)S, (float)(left / S), (float)(-(top + h) / S)); wake.Draw(g);
            if (f.vacuum.Seen) { g.TranslateTransform((float)f.vacuum.pos.x, (float)f.vacuum.pos.y); g.ScaleTransform((float)k, (float)k); Vacuum.Paint(g, f.vacuum.dir, f.vacuum.show, f.anim.time); }
        }
        Native.GdiFlush(); var snow = wake.Snow(); if (snow != null) Powers.Paint(c.bits, w, h, snow, (float)S, (float)(left / S), (float)(-(top + h) / S));
        if (sparks != null) Powers.Paint(c.bits, w, h, sparks, (float)S, (float)(left / S), (float)(-(top + h) / S));
        win.Present(left, top, alpha);
        if (!shown) { win.Show(true); win.Under(cat); shown = true; }
    }
    public void Under(Layer cat) { if (shown) win.Under(cat); }
    public void Dispose() { win?.Dispose(); win = null; shown = false; }
}
