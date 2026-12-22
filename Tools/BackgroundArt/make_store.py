"""
Night Shift backgrounds for the all-night store Maya and Dana work at, as SVG (1920 x 1080):
the staff break room and the back alley / loading dock.

    python3 make_store.py out_dir
    node render_bg.js out_dir/breakroom.svg ../../Assets/VisualNovel/Art/Backgrounds/breakroom.png
    node render_bg.js out_dir/alley.svg     ../../Assets/VisualNovel/Art/Backgrounds/alley.png

The characters stand at 27% and 73% of the width, so the busiest details sit at the edges and centre.
"""
import os
import random
import sys

W, H = 1920, 1080


def f(v):
    return f"{v:.1f}"


def rect(x, y, w, h, fill, op=1, rx=0, extra=""):
    return f'<rect x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" rx="{rx}" fill="{fill}" opacity="{op}" {extra}/>'


def line(x1, y1, x2, y2, col, w=1, op=1):
    return f'<path d="M {f(x1)},{f(y1)} L {f(x2)},{f(y2)}" stroke="{col}" stroke-width="{w}" opacity="{op}"/>'


def text(x, y, s, size, fill, weight=700, anchor="middle", op=1, extra=""):
    return (f'<text x="{f(x)}" y="{f(y)}" font-family="Arial, Helvetica, sans-serif" font-size="{size}" font-weight="{weight}" '
            f'fill="{fill}" text-anchor="{anchor}" opacity="{op}" {extra}>{s}</text>')


BLURS = "".join(f'<filter id="b{n}" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="{n}"/></filter>'
                for n in (1, 2, 4, 8, 16, 30, 60))
GRAIN = ('<filter id="grain" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".9" numOctaves="2" seed="4"/>'
         '<feColorMatrix values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  0 0 0 .07 0"/><feComposite in2="SourceGraphic" operator="in"/></filter>')


def svg(body, defs=""):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}"><defs>{BLURS}{GRAIN}{defs}</defs>'
            f'{body}<rect width="{W}" height="{H}" fill="#fff" filter="url(#grain)"/></svg>')


# =====================================================================
# Break room: 3 a.m., fluorescent tubes, cinderblock, vending machine
# =====================================================================
def breakroom():
    r = random.Random(3)
    o = []
    add = o.append
    FLOOR = 800
    CEIL = 120
    # back wall: painted cinderblock with a brand-colour stripe
    add(rect(0, 0, W, FLOOR, "url(#wall)"))
    for row in range(0, 22):
        y = CEIL + row * 34
        if y > FLOOR:
            break
        add(line(0, y, W, y, "#5d6a63", 2, .45))
        off = 0 if row % 2 else 70
        for x in range(-off, W, 140):
            add(line(x, y, x, y + 34, "#5d6a63", 2, .35))
    add(rect(0, 590, W, 34, "#2f6b5a"))          # stripe
    add(rect(0, 590, W, 4, "#4f9a82", .8))
    add(rect(0, 624, W, FLOOR - 624, "#6d7a72", .55))  # scuffed lower wall
    for _ in range(40):
        x = r.uniform(0, W)
        add(f'<ellipse cx="{f(x)}" cy="{f(r.uniform(650, 790))}" rx="{f(r.uniform(6, 30))}" ry="{f(r.uniform(1, 3))}" fill="#3b443f" opacity=".25"/>')
    add(rect(0, FLOOR - 18, W, 18, "#2a2f2c"))  # baseboard

    # drop ceiling with two fixtures (one slightly dim)
    add(rect(0, 0, W, CEIL, "#c9d2cc"))
    for x in range(0, W, 160):
        add(line(x, 0, x - (x - W / 2) * .08, CEIL, "#8d9893", 3))
    add(line(0, 60, W, 60, "#8d9893", 3))
    add(rect(0, CEIL - 6, W, 8, "#7c8782"))
    for cx, power in ((560, 1), (1380, .75)):
        add(f'<ellipse cx="{cx}" cy="{CEIL + 40}" rx="520" ry="260" fill="#e9fff6" opacity="{.22 * power}" filter="url(#b60)"/>')
        add(rect(cx - 220, 34, 440, 52, "#f4f7f2"))
        add(rect(cx - 210, 42, 420, 14, "#ffffff"))
        add(rect(cx - 210, 64, 420, 14, "#ffffff" if power == 1 else "#dfe9e3"))
        add(rect(cx - 220, 34, 440, 52, "none", extra='stroke="#9aa59f" stroke-width="3"'))
    # light falloff toward the floor and corners
    add(f'<rect width="{W}" height="{FLOOR}" fill="url(#wallshade)"/>')

    # wall clock reading 3:12
    cx, cy = 960, 230
    add(f'<circle cx="{cx}" cy="{cy}" r="58" fill="#f4f1e8" stroke="#2b2b2b" stroke-width="8"/>')
    for k in range(12):
        import math
        a = math.radians(k * 30)
        add(line(cx + 46 * math.sin(a), cy - 46 * math.cos(a), cx + 52 * math.sin(a), cy - 52 * math.cos(a), "#222", 3))
    import math
    ha = math.radians((3 + 12 / 60) * 30)
    ma = math.radians(12 * 6)
    add(line(cx, cy, cx + 28 * math.sin(ha), cy - 28 * math.cos(ha), "#111", 6))
    add(line(cx, cy, cx + 44 * math.sin(ma), cy - 44 * math.cos(ma), "#111", 4))
    add(f'<circle cx="{cx}" cy="{cy}" r="5" fill="#c0392b"/>')

    # cork board: schedule, notices, employee of the month
    bx, by = 760, 330
    add(rect(bx - 6, by - 6, 412, 232, "#5a3d24", rx=4))
    add(rect(bx, by, 400, 220, "#b98a56"))
    for _ in range(300):
        add(f'<circle cx="{f(r.uniform(bx, bx + 400))}" cy="{f(r.uniform(by, by + 220))}" r="1.2" fill="#8a5f34" opacity=".5"/>')
    # schedule sheet
    add(rect(bx + 20, by + 18, 150, 186, "#fbfbf6", extra='transform="rotate(-2 845 421)"'))
    add(text(bx + 95, by + 40, "NIGHT SCHEDULE", 13, "#333", extra='transform="rotate(-2 845 421)"'))
    for i in range(8):
        yy = by + 54 + i * 18
        add(line(bx + 28, yy, bx + 162, yy, "#9aa", 1.5, .9))
        add(rect(bx + 30, yy + 4, r.uniform(30, 70), 8, r.choice(["#5b7db1", "#c0605a", "#7a9a5c"]), .7))
    # employee of the month
    add(rect(bx + 190, by + 22, 110, 130, "#fff", extra='transform="rotate(3 245 87)"'))
    add(rect(bx + 200, by + 50, 90, 80, "#9fb3c8"))
    add(f'<circle cx="{bx+245}" cy="{by+80}" r="18" fill="#d9a080"/><path d="M {bx+215},{by+130} C {bx+220},{by+100} {bx+270},{by+100} {bx+275},{by+130} Z" fill="#2f6b5a"/>')
    add(text(bx + 245, by + 42, "EMPLOYEE OF THE MONTH", 9, "#2f6b5a"))
    # safety notice + flyers
    add(rect(bx + 310, by + 30, 76, 100, "#ffe15a", extra='transform="rotate(-4 1108 410)"'))
    add(text(bx + 348, by + 64, "WASH", 14, "#222"))
    add(text(bx + 348, by + 82, "HANDS", 14, "#222"))
    add(rect(bx + 200, by + 162, 180, 46, "#f2f2ee", extra='transform="rotate(1 1050 515)"'))
    add(text(bx + 290, by + 190, "who keeps eating my yogurt", 12, "#444", 400))
    for px, py, col in ((bx + 95, by + 22, "#d33"), (bx + 245, by + 26, "#36c"), (bx + 348, by + 34, "#2a2"), (bx + 290, by + 166, "#d33")):
        add(f'<circle cx="{px}" cy="{py}" r="5" fill="{col}"/><circle cx="{px-1.5}" cy="{py-1.5}" r="1.6" fill="#fff" opacity=".7"/>')

    # far left: vending machine with lit panel
    vx, vy, vw, vh = 40, 250, 300, 560
    add(f'<ellipse cx="{vx+150}" cy="{vy+300}" rx="260" ry="330" fill="#7fd3ff" opacity=".18" filter="url(#b60)"/>')
    add(rect(vx, vy, vw, vh, "#1f2733", rx=6))
    add(rect(vx + 18, vy + 24, 190, 420, "#0d1a26"))
    add(rect(vx + 18, vy + 24, 190, 420, "url(#glass)"))
    cols = ["#d94b3d", "#f1c232", "#3d85c6", "#6aa84f", "#e69138", "#a64d79", "#ffffff"]
    for row in range(6):
        y = vy + 40 + row * 68
        add(rect(vx + 24, y + 50, 178, 6, "#6b7a8a"))
        for k in range(5):
            add(rect(vx + 30 + k * 35, y + 6, 28, 44, r.choice(cols), .95, rx=3))
            add(rect(vx + 32 + k * 35, y + 8, 8, 40, "#fff", .25, rx=2))
    add(rect(vx + 18, vy + 24, 190, 420, "#bfefff", .08))
    add(rect(vx + 222, vy + 40, 62, 120, "#11151b"))
    add(rect(vx + 230, vy + 50, 46, 22, "#2bd96b", .85))
    add(text(vx + 253, vy + 66, "0.00", 16, "#063", 700))
    for k in range(9):
        add(rect(vx + 232 + (k % 3) * 15, vy + 84 + (k // 3) * 22, 11, 16, "#8a95a3", rx=2))
    add(rect(vx + 230, vy + 190, 46, 8, "#000"))
    add(rect(vx + 18, vy + 464, 190, 60, "#0b0e13"))
    add(text(vx + 150, vy + 20, "SNACKS", 22, "#7fd3ff"))

    # fridge next to it with magnets and notes
    fx = 360
    add(rect(fx, 300, 200, 510, "#e6e9e6", rx=8))
    add(rect(fx, 470, 200, 6, "#b9bdb9"))
    add(rect(fx + 170, 330, 10, 110, "#9aa09a", rx=4))
    add(rect(fx + 170, 500, 10, 150, "#9aa09a", rx=4))
    add(rect(fx + 30, 520, 70, 80, "#fffbe0", extra='transform="rotate(-5 395 560)"'))
    add(text(fx + 65, 550, "LABEL", 12, "#a33"))
    add(text(fx + 65, 566, "YOUR", 12, "#a33"))
    add(text(fx + 65, 582, "FOOD!!", 12, "#a33"))
    for mx, my, col in ((fx + 60, 340, "#e74c3c"), (fx + 110, 380, "#3498db"), (fx + 40, 410, "#f1c40f"), (fx + 120, 620, "#2ecc71")):
        add(f'<circle cx="{mx}" cy="{my}" r="9" fill="{col}"/>')
    add(rect(fx, 300, 200, 510, "url(#sidelight)", rx=8))

    # right side: counter, microwave, coffee maker, sink, lockers
    cx0 = 1500
    add(rect(cx0, 560, 420, 250, "#8a6a4a"))               # cabinets
    for k in range(3):
        add(rect(cx0 + 12 + k * 136, 590, 124, 200, "#9c7a56", rx=3))
        add(rect(cx0 + 64 + k * 136, 600, 22, 6, "#d9d1c4", rx=3))
    add(rect(cx0 - 10, 548, 440, 18, "#d8d3c9"))           # counter top
    add(rect(cx0 + 20, 440, 170, 108, "#2b2f33", rx=6))    # microwave
    add(rect(cx0 + 32, 452, 110, 84, "#0f1416"))
    add(rect(cx0 + 150, 460, 32, 14, "#0c0f0c"))
    add(text(cx0 + 166, 472, "3:12", 12, "#62ff8a"))
    for k in range(6):
        add(rect(cx0 + 152 + (k % 2) * 15, 484 + (k // 2) * 16, 11, 11, "#596068", rx=2))
    add(rect(cx0 + 230, 450, 90, 98, "#1c1c1c", rx=6))     # coffee maker
    add(f'<path d="M {cx0+244},500 L {cx0+306},500 L {cx0+300},546 L {cx0+250},546 Z" fill="#3b2416" opacity=".9"/>')
    add(rect(cx0 + 244, 500, 62, 12, "#d7e7ef", .35))
    add(f'<circle cx="{cx0+306}" cy="{462}" r="4" fill="#ff4d3d"/>')
    for k in range(4):                                     # stack of paper cups
        add(f'<path d="M {cx0+340+k*2},{540-k*10} L {cx0+372-k*2},{540-k*10} L {cx0+368},{548} L {cx0+344},{548} Z" fill="#f3efe6" stroke="#cfc6b6"/>')
    add(rect(cx0 + 334, 470, 44, 36, "#f3efe6", extra='stroke="#cfc6b6"'))
    add(rect(cx0 + 380, 380, 14, 170, "#b8bfc4"))          # tap
    # paper towel holder and "please clean up" sign
    add(rect(cx0 + 40, 320, 120, 80, "#fbfbf6", extra='transform="rotate(2 1600 360)"'))
    add(text(cx0 + 100, 352, "CLEAN UP", 15, "#c0392b"))
    add(text(cx0 + 100, 372, "AFTER", 15, "#c0392b"))
    add(text(cx0 + 100, 392, "YOURSELF", 15, "#c0392b"))
    add(rect(cx0, 300, 420, 260, "url(#sidelight2)"))

    # staff door with a window onto the bright shop floor
    dx = 1240
    add(rect(dx, 300, 200, 500, "#4b5a63"))
    add(rect(dx + 8, 308, 184, 492, "#5c6d77"))
    add(rect(dx + 50, 350, 100, 130, "#ffffff"))
    add(rect(dx + 50, 350, 100, 130, "url(#shopfloor)"))
    for k in range(3):
        add(rect(dx + 58 + k * 32, 400, 18, 80, r.choice(["#e74c3c", "#3498db", "#f1c40f"]), .55))
    add(rect(dx + 50, 350, 100, 130, "none", extra='stroke="#2b3237" stroke-width="5"'))
    add(rect(dx + 160, 560, 24, 10, "#c9ced2", rx=3))
    add(rect(dx + 40, 520, 120, 30, "#c0392b"))
    add(text(dx + 100, 541, "STAFF ONLY", 16, "#fff"))
    add(f'<ellipse cx="{dx+100}" cy="{420}" rx="120" ry="110" fill="#fff7d8" opacity=".18" filter="url(#b30)"/>')

    # floor: speckled vinyl tile in perspective
    add(rect(0, FLOOR, W, H - FLOOR, "#8b938c"))
    VP = (960, 420)
    for k in range(-14, 15):
        x = 960 + k * 150
        add(line(VP[0] + (x - VP[0]) * ((FLOOR - VP[1]) / (H - VP[1])), FLOOR, x, H, "#6f776f", 2, .6))
    for y in (830, 870, 920, 985, 1060):
        add(line(0, y, W, y, "#6f776f", 2, .6))
    for _ in range(500):
        add(f'<circle cx="{f(r.uniform(0, W))}" cy="{f(r.uniform(FLOOR, H))}" r="{f(r.uniform(.8, 2))}" fill="{r.choice(["#5d655e", "#b3bab3"])}" opacity=".5"/>')
    add(f'<ellipse cx="560" cy="{FLOOR+60}" rx="420" ry="50" fill="#f2fff8" opacity=".25" filter="url(#b30)"/>')
    add(f'<ellipse cx="1380" cy="{FLOOR+60}" rx="380" ry="46" fill="#f2fff8" opacity=".18" filter="url(#b30)"/>')

    # table and chairs in the middle
    add(f'<ellipse cx="960" cy="960" rx="300" ry="26" fill="#000" opacity=".3" filter="url(#b8)"/>')
    add(rect(700, 840, 520, 22, "#c8c2b4"))
    add(rect(700, 862, 520, 8, "#8e897e"))
    add(rect(740, 870, 14, 100, "#55595c"))
    add(rect(1166, 870, 14, 100, "#55595c"))
    for cxh in (650, 1270):   # plastic chairs
        add(f'<path d="M {cxh-50},{760} L {cxh+50},{760} L {cxh+46},{840} L {cxh-46},{840} Z" fill="#c25b3f"/>')
        add(rect(cxh - 58, 840, 116, 16, "#a84d34"))
        add(rect(cxh - 50, 856, 8, 110, "#3b3b3b"))
        add(rect(cxh + 42, 856, 8, 110, "#3b3b3b"))
    # stuff on the table: coffee cup, chip bag, phone
    add(f'<path d="M 880,800 L 910,800 L 906,840 L 884,840 Z" fill="#f4efe6"/><rect x="880" y="812" width="30" height="12" fill="#8a5a3a"/>')
    add(f'<path d="M 1000,812 L 1060,806 L 1066,840 L 996,842 Z" fill="#f1c232"/><path d="M 1000,812 L 1060,806" stroke="#c99a10" stroke-width="3"/>')
    add(rect(1100, 832, 50, 10, "#111", rx=3))
    add(rect(1102, 832, 46, 4, "#3a6ea5", .8, rx=2))

    # overall: cool cast + vignette
    add(f'<rect width="{W}" height="{H}" fill="#b8ffe8" opacity=".06"/>')
    add(f'<rect width="{W}" height="{H}" fill="url(#vig)"/>')

    defs = '''
<linearGradient id="wall" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a9b7ad"/><stop offset="1" stop-color="#93a097"/></linearGradient>
<linearGradient id="wallshade" x1="0" y1="0" x2="0" y2="1"><stop offset=".3" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#0b120e" stop-opacity=".35"/></linearGradient>
<linearGradient id="glass" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffffff" stop-opacity=".18"/><stop offset=".35" stop-color="#ffffff" stop-opacity="0"/><stop offset=".55" stop-color="#ffffff" stop-opacity=".08"/><stop offset=".6" stop-color="#ffffff" stop-opacity="0"/></linearGradient>
<linearGradient id="sidelight" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#7fd3ff" stop-opacity=".15"/><stop offset="1" stop-color="#000" stop-opacity=".18"/></linearGradient>
<linearGradient id="sidelight2" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".35"/></linearGradient>
<linearGradient id="shopfloor" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fffbe8"/><stop offset="1" stop-color="#d6e4ea"/></linearGradient>
<radialGradient id="vig" cx=".5" cy=".45" r=".8"><stop offset=".55" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".55"/></radialGradient>'''
    return svg("".join(o), defs)


# =====================================================================
# Back alley: loading dock, sodium lamp, wet asphalt
# =====================================================================
def alley():
    r = random.Random(9)
    o = []
    add = o.append
    GROUND = 760
    LAMP = (1190, 300)
    # sky strip over the roofline, faint city glow
    add(rect(0, 0, W, 200, "url(#sky)"))
    for _ in range(40):
        add(f'<circle cx="{f(r.uniform(0, W))}" cy="{f(r.uniform(0, 140))}" r="{f(r.uniform(.6, 1.6))}" fill="#fff" opacity="{f(r.uniform(.2, .7))}"/>')
    # power lines
    add('<path d="M 0,90 Q 960,150 1920,70" stroke="#05060a" stroke-width="3" fill="none"/><path d="M 0,120 Q 900,170 1920,110" stroke="#05060a" stroke-width="2" fill="none"/>')
    # brick wall
    add(rect(0, 150, W, GROUND - 150, "url(#brick)"))
    for row in range(int((GROUND - 150) / 22) + 1):
        y = 150 + row * 22
        add(line(0, y, W, y, "#1c0f0d", 2, .55))
        off = 0 if row % 2 else 30
        for x in range(-off, W, 60):
            add(line(x, y, x, y + 22, "#1c0f0d", 2, .45))
            if r.random() < .12:
                add(rect(x + 2, y + 2, 56, 18, r.choice(["#5a2a22", "#3d1d19", "#6b3428"]), .6))
    add(rect(0, 150, W, 16, "#22201f"))   # coping at the roof
    # water stains and grime running down
    for _ in range(14):
        x = r.uniform(0, W)
        add(rect(x, 166, r.uniform(8, 30), r.uniform(80, 400), "#0b0605", .25, extra='filter="url(#b4)"'))

    # loading dock: roll-up door with hazard stripes, raised platform, bumpers
    lx, lw = 60, 520
    add(rect(lx - 20, 260, lw + 40, 420, "#2b2a2c"))
    add(rect(lx, 280, lw, 380, "#56606a"))
    for k in range(19):
        add(line(lx, 290 + k * 20, lx + lw, 290 + k * 20, "#3a434b", 3))
        add(line(lx, 296 + k * 20, lx + lw, 296 + k * 20, "#7d8892", 1, .5))
    add(rect(lx + 220, 640, 80, 14, "#22272b"))
    for k in range(14):   # hazard stripes on the dock edge
        add(f'<path d="M {lx-20+k*42},{680} l 22,0 l 20,28 l -22,0 Z" fill="#f1c232"/>')
    add(rect(lx - 20, 680, lw + 40, 28, "#111", .35))
    add(rect(lx - 20, 708, lw + 40, 52, "#3a3a3a"))
    for bx in (lx + 40, lx + lw - 80):
        add(rect(bx, 690, 40, 60, "#111", rx=4))
    add(text(lx + lw / 2, 250, "RECEIVING  -  DOCK 2", 26, "#e8e2d0", 700))
    add(rect(lx + lw / 2 - 160, 226, 320, 34, "none", extra='stroke="#e8e2d0" stroke-width="2" opacity=".6"'))

    # back door with lit bulb and sign, next to the lamp
    dx = 820
    add(f'<ellipse cx="{dx+90}" cy="{300}" rx="160" ry="120" fill="#ffcf8a" opacity=".25" filter="url(#b30)"/>')
    add(rect(dx - 10, 330, 200, 430, "#1a1a1c"))
    add(rect(dx, 340, 180, 420, "#4a5558"))
    add(rect(dx + 8, 348, 164, 404, "#56635f"))
    add(rect(dx + 140, 540, 30, 12, "#c9ced2", rx=4))
    add(rect(dx + 30, 380, 120, 70, "#e9e5da"))
    add(text(dx + 90, 408, "EMPLOYEES", 17, "#a11"))
    add(text(dx + 90, 432, "ONLY", 17, "#a11"))
    add(rect(dx + 70, 300, 40, 24, "#333", rx=4))
    add(f'<circle cx="{dx+90}" cy="{318}" r="10" fill="#fff2c4"/>')
    # a brick propping the door open a crack
    add(rect(dx + 150, 740, 46, 22, "#7a3a2a", rx=2))
    add(rect(dx + 180, 344, 6, 414, "#ffd9a0", .55, extra='filter="url(#b2)"'))

    # conduit, electrical box and AC unit
    add(rect(700, 160, 10, 600, "#2e3236"))
    add(rect(640, 420, 80, 100, "#5d6468", rx=4))
    add(f'<path d="M 650,440 l 20,0 l -8,16 l 12,0 l -22,28 l 6,-20 l -10,0 Z" fill="#f1c232"/>')
    add(rect(1500, 240, 220, 150, "#6c7378", rx=6))
    for k in range(10):
        add(line(1520, 256 + k * 12, 1700, 256 + k * 12, "#3e4448", 3))
    add(f'<path d="M 1610,390 C 1610,460 1580,520 1590,760" stroke="#1b1d1f" stroke-width="6" fill="none"/>')
    # faded graffiti tag
    add(text(1350, 520, "N8 OWLZ", 70, "#2f7a8a", 900, op=.35, extra='font-style="italic" transform="rotate(-6 1350 520)"'))

    # sodium lamp on a wall arm
    lx2, ly2 = LAMP
    add(f'<path d="M {lx2+90},{ly2-40} L {lx2+90},{ly2-10} L {lx2},{ly2-10}" stroke="#1a1a1a" stroke-width="8" fill="none"/>')
    add(f'<path d="M {lx2-40},{ly2-10} L {lx2+40},{ly2-10} L {lx2+26},{ly2+14} L {lx2-26},{ly2+14} Z" fill="#222"/>')
    add(f'<ellipse cx="{lx2}" cy="{ly2+16}" rx="24" ry="7" fill="#fff0c8"/>')
    add(f'<path d="M {lx2-24},{ly2+16} L {lx2-420},{GROUND+200} L {lx2+420},{GROUND+200} L {lx2+24},{ly2+16} Z" fill="url(#cone)"/>')
    add(f'<ellipse cx="{lx2}" cy="{ly2+20}" rx="320" ry="260" fill="#ff9a3c" opacity=".30" filter="url(#b60)"/>')
    add(f'<ellipse cx="{lx2}" cy="{ly2+18}" rx="60" ry="30" fill="#ffd27a" opacity=".9" filter="url(#b16)"/>')
    for _ in range(10):  # moths
        a = r.uniform(0, 6.28)
        add(f'<circle cx="{f(lx2 + 60*math_cos(a))}" cy="{f(ly2 + 40 + 40*math_sin(a))}" r="2" fill="#2a1a0a" opacity=".8"/>')

    # dumpster at the right edge
    ux = 1640
    add(rect(ux, 540, 300, 220, "#24523e", rx=6))
    add(f'<path d="M {ux-10},540 L {ux+310},540 L {ux+300},500 L {ux},510 Z" fill="#1b3f30"/>')
    for k in range(5):
        add(rect(ux + 20 + k * 56, 570, 36, 170, "#1f4636", rx=3))
    add(rect(ux + 30, 590, 120, 40, "#e7e3d5", .85))
    add(text(ux + 90, 617, "NO DUMPING", 15, "#222"))
    add(f'<path d="M {ux+60},500 l 40,-30 l 30,8 l -20,26 Z" fill="#a77b4e"/>')    # cardboard sticking out
    # stacked pallets and flattened boxes by the dock
    for k in range(4):
        y = 740 - k * 22
        add(rect(600, y, 180, 12, "#9a7650"))
        for j in range(5):
            add(rect(604 + j * 36, y + 12, 26, 10, "#7e5f3e"))
    add(f'<path d="M 470,760 L 640,700 L 660,760 Z" fill="#b08a5a"/>')

    # wet asphalt: lamp reflection, puddles, a painted line
    add(rect(0, GROUND, W, H - GROUND, "url(#asphalt)"))
    add(f'<ellipse cx="{lx2}" cy="{GROUND+150}" rx="90" ry="240" fill="#ffb25c" opacity=".35" filter="url(#b30)"/>')
    add(f'<ellipse cx="{lx2}" cy="{GROUND+120}" rx="420" ry="90" fill="#ff9a3c" opacity=".22" filter="url(#b30)"/>')
    for px, py, rw, rh in ((1050, 960, 260, 30), (420, 900, 200, 22), (1500, 880, 180, 18)):
        add(f'<ellipse cx="{px}" cy="{py}" rx="{rw}" ry="{rh}" fill="#2a2f3e" opacity=".55"/>')
        add(f'<ellipse cx="{px}" cy="{py}" rx="{rw}" ry="{rh}" fill="none" stroke="#6a7088" stroke-width="1.5" opacity=".35"/>')
        add(f'<ellipse cx="{px + (lx2-px)*.1}" cy="{py-4}" rx="{rw*.5}" ry="{rh*.35}" fill="#ffb25c" opacity=".35" filter="url(#b4)"/>')
    add(f'<path d="M 200,1080 L 520,{GROUND}" stroke="#d9c58a" stroke-width="10" opacity=".35"/>')
    for _ in range(900):
        add(f'<circle cx="{f(r.uniform(0, W))}" cy="{f(r.uniform(GROUND, H))}" r="{f(r.uniform(.5, 1.6))}" fill="{r.choice(["#2a2b30", "#5b5c63"])}" opacity=".5"/>')
    add(f'<rect y="{GROUND}" width="{W}" height="40" fill="#000" opacity=".35" filter="url(#b8)"/>')

    # cold fill from the left, warm lamp from the right, vignette
    add(f'<rect width="{W}" height="{H}" fill="url(#cool)"/>')
    add(f'<rect width="{W}" height="{H}" fill="url(#vig)"/>')

    defs = f'''
<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#05070f"/><stop offset="1" stop-color="#1a1d33"/></linearGradient>
<linearGradient id="brick" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3a1e19"/><stop offset="1" stop-color="#4a2a22"/></linearGradient>
<linearGradient id="asphalt" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1b1c21"/><stop offset="1" stop-color="#0c0d11"/></linearGradient>
<linearGradient id="cone" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffb35c" stop-opacity=".35"/><stop offset="1" stop-color="#ffb35c" stop-opacity="0"/></linearGradient>
<linearGradient id="cool" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#0a1440" stop-opacity=".55"/><stop offset=".5" stop-color="#0a1440" stop-opacity=".15"/><stop offset=".62" stop-color="#ff9a3c" stop-opacity=".06"/><stop offset="1" stop-color="#0a1440" stop-opacity=".35"/></linearGradient>
<radialGradient id="vig" cx="{LAMP[0]/W:.2f}" cy=".4" r=".9"><stop offset=".4" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".7"/></radialGradient>'''
    return svg("".join(o), defs)


def math_cos(a):
    import math
    return math.cos(a)


def math_sin(a):
    import math
    return math.sin(a)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "out"
    os.makedirs(out, exist_ok=True)
    for name, fn in (("breakroom", breakroom), ("alley", alley)):
        with open(os.path.join(out, name + ".svg"), "w") as fh:
            fh.write(fn())
    print("wrote breakroom.svg and alley.svg to", out)


if __name__ == "__main__":
    main()
