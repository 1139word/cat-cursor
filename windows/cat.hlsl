// The Mac shader, in HLSL.
struct Prim { float4 a, b, sh, up, info; };
struct U { float4 view, headC, headF, headL, headU, fur, fur2, eye, pupil, outline, lineC, inner, acc, p1, p2, p3, headAcc, faceAcc, neckAcc; };
cbuffer C0 : register(b0) { U u; };
cbuffer C1 : register(b1) { Prim pr[320]; };
float4 vs(uint i : SV_VertexID) : SV_Position { float2 p = float2(i & 2, (i << 1) & 2); return float4(p * 2 - 1, 0, 1); }

float cross2(float2 a, float2 b) { return a.x * b.y - a.y * b.x; }
// Exact distance to a capsule whose ends have different radii.
float cone(float2 p, float2 a, float2 b, float ra, float rb) {
    float2 ba = b - a; float l2 = dot(ba, ba), dr = ra - rb;
    if (l2 <= dr * dr + 1e-4) return min(length(p - a) - ra, length(p - b) - rb);
    float l = sqrt(l2); float2 d = ba / l, q = p - a; float2 w = float2(abs(cross2(d, q)), dot(d, q));
    float s = dr / l, c = sqrt(1 - s * s), k = dot(w, float2(-s, c));
    if (k < 0) return length(w) - ra;
    if (k > c * l) return length(w - float2(0, l)) - rb;
    return dot(w, float2(c, s)) - ra;
}
float smin(float a, float b, float k) { if (k < .01) return min(a, b); float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * .25; }
// Signed distance to a triangle; "at" gets how far along towards b and towards c the point is.
float tri(float2 p, float2 a, float2 b, float2 c, out float2 at) {
    float2 e0 = b - a, e1 = c - b, e2 = a - c, v0 = p - a, v1 = p - b, v2 = p - c;
    float2 q0 = v0 - e0 * clamp(dot(v0, e0) / max(dot(e0, e0), 1e-4), 0.0, 1.0), q1 = v1 - e1 * clamp(dot(v1, e1) / max(dot(e1, e1), 1e-4), 0.0, 1.0), q2 = v2 - e2 * clamp(dot(v2, e2) / max(dot(e2, e2), 1e-4), 0.0, 1.0);
    float area = cross2(e0, c - a), s = area < 0 ? -1.0 : 1.0, big = abs(area) < 1e-3 ? 1e-3 : area;
    at = float2(cross2(v0, c - a), cross2(e0, v0)) / big;
    float d = min(min(dot(q0, q0), dot(q1, q1)), dot(q2, q2)), side = min(min(s * cross2(e0, v0), s * cross2(e1, v1)), s * cross2(e2, v2));
    return side > 0 ? -sqrt(d) : sqrt(d);
}
float cover(float d, float aa) { return clamp(.5 - d / aa, 0.0, 1.0); }
float hash(float2 p) { return frac(sin(dot(p, float2(41.3, 289.1))) * 43758.5); }

float4 shade(float2 at) {
    float s = u.view.x, aa = 1.3 / s;
    float2 p = float2(at.x, u.view.y - at.y) / s;
    int n = int(u.view.z);
    float D = 1e3, best = -1e4, nearest = 1e3, S = 1e3, dh = 1e3, headZ = -1e4, dl = 1e3, legZ = -1e4;
    float dEar = 1e3, dEar2 = 1e3, contact = 1e3; int win = 0, near = 0; float wt = 0, nt = 0; float3 nrm = float3(0, 0, 1);
    bool lit = u.headF.w > .5; float3 soft = 0, skin = 0, front = float3(0, 0, 1); float top = -1e4;       // soft light: one smooth surface instead of many bones
    float3 hol = float3(0, 1, 1), hol2 = float3(0, 1, 1);
    int trunk = -1, throat = -1;
    float vbest = -1e4, vdist = 1e3, vkind = 0; float3 vnrm = float3(0, 0, 1); int vwin = 0;       // see-through things: fairy wings, the glass of a mask
    [loop] for (int i = 0; i < n; i++) {
        Prim q = pr[i];
        if (q.info.y >= 20) {                                                  // the inside of an ear is paint that turns with it
            float a, deep, face;
            if (q.info.y > 20.5) {                                             // a rabbit's: a tapered stripe
                face = q.a.z; float wide = .3 + .7 * abs(face); float2 along = q.b.xy - q.a.xy;
                float k = clamp(dot(p - q.a.xy, along) / max(dot(along, along), 1e-3), 0.0, 1.0);
                a = cover(cone(p, q.a.xy, q.b.xy, q.a.w * wide, q.b.w * wide), aa * 3.0) * smoothstep(.02, .3, abs(face)) * (q.info.z < .5 ? smoothstep(0.0, .7, k) : 1.0);
                deep = 1.0;
            } else {                                                           // a cat's or fox's: a triangle
                float2 in2; float ht = tri(p, q.a.xy, q.b.xy, q.up.xy, in2) - 1.3; face = q.a.w;
                a = cover(ht, aa * 2.4) * smoothstep(.02, .32, abs(face)) * smoothstep(.02, .42, in2.y);
                deep = lerp(.66, 1.0, smoothstep(0.0, .65, in2.y)) * lerp(.80, 1.07, clamp(in2.x / max(1 - in2.y, .05), 0.0, 1.0));
            }
            if (a > (q.info.w > 0 ? hol.x : hol2.x)) { float3 v = float3(a, deep, face); if (q.info.w > 0) hol = v; else hol2 = v; }
            continue;
        }
        // A piece far from this pixel cannot change it, so only its shadow is measured. This keeps a full costume light.
        int part = int(q.info.x);
        if (part == 0) trunk = i; else if (part == 1) throat = i;
        float gap = length(max(max(min(q.a.xy, q.b.xy) - p, p - max(q.a.xy, q.b.xy)), 0.0)) - max(q.a.w, q.b.w);
        if (gap < (part == 2 || part == 4 || part == 6 ? 32.0 : u.p1.y + 9.0) || part == 0) {
        float d = cone(p, q.a.xy, q.b.xy, q.a.w, q.b.w);
        D = smin(D, d, q.up.w);
        float2 ba = q.b.xy - q.a.xy; float t = clamp(dot(p - q.a.xy, ba) / max(dot(ba, ba), 1e-3), 0.0, 1.0);
        float r = lerp(q.a.w, q.b.w, t), z = lerp(q.a.z, q.b.z, t);
        bool veil = part == 10 && q.info.y > 3.5;
        if (d < nearest) { nearest = d; near = i; nt = t; }
        if (veil) {
            vdist = min(vdist, d);
            if (d < 0) {
                float2 off = p - lerp(q.a.xy, q.b.xy, t); float h = sqrt(max(r * r - dot(off, off), 0.0));
                if (z + h > vbest) { vbest = z + h; vwin = i; vkind = q.info.y; vnrm = float3(off, h) / r; }
            }
        } else if (d < 0) {
            float2 off = p - lerp(q.a.xy, q.b.xy, t); float h = sqrt(max(r * r - dot(off, off), 0.0));
            float zz = z + h;
            if (zz > best) { best = zz; win = i; wt = t; nrm = float3(off, h) / r; }
        }
        if (lit && d < 6 && !veil) {
            float2 off = p - lerp(q.a.xy, q.b.xy, t); float h = sqrt(max(r * r - dot(off, off), 0.0)), zz = z + h;
            float3 own = float3(off, h) / max(length(float3(off, h)), 1e-3); skin += own * exp(-3 * max(d, 0.0));     // skin: for the filled-in corners between two bones
            if (d < 0) { float k = part >= 10 && part != 12 ? .9 : part == 8 ? .14 : .30; if (zz > top) { soft *= exp((top - zz) * k); top = zz; } soft += exp((zz - top) * k) * own * saturate(-d * .4 + .01); }       // the nearest bone counts the most
        }
        if (part == 0) front = normalize(normalize(q.b.xyz - q.a.xyz + float3(0, 0, 1e-3)) - q.up.xyz);
        if (part == 2) { if (d < dh) { dh = d; headZ = z; } }
        if ((part == 4 || part == 6) && d > 0 && d < dl) { dl = d; legZ = z; }
        if (part == 8) { float k = lit && u.p3.z <= 1 ? 4 : 0; if (q.info.w > 0) dEar = smin(dEar, d, k); else dEar2 = smin(dEar2, d, k); }
        }
        // The shadow lies on the ground, so it is as squashed as the ground is.
        float2 gy = float2(1, 2.1);
        if (length(max(max(min(q.sh.xy, q.sh.zw) * gy - p * gy, p * gy - max(q.sh.xy, q.sh.zw) * gy), 0.0)) - max(q.a.w, q.b.w) * .85 > 16.0) continue;
        float ds = cone(p * gy, q.sh.xy * gy, q.sh.zw * gy, q.a.w * .85, q.b.w * .85);
        S = smin(S, ds, 6); if (part == 7) contact = min(contact, ds);
    }
    bool only = best < -9e3 && vbest > -9e3;                                    // nothing behind the see-through thing
    if (only) { win = vwin; wt = 0; nrm = vnrm; }
    else if (best < -9e3) { win = near; wt = nt; }
    Prim w = pr[win];
    int part = int(w.info.x), pat = int(u.p1.x);
    float T = lerp(w.info.y, w.info.z, wt), dorsal = dot(nrm, w.up.xyz);
    float3 sn = lit ? normalize((top > -9e3 ? soft : skin) + float3(0, 0, 1e-3)) : nrm;
    if (part == 10 && T < -2 && T > -9 && best > -9e3) sn = nrm = normalize(lerp(w.up.xyz + float3(0, 0, .35), nrm, T < -3.5 ? .05 : .42));    // cloth is one sheet, not many rolls
    float3 vF = u.headF.xyz, vL = u.headL.xyz, vU = u.headU.xyz;
    float2 hq = (p - u.headC.xy) / u.headC.w; float hh = 1 - dot(hq, hq);
    float3 hv = float3(hq, sqrt(max(hh, 0.0)));
    float f = dot(hv, vF), l = dot(hv, vL), uu = dot(hv, vU);
    bool isHead = part == 2 || part == 12;

    float3 col = u.fur.rgb; float m = 0;
    if (part <= 9 || part == 12) {
        if (pat == 1) {
            float wv = .04 * sin(dorsal * 5);
            if (part == 0 || part == 1) { float b = abs(frac((T + (part == 1 ? .1 : 0.0) + wv) * 3.4) - .5) * 2; m = smoothstep(0.0, .12, b - lerp(1.02, .60, clamp(dorsal * .75 + .55, 0.0, 1.0))); }
            else if (part == 9) { float b = abs(frac(T * 5.5) - .5) * 2; m = smoothstep(.0, .15, b - .5); }
            else if (part >= 3 && part <= 6) { float b = abs(frac(T * 4 + .2) - .5) * 2; m = smoothstep(.0, .15, b - .72) * step(.2, T); }
            else if (part == 2 && hh > 0) {
                float a = max(0.0, 1 - smoothstep(.35, .95, uu));
                [unroll] for (int k = -1; k <= 1; k++) { float len = k == 0 ? .30 : .42; m = max(m, (1 - smoothstep(.03, .065, abs(l - k * .2))) * smoothstep(len, len + .08, uu)); }
                if (abs(l) > .72) m = max(m, 1 - smoothstep(.03, .06, min(abs(uu - .02), abs(uu + .24))));
                
            }
        } else if (pat == 2) {
            if (part == 0) m = smoothstep(.12, .2, -dorsal - .1);
            if (part == 1) m = smoothstep(.0, .1, -dorsal - .15);
            if (part == 7) m = 1;
            if (part == 4 || part == 6) m = smoothstep(.72, .76, T);
            if (part == 9) m = smoothstep(.74, .76, T);
            if (lit && part <= 1) m = smoothstep(.60, .66, dot(sn, front));       // one clean bib
            if (part == 2 && hh > 0 && f > 0) m = max(smoothstep(.0, .06, .50 - length(float2(l * .95, uu + .52))), smoothstep(0.0, .03, .10 - abs(l) - max(0.0, uu) * .12) * step(uu, .7) * step(-.5, uu) * (u.p3.z == 1 ? 0.0 : 1.0));
            if (part == 12) m = step(dorsal, .25);
            if (lit && isHead) {        // painted on the head itself, so the white stays put while the head turns
                float3 q = float3(p - u.headC.xy, (best > -9e3 ? best : lerp(w.a.z, w.b.z, wt)) - u.headC.z) / u.headC.w;
                float qf = dot(q, vF), ql = dot(q, vL), qu = dot(q, vU), e = aa / u.headC.w;
                float side = cross2(vU.xy, vF.xy); if (abs(side) > .5) qu = lerp(qu, max(qu, cross2(q.xy, vF.xy) / side), smoothstep(.55, .75, abs(side)));       // seen from the side, the far cheek stays hidden
                float white = -.03 - .20 * saturate((qf - .45) / .85) - qu;                                  // below a line that sinks from the eyes to the nose
                if (part == 2) white = qf > 0 ? min(white, u.p3.z == 1 ? .66 - length(float2(ql * .95, qu + .50)) : .54 - length(float2(ql * .95, qu + .52))) : -1.0;
                if (u.p3.z == 1) white = min(white + .07, max(abs(ql) - lerp(.36, .125, smoothstep(.55, 1.2, qf)), -.27 - qu));       // a fox: the coat's colour runs down the bridge to the nose
                m = smoothstep(-e, e + .015, white);
                if (part == 2 && u.p3.z != 1 && qf > 0) m = max(m, smoothstep(0.0, .03, .10 - abs(l) - max(0.0, uu) * .12) * step(uu, .7) * step(-.5, uu));
            }
        } else if (pat == 3) {
            if (part == 0) m = step(.42, sin(T * 6.5 + 1.2) * .7 + dorsal * .75);
            if (part == 2 && hh > 0) m = step(.0, l * 1.1 + uu * .55 - .28 + .06 * sin(uu * 9));
            if (part == 8) m = w.info.w > 0 ? 1 : 0;
            if (part == 9) m = step(.35, T);
            if (part == 5) m = step(T, .3);
            if (u.p3.z == 4 && part == 8) m = 1;
        } else if (pat == 4) {
            if (part >= 7 && part <= 9) m = 1;
            if (part == 4 || part == 6) m = smoothstep(.45, 1.0, T);
            if (part == 2 && hh > 0) m = 1 - smoothstep(.45, .95, length(float2(l, uu + .22)) + (f < 0 ? 1.0 : 0.0));
            if (part == 12) m = 1;
        } else if (pat == 5) {
            float2 g = part == 2 ? float2(l, uu) * 2.6 + 7 : float2(T * 4 + part * 3.1, dorsal * 2.1 + 9);
            float2 c = floor(g), o = frac(g) - .5; float r = hash(c);
            m = r > .3 ? 1 - smoothstep(.2, .28, length(o - (r - .5) * .3)) : 0;
            if (part == 2 && f > .3 && uu < .25) m = 0;
            if (part == 7) m = 0;
        } else if (pat >= 6) {                                                 // hero suit
            if (part <= 1 || (part >= 3 && part <= 7)) m = 1;
            if (part == 2 && hh > 0 && f > 0) {
                float se = aa / u.headC.w;
                if (pat == 6) m = cover(max(abs(uu - .03) - .27 + .10 * abs(l) - .05 * smoothstep(0.0, .12, .12 - abs(l)), abs(l) - .93), se * 1.5);   // eye mask
                else m = 1 - cover(length(float2(l * .92, uu + .62)) - .46, se * 1.5);                       // hood, open around the mouth
            } else if (part == 2 && pat == 7) m = 1;
            if (part == 2 && pat == 6 && hh > 0 && f <= 0) m = 1 - smoothstep(.08, .12, abs(uu - .03));       // the mask's band goes round
            if (part == 8 && pat == 7) m = 1;
        }
        float rise = dot(p - u.headC.xy, vU.xy) / max(dot(vU.xy, vU.xy), .2) / u.headC.w;                 // how high above the middle of the head
        if (lit && part == 8 && u.p3.z <= 1 && (pat == 3 || pat == 4)) m = lerp(pat == 3 && hh > 0 ? step(.0, l * 1.1 + uu * .55 - .28 + .06 * sin(uu * 9)) : pat == 3 ? m : 0.0, m, smoothstep(.38, .72, rise));
        col = lerp(col, u.fur2.rgb, clamp(m, 0.0, 1.0));
        if (pat >= 6) {                                                        // boots and belt in the cape's colour
            float ac = part == 7 ? 1.0 : (part == 4 || part == 6) ? smoothstep(.70, .74, T) : part == 0 ? 1 - smoothstep(.055, .075, abs(T - .30)) : 0.0;
            col = lerp(col, u.acc.rgb, ac);
        }
        if (u.p3.z == 1 && part == 7 && pat < 6) col = u.inner.rgb;                       // fox socks
        if (u.p3.z == 3 && part == 12) col = u.fur2.rgb;                       // bear muzzle
        if (u.p3.z == 5 && pat < 6) {                                                     // mouse-deer: darker back, pale belly, white bands on the throat
            float3 white = u.fur2.rgb;
            if (part <= 2) col = lerp(col, col * float3(.78, .72, .68), smoothstep(.55, .95, dorsal) * (part == 2 ? smoothstep(.1, .7, uu) : 1.0));
            // Markings are measured on the 3D surface from the bones themselves, so they stay put however the animal turns.
            float3 at3 = float3(p, best);
            if (part == 0 && trunk >= 0) {
                Prim b = pr[trunk]; float3 ab = b.b.xyz - b.a.xyz, ax = normalize(ab + float3(1e-3, 0, 0));
                // The exact point of the trunk under this pixel: the front-most of the balls that make it up. A rough depth smears the spots when the body is seen at a slant.
                float lo = 0, hi = 1;
                [loop] for (int k = 0; k < 18; k++) {
                    float2 m = float2(lerp(lo, hi, .382), lerp(lo, hi, .618)), zz;
                    [unroll] for (int j = 0; j < 2; j++) {
                        float3 c = b.a.xyz + ab * m[j]; float rr = lerp(b.a.w, b.b.w, m[j]), dd = length(p - c.xy);
                        zz[j] = dd < rr ? c.z + sqrt(rr * rr - dd * dd) : -1e4 - (dd - rr);
                    }
                    if (zz.x > zz.y) hi = m.y; else lo = m.x;
                }
                float tm = (lo + hi) * .5, rm = lerp(b.a.w, b.b.w, tm); float3 cm = b.a.xyz + ab * tm;
                float2 off3 = p - cm.xy; off3 *= min(1.0, rm / max(length(off3), 1e-3));
                float3 skin3 = float3(cm.xy + off3, cm.z + sqrt(max(rm * rm - dot(off3, off3), 0.0))), rel = skin3 - b.a.xyz;
                float facing = (skin3.z - cm.z) / rm;                                   // 1 towards the viewer, 0 at the rim
                float along = dot(rel, ax) / max(length(ab), 1.0);
                float3 rad = rel - ax * dot(rel, ax), top3 = normalize(b.up.xyz - ax * dot(b.up.xyz, ax)), flank = cross(ax, top3);
                float round_ = atan2(abs(dot(rad, flank)), dot(rad, top3));            // 0 on the spine, pi under the belly
                float spine = 1 - smoothstep(.10, .30, round_);
                col = lerp(col, col * float3(.56, .50, .48), spine * smoothstep(-.04, .22, along) * (1 - smoothstep(.85, 1.05, along)));     // ends before the tail
                float inside = smoothstep(-.12, .08, along) * (1 - smoothstep(.82, 1.0, along));
                float spot = 0;
                [unroll] for (int row = 0; row < 3; row++) {                            // three loose rows; every spot has its own size and place
                    float g = along * 4.2 + row * .37;
                    float id = floor(g), r1 = hash(float2(id, row + 2)), r2 = hash(float2(row + 7, id)), k = frac(g) - .5 - (r1 - .5) * .42;
                    float2 d2 = float2(k * length(ab) / 4.2 * .75, (round_ - (.46 + row * .36 + (r2 - .5) * .16)) * rm);
                    float size_ = (.55 + .85 * frac(r1 * 7.31)) * (row == 2 ? .75 : 1.0);
                    spot = max(spot, (1 - smoothstep(.55 * size_, 2.3 * size_, length(d2))) * (.55 + .45 * r2) * step(.14, frac(r2 * 5.7)));
                }
                float line_ = 1 - smoothstep(.07, .14, abs(round_ - 1.42 - .10 * sin(along * 3.1)));   // one broken white line low on the flank
                line_ *= smoothstep(.25, .40, abs(frac(along * 2.3 + .15) - .5) * -1 + .65);
                col = lerp(col, lerp(col, white, .86), max(spot, line_ * .75) * inside * smoothstep(.10, .42, facing));   // no slivers at the rim
                col = lerp(col, lerp(col, white, .55), smoothstep(2.45, 3.00, round_) * smoothstep(-.15, .25, along) * (1 - smoothstep(.60, 1.0, along)));    // the pale belly, underneath only
            }
            if ((part == 1 || part == 0) && throat >= 0) {                              // three white chevrons under the chin
                Prim b = pr[throat]; float3 ab = b.b.xyz - b.a.xyz, ax = normalize(ab + float3(0, 0, 1e-3)), rel = at3 - b.a.xyz;
                float up_ = dot(rel, ax) / max(length(ab), 1.0);
                float3 rad = rel - ax * dot(rel, ax), back3 = normalize(b.up.xyz - ax * dot(b.up.xyz, ax)), flank = cross(ax, back3);
                float round_ = atan2(abs(dot(rad, flank)), -dot(rad, back3));          // 0 in the middle of the throat
                float v = up_ + .17 * round_;                                           // highest in the middle: a shape like ^
                float fore = 1;
                if (part == 0 && trunk >= 0) { float3 ta = pr[trunk].b.xyz - pr[trunk].a.xyz; fore = smoothstep(.80, 1.02, dot(at3 - pr[trunk].a.xyz, ta) / max(dot(ta, ta), 1.0)); }     // on the body, only the breast
                float on = fore * (1 - smoothstep(1.05, 1.45, round_)) * smoothstep(-.12, .02, v) * (1 - smoothstep(.85, 1.0, up_));
                float e = .035;
                float w1 = 1 - smoothstep(.065 - e, .065 + e, abs(v - .12)), w2 = 1 - smoothstep(.065 - e, .065 + e, abs(v - .37)), w3 = 1 - smoothstep(.065 - e, .065 + e, abs(v - .62));
                float white3 = max(w1, max(w2, w3));
                col = lerp(col, lerp(col * float3(.92, .90, .88), lerp(col, white, .68), white3), on);
            }
            if (part == 12) col = lerp(col, white, smoothstep(-.05, .2, -dorsal));
            if (part == 2 && hh > 0) col = lerp(col, white, smoothstep(.44, .54, -uu) * step(0, f));
            if (part == 0) col = lerp(col, col * float3(1.10, 1.06, .98), 1 - smoothstep(.1, .8, abs(dorsal)));     // a warmer flank
            if (part == 7) col = float3(.20, .13, .11);                        // hooves
            if (part == 4 || part == 6) col = lerp(col, col * float3(.66, .60, .58), smoothstep(.35, 1.0, T));
        }
        if (part == 8 && u.p3.z <= 2) {                                        // the inside of the ear
            float3 h3 = w.info.w > 0 ? hol : hol2; float deep = lit ? h3.y : 1.0;
            col = h3.z > 0 ? lerp(col, u.inner.rgb * deep, h3.x) : lerp(col, u.p3.z == 2 ? col * lerp(float3(1, 1, 1), u.inner.rgb, .35) : col * .62 + u.inner.rgb * .10, h3.x * .8);     // from behind: the back of the same triangle
        } else if (part == 8 && u.p3.z != 4) {                                 // inside of the ear
            float d = w.info.w > 0 ? dEar : dEar2, low = u.p3.z == 3 ? 1.0 : smoothstep(.12, .5, T);
            col = lerp(col, u.inner.rgb, cover(d + 2.9, aa * 2) * smoothstep(.15, .4, vF.z) * low);
        }
    } else if (part == 10) col = (w.info.w < .5 ? u.headAcc : w.info.w < 1.5 ? u.faceAcc : w.info.w < 2.5 ? u.neckAcc : u.acc).rgb * lerp(.86, 1.0, clamp(nrm.y + .7, 0.0, 1.0));
    if (part == 10 && T < -.5 && T > -2 && w.info.y > -9) col *= .76;                                    // a darker panel
    if (part == 10 && w.info.y <= -10) {                                       // stripes: measured past the ends of the piece too
        float2 ba = w.b.xy - w.a.xy; float along = lerp(w.info.y, w.info.z, clamp(dot(p - w.a.xy, ba) / max(dot(ba, ba), 1e-3), -.6, 1.6));
        float wave = sin((along + 10.25) * 3.14159265);
        col = lerp(col, float3(.97, .96, .94) * lerp(.86, 1.0, clamp(nrm.y + .7, 0.0, 1.0)), smoothstep(-.12, .12, wave));
    }
    if (part == 10 && w.info.y < -9.05 && w.info.y > -9.9)                    // things that keep their own colour: gold, a berry, a leaf
        col = (w.info.y < -9.6 ? float3(.97, .76, .24) : w.info.y < -9.47 ? float3(.90, .17, .18) : w.info.y < -9.4 ? float3(.68, .06, .12) : float3(.18, .50, .29)) * lerp(.86, 1.0, clamp(nrm.y + .7, 0.0, 1.0));
    if (part == 10 && T > 1.5 && T < 3) col = lerp(col, ((float3)(1)), .3);    // a lighter one
    else if (part == 11) col = float3(.985, .98, .96) * lerp(.9, 1.0, clamp(nrm.y + .8, 0.0, 1.0));
    if (part == 11 && u.p2.z < 5 && u.p3.w == 1) col = float3(.95, .75, .25) * lerp(.8, 1.05, clamp(nrm.y + .7, 0.0, 1.0));

    // Gently darker towards the ground, which gives light coats some volume
    col *= lerp(float3(.945, .925, .90), ((float3)(1)), smoothstep(-3.0, -.6, (p.y - u.headC.y) / u.headC.w));

    // Soft crease where the head or a leg overlaps the body
    if (!isHead && part != 8 && part < 10 && headZ > best && dh > 0) col = lerp(col, u.lineC.rgb, cover(abs(dh - .5) - .3, aa) * .85 * smoothstep(.12, .4, vF.z) * smoothstep(-.35, .75, dot(normalize(p - u.headC.xy), normalize(float2(-vF.x, -.45)))));
    if (part < 8 && !isHead && legZ + 2 > best && dl < 2) col = lerp(col, u.lineC.rgb, cover(abs(dl - .4) - .25, aa) * .55);

    if (lit) {
        // A soft lamp at the upper left, where the shadow on the ground says it is
        float3 lamp = float3(-.46, .66, .594); float w0 = dot(sn, lamp), day = smoothstep(-.75, .85, w0), edge = 1 - saturate(sn.z);
        float lum = dot(col, float3(.3, .59, .11));
        float near2 = !isHead && part != 8 && part < 10 ? exp(-max(dh, 0.0) / 6) * smoothstep(-9.0, 9.0, headZ - best) : 0.0;       // under the chin
        float legs = part < 8 && !isHead ? exp(-max(dl, 0.0) / 3.5) * smoothstep(-6.0, 6.0, legZ - best) : 0.0;                     // beside a leg
        float dim = (1 - day) * .50 + near2 * .26 + legs * .20;
        float3 deep = col * lerp(float3(.50, .40, .46), col, .35);                                                 // shade keeps the colour of the coat
        col = lerp(col, deep, saturate(dim));
        col += (1 - col) * (.20 * pow(saturate(w0), 3) * lerp(.7, 1.0, lum) + .16 * pow(edge, 3) * saturate(sn.y * .8 + .35) * lerp(1.0, .5, lum));
        if (part >= 10 && part != 12) col += (1 - col) * .35 * pow(saturate(dot(sn, normalize(lamp + float3(0, 0, 1)))), 28);       // cloth and bells shine a little
    }

    // Face
    if (isHead && hh > 0 && f > 0) {
        float es = .245 * u.p2.w, ex = .43;
        float2 e = float2(abs(l) - ex, uu - .03) / es; float fw = max(aa / u.headC.w / es * 1.1 / max(.3, abs(f)), .02);
        float3 bare = col; float seen = lit ? smoothstep(.10, .26, dot(vF * .9 + vL * (l > 0 ? ex : -ex), float3(0, 0, 1))) : 1.0;       // no sliver of the eye on the far side
        if (abs(l) < 1) {
            int mode = int(u.p1.z); float open = u.p1.w;
            if (mode == 0 && open < .25) mode = 2;
            if (mode == 0) {
                float2 g = float2(e.x, e.y / lerp(.4, 1.0, open)); float r = length(g);
                float3 iris = u.eye.rgb, hole = u.pupil.rgb;
                if (lit) { iris *= lerp(1.08, .66, smoothstep(-.7, .95, g.y)); hole += (1 - hole) * .17 * smoothstep(.15, -.75, g.y) * cover(r - .92 * u.p3.y, .25); }       // glassy: dark under the lid, light below
                if (lit) col *= 1 - .22 * smoothstep(1.35, .95, r);
                col = lerp(col, iris, cover(r - 1, fw));
                col = lerp(col, hole, cover(r - u.p3.y, fw));
                if (lit) col = lerp(col, ((float3)(1)), .55 * cover(length(g - float2(.26, -.30)) - .085, fw));
                float gl = u.p3.y > .8 ? .24 : .15;                              // a glint, on the same side in both eyes
                col = lerp(col, ((float3)(1)), cover(length(g - float2(-.24, .30)) - gl, fw));
            } else if (mode == 3) {
                float r = length(e), a = atan2(e.y, e.x) / 6.28318 * (l > 0 ? 1 : -1);
                float sp = abs(frac(r * 2.1 - a - u.view.w * 1.5) - .5) * 2;
                col = lerp(col, u.eye.rgb, cover(r - 1.05, fw) * smoothstep(.35, .6, sp));
            } else {
                float sg = mode == 1 ? 1 : -1; float2 g = float2(e.x, (e.y * sg + .45));
                float arc = max(abs(length(g) - 1) - .17, -(g.y - .25));
                float3 ec = dot(abs(u.eye.rgb - u.fur.rgb), ((float3)(1))) > .5 && u.p3.y < .8 ? u.eye.rgb : u.pupil.rgb;
                if (dot(abs(ec - u.fur.rgb), ((float3)(1))) < .3) ec = u.eye.rgb;
                col = lerp(col, ec, cover(arc, fw));
            }
        }
        if (lit) { float far = length(float3(p - u.headC.xy, (best > -9e3 ? best : lerp(w.a.z, w.b.z, wt)) - u.headC.z)) / u.headC.w; seen *= smoothstep(1.28, 1.16, far); }       // and none on the snout
        col = lerp(bare, col, seen);
        float fa = aa / u.headC.w * 1.2;
        if (u.p2.x > .03) {                                                     // open mouth
            float k = u.p2.x; float2 g = float2(l, uu + .42);
            float mth = max(length(g / float2(.20, .30 * k)) - 1, (g.y - .12 * k) / .2) * .2;
            col = lerp(col, float3(.66, .13, .18), cover(mth, fa));
            col = lerp(col, float3(.95, .50, .52), cover(max(mth, (length((g + float2(0, .22 * k)) / float2(.13, .12)) - 1) * .12), fa));
            float tooth = max(abs(abs(l) - .09) - .035 * clamp((g.y + .02) / (.12 * k) , 0.0, 1.0), -g.y - .02);
            col = lerp(col, ((float3)(1)), cover(max(tooth, mth), fa) * step(.4, k));
        }
        if (u.p2.y >= 0) {                                                      // loading spinner on the forehead
            float2 g = float2(l, uu - .52); float r = length(g), a = atan2(g.x, g.y) / 6.28318;
            float cell = floor(a * 8 + .5), ca = cell / 8 * 6.28318; float2 c = float2(sin(ca), cos(ca)) * .155;
            float on = frac(cell / 8 - u.p2.y);
            float3 sc = dot(u.fur.rgb, ((float3)(.33))) > .5 ? ((float3)(.1)) : ((float3)(1));
            col = lerp(col, sc, cover(length(g - c) - .036, fa) * lerp(.15, 1.0, on * on) * step(r, .3));
        }
    }
    if ((u.p2.z > 0 || u.p3.z == 1 || u.p3.z == 4 || u.p3.z == 5) && isHead && vF.z > -.25) { // nose, sits on the muzzle tip
        float reach = u.p3.z == 5 ? 1.40 : u.p3.z == 1 ? 1.34 : (u.p3.z == 4 ? 1.36 : (u.p3.z == 3 ? 1.12 : .97));
        float2 c = u.headC.xy + (vF.xy * reach - vU.xy * (reach > 1.05 ? .24 : .26)) * u.headC.w;
        float2 g = (p - c) / u.headC.w; float3 nc = reach > 1.05 ? float3(.1, .07, .07) : float3(.93, .50, .55);
        float w2 = (reach > 1.05 ? .15 : .085) * max(.55, abs(vF.z)), h2 = reach > 1.05 ? .11 : .06;
        if (lit) nc += (1 - nc) * .45 * smoothstep(1.0, .1, length((g - float2(-.22 * w2, .38 * h2)) / float2(w2 * .6, h2 * .42)));
        col = lerp(col, nc, cover((length(g / float2(w2, h2)) - 1) * h2, aa / u.headC.w));
    }

    float veiled = 1;                                                          // how solid this pixel is
    if (vbest > best) {
        bool glass = vkind > 5;
        float3 tint = glass ? float3(.62, .86, .96) : lerp(u.acc.rgb, float3(.62, .90, 1.0), .55 * smoothstep(-1.0, -7.0, vdist));      // wings shimmer towards blue
        float edge = glass ? 0.0 : smoothstep(-2.2, -.6, vdist);                // a pale line round the wing
        tint = lerp(tint, ((float3)(1)), .65 * edge);
        float a = glass ? .22 : lerp(.55, .92, edge);
        if (only) { col = tint; veiled = a; }
        else col = lerp(col, tint, a * .85);
    }
    float inside = cover(D, aa), ow = u.p1.y, rim = cover(D - ow, aa);
    float shadow = u.p3.x * (.85 * smoothstep(9.0, -12.0, S) + .75 * smoothstep(8.0, -5.0, contact));
    float halo = .10 * smoothstep(ow + 3.5, ow, D);                             // keeps the white edge readable on white pages
    float4 c = float4(0, 0, 0, max(shadow, halo));
    c = c * (1 - rim) + float4(u.outline.rgb, 1) * rim;
    // a see-through pixel has no white sticker behind it, so the desktop shows
    c = c * (1 - inside) + float4(col * veiled, veiled) * inside;
    return c;
}
// Coat markings have hard edges, so pixels where the colour changes are drawn from four samples.
float4 fs(float4 pos : SV_Position) : SV_Target {
    float4 c = shade(pos.xy); float3 e = fwidth(c.rgb);
    if (max(e.x, max(e.y, e.z)) < .06) return c;
    return (shade(pos.xy + float2(-.125, -.375)) + shade(pos.xy + float2(.375, -.125)) + shade(pos.xy + float2(-.375, .125)) + shade(pos.xy + float2(.125, .375))) * .25;
}
