using System;
using System.Collections.Generic;
using System.Linq;
using static M;

struct P2 { public double x, y; public P2(double x, double y) { this.x = x; this.y = y; } }

/// One frame of mouse state. The live app reads it from Windows; the self-test feeds a script. y points up.
struct MouseSample
{
    public P2 p;
    public bool left, right, other;                     // currently held
    public int leftClicks, rightClicks, otherClicks;    // new presses since last frame
    public double scroll;
    public float? volume;                               // set when the volume just changed
    public bool busy, small, typed;
}

/// Decides what the cat does and where it stands. Position is the cat's feet.
sealed class Follower
{
    public readonly Animator anim = new Animator();
    public P2 pos = new P2(400, 400);
    public double size = 1;             // points per rig unit
    public bool allowSleep = true;
    public Plaything toy = Plaything.none;      // what it plays with when nothing happens
    public double calm; double playFrom = 12, playFor = 15;   // calm: no mouse and no keyboard
    public double shrink = 1, idle, gap;
    public Act? cue;                    // set for the one frame where a move with a sound begins
    P2? last, trail, downAt;            // trail: dragged behind the pointer like a leash, so the cat faces where it is going
    double velocity, scrollIdle = 9, dirX, runX, runStart, clock, cooldown, nextStretch = 14;
    float wanted = -2.3f; bool dragging;
    public readonly Vacuum vacuum = new Vacuum();
    public (double l, double r, double b, double t)? room;      // the edges of the screen, so the vacuum turns round there
    public P2 speed;                    // of the cat over the screen, points per second
    public bool allowZoomies, zooming;  // now and then it runs for the fun of it
    double zoomAt = 9, zoomFrom, zoomUntil, angle, way, wide; bool laps = true; P2 dash;
    /// While you type it runs off to one side, and trots back afterwards. The idea is from Kattention's pull request.
    public bool fleeing; bool homing; double homeFor; P2 refuge;
    public void Flee()
    {
        if (fleeing) return; double k = size * shrink, far = 260 * k; int side = random(0, 1) < 0.5 ? -1 : 1;
        if (room is var (l, r, _, _) && (pos.x + side * far < l || pos.x + side * far > r)) side = -side;
        fleeing = true; homing = false; refuge = new P2(pos.x + side * far, pos.y); homeFor = 0;
    }
    public void Return() { if (fleeing) { fleeing = false; homing = true; homeFor = 0; } }
    public Follower() { anim.driven = true; }
    readonly List<(double at, double speed)> reversals = new List<(double, double)>();

    public void step(double dt, MouseSample m)
    {
        clock += dt; cooldown -= dt; cue = null;
        var from = last ?? m.p; last = m.p;
        double dx = m.p.x - from.x, moved = hypot(dx, m.p.y - from.y), wasIdle = idle;
        if (moved > 0.5 || m.leftClicks + m.rightClicks + m.otherClicks > 0 || m.scroll != 0) idle = 0; else idle += dt;
        if (idle < wasIdle) nextStretch = random(12, 17);
        if (idle == 0 || m.typed) { if (calm > 0) { playFrom = random(11, 14); playFor = random(14, 20); } calm = 0; } else calm += dt;
        shrink += ((m.small ? 0.62 : 1) - shrink) * (1 - Math.Exp(-12 * dt));
        double k = size * shrink; var act = anim.act; var stood = pos;

        // Riding the vacuum ends when something happens, when it was long enough, or at bedtime.
        if (vacuum.Riding && (calm == 0 || toy != Plaything.vacuum && toy != Plaything.any)) vacuum.Release();
        else if (vacuum.Riding && (calm > playFrom + playFor + 2 || idle > 80 && allowSleep)) { vacuum.Release(); playFrom = calm + random(8, 14); playFor = random(14, 20); }
        bool carried = vacuum.Step(dt, k, ref pos, ref anim.heading, room);
        anim.deck = vacuum.height; anim.joy = vacuum.joy;

        // Shake: several quick left-right reversals. Speed tells petting from shaking.
        if (dx != 0)
        {
            if (dx * dirX < 0)
            {
                if (Math.Abs(runX) > 14 && clock - runStart < 0.6) reversals.Add((clock, Math.Abs(runX) / Math.Max(0.01, clock - runStart)));
                runX = 0; runStart = clock;
            }
            if (runX == 0) runStart = clock - dt;
            runX += dx; dirX = dx;
        }
        reversals.RemoveAll(r => clock - r.at > 1.3);
        Act? shake = null;
        if (reversals.Count >= 5 && cooldown <= 0 && !m.left) { shake = reversals.Average(r => r.speed) > 1100 ? Act.fall : Act.purr; reversals.Clear(); cooldown = 3; }

        // Zoomies: after a quiet while the cat suddenly has to run, in rings around the pointer or in a figure of eight across it.
        // Using the mouse or the keyboard ends them at once. The idea is from Edbert Chan's version for the Mac.
        if (calm == 0) { zooming = false; zoomAt = random(8, 10); }
        if (act == Act.play || carried) zoomAt = Math.Max(zoomAt, calm + 3);
        if (zooming && (calm > zoomUntil || !allowZoomies || carried)) zooming = false;
        else if (!zooming && allowZoomies && calm > zoomAt && (act == Act.sit || act == Act.idle) && !vacuum.Seen && !m.busy && !(allowSleep && idle > (toy == Plaything.none ? 36 : 76)))
        {
            zooming = true; laps = !laps || random(0, 1) < 0.6; zoomFrom = calm; zoomUntil = calm + random(2.6, 3.4); zoomAt = zoomUntil + random(14, 22); playFrom = Math.Max(playFrom, zoomUntil + 1.5);
            angle = laps ? Math.Atan2((pos.y - m.p.y) / 0.62, pos.x - m.p.x) : 0; way = random(0, 1) < 0.5 ? -1 : 1; wide = random(0.9, 1.15);
        }
        if (zooming)
        {
            // The path starts and ends at the pointer and has no corners, so the cat never seems to jump.
            double r = smooth((float)((calm - zoomFrom) / 0.6)) * smooth((float)((zoomUntil - calm) / 0.5)) * wide * k;
            if (laps) { angle += way * 5.6 * dt; r *= 150 + 30 * Math.Sin(angle * 0.7); dash = new P2(m.p.x + Math.Cos(angle) * r, m.p.y + Math.Sin(angle) * r * 0.62); }
            else { angle += 4.1 * dt; dash = new P2(m.p.x + way * Math.Sin(angle) * r * 185, m.p.y + Math.Sin(angle * 2) * r * 72); }
            if (room is var (rl, rr, rb, rt)) dash = new P2(Math.Max(Math.Min(rl + 40 * k, m.p.x), Math.Min(Math.Max(rr - 40 * k, m.p.x), dash.x)), Math.Max(Math.Min(rb + 20 * k, m.p.y), Math.Min(Math.Max(rt - 110 * k, m.p.y), dash.y)));
        }
        anim.joy |= zooming; var aim = fleeing ? refuge : zooming ? dash : m.p;

        // Where to look and stand: paws just behind the pointer.
        P2 to = new P2(aim.x - pos.x, aim.y - pos.y); double dist = hypot(to.x, to.y);
        var tail = trail ?? aim; double px = aim.x - tail.x, py = aim.y - tail.y, leash = hypot(px, py), reachLeash = 12 * k;
        trail = tail;
        if (leash > reachLeash)
        {
            trail = new P2(aim.x - px / leash * reachLeash, aim.y - py / leash * reachLeash);
            wanted = (float)Math.Atan2(py / 0.62, px);
        }
        // Settle facing the viewer, so the body never hides what the pointer is on for long.
        else if (idle > 0.35 && !m.left && act != Act.fall && act != Act.purr) wanted = cos(wanted) <= 0 ? -2.35f : -0.8f;
        bool locked = (act == Act.fall || act == Act.purr) && !anim.finished;
        // On the way out and back it looks where it runs, whatever the pointer does meanwhile.
        if ((fleeing || homing) && dist > 45 * k) wanted = (float)Math.Atan2(to.y / 0.62, to.x);
        if (carried) { wanted = anim.heading; anim.turnRate = 0; }
        else if (!locked)
        {
            float turn = wrapAngle(wanted - anim.heading);
            // Turn around through the front, so the face stays in view.
            if (abs(turn) > 2.2f && sin(wanted) < 0.4f && sin(anim.heading + turn / 2) > 0.1f) turn -= turn > 0 ? 2 * PI : -2 * PI;
            float maxTurn = (float)dt * 15, now = clamp(turn * (float)(1 - Math.Exp(-18 * dt)), -maxTurn, maxTurn);
            anim.heading = wrapAngle(anim.heading + now);
            anim.turnRate += (now / (float)dt - anim.turnRate) * (float)(1 - Math.Exp(-20 * dt));
        }
        else anim.turnRate = 0;
        var g = Rig.ProjectGround(cos(anim.heading) * 33, sin(anim.heading) * 33);
        double ex = aim.x - g.x * k - pos.x, ey = aim.y - (g.y * k - 1) - pos.y, err = hypot(ex, ey), speed = 0;
        gap = dist;
        if (carried) { err = 0; speed = vacuum.pace * k; }
        // Busy spinning or purring: stay put, but glide along if the pointer leaves.
        double pullIn = carried ? 0 : locked ? Math.Max(0, 1 - 90 / Math.Max(err, 1)) : 1;
        if (pullIn > 0)
        {
            double f = (1 - Math.Exp(-(m.left ? 22.0 : 11.0) * dt)) * pullIn;
            if (vacuum.Leaping && err < 260 * k) f *= 0.15 + 0.6 * vacuum.Landed;       // near: a jump down that you can see. Far: just run
            if (fleeing || homing)
            {   // A run you can see, not a jump: it sets off gently, goes faster the farther it has to go, and always catches up.
                homeFor += dt; double top = (fleeing ? 340 : 240 + 0.6 * err / k + 500 * homeFor * homeFor) * smooth((float)(homeFor / 0.3)) * k * dt;
                if (homing && err < 30 * k) homing = false; else f = Math.Min(f, top / Math.Max(err, 1e-6));
            }
            pos.x += ex * f; pos.y += ey * f; speed = err * f / dt;
        }
        double unit = speed / k;        // rig units per second
        double push = (unit - velocity) * (1 - Math.Exp(-9 * dt)); velocity += push;
        anim.push = clamp((float)(push / dt) / 2200, -1, 1);

        // Pick the move, most urgent first.
        anim.held = m.left || m.right || m.other;
        if (m.leftClicks > 0) downAt = m.p;
        if (!m.left) { downAt = null; dragging = false; } else if (downAt is P2 d && hypot(m.p.x - d.x, m.p.y - d.y) > 6) dragging = true;
        scrollIdle = m.scroll != 0 ? 0 : scrollIdle + dt;
        bool moving = unit > 26 || err > 9 * k;
        void Hit(Act a) { anim.play(a, true); cue = a; }
        if (shake is Act s)
        {
            if (s == Act.fall) { anim.heading = cos(anim.heading) <= 0 ? -2.75f : -0.4f; wanted = anim.heading; }
            Hit(s);
        }
        else if (m.leftClicks > 0) Hit(Act.leftPaw);
        else if (m.rightClicks > 0) Hit(Act.rightPaw);
        else if (m.otherClicks > 0) Hit(Act.bothPaws);
        else if (dragging) anim.play(Act.drag);
        else if (m.volume is float v)
        {
            anim.loudness = v; bool again = act == Act.meow; Hit(Act.meow);
            if (again) anim.step(0.13f);        // already talking: skip the pop-in
        }
        else if (act.Duration() != null && !anim.finished && !(moving && (act == Act.stretch || act == Act.wake) && dist > 70 * k)) { }
        else if (scrollIdle < 0.32 && (Math.Abs(m.scroll) > 0 || act == Act.roll)) { if (act != Act.roll) cue = Act.roll; anim.play(Act.roll); }
        else if (carried)
        {
            anim.toys = Plaything.vacuum;
            anim.play(vacuum.phase != Vacuum.Phase.come ? Act.play : vacuum.pace > 0 ? Act.walk : Act.idle);
        }
        else if (zooming) anim.play(Act.run);
        else if (moving)
        {
            if (act == Act.sleep && anim.t > 3 && dist < 90 * k) anim.play(Act.wake);
            else anim.play(unit > (act == Act.run ? 190 : 260) ? Act.run : Act.walk);
        }
        else if (m.busy) anim.play(Act.loading);
        else if (act == Act.sleep && idle < 0.1) anim.play(Act.wake);
        else if (idle > (toy == Plaything.none ? 40 : 80) && allowSleep) anim.play(Act.sleep);
        else if (toy != Plaything.none && calm > playFrom)
        {
            if (calm < playFrom + playFor)
            {
                if (act != Act.play) { anim.toys = toy.Pick(); if (anim.toys == Plaything.vacuum) vacuum.Start(pos, anim.heading, k, room); }
                if (!vacuum.Riding) anim.play(Act.play);
            }
            else { playFrom = calm + random(8, 14); playFor = random(14, 20); anim.play(Act.sit); }
        }
        else if (idle > 6) { if (idle > nextStretch) { nextStretch = idle + random(14, 24); anim.play(Act.stretch, true); } else anim.play(Act.sit); }
        else anim.play(Act.idle);

        anim.gait = anim.act == Act.run ? (float)Math.Min(3.4, Math.Max(2, unit / 120)) : (float)Math.Min(2.6, Math.Max(1.1, unit / 55));
        if (m.scroll != 0) anim.rollSpeed = clamp((float)Math.Abs(m.scroll) * 1.1f + 4, 4, 16) * (m.scroll > 0 ? -1 : 1);
        double soft = 1 - Math.Exp(-14 * dt); this.speed = new P2((pos.x - stood.x) / dt, (pos.y - stood.y) / dt);
        anim.wind.x += (this.speed.x / k - anim.wind.x) * soft; anim.wind.y += (this.speed.y / k - anim.wind.y) * soft;
        anim.step((float)dt);
    }
    public void jump(P2 p) { pos = p; last = p; trail = null; vacuum.phase = Vacuum.Phase.away; vacuum.height = 0; }
}
