"""
Generates the Maya / Dana character sprites as SVG (one per expression), in a painted style:
modelled skin, strand-by-strand hair, detailed eyes/lips/hands and textured clothing.
Render to PNG with render.js. Canvas matches CharacterView: 612 x 980, bust anchored at the bottom.

    python3 make_characters.py out_dir
    node render.js out_dir ../../Assets/VisualNovel/Art/Characters

Every expression is drawn per pose: {id}_{expression}.png relaxed,
{id}_{expression}_lips.png with the cigarette hanging from the mouth (Maya only), and
{id}_{expression}_smoke.png with one hand raised holding the cigarette. The game shows
the second set only while that character has the cigarette (@ember in the story script).

Anchors the game relies on: lit end of the cigarette at CIGARETTE_TIP, mirrored for Dana; (353, 400) when it hangs from the lips; mouths around (306, 364).
"""
import math
import os
import random
import re
import sys

W, H = 612, 980
CX = 306
EYE_Y = 300
EYE_DX = 33

# ---------------------------------------------------------------- expressions
# lid: upper-lid opening (0 = closed), low: lower-lid lift, gaze: iris offset,
# brow: (raise L, raise R, inner lift), blush 0..1, tilt: head tilt in degrees
# mouth: w half width, l/r corner lift, open gap, plus lip fullness multiplier
EXPR = {
    "neutral":    dict(lid=0.86, low=0, gaze=(0, 0), brow=(0, 0, 0), blush=0.10, tilt=0,
                       mouth=dict(w=21, l=0.5, r=0.5, open=0)),
    "tired":      dict(lid=0.52, low=0, gaze=(0, 2), brow=(-2, -2, 3), blush=0.0, tilt=2, bags=True,
                       mouth=dict(w=20, l=-2, r=-2, open=0)),
    "smirk":      dict(lid=0.68, low=2, gaze=(3, 0), brow=(-1, 5, -2), blush=0.10, tilt=-2,
                       mouth=dict(w=22, l=0, r=6.5, open=0)),
    "amused":     dict(lid=0.72, low=3, gaze=(0, 0), brow=(3, 3, 0), blush=0.30, tilt=2,
                       mouth=dict(w=25, l=6, r=6, open=0)),
    "soft":       dict(lid=0.66, low=2, gaze=(0, 1), brow=(1, 1, 3), blush=0.45, tilt=3,
                       mouth=dict(w=22, l=3.5, r=3.5, open=0)),
    "shy":        dict(lid=0.56, low=1, gaze=(-5, 3), brow=(2, 2, 5), blush=0.95, tilt=-4,
                       mouth=dict(w=17, l=2.5, r=1.5, open=0)),
    "laugh":      dict(lid=0.0, low=0, gaze=(0, 0), brow=(5, 5, 1), blush=0.50, tilt=-3,
                       mouth=dict(w=28, l=8, r=8, open=12)),
    "curious":    dict(lid=1.02, low=0, gaze=(2, -1), brow=(3, 8, 1), blush=0.10, tilt=4,
                       mouth=dict(w=16, l=1, r=1, open=3)),
    "thoughtful": dict(lid=0.80, low=0, gaze=(5, -4), brow=(1, 4, -3), blush=0.05, tilt=-2,
                       mouth=dict(w=17, l=-1.5, r=1.5, open=0)),
    "surprised":  dict(lid=1.18, low=-1, gaze=(0, 0), brow=(9, 9, 2), blush=0.20, tilt=0,
                       mouth=dict(w=13, l=-1, r=-1, open=12)),
    # faces for the smoking actions (act_* sprites only)
    "drag":       dict(lid=0.22, low=2, gaze=(0, 2), brow=(1, 1, 3), blush=0.15, tilt=3,
                       mouth=dict(w=11, l=0, r=0, open=0)),
    "light":      dict(lid=0.42, low=1, gaze=(3, 6), brow=(0, 1, 3), blush=0.05, tilt=4,
                       mouth=dict(w=13, l=0, r=0, open=0)),
    "pack":       dict(lid=0.55, low=0, gaze=(4, 7), brow=(0, 0, 1), blush=0.05, tilt=3,
                       mouth=dict(w=19, l=0.5, r=0.5, open=0)),
}

# ---------------------------------------------------------------- characters
# light: +1 = the lamp is on image-right (Maya stands left, facing it), -1 = image-left
MAYA = dict(
    id="maya", light=1, seed=11,
    skin="#e6b79b", light_skin="#fbdcc3", shade="#b3705a", deep="#6d3638", flush="#d9615c",
    lip="#b25f5b", lip_dark="#7d3539",
    iris="#6a4a2e", iris_hi="#b98a52", iris_dark="#2a1a12",
    hair=["#121017", "#1c1922", "#28232f", "#39323f"], hair_hi="#7d7486", brow="#211b22",
    shadow_make="#6b4350", lash="#140d11", bags=0.28, freckles=0,
    eye_tilt=5, eye_scale=.96, lips=.9,
)
DANA = dict(
    id="dana", light=-1, seed=29,
    skin="#dba385", light_skin="#f8cfae", shade="#a5624a", deep="#66302a", flush="#d2604f",
    lip="#b8605a", lip_dark="#7f3834",
    iris="#4c7049", iris_hi="#a2b871", iris_dark="#1c2e20",
    hair=["#431a10", "#662b18", "#853c21", "#a4532d"], hair_hi="#e39a5c", brow="#6a3320",
    shadow_make="#8a5140", lash="#24120f", bags=0.08, freckles=110,
    eye_tilt=1, eye_scale=1.0, lips=1.06,
)
RIM = "#ffb06a"
COOL = "#2c3f78"

# Maya: longer, sharper jaw. Dana: rounder cheeks, softer chin.
FACES = {
    "maya": ("M 306,186 C 262,186 238,220 238,266 C 238,298 240,318 247,340 C 252,362 276,389 293,399 "
             "C 300,403 312,403 319,399 C 336,389 360,362 365,340 C 372,318 374,298 374,266 C 374,220 350,186 306,186 Z"),
    "dana": ("M 306,186 C 262,186 237,220 237,266 C 237,300 238,324 246,346 C 253,366 270,384 286,393 "
             "C 297,399 315,399 326,393 C 342,384 359,366 366,346 C 374,324 375,300 375,266 C 375,220 350,186 306,186 Z"),
}
NECK = ("M 272,350 C 275,388 274,408 268,422 C 256,438 226,446 190,458 L 250,640 L 362,640 L 422,458 "
        "C 386,446 356,438 344,422 C 338,408 337,388 340,350 Z")


# ---------------------------------------------------------------- helpers
def rgb(h):
    return [int(h[i:i + 2], 16) for i in (1, 3, 5)]


def mix(a, b, t):
    return "#" + "".join(f"{round(x + (y - x) * t):02x}" for x, y in zip(rgb(a), rgb(b)))


def f(v):
    return f"{v:.1f}"


def path(d, fill="none", op=1, blur=0, stroke=None, sw=0, extra=""):
    s = f'<path d="{d}" fill="{fill}"'
    if op != 1:
        s += f' opacity="{op:.3f}"'
    if stroke:
        s += f' stroke="{stroke}" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round"'
    if blur:
        s += f' filter="url(#b{blur})"'
    return s + f' {extra}/>'


def ell(x, y, rx, ry, fill, op=1, blur=0, rot=0):
    r = f' transform="rotate({rot} {f(x)} {f(y)})"' if rot else ""
    b = f' filter="url(#b{blur})"' if blur else ""
    return f'<ellipse cx="{f(x)}" cy="{f(y)}" rx="{f(rx)}" ry="{f(ry)}" fill="{fill}" opacity="{op:.3f}"{b}{r}/>'


def clip(cid, d, body):
    return f'<clipPath id="{cid}"><path d="{d}"/></clipPath><g clip-path="url(#{cid})">{body}</g>'


def bez(p, t):
    u = 1 - t
    k = (u ** 3, 3 * u * u * t, 3 * u * t * t, t ** 3)
    return (sum(a * q[0] for a, q in zip(k, p)), sum(a * q[1] for a, q in zip(k, p)))


def ribbon(pts, width):
    """Closed outline around a polyline; width(t) gives the half width."""
    a, b = [], []
    n = len(pts) - 1
    for i, (x, y) in enumerate(pts):
        x0, y0 = pts[max(0, i - 1)]
        x1, y1 = pts[min(n, i + 1)]
        dx, dy = x1 - x0, y1 - y0
        m = math.hypot(dx, dy) or 1
        w = width(i / n)
        a.append((x - dy / m * w, y + dx / m * w))
        b.append((x + dy / m * w, y - dx / m * w))
    return "M " + " L ".join(f"{f(x)},{f(y)}" for x, y in a + b[::-1]) + " Z"


def spline(pts, n=8):
    """Catmull-Rom through the given points."""
    p = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(1, len(p) - 2):
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * (2 * p[i][j] + (p[i + 1][j] - p[i - 1][j]) * t
                                    + (2 * p[i - 1][j] - 5 * p[i][j] + 4 * p[i + 1][j] - p[i + 2][j]) * t * t
                                    + (3 * p[i][j] - p[i - 1][j] - 3 * p[i + 1][j] + p[i + 2][j]) * t ** 3)
                             for j in (0, 1)))
    out.append(pts[-1])
    return out


# ---------------------------------------------------------------- hair
def strands(rng, a, b, n, cols, hi, light_t=None, root=.35, width=(1.2, 3.4), jitter=5, band=(0.22, 0.42), sheen=0.5, end=0.12):
    """Tapered locks interpolated between guide curves a and b, dark first, plus a sheen band."""
    items = []
    for i in range(n):
        s = min(1, max(0, (i + rng.uniform(-.8, .8)) / max(1, n - 1)))
        p = [[a[k][j] + (b[k][j] - a[k][j]) * s for j in (0, 1)] for k in range(4)]
        for k, amt in ((1, 0.6), (2, 0.8), (3, 1.0)):
            p[k][0] += rng.uniform(-jitter, jitter) * amt
            p[k][1] += rng.uniform(-jitter, jitter) * amt
        w = rng.uniform(*width)
        stop = 1 - rng.uniform(0, end)
        tone = rng.random()
        items.append((tone, p, w, stop, s))
    items.sort(key=lambda q: q[0] + rng.uniform(-.35, .35))
    out = []
    for tone, p, w, stop, s in items:
        lit = tone if light_t is None else tone * 0.55 + 0.45 * (1 - abs(s - light_t))
        idx = min(len(cols) - 1.001, max(0, lit * (len(cols) - 1)))
        c = mix(cols[int(idx)], cols[int(idx) + 1], idx - int(idx))
        pts = [bez(p, stop * k / 16) for k in range(17)]
        out.append(path(ribbon(pts, lambda t: w * min(1, root + t * 3) * (1 - t ** 5)), c, 0.92))
    for tone, p, w, stop, s in items:
        if rng.random() > sheen:
            continue
        t0 = band[0] + rng.uniform(-.06, .06)
        t1 = band[1] + rng.uniform(-.08, .08)
        pts = [bez(p, t0 + (t1 - t0) * k / 10) for k in range(11)]
        k = 1 if light_t is None else max(.25, 1 - abs(s - light_t))
        out.append(path(ribbon(pts, lambda t: w * .42 * math.sin(math.pi * t)), hi, rng.uniform(.22, .62) * k))
    return "".join(out)


def lock(rng, p, w, cols, hi, n=9):
    """One loose lock of hair: a small bundle that tapers to a point."""
    a = [(x - w * k, y) for (x, y), k in zip(p, (.3, 1, .9, .1))]
    b = [(x + w * k, y) for (x, y), k in zip(p, (.3, 1, .9, .1))]
    return strands(rng, a, b, n, cols, hi, width=(.7, 1.9), jitter=1.6, band=(.3, .6), sheen=.35, end=.25, root=0)


def flyaways(r, a, b, col):
    """Fine stray hairs that follow the outline of the head."""
    o = ""
    for side, m in ((a, -1), (b, 1)):
        for _ in range(9):
            t0 = r.uniform(.12, .7)
            t1 = min(.98, t0 + r.uniform(.12, .3))
            k = r.uniform(1, 5)
            pts = []
            for i in range(9):
                x, y = bez(side, t0 + (t1 - t0) * i / 8)
                e = k * math.sin(math.pi * i / 8 * .75)
                pts.append((x + m * e, y - e * .5))
            o += path(ribbon(pts, lambda t: .45 * (1 - t) + .1), col, .7)
    return o


def maya_hair(c):
    r = random.Random(c["seed"])
    cols, hi = c["hair"], c["hair_hi"]
    back_d = ("M 306,164 C 226,164 204,226 204,300 C 204,346 208,374 214,392 C 232,400 256,398 272,392 "
              "L 340,392 C 356,398 380,400 398,392 C 404,374 408,346 408,300 C 408,226 386,164 306,164 Z")
    back = path(back_d, cols[0])
    back += strands(r, [(300, 176), (206, 190), (204, 300), (222, 402)], [(306, 190), (262, 240), (262, 330), (282, 396)],
                    46, cols[:3], hi, sheen=0)
    back += strands(r, [(310, 176), (406, 190), (408, 300), (390, 402)], [(306, 190), (350, 240), (350, 330), (330, 396)],
                    46, cols[:3], hi, sheen=0)
    # side part at image-right; heavy swept fringe to image-left
    left_out = [(334, 166), (236, 150), (194, 240), (213, 404)]
    left_in = [(338, 180), (328, 248), (228, 238), (247, 398)]
    right_out = [(330, 165), (398, 160), (420, 260), (399, 404)]
    right_in = [(338, 180), (372, 206), (378, 270), (366, 400)]

    def slab(o, i):
        return ("M {},{} C {},{} {},{} {},{} L {},{} C {},{} {},{} {},{} Z"
                .format(*sum(map(list, o), []), *sum(map(list, i[::-1]), [])))
    def under(o, i):   # solid under-colour stops short so the tips stay wispy
        o2, i2 = o[:3] + [(o[3][0] + (3 if o[3][0] < CX else -3), o[3][1] - 12)], i[:3] + [(i[3][0], i[3][1] - 14)]
        return path(slab(o2, i2), cols[1])
    front = under(right_out, right_in) + under(left_out, left_in)
    front += strands(r, right_in, right_out, 80, cols, hi, light_t=.7, band=(.2, .42), sheen=.75, end=.06)
    front += strands(r, left_in, left_out, 150, cols, hi, light_t=.45, band=(.26, .42), sheen=.6, jitter=5, width=(1.2, 3), end=.06)
    # loose pieces crossing the forehead and framing the cheeks
    for p, w in [([(334, 180), (324, 244), (268, 246), (262, 326)], 4),
                 ([(332, 180), (318, 244), (244, 250), (256, 352)], 5),
                 ([(340, 180), (366, 208), (376, 270), (361, 350)], 3.4),
                 ([(208, 330), (204, 360), (206, 384), (200, 402)], 3),
                 ([(402, 330), (408, 362), (404, 386), (412, 402)], 3)]:
        front += lock(r, p, w, cols, hi)
    front += flyaways(r, left_out, right_out, cols[2])
    return back, front, "", left_in


def dana_hair(c):
    r = random.Random(c["seed"])
    cols, hi = c["hair"], c["hair_hi"]
    back = path("M 306,166 C 236,166 220,220 222,280 C 223,330 240,366 280,394 L 332,394 C 372,366 389,330 390,280 "
                "C 392,220 376,166 306,166 Z", cols[0])
    lo, li = [(300, 167), (232, 158), (206, 232), (232, 338)], [(299, 205), (264, 208), (238, 240), (240, 318)]
    ro, ri = [(300, 167), (380, 158), (406, 232), (380, 338)], [(301, 205), (346, 208), (374, 240), (372, 318)]
    front = ""
    for o, i, lt in ((ro, ri, .3), (lo, li, .6)):
        front += path("M {},{} C {},{} {},{} {},{} L {},{} C {},{} {},{} {},{} Z"
                      .format(*sum(map(list, o), []), *sum(map(list, i[::-1]), [])), cols[1])
        front += strands(r, i, o, 105, cols, hi, light_t=lt, width=(1, 2.7), jitter=3, band=(.24, .5), sheen=.7)
    front += path("M 300,168 C 299,178 299,190 300,204", stroke=c["shade"], sw=1.6, op=.75)
    # soft hairline: fine hairs that start just below the edge and sweep back with it
    for side in (li, ri):
        dx = 1 if side is li else -1
        for _ in range(60):
            t = r.uniform(.04, .75)
            pts = [bez(side, t + .10 * k / 5) for k in range(6)]
            g = r.uniform(.5, 4)
            pts = [(x + dx * g * (1 - k / 5) * .6, y + g * (1 - k / 5)) for k, (x, y) in enumerate(pts)]
            front += path(ribbon(pts, lambda t: .2 + .5 * t), r.choice(cols[1:]), .6)
    slabs, front = front, ""
    # loose face-framing pieces
    for p, w in [([(294, 176), (246, 200), (232, 300), (250, 384)], 5),
                 ([(290, 178), (250, 206), (244, 290), (240, 356)], 3.2),
                 ([(308, 176), (364, 200), (382, 300), (362, 388)], 5),
                 ([(312, 178), (366, 208), (372, 296), (374, 352)], 3),
                 ([(297, 184), (270, 204), (252, 236), (251, 288)], 2)]:
        front += lock(r, p, w, cols, hi, n=13)
    front += flyaways(r, lo, ro, cols[3])
    # low ponytail brought forward over her right shoulder (image-left)
    ta, tb = [(252, 346), (184, 404), (186, 520), (212, 622)], [(278, 384), (246, 430), (256, 530), (222, 616)]
    tail = path("M 250,388 C 190,430 184,530 214,626 C 262,560 262,450 272,404 Z", "#000", .35, 8, extra='transform="translate(8 8)"')
    tail += path("M 252,346 C 186,404 188,520 212,612 C 254,540 246,430 278,384 Z", cols[1])
    tail += strands(r, ta, tb, 78, cols, hi, light_t=.3, width=(1.2, 3), jitter=6, band=(.3, .58), sheen=.7, end=.16)
    return back, (slabs, front), tail, li


# ---------------------------------------------------------------- face
def eye(m, p, c, r):
    """m = -1 image-left, +1 image-right. u > 0 points to the outer corner."""
    x, y = CX + m * EYE_DX, EYE_Y
    X = lambda u: f(x + m * u)
    sk, sh, deep = c["skin"], c["shade"], c["deep"]
    lid, low = p["lid"], p["low"]
    out = []
    # socket + eye make-up
    out.append(ell(x + m * 2, y - 8, 24, 12, c["shadow_make"], .30, 4))
    out.append(ell(x - m * 17, y - 8, 7, 11, sh, .38, 4))
    if lid <= .01:
        top = [(-19, 3), (-9, -9), (9, -10), (20, 1)]
        d = f"M {X(-19)},{y+3} C {X(-9)},{y-9} {X(9)},{y-10} {X(20)},{y+1}"
        out.append(path(f"M {X(-18)},{y-6} C {X(-8)},{y-17} {X(9)},{y-18} {X(20)},{y-6}", stroke=deep, sw=1.3, op=.55))
        pts = [bez(top, k / 16) for k in range(17)]
        out.append(path(ribbon([(x + m * a, y + b) for a, b in pts], lambda t: .7 + 1.5 * math.sin(math.pi * min(1, t * .75 + .15))), c["lash"]))
        for k in range(11):
            t = .3 + .7 * k / 10
            a, b = bez(top, t)
            out.append(path(f"M {X(a)},{f(y+b)} q {f(m*(1+3*t))},{f(2.5)} {f(m*(1.5+6*t))},{f(3.4-2.4*t)}", stroke=c["lash"], sw=1.1))
        out.append(path(f"M {X(-14)},{y+9} C {X(-5)},{y+13} {X(8)},{y+12} {X(17)},{y+7}", stroke=sh, sw=2, op=.5, blur=1))
        return "".join(out)
    h, b = 15.2 * lid, 9.2 - low * 1.5
    top = [(-19, 4), (-13, 3 - h), (7, -h * 1.12), (20, -2.5)]
    tp = lambda q: f"{X(q[0])},{f(y + q[1])}"
    upper = f"{tp(top[0])} C {tp(top[1])} {tp(top[2])} {tp(top[3])}"
    shape = f"M {upper} C {X(14)},{f(y + b * .8)} {X(-6)},{f(y + b * 1.1)} {X(-19)},{y+4} Z"
    # visible upper lid between crease and lashes
    crease = f"{X(20)},{f(y-6)} C {X(9)},{f(y-20-3*lid)} {X(-11)},{f(y-18-2*lid)} {X(-19)},{f(y-2)}"
    lidd = f"M {upper} L {crease} Z"
    out.append(path(lidd, mix(sk, c["shadow_make"], .34)))
    out.append(ell(x + m * 1, y - h * .72 - 3.5, 8, 2, c["light_skin"], .55, 1))
    out.append(path("M " + crease, stroke=deep, sw=1.5, op=.72))
    gx, gy = p["gaze"]
    ix, iy, ir = x + gx, y - 1.5 + gy, 11
    g = [f'<rect x="{x-26}" y="{y-26}" width="52" height="52" fill="#efe4dc"/>',
         ell(x - m * 19, y + 3, 5, 5, c["flush"], .55, 1), ell(x + m * 20, y, 6, 8, "#8b6f72", .5, 2),
         f'<circle cx="{f(ix)}" cy="{f(iy)}" r="{ir}" fill="url(#iris)"/>']
    for k in range(34):
        a = 2 * math.pi * (k + r.uniform(-.3, .3)) / 34
        r0, r1 = 4.3, r.uniform(7, 10)
        col = c["iris_hi"] if math.sin(a) > -.2 else c["iris_dark"]
        g.append(path(f"M {f(ix+r0*math.cos(a))},{f(iy+r0*math.sin(a))} L {f(ix+r1*math.cos(a))},{f(iy+r1*math.sin(a))}",
                      stroke=col, sw=.6, op=r.uniform(.35, .8)))
    g += [ell(ix, iy + 5.8, 6, 3, c["iris_hi"], .55, 1),
          f'<circle cx="{f(ix)}" cy="{f(iy)}" r="{ir-.5}" fill="none" stroke="{c["iris_dark"]}" stroke-width="1.5" opacity=".9"/>',
          f'<circle cx="{f(ix)}" cy="{f(iy)}" r="4.5" fill="#0b0608"/>',
          path(f"M {upper}", stroke="#2a1420", sw=9, op=.5, blur=2)]
    li = c["light"]
    hy = max(iy - 4.2, y - h * .8 + 4.5)
    g += [ell(ix + li * 3.8, hy, 2.7, 2.9, "#fffaf2", .97),
          ell(ix - li * 4, iy + 4.6, 1.5, 1.3, "#ffffff", .6)]
    out.append(clip(f"eye{m+1}", shape, "".join(g)))
    # lower lid: waterline, lash line, lashes
    out.append(path(f"M {X(-17)},{f(y+4.5)} C {X(-6)},{f(y+b*1.1)} {X(14)},{f(y+b*.8)} {X(20)},{f(y-2)}", stroke=mix(sk, c["flush"], .35), sw=1.5, op=.8))
    out.append(path(f"M {X(-8)},{f(y+b*.93+.6)} C {X(2)},{f(y+b*1.02+.5)} {X(14)},{f(y+b*.78+1)} {X(20)},{f(y-1.5)}", stroke=deep, sw=1, op=.75))
    lowc = [(-19, 4), (-6, b * 1.1), (14, b * .8), (20, -2.5)]
    for k in range(8):
        t = .42 + .5 * k / 8
        a, q = bez(lowc, t)
        out.append(path(f"M {X(a)},{f(y+q+.6)} l {f(m*(.8+1.6*t))},{f(1.7)}", stroke=c["lash"], sw=.5, op=.4))
    # upper lash line with wing + lashes
    pts = [(x + m * a, y + q) for a, q in (bez(top, k / 18) for k in range(19))]
    pts += [(x + m * 23.5, y - 5.5), (x + m * 26, y - 8)]
    out.append(path(ribbon(pts, lambda t: .4 + 2.0 * math.sin(math.pi * min(1, t * .9 + .02)) ** .8 if t < .97 else .15), c["lash"]))
    for k in range(22):
        t = .3 + .7 * k / 21
        a, q = bez(top, t)
        L = (1.6 + 5.4 * t ** 2) * r.uniform(.8, 1.12)
        q0 = (x + m * a, y + q)
        lash = [q0, (q0[0] + m * L * .55, q0[1] - L * .22), (q0[0] + m * L * (.5 + .5 * t), q0[1] - L * .85)]
        out.append(path(ribbon(spline(lash, 4), lambda v: .75 * (1 - v) + .08), c["lash"], .92))
    # under-eye
    bags = .5 if p.get("bags") else c["bags"]
    out.append(path(f"M {X(-17)},{y+11} C {X(-8)},{y+18} {X(6)},{y+18} {X(15)},{y+12}", stroke=mix(sh, "#6d4a6a", .4), sw=3.5, op=bags, blur=1))
    return "".join(out)


def brow(m, p, c, r):
    x, y = CX + m * EYE_DX, EYE_Y - 26
    up = p["brow"][0 if m < 0 else 1]
    inner = p["brow"][2]
    q = [(x - m * 18, y + 3 - up * .8 - inner), (x - m * 6, y - 4 - up), (x + m * 9, y - 9 - up * 1.1), (x + m * 24, y + 1 - up * .7 + inner * .4)]
    pts = [bez(q, k / 14) for k in range(15)]
    wd = lambda t: (2.9 - 2.3 * t ** 1.8) * min(1, .55 + t * 3)
    out = [path(ribbon(pts, wd), c["brow"], .72, 1)]
    for _ in range(58):
        t = r.random() ** .9
        a, b = bez(q, t)
        w = wd(t)
        oy = r.uniform(-w, w) * .9
        out.append(path(f"M {f(a)},{f(b+oy)} l {f(m*r.uniform(2.5,5.5))},{f(-3.4*(1-t)+1.6*t+r.uniform(-.6,.6))}",
                        stroke=c["brow"], sw=.8, op=r.uniform(.5, .95)))
    return "".join(out)


def mouth(p, c):
    q = p["mouth"]
    x, y, w, g = CX, 364, q["w"], q["open"]
    lx, ly, rx, ry = x - w, y - q["l"], x + w, y - q["r"]
    smile = (q["l"] + q["r"]) / 2
    cy = y + max(0, smile) * .35 - (g * .25 if g else 0)
    ut = (6.2 - max(0, smile) * .18) * c["lips"]
    lt = (8.2 - max(0, smile) * .15) * c["lips"]
    lip, dk, sh = c["lip"], c["lip_dark"], c["shade"]
    seam_u = f"C {f(x+w*.45)},{f(cy+1.5)} {f(x+4)},{f(cy-.8)} {f(x)},{f(cy+.8)} C {f(x-4)},{f(cy-.8)} {f(x-w*.45)},{f(cy+1.5)} {f(lx)},{f(ly)}"
    upper = (f"M {f(lx)},{f(ly)} C {f(x-w*.6)},{f(cy-ut*.55)} {f(x-8)},{f(cy-ut-1)} {f(x-4.5)},{f(cy-ut-.6)} "
             f"Q {f(x)},{f(cy-ut+2.4)} {f(x+4.5)},{f(cy-ut-.6)} C {f(x+8)},{f(cy-ut-1)} {f(x+w*.6)},{f(cy-ut*.55)} {f(rx)},{f(ry)} {seam_u} Z")
    lb = cy + g * 1.05
    seam_l = f"C {f(x-w*.55)},{f(lb+1.5)} {f(x-w*.3)},{f(lb+1.5)} {f(x)},{f(lb+1.5)} C {f(x+w*.3)},{f(lb+1.5)} {f(x+w*.55)},{f(lb+1.5)} {f(rx)},{f(ry)}"
    if not g:
        seam_l = f"C {f(x-w*.45)},{f(cy+1.5)} {f(x-4)},{f(cy-.8)} {f(x)},{f(cy+.8)} C {f(x+4)},{f(cy-.8)} {f(x+w*.45)},{f(cy+1.5)} {f(rx)},{f(ry)}"
    lower = (f"M {f(lx)},{f(ly)} {seam_l} C {f(x+w*.65)},{f(lb+lt*.9)} {f(x+w*.4)},{f(lb+lt+1.5)} {f(x)},{f(lb+lt+1.5)} "
             f"C {f(x-w*.4)},{f(lb+lt+1.5)} {f(x-w*.65)},{f(lb+lt*.9)} {f(lx)},{f(ly)} Z")
    out = [ell(x, lb + lt + 6, w * .6, 3.4, sh, .55, 2)]
    if g:
        hole = f"M {f(lx)},{f(ly)} {seam_l} {seam_u} Z"
        body = f'<rect x="{x-40}" y="{y-30}" width="80" height="70" fill="#3a1016"/>' + ell(x, lb + 1, w * .55, g * .38, "#b4524f", .85, 1)
        if g > 8 and smile > 3:
            teeth = f"M {f(lx+3)},{f(ly)} Q {f(x)},{f(cy-4)} {f(rx-3)},{f(ry)} Q {f(x)},{f(cy+g*1.55)} {f(lx+3)},{f(ly)} Z"
            body += path(teeth, "#f3e9e0")
            body += clip("teeth", teeth, "".join(
                path(f"M {x+k},{f(cy-6)} L {f(x+k*.96)},{f(cy+g)}", stroke="#c9b3a8", sw=.6, op=.55) for k in (-17, -12.5, -7, 0, 7, 12.5, 17)))
            body += path(f"M {f(lx)},{f(ly)} Q {f(x)},{f(cy+3)} {f(rx)},{f(ry)}", stroke="#3a1016", sw=4, op=.45, blur=1)
        elif g > 8:
            body += path(f"M {f(x-8)},{f(cy-3)} L {f(x+8)},{f(cy-3)} L {f(x+7)},{f(cy+3)} Q {x},{f(cy+4.5)} {f(x-7)},{f(cy+3)} Z", "#e6d8cf", .9)
        out.append(clip("mth", hole, body))
    out += [path(upper, mix(lip, dk, .28)), path(lower, lip)]
    inner = path(f"M {f(lx)},{f(ly)} {seam_l}", stroke=dk, sw=4, op=.45, blur=1)
    inner += ell(x + c["light"] * 3, lb + lt * .55 + .8, w * .34, 1.9, "#ffd9cc", .75, 1)
    for k in range(-5, 6):
        inner += path(f"M {f(x+k*w*.13)},{f(lb+2)} q {f(k*.3)},3 {f(k*.35)},{f(lt-2)}", stroke=dk, sw=.5, op=.28)
    out.append(clip("lipl", lower, inner))
    out.append(path(f"M {f(x-5)},{f(cy-ut-1.6)} Q {x},{f(cy-ut+1.3)} {f(x+5)},{f(cy-ut-1.6)}", stroke=c["light_skin"], sw=1.1, op=.35))
    if not g:
        out.append(path(f"M {f(lx)},{f(ly)} {seam_l}", stroke=c["deep"], sw=1.5, op=.95))
    for cx_, cy_, s, lift in ((lx, ly, -1, q["l"]), (rx, ry, 1, q["r"])):
        out.append(ell(cx_ + s * 1.5, cy_ + .5, 2.6, 2.2, c["deep"], .24, 1))
        if lift > 3:   # smile fold
            out.append(path(f"M {f(x+s*17)},346 Q {f(cx_+s*9)},{f(cy_-7)} {f(cx_+s*8)},{f(cy_+5)}", stroke=sh, sw=2, op=.045 * lift, blur=1))
    return "".join(out)


def face(p, c, fringe):
    FACE = FACES[c["id"]]
    r = random.Random(c["seed"] + 5)
    L = c["light"]                       # lit side
    S = lambda dx: f(CX - L * dx)        # x on the shadow side
    T = lambda dx: f(CX + L * dx)        # x on the lit side
    sk, sh, hi, deep = c["skin"], c["shade"], c["light_skin"], c["deep"]
    b = []
    # big planes
    b.append(path(f"M {S(80)},180 L {S(80)},410 L {S(-6)},410 C {S(24)},392 {S(44)},366 {S(49)},336 C {S(54)},310 {S(50)},280 {S(56)},250 C {S(56)},220 {S(40)},200 {S(20)},180 Z", sh, .62, 8))
    b.append(path(f"M {T(80)},300 L {T(80)},410 L {T(4)},410 C {T(34)},394 {T(54)},364 {T(60)},334 Z", sh, .32, 8))
    b.append(ell(CX + L * 12, 236, 38, 26, hi, .62, 14))
    b.append(ell(CX + L * 45, 326, 17, 12, hi, .75, 8))
    b.append(ell(CX - L * 38, 322, 13, 9, hi, .28, 8))
    b.append(ell(CX + L * 3, 389, 11, 6, hi, .5, 4))
    b.append(ell(CX, 352, 24, 12, hi, .16, 4))
    # blood under the skin: cheeks, nose
    fl = .20 + p["blush"] * .5
    for s in (-1, 1):
        b.append(ell(CX + s * 44, 332, 21, 12, c["flush"], fl, 8, rot=-s * 14))
    b.append(ell(CX, 336, 12, 8, c["flush"], .16 + p["blush"] * .25, 4))
    if p["blush"] > .8:
        for s in (-1, 1):
            for k in range(4):
                b.append(path(f"M {CX+s*44-9+k*6},335 l 3,-7", stroke=c["flush"], sw=1.1, op=.42))
    # hair shadow falling on the forehead
    q = fringe
    b.append(path("M {},{} C {},{} {},{} {},{}".format(*sum(map(list, q), [])), stroke=deep, sw=20, op=.42, blur=4))
    b.append(path("M 334,186 C 372,206 376,270 368,400" if c["id"] == "maya" else "M 301,194 C 352,202 372,244 372,318", stroke=deep, sw=14, op=.34, blur=4))
    # nose: side plane, bridge light, tip, wings, nostrils, cast shadow
    b.append(path(f"M {S(15)},276 C {S(8)},292 {S(7)},308 {S(10)},326 C {S(13)},334 {S(12)},342 {S(5)},342 C {S(3)},330 {S(3)},300 {S(5)},280 Z", sh, .62, 2))
    b.append(path(f"M {T(2)},284 C {T(3)},300 {T(2)},314 {T(2)},326", stroke=hi, sw=4.5, op=.75, blur=2))
    b.append(ell(CX, 346, 13, 4.5, sh, .62, 2))
    b.append(ell(CX, 333, 8, 7, mix(sk, c["flush"], .18), .5, 2))
    for s in (-1, 1):
        b.append(path(f"M {CX+s*11.5},330 C {CX+s*15},335 {CX+s*14},341 {CX+s*9.5},341.5", stroke=mix(sh, deep, .3), sw=1.3, op=.4 if s == L else .6))
        b.append(path(f"M {CX+s*9.5},342 C {CX+s*8},338.5 {CX+s*4.5},339 {CX+s*3},342.3 C {CX+s*5},343.4 {CX+s*8},343.4 {CX+s*9.5},342 Z", deep, .85))
    b.append(path(f"M {CX-5},342.5 Q {CX},346 {CX+5},342.5", stroke=mix(sh, deep, .3), sw=1.2, op=.6))
    b.append(ell(CX + L * 2.6, 330.5, 2.6, 2.1, "#fff3e6", .85, 1))
    # philtrum
    b.append(path(f"M {S(2.5)},347 L {S(3)},354", stroke=sh, sw=2, op=.45, blur=1))
    b.append(path(f"M {T(2.5)},347 L {T(3)},354", stroke=hi, sw=1.5, op=.25, blur=1))
    # freckles
    for _ in range(c["freckles"]):
        x = CX + r.gauss(0, 27)
        y = 326 + r.gauss(0, 8) - abs(x - CX) * .06
        b.append(ell(x, y, r.uniform(.35, .95), r.uniform(.35, .8), "#8a4428", r.uniform(.2, .5)))
    if c["id"] == "maya":
        b.append(ell(331, 377, 1.3, 1.3, "#4a2424", .85))   # beauty mark
    out = [path(FACE, sk), clip("facec", FACE, "".join(b) + path(FACE, stroke=mix(sh, deep, .4), sw=2.4, op=.7, blur=1))]
    out.append(mouth(p, c))
    for m in (-1, 1):
        k = c["eye_scale"]
        out.append(f'<g transform="translate({CX+m*EYE_DX} {EYE_Y}) rotate({-m*c["eye_tilt"]}) scale({k}) translate({-CX-m*EYE_DX} {-EYE_Y})">{eye(m, p, c, r)}</g>')
        out.append(brow(m, p, c, r))
    return "".join(out)


def ears(c):
    out = ""
    for s in (-1, 1):
        x = CX + s * (70 if c["id"] == "maya" else 73)
        d = (f"M {x-s*5},286 C {x+s*4},276 {x+s*13},284 {x+s*11},302 C {x+s*9},316 {x+s*6},334 {x-s*3},336 Z")
        out += path(d, mix(c["skin"], c["flush"], .14))
        out += path(f"M {x},290 C {x+s*8},288 {x+s*8},304 {x+s*4},316 M {x+s*1},300 C {x+s*5},304 {x+s*2},312 {x-s*1},318", stroke=c["shade"], sw=1.8, op=.8)
        if c["id"] == "dana":
            out += ell(x + s * 1.5, 331, 2.6, 2.6, "#d9a94e") + ell(x + s * 1.5 - .8, 330, 1, 1, "#fff3c8")
    return out


def neck(c, vneck):
    sh, deep = c["shade"], c["deep"]
    b = neck_shading(c, vneck)
    return path(NECK, c["skin"]) + clip("neckc", NECK, "".join(b) + path(NECK, stroke=mix(sh, deep, .4), sw=2.4, op=.6, blur=1))


def neck_shading(c, vneck):
    L, sk, sh, hi, deep = c["light"], c["skin"], c["shade"], c["light_skin"], c["deep"]
    S = lambda dx: f(CX - L * dx)
    T = lambda dx: f(CX + L * dx)
    b = [path("M 262,340 L 350,340 L 344,404 C 330,424 284,428 266,406 Z", mix(sh, deep, .45), .82, 4),
         path(f"M {S(44)},350 L {S(12)},360 C {S(14)},400 {S(16)},430 {S(6)},452 L {S(44)},440 Z", sh, .55, 8),
         # neck tendons meeting at the notch
         path(f"M {S(26)},400 C {S(22)},424 {S(14)},444 {S(6)},456", stroke=sh, sw=4, op=.6, blur=2),
         path(f"M {T(26)},400 C {T(22)},424 {T(14)},444 {T(6)},456", stroke=sh, sw=3.4, op=.55, blur=2),
         path(f"M {T(20)},404 C {T(17)},424 {T(11)},440 {T(5)},450", stroke=hi, sw=3, op=.55, blur=2),
         ell(CX, 460, 7, 6, sh, .7, 2)]
    # collarbones: shadow below, light on top
    for s in (-1, 1):
        lit = s == L
        b.append(path(f"M {CX+s*9},462 C {CX+s*34},462 {CX+s*62},452 {CX+s*100},450", stroke=sh, sw=5, op=.62, blur=2))
        b.append(path(f"M {CX+s*9},457 C {CX+s*34},457 {CX+s*62},447 {CX+s*96},445", stroke=hi, sw=3.4, op=.8 if lit else .4, blur=1))
        b.append(ell(CX + s * 44, 440, 22, 7, sh, .3, 4))
    # chest planes
    b.append(ell(CX + L * 26, 498, 34, 26, hi, .5, 14))
    b.append(ell(CX - L * 38, 512, 26, 50, sh, .42, 14))
    for s in (-1, 1):
        b.append(ell(CX + s * 30, 556, 21, 30, hi, .55 if s == L else .3, 8))
        b.append(path(f"M {CX+s*2},602 C {CX+s*4},574 {CX+s*10},552 {CX+s*27},534", stroke=sh, sw=6, op=.42, blur=4))
    b.append(path("M 306,540 C 304.5,562 304.5,582 306,606", stroke=mix(sh, deep, .35), sw=5, op=.62, blur=2))
    b.append(path("M 306,552 C 305,570 305,586 306,606", stroke=deep, sw=1.4, op=.5))
    if vneck:
        b.append(path(vneck, stroke=deep, sw=11, op=.42, blur=4))
    if c["freckles"]:
        r = random.Random(3)
        for _ in range(60):
            b.append(ell(CX + r.gauss(0, 36), 482 + r.gauss(0, 20), r.uniform(.5, 1.2), r.uniform(.5, 1), "#8a4428", r.uniform(.15, .4)))
    return b


# ---------------------------------------------------------------- hands
def finger(c, pts, w0, w1, nail=None, op_line=.75, soft=False):
    L, sk, sh, hi, deep = c["light"], c["skin"], c["shade"], c["light_skin"], c["deep"]
    s = spline(pts)
    n = len(s)
    x0, y0 = s[-2]
    x1, y1 = s[-1]
    m = math.hypot(x1 - x0, y1 - y0) or 1
    ux, uy = (x1 - x0) / m, (y1 - y0) / m
    wid = lambda t: w0 + (w1 - w0) * t + .5 * math.sin(t * math.pi * 3) * .6
    d = ribbon(s, wid)
    cap = ell(x1, y1, w1, w1, sk)
    k = finger.k = getattr(finger, "k", 0) + 1
    root = ell(*pts[0], w0 * 1.05, w0 * 1.05, sk, 1, 2) if soft else ""
    line = f'<g stroke="{mix(sh, deep, .45)}" stroke-width="1.8" stroke-linejoin="round" opacity="{op_line}">{path(d, "none")}<circle cx="{f(x1)}" cy="{f(y1)}" r="{w1}" fill="none"/></g>'
    body = path(d, sk) + cap
    mid = "M " + " L ".join(f"{f(a + L * w0 * .28)},{f(b - w0 * .1)}" for a, b in s)
    far = "M " + " L ".join(f"{f(a - L * w0 * .85)},{f(b + w0 * .35)}" for a, b in s)
    shade = path(far, stroke=sh, sw=w0 * .9, op=.62, blur=2) + path(mid, stroke=hi, sw=w0 * .5, op=.6, blur=2)
    shade += ell(x1, y1, w1, w1, c["flush"], .22, 2)
    out = line + body + f'<clipPath id="fg{k}"><path d="{d}"/><circle cx="{f(x1)}" cy="{f(y1)}" r="{w1}"/></clipPath><g clip-path="url(#fg{k})">{shade}</g>' + root
    if nail:
        a = math.degrees(math.atan2(uy, ux))
        out += ell(x1, y1, w1 * .8, w1 * .62, nail, 1, 0, rot=round(a)) + ell(x1 - w1 * .15, y1 - w1 * .25, w1 * .4, w1 * .14, "#fff", .6, 0, rot=round(a))
    return out


def cigarette(x0, y0, x1, y1, filt=.3):
    """Filter at (x0, y0), ash at (x1, y1). The glowing ember itself is drawn by the game."""
    P = lambda t: f"{f(x0 + (x1 - x0) * t)},{f(y0 + (y1 - y0) * t)}"
    seg = lambda a, b, col, w: f'<path d="M {P(a)} L {P(b)}" stroke="{col}" stroke-width="{w}"/>'
    return (path(f"M {P(0)} L {P(1)}", stroke="#2a1a18", sw=8, op=.35, blur=1, extra='transform="translate(1 2.5)"')
            + seg(0, 1, "#7d6a5e", 7.2) + seg(0, filt, "#8d5a2c", 7.2) + seg(.005, filt, "#c98d4e", 5.8)
            + seg(filt, .95, "#f3ede4", 5.8) + seg(.93, 1, "#5c5654", 5.8)
            + path(f"M {P(.04)} L {P(.9)}", stroke="#fff", sw=1.2, op=.45, extra='transform="translate(-.8 -1.2)"'))


def fade_mask(mid, x1, y1, x2, y2):
    """Mask that goes from hidden at (x1, y1) to solid at (x2, y2)."""
    return (f'<linearGradient id="{mid}g" gradientUnits="userSpaceOnUse" x1="{f(x1)}" y1="{f(y1)}" x2="{f(x2)}" y2="{f(y2)}">'
            f'<stop offset="0" stop-color="#000"/><stop offset="1" stop-color="#fff"/></linearGradient>'
            f'<mask id="{mid}" maskUnits="userSpaceOnUse" x="0" y="0" width="{W}" height="{H}"><rect width="{W}" height="{H}" fill="url(#{mid}g)"/></mask>')


def creases(pts, at, w, col):
    """Small skin folds across a finger joint."""
    s = spline(pts)
    o = ""
    for t in at:
        i = min(len(s) - 2, max(1, int(t * (len(s) - 1))))
        (x0, y0), (x, y), (x1, y1) = s[i - 1], s[i], s[i + 1]
        m = math.hypot(x1 - x0, y1 - y0) or 1
        nx, ny, ux, uy = -(y1 - y0) / m, (x1 - x0) / m, (x1 - x0) / m, (y1 - y0) / m
        for k in (-1.3, 1.3):
            a, b = x + ux * k, y + uy * k
            o += path(f"M {f(a-nx*w*.55)},{f(b-ny*w*.55)} Q {f(a+ux*k)},{f(b+uy*k)} {f(a+nx*w*.55)},{f(b+ny*w*.55)}", stroke=col, sw=.8, op=.32)
    return o


# The raised hand is drawn from contours on a ~1000-unit sketch grid, then placed on the canvas.
HAND_SCALE, HAND_TURN, HAND_WRIST = .137, math.radians(8), (CX + 176, 622)


def hand_pt(x, y):
    dx, dy = (x - 680) * HAND_SCALE, (y - 1000) * HAND_SCALE
    k, q = math.cos(HAND_TURN), math.sin(HAND_TURN)
    return HAND_WRIST[0] + dx * k - dy * q, HAND_WRIST[1] + dx * q + dy * k


def hand_d(d):
    return re.sub(r"(-?[\d.]+),(-?[\d.]+)", lambda m: "{:.2f},{:.2f}".format(*hand_pt(float(m[1]), float(m[2]))), d)


HAND = {
    "index": ("M 372,62 C 355,110 375,160 412,205 C 450,250 480,290 505,340 C 540,420 580,500 640,600 L 700,590 C 690,545 664,530 652,500 "
              "C 632,430 612,350 585,300 C 560,262 520,215 490,165 C 465,125 430,85 402,56 C 390,44 376,48 372,62 Z"),
    "middle": ("M 200,58 C 184,110 205,150 285,212 C 320,255 350,300 403,358 C 425,395 440,440 458,478 C 500,520 550,555 600,620 L 665,600 "
               "C 600,500 550,430 522,345 C 480,300 430,245 392,190 C 350,150 300,115 255,82 C 235,64 210,42 200,58 Z"),
    "thumb": ("M 165,405 C 175,380 215,382 245,400 C 300,440 360,560 420,660 C 470,730 520,880 640,1100 L 610,1100 C 470,1010 350,920 328,800 "
              "C 322,740 320,700 300,660 C 250,610 205,540 185,500 C 165,460 160,430 165,405 Z"),
    "ring": ("M 640,620 C 545,565 465,508 412,462 C 396,446 380,444 365,455 C 320,490 265,520 217,551 C 205,610 195,680 188,742 "
             "C 198,768 228,762 243,738 C 246,700 251,665 259,637 C 300,602 340,572 375,547 C 420,567 470,602 560,680 Z"),
    "pinky": ("M 580,640 C 490,612 425,570 375,545 C 340,570 300,605 258,636 C 250,690 246,740 245,780 C 260,802 298,788 311,752 "
              "C 318,725 322,700 326,682 C 350,668 372,650 388,630 C 410,660 440,680 466,692 L 590,760 Z"),
    "back": ("M 466,692 C 480,640 510,612 560,598 C 600,590 625,578 645,562 C 668,545 690,552 697,582 C 715,680 760,850 815,1120 L 590,1120 "
             "C 530,960 505,830 466,692 Z"),
}
NAILS = {
    "index": "M 361,8 C 354,40 364,72 390,88 C 408,99 428,103 441,98 C 428,70 398,34 361,8 Z",
    "middle": "M 182,20 C 180,52 196,78 220,90 C 238,98 256,97 270,92 C 250,66 218,40 182,20 Z",
    "thumb": "M 164,428 C 154,392 176,374 206,380 C 224,384 240,392 250,404 C 226,398 184,398 164,428 Z",
    "ring": "M 191,706 C 184,740 180,768 173,796 C 204,790 236,768 245,722 C 230,734 204,732 191,706 Z",
    "pinky": "M 246,744 C 245,778 243,804 239,832 C 274,824 304,796 314,740 C 298,760 264,766 246,744 Z",
}
CIGARETTE_TIP = hand_pt(742, 143)       # keep in step with CigaretteTip in DemoSceneBuilder.cs


def smoking_hand(c, nail, held="cig"):
    """Raised hand seen from the back: cigarette held between long index and middle fingers,
    ring and little fingers curled down, thumb behind. Drawn for the image-right side;
    mirrored for a character lit from the left."""
    sk, sh, hi, deep = c["skin"], c["shade"], c["light_skin"], c["deep"]
    line = mix(sh, deep, .6)
    D = {k: hand_d(v) for k, v in HAND.items()}

    def lit(d, w, op=.7):
        return path(hand_d(d), stroke=hi, sw=w, op=op, blur=2)

    def dark(d, w, op=.6, blur=2):
        return path(hand_d(d), stroke=sh, sw=w, op=op, blur=blur)

    def part(k, inside):
        body = path(D[k], stroke=sh, sw=5, op=.5, blur=2) + inside
        o = path(D[k], sk, stroke=line, sw=1.7) + clip("hd" + k, D[k], body)
        if k in NAILS:
            n = hand_d(NAILS[k])
            o += path(n, nail, stroke=mix(nail, "#200810", .45), sw=.7)
            o += clip("nl" + k, n, path(n, stroke="#fff", sw=1.5, op=.5, blur=1, extra='transform="translate(-1.2 .8)"'))
        return o

    # index, behind the cigarette
    o = part("index", dark("M 380,150 C 450,250 500,330 600,540", 5) + lit("M 425,120 C 500,215 570,300 660,540", 3)
             + path(hand_d("M 380,215 L 600,165"), stroke=deep, sw=8, op=.45, blur=2, extra='transform="translate(0 5)"'))
    if held == "cig":
        o += cigarette(*hand_pt(140, 300), *CIGARETTE_TIP, .34)
    elif held == "lighter":
        o += lighter()
    # middle finger crosses in front
    o += part("middle", dark("M 200,120 C 300,240 400,350 460,490", 5) + lit("M 262,115 C 380,205 470,300 510,350 C 540,430 580,500 640,590", 3.4)
              + path(hand_d("M 440,300 C 452,304 470,306 486,300 M 448,316 C 462,322 480,322 496,314"), stroke=line, sw=.8, op=.5))
    # thumb runs up behind the curled fingers
    o += part("thumb", dark("M 330,660 C 335,850 400,980 530,1120", 7) + lit("M 390,740 C 420,860 480,980 560,1110", 4)
              + path(hand_d("M 190,560 C 260,520 330,480 400,450"), stroke=deep, sw=9, op=.4, blur=2)
              + path(hand_d("M 250,800 C 330,740 400,700 460,690"), stroke=deep, sw=11, op=.5, blur=2))
    o += part("pinky", dark("M 330,690 C 380,650 400,650 480,700", 6) + lit("M 500,630 C 440,610 400,580 372,580 C 335,600 300,635 282,660 C 275,700 270,730 270,745", 2.6)
              + path(hand_d("M 258,640 C 300,605 340,575 375,548 C 420,570 470,600 540,640"), stroke=deep, sw=5, op=.4, blur=2))
    o += part("ring", dark("M 262,640 C 300,605 340,575 375,550 C 420,570 470,600 540,640", 5) + lit("M 580,585 C 480,530 420,480 384,470 C 340,500 280,535 238,566 C 225,620 215,670 212,700", 3)
              + path(hand_d("M 372,462 C 380,474 392,480 404,480"), stroke=line, sw=.8, op=.45))
    # back of the hand: blurred over the finger roots so everything reads as one form
    union = '<clipPath id="hdall">' + "".join(f'<path d="{D[k]}"/>' for k in ("index", "middle", "ring", "pinky", "back")) + "</clipPath>"
    inside = (dark("M 460,680 C 500,830 530,960 590,1120", 9, .7) + lit("M 672,600 C 690,720 730,880 780,1090", 7, .75)
              + dark("M 600,1040 C 660,1070 740,1070 800,1040", 8, .4, 4)
              + "".join(dark(f"M {x0},{y0} C {x0+12},{y0+90} {x0+38},{y0+190} {x0+66},{y0+270}", 2.2, .32) for x0, y0 in ((556, 680), (614, 650), (662, 625)))
              + "".join(ell(*hand_pt(x0, y0), 3.6, 3.2, hi, .6, 1) + ell(*hand_pt(x0 + 6, y0 + 34), 3.8, 3, c["flush"], .16, 2) for x0, y0 in ((536, 640), (596, 612), (656, 580)))
              + path(hand_d("M 548,650 C 556,668 560,684 562,702 M 612,618 C 620,634 625,648 628,662 M 664,588 C 668,602 670,614 672,628"), stroke=line, sw=1, op=.55))
    o += (path(hand_d("M 697,582 C 715,680 760,850 815,1120 M 466,692 C 505,830 530,960 590,1120"), stroke=line, sw=1.7)
          + union + f'<g clip-path="url(#hdall)">{path(D["back"], sk, blur=2)}</g>' + clip("hdback", D["back"], path(D["back"], sk, 0) + inside))
    o += path(hand_d("M 690,558 C 698,570 706,630 720,690 C 740,790 780,950 815,1120 M 455,682 C 466,686 474,720 482,752 C 510,860 540,980 590,1120"), stroke=line, sw=1.2, op=.85)
    if held == "pack":
        o += pack()
    if ACT:
        o = f'<g transform="{ACT["hand"]}">{o}</g>'
    if c["light"] < 0:
        o = f'<g transform="translate({W} 0) scale(-1 1)">{o}</g>'
    return o


# Where the held things sit in the (unmoved) smoking hand, image-right coordinates.
LIGHTER_TOP = hand_pt(330, 70)
PACK_AT = hand_pt(330, 330)
FILTER_AT = hand_pt(140, 300)


def lighter():
    """A plastic lighter pinched between thumb and fingers, flame end up (the game draws the flame)."""
    x, y = LIGHTER_TOP
    d = f"M {f(x-7)},{f(y+2)} L {f(x+7)},{f(y+2)} L {f(x+8)},{f(y+44)} Q {f(x)},{f(y+48)} {f(x-8)},{f(y+44)} Z"
    return (path(d, "#000", .35, 2, extra='transform="translate(2 3)"') + path(d, "#c8372d") + path(f"M {f(x-4)},{f(y+6)} L {f(x-4)},{f(y+42)}", stroke="#ff8a7a", sw=2.4, op=.7)
            + f'<rect x="{f(x-7)}" y="{f(y-7)}" width="14" height="10" rx="2" fill="#b9bec6"/><circle cx="{f(x+3)}" cy="{f(y-4)}" r="3.4" fill="#6b7078"/>')


def pack():
    """A cigarette pack held at the bottom, one cigarette slid up out of it."""
    x, y = PACK_AT
    o = cigarette(x - 4, y - 10, x - 4, y - 58, .3)  # filter end up, sticking out
    body = f"M {f(x-24)},{f(y-30)} L {f(x+24)},{f(y-30)} L {f(x+24)},{f(y+40)} L {f(x-24)},{f(y+40)} Z"
    o += path(body, "#000", .35, 2, extra='transform="translate(3 4)"') + path(body, "#f1ede4")
    o += path(f"M {f(x-24)},{f(y-30)} L {f(x+24)},{f(y-30)} L {f(x+24)},{f(y-8)} L {f(x-24)},{f(y-8)} Z", "#b8312a")
    o += path(f"M {f(x-24)},{f(y+12)} L {f(x+24)},{f(y+12)}", stroke="#b8312a", sw=3)
    o += path(f"M {f(x+16)},{f(y-30)} L {f(x+16)},{f(y+40)}", stroke="#000", sw=6, op=.15, blur=2)
    return o


# The current action pose (None = normal sprites). Set by character_svg.
ACT = None

# The raised arm, image-right side, as (v, y) with v measured out from the centre line.
SHOULDER = (156, 530)            # where the moving upper arm leaves the shoulder
REST_E, REST_W = (184, 784), (178, 646)   # elbow and wrist of the normal smoking pose
_P0 = (CX + REST_W[0], REST_W[1])
_DIR0 = math.atan2(646 - 696, 178 - 186)


def hand_xform(E, W, bend):
    """(svg transform, point mapper) that carries the smoking hand from the rest pose onto a forearm E -> W."""
    rot = math.degrees(math.atan2(W[1] - E[1], W[0] - E[0]) - _DIR0) + bend
    wx, wy = CX + W[0], W[1]
    t = f"translate({f(wx)} {f(wy)}) rotate({f(rot)}) translate({f(-_P0[0])} {f(-_P0[1])})"
    a = math.radians(rot)

    def mp(pt):
        x, y = pt[0] - _P0[0], pt[1] - _P0[1]
        return (wx + x * math.cos(a) - y * math.sin(a), wy + x * math.sin(a) + y * math.cos(a))
    return t, mp


def act_arm(s):
    """Upper arm, forearm and cuff ends for the current action frame (side s)."""
    E, W = ACT["E"], ACT["W"]
    m1 = ((SHOULDER[0] + E[0]) / 2 + 6, (SHOULDER[1] + E[1]) / 2)
    ua = forearm(s, [SHOULDER, m1, E], 30, 27)
    mid = ((E[0] + W[0]) / 2, (E[1] + W[1]) / 2)
    fa = forearm(s, [E, mid, W], 29, 20)
    dx, dy = W[0] - E[0], W[1] - E[1]
    L = math.hypot(dx, dy)
    ux, uy = dx / L, dy / L
    cuff_a = (W[0] - ux * 22, W[1] - uy * 22)
    cuff_b = (W[0] + ux * 10, W[1] + uy * 10)
    return ua, fa, cuff_a, cuff_b


def act_open(raised):
    return "<!--ACT-->" if ACT and raised else ""


def act_close(raised):
    return "<!--/ACT-->" if ACT and raised else ""


def arm_clip(raised, body):
    """With the arm moving, the raised side keeps only the top of its shoulder; act_arm draws the rest."""
    if not (ACT and raised):
        return body
    return f'<clipPath id="uacut"><rect x="0" y="0" width="{W}" height="560"/></clipPath><g clip-path="url(#uacut)">{body}</g>'


def folds(rng, lines, dark, light):
    """lines: (path, width, strength). Each fold = soft dark stroke + a crisp light edge."""
    o = ""
    for d, w, s in lines:
        o += path(d, stroke=dark, sw=w, op=.75 * s, blur=4 if w > 9 else 2)
        o += path(d, stroke=light, sw=w * .4, op=.5 * s, blur=2, extra=f'transform="translate({f(w*.55)} {f(-w*.45)})"')
        o += path(d, stroke=dark, sw=1.1, op=.55 * s)
    return o


def stitches(d, col, op=.75):
    return path(d, stroke=col, sw=1.1, op=op, extra='stroke-dasharray="4 3"')


# ---------------------------------------------------------------- sleeves
def upper_arm(s):
    """Shoulder to elbow, hanging naturally. s = -1 image-left, +1 image-right."""
    X = lambda v: f(CX + s * v)
    return (f"M {X(112)},450 C {X(140)},455 {X(164)},464 {X(174)},488 C {X(184)},520 {X(184)},570 {X(188)},620 "
            f"C {X(192)},660 {X(200)},700 {X(198)},730 C {X(194)},768 {X(156)},770 {X(148)},738 "
            f"C {X(140)},690 {X(136)},630 {X(131)},580 C {X(128)},540 {X(122)},490 {X(112)},450 Z")


def forearm(s, pts, w0, w1):
    """Tapered sleeve with a rounded elbow."""
    sp = spline([(CX + s * v, y) for v, y in pts], 24)
    return ribbon(sp, lambda t: (w0 + (w1 - w0) * t) * (math.sqrt(max(0, 1 - (1 - t / .2) ** 2)) if t < .2 else 1))


def cuff_shape(s, a, b, w):
    """Band across the end of a sleeve running from a to b (v, y)."""
    return ribbon([(CX + s * a[0], a[1]), (CX + s * (a[0] + b[0]) / 2, (a[1] + b[1]) / 2), (CX + s * b[0], b[1])], lambda t: w)


# ---------------------------------------------------------------- outfits
VNECK = "M 240,440 C 244,506 274,574 306,602 C 338,574 368,506 372,440"


def top(c, base, dark, light, trim):
    """Fitted V-neck top."""
    L = c["light"]
    d = VNECK + " L 424,452 C 430,600 404,720 400,790 C 398,860 428,930 446,980 L 166,980 C 184,930 214,860 212,790 C 208,720 182,600 188,452 Z"
    b = []
    for s in (-1, 1):
        lit = s == L
        b.append(ell(CX + s * 56, 574, 46, 50, light, .5 if lit else .26, 14))
        b.append(path(f"M {CX+s*4},634 C {CX+s*22},662 {CX+s*78},664 {CX+s*104},612", stroke=dark, sw=16, op=.62, blur=8))
        b.append(path(f"M {CX+s*8},640 C {CX+s*28},658 {CX+s*70},658 {CX+s*94},628", stroke=dark, sw=2.4, op=.45, blur=1))
        b.append(path(f"M {CX+s*112},560 L {CX+s*92},740 L {CX+s*112},980 L {CX+s*150},980 L {CX+s*150},560 Z", dark, .7, 14))
    b += [path("M 306,606 C 304,618 304,630 306,644", stroke=dark, sw=9, op=.6, blur=4),
          folds(None, [("M 286,690 C 298,750 290,810 298,870", 9, .45), ("M 336,700 C 328,770 338,840 328,910", 8, .35),
                       ("M 246,700 C 254,760 246,810 252,890", 8, .35)], dark, light)]
    o = path(d, base) + clip("topc", d, "".join(b) + f'<rect x="150" y="430" width="310" height="550" fill="url(#jersey)" opacity=".5"/>')
    o += path(VNECK, stroke=trim, sw=6.5) + path(VNECK, stroke=light, sw=1.1, op=.7, extra='transform="translate(0 -1.6)"')
    o += stitches("M 233,442 C 237,510 270,582 306,611 C 342,582 375,510 379,442", light, .5)
    return o


def shade_garment(cid, d, c, body):
    """Shared light: warm from the lamp side, cool on the other, fading toward the waist."""
    return clip(cid, d, body + '<rect width="612" height="980" fill="url(#side)"/><rect width="612" height="980" fill="url(#fall)"/>')


def maya_outfit(c, smoking):
    base, dark, light, hi = "#515a3c", "#23281a", "#7f8958", "#a7ab74"
    r = random.Random(4)
    o = top(c, "#1d1e26", "#08080c", "#4b4d5e", "#111218")
    # fine silver chain with a small pendant
    o += path("M 262,452 C 272,488 292,512 306,520 C 320,512 340,488 350,452", stroke="#7a5348", sw=1.6, op=.5, blur=1, extra='transform="translate(0 2.5)"')
    o += path("M 262,452 C 272,488 292,512 306,520 C 320,512 340,488 350,452", stroke="#dfe2ea", sw=1.3, extra='stroke-dasharray="2.2 1"')
    o += ell(306, 525, 3.4, 4.6, "#c9ced8") + ell(305, 523.5, 1.2, 1.6, "#fff")
    left = ("M 232,434 C 212,446 190,450 172,456 C 164,500 166,560 168,610 C 172,680 172,740 166,800 C 160,860 154,920 152,980 L 208,980 C 214,860 206,720 206,640 C 206,570 220,500 246,446 Z")
    right = ("M 380,434 C 400,446 422,450 440,456 C 448,500 446,560 444,610 C 440,680 440,740 446,800 C 452,860 458,920 460,980 L 404,980 C 398,860 406,720 406,640 C 406,570 392,500 366,446 Z")
    # jacket casts onto the top
    o += clip("jshadow", "M 188,440 L 424,440 L 440,980 L 172,980 Z", path(left, "#000", .5, 8, extra='transform="translate(7 4)"') + path(right, "#000", .5, 8, extra='transform="translate(-7 4)"'))
    tw = '<rect width="612" height="980" fill="url(#twill)" opacity=".55"/>'
    for s, d, cid in ((-1, left, "jl"), (1, right, "jr")):
        X = lambda v: f(CX + s * v)
        fo = folds(r, [(f"M {X(134)},600 C {X(124)},630 {X(122)},660 {X(128)},700", 9, .6), (f"M {X(136)},730 C {X(126)},742 {X(116)},742 {X(108)},736", 7, .6),
                       (f"M {X(122)},770 C {X(128)},820 {X(120)},860 {X(126)},930", 9, .5)], dark, light)
        # the arm's soft shadow on the body
        fo += path(upper_arm(s), "#000", .55, 8)
        o += path(d, base) + shade_garment(cid, d, c, fo + tw)
    # breast pocket (image-left) with the outline of a cigarette pack
    o += ('<g transform="translate(190 596) scale(.6 .74) translate(-176 -590)">' + path("M 150,566 L 200,566 L 199,626 L 175,634 L 151,626 Z", mix(base, dark, .18), stroke=dark, sw=1.5)
          + path("M 159,574 L 189,574 L 189,622 L 159,622 Z", light, .28, 1) + path("M 189,576 L 189,622 L 160,622", stroke=dark, sw=2.4, op=.7, blur=1)
          + stitches("M 154,570 L 154,623 L 175,630 L 196,623 L 196,570", hi, .6)
          + path("M 148,556 L 202,556 L 202,570 L 175,580 L 148,570 Z", mix(base, light, .16), stroke=dark, sw=1.5)
          + ell(175, 571, 3.4, 3.4, "#8d8a78") + ell(174, 570, 1.3, 1.3, "#e8e4d0") + "</g>")
    # collar + front bands
    for s in (-1, 1):
        X = lambda v: f(CX + s * v)
        band = f"M {X(60)},446 C {X(86)},500 {X(100)},570 {X(100)},640 L {X(98)},980 L {X(112)},980 L {X(114)},640 C {X(114)},570 {X(100)},500 {X(74)},440 Z"
        o += path(band, mix(base, dark, .3), stroke=dark, sw=1.2)
        for k in range(26):   # zip teeth
            yy = 560 + k * 16
            o += path(f"M {X(98)},{yy} L {X(102)},{yy}", stroke="#c5bd9a", sw=2.4, op=.7)
        col = f"M {X(52)},410 C {X(66)},424 {X(96)},432 {X(122)},444 C {X(120)},478 {X(108)},510 {X(92)},532 C {X(84)},494 {X(66)},462 {X(50)},436 Z"
        lit = s == c["light"]
        o += path(col, "#000", .5, 4, extra='transform="translate(0 7)"')
        o += path(col, mix(base, light, .35 if lit else .05), stroke=dark, sw=1.5)
        o += clip(f"col{s+1}", col, path(f"M {X(52)},414 C {X(62)},450 {X(80)},484 {X(90)},530", stroke=dark, sw=14, op=.6, blur=4)
                  + path(f"M {X(74)},428 C {X(96)},436 {X(112)},444 {X(118)},450", stroke=hi, sw=5, op=.6 if lit else .25, blur=2)
                  + '<rect width="612" height="980" fill="url(#twill)" opacity=".5"/>')
        o += stitches(f"M {X(62)},427 C {X(80)},434 {X(100)},440 {X(117)},449 C {X(114)},478 {X(104)},504 {X(92)},522", hi, .75)
        ep = f"M {X(112)},456 L {X(158)},477 L {X(154)},491 L {X(108)},472 Z"   # epaulette
        o += path(ep, mix(base, light, .2), stroke=dark, sw=1.4) + ell(CX + s * 126, 471, 2.6, 2.6, "#a7a38c")
    # arms
    for s in (-1, 1):
        X = lambda v: f(CX + s * v)
        raised = smoking and s == c["light"]
        ua = upper_arm(s)
        fo = folds(r, [(f"M {X(136)},560 C {X(150)},574 {X(164)},574 {X(178)},560", 7, .55), (f"M {X(136)},612 C {X(152)},630 {X(168)},632 {X(186)},616", 8, .5),
                       (f"M {X(142)},690 C {X(158)},704 {X(176)},704 {X(196)},688", 8, .7), (f"M {X(146)},722 C {X(162)},730 {X(180)},728 {X(198)},714", 7, .7)], dark, light)
        fo += path(f"M {X(130)},520 C {X(134)},600 {X(140)},680 {X(148)},740", stroke=dark, sw=16, op=.6, blur=4)
        fo += path(f"M {X(162)},474 C {X(170)},540 {X(170)},620 {X(178)},700", stroke=hi, sw=12, op=.3 if s == c["light"] else .12, blur=8)
        o += arm_clip(raised, path(ua, base) + shade_garment(f"ua{s+1}", ua, c, fo + tw) + path(ua, stroke=dark, sw=1.4, op=.75))
        o += stitches(f"M {X(118)},458 C {X(127)},496 {X(132)},540 {X(135)},580", hi, .6)
        if raised:
            o += act_open(raised)
            if ACT:
                ua2, fa, ca, cb = act_arm(s)
                o += path(ua2, base) + shade_garment(f"ub{s+1}", ua2, c, path(ua2, stroke=dark, sw=18, op=.35, blur=8, extra=f'transform="translate({-s*8} 0)"') + tw) + path(ua2, stroke=dark, sw=1.4, op=.75)
                o += clip("fash", ua2, path(fa, "#000", .5, 8, extra=f'transform="translate({-s*3} 5)"'))
                fo = path(fa, stroke=dark, sw=16, op=.35, blur=8, extra=f'transform="translate({-s*6} 0)"')
                cf = cuff_shape(s, ca, cb, 21.5)
            else:
                fa = forearm(s, [(184, 784), (190, 742), (186, 696), (178, 646)], 30, 20)
                o += clip("fash", ua, path(fa, "#000", .6, 8, extra=f'transform="translate({-s*3} 5)"'))
                fo = folds(r, [(f"M {X(140)},676 C {X(156)},690 {X(174)},690 {X(192)},672", 7, .7), (f"M {X(146)},712 C {X(162)},728 {X(184)},726 {X(206)},706", 8, .8),
                               (f"M {X(150)},744 C {X(168)},754 {X(188)},752 {X(208)},738", 7, .6)], dark, light)
                fo += path(f"M {X(130)},640 C {X(144)},700 {X(148)},740 {X(154)},770", stroke=dark, sw=16, op=.6, blur=4)
                cf = cuff_shape(s, (181, 668), (175, 636), 21.5)
        else:   # hand in the jacket pocket
            fa = forearm(s, [(172, 694), (172, 738), (160, 810), (138, 890), (132, 915)], 27, 21)
            fo = folds(r, [(f"M {X(146)},752 C {X(162)},764 {X(180)},762 {X(200)},748", 8, .75), (f"M {X(140)},790 C {X(156)},806 {X(172)},804 {X(190)},790", 7, .6),
                           (f"M {X(126)},838 C {X(142)},850 {X(158)},850 {X(176)},840", 7, .5)], dark, light)
            fo += path(f"M {X(148)},730 C {X(138)},790 {X(122)},850 {X(112)},900", stroke=dark, sw=14, op=.55, blur=4)
            cf = cuff_shape(s, (145, 866), (136, 896), 24)
        o += path(fa, mix(base, light, .06)) + shade_garment(f"fa{s+1}", fa, c, fo + tw) + path(fa, stroke=dark, sw=1.3, op=.7)
        o += path(cf, mix(base, light, .2), stroke=dark, sw=1.5)
        if raised:
            o += smoking_hand(c, "#8c3f49", ACT["held"] if ACT else "cig")
        o += act_close(raised)
        if not raised:
            pk = f"M {X(104)},892 L {X(168)},904 L {X(172)},980 L {X(102)},980 Z"
            o += clip("wr", f"M {X(100)},890 L {X(170)},890 L {X(170)},912 L {X(100)},912 Z", ell(CX + s * 133, 902, 18, 14, c["skin"]))
            o += path(pk, mix(base, dark, .12), stroke=dark, sw=1.6) + path(f"M {X(105)},896 L {X(168)},908", stroke=dark, sw=6, op=.5, blur=2)
            o += stitches(f"M {X(108)},902 L {X(164)},912 L {X(167)},980", hi, .6) + clip(f"pk{s+1}", pk, '<rect width="612" height="980" fill="url(#side)"/><rect width="612" height="980" fill="url(#fall)"/>')
    return o


def cable(x, y0, y1, dark, light, lean=0):
    """A braided cable-knit column."""
    o = ""
    y, k = y0, 0
    while y < y1:
        xx = x + lean * (y - y0)
        s = 1 if k % 2 else -1
        d = f"M {f(xx+s*8)},{y} C {f(xx+s*9)},{y+11} {f(xx-s*9)},{y+13} {f(xx-s*8)},{y+27}"
        o += path(d, stroke=dark, sw=11, op=.42, blur=1, extra='transform="translate(1.5 2)"') + path(d, stroke=light, sw=8, op=.8)
        o += path(d, stroke=dark, sw=.9, op=.4) + path(d, stroke=dark, sw=.7, op=.3, extra='transform="translate(2.6 0)"')
        y += 14
        k += 1
    for s in (-1, 1):
        o += path(f"M {f(x+s*17)},{y0} L {f(x+s*17+lean*(y1-y0))},{y1}", stroke=dark, sw=2.4, op=.5, blur=1)
    return o


def dana_outfit(c, tail, smoking):
    base, dark, light = "#e4d6bf", "#8d765c", "#fbf2e0"
    r = random.Random(8)
    o = top(c, "#2b3a5a", "#0f1628", "#5f77a6", "#1e2a45")
    left = ("M 236,434 C 212,446 190,450 172,456 C 164,500 166,560 168,610 C 172,680 172,740 164,800 C 158,860 152,920 150,980 L 214,980 C 200,860 190,740 196,640 C 200,570 220,500 250,442 Z")
    right = ("M 376,434 C 400,446 422,450 440,456 C 448,500 446,560 444,610 C 440,680 440,740 448,800 C 454,860 460,920 462,980 L 398,980 C 412,860 422,740 416,640 C 412,570 392,500 362,442 Z")
    o += clip("jshadow", "M 188,440 L 424,440 L 440,980 L 172,980 Z", path(left, "#000", .45, 8, extra='transform="translate(8 4)"') + path(right, "#000", .45, 8, extra='transform="translate(-8 4)"'))
    # lanyard + badge sit on the top, under the cardigan edge
    o += path("M 256,446 C 238,530 238,620 252,690 M 354,446 C 340,560 300,640 262,690", stroke="#0c1222", sw=7, op=.5, blur=2, extra='transform="translate(2 4)"')
    o += path("M 256,446 C 238,530 238,620 252,690 M 354,446 C 340,560 300,640 262,690", stroke="#2f62a8", sw=6)
    o += path("M 254,446 C 236,530 236,620 250,690 M 352,446 C 338,560 298,640 260,690", stroke="#7fb0ec", sw=1.2, op=.8)
    o += ('<g transform="rotate(-4 258 730)">' + path("M 254,686 L 262,686 L 262,702 L 254,702 Z", "#aeb4be") + ell(258, 690, 3, 3, "#e9edf2")
          + '<rect x="233" y="705" width="54" height="72" rx="5" fill="#000" opacity=".45" filter="url(#b4)"/>'
          '<rect x="231" y="700" width="54" height="72" rx="5" fill="#eef0f0"/><rect x="231" y="700" width="54" height="13" rx="5" fill="#2f62a8"/>'
          '<rect x="237" y="718" width="22" height="27" rx="2" fill="#a9bccf"/>'
          + ell(248, 728, 5, 6, "#dba385") + path("M 242,728 C 241,718 255,718 254,728 C 252,723 244,723 242,728 Z", "#853c21") + path("M 239,745 C 240,736 256,736 257,745 Z", "#2b3a5a")
          + "".join(f'<rect x="264" y="{y}" width="{w}" height="3" rx="1" fill="#7c8593"/>' for y, w in ((720, 16), (727, 12), (734, 15)))
          + "".join(f'<rect x="{238+k*3}" y="753" width="{1+k%3*.6}" height="12" fill="#39404c"/>' for k in range(14))
          + path("M 231,700 L 268,700 L 244,772 L 231,772 Z", "#fff", .25) + "</g>")
    for d, cid, s in ((left, "jl", -1), (right, "jr", 1)):
        X = lambda v: f(CX + s * v)
        b = '<rect width="612" height="980" fill="url(#knit)"/>'
        b += folds(r, [(f"M {X(136)},640 C {X(128)},670 {X(126)},700 {X(130)},740", 9, .5), (f"M {X(138)},770 C {X(130)},830 {X(136)},870 {X(130)},930", 10, .4)], dark, light)
        b += path(upper_arm(s), "#3a2a1a", .6, 8)
        o += path(d, base) + shade_garment(cid, d, c, b)
        # ribbed button band
        band = [(CX + s * a, y) for a, y in ((56, 430), (84, 496), (104, 570), (110, 650), (108, 780), (94, 980))]
        sp = spline(band, 10)
        o += path(ribbon(sp, lambda t: 10), "#000", .4, 4, extra=f'transform="translate({-s*4} 4)"')
        o += path(ribbon(sp, lambda t: 9.5), mix(base, dark, .12), stroke=mix(dark, "#3a2c20", .3), sw=1.2)
        for i in range(0, len(sp) - 1):
            (x0, y0), (x1, y1) = sp[i], sp[i + 1]
            for h in (0, .33, .66):
                x, y = x0 + (x1 - x0) * h, y0 + (y1 - y0) * h
                o += path(f"M {f(x-8)},{f(y+s*2)} L {f(x+8)},{f(y-s*2)}", stroke=dark, sw=1.5, op=.5)
        for i in (18, 29, 38, 46):
            x, y = sp[i]
            if s > 0:
                o += ell(x + .8, y + 1.6, 6, 6, "#3a2818", .6, 1) + ell(x, y, 5.6, 5.6, "#7b5536") + ell(x - 1.4, y - 1.6, 3, 2.4, "#b98a5e", .8, 1)
                o += "".join(ell(x + a, y + q, .8, .8, "#2c1c10") for a in (-1.5, 1.5) for q in (-1.5, 1.5))
            else:
                o += path(f"M {f(x-5)},{f(y)} L {f(x+5)},{f(y)}", stroke="#4d3a28", sw=2.2, op=.8)
        o += clip(cid + "b", ribbon(sp, lambda t: 11), '<rect width="612" height="980" fill="url(#side)"/><rect width="612" height="980" fill="url(#fall)"/>')
        o += path(d, stroke=mix(dark, "#3a2c20", .4), sw=1.4, op=.6)
    o += tail
    # cup held in both hands
    cup = "M 272,770 L 340,770 L 331,886 L 281,886 Z"
    o += path(cup, "#000", .5, 8, extra='transform="translate(0 10)"') + path(cup, "#efe7d8")
    o += clip("cup", cup, path("M 268,800 L 344,800 L 339,850 L 273,850 Z", "#8d5f3c") + "".join(path(f"M {270+k*5},800 L {271.5+k*4.8:.1f},850", stroke="#6a4327", sw=1.4, op=.7) for k in range(15))
              + path("M 334,765 L 326,890", stroke="#3c2a20", sw=22, op=.5, blur=8) + path("M 284,772 L 290,884", stroke="#fff", sw=6, op=.5, blur=2))
    o += '<rect x="266" y="758" width="80" height="14" rx="5" fill="#4a3a32"/><rect x="272" y="750" width="68" height="11" rx="5" fill="#5d4a40"/>' + path("M 276,753 L 312,753", stroke="#c9b3a2", sw=2, op=.6, blur=1)
    line = mix(dark, "#3a2c20", .4)
    kn = '<rect width="612" height="980" fill="url(#knit)"/>'
    for s in (-1, 1):
        X = lambda v: f(CX + s * v)
        raised = smoking and s == c["light"]
        ua = upper_arm(s)
        fo = kn + cable(CX + s * 153, 456, 760, dark, light, s * .07)
        fo += path(f"M {X(128)},500 C {X(134)},600 {X(140)},680 {X(148)},740", stroke=dark, sw=16, op=.6, blur=4)
        fo += folds(r, [(f"M {X(136)},600 C {X(152)},616 {X(168)},618 {X(186)},604", 8, .35), (f"M {X(142)},694 C {X(158)},708 {X(176)},706 {X(196)},692", 8, .5)], dark, light)
        o += arm_clip(raised, path(ua, base) + shade_garment(f"ua{s+1}", ua, c, fo) + path(ua, stroke=line, sw=1.4, op=.7))
        if raised:
            o += act_open(raised)
            if ACT:
                ua2, fa, a, b = act_arm(s)
                o += path(ua2, base) + shade_garment(f"ub{s+1}", ua2, c, kn + path(ua2, stroke=dark, sw=18, op=.4, blur=8, extra=f'transform="translate({-s*8} 0)"')) + path(ua2, stroke=line, sw=1.4, op=.7)
                o += clip("fash", ua2, path(fa, "#2a1c10", .5, 8, extra=f'transform="translate({-s*3} 5)"'))
                fo = kn + path(fa, stroke=dark, sw=16, op=.4, blur=8, extra=f'transform="translate({-s*6} 0)"')
            else:
                fa = forearm(s, [(184, 784), (190, 742), (186, 696), (178, 646)], 30, 20)
                o += clip("fash", ua, path(fa, "#2a1c10", .6, 8, extra=f'transform="translate({-s*3} 5)"'))
                fo = kn + path(f"M {X(130)},640 C {X(144)},700 {X(148)},740 {X(154)},770", stroke=dark, sw=16, op=.6, blur=4)
                fo += folds(r, [(f"M {X(140)},682 C {X(156)},696 {X(174)},696 {X(194)},680", 7, .5), (f"M {X(148)},724 C {X(166)},738 {X(186)},736 {X(206)},718", 8, .6)], dark, light)
                a, b = (182, 674), (175, 636)
        else:
            sk, line2 = c["skin"], mix(c["shade"], c["deep"], .45)
            Q = lambda v: CX + s * v
            for k in range(4):   # fingers wrapped around the cup
                y = 802 + k * 14.5
                pts = [(Q(66), y + 7), (Q(46), y + 1), (Q(30), y), (Q((13, 11, 12, 18)[k]), y + 3)]
                w = (7.9, 8.1, 7.8, 6.9)[k]
                o += finger(c, pts, w, w - 1.5, "#c98078") + creases(pts, (.55,), 6, line2)
            o += finger(c, [(Q(68), 816), (Q(52), 797), (Q(40), 787), (Q(26), 781)], 9.6, 6.6, "#c98078")
            # back of the hand joins fingers and wrist
            bk = f"M {X(40)},803 C {X(54)},796 {X(66)},800 {X(80)},812 L {X(84)},852 C {X(70)},862 {X(54)},860 {X(40)},855 Z"
            sd = (ell(Q(60), 812, 14, 9, c["light_skin"], .5, 4) + path(f"M {X(36)},862 C {X(56)},862 {X(72)},862 {X(86)},848", stroke=c["shade"], sw=14, op=.65, blur=4)
                  + "".join(ell(Q(49), 810 + k * 14, 4.6, 4.2, c["light_skin"], .4, 2) for k in range(4)))
            o += (fade_mask(f"cm{s+1}", Q(42), 0, Q(56), 0) + f'<g mask="url(#cm{s+1})">' + path(bk, sk) + clip(f"cb{s+1}", bk, sd)
                  + path(f"M {X(84)},852 C {X(70)},862 {X(54)},860 {X(40)},855", stroke=line2, sw=1.3, op=.75) + "</g>")
            fa = forearm(s, [(171, 706), (164, 748), (118, 796), (58, 830)], 29, 25)
            o += clip(f"fas{s+1}", (left if s < 0 else right), path(fa, "#000", .5, 8, extra='transform="translate(0 9)"'))
            fo = kn + path(f"M {X(190)},790 C {X(150)},818 {X(100)},846 {X(50)},862", stroke=dark, sw=18, op=.6, blur=4)
            fo += folds(r, [(f"M {X(168)},716 C {X(158)},738 {X(160)},760 {X(172)},784", 8, .6), (f"M {X(122)},770 C {X(120)},790 {X(126)},806 {X(138)},822", 7, .45)], dark, light)
            a, b = (88, 816), (56, 831)
        o += path(fa, base) + shade_garment(f"fa{s+1}", fa, c, fo) + path(fa, stroke=line, sw=1.3, op=.7)
        cf = cuff_shape(s, a, b, 21.5 if raised else 28)
        o += path(cf, mix(base, dark, .14), stroke=line, sw=1.4)
        # ribbing runs along the sleeve
        dx, dy = b[0] - a[0], b[1] - a[1]
        m = math.hypot(dx, dy)
        w = 18.5 if raised else 25
        for k in range(-5, 6):
            ox, oy = -dy / m * w * k / 5, dx / m * w * k / 5
            o += path(f"M {X(a[0]+ox)},{f(a[1]+oy)} L {X(b[0]+ox)},{f(b[1]+oy)}", stroke=dark, sw=1.8, op=.55)
        o += clip(f"cf{s+1}", cf, '<rect width="612" height="980" fill="url(#side)"/><rect width="612" height="980" fill="url(#fall)"/>')
        if raised:
            o += smoking_hand(c, "#c98078", ACT["held"] if ACT else "cig")
        o += act_close(raised)
    return o



# ---------------------------------------------------------------- beach (bikini) outfit
BODY = ("M 272,350 C 275,388 274,408 268,422 C 256,438 226,446 194,452 C 178,470 180,520 184,580 "
        "C 190,640 220,710 226,766 C 232,830 196,910 150,980 L 462,980 C 416,910 380,830 386,766 "
        "C 392,710 422,640 428,580 C 432,520 434,470 418,452 C 386,446 356,438 344,422 "
        "C 338,408 337,388 340,350 Z")
SWIM = {"maya": ("#18181f", "#050508", "#4a4a5c", "#7c7c92"),     # base, dark, light, sheen
        "dana": ("#e05a4a", "#8e2a25", "#ff9580", "#ffd2c2")}


TONE = '<rect width="612" height="980" fill="url(#side)" opacity=".42"/><rect width="612" height="980" fill="url(#fall)" opacity=".3"/>'


def skin_limb(c, d, cid, lit, extra=""):
    """A bare arm: skin fill, a soft core shadow away from the sun, a highlight on the lit edge."""
    sh, hi, deep = c["shade"], c["light_skin"], c["deep"]
    body = extra + TONE
    return path(d, c["skin"]) + clip(cid, d, body) + path(d, stroke=mix(sh, deep, .45), sw=1.4, op=.4, blur=1)


def beach_body(c):
    """Bare torso from the neck down: shoulders, collarbones, ribs, waist and navel."""
    L, sk, sh, hi, deep = c["light"], c["skin"], c["shade"], c["light_skin"], c["deep"]
    b = neck_shading(c, "")
    for s in (-1, 1):
        lit = s == L
        X = lambda v: f(CX + s * v)
        # flank in shadow, a lit plane down the front of the torso
        b.append(path(f"M {X(122)},540 C {X(116)},640 {X(92)},720 {X(86)},790 C {X(100)},860 {X(134)},930 {X(154)},980",
                      stroke=sh, sw=34 if not lit else 18, op=.55 if not lit else .35, blur=14))
        b.append(path(f"M {X(64)},660 C {X(70)},740 {X(74)},800 {X(70)},880", stroke=hi, sw=20, op=.4 if lit else .16, blur=14))
        # ribcage edge under the bust and the soft line of the obliques
        b.append(path(f"M {X(14)},700 C {X(40)},716 {X(76)},712 {X(102)},690", stroke=sh, sw=12, op=.16, blur=8))
        b.append(path(f"M {X(84)},770 C {X(78)},830 {X(70)},880 {X(56)},940", stroke=sh, sw=12, op=.14, blur=8))
        # soft light on the curve of the hip
        b.append(path(f"M {X(92)},846 C {X(116)},900 {X(136)},944 {X(148)},980", stroke=hi, sw=16, op=.34 if lit else .14, blur=8))
        # hip bones just above the bikini line
        b.append(path(f"M {X(92)},916 C {X(80)},938 {X(70)},956 {X(62)},972", stroke=sh, sw=9, op=.2, blur=4))
    # centre line of the abdomen and the navel
    b.append(path("M 306,700 C 305,760 305,820 306,880", stroke=sh, sw=10, op=.14, blur=8))
    b.append(ell(306, 892, 5, 8, deep, .55, 2) + ell(306, 889, 3.4, 3.2, sh, .6, 1) + path("M 301,898 C 304,902 308,902 311,898", stroke=hi, sw=1.4, op=.6))
    # warm sun bounce on the stomach
    b.append(ell(CX + L * 20, 800, 70, 110, hi, .12, 40))
    return path(BODY, sk) + clip("bodyc", BODY, "".join(b) + TONE
                                 + path(BODY, stroke=mix(sh, deep, .4), sw=2.4, op=.6, blur=1))


def bikini(c):
    base, dark, light, sheen = SWIM[c["id"]]
    L, sh = c["light"], c["shade"]
    o = ""
    # under-bust shadow on the skin and the volume of the chest
    for s in (-1, 1):
        lit = s == L
        o += path(f"M {CX+s*8},640 C {CX+s*30},664 {CX+s*84},664 {CX+s*112},620", stroke=c["deep"], sw=14, op=.45, blur=8)
        o += ell(CX + s * 56, 588, 52, 50, c["light_skin"], .2 if lit else .08, 24)
    o += path("M 306,560 C 304,590 304,616 306,640", stroke=mix(sh, c["deep"], .3), sw=5, op=.6, blur=2)
    # halter strings up behind the neck
    for s in (-1, 1):
        st = f"M {CX+s*50},512 C {CX+s*46},480 {CX+s*42},452 {CX+s*36},420"
        o += path(st, stroke="#000", sw=5, op=.35, blur=2, extra='transform="translate(1 3)"') + path(st, stroke=base, sw=4) + path(st, stroke=sheen, sw=1, op=.6)
    # cups: soft triangles over each side of the chest
    for s in (-1, 1):
        lit = s == L
        X = lambda v: f(CX + s * v)
        cup = (f"M {X(48)},504 C {X(30)},540 {X(12)},588 {X(6)},630 C {X(36)},642 {X(80)},642 {X(112)},624 "
               f"C {X(98)},580 {X(74)},536 {X(54)},504 Z")
        inside = (ell(CX + s * 66, 580, 30, 34, light, .16 if lit else .06, 24)
                  + path(f"M {X(14)},612 C {X(40)},624 {X(80)},624 {X(108)},610", stroke=dark, sw=14, op=.55, blur=8)
                  + path(f"M {X(46)},520 C {X(52)},560 {X(64)},600 {X(70)},632", stroke=dark, sw=2.2, op=.45, blur=1)    # centre seam
                  + path(f"M {X(56)},530 C {X(72)},556 {X(84)},580 {X(92)},604", stroke=sheen, sw=5, op=.5 if lit else .2, blur=4)
                  + '<rect width="612" height="980" fill="url(#side)" opacity=".6"/>')
        if c["id"] == "dana":   # little white polka dots
            r = random.Random(17 + s)
            inside += "".join(ell(CX + s * r.uniform(14, 104), r.uniform(512, 636), 2.2, 2.2, "#fff4ee", .85) for _ in range(34))
        o += path(cup, "#000", .4, 5, extra=f'transform="translate({-s*2} 5)"')
        o += path(cup, base) + clip(f"cup{s+1}", cup, inside) + path(cup, stroke=dark, sw=1.6, op=.8)
        o += path(f"M {X(9)},626 C {X(38)},637 {X(80)},637 {X(109)},620", stroke=light, sw=1.2, op=.6)   # hem
    # under-bust band tied at the sides, with a small ring at the centre
    for s in (-1, 1):
        band = f"M {CX+s*8},632 C {CX+s*50},644 {CX+s*100},636 {CX+s*124},622"
        o += path(band, stroke="#000", sw=6, op=.35, blur=2, extra='transform="translate(0 3)"') + path(band, stroke=base, sw=5) + path(band, stroke=sheen, sw=1.1, op=.5)
    o += f'<circle cx="306" cy="632" r="7" fill="none" stroke="#c9a456" stroke-width="3"/><circle cx="305" cy="630.5" r="7" fill="none" stroke="#fff1c4" stroke-width="1" opacity=".7"/>'
    # bikini bottom: just its waistband at the bottom of the frame, tied at the hips
    bottom = "M 164,954 C 250,970 362,970 448,954 L 462,980 L 150,980 Z"
    o += path(bottom, base) + clip("bot", bottom, path("M 166,958 C 250,974 362,974 446,958", stroke=sheen, sw=2, op=.5)
                                    + '<rect width="612" height="980" fill="url(#side)" opacity=".6"/>')
    for s in (-1, 1):
        o += path(f"M {CX+s*138},956 C {CX+s*144},946 {CX+s*152},946 {CX+s*150},958 C {CX+s*158},966 {CX+s*156},980 {CX+s*150},980",
                  stroke=base, sw=3.4) 
    if c["id"] == "maya":   # her silver chain stays on
        o += path("M 262,452 C 272,488 292,512 306,520 C 320,512 340,488 350,452", stroke="#7a5348", sw=1.6, op=.5, blur=1, extra='transform="translate(0 2.5)"')
        o += path("M 262,452 C 272,488 292,512 306,520 C 320,512 340,488 350,452", stroke="#dfe2ea", sw=1.3, extra='stroke-dasharray="2.2 1"')
        o += ell(306, 525, 3.4, 4.6, "#c9ced8") + ell(305, 523.5, 1.2, 1.6, "#fff")
    return o


def beach_outfit(c, tail, smoking):
    o = bikini(c)
    if tail:
        o += tail
    for s in (-1, 1):
        X = lambda v: f(CX + s * v)
        lit = s == c["light"]
        raised = smoking and lit
        ua = upper_arm(s)
        o += arm_clip(raised, skin_limb(c, ua, f"ua{s+1}", lit,
                       path(f"M {X(130)},520 C {X(134)},600 {X(140)},680 {X(148)},740", stroke=c["shade"], sw=16, op=.55, blur=4)
                       + path(f"M {X(166)},480 C {X(176)},540 {X(178)},620 {X(184)},700", stroke=c["light_skin"], sw=10, op=.5 if lit else .2, blur=4)
                       + ell(CX + s * 150, 476, 24, 14, c["light_skin"], .45 if lit else .2, 8)))   # top of the shoulder
        if raised:
            o += act_open(raised)
            if ACT:
                ua2, fa, _, _ = act_arm(s)
                ua2 = forearm(s, [SHOULDER, ((SHOULDER[0] + ACT["E"][0]) / 2 + 6, (SHOULDER[1] + ACT["E"][1]) / 2), ACT["E"]], 26, 22)
                fa = forearm(s, [ACT["E"], ((ACT["E"][0] + ACT["W"][0]) / 2, (ACT["E"][1] + ACT["W"][1]) / 2), ACT["W"]], 24, 17)
                o += skin_limb(c, ua2, f"ub{s+1}", lit, path(ua2, stroke=c["shade"], sw=14, op=.45, blur=6, extra=f'transform="translate({-s*8} 0)"'))
                o += clip("fash", ua2, path(fa, "#000", .45, 8, extra=f'transform="translate({-s*3} 5)"'))
                o += skin_limb(c, fa, f"fa{s+1}", lit, path(fa, stroke=c["light_skin"], sw=6, op=.4, blur=4, extra=f'transform="translate({s*7} 0)"'))
            else:
                fa = forearm(s, [(184, 784), (190, 742), (186, 696), (178, 646)], 24, 17)
                o += clip("fash", ua, path(fa, "#000", .5, 8, extra=f'transform="translate({-s*3} 5)"'))
                o += skin_limb(c, fa, f"fa{s+1}", lit, path(f"M {X(176)},660 C {X(184)},710 {X(190)},750 {X(188)},790", stroke=c["light_skin"], sw=7, op=.5, blur=4))
            o += smoking_hand(c, c.get("nail", "#c98078"), ACT["held"] if ACT else "cig")
            o += act_close(raised)
        else:   # arm hanging relaxed, hand out of frame
            fa = forearm(s, [(172, 712), (176, 790), (176, 880), (174, 990)], 23, 19)
            o += skin_limb(c, fa, f"fa{s+1}", lit, path(f"M {X(160)},730 C {X(162)},820 {X(160)},900 {X(156)},990", stroke=c["shade"], sw=12, op=.5, blur=4))
    return o

# ---------------------------------------------------------------- assemble
def defs(c):
    L = c["light"]
    blurs = "".join(f'<filter id="b{n}" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="{s}"/></filter>'
                    .replace('x="-60%" y="-60%" width="220%" height="220%"', 'filterUnits="userSpaceOnUse" x="-40" y="-40" width="692" height="1060"')
                    for n, s in ((1, .8), (2, 1.8), (4, 4), (8, 8), (14, 14), (24, 24), (40, 40)))
    a, b = ("0", "1") if L > 0 else ("1", "0")
    return f'''<defs>{blurs}
<radialGradient id="iris" cx=".5" cy=".62" r=".6"><stop offset="0" stop-color="{c["iris_hi"]}"/><stop offset=".45" stop-color="{c["iris"]}"/><stop offset="1" stop-color="{c["iris_dark"]}"/></radialGradient>
<linearGradient id="side" gradientUnits="userSpaceOnUse" x1="{90 if L>0 else 522}" y1="0" x2="{522 if L>0 else 90}" y2="0">
 <stop offset="0" stop-color="#101a3c" stop-opacity=".5"/><stop offset=".5" stop-color="#101a3c" stop-opacity=".14"/><stop offset=".72" stop-color="{RIM}" stop-opacity="0"/><stop offset="1" stop-color="{RIM}" stop-opacity=".22"/></linearGradient>
<linearGradient id="fall" x1="0" y1="0" x2="0" y2="1"><stop offset=".55" stop-color="#05060c" stop-opacity="0"/><stop offset="1" stop-color="#05060c" stop-opacity=".6"/></linearGradient>
<pattern id="twill" width="3" height="3" patternUnits="userSpaceOnUse" patternTransform="rotate(28)"><rect width="1.1" height="3" fill="#10140a" opacity=".32"/></pattern>
<pattern id="jersey" width="2.4" height="3" patternUnits="userSpaceOnUse"><rect width=".8" height="3" fill="#000" opacity=".35"/></pattern>
<pattern id="knit" width="7" height="6.4" patternUnits="userSpaceOnUse"><path d="M .4,.4 L 3.5,4.6 L 6.6,.4" fill="none" stroke="#8d765c" stroke-width="1.3" opacity=".5"/><path d="M .4,2.2 L 3.5,6.4 L 6.6,2.2" fill="none" stroke="#fffaf0" stroke-width="1" opacity=".6"/></pattern>
<filter id="rim" filterUnits="userSpaceOnUse" x="0" y="0" width="{W}" height="{H}" color-interpolation-filters="sRGB">
 <feOffset in="SourceAlpha" dx="{-3*L}" dy="2" result="o"/><feComposite in="SourceAlpha" in2="o" operator="out"/><feGaussianBlur stdDeviation="1.1" result="e"/>
 <feFlood flood-color="{RIM}" flood-opacity=".7"/><feComposite in2="e" operator="in"/><feComposite in2="SourceAlpha" operator="in" result="warm"/>
 <feOffset in="SourceAlpha" dx="{3*L}" dy="1.5" result="o2"/><feComposite in="SourceAlpha" in2="o2" operator="out"/><feGaussianBlur stdDeviation="2" result="e2"/>
 <feFlood flood-color="#6f8fe0" flood-opacity=".28"/><feComposite in2="e2" operator="in"/><feComposite in2="SourceAlpha" operator="in" result="cool"/>
 <feBlend in="warm" in2="SourceGraphic" mode="screen" result="s1"/><feBlend in="cool" in2="s1" mode="screen"/>
</filter></defs>'''


# Each action: face, what the hand holds, the final elbow, and either the final wrist or a point of the
# held thing that must land somewhere (the wrist is then solved for). Frames step from the rest pose.
ACTIONS = {
    "drag":  dict(expr="drag", held="cig", E=(112, 604), aim=("filter", (12, 368)), bend=-12, front=True, frames=(.35, .7, 1)),
    "light": dict(expr="light", held="lighter", E=(122, 646), aim=("lighter", (47, 410)), bend=4, lips=True, front=True, frames=(.5, 1)),
    "pack":  dict(expr="pack", held="pack", E=(150, 700), aim=("pack", (72, 570)), bend=-24, frames=(.5, 1)),
    "offer": dict(expr="soft", held="cig", E=(228, 700), W=(248, 590), bend=-38, frames=(.5, 1)),
    "reach": dict(expr="soft", held="none", E=(228, 700), W=(248, 590), bend=-38, frames=(.5, 1)),
}
_AIM_FROM = {"filter": lambda: FILTER_AT, "lighter": lambda: LIGHTER_TOP, "pack": lambda: PACK_AT}


def action_pose(name, t):
    """Elbow, wrist and wrist bend at fraction t (0 = rest pose, 1 = the action)."""
    a = ACTIONS[name]
    E1, bend1 = a["E"], a["bend"]
    if "W" in a:
        W1 = a["W"]
    else:   # find the wrist that puts the held point on the target
        src, (tv, ty) = _AIM_FROM[a["aim"][0]](), a["aim"][1]
        W1 = (tv - 40, ty + 60)
        for _ in range(60):
            _, mp = hand_xform(E1, W1, bend1)
            px, py = mp(src)
            W1 = (W1[0] + (CX + tv - px) * .6, W1[1] + (ty - py) * .6)
    k = t * t * (3 - 2 * t)
    lerp = lambda p, q: (p[0] + (q[0] - p[0]) * k, p[1] + (q[1] - p[1]) * k)
    return lerp(REST_E, E1), lerp(REST_W, W1), bend1 * k


def action_tip(name, t):
    """Lit end of the cigarette in that frame, as (x from centre, y from bottom) on the image-right side."""
    a = ACTIONS[name]
    if name == "light":
        return (47, H - 400)                  # the cigarette in the lips
    if name not in ("drag", "offer", "reach"):   # reach: where the fingers will take it
        return None
    E, W, bend = action_pose(name, t)
    _, mp = hand_xform(E, W, bend)
    x, y = mp(CIGARETTE_TIP)
    return (round(x - CX, 1), round(H - y, 1))


def character_svg(c, expr, pose="", beach=False):
    """pose: "" relaxed, "smoke" cigarette in the raised hand, "lips" cigarette hanging from the mouth,
    or an action (act_drag / act_light / act_pack): the raised hand brought to the mouth, holding a
    lighter under a cigarette in the lips, or holding the pack."""
    global ACT
    ACT = None
    if pose.startswith("act_"):            # act_<name>_<frame>, frame counted from 1
        _, name, k = pose.split("_")
        a = ACTIONS[name]
        t = a["frames"][int(k) - 1]
        E, Wr, bend = action_pose(name, t)
        ACT = dict(E=E, W=Wr, hand=hand_xform(E, Wr, bend)[0], held=a["held"], front=a.get("front", False))
        expr = a["expr"] if t >= 1 else "neutral"
        pose = "lips" if a.get("lips") else "smoke"
    smoking = pose == "smoke" or ACT is not None
    p = EXPR[expr]
    finger.k = 0
    maya = c["id"] == "maya"
    back, front, tail, fringe = (maya_hair if maya else dana_hair)(c)
    if beach:
        outfit = beach_outfit(c, "" if maya else tail, smoking)
    else:
        outfit = maya_outfit(c, smoking) if maya else dana_outfit(c, tail, smoking)
    turn = f'transform="rotate({p["tilt"]} 306 400)"'
    ear_ring = ""
    lips = ""
    if pose == "lips":
        L, q = c["light"], p["mouth"]
        y0 = 365.5 + (q["open"] * .8 if q["open"] else 0)      # rests on the lower lip
        x0 = CX + L * min(9, q["w"] * .5)
        lips = ell(x0 + L * 13, y0 + 15, 14, 4, c["deep"], .3, 2, rot=L * 41)
        lips += cigarette(x0, y0, CX + L * 47, 400, .32)
        lips += path(f"M {f(x0-5)},{f(y0-1.4)} Q {f(x0)},{f(y0-4)} {f(x0+5)},{f(y0-1.4)} Q {f(x0)},{f(y0+.4)} {f(x0-5)},{f(y0-1.4)} Z", mix(c["lip"], c["lip_dark"], .4))
    col, edge = ("#2f3622", "#1a1e12") if maya else ("#a8977c", "#6f5c46")
    collar_back = path("M 254,412 C 276,400 336,400 358,412 L 376,452 L 236,452 Z" if maya
                       else "M 246,432 C 262,412 350,412 366,432 L 376,452 L 236,452 Z", col, stroke=edge, sw=1.4)
    ear_top = ""
    if maya:
        ear_ring = ('<g fill="none"><circle cx="243" cy="352" r="7" stroke="#5b606c" stroke-width="3"/>'
                    '<circle cx="243" cy="352" r="7" stroke="#e3e7ee" stroke-width="1.6"/></g>')
    else:   # Dana's hair is tucked behind her ears
        slabs, front = front
        ear_top = slabs + ears(c)
    # a hand up at the face (lighting) is drawn again in front of the head
    hand_front = ""
    if ACT and ACT.get("front"):
        import re
        m = re.search(r"<!--ACT-->(.*?)<!--/ACT-->", outfit, re.S)
        hand_front = m.group(1) if m else ""
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
{defs(c)}
<g filter="url(#rim)">
<g {turn}>{back}</g>
{"" if beach else collar_back}
{beach_body(c) if beach else neck(c, VNECK)}
{outfit}
<g {turn}>{ears(c) if maya else ""}{face(p, c, fringe)}{ear_top}{front}{ear_ring}{lips}</g>{hand_front}
</g></svg>'''


def main():
    """python3 make_characters.py out_dir [--beach]   (--beach: the bikini set for Art/Characters/Beach)"""
    out = sys.argv[1] if len(sys.argv) > 1 else "out"
    beach = "--beach" in sys.argv
    os.makedirs(out, exist_ok=True)
    for c in (MAYA, DANA):
        for e in EXPR:
            for pose in ("", "smoke", "lips") if c["id"] == "maya" else ("", "smoke"):
                name = f'{c["id"]}_{e}{"_" + pose if pose else ""}.svg'
                with open(os.path.join(out, name), "w") as fh:
                    fh.write(character_svg(c, e, pose, beach))
        for act, a in ACTIONS.items():   # a few frames per smoking action
            for k in range(1, len(a["frames"]) + 1):
                with open(os.path.join(out, f'{c["id"]}_act_{act}_{k}.svg'), "w") as fh:
                    fh.write(character_svg(c, "neutral", f"act_{act}_{k}", beach))
    # Where the lit end is in each frame, for the game (Build All Scenes reads Art/Characters/action_tips.txt):
    # one line per action, "name x,y x,y ..." with "-" for a frame with no lit cigarette.
    with open(os.path.join(out, "action_tips.txt"), "w") as fh:
        for act, a in ACTIONS.items():
            tips = [action_tip(act, t) for t in a["frames"]]
            fh.write(act + " " + " ".join(f"{x},{y}" if (x, y) != (None, None) else "-" for x, y in
                                          [(tp if tp else (None, None)) for tp in tips]) + "\n")
    print(f"wrote {len(os.listdir(out))} svgs to {out}")


if __name__ == "__main__":
    main()
