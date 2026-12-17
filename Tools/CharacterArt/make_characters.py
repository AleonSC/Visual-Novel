"""
Generates the Maya / Dana character sprites as SVG (one per expression).
Render to PNG with render.js. Canvas matches CharacterView: 612 x 980, bust anchored at the bottom.

    python3 make_characters.py out_dir
    node render.js out_dir ../../Assets/VisualNovel/Art/Characters
"""
import os
import sys

W, H = 612, 980
CX = 306

# ---------------------------------------------------------------- expressions
# open: eye openness 0..1 (0 = closed arc), gaze: iris offset, brow: (raise, tilt),
# mouth: shape id, blush: 0..1, squint: lower-lid lift
EXPR = {
    "neutral":    dict(open=0.85, gaze=(0, 0),  brow=(0, 0),   mouth="flat",   blush=0.0, squint=0),
    "tired":      dict(open=0.45, gaze=(0, 2),  brow=(-3, 3),  mouth="flat",   blush=0.0, squint=0, bags=True),
    "smirk":      dict(open=0.6,  gaze=(3, 0),  brow=(2, -6),  mouth="smirk",  blush=0.0, squint=2),
    "amused":     dict(open=0.6,  gaze=(0, 0),  brow=(3, 0),   mouth="smile",  blush=0.15, squint=4),
    "soft":       dict(open=0.55, gaze=(0, 1),  brow=(2, 2),   mouth="small_smile", blush=0.35, squint=2),
    "shy":        dict(open=0.55, gaze=(-5, 4), brow=(3, 4),   mouth="small",  blush=0.6, squint=1),
    "laugh":      dict(open=0.0,  gaze=(0, 0),  brow=(5, 0),   mouth="open_smile", blush=0.3, squint=0),
    "curious":    dict(open=1.0,  gaze=(2, -1), brow=(7, -3),  mouth="o_small", blush=0.0, squint=0),
    "thoughtful": dict(open=0.7,  gaze=(5, -5), brow=(4, -4),  mouth="purse",  blush=0.0, squint=0),
    "surprised":  dict(open=1.15, gaze=(0, 0),  brow=(10, 0),  mouth="o",      blush=0.1, squint=0),
}

# ---------------------------------------------------------------- characters
MAYA = dict(
    id="maya",
    skin="#e2b497", skin_shadow="#b98468", lip="#a8645a",
    iris="#5a4632", hair="#1d1a20", hair_hi="#3a3440",
    shirt="#1b1c22", jacket="#4a5038", jacket_dark="#363a29",
    rim="#ffb36b", rim_side=1,  # rim light on image-right (she stands left, facing the lamp/Dana)
    bags_always=True,
)
DANA = dict(
    id="dana",
    skin="#c99272", skin_shadow="#9c664c", lip="#b0605a",
    iris="#3f5a3a", hair="#7a3c22", hair_hi="#a0583a",
    shirt="#26324a", jacket="#e6dccb", jacket_dark="#c4b8a3",
    rim="#ffb36b", rim_side=-1,
    bags_always=False,
)

# ---------------------------------------------------------------- shapes (shared)
FACE = "M 238,282 C 236,196 376,196 374,282 C 374,340 352,388 306,402 C 260,388 238,340 238,282 Z"
NECK = "M 278,360 L 334,360 L 340,458 Q 306,476 272,458 Z"
TORSO = ("M 70,980 L 84,600 Q 92,480 196,452 L 262,436 Q 306,470 350,436 "
         "L 416,452 Q 520,480 528,600 L 542,980 Z")


def maya_hair():
    back = ("M 214,392 C 196,300 204,176 306,168 C 408,176 416,300 398,392 "
            "Q 384,404 366,394 L 360,300 L 252,300 L 246,394 Q 228,404 214,392 Z")
    # side-swept fringe, heavier on her right (image left)
    front = ("M 232,304 C 220,188 392,186 382,300 C 376,262 358,236 336,230 "
             "C 312,258 274,270 242,272 C 238,284 234,294 232,304 Z")
    strand = "M 300,246 C 290,276 286,306 292,336 C 282,306 284,272 294,248 Z"
    return back, [front, strand], []


def dana_hair():
    back = ("M 226,330 C 214,210 250,172 306,170 C 362,172 398,210 386,330 "
            "L 372,330 L 372,280 L 240,280 L 240,330 Z")
    # low ponytail falling over her right shoulder (image left)
    tail = ("M 246,360 C 214,400 196,470 204,560 C 210,600 236,610 244,580 "
            "C 236,520 244,450 268,392 Z")
    # full hairline with a centre part, swept back into the ponytail
    front = ("M 236,300 C 226,196 386,196 376,300 C 372,254 344,222 308,216 L 306,198 L 304,216 "
             "C 268,222 240,254 236,300 Z")
    side_l = "M 240,262 C 230,300 230,348 246,380 C 240,340 242,300 250,270 Z"
    side_r = "M 372,262 C 382,300 382,348 366,380 C 372,340 370,300 362,270 Z"
    return back, [front, side_l, side_r], [tail]


# ---------------------------------------------------------------- face parts
def eye(x, y, p, c, mirror):
    o = p["open"]
    gx, gy = p["gaze"]
    if o <= 0.01:  # closed, happy arc
        return (f'<path d="M {x-15},{y+2} Q {x},{y-9} {x+15},{y+2}" fill="none" stroke="#2a1c1c" '
                f'stroke-width="4" stroke-linecap="round"/>')
    top = 13 * o
    bot = 7 * min(o, 1) - p.get("squint", 0)
    bot = max(bot, 2)
    almond = f"M {x-17},{y} Q {x},{y-top*1.25} {x+17},{y} Q {x},{y+bot*1.25} {x-17},{y} Z"
    cid = f"eye{x}{y}"
    out = [f'<clipPath id="{cid}"><path d="{almond}"/></clipPath>',
           f'<path d="{almond}" fill="#f4ede6"/>',
           f'<g clip-path="url(#{cid})">'
           f'<circle cx="{x+gx}" cy="{y+gy-1}" r="9.5" fill="{c["iris"]}"/>'
           f'<circle cx="{x+gx}" cy="{y+gy-1}" r="4.5" fill="#120c0c"/>'
           f'<circle cx="{x+gx+3}" cy="{y+gy-4}" r="2.2" fill="#fff" opacity="0.9"/>'
           f'<rect x="{x-20}" y="{y-20}" width="40" height="{max(0, 20 - top*1.25 + 6)}" fill="{c["skin_shadow"]}" opacity="0.35"/>'
           f'</g>',
           # upper lash line + outer flick
           f'<path d="M {x-18},{y+1} Q {x},{y-top*1.3} {x+18},{y-1}" fill="none" stroke="#1e1416" '
           f'stroke-width="3.6" stroke-linecap="round"/>',
           f'<path d="M {x+18*mirror},{y-1} l {5*mirror},-4" stroke="#1e1416" stroke-width="2.6" stroke-linecap="round"/>']
    if p.get("bags") or c["bags_always"]:
        alpha = 0.45 if p.get("bags") else 0.22
        out.append(f'<path d="M {x-14},{y+bot+5} Q {x},{y+bot+11} {x+14},{y+bot+5}" fill="none" '
                   f'stroke="{c["skin_shadow"]}" stroke-width="2.5" opacity="{alpha}" stroke-linecap="round"/>')
    return "".join(out)


def brow(x, y, p, c, mirror):
    raise_, tilt = p["brow"]
    by = y - 24 - raise_
    inner = by + tilt * 0.5
    outer = by - tilt * 0.5
    ix, ox = x - 15 * mirror, x + 17 * mirror
    return (f'<path d="M {ix},{inner} Q {x},{by-5} {ox},{outer+2}" fill="none" stroke="{c["hair"]}" '
            f'stroke-width="5" stroke-linecap="round"/>')


def mouth(p, c):
    x, y = CX, 366
    m = p["mouth"]
    lip = c["lip"]
    line = f'stroke="{lip}" stroke-width="3.5" fill="none" stroke-linecap="round"'
    if m == "flat":
        return f'<path d="M {x-14},{y} Q {x},{y+2} {x+14},{y}" {line}/>'
    if m == "smirk":
        return f'<path d="M {x-14},{y+2} Q {x+2},{y+3} {x+17},{y-6}" {line}/>'
    if m == "smile":
        return f'<path d="M {x-17},{y-3} Q {x},{y+10} {x+17},{y-3}" {line}/>'
    if m == "small_smile":
        return f'<path d="M {x-12},{y-1} Q {x},{y+6} {x+12},{y-1}" {line}/>'
    if m == "small":
        return f'<path d="M {x-8},{y+1} Q {x},{y+3} {x+8},{y+1}" {line}/>'
    if m == "purse":
        return f'<path d="M {x-9},{y+1} Q {x-2},{y-2} {x+6},{y+2}" {line}/>'
    if m == "o_small":
        return f'<ellipse cx="{x}" cy="{y+1}" rx="5" ry="6" fill="#5a2a2a" stroke="{lip}" stroke-width="2"/>'
    if m == "o":
        return f'<ellipse cx="{x}" cy="{y+3}" rx="8" ry="11" fill="#4a2020" stroke="{lip}" stroke-width="2.5"/>'
    if m == "open_smile":
        return (f'<path d="M {x-20},{y-4} Q {x},{y+24} {x+20},{y-4} Z" fill="#4a2020" stroke="{lip}" stroke-width="2.5" '
                f'stroke-linejoin="round"/><path d="M {x-15},{y-2} Q {x},{y+3} {x+15},{y-2} L {x+13},{y+1} Q {x},{y+6} {x-13},{y+1} Z" fill="#f2ebe4"/>')
    return ""


def face(p, c):
    parts = []
    # cheek blush
    if p["blush"] > 0:
        for bx in (262, 350):
            parts.append(f'<ellipse cx="{bx}" cy="336" rx="20" ry="9" fill="#e0606a" opacity="{0.35*p["blush"]:.2f}"/>')
    parts.append(eye(274, 302, p, c, -1))
    parts.append(eye(338, 302, p, c, 1))
    parts.append(brow(274, 302, p, c, -1))
    parts.append(brow(338, 302, p, c, 1))
    # nose: soft shadow + tip
    parts.append(f'<path d="M 310,312 Q 316,334 304,342" fill="none" stroke="{c["skin_shadow"]}" stroke-width="3" '
                 f'stroke-linecap="round" opacity="0.7"/>')
    parts.append(mouth(p, c))
    return "".join(parts)


# ---------------------------------------------------------------- outfits
def bust(c, top, edge):
    """Fuller chest with a low V neckline. Drawn over the torso, under any jacket."""
    sk, sh = c["skin"], c["skin_shadow"]
    return "".join([
        # fuller chest volume on the top
        f'<path d="M 196,470 C 170,540 186,640 262,650 C 290,652 300,640 306,630 '
        f'C 312,640 322,652 350,650 C 426,640 442,540 416,470 Z" fill="{top}"/>',
        f'<ellipse cx="248" cy="572" rx="58" ry="60" fill="url(#bustHi)"/>',
        f'<ellipse cx="364" cy="572" rx="58" ry="60" fill="url(#bustHi)"/>',
        # under-bust shadow
        f'<path d="M 206,606 C 226,654 284,660 306,632 C 328,660 386,654 406,606" fill="none" '
        f'stroke="#000" stroke-opacity="0.16" stroke-width="10" stroke-linecap="round"/>',
        # low V neckline showing cleavage
        f'<path d="M 260,436 Q 306,464 352,436 L 352,474 C 348,540 326,586 306,606 '
        f'C 286,586 264,540 260,474 Z" fill="{sk}"/>',
        f'<path d="M 306,600 C 300,566 286,546 268,538" fill="none" stroke="{sh}" stroke-width="3" '
        f'opacity="0.55" stroke-linecap="round"/>',
        f'<path d="M 306,600 C 312,566 326,546 344,538" fill="none" stroke="{sh}" stroke-width="3" '
        f'opacity="0.55" stroke-linecap="round"/>',
        f'<path d="M 306,566 L 306,600" stroke="{sh}" stroke-width="3" opacity="0.6" stroke-linecap="round"/>',
        f'<path d="M 258,442 C 262,522 288,586 306,610 C 324,586 350,522 354,442" fill="none" '
        f'stroke="{edge}" stroke-width="5" stroke-linejoin="round"/>',
        # collarbones
        f'<path d="M 232,458 Q 256,468 284,462 M 380,458 Q 356,468 328,462" fill="none" stroke="{sh}" '
        f'stroke-width="2.5" opacity="0.45" stroke-linecap="round"/>',
    ])


def maya_outfit(c):
    j, jd, s = c["jacket"], c["jacket_dark"], c["shirt"]
    return "".join([
        f'<path d="{TORSO}" fill="{s}"/>',
        bust(c, s, "#0e0f14"),
        # open jacket, pushed back off the chest
        f'<path d="M 70,980 L 84,600 Q 92,480 196,452 L 226,446 L 200,600 L 214,980 Z" fill="{j}"/>',
        f'<path d="M 542,980 L 528,600 Q 520,480 416,452 L 386,446 L 412,600 L 398,980 Z" fill="{j}"/>',
        # lapels
        f'<path d="M 226,446 L 200,600 L 182,560 L 196,470 Z" fill="{jd}"/>',
        f'<path d="M 386,446 L 412,600 L 430,560 L 416,470 Z" fill="{jd}"/>',
        # smoker's pose: right arm across the waist, left elbow resting on it, hand raised by the collarbone
        f'<path d="M 150,782 L 452,748" stroke="{jd}" stroke-width="86" stroke-linecap="round"/>',
        f'<path d="M 454,772 L 436,566" stroke="{j}" stroke-width="70" stroke-linecap="round"/>',
        f'<path d="M 470,760 L 456,590" stroke="#000" stroke-opacity="0.15" stroke-width="14" stroke-linecap="round"/>',
        f'<ellipse cx="432" cy="538" rx="25" ry="31" fill="{c["skin"]}" transform="rotate(-12 432 538)"/>',
        # two relaxed fingers angled out (the game draws the ember just past them)
        f'<path d="M 440,516 L 462,500 M 446,526 L 468,514" stroke="{c["skin"]}" stroke-width="11" stroke-linecap="round"/>',
        f'<path d="M 418,548 q 12,8 26,2" stroke="{c["skin_shadow"]}" stroke-width="2.5" fill="none" opacity="0.6"/>',
        # small silver earring
        f'<circle cx="240" cy="336" r="4" fill="none" stroke="#cfd3da" stroke-width="2.2"/>',
    ])


def dana_outfit(c):
    j, jd, s = c["jacket"], c["jacket_dark"], c["shirt"]
    return "".join([
        f'<path d="{TORSO}" fill="{s}"/>',
        bust(c, s, "#1b2438"),
        # cardigan
        f'<path d="M 70,980 L 84,600 Q 92,480 196,452 L 244,440 C 206,540 208,660 250,980 Z" fill="{j}"/>',
        f'<path d="M 542,980 L 528,600 Q 520,480 416,452 L 368,440 C 406,540 404,660 362,980 Z" fill="{j}"/>',
        f'<path d="M 244,440 C 206,540 208,660 250,980" stroke="{jd}" stroke-width="10" fill="none"/>',
        f'<path d="M 368,440 C 406,540 404,660 362,980" stroke="{jd}" stroke-width="10" fill="none"/>',
        # knit texture
        "".join(f'<path d="M {x},{y} l 0,22" stroke="{jd}" stroke-width="3" opacity="0.5"/>'
                for x in range(110, 200, 24) for y in range(560, 980, 60)),
        "".join(f'<path d="M {x},{y} l 0,22" stroke="{jd}" stroke-width="3" opacity="0.5"/>'
                for x in range(420, 520, 24) for y in range(560, 980, 60)),
        # lanyard + badge
        # lanyard hangs to one side, badge clipped at the waist
        f'<path d="M 246,452 C 220,560 226,640 240,676 M 270,446 C 248,540 246,630 250,676" '
        f'fill="none" stroke="#3b6fb0" stroke-width="5"/>',
        f'<g transform="rotate(-6 246 700)"><rect x="222" y="672" width="44" height="60" rx="5" fill="#f2f2f0"/>'
        f'<rect x="229" y="681" width="30" height="22" rx="2" fill="#9fb3c8"/>'
        f'<rect x="229" y="710" width="30" height="5" fill="#8a8f98"/></g>',
        # forearms + paper coffee cup, held low
        f'<path d="M 120,970 L 262,830" stroke="{jd}" stroke-width="84" stroke-linecap="round"/>',
        f'<path d="M 492,970 L 350,830" stroke="{jd}" stroke-width="84" stroke-linecap="round"/>',
        f'<path d="M 276,772 L 336,772 L 330,870 L 282,870 Z" fill="#f4efe6"/>',
        f'<rect x="278" y="802" width="56" height="30" fill="#8a5a3a"/>',
        f'<rect x="272" y="762" width="68" height="12" rx="4" fill="#ece6da"/>',
        f'<ellipse cx="270" cy="826" rx="24" ry="28" fill="{c["skin"]}"/>',
        f'<ellipse cx="342" cy="826" rx="24" ry="28" fill="{c["skin"]}"/>',
        # tiny stud earrings
        f'<circle cx="240" cy="334" r="3" fill="#e8c46a"/><circle cx="372" cy="334" r="3" fill="#e8c46a"/>',
    ])


# ---------------------------------------------------------------- assemble
def character_svg(c, expr):
    p = EXPR[expr]
    hair_back, hair_front, hair_extra = (maya_hair() if c["id"] == "maya" else dana_hair())
    outfit = maya_outfit(c) if c["id"] == "maya" else dana_outfit(c)

    sil = [TORSO, NECK, FACE, hair_back] + hair_front + hair_extra
    clip = "".join(f'<path d="{d}"/>' for d in sil)
    # Rim light from the sodium lamp on one side, cool fill on the other, darker toward the waist.
    rim_x1, rim_x2 = ("0", "1") if c["rim_side"] > 0 else ("1", "0")

    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
<defs>
  <clipPath id="sil">{clip}</clipPath>
  <linearGradient id="rim" x1="{rim_x1}" y1="0" x2="{rim_x2}" y2="0">
    <stop offset="0" stop-color="#1a2a55" stop-opacity="0.28"/>
    <stop offset="0.45" stop-color="#1a2a55" stop-opacity="0"/>
    <stop offset="0.82" stop-color="{c["rim"]}" stop-opacity="0"/>
    <stop offset="1" stop-color="{c["rim"]}" stop-opacity="0.38"/>
  </linearGradient>
  <linearGradient id="fall" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0.55" stop-color="#05060c" stop-opacity="0"/>
    <stop offset="1" stop-color="#05060c" stop-opacity="0.55"/>
  </linearGradient>
  <radialGradient id="bustHi" cx="0.45" cy="0.4" r="0.6">
    <stop offset="0" stop-color="#ffffff" stop-opacity="0.13"/>
    <stop offset="1" stop-color="#ffffff" stop-opacity="0"/>
  </radialGradient>
  <linearGradient id="hairsheen" x1="0" y1="0" x2="1" y2="1">
    <stop offset="0" stop-color="{c["hair_hi"]}"/>
    <stop offset="0.6" stop-color="{c["hair"]}"/>
  </linearGradient>
</defs>
<g>
  <path d="{hair_back}" fill="{c["hair"]}"/>
  {"".join(f'<path d="{d}" fill="url(#hairsheen)"/>' for d in hair_extra)}
  <path d="{NECK}" fill="{c["skin"]}"/>
  <path d="M 278,360 L 334,360 L 336,400 Q 306,418 276,400 Z" fill="{c["skin_shadow"]}" opacity="0.55"/>
  {outfit}
  <ellipse cx="238" cy="304" rx="11" ry="20" fill="{c["skin"]}"/>
  <ellipse cx="374" cy="304" rx="11" ry="20" fill="{c["skin"]}"/>
  <path d="{FACE}" fill="{c["skin"]}"/>
  <path d="M 238,282 C 238,330 256,376 296,398 C 262,394 240,350 238,282 Z" fill="{c["skin_shadow"]}" opacity="0.25"/>
  {face(p, c)}
  {"".join(f'<path d="{d}" fill="url(#hairsheen)"/>' for d in hair_front)}
  <g clip-path="url(#sil)">
    <rect width="{W}" height="{H}" fill="url(#rim)"/>
    <rect width="{W}" height="{H}" fill="url(#fall)"/>
  </g>
</g>
</svg>'''


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "out"
    os.makedirs(out, exist_ok=True)
    for c in (MAYA, DANA):
        for e in EXPR:
            with open(os.path.join(out, f'{c["id"]}_{e}.svg'), "w") as f:
                f.write(character_svg(c, e))
    print(f"wrote {2*len(EXPR)} svgs to {out}")


if __name__ == "__main__":
    main()
