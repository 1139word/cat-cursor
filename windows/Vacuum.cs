using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using static M;

/// A round robot vacuum. It drives up, the cat steps on, and it cleans the way they all do:
/// straight on until it bumps into something, back a little, turn, and on again.
sealed class Vacuum
{
    public enum Phase { away, come, hop, ride, leave }
    enum Drive { ahead, back, turn, twirl }
    /// How high the cat stands on it, and how wide it is. Rig units.
    public const float Deck = 9, R = 37;

    public Phase phase; public P2 pos; public float dir, show;      // pos: its middle on the screen, points, y up
    public bool joy => phase == Phase.ride && drive == Drive.twirl;
    public bool Riding => phase == Phase.come || phase == Phase.hop || phase == Phase.ride;
    public bool Seen => phase != Phase.away;
    /// How high above the floor the cat is right now, and how fast it walks (rig units).
    public float height; public double pace;

    double t, speed, driveFor, land = 9; float goal, turned, fell; int bumps; P2 home, from; Drive drive; bool leaping;
    public bool Leaping => leaping;
    public float Landed => leaping ? smooth((float)land / Leap) : 1;
    const float Leap = 0.42f, Hop = 0.38f, Flat = 0.42f;

    public void Start(P2 cat, float heading, double k, (double l, double r, double b, double t)? room)
    {
        double side = cos(heading) <= 0 ? -1 : 1;
        if (room is var (l, r, _, _) && (cat.x + side * 135 * k < l || cat.x + side * 135 * k > r)) side = -side;
        phase = Phase.come; t = 0; show = 0; home = cat; bumps = 0; height = 0; leaping = false;
        pos = new P2(cat.x + side * 98 * k, cat.y - 5 * k); dir = side > 0 ? PI : 0;
    }
    /// The mouse moved, or it had enough: the cat jumps off and the vacuum drives away.
    public void Release()
    {
        if (!Riding) return;
        if (height > 1) { leaping = true; land = 0; fell = height; }
        phase = Phase.leave; t = 0; speed = 0;
    }

    /// Moves the vacuum, and the cat while it is on its way there or standing on top. Returns true while it decides where the cat is.
    public bool Step(double dt, double k, ref P2 cat, ref float heading, (double l, double r, double b, double t)? room)
    {
        t += dt; pace = 0; float d = (float)dt;
        if (leaping)
        {
            land += dt; float q = min(1, (float)land / Leap); height = fell * (1 - smooth(q)) + 15 * 4 * q * (1 - q);
            if (q >= 1) { leaping = false; height = 0; }
        }
        float Face(float now, float to, float rate) => wrapAngle(now + wrapAngle(to - now) * (1 - (float)Math.Exp(-rate * d)));
        void Go(ref P2 p, double way, double units) { p.x += Math.Cos(way) * units * k * dt; p.y += Math.Sin(way) * Flat * units * k * dt; }
        switch (phase)
        {
            case Phase.away: return false;
            case Phase.come:
            {
                show += (1 - show) * (1 - (float)Math.Exp(-9 * dt));
                if (t < 0.9) Go(ref pos, dir, 26 * (1 - t / 0.9));          // rolls up and waits
                double dx = pos.x - cat.x, dy = (pos.y - cat.y) / Flat, far = hypot(dx, dy) / k; heading = Face(heading, (float)Math.Atan2(dy, dx), 9);
                if (t < 0.6) return true;                                   // the cat has a look first
                pace = Math.Min(80, (t - 0.6) * 400); Go(ref cat, Math.Atan2(dy, dx), pace);
                if (far < 46) { phase = Phase.hop; t = 0; from = cat; pace = 0; }
                return true;
            }
            case Phase.hop:
            {
                float q = min(1, (float)t / Hop), s = smooth(q); cat = new P2(from.x + (Seat(k).x - from.x) * s, from.y + (Seat(k).y - from.y) * s);
                height = Deck * s + 13 * 4 * q * (1 - q);
                if (q >= 1) { phase = Phase.ride; t = 0; height = Deck; speed = 0; dir = heading; drive = Drive.ahead; driveFor = random(2.5, 4); }
                return true;
            }
            case Phase.ride:
                Clean(dt, k, room); heading = Face(heading, dir, 16); cat = Seat(k); height = Deck + sin((float)t * 38) * 0.18f; return true;
            default:
                speed += (75 - speed) * (1 - Math.Exp(-5 * dt)); Go(ref pos, dir, speed); if (t > 0.55) show -= d * 4;
                if (show <= 0) { show = 0; phase = Phase.away; }
                return false;
        }
    }
    /// The cat stands a little in front of its own middle.
    P2 Seat(double k) => new P2(pos.x + cos(dir) * 3 * k, pos.y + sin(dir) * 3 * Flat * k);

    void Clean(double dt, double k, (double l, double r, double b, double t)? room)
    {
        // It stays near where the cat was sitting, and on the screen.
        double l = home.x - 130 * k, r = home.x + 130 * k, b = home.y - 46 * k, u = home.y + 46 * k;
        if (room is var (rl, rr, rb, rt)) { l = Math.Min(home.x, Math.Max(l, rl + 42 * k)); r = Math.Max(home.x, Math.Min(r, rr - 42 * k)); b = Math.Min(home.y, Math.Max(b, rb + 16 * k)); u = Math.Max(home.y, Math.Min(u, rt - 100 * k)); }
        driveFor -= dt; double want = 0; float d = (float)dt;
        switch (drive)
        {
            case Drive.ahead:
                want = 62;
                if (pos.x < l && cos(dir) < 0 || pos.x > r && cos(dir) > 0 || pos.y < b && sin(dir) < 0 || pos.y > u && sin(dir) > 0) { drive = Drive.back; driveFor = 0.4; speed = -48; bumps++; }
                else if (driveFor < 0) Twirl();
                break;
            case Drive.back:
                want = -26;
                if (driveFor < 0)
                {
                    if (bumps % 3 == 0) { Twirl(); break; }
                    float middle = (float)Math.Atan2((home.y - pos.y) / Flat, home.x - pos.x) + (float)random(-0.9, 0.9);
                    drive = Drive.turn; goal = wrapAngle(middle - dir); turned = 0;
                }
                break;
            case Drive.turn: case Drive.twirl:
            {
                float rate = min(drive == Drive.twirl ? 6.4f : 3, 1.2f + min(abs(turned), abs(goal - turned)) * 5) * d; rate = min(rate, abs(goal - turned)); rate *= goal < 0 ? -1 : 1;
                turned += rate; dir = wrapAngle(dir + rate); if (abs(goal - turned) < 0.001f) { drive = Drive.ahead; driveFor = random(2.5, 4.5); }
                break;
            }
        }
        speed += (want - speed) * (1 - Math.Exp(-9 * dt)); pos.x += cos(dir) * speed * k * dt; pos.y += sin(dir) * Flat * speed * k * dt;
        void Twirl()        // cleans one spot: a few turns, ending towards the middle
        {
            float middle = wrapAngle((float)Math.Atan2((home.y - pos.y) / Flat, home.x - pos.x) + (float)random(-0.8, 0.8) - dir), way = random(0, 1) < 0.5 ? -1 : 1;
            drive = Drive.twirl; turned = 0; goal = middle + way * 4 * PI;
        }
    }

    /// The vacuum with its middle on the floor at (0, 0). Rig units, y up. `turn` is where its front points.
    public static void Paint(Graphics g, float turn, float show, float time)
    {
        if (show < 0.02f) return;
        const float H = 6.6f, rim = 2; float s = min(1, show); var st = g.Save(); g.ScaleTransform(s, s);
        PointF On(float r, float a, float h) => new PointF(cos(a) * r, sin(a) * r * Flat + h);
        GraphicsPath Ring(float r, float h) { var p = new GraphicsPath(); p.AddEllipse(-r, -r * Flat + h, 2 * r, 2 * r * Flat); return p; }
        GraphicsPath Side(float r, float lo, float hi) { var p = new GraphicsPath(); p.AddArc(-r, -r * Flat + lo, 2 * r, 2 * r * Flat, 180, 180); p.AddLine(r, lo, r, hi); p.AddArc(-r, -r * Flat + hi, 2 * r, 2 * r * Flat, 0, 180); p.CloseFigure(); return p; }
        void Fill(GraphicsPath p, Color c) { using (p) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
        void Line(GraphicsPath p, Color c, float w) { using (p) using (var n = new Pen(c, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(n, p); }

        for (int i = 0; i < 4; i++) using (var b = new SolidBrush(Color.FromArgb(13, 0, 0, 0))) { float r = R + 4.5f - i * 1.6f; g.FillEllipse(b, -r + 3, -r * Flat - 2.5f, 2 * r, 2 * r * Flat); }
        // The brush at the front corner, always turning
        for (int side = -1; side <= 1; side += 2)
        {
            var c = On(R - 3, turn + side * 0.6f, 0.4f);
            for (int i = 0; i < 3; i++) { float a = time * 13 * side + i * 2 * PI / 3; using (var n = new Pen(Color.FromArgb(230, 70, 74, 82), 1.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(n, c.X, c.Y, c.X + cos(a) * 8, c.Y + sin(a) * 8 * Flat); }
        }
        Line(Side(R, 1, H), Style.Rgb("FAFAF7"), 2 * rim + 0.6f); Fill(Side(R, 1, H), Style.Rgb("3A3E47"));
        // The bumper: the front half of the side, a shade lighter
        for (int i = 0; i < 22; i++)
        {
            float a = turn - 1.25f + i * 2.5f / 22, e = a + 2.5f / 22 + 0.01f; if (sin((a + e) / 2) > 0.02f) continue;     // round the back
            using (var p = new GraphicsPath()) using (var b = new SolidBrush(Style.Rgb("626875"))) { p.AddPolygon(new[] { On(R, a, 2.2f), On(R, e, 2.2f), On(R, e, H - 0.6f), On(R, a, H - 0.6f) }); g.FillPath(b, p); }
        }
        Fill(Ring(R, H), Style.Rgb("EEF0F2")); Line(Ring(R - 0.4f, H), Style.Rgb("C3C8CF"), 0.9f); Line(Ring(R - 4.5f, H), Style.Rgb("D7DBE0"), 0.8f);
        // Lid seam, the laser turret at the back and the light at the front show which way it goes
        using (var n = new Pen(Style.Rgb("CDD2D8"), 0.8f)) g.DrawLine(n, On(R - 4.5f, turn + 1.9f, H), On(R - 4.5f, turn - 1.9f, H));
        var eye = On(21, turn + PI, H); using (var dark = new SolidBrush(Style.Rgb("3A3E47"))) using (var top = new SolidBrush(Style.Rgb("59606C")))
        { g.FillEllipse(dark, eye.X - 6, eye.Y - 6 * Flat, 12, 12 * Flat); g.FillRectangle(dark, eye.X - 6, eye.Y, 12, 2.4f); g.FillEllipse(top, eye.X - 6, eye.Y + 2.4f - 6 * Flat, 12, 12 * Flat); }
        float on = 0.65f + 0.35f * sin(time * 5); for (int i = -1; i <= 1; i++) { var l = On(R - 2.4f, turn + i * 0.16f, H); using (var b = new SolidBrush(Color.FromArgb((int)(255 * on), Style.Rgb("35C5F0")))) g.FillEllipse(b, l.X - 1.5f, l.Y - 0.9f, 3, 1.8f); }
        g.Restore(st);
    }
}
