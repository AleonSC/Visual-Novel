"""
Golden-hour beach background for the "Beach Day" scenario, as SVG (1920 x 1080).

    python3 make_beach.py beach.svg
    node render_bg.js beach.svg ../../Assets/VisualNovel/Art/Backgrounds/beach.png
"""
import random
import sys

W, H = 1920, 1080
HORIZON = 590
SUN = (1210, 540)
r = random.Random(5)


def f(v):
    return f"{v:.1f}"


parts = []
add = parts.append

# sky
add(f'<rect width="{W}" height="{HORIZON + 2}" fill="url(#sky)"/>')
add(f'<circle cx="{SUN[0]}" cy="{SUN[1]}" r="520" fill="url(#sunglow)"/>')
# long thin clouds lit from below
for y, x, w, op in ((150, 300, 700, .35), (210, 980, 900, .3), (300, 120, 520, .4), (330, 1400, 520, .45), (420, 700, 760, .5), (470, 1500, 380, .55)):
    add(f'<ellipse cx="{x + w/2}" cy="{y}" rx="{w/2}" ry="{10 + r.random()*8:.1f}" fill="url(#cloud)" opacity="{op}" filter="url(#b6)"/>')
    add(f'<ellipse cx="{x + w/2 + 20}" cy="{y + 7}" rx="{w/2 - 40}" ry="4" fill="#ffd2a0" opacity="{op*.9:.2f}" filter="url(#b2)"/>')
# the sun, half-sunk in haze
add(f'<circle cx="{SUN[0]}" cy="{SUN[1]}" r="58" fill="#fff1c9"/><circle cx="{SUN[0]}" cy="{SUN[1]}" r="58" fill="url(#sundisc)"/>')
add(f'<rect y="{HORIZON - 40}" width="{W}" height="44" fill="url(#haze)"/>')
# distant headland on the left
add(f'<path d="M 0,{HORIZON-62} C 120,{HORIZON-90} 260,{HORIZON-70} 380,{HORIZON-40} C 460,{HORIZON-20} 540,{HORIZON-6} 640,{HORIZON} L 0,{HORIZON} Z" fill="#6a4a63" opacity=".85"/>')
add(f'<path d="M 0,{HORIZON-40} C 160,{HORIZON-52} 300,{HORIZON-30} 460,{HORIZON} L 0,{HORIZON} Z" fill="#553a55"/>')
# sea
add(f'<rect y="{HORIZON}" width="{W}" height="{H - HORIZON}" fill="url(#sea)"/>')
# sun path: broken horizontal glints that widen toward the shore
for i in range(240):
    t = (i / 240) ** 1.6
    y = HORIZON + 4 + t * 200
    spread = 30 + t * 360
    x = SUN[0] + r.gauss(0, spread * .45)
    w = 6 + t * 70 * r.random()
    add(f'<rect x="{f(x - w/2)}" y="{f(y)}" width="{f(w)}" height="{f(1.2 + t*3)}" rx="1" fill="#ffe2a6" opacity="{f(.25 + .6*(1-t)*r.random())}"/>')
# wave lines
for i in range(26):
    y = HORIZON + 30 + i * 7.5 + i * i * .18
    x0 = r.uniform(-200, W * .6)
    add(f'<path d="M {f(x0)},{f(y)} q 160,-4 320,0 t 320,0" stroke="#2b3f63" stroke-width="{f(1 + i*.08)}" fill="none" opacity=".35"/>')
# shore break: foam band, wet sand mirror, dry sand
SHORE = 790
add(f'<path d="M 0,{SHORE-6} C 300,{SHORE-18} 640,{SHORE+4} 960,{SHORE-8} C 1280,{SHORE-20} 1600,{SHORE} {W},{SHORE-10} L {W},{H} L 0,{H} Z" fill="url(#wet)"/>')
add(f'<path d="M 0,{SHORE-6} C 300,{SHORE-18} 640,{SHORE+4} 960,{SHORE-8} C 1280,{SHORE-20} 1600,{SHORE} {W},{SHORE-10}" stroke="#fff6ea" stroke-width="7" fill="none" opacity=".85" filter="url(#b2)"/>')
for k in range(90):
    x = r.uniform(0, W)
    add(f'<ellipse cx="{f(x)}" cy="{f(SHORE - 4 + r.uniform(-8, 16))}" rx="{f(r.uniform(8, 40))}" ry="{f(r.uniform(1, 3))}" fill="#fffaf2" opacity="{f(r.uniform(.3, .8))}"/>')
add(f'<ellipse cx="{SUN[0]}" cy="{SHORE + 60}" rx="300" ry="30" fill="#ffd79a" opacity=".45" filter="url(#b14)"/>')   # sun mirrored in the wet sand
add(f'<path d="M 0,{SHORE+70} C 400,{SHORE+56} 800,{SHORE+86} 1200,{SHORE+66} C 1500,{SHORE+54} 1720,{SHORE+70} {W},{SHORE+60} L {W},{H} L 0,{H} Z" fill="url(#sand)"/>')
# sand texture and footprints
for k in range(1600):
    x, y = r.uniform(0, W), r.uniform(SHORE + 70, H)
    add(f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r.uniform(.6, 1.8))}" fill="{r.choice(["#8a5a3c", "#f6d3a8", "#b57d52"])}" opacity="{f(r.uniform(.15, .45))}"/>')
for k in range(14):
    x, y = 260 + k * 46 + r.uniform(-6, 6), 1060 - k * 18 + (k % 2) * 10
    add(f'<ellipse cx="{f(x)}" cy="{f(y)}" rx="9" ry="5" fill="#7a4c34" opacity=".35" transform="rotate(-24 {f(x)} {f(y)})"/>')
# lifeguard tower, back-lit, on the left
T = '#3a2633'
add(f'<g fill="{T}"><rect x="232" y="636" width="8" height="190"/><rect x="330" y="636" width="8" height="190"/>'
    f'<rect x="250" y="660" width="6" height="170"/><rect x="314" y="660" width="6" height="170"/>'
    f'<path d="M 234,700 L 334,790 L 338,782 L 240,692 Z"/><path d="M 336,700 L 236,790 L 232,782 L 330,692 Z"/>'
    f'<rect x="212" y="596" width="148" height="46"/><path d="M 200,600 L 286,550 L 372,600 Z"/><rect x="282" y="520" width="6" height="34"/>'
    f'<path d="M 288,522 L 318,530 L 288,538 Z" fill="#c0463c"/></g>')
add('<rect x="226" y="606" width="40" height="22" fill="#e9a26a" opacity=".55"/>')
# umbrella and towel on the right
add('<g><path d="M 1640,700 L 1650,890" stroke="#4a3030" stroke-width="7"/>'
    '<path d="M 1500,716 C 1540,640 1720,610 1800,676 Z" fill="#d2504a"/><path d="M 1560,700 C 1580,646 1650,630 1690,650 L 1650,690 Z" fill="#f1e1c8" opacity=".9"/>'
    '<path d="M 1500,716 C 1600,706 1700,690 1800,676" stroke="#7c2a2a" stroke-width="3" fill="none"/>'
    '<path d="M 1540,900 L 1800,880 L 1840,940 L 1570,966 Z" fill="#3f6d8c"/>'
    + "".join(f'<path d="M {1548+k*26},{899-k*2} L {1578+k*26},{965-k*2.6:.0f}" stroke="#f3e6cf" stroke-width="7"/>' for k in range(0, 10, 2))
    + '<ellipse cx="1680" cy="960" rx="180" ry="16" fill="#6b3d2a" opacity=".25" filter="url(#b6)"/></g>')
# gulls
for x, y, s in ((820, 300, 1), (880, 330, .8), (1560, 250, .7)):
    add(f'<path d="M {x},{y} q {8*s},{-8*s} {16*s},0 q {8*s},{-8*s} {16*s},0" stroke="#3b2b3b" stroke-width="2.4" fill="none"/>')
# warm grade
add(f'<rect width="{W}" height="{H}" fill="url(#vignette)"/>')

svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">
<defs>
<filter id="b2"><feGaussianBlur stdDeviation="2"/></filter><filter id="b6" x="-20%" y="-200%" width="140%" height="500%"><feGaussianBlur stdDeviation="6"/></filter>
<filter id="b14" x="-50%" y="-300%" width="200%" height="700%"><feGaussianBlur stdDeviation="14"/></filter>
<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2b3a6e"/><stop offset=".38" stop-color="#7a5f8e"/><stop offset=".7" stop-color="#e98d6b"/><stop offset="1" stop-color="#ffc47c"/></linearGradient>
<radialGradient id="sunglow"><stop offset="0" stop-color="#ffe3a2" stop-opacity=".9"/><stop offset=".25" stop-color="#ffb26b" stop-opacity=".45"/><stop offset="1" stop-color="#ff8a5c" stop-opacity="0"/></radialGradient>
<radialGradient id="sundisc" cx=".5" cy=".6"><stop offset="0" stop-color="#fff8e0"/><stop offset="1" stop-color="#ffc768"/></radialGradient>
<linearGradient id="cloud" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8a6a96"/><stop offset="1" stop-color="#f2a37f"/></linearGradient>
<linearGradient id="haze" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffcf92" stop-opacity="0"/><stop offset="1" stop-color="#ffcf92" stop-opacity=".8"/></linearGradient>
<linearGradient id="sea" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#d98a74"/><stop offset=".08" stop-color="#7d6684"/><stop offset=".4" stop-color="#3f4f78"/><stop offset="1" stop-color="#2a3a5c"/></linearGradient>
<linearGradient id="wet" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#b9877d"/><stop offset="1" stop-color="#8b5e52"/></linearGradient>
<linearGradient id="sand" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#d89a6a"/><stop offset=".5" stop-color="#c98656"/><stop offset="1" stop-color="#9a6040"/></linearGradient>
<radialGradient id="vignette" cx=".6" cy=".5" r=".85"><stop offset=".55" stop-color="#1a0d18" stop-opacity="0"/><stop offset="1" stop-color="#1a0d18" stop-opacity=".55"/></radialGradient>
</defs>
{"".join(parts)}
</svg>'''

out = sys.argv[1] if len(sys.argv) > 1 else "beach.svg"
with open(out, "w") as fh:
    fh.write(svg)
print("wrote", out)
