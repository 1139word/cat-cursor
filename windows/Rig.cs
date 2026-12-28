using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static M;

[StructLayout(LayoutKind.Sequential)]
struct Prim             // one rounded bone, already projected to the screen
{
    public V4 a, b;     // x, y, depth, radius
    public V4 sh;       // shadow end points on the ground
    public V4 up;       // "back of the cat" direction in view space, w = blend softness
    public V4 info;     // part, t0, t1, which ear (1 or -1)
}
[StructLayout(LayoutKind.Sequential)]
struct Uniforms
{
    public V4 view, headC, headF, headL, headU, fur, fur2, eye, pupil, outline, line, inner, acc;   // acc: what is on the back, and a hero's boots
    public V4 p1;       // pattern, outline width, eye mode, eye open
    public V4 p2;       // mouth, spinner (-1 = none), nose, eye size
    public V4 p3;       // shadow alpha, pupil size, animal, unused
    public V4 headAcc, faceAcc, neckAcc;    // the colours of what is worn there
}
enum Part { body = 0, neck, head, foreleg, forelow, hindleg, hindlow, paw, ear, tail, acc, white, muzzle }

sealed class RigFrame
{
    public List<Prim> prims = new List<Prim>(80);
    public Uniforms u;
    public V2 head, earTop, paw;
    public List<V2[]> bones = new List<V2[]>();
    public List<V3> soles = new List<V3>(4);      // under each paw: the point on the ground, and how high the paw is
    public float[] tailR;       // how thick the tail is at each of those points
    public V2[] halo, tail; public bool tailBehind;     // the ring above the head; the tail from its base to its tip, and whether its flames go behind the cat
}

/// Canvas: 240 x 220 units, ground point of the cat at (120, 58), y up.
sealed class Rig
{
    public const float CanvasW = 240, CanvasH = 220, OriginX = 120, OriginY = 58;
    const float camS = 0.42f, camC = 0.9075f;       // camera looks down about 25 degrees
    public static V2 ProjectGround(float x, float y) => new V2(x, y * camS);

    readonly RigFrame o = new RigFrame();
    readonly Pose pose; readonly float ch, sh, cx, sx, cy, sy; readonly bool rolling;
    V3 F, L, U; float hs;

    Rig(Pose p, float heading)
    {
        pose = p; ch = cos(heading); sh = sin(heading); cx = cos(p.rollX); sx = sin(p.rollX); cy = cos(p.rollY); sy = sin(p.rollY);
        rolling = abs(p.rollX) > 0.01f || abs(p.rollY) > 0.01f;
    }
    V3 Rot(V3 v) { if (!rolling) return v; var a = new V3(v.x * cy + v.z * sy, v.y, -v.x * sy + v.z * cy); return new V3(a.x, a.y * cx - a.z * sx, a.y * sx + a.z * cx); }
    V3 World(V3 q)
    {
        const float pivot = 23;
        q.z -= pivot; q = Rot(q); q.z += pivot;
        q.x *= 1 - pose.squash * 0.5f; q.y *= 1 - pose.squash * 0.5f; q.z = q.z * (1 + pose.squash) + pose.lift;
        return new V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z);
    }
    V3 ViewDir(V3 d) { var q = Rot(d); var w = new V3(q.x * ch - q.y * sh, q.x * sh + q.y * ch, q.z); return new V3(w.x, w.y * camS + w.z * camC, -w.y * camC + w.z * camS); }
    static V3 Proj(V3 w) => new V3(w.x + OriginX, w.y * camS + w.z * camC + OriginY, -w.y * camC + w.z * camS);
    static V2 Ground(V3 w) => new V2(w.x + w.z * 0.24f + OriginX, (w.y - w.z * 0.02f) * camS + OriginY - 1);
    V2 Flat(V3 p) { var q = Proj(World(p)); return new V2(q.x, q.y); }
    V3 H(float f, float l, float u) => pose.head + (F * f + L * l + U * u) * hs;

    float tailTop;                     // how high the near part of the tail reaches
    Slot wearing = Slot.back;          // whose colour the next Part.acc is
    void Add(V3 a, float ra, V3 b, float rb, Part part, float k, V3? up = null, float t0 = 0, float t1 = 1, float side = 0)
    {
        V3 wa = World(a), wb = World(b); V2 ga = Ground(wa), gb = Ground(wb);
        o.prims.Add(new Prim { a = new V4(Proj(wa), ra), b = new V4(Proj(wb), rb), sh = new V4(ga.x, ga.y, gb.x, gb.y), up = new V4(ViewDir(up ?? new V3(0, 0, 1)), k), info = new V4((float)part, t0, t1, part == Part.acc ? (float)wearing : side) });
    }
    // Kinds of Part.acc, told to the shader in place of the length along the bone.
    const float Striped = -10, Board = -4, Cloth = -3, Dark = -1, Light = 2, Veil = 4, Glass = 6, Gold = -9.7f, Berry = -9.5f, Leaf = -9.3f, Deep = -9.45f;      // Cloth is shaded as one sheet, facing `up`
    /// The hollow of a cat's or fox's ear: a flat triangle of its own, so that it turns and narrows with the head.
    void Hollow(V3 a, V3 b, V3 c, V3 open, float side)
    {
        o.prims.Add(new Prim { a = new V4(Proj(World(a)), ViewDir(open).z), b = new V4(Proj(World(b)), 0), up = new V4(Proj(World(c)), 0), info = new V4((float)Part.ear, 20, 0, side) });
    }
    /// The pink of a rabbit's ear: a tapered stripe that narrows as the ear turns away.
    void Stripe(V3 a, float ra, V3 b, float rb, V3 open, int piece, float side)
    {
        var p = Proj(World(a)); p.z = ViewDir(open).z;
        o.prims.Add(new Prim { a = new V4(p, ra), b = new V4(Proj(World(b)), rb), info = new V4((float)Part.ear, 21, piece, side) });
    }
    /// A flutter that is calm when standing and lively when running. The two speeds are blended: changing the speed of one
    /// wave would jump it forwards by the whole time the app has been open, and it would buzz.
    static float Wave(float time, float calm, float quick, float gust, float shift = 0) => V(sin(time * calm + shift), sin(time * (calm + quick) + shift), min(1, gust));
    static float V(float a, float b, float t) => a + (b - a) * t;
    bool thin;
    void Leg(V3 root, V3 paw, bool front)
    {
        var knee = V3.Mix(root, paw, 0.52f) + new V3(front ? -2 : 4, 0, 0); var foot = paw + new V3(3.2f, 0, 0);
        if (thin)
        {   // slim legs on small dark hooves, with a sharper bend at the hock
            knee = V3.Mix(root, paw, 0.52f) + new V3(front ? 1 : -5, 0, 0); foot = paw + new V3(2.2f, 0, -0.8f);
            Add(root, front ? 6 : 10.4f, knee, front ? 3.0f : 3.4f, front ? Part.foreleg : Part.hindleg, 5, t1: 0.5f);
            Add(knee, front ? 3.0f : 3.4f, paw, 2.3f, front ? Part.forelow : Part.hindlow, 2, t0: 0.5f);
            Add(paw + new V3(0, 0, -0.8f), 3.4f, foot, 3.1f, Part.paw, 1);
        }
        else
        {
        Add(root, front ? 8 : 9.4f, knee, 6.7f, front ? Part.foreleg : Part.hindleg, 6, t1: 0.5f);
        Add(knee, 6.7f, paw, 6, front ? Part.forelow : Part.hindlow, 4, t0: 0.5f);
        Add(paw, 6.2f, foot, 6, Part.paw, 2);
        }
        o.bones.Add(new[] { Flat(root), Flat(knee), Flat(paw), Flat(foot) });
        var w = World(V3.Mix(paw, foot, 0.5f)); var under = Proj(new V3(w.x, w.y, 0)); o.soles.Add(new V3(under.x, under.y, w.z));
    }

    public static RigFrame Build(Pose pose, Style s, float heading, EyeMode eyes, float spinner, float time, float shadow = 1, float gust = 0) => new Rig(s.animal == Animal.kancil ? Leggy(pose) : pose, heading).Run(s, eyes, spinner, time, shadow, gust);

    /// A mouse-deer stands high on thin legs: the body is carried higher over the same paws, and the head sits a little further out.
    static Pose Leggy(Pose p)
    {
        float chest = p.chest.z * 0.2f, hip = p.hip.z * 0.2f;
        p.hip.z += hip; p.chest.z += chest; p.head.z += chest + 7; p.head.x += 4; p.hip.z += 3.8f; p.hipR *= 1.10f; p.chestR *= 0.88f;
        return p;
    }
    RigFrame Run(Style s, EyeMode eyes, float spinner, float time, float shadow, float gust)
    {
        // Torso
        var axis = (pose.chest - pose.hip).Unit;
        var dorsal = (new V3(-axis.z, 0, axis.x) + new V3(0, 0, 0.001f)).Unit;
        float hr = pose.hipR * s.chub, cr = pose.chestR * s.chub;
        Add(pose.hip, hr, pose.chest, cr, Part.body, 0, dorsal);

        // Head frame
        float cyaw = cos(pose.headYaw), syaw = sin(pose.headYaw), cp = cos(pose.headPitch), sp = sin(pose.headPitch), cr2 = cos(pose.headRoll), sr = sin(pose.headRoll);
        F = new V3(cyaw * cp, syaw * cp, sp); V3 L0 = new V3(-syaw, cyaw, 0), U0 = V3.Cross(F, L0);
        L = L0 * cr2 + U0 * sr; U = U0 * cr2 - L0 * sr; hs = s.head * 1.1f;
        var neckEnd = V3.Mix(pose.chest, pose.head, 0.6f);
        if (s.animal == Animal.kancil) Add(pose.chest, cr * 0.74f, V3.Mix(pose.chest, pose.head, 0.86f), 9 * hs, Part.neck, 5, dorsal);     // a slim neck that shows
        else Add(pose.chest, cr * 0.92f, neckEnd, 13 * hs, Part.neck, 9, dorsal);
        float R = 19 * hs;
        Add(H(-1.5f, 0, 2), 18 * hs, H(3, 0, -3), 16 * hs, Part.head, 8, U);
        bool fox = s.animal == Animal.fox;
        if (fox || s.animal == Animal.dog) Add(H(8, 0, -6), 10 * hs, H(fox ? 23 : 19, 0, -7), (fox ? 3.2f : 7) * hs, Part.muzzle, 5, U);
        if (s.animal == Animal.kancil) Add(H(8, 0, -5), 9.2f * hs, H(23.5f, 0, -8.6f), 2.9f * hs, Part.muzzle, 5, U);
        if (s.animal == Animal.bear) Add(H(8, 0, -6), 9 * hs, H(15, 0, -6), 7 * hs, Part.muzzle, 3, U);

        // Ears
        float e = s.ears;
        foreach (float side in new[] { 1f, -1f })
        {
            bool leaf = s.animal == Animal.cat || fox; float flick = side > 0 ? pose.earL : pose.earR, back = pose.earBack + (leaf ? 0 : 0.6f * flick);
            if (s.animal == Animal.bunny)
            {   // A long leaf: narrow where it grows, widest past the middle, rounded at the top, and bent in one smooth curve.
                float flop = 0.12f + back * 0.7f, turn = 0.3f + min(0.9f, 0.7f * flick);
                V3 root = H(-1, side * 7, 11), mid = H(-3 - 18 * flop, side * 9, 12 + 22 * e), tip = H(-4 - 46 * flop, side * (11 + 6 * flop), 10 + 46 * e * (1 - flop * 0.5f));
                V3 bend = mid * 2 - (root + tip) * 0.5f, open = F * cos(turn) + L * (side * sin(turn));
                V3 At(float t) => V3.Mix(V3.Mix(root, bend, t), V3.Mix(bend, tip, t), t);
                for (int k = 0; k < 6; k++) Add(At(k / 6f), Wide(k / 6f), At((k + 1) / 6f), Wide((k + 1) / 6f), Part.ear, k == 0 ? 5 : 0, F, k / 6f, (k + 1) / 6f, side);
                V3 P(float t, float out_) => At(t) + open * out_;
                Stripe(P(0.14f, 4.6f), 1.8f, P(0.38f, 6.0f), 4.1f, open, 0, side);
                Stripe(P(0.38f, 6.0f), 4.1f, P(0.66f, 6.3f), 4.6f, open, 1, side);
                Stripe(P(0.66f, 6.3f), 4.6f, P(0.93f, 3.4f), 1.0f, open, 2, side);
                float Wide(float t) => t < 0.55f ? 5.6f + 2.0f * sin(PI / 2 * t / 0.55f) : 3.6f + 4.0f * cos(PI / 2 * (t - 0.55f) / 0.45f);
            }
            else if (s.animal == Animal.kancil)
            {   // An upright oval leaf: one smooth curve from a narrow root to a round top.
                float tall = e * (1 - 0.35f * back), turn = 0.4f + min(1.0f, 0.5f * flick);
                V3 root = H(-3, side * 9.5f, 11), mid = H(-4 - 4 * back, side * 14, 11 + 8.5f * tall), tip = H(-5.5f - 9 * back, side * 14.5f, 11 + 14 * tall);
                V3 bend = mid * 2 - (root + tip) * 0.5f, open = F * cos(turn) + L * (side * sin(turn));
                V3 At(float t) => V3.Mix(V3.Mix(root, bend, t), V3.Mix(bend, tip, t), t);
                float Wide(float t) => t < 0.55f ? 4.0f + 2.2f * sin(PI / 2 * t / 0.55f) : 3.9f + 2.3f * cos(PI / 2 * (t - 0.55f) / 0.45f);
                for (int k = 0; k < 6; k++) Add(At(k / 6f), Wide(k / 6f), At((k + 1) / 6f), Wide((k + 1) / 6f), Part.ear, k == 0 ? 4 : 0, F, k / 6f, (k + 1) / 6f, side);
                V3 P(float t, float out_) => At(t) + open * out_;
                Stripe(P(0.16f, 4.4f), 1.4f, P(0.42f, 5.3f), 3.2f, open, 0, side);
                Stripe(P(0.42f, 5.3f), 3.2f, P(0.68f, 5.4f), 3.4f, open, 1, side);
                Stripe(P(0.68f, 5.4f), 3.4f, P(0.90f, 3.8f), 1.6f, open, 2, side);
            }
            else if (s.animal == Animal.bear) Add(H(-2, side * 12, 12), 7 * e, H(-3 - 4 * back, side * 14, 17), 7 * e, Part.ear, 2, F, side: side);
            else if (s.animal == Animal.dog)
            {
                Add(H(-2, side * 13, 12), 6, H(-3 - 6 * back, side * 20, 6), 7.5f * e, Part.ear, 3, F, t1: 0.5f, side: side);
                Add(H(-3 - 6 * back, side * 20, 6), 7.5f * e, H(-2 - 12 * back, side * 21, 6 - 15 * e), 6 * e, Part.ear, 2, F, t0: 0.5f, side: side);
            }
            else
            {   // A flat leaf that opens forwards and a little outwards: a fan of three bones that meet in a rounded tip, with a hollow in front.
                float tall = (24 - 6 * back) * e * (1 - pose.tuck * 0.55f), turn = 0.61f + min(1.5f, 0.75f * back + flick), c = cos(turn), s2 = sin(turn); var top = H(-4.5f - 11 * back, side * (13 + 6 * back), 9 + tall);
                V3 open = F * c + L * (side * s2);
                V3 At(float across, float out_, float u) => H(-3.6f - s2 * across + c * out_, side * (9.0f + c * across + s2 * out_), u);
                foreach (float x in new[] { 0f, 1f, -1f })
                    Add(At(-4.8f * x, 0, 7 - 1.5f * x), x == 0 ? 8.8f : 7.6f, top, 1.1f + pose.tuck * 3, Part.ear, x == 0 ? 6 : 2.2f, F, 0, 1, side);
                Hollow(At(-6.9f, 7.2f, 7), At(6.5f, 6.4f, 8.4f), H(-4.5f - 11 * back + c * 1.5f, side * (13 + 6 * back + s2 * 1.5f), 9 + tall - 3.6f), open, side);
            }
        }

        thin = s.animal == Animal.kancil;
        Leg(pose.chest + new V3(0, 6, -3), pose.fl, true); Leg(pose.chest + new V3(0, -6, -3), pose.fr, true);
        Leg(pose.hip + new V3(-1, 7, -3), pose.hl, false); Leg(pose.hip + new V3(-1, -7, -3), pose.hr, false);

        // Tail
        var tp = pose.hip + pose.tailBase; float el = pose.tailUp, sd = pose.tailSide;
        var tail = new List<V2> { Flat(pose.hip), Flat(tp) }; var thick = new List<float> { 0, 0 };
        if (s.animal == Animal.bunny || s.animal == Animal.bear)
        {
            var n = pose.hip + new V3(-hr * 0.95f, 0, 4);
            Add(n, 7 * s.tail, n + new V3(-1, 0, 1), 7 * s.tail, s.animal == Animal.bunny ? Part.white : Part.tail, 1);
        }
        else if (s.animal == Animal.kancil)
        {   // a short tail held up, white underneath
            var n = pose.hip + new V3(-hr * 0.9f, 0, 6); V3 tip = n + new V3(-7 * s.tail, 0, 8 * s.tail + pose.tailUp * 2);
            Add(n, 5.2f, tip, 3.2f, Part.tail, 3); Add(n + new V3(-2, 0, -1), 3.8f, tip + new V3(-1.6f, 0, -2.4f), 2.6f, Part.white, 1);
        }
        else
        {
            const int n = 18; float seg = 60 * s.tail * (1 - pose.tuck * 0.55f) / n;
            float Rad(float t) => 5.2f - 2.2f * t + (s.fluff - 1) * 4.2f * sin(PI * min(1, 0.12f + t * 0.86f)) + (t == 0 ? 0.8f : 0);
            for (int i = 0; i < n; i++)
            {
                var q = tp + new V3(-cos(el) * cos(sd), cos(el) * sin(sd), sin(el)) * seg;
                if (!rolling) q.z = max(q.z, 4.5f);
                float t0 = (float)i / n, t1 = (float)(i + 1) / n;
                Add(tp, Rad(t0), q, Rad(t1), Part.tail, i == 0 ? 7 : 1.5f, new V3(-1, 0, 0), t0, t1);
                tp = q; tail.Add(Flat(q)); thick.Add(Rad(t1));
                if (i < n * 0.6f) tailTop = max(tailTop, q.z + Rad(t1));
                // Curls more towards the tip, with a slow wave running down it.
                float w = (float)i / (n - 1), share = 7f / n * (0.55f + 0.9f * w);
                el += pose.tailCurl * 1.16f * share; sd += (pose.tailSideCurl + pose.tailWave * sin(time * 3.2f - w * 3.4f)) * share;
            }
        }

        o.tail = s.animal == Animal.bunny || s.animal == Animal.bear || s.animal == Animal.kancil ? new[] { Flat(pose.hip + new V3(-hr * 0.95f - 2 - 3 * s.tail, 0, 5)) } : tail.ToArray();
        o.tailR = s.animal == Animal.bunny || s.animal == Animal.bear || s.animal == Animal.kancil ? new[] { 7 * s.tail } : thick.ToArray();
        // A long tail is only hidden where the flames would cover the face; a short one when it is right behind the body.
        bool stub = o.tail.Length == 1; var tipAt = o.tail[o.tail.Length - 1]; var headAt = Flat(pose.head);
        o.tailBehind = Proj(World(stub ? pose.hip + new V3(-hr, 0, 4) : tp)).z < Proj(World(stub ? pose.hip : pose.head)).z && (stub ? abs(tipAt.x - Flat(pose.hip).x) < hr * 0.5f : abs(tipAt.x - headAt.x) < 25 * hs && abs(tipAt.y - headAt.y) < 50 * hs);
        if (s.halo)
        {   // Just above the ears. A bunny wears it around them.
            float up = s.animal == Animal.bunny ? 33 : s.animal == Animal.kancil ? 30 : s.animal == Animal.bear || s.animal == Animal.dog ? 27 : 13 + 24 * e; if (s.headWear == Accessory.wizard) up = max(up, 49); else if (s.headWear == Accessory.crown) up = max(up, 36); up += 3 + sin(time * 2.2f) * 1.3f; o.halo = new V2[40];
            for (int i = 0; i < 40; i++) { float a = i / 40f * 2 * PI; o.halo[i] = Flat(H(-4 + 15 * sin(a), 15 * cos(a), up)); }
        }

        // What it wears, place by place. Each place has its own colour.
        wearing = Slot.neck;
        if (s.neckWear == Accessory.collar || s.neckWear == Accessory.bow)
        {
            V3 n = V3.Mix(pose.chest, pose.head, 0.42f), f = (pose.head - pose.chest).Unit, fw = (new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)).Unit;
            float r = 12.6f * max(s.chub, hs); var prev = n + fw * (r * 0.9f);
            for (int i = 1; i <= 10; i++) { float a = i / 10f * 2 * PI; var q = n + (fw * (cos(a) * 0.9f) + new V3(0, 1, 0) * sin(a)) * r; Add(prev, 2.6f, q, 2.6f, Part.acc, 0); prev = q; }
            var c = n + fw * (r + 2.5f) - f;
            if (s.neckWear == Accessory.collar) Add(c - f * 2.5f, 4, c - f * 3, 4, Part.white, 0);
            else
            {
                foreach (float y in new[] { 1f, -1f }) Add(c + new V3(0, y, 0), 1.6f, c + new V3(0, y * 8.5f, 0) + f * 0.5f, 5, Part.acc, 0);
                Add(c + fw * 2, 2.6f, c + fw * 2, 2.5f, Part.white, 0);
            }
        }
        else if (s.neckWear == Accessory.garland)
        {   // A Christmas wreath: leaves laid round the neck, with poinsettias
            V3 n = V3.Mix(pose.chest, pose.head, 0.36f), f = (pose.head - pose.chest).Unit, fw = (new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)).Unit, y = new V3(0, 1, 0);
            float r = 13.8f * max(s.chub, hs);
            V3 Out(float a) => fw * (cos(a) * 0.92f) + y * sin(a);
            V3 At(float a) => n + Out(a) * r;
            for (int i = 0; i < 12; i++) Add(At(i / 12f * 2 * PI), 3, At((i + 1) / 12f * 2 * PI), 3, Part.acc, 0, t0: Dark, t1: Dark);
            for (int i = 0; i < 18; i++)
            {   // pointed leaves, turned outwards and inwards, up and down in turn
                float a = i / 18f * 2 * PI, turn = i % 2 == 0 ? 1 : -1; V3 root = At(a), tip = At(a + 0.5f) + Out(a) * (turn > 0 ? 4.8f : -0.5f) + f * (turn * 2.8f);
                float shade = i % 3 == 0 ? Light : 0;
                Add(root + Out(a) * 0.8f, 3.4f, tip, 0.5f, Part.acc, 0, t0: shade, t1: shade);
            }
            // A poinsettia: broad red leaves with a pointed end, in two layers, round a knot of small yellow buds
            void Flower(float a, float size, bool full)
            {
                V3 face = (Out(a) + fw * 0.5f + f * 0.45f).Unit, across = V3.Cross(f, face).Unit, rise = V3.Cross(face, across).Unit, c = At(a) + face * 4.2f;
                void Petal(float t, float len, float wide, float lift, float kind)
                {
                    V3 way = across * cos(t) + rise * sin(t), from = c + face * lift, mid = from + way * (len * 0.55f), tip = from + way * len - face * 0.8f;
                    Add(from, 0.8f * size, mid, wide, Part.acc, 0, t0: kind, t1: kind); Add(mid, wide, tip, 0.35f, Part.acc, 0, t0: kind, t1: kind);
                }
                if (full) foreach (float t in new[] { 0.55f, 3.7f }) Petal(t, 13.5f * size, 3.2f * size, -1.6f, Leaf);
                for (int i = 0; i < 6; i++) Petal(i / 6f * 2 * PI, 11 * size, 2.7f * size, i % 2 * 0.7f, i % 2 == 0 ? Deep : Berry);
                if (full) for (int i = 0; i < 5; i++) Petal(i / 5f * 2 * PI + 0.55f, 6.8f * size, 2 * size, 2.4f, i % 2 == 0 ? Berry : Deep);
                for (int i = 0; i < (full ? 5 : 1); i++)
                {
                    float t = i * 1.26f; V3 bud = c + face * 4.2f * size + (across * cos(t) + rise * sin(t)) * (i == 0 ? 0 : 1.7f * size);
                    Add(bud, 1.15f * size, bud, 1.15f * size, Part.acc, 0, t0: Gold, t1: Gold);
                }
            }
            Flower(0, 1, true); Flower(1.45f, 0.72f, false); Flower(-1.45f, 0.72f, false);
        }
        else if (s.neckWear == Accessory.scarf)
        {   // A thick wrap, and two ends that hang down and stream behind when it runs.
            V3 n = V3.Mix(pose.chest, pose.head, 0.4f), f = (pose.head - pose.chest).Unit, fw = (new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)).Unit, rear = (pose.hip - pose.chest).Unit;
            float r = 12.4f * max(s.chub, hs); var prev = n + fw * (r * 0.9f);
            for (int i = 1; i <= 12; i++) { float a = i / 12f * 2 * PI; var q = n + (fw * (cos(a) * 0.9f) + new V3(0, 1, 0) * sin(a)) * r; Add(prev, 3.9f, q, 3.9f, Part.acc, 0); prev = q; }
            foreach (float y in new[] { 1f, -1f })
            {
                float flap = Wave(time, 3, 11, gust, y) * (0.5f + 3 * gust);
                V3 a = n + fw * (r * 0.85f) + new V3(0, 3 + y * 2.5f, 0), b = a + V3.Mix(new V3(2, y * 2, -7), rear * 11 + new V3(0, y * 3, 5 + flap), gust), c = b + V3.Mix(new V3(0, y * 2.5f + flap * 0.4f, -7 - y * 1.5f), rear * 12 + new V3(0, y * 3, -flap), gust);
                if (!rolling) { b.z = max(b.z, 5); c.z = max(c.z, 4); }
                Add(a, 3.4f, b, 3.6f, Part.acc, 1); Add(b, 3.6f, c, 3.8f, Part.acc, 1); Add(c, 2.2f, c + new V3(0, 0, -1.5f), 2.2f, Part.white, 0);
            }
        }
        else if (s.neckWear == Accessory.ring)
        {   // A swim ring round the neck, in stripes.
            V3 n = V3.Mix(pose.chest, pose.head, 0.3f), f = (pose.head - pose.chest).Unit, fw = (new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)).Unit;
            float r = 15.5f * max(s.chub, hs), bob = sin(time * 2.4f) * 0.5f;
            V3 At(int i) { float a = i / 16f * 2 * PI; return n + (fw * cos(a) + new V3(0, 1, 0) * sin(a)) * r + f * bob; }
            // the stripes are painted by how far round the ring a pixel is, so that where two pieces overlap they agree
            for (int i = 0; i < 16; i++) Add(At(i), 5.6f, At(i + 1), 5.6f, Part.acc, 0, t0: Striped - i * 0.5f, t1: Striped - (i + 1) * 0.5f);
        }
        wearing = Slot.head;
        if (s.faceWear == Accessory.rednose)
        {   // A glowing red nose, over the real one
            wearing = Slot.face;
            float out_ = s.animal == Animal.kancil ? 27f : s.animal == Animal.fox ? 26.5f : s.animal == Animal.dog ? 26.5f : s.animal == Animal.bear ? 22 : 18.8f;
            V3 at = H(out_, 0, -4.8f); Add(at, 4.2f, at, 4.2f, Part.acc, 0);
            V3 glint = H(out_ + 2.6f, -1.6f, -3); Add(glint, 1.2f, glint, 1.2f, Part.white, 0);
            wearing = Slot.head;
        }
        if (s.headWear == Accessory.santa)
        {   // A fluffy band, a soft point that folds over to one side, a bobble and a sprig of holly
            float tilt = sin(time * 2) * 2; var prev = H(1, 12.8f, 14.5f);
            for (int i = 1; i <= 16; i++) { float a = i / 16f * 2 * PI; var q = H(1 + 10.3f * -sin(a), 12.8f * cos(a), 14.5f); float puff = i % 2 == 0 ? 4.4f : 3.4f; Add(prev, puff, q, 7.8f - puff, Part.white, 0); prev = q; }
            V3 p0 = H(0.5f, 0, 15.5f), p1 = H(-2, 0, 36), p2 = H(-10, 9 + tilt * 0.5f, 40), p3 = H(-12, 18 + tilt, 28);
            V3 Bend(float k) { float m = 1 - k; return p0 * (m * m * m) + p1 * (3 * m * m * k) + p2 * (3 * m * k * k) + p3 * (k * k * k); }
            float Fat(float k) => 2.6f + 9.4f * (float)Math.Pow(1 - k, 1.25);
            for (int i = 0; i < 18; i++) { float k = i / 18f, m = (i + 1) / 18f; Add(Bend(k), Fat(k), Bend(m), Fat(m), Part.acc, 3); }
            V3 bob = H(-12.5f, 19.5f + tilt, 25.5f);
            Add(bob, 4.6f, bob, 4.6f, Part.white, 0);
            foreach (var d in new[] { new V3(3, 0, 1), new V3(-3, 0, 1), new V3(0, 3, 0), new V3(0, -3, 1), new V3(1, 1, 3), new V3(0, 1, -3) }) Add(bob + d, 2.6f, bob + d, 2.6f, Part.white, 0);
            Add(H(11.5f, 6, 16), 2.6f, H(12, 0.5f, 19.5f), 0.7f, Part.acc, 0, t0: Leaf, t1: Leaf); Add(H(11, 7.5f, 16), 2.6f, H(9.5f, 11, 22), 0.7f, Part.acc, 0, t0: Leaf, t1: Leaf);
            foreach (var at in new[] { H(14, 6, 15.5f), H(13.2f, 8.6f, 14), H(13, 8.4f, 17) }) Add(at, 1.8f, at, 1.8f, Part.acc, 0, t0: Berry, t1: Berry);
        }
        else if (s.headWear == Accessory.antlers)
        {   // Reindeer antlers, between the ears
            foreach (float y in new[] { 1f, -1f })
            {
                V3 root = H(-1, y * 6, 14), fork = H(-4, y * 11, 25), tip = H(-2, y * 12.5f, 36);
                Add(root, 3.2f, fork, 2.7f, Part.acc, 1); Add(fork, 2.7f, tip, 1.6f, Part.acc, 1);
                Add(fork, 2.4f, H(-10, y * 19, 31), 1.5f, Part.acc, 1); Add(V3.Mix(fork, tip, 0.45f), 2, H(5, y * 14, 34), 1.4f, Part.acc, 1);
                Add(tip, 1.8f, tip, 1.8f, Part.acc, 0, t0: Light, t1: Light);
            }
        }
        else if (s.headWear == Accessory.wizard)
        {   // A wide brim, and a tall point that has given up halfway
            float nod = sin(time * 1.8f) * 1.2f; var prev = H(-1, 17, 14.5f);
            for (int i = 1; i <= 12; i++) { float a = i / 12f * 2 * PI; var q = H(-1 + 15 * -sin(a), 17 * cos(a), 14.5f + 1.5f * abs(cos(a))); Add(prev, 3, q, 3, Part.acc, 0); prev = q; }
            Add(H(-1, 0, 15), 13, H(-3, 0, 27), 8.5f, Part.acc, 0); Add(H(-3, 0, 27), 8.5f, H(-6, 1, 38), 4.8f, Part.acc, 1); Add(H(-6, 1, 38), 4.8f, H(-14, 5 + nod, 43), 1.8f, Part.acc, 1);
            foreach (var (l, u, r) in new[] { (-5f, 21f, 1.9f), (4.5f, 25f, 1.5f), (-1f, 31f, 1.3f) }) { float q = (13 - (u - 15) * 0.42f), x = (float)Math.Sqrt(max(0, q * q - l * l)) - 1.5f; Add(H(x, l, u), r, H(x, l, u + 0.1f), r, Part.white, 0); }
        }
        else if (s.headWear == Accessory.crown)
        {
            var prev = H(11, 0, 17.5f);
            for (int i = 1; i <= 12; i++)
            {
                float a = i / 12f * 2 * PI; var q = H(12 * cos(a), 12.5f * sin(a), 17.5f); Add(prev, 3.6f, q, 3.6f, Part.acc, 0); prev = q;
                if (i % 2 == 0) { var tip = H(14 * cos(a), 14.5f * sin(a), 31); Add(H(12 * cos(a), 12.5f * sin(a), 19), 4.3f, tip, 1.3f, Part.acc, 0); Add(tip, 2.5f, tip + U * 0.1f, 2.5f, Part.white, 0); }
            }
        }
        else if (s.headWear == Accessory.sunhat)
        {   // A straw hat: a round crown, a wide flat brim and a ribbon.
            V3 top = U * 1 - F * 0.16f;
            V3 Around(float a, float r, float u) => H(-3 + r * cos(a), r * sin(a), u + 0.16f * -r * cos(a) * 0.6f);
            foreach (var (r, gauge) in new[] { (23f, 2.2f), (18.5f, 3f), (13.5f, 3f) })
                for (int i = 0; i < 16; i++) Add(Around(i / 16f * 2 * PI, r, 14.5f), gauge, Around((i + 1) / 16f * 2 * PI, r, 14.5f), gauge, Part.acc, 2, top, Cloth, Cloth);
            Add(H(-3, 0, 17), 11.5f, H(-3.5f, 0, 21), 10, Part.acc, 0);
            for (int i = 0; i < 14; i++) Add(Around(i / 14f * 2 * PI, 11.6f, 18), 1.7f, Around((i + 1) / 14f * 2 * PI, 11.6f, 18), 1.7f, Part.white, 0);
            foreach (float y in new[] { 2.5f, -2.5f }) Add(H(-15, y, 17.5f), 1.6f, H(-23, y * 2.4f, 12 + sin(time * 2 + y)), 1.2f, Part.white, 0);
        }
        wearing = Slot.face;
        if (s.faceWear == Accessory.glasses)
        {
            foreach (float y in new[] { 1f, -1f })
            {
                V3 lens = H(13.2f, y * 8.2f, 0.6f); Add(lens, 7.2f, H(13.2f, y * 9, 0.6f), 7.2f, Part.acc, 0);
                Add(H(17, y * 14, 2), 1.5f, H(2, y * 19.5f, 3), 1.4f, Part.acc, 0); Add(H(19.6f, y * 8.2f + 2.4f, 3.6f), 1.1f, H(19.8f, y * 8.2f + 1.2f, 4.4f), 0.9f, Part.white, 0);
            }
            Add(H(19, 3, 1.6f), 1.5f, H(19, -3, 1.6f), 1.5f, Part.acc, 0);
        }
        else if (s.faceWear == Accessory.specs)
        {   // Round wire frames: two rings the eyes look through.
            foreach (float y in new[] { 1f, -1f })
            {
                V3 Rim(float a) => H(20.2f - 2.2f * max(0, y * cos(a)), y * 8.4f + 6.6f * cos(a), 0.6f + 6.6f * sin(a));
                for (int i = 0; i < 9; i++) Add(Rim(i / 9f * 2 * PI), 1.05f, Rim((i + 1) / 9f * 2 * PI), 1.05f, Part.acc, 0);
                Add(Rim(y > 0 ? 0 : PI), 1.1f, H(2, y * 19.5f, 3), 1.0f, Part.acc, 0);
            }
            Add(H(21, 2.2f, 2.4f), 1.0f, H(21, -2.2f, 2.4f), 1.0f, Part.acc, 0);
        }
        else if (s.faceWear == Accessory.specs)
        {   // Round wire frames: two rings the eyes look through.
            foreach (float y in new[] { 1f, -1f })
            {
                V3 Rim(float a) => H(20.2f - 2.2f * max(0, y * cos(a)), y * 8.4f + 6.6f * cos(a), 0.6f + 6.6f * sin(a));
                for (int i = 0; i < 9; i++) Add(Rim(i / 9f * 2 * PI), 1.05f, Rim((i + 1) / 9f * 2 * PI), 1.05f, Part.acc, 0);
                Add(Rim(y > 0 ? 0 : PI), 1.1f, H(2, y * 19.5f, 3), 1.0f, Part.acc, 0);
            }
            Add(H(21, 2.2f, 2.4f), 1.0f, H(21, -2.2f, 2.4f), 1.0f, Part.acc, 0);
        }
        else if (s.faceWear == Accessory.goggles)
        {   // A diving mask: one wide window over both eyes and the nose, a wide strap, and a snorkel.
            bool snout = s.animal == Animal.fox || s.animal == Animal.dog || s.animal == Animal.bear;
            V3 Edge(float a)
            {
                float c = cos(a), n = sin(a), y = 16.5f * (c < 0 ? -1 : 1) * (float)Math.Pow(abs(c), 0.7), u = 8.6f * (n < 0 ? -1 : 1) * (float)Math.Pow(abs(n), 0.7);
                if (n < 0) u += (snout ? 6.5f : 3.6f) * max(0, 1 - abs(y) / (snout ? 9 : 5));          // the dip over the nose
                if (n < 0 && snout) u *= 0.82f;
                return H(21.5f - 5 * (y * y) / 272 + (snout && n < 0 ? 2.5f * max(0, 1 - abs(y) / 10) : 0), y, -0.6f + u);
            }
            for (int i = 0; i < 18; i++) Add(Edge(i / 18f * 2 * PI), 2.2f, Edge((i + 1) / 18f * 2 * PI), 2.2f, Part.acc, 0);
            Add(H(19, 9, 0), 6, H(19, -9, 0), 6, Part.acc, 0, t0: Glass, t1: Glass);
            Add(H(23.6f, 12, 4), 1.2f, H(24, 7, 5.6f), 0.9f, Part.white, 0);
            foreach (float y in new[] { 1f, -1f })
            {
                V3 last = Edge(y > 0 ? 0 : PI);
                for (int i = 1; i <= 7; i++) { float a = 1.0f + i / 7f * (PI - 1.0f); var q = H(19.5f * cos(a), y * 20 * sin(a), 0.5f + 2.5f * i / 7f); Add(last, 2.5f, q, 2.5f, Part.acc, 0, t0: Dark, t1: Dark); last = q; }
            }
            V3[] pipe = { H(21, 3, -12), H(19, 13, -12), H(12, 22, -8), H(6, 23, 4), H(3, 23, 16), H(2, 22.5f, 27) };
            for (int i = 1; i < pipe.Length; i++) Add(pipe[i - 1], 2.3f, pipe[i], 2.3f, Part.acc, 0);
            Add(pipe[5], 2.9f, pipe[5] + U * 4, 2.9f, Part.white, 0); Add(pipe[0], 2.7f, H(21, 0, -12), 2.7f, Part.acc, 0, t0: Dark, t1: Dark);
        }
        else if (s.faceWear == Accessory.hearts)
        {   // Two heart frames: two round bumps on top and a point below.
            foreach (float y in new[] { 1f, -1f })
            {
                V3 Heart(float a) { float w = sin(a), across = 7.4f * w * w * w, up = (13 * cos(a) - 5 * cos(2 * a) - 2 * cos(3 * a) - cos(4 * a)) * 0.45f; return H(20.6f - 2.2f * max(0, y * across / 7.4f), y * 8.6f + across, 1.4f + up); }
                for (int i = 0; i < 16; i++) Add(Heart(i / 16f * 2 * PI), 1.35f, Heart((i + 1) / 16f * 2 * PI), 1.35f, Part.acc, 0);
                Add(Heart(y > 0 ? PI / 2 : -PI / 2), 1.2f, H(2, y * 19.5f, 3), 1.0f, Part.acc, 0);
            }
            Add(H(21.4f, 1.8f, 3), 1.1f, H(21.4f, -1.8f, 3), 1.1f, Part.acc, 0);
        }
        else if (s.faceWear == Accessory.monocle)
        {   // One ring, and a little chain that swings.
            V3 Rim(float a) => H(20.6f - 2 * max(0, cos(a)), 8.4f + 7 * cos(a), 0.6f + 7 * sin(a));
            for (int i = 0; i < 12; i++) Add(Rim(i / 12f * 2 * PI), 1.4f, Rim((i + 1) / 12f * 2 * PI), 1.4f, Part.acc, 0);
            Add(H(21.6f, 10.6f, 4), 1.0f, H(21.7f, 8.8f, 5), 0.8f, Part.white, 0);
            V3 prev = Rim(-PI / 3); float swing = Wave(time, 2.2f, 6, gust) * (0.8f + 2 * gust);
            for (int i = 1; i <= 6; i++) { float k = i / 6f; var q = V3.Mix(Rim(-PI / 3), H(9, 19, -11), k) + U * (-4 * sin(PI * k)) + L * (swing * k * (1 - k) * 2); Add(prev, 0.6f, q, 0.6f, Part.acc, 0); Add(q, 1.05f, q + U * 0.1f, 1.05f, Part.acc, 0); prev = q; }
        }
        wearing = Slot.back;
        if (s.backWear == Accessory.cape)
        {   // Three soft strands from the shoulders, close enough to read as one cloth.
            V3 rear = (pose.hip - pose.chest).Unit, n = V3.Mix(pose.chest, pose.head, 0.3f);
            // many thin folds side by side, narrow at the shoulders and wide at the hem, shaded as one piece
            V3 Fold(float y, float k)
            {
                float flap = Wave(time, 4, 13, gust, -1.3f * k) * (0.4f + 2.4f * gust) * k * k / 3;     // the ripple runs down it, the same right across
                V3 a = n + new V3(-3, y * 6, 3.5f), b = V3.Mix(pose.chest, pose.hip, 0.55f) + dorsal * (hr + 1.5f + 5 * gust) + new V3(0, y * 11, flap * 0.4f);
                V3 c = pose.hip + dorsal * (hr + 1 + 9 * gust) + rear * (6 + 10 * gust) + new V3(0, y * 14.5f, flap), d = c + V3.Mix(new V3(-5, y * 2, -13), new V3(-19, y * 3, 3 - flap * 1.7f), gust);
                if (!rolling) { c.z = max(c.z, 7); d.z = max(d.z, 5); }
                if (gust > 0) { float over = min(1, gust) * (1 - 0.25f * y * y); c.z = V(c.z, max(c.z, tailTop + 3), over); d.z = V(d.z, max(d.z, tailTop + 6), over); }       // streams over the tail, not through it
                return k < 1 ? V3.Mix(a, b, k) : k < 2 ? V3.Mix(b, c, k - 1) : V3.Mix(c, d, k - 2);
            }
            foreach (float y in new[] { 0f, -0.34f, 0.34f, -0.67f, 0.67f, -1f, 1f })
            {
                for (int k = 0; k < 3; k++) Add(Fold(y, k), 3.6f + 0.4f * k, Fold(y, k + 1), 4.0f + 0.4f * k, Part.acc, 3, dorsal, Cloth, Cloth);
            }
            V3 lift = dorsal * (ViewDir(dorsal).z >= 0 ? 5 : -5);
            for (int i = -3; i < 3; i++) Add(Fold(i / 3f, 2.93f) + lift, 1.2f, Fold((i + 1) / 3f, 2.93f) + lift, 1.2f, Part.white, 0);        // a trim along the hem
            if (s.neckWear == Accessory.none)
            {
                V3 f = (pose.head - pose.chest).Unit, fw = (new V3(f.z, 0, -f.x) + new V3(0.001f, 0, 0)).Unit, o0 = V3.Mix(pose.chest, pose.head, 0.4f);
                float r = 12.4f * max(s.chub, hs); var prev = o0 + fw * (r * 0.9f);
                for (int i = 1; i <= 10; i++) { float g = i / 10f * 2 * PI; var q = o0 + (fw * (cos(g) * 0.9f) + new V3(0, 1, 0) * sin(g)) * r; Add(prev, 2.8f, q, 2.8f, Part.acc, 0); prev = q; }
            }
        }
        else if (s.backWear == Accessory.backpack)
        {   // A school bag: a boxy body, a lid, a pocket at the bottom, a loop on top, and a harness round the chest.
            V3 along = (pose.chest - pose.hip).Unit, mid = V3.Mix(pose.hip, pose.chest, 0.46f), side = new V3(0, 1, 0);
            float body = max(hr, cr) - 1;
            V3 At(float len, float wide, float high) => mid + along * len + side * wide + dorsal * (body + high);
            foreach (float high in new[] { 2.5f, 6, 9 })
                foreach (float y in new[] { 5.4f, 0f, -5.4f }) Add(At(-7, y, high), 4.3f, At(6, y, high), 4.3f, Part.acc, 3);
            // a darker lid over the top half, its buckle, the pocket below and a loop to carry it by
            foreach (float y in new[] { 5.4f, 0f, -5.4f }) Add(At(1.5f, y, 10.6f), 3.6f, At(6, y, 10.2f), 3.6f, Part.acc, 0, t0: Dark, t1: Dark);
            Add(At(-0.5f, 0, 13.6f), 1.7f, At(1.5f, 0, 14), 1.7f, Part.white, 0);
            foreach (float y in new[] { 3.2f, -3.2f }) Add(At(-8, y, 11), 3.2f, At(-4.5f, y, 11.6f), 3.2f, Part.acc, 0, t0: Dark, t1: Dark);
            Add(At(-3.5f, 4.4f, 14), 0.8f, At(-3.5f, -4.4f, 14), 0.8f, Part.white, 0);
            Add(At(9.5f, 3.5f, 8), 1.2f, At(12, 0, 9), 1.2f, Part.acc, 0, t0: Dark, t1: Dark); Add(At(12, 0, 9), 1.2f, At(9.5f, -3.5f, 8), 1.2f, Part.acc, 0, t0: Dark, t1: Dark);
            // the shoulder straps: from the top of the bag, over each shoulder, under the front leg and back to its bottom
            foreach (float y in new[] { 1f, -1f })
            {
                V3 On(float at, float deg) { float a = deg * PI / 180, r = V(hr, cr, at) + 0.8f; return V3.Mix(pose.hip, pose.chest, at) + dorsal * (r * cos(a)) + side * (y * r * sin(a)); }
                var path = new[] { At(5, y * 6, 4), On(0.78f, 30), On(0.9f, 60), On(0.86f, 100), On(0.68f, 122), On(0.45f, 112), On(0.3f, 80), At(-7, y * 6, 3) };
                for (int i = 1; i < path.Length; i++) Add(path[i - 1], 2.1f, path[i], 2.1f, Part.acc, 0, t0: Dark, t1: Dark);
            }
        }
        else if (s.backWear == Accessory.wings)
        {   // A bird's wing each side: an arched front edge and a row of overlapping feathers that hang from it.
            V3 rear = (pose.hip - pose.chest).Unit, root = V3.Mix(pose.chest, pose.hip, 0.28f) + dorsal * (cr * 0.8f);
            // one slow beat, the tips following a moment after the shoulder
            float Beat(float late) { float A(float speed) { float p = time * speed - late; return sin(p + 0.35f * sin(p)); } return V(A(1.9f), A(6.5f), min(1, gust)) * (0.2f + 0.14f * min(1, gust)); }
            float face = ViewDir(rear).z >= 0 ? 1 : -1;
            foreach (float y in new[] { 1f, -1f })
            {
                V3 Swing(float len, float outward, float up, float late, float lift = 0)
                {   // hinge at the shoulder, so the whole wing rises and falls together
                    float a = Beat(late), c = cos(a), s2 = sin(a);
                    return root + rear * (len + face * lift) + new V3(0, y * (6 + outward * c - up * s2), outward * s2 + up * c);
                }
                // the front edge: shoulder, elbow, wrist, tip
                (float o, float u)[] edge = { (0, 0), (10, 13), (22, 19), (33, 17) };
                (float o, float u) Edge(float k) { int i = Math.Min(2, (int)(k * 3)); float m = k * 3 - i; return (V(edge[i].o, edge[i + 1].o, m), V(edge[i].u, edge[i + 1].u, m)); }
                const int n = 12;
                for (int i = 0; i < n; i++)
                {   // long feathers that hang near the body and turn outwards towards the tip
                    float k = i / (n - 1f), a = (-98 + 90 * k * k) * PI / 180, len = 12 + 8 * sin(PI * (0.15f + 0.7f * k));
                    var at = Edge(k); float u = at.u, w = at.o, late = 0.9f * k;
                    Add(Swing(1 + 5 * k, w, u - 1, late), 4.1f, Swing(3 + 9 * k, w + len * cos(a), u + len * sin(a), late + 0.3f), 1.5f, Part.acc, 0, t0: i % 2 == 0 ? Dark : 0, t1: i % 2 == 0 ? Dark : 1);
                    // a short layer on top, where they grow from
                    Add(Swing(1 + 5 * k, w, u, late, 2.5f), 3.6f, Swing(2 + 6 * k, w + len * 0.52f * cos(a), u + len * 0.52f * sin(a), late + 0.1f, 2.5f), 2.6f, Part.acc, 0, t0: Light, t1: Light);
                }
                for (int i = 0; i < 6; i++) { var a = Edge(i / 6f); var c = Edge((i + 1) / 6f); Add(Swing(i, a.o, a.u + 0.5f, i * 0.15f, 3), 3.6f - 0.3f * i, Swing(i + 1, c.o, c.u + 0.5f, (i + 1) * 0.15f, 3), 3.3f - 0.3f * i, Part.acc, 2); }
            }
        }
        else if (s.backWear == Accessory.fairy)
        {   // Two rounded petals a side that flutter quickly, with pale veins.
            V3 rear = (pose.hip - pose.chest).Unit, root = V3.Mix(pose.chest, pose.hip, 0.3f) + dorsal * (cr * 0.8f);
            float flit = Wave(time, 9, 11, gust) * 0.2f, face = ViewDir(rear).z >= 0 ? 1 : -1;
            foreach (float y in new[] { 1f, -1f })
            {
                V3 Swing(float len, float outward, float up, float lift = 0) { float c = cos(flit), s2 = sin(flit); return root + rear * (len + face * lift) + new V3(0, y * (4 + outward * c - up * s2), outward * s2 + up * c); }
                // see-through skin: a long pointed wing above, a smaller one with a tail below
                void Skin_(V3 from, V3 wide, float r, V3 tip) { Add(from, 0.8f, wide, r, Part.acc, 0, t0: Veil, t1: Veil); Add(wide, r, tip, 0.7f, Part.acc, 0, t0: Veil, t1: Veil); }
                V3 foot = Swing(0, 0, 1), top = Swing(9, 34, 40), low = Swing(12, 24, -22);
                Skin_(foot, Swing(5, 14, 27), 7.5f, top); Skin_(foot, Swing(6, 23, 20), 7.5f, top);
                Skin_(foot, Swing(8, 22, 4), 6.5f, Swing(9, 34, 6)); Skin_(foot, Swing(10, 18, -5), 5.5f, low);
                // fine veins, on whichever face is towards us
                void Vein(float len, float outward, float up, float lift) => Add(Swing(0, 2, 2, 2), 0.8f, Swing(len, outward, up, lift), 0.45f, Part.white, 0);
                Vein(9, 30, 36, 6); Vein(7, 23, 21, 8); Vein(9, 28, 6, 6); Vein(10, 21, -12, 5);
                V3 dot = Swing(8, 27, 30, 8); Add(dot, 1.5f, dot + U * 0.1f, 1.5f, Part.white, 0);
            }
        }

        else if (s.backWear == Accessory.gift)
        {   // A parcel strapped to the back: flat sides, a golden ribbon and a bow
            V3 along = (pose.chest - pose.hip).Unit, side = V3.Cross(along, dorsal).Unit, up = V3.Cross(side, along).Unit;
            if (up.x * dorsal.x + up.y * dorsal.y + up.z * dorsal.z < 0) up = up * -1;
            const float hl = 12, hw = 12.5f, hh = 9;
            V3 c = V3.Mix(pose.hip, pose.chest, 0.4f) + up * (max(hr, cr) + hh - 1);
            V3 reach = c + along * hl + up * hh - pose.head; float near_ = R + 6;          // back away from the head if it comes close
            if (reach.Length < near_) c = c - along * min(16, near_ - reach.Length);
            void Side(V3 n, V3 a, V3 b, float out_, float ha, float hb)
            {
                if (ViewDir(n).z < -0.05f) return;                                      // the far sides are never seen
                const float g = 2.3f; int rows = (int)Math.Ceiling((hb - g) * 2 / 2.9f);
                V3 m = c + n * (out_ - g);
                for (int i = 0; i <= rows; i++) { float v = -(hb - g) + (hb - g) * 2 * i / rows; Add(m + a * -(ha - g) + b * v, g, m + a * (ha - g) + b * v, g, Part.acc, 0, n, Board, Board); }
                V3 top = c + n * (out_ - 0.6f);
                Add(top + b * -(hb - 1.6f), 1.9f, top + b * (hb - 1.6f), 1.9f, Part.acc, 0, t0: Gold, t1: Gold);
            }
            Side(up, side, along, hh, hw, hl); Side(up, along, side, hh + 0.1f, hl, hw);
            Side(side, along, up, hw, hl, hh); Side(side * -1, along, up, hw, hl, hh);
            Side(along, side, up, hl, hw, hh); Side(along * -1, side, up, hl, hw, hh);
            V3 knot = c + up * (hh + 1.5f);
            foreach (float y in new[] { 1f, -1f })
            {
                V3 a = knot + side * (y * 9) + up * 7, b = knot + side * (y * 10) + up * 0.5f;
                Add(knot, 1.9f, a, 2.1f, Part.acc, 0, t0: Gold, t1: Gold); Add(a, 2.1f, b, 2.1f, Part.acc, 0, t0: Gold, t1: Gold); Add(b, 2.1f, knot, 1.9f, Part.acc, 0, t0: Gold, t1: Gold);
            }
            Add(knot, 3, knot, 3, Part.acc, 0, t0: Gold, t1: Gold);
            foreach (float at in new[] { 0.62f, 0.22f })
            {
                V3 m = V3.Mix(pose.hip, pose.chest, at); float r = V(hr, cr, at) + 0.6f;
                V3 Band(float a) => m + up * (r * cos(a)) + side * (r * sin(a));
                for (int i = 0; i < 12; i++) Add(Band(i / 12f * 2 * PI), 1.2f, Band((i + 1) / 12f * 2 * PI), 1.2f, Part.acc, 0, t0: Dark, t1: Dark);
            }
        }
        else if (s.backWear == Accessory.surfboard)
        {   // strapped across the back, its middle over the middle of the back
            V3 along = (pose.chest - pose.hip).Unit, Y = new V3(0, 1, 0), waist = V3.Mix(pose.hip, pose.chest, 0.5f);
            V3 length = (Y * 0.62f - along * 0.78f).Unit, side = V3.Cross(length, dorsal).Unit;
            side = (side + dorsal * (side.y > 0 ? 0.3f : -0.3f)).Unit;
            V3 up = V3.Cross(length, side).Unit;
            if (up.x * dorsal.x + up.y * dorsal.y + up.z * dorsal.z < -0.01f) up = up * -1;
            V3 centre = waist - along * 4.5f + dorsal * (max(hr, cr) + 6.5f);   // a touch to the rear
            // Slide it back as far as the head needs, so that neither end nor the fin ever goes into it.
            float slide = 0;
            void Clear(float len, float wide, float high)
            {
                V3 d = centre + length * len + side * wide + up * high - pose.head; float reach = R + 4, on = d.x * along.x + d.y * along.y + d.z * along.z, inside = on * on - d.Length * d.Length + reach * reach;
                if (d.Length < reach && inside > 0) slide = max(slide, on + (float)Math.Sqrt(inside));
            }
            for (int i = 0; i <= 8; i++) { float l = -32 + 66 * i / 8f, w = 14 - 9 * Math.Abs(i - 4) / 4f; Clear(l, w, 0); Clear(l, 0, 0); Clear(l, -w, 0); }
            Clear(-31, 0, 15); Clear(-27, 0, 9);
            centre = centre - along * Math.Min(slide, 26);
            V3 At(float len, float wide, float high = 0) => centre + length * len + side * wide + up * high;
            float face = ViewDir(up).z >= 0 ? 1 : -1;          // the painted lines go on the side you can see
            float Half(float k) => k < 0.42f ? 7 + 7.5f * sin(PI / 2 * k / 0.42f) : 14.5f * (float)Math.Pow(max(0, cos(PI / 2 * (k - 0.42f) / 0.58f)), 0.8);    // rounded tail, pointed nose
            float Long(float k) => -32 + 66 * k;
            for (int i = 0; i <= 24; i++) { float k = i / 24f, h = max(0, Half(k) - 2.8f); bool band = i == 12 || i == 14 || i == 15; Add(At(Long(k), -h - 0.01f), 3, At(Long(k), h + 0.01f), 3, band ? Part.white : Part.acc, 3, up, Board, Board); }
            foreach (float y in new[] { 1f, -1f }) for (int i = 0; i < 8; i++) { float k = i / 8f, m = (i + 1) / 8f; Add(At(Long(k), y * max(0, Half(k) - 1.2f)), 1.5f, At(Long(m), y * max(0, Half(m) - 1.2f)), 1.5f, Part.acc, 0, t0: Dark, t1: Dark); }
            Add(At(-29, 0, face * 3), 0.9f, At(33, 0, face * 3), 0.6f, Part.white, 0);        // stringer
            Add(At(-23, 0, 2), 4.2f, At(-31, 0, 15), 0.9f, Part.acc, 0, t0: Dark, t1: Dark); Add(At(-28, 0, 2), 2.8f, At(-31, 0, 15), 0.9f, Part.acc, 0, t0: Dark, t1: Dark);   // fin
            foreach (float at in new[] { 0.72f, 0.3f })        // two straps round the body
            {
                V3 c = V3.Mix(pose.hip, pose.chest, at); float r = V(hr, cr, at) + 0.6f;
                V3 Band(float a) => c + dorsal * (r * cos(a)) + Y * (r * sin(a));
                for (int i = 0; i < 14; i++) Add(Band(i / 14f * 2 * PI), 1.6f, Band((i + 1) / 14f * 2 * PI), 1.6f, Part.white, 0);
            }
        }

        // Face frame, colours and switches for the shader
        var hc = Proj(World(H(1.2f, 0, 0))); var fur = Style.Vec(s.fur); float lum = fur.x * 0.3f + fur.y * 0.59f + fur.z * 0.11f;
        float Line(float x) => lum < 0.25f ? x + (1 - x) * 0.26f : x * 0.72f;
        o.u.headC = new V4(hc, R); o.u.headF = new V4(ViewDir(F), Model.Shaded ? 1 : 0); o.u.headL = new V4(ViewDir(L), 0); o.u.headU = new V4(ViewDir(U), 0);
        o.u.fur = fur; o.u.fur2 = Style.Vec(s.fur2); o.u.eye = Style.Vec(s.eye); o.u.pupil = Style.Vec(s.pupil);
        o.u.outline = Style.Vec(s.outline); o.u.inner = Style.Vec(s.inner); o.u.acc = Style.Vec(s.accessoryColor); o.u.headAcc = Style.Vec(s.headColor); o.u.faceAcc = Style.Vec(s.faceColor); o.u.neckAcc = Style.Vec(s.neckColor);
        o.u.line = new V4(Line(fur.x), Line(fur.y), Line(fur.z), 1);
        o.u.p1 = new V4((int)s.pattern, 3.4f * s.outlineWidth, (int)eyes, pose.eyeOpen);
        o.u.p2 = new V4(pose.mouth, spinner, s.nose ? 1 : 0, s.eyeSize);
        o.u.p3 = new V4(0.17f * shadow, s.pupilSize, (int)s.animal, 0);
        o.u.view.z = o.prims.Count; o.u.view.w = time;
        o.head = new V2(hc.x, hc.y); o.earTop = new V2(hc.x, max(Flat(H(-4, 13, 38)).y, Flat(H(-4, -13, 38)).y));
        o.paw = Flat(V3.Mix(pose.fl, pose.fr, clamp01((pose.fr.x - pose.fl.x) / 12 + 0.5f)) + new V3(5, 0, -4));
        o.bones.Add(tail.ToArray());
        o.bones.Add(new[] { Flat(pose.hip), Flat(V3.Mix(pose.hip, pose.chest, 0.5f)), Flat(pose.chest), Flat(neckEnd), Flat(pose.head) });
        o.bones.Add(new[] { Flat(pose.head), Flat(H(-2, 9, 14)), Flat(H(-4, 13, 36)) }); o.bones.Add(new[] { Flat(pose.head), Flat(H(-2, -9, 14)), Flat(H(-4, -13, 36)) });
        return o;
    }
}
