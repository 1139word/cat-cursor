using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading.Tasks;
using static M;

enum Power { none, lightning, fire, ice, quake, shadow, stars }

/// One glowing or solid thing: a line between two points with a radius at each end.
struct Spark { public float ax, ay, bx, by, r, g, b, a, ra, rb, turn; public Glow kind; }
enum Glow { bolt, flame, flake, star, ring, smoke, rock, core, drift, print, bank }

/// What a hero leaves behind: lightning, flames, snow, stones, smoke or stars. Works in points, y up. The same as Powers.swift on the Mac.
sealed class Powers
{
    struct Tint { public float r, g, b, a; public Tint(string h, float a = 1) { var c = Style.Rgb(h); r = c.R / 255f; g = c.G / 255f; b = c.B / 255f; this.a = a; } }
    sealed class Bit { public double x, y, vx, vy, age, life, r, grow, turn, spin, fall, floor = double.NegativeInfinity; public Glow kind; public Tint c; }
    sealed class Arc { public P2[] pts; public double age, life, w; public Tint c; }
    sealed class Step1 { public P2 p; public double t; public bool on; }
    readonly List<Bit> bits = new List<Bit>(); readonly List<Arc> arcs = new List<Arc>(); readonly List<Step1> trail = new List<Step1>();
    double clock, owed, nextIdle = 1.5, strandAt; double[][] strands; Power kind;
    public bool Empty => bits.Count == 0 && arcs.Count == 0 && !trail.Any(x => x.on);
    public void Clear() { bits.Clear(); arcs.Clear(); trail.Clear(); }
    static double R(double a, double b) => random(a, b);
    static bool Coin(double p = 0.5) => random(0, 1) < p;

    /// `feet` is where the hero stands, `k` points per rig unit, `drift` moves everything (the preview runs on the spot).
    public void Step(double d, Style s, P2 feet, double k, Act act, Act? cue, P2 paw, P2 drift = default, bool quiet = false)
    {
        var power = s.animal == Animal.picture ? Power.none : s.hero; if (power != kind) { Clear(); kind = power; }
        clock += d; Tint main = new Tint(s.accent), second = new Tint(s.accessoryColor); double slow = Math.Exp(-2.2 * d);
        foreach (var b in bits)
        {
            b.age += d; b.vy -= b.fall * k * d; b.x += (b.vx + drift.x) * d; b.y += (b.vy + drift.y) * d;
            if (b.fall > 0 && b.y < b.floor) { b.y = b.floor; b.vy *= -0.35; b.vx *= 0.6; }
            b.vx *= slow; if (b.fall == 0) b.vy *= slow; b.r += b.grow * k * d; b.turn += b.spin * d;
        }
        bits.RemoveAll(b => b.age >= b.life || b.r <= 0);
        foreach (var a in arcs) { a.age += d; for (int j = 0; j < a.pts.Length; j++) { a.pts[j].x += drift.x * d; a.pts[j].y += drift.y * d; } }
        arcs.RemoveAll(a => a.age >= a.life);
        foreach (var q in trail) { q.p.x += drift.x * d; q.p.y += drift.y * d; }
        trail.RemoveAll(q => clock - q.t > 0.34);
        if (power == Power.none || quiet) return;

        var last = trail.Count > 0 ? trail[trail.Count - 1].p : feet; double dx = feet.x - last.x, dy = feet.y - last.y, dist = hypot(dx, dy), speed = dist / Math.Max(d, 0.001) / k;
        bool fast = act == Act.run || (act == Act.drag || act == Act.walk) && speed > 170;
        trail.Add(new Step1 { p = feet, t = clock, on = fast }); var body = new P2(feet.x, feet.y + 30 * k);

        if (fast && power != Power.lightning && dist < 600)
        {
            owed += Math.Min(16, dist / k / (power == Power.fire ? 3.2 : power == Power.shadow ? 4.5 : 6) + 0.25);
            while (owed >= 1)
            {
                owed--; double u = R(0, 1); var at = new P2(last.x + dx * u + R(-9, 9) * k, last.y + dy * u + R(8, 48) * k);
                switch (power)
                {
                    case Power.fire: Flame(at, k, main, second); break;
                    case Power.ice:
                        if (Coin(0.55)) bits.Add(new Bit { x = at.x, y = at.y, vx = R(-20, 20) * k, vy = R(-25, 15) * k, life = R(0.6, 1.1), r = R(3, 6.5) * k, grow = -1, turn = R(0, 3), spin = R(-2, 2), kind = Glow.flake, c = main });
                        else bits.Add(new Bit { x = at.x, y = feet.y + R(-2, 5) * k, life = 0.9, r = R(4, 8) * k, grow = -4, kind = Glow.smoke, c = new Tint("EAF8FF", 0.55f) });
                        break;
                    case Power.quake:
                        if (Coin(0.35)) Rock(at.x, feet.y + 3 * k, k, R(-60, 60) * k, R(60, 150) * k, feet.y + R(-6, 4) * k);
                        else bits.Add(new Bit { x = at.x, y = feet.y + R(0, 6) * k, vx = R(-14, 14) * k, vy = R(5, 24) * k, life = 0.55, r = R(4, 8) * k, grow = 12, kind = Glow.smoke, c = new Tint("CBB79C", 0.5f) });
                        break;
                    case Power.shadow: Smoke(at, k, main, second); break;
                    case Power.stars: bits.Add(new Bit { x = at.x, y = at.y, vx = R(-18, 18) * k, vy = R(-18, 18) * k, life = R(0.5, 1), r = R(6, 13) * k, grow = -7, turn = R(-0.4, 0.4), spin = R(-1, 1), kind = Glow.star, c = Coin(0.65) ? main : second }); break;
                }
            }
        }
        // Lightning: the path just run, redrawn with new kinks many times a second.
        if (strands == null || clock - strandAt > 0.045) { strandAt = clock; strands = Enumerable.Range(0, 4).Select(_ => Enumerable.Range(0, 64).Select(__ => R(-1, 1)).ToArray()).ToArray(); }

        // Tapping lets the power out.
        if (cue == Act.leftPaw || cue == Act.rightPaw || cue == Act.bothPaws) Burst(paw, k, main, second, cue == Act.bothPaws ? 1.5 : 1, feet.y);
        if (cue == Act.meow || cue == Act.fall) Burst(body, k, main, second, 1.3, feet.y);

        // Standing still, a little of it leaks out now and then.
        if ((act == Act.idle || act == Act.sit) && clock > nextIdle)
        {
            nextIdle = clock + R(0.35, 1.1); double side = Coin() ? 1 : -1; var at = new P2(body.x + side * R(16, 34) * k, body.y + R(-18, 26) * k);
            switch (power)
            {
                case Power.lightning: Bolt(at, new P2(at.x + side * R(8, 20) * k, at.y + R(-20, 20) * k), k, 0.16, Coin() ? main : second, k); break;
                case Power.fire: Flame(at, k * 0.7, main, second); break;
                case Power.ice: bits.Add(new Bit { x = at.x, y = at.y + 26 * k, vx = R(-6, 6) * k, vy = -22 * k, life = 1.6, r = 4 * k, grow = -1.5, spin = 1, kind = Glow.flake, c = main }); break;
                case Power.shadow: Smoke(new P2(at.x, feet.y + 6 * k), k * 0.8, main, second); break;
                case Power.stars: bits.Add(new Bit { x = at.x, y = at.y, vy = 9 * k, life = 0.9, r = 9 * k, grow = -5, spin = 0.8, kind = Glow.star, c = main }); break;
            }
        }
    }

    Bit Flame(P2 p, double k, Tint a, Tint b) { var q = new Bit { x = p.x, y = p.y, vx = R(-14, 14) * k, vy = R(28, 85) * k, life = R(0.3, 0.62), r = R(9, 17) * k, grow = -20, kind = Glow.flame, c = Coin(0.6) ? a : b }; bits.Add(q); return q; }
    Bit Smoke(P2 p, double k, Tint a, Tint b) { var c = Coin(0.7) ? b : a; c.a = 0.55f; var q = new Bit { x = p.x, y = p.y, vx = R(-16, 16) * k, vy = R(2, 26) * k, life = R(0.5, 0.95), r = R(9, 16) * k, grow = 12, turn = R(0, 6), spin = R(-2, 2), kind = Glow.smoke, c = c }; bits.Add(q); return q; }
    void Rock(double x, double y, double k, double vx, double vy, double floor) => bits.Add(new Bit { x = x, y = y, vx = vx, vy = vy, life = R(0.55, 0.9), r = R(4, 8) * k, grow = -1, turn = R(0, 6), spin = R(-9, 9), kind = Glow.rock, c = new Tint("8B7B6B"), fall = 620, floor = floor });
    void Bolt(P2 a, P2 b, double w, double life, Tint c, double k)
    {
        const int n = 7; double dx = b.x - a.x, dy = b.y - a.y, l = Math.Max(hypot(dx, dy), 1); var p = new P2[n + 1];
        for (int i = 0; i <= n; i++) { double u = i / (double)n, j = i == 0 || i == n ? 0 : R(-1, 1) * Math.Min(9 * k, l * 0.2); p[i] = new P2(a.x + dx * u - dy / l * j, a.y + dy * u + dx / l * j); }
        arcs.Add(new Arc { pts = p, life = life, w = w, c = c });
    }
    void Burst(P2 p, double k, Tint a, Tint b, double big, double floor)
    {
        void Around(double count, Action<double, int> f) { int n = (int)count; double off = R(0, 6); for (int i = 0; i < n; i++) f(off + i / (double)n * 2 * Math.PI + R(-0.2, 0.2), i); }
        switch (kind)
        {
            case Power.lightning:
                Around(7 * big, (g, i) => { double l = R(26, 52) * k * big; Bolt(p, new P2(p.x + Math.Cos(g) * l, p.y + Math.Sin(g) * l * 0.75), 1.5 * k, R(0.14, 0.3), i % 2 == 0 ? a : b, k); });
                bits.Add(new Bit { x = p.x, y = p.y, life = 0.22, r = 6 * k, grow = 130 * big, kind = Glow.ring, c = a }); break;
            case Power.fire: Around(16 * big, (g, i) => { var q = Flame(p, k, a, b); q.vx = Math.Cos(g) * R(50, 130) * k * big; q.vy = Math.Sin(g) * R(30, 80) * k * big + 35 * k; }); break;
            case Power.ice:
                Around(8 * big, (g, i) => { double l = R(16, 30) * k * big; arcs.Add(new Arc { pts = new[] { p, new P2(p.x + Math.Cos(g) * l, p.y + Math.Sin(g) * l * 0.7) }, life = 0.4, w = 2.6 * k, c = a }); });
                Around(8 * big, (g, i) => bits.Add(new Bit { x = p.x, y = p.y, vx = Math.Cos(g) * R(40, 110) * k, vy = Math.Sin(g) * R(30, 80) * k + 20 * k, life = 0.75, r = R(4, 7) * k, grow = -3, spin = R(-4, 4), kind = Glow.flake, c = a })); break;
            case Power.quake:
                for (int i = 0; i < 2; i++) bits.Add(new Bit { x = p.x, y = p.y, life = 0.42 + i * 0.14, r = (4 - i * 2) * k + 1, grow = (120 - i * 35) * big, kind = Glow.ring, c = i == 0 ? a : b });
                Around(9 * big, (g, i) => Rock(p.x, p.y, k, Math.Cos(g) * R(50, 130) * k, R(110, 230) * k * big, floor + R(-10, 4) * k)); break;
            case Power.shadow: Around(12 * big, (g, i) => { var q = Smoke(p, k, a, b); q.vx = Math.Cos(g) * R(40, 100) * k * big; q.vy = Math.Sin(g) * R(25, 60) * k * big; }); break;
            case Power.stars: Around(12 * big, (g, i) => bits.Add(new Bit { x = p.x, y = p.y, vx = Math.Cos(g) * R(60, 150) * k * big, vy = Math.Sin(g) * R(50, 110) * k * big, life = R(0.45, 0.8), r = R(8, 15) * k, grow = -9, turn = R(-0.5, 0.5), spin = R(-2, 2), kind = Glow.star, c = i % 3 == 0 ? b : a })); break;
        }
    }

    /// Everything to draw, furthest back first.
    public List<Spark> Sparks(Style s, double k)
    {
        var o = new List<Spark>(); var cores = new List<Spark>(); Tint main = new Tint(s.accent), second = new Tint(s.accessoryColor);
        void Seg(P2 a, P2 b, double ra, double rb, Tint c, Glow g, double turn = 0)
        {
            var q = new Spark { ax = (float)a.x, ay = (float)a.y, bx = (float)b.x, by = (float)b.y, r = c.r, g = c.g, b = c.b, a = c.a, ra = (float)ra, rb = (float)rb, turn = (float)turn, kind = g };
            o.Add(q); if (g == Glow.bolt) { q.kind = Glow.core; cores.Add(q); }      // white middles go on last, so they never break at a kink
        }
        if (kind == Power.lightning && trail.Count > 2 && strands != null)
        {
            // Points along the path at even distances, so the kinks are the same size at every speed.
            var path = new List<(P2 p, double age)>(); double carry = 0, gap = 13 * k;
            for (int i = trail.Count - 1; i > 0; i--)
            {
                if (!trail[i].on) continue; P2 a = trail[i].p, b = trail[i - 1].p; double l = hypot(b.x - a.x, b.y - a.y); if (l <= 0.01 || l >= 900) continue;
                while (carry <= l && path.Count < 62) { double u = carry / l; path.Add((new P2(a.x + (b.x - a.x) * u, a.y + (b.y - a.y) * u), clock - trail[i].t)); carry += gap; }
                carry -= l;
            }
            var high = new[] { 50.0, 34, 20, 8 };
            for (int n = 0; n < 4 && path.Count > 1; n++)
            {
                P2 At(int i) { double j = strands[n][i], loose = Math.Min(1, i / 3.0); return new P2(path[i].p.x + strands[(n + 1) % 4][i] * 6 * k * loose, path[i].p.y + (high[n] + j * 11 * loose) * k); }
                for (int i = 0; i < path.Count - 1; i++)
                {
                    double f = Math.Max(0, 1 - path[i].age / 0.34), g = Math.Max(0, 1 - path[i + 1].age / 0.34); if (f <= 0.02) break;
                    var c = n % 2 == 0 ? main : second; c.a = (float)Math.Min(1, f * 1.6); double w = n == 1 ? 3 : 2; Seg(At(i), At(i + 1), w * k * f, w * k * g, c, Glow.bolt);
                    if (i > 1 && Math.Abs(strands[(n + 2) % 4][i]) > 0.86) { var q = At(i); Seg(q, new P2(q.x + strands[n][i + 1] * 18 * k, q.y + strands[(n + 3) % 4][i] * 20 * k), 1.1 * k * f, 0.3 * k, c, Glow.bolt); }
                }
            }
        }
        foreach (var b in bits) { var c = b.c; c.a *= (float)Math.Min(1, (1 - b.age / b.life) * (b.kind == Glow.smoke ? 1.2 : 2.2)); var p = new P2(b.x, b.y); Seg(p, p, b.r, b.r, c, b.kind, b.turn); }
        foreach (var a in arcs) { double f = 1 - a.age / a.life, n = a.pts.Length - 1; var c = a.c; c.a = (float)Math.Min(1, f * 1.8); for (int i = 0; i < n; i++) Seg(a.pts[i], a.pts[i + 1], a.w * (1 - i / n * 0.8), a.w * (1 - (i + 1) / n * 0.8), c, Glow.bolt); }
        o.AddRange(cores); return o;
    }
    static float Pad(in Spark s) { float r = max(s.ra, s.rb); return s.kind == Glow.bolt ? r * 4 + 3 : s.kind == Glow.core ? r + 1.5f : r * 1.12f + 1.5f; }
    /// The part of the screen they cover.
    public static void Bounds(List<Spark> l, ref double x0, ref double x1, ref double y0, ref double y1)
    {
        foreach (var s in l) { float m = Pad(s); x0 = Math.Min(x0, min(s.ax, s.bx) - m); x1 = Math.Max(x1, max(s.ax, s.bx) + m); y0 = Math.Min(y0, min(s.ay, s.by) - m); y1 = Math.Max(y1, max(s.ay, s.by) + m); }
    }

    static float Cover(float d) => d > 0.5f ? 0 : d < -0.5f ? 1 : 0.5f - d;
    static float Step(float a, float b, float x) => smooth((x - a) / (b - a));
    /// Paints them over a premultiplied picture whose lower left corner is at (ox, oy). Drawn here and not by the graphics card, in bands on all cores.
    public static unsafe void Paint(IntPtr bits, int w, int h, List<Spark> list, float scale, float ox, float oy)
    {
        if (list.Count == 0) return; var all = list.ToArray(); int bands = Math.Max(1, Math.Min(h / 24, Environment.ProcessorCount * 2));
        void Band(int n)
        {
            int y0 = h * n / bands, y1 = h * (n + 1) / bands; float px = 1 / scale;
            for (int i = 0; i < all.Length; i++)
            {
                var s = all[i]; float m = Pad(s), r = s.ra, inv = 1 / max(r, 0.01f), e = px * inv, cs = cos(s.turn), sn = sin(s.turn), bx = s.bx - s.ax, by = s.by - s.ay, len = 1 / max(bx * bx + by * by, 1e-4f);
                int l = Math.Max(0, (int)Math.Floor((min(s.ax, s.bx) - m - ox) * scale)), rr = Math.Min(w, (int)Math.Ceiling((max(s.ax, s.bx) + m - ox) * scale));
                int t = Math.Max(y0, (int)Math.Floor(h - (max(s.ay, s.by) + m - oy) * scale)), u = Math.Min(y1, (int)Math.Ceiling(h - (min(s.ay, s.by) - m - oy) * scale));
                for (int y = t; y < u; y++)
                {
                    float wy = oy + (h - y - 0.5f) * px; var row = (byte*)bits + y * w * 4;
                    for (int x = l; x < rr; x++)
                    {
                        float wx = ox + (x + 0.5f) * px, al, white = 0, R = s.r, G = s.g, B = s.b, dx = wx - s.ax, dy = wy - s.ay;
                        if (s.kind == Glow.bolt || s.kind == Glow.core)
                        {
                            float q = clamp01((dx * bx + dy * by) * len), rad = s.ra + (s.rb - s.ra) * q, vx = dx - bx * q, vy = dy - by * q, d2 = vx * vx + vy * vy;
                            if (s.kind == Glow.core) { al = Cover(((float)Math.Sqrt(d2) - rad * 0.55f) * scale); white = 1; }
                            else { float g = d2 / (rad * rad * 5 + 2); al = Cover(((float)Math.Sqrt(d2) - rad * 1.25f - 0.5f) * scale); if (al < 0.34f && rad > 0.05f && g < 5) al = max(al, 0.34f * (float)Math.Exp(-g)); }
                        }
                        else if (s.kind == Glow.bank)
                        {   // a flat stretch with round ends
                            float q = clamp01((dx * bx + dy * by) * len), vx = dx - bx * q, vy = (dy - by * q) * 1.3f;
                            al = Cover(((float)Math.Sqrt(vx * vx + vy * vy) - r) * scale); if (al <= 0) continue;
                        }
                        else
                        {
                            float qx = dx * inv, qy = dy * inv; if (qx * qx + qy * qy > 2.1f) continue; float gx = qx * cs + qy * sn, gy = -qx * sn + qy * cs;
                            switch (s.kind)
                            {
                                case Glow.flame:        // a drop with a hot middle
                                {
                                    float d = hypot(qx * (1 + max(0, qy) * 0.55f), qy * (qy > 0 ? 0.78f : 1)); al = Step(1, 0.72f, d); if (al <= 0) continue;
                                    float hot = Step(0.62f, 0.1f, hypot(qx, qy + 0.22f)); R += (1 - R) * hot; G += (0.96f - G) * hot; B += (0.72f - B) * hot; break;
                                }
                                case Glow.flake:        // six arms, with a dark enough edge for white pages
                                {
                                    float s6 = PI / 3, an = (float)Math.Atan2(gy, gx) / s6 + 0.5f; an = abs(an - (float)Math.Floor(an) - 0.5f) * s6; float l2 = hypot(gx, gy), hx = l2 * cos(an), hy = l2 * sin(an), nx = hx - 0.52f;
                                    float d = min(max(hy - 0.09f, hx - 1), max(abs(hy - nx) - 0.09f, max(nx - 0.26f, -nx))); white = Cover(d / e); al = max(white, Cover((d - 0.13f) / e) * 0.85f); break;
                                }
                                case Glow.star:
                                {
                                    float d = (float)(Math.Sqrt(abs(gx)) + Math.Sqrt(abs(gy))) - 1, g2 = gx * gx + gy * gy; al = max(Cover(d / (e * 1.5f + 0.02f)), g2 < 1.2f ? 0.25f * (float)Math.Exp(-g2 * 5) : 0); white = Step(-0.35f, -0.75f, d); break;
                                }
                                case Glow.ring: al = Cover((abs(hypot(qx, qy * 2) - 0.86f) - 0.09f) / (e * 1.6f)) * 0.9f; break;
                                case Glow.smoke:        // three puffs
                                {
                                    float a1 = gx - 0.25f, a2 = gy - 0.1f, b1 = gx + 0.32f, b2 = gy - 0.08f, c2 = gy + 0.28f, q = (a1 * a1 + a2 * a2) * 1.929f, q2 = (b1 * b1 + b2 * b2) * 2.601f, q3 = (gx * gx + c2 * c2) * 2.2957f;
                                    if (q2 < q) q = q2; if (q3 < q) q = q3; if (q >= 1) continue; if (q < 0.3025f) { al = 1; break; }
                                    q = (1 - (float)Math.Sqrt(q)) * 2.2222f; al = q * q * (3 - 2 * q); break;
                                }
                                case Glow.drift:        // a low heap of snow with an uneven edge, lit from above
                                {
                                    float ex = qx, ey = qy / 0.6f, an = (float)Math.Atan2(ey, ex), edge = 1 + 0.13f * sin(an * 3 + s.turn) + 0.08f * sin(an * 5 + s.turn * 2), d = hypot(ex, ey) - edge;
                                    al = Step(0.16f, -0.12f, d); if (al <= 0) continue; float rim = Step(-0.34f, 0.02f, d), shade = clamp01(0.35f - ey * 0.55f);
                                    R = 0.99f + (0.83f - 0.99f) * shade; G = 1 + (0.89f - 1) * shade; B = 1 + (0.97f - 1) * shade;
                                    R += (0.57f - R) * rim; G += (0.71f - G) * rim; B += (0.87f - B) * rim; break;
                                }
                                case Glow.print:        // a pad and four toes pressed into the snow, pointing the way it went
                                {
                                    float ex = qx, ey = qy / 0.62f, pu = ex * cs + ey * sn, v = -ex * sn + ey * cs, d = hypot((pu + 0.3f) / 0.9f, v) - 0.52f;
                                    d = min(d, hypot(pu - 0.3f, v - 0.64f) - 0.23f); d = min(d, hypot(pu - 0.62f, v - 0.23f) - 0.23f);
                                    d = min(d, hypot(pu - 0.62f, v + 0.23f) - 0.23f); d = min(d, hypot(pu - 0.3f, v + 0.64f) - 0.23f);
                                    al = Cover(d / (e * 1.3f)); if (al <= 0) continue; float deep = Step(-0.4f, 0.5f, qy);        // darker under the far wall of the dent
                                    R = 0.66f - 0.24f * deep; G = 0.79f - 0.20f * deep; B = 0.94f - 0.12f * deep; break;
                                }
                                default:                // a stone with a light edge
                                {
                                    float ax = abs(gx), ay = abs(gy), d = max(max(ax, ay), (ax + ay) * 0.72f) - 0.8f, inn = Cover((d + 0.16f) / e), f = qy > 0 ? 1.12f : 0.85f; al = Cover(d / e);
                                    R = 0.98f + (R * f - 0.98f) * inn; G = 0.97f + (G * f - 0.97f) * inn; B = 0.95f + (B * f - 0.95f) * inn; break;
                                }
                            }
                        }
                        al *= s.a; if (al < 0.004f) continue; if (white > 0) { R += (1 - R) * white; G += (1 - G) * white; B += (1 - B) * white; }
                        var p = row + x * 4; float keep = 1 - al, on = al * 255 + 0.5f;
                        p[0] = (byte)Math.Min(255, B * al * 255 + 0.5f + p[0] * keep); p[1] = (byte)Math.Min(255, G * al * 255 + 0.5f + p[1] * keep); p[2] = (byte)Math.Min(255, R * al * 255 + 0.5f + p[2] * keep); p[3] = (byte)Math.Min(255, on + p[3] * keep);
                    }
                }
            }
        }
        if (bands == 1) Band(0); else Parallel.For(0, bands, Band);
    }

    /// For the tiles in the settings.
    public static Bitmap Picture(Power power, string a, string b, int px)
    {
        if (power == Power.none) return Wake.Picture(Trail.none, a, px);
        var o = new Bitmap(px, px, PixelFormat.Format32bppPArgb); var l = new List<Spark>(); Tint one = new Tint(a), two = new Tint(b);
        void Add(float x, float y, float r, Glow g, Tint c, float turn = 0) => l.Add(new Spark { ax = x, ay = y, bx = x, by = y, ra = r, rb = r, r = c.r, g = c.g, b = c.b, a = c.a, kind = g, turn = turn });
        void Line(float x, float y, float x2, float y2, float r) { foreach (var g in new[] { Glow.bolt, Glow.core }) l.Add(new Spark { ax = x, ay = y, bx = x2, by = y2, ra = r, rb = r, r = one.r, g = one.g, b = one.b, a = 1, kind = g }); }
        switch (power)
        {
            case Power.lightning: Line(23, 34, 13, 20, 2); Line(13, 20, 23, 21, 2); Line(23, 21, 14, 5, 2); l = l.OrderBy(q => q.kind).ToList(); break;
            case Power.fire: Add(12, 14, 8, Glow.flame, two); Add(26, 14, 8, Glow.flame, two); Add(19, 17, 12, Glow.flame, one); break;
            case Power.ice: Add(19, 19, 14, Glow.flake, one, 0.26f); break;
            case Power.quake: Add(19, 11, 15, Glow.ring, one); Add(12, 18, 5.5f, Glow.rock, new Tint("8B7B6B"), 0.4f); Add(24, 25, 7, Glow.rock, new Tint("8B7B6B"), 1.1f); break;
            case Power.shadow: Add(13, 15, 11, Glow.smoke, two); Add(25, 15, 11, Glow.smoke, one, 1); Add(19, 23, 11, Glow.smoke, one, 2.4f); break;
            default: Add(16, 17, 15, Glow.star, one); Add(29, 28, 8, Glow.star, two); break;
        }
        var d = o.LockBits(new Rectangle(0, 0, px, px), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb); try { Paint(d.Scan0, px, px, l, px / 38f, 0, 0); } finally { o.UnlockBits(d); }
        return o;
    }
}
