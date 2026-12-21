r"""Draws the two 2D outfit sheets as SVG over the flat-shaded bodies from render_base.py.
Run: python draw_outfits.py <folder with base_*.png>   writes kaito.html and ren.html there (open in a browser, 2800x1800).
Garment units are millimetres: x from the body centre (+ = viewer's right), y = 1850 - height."""
import sys, os, math
OUT = sys.argv[1]
INK = "#17131c"

# ---------------------------------------------------------------- path helpers
def path(pts, closed=True):
    """smooth curve through the points; a point with a third value is a sharp corner"""
    n = len(pts); d = f"M{pts[0][0]:.1f},{pts[0][1]:.1f}"
    for i in range(n if closed else n - 1):
        p0, p1, p2, p3 = pts[(i - 1) % n], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        if not closed and i == 0: p0 = p1
        if not closed and i == n - 2: p3 = p2
        k = .17
        a = p1[:2] if len(p1) > 2 else (p1[0] + (p2[0] - p0[0]) * k, p1[1] + (p2[1] - p0[1]) * k)
        b = p2[:2] if len(p2) > 2 else (p2[0] - (p3[0] - p1[0]) * k, p2[1] - (p3[1] - p1[1]) * k)
        d += f"C{a[0]:.1f},{a[1]:.1f} {b[0]:.1f},{b[1]:.1f} {p2[0]:.1f},{p2[1]:.1f}"
    return d + ("Z" if closed else "")
def neg(pts): return [(-p[0], *p[1:]) for p in pts]
def mir(pts): return neg(pts)[::-1]
def shp(d, fill, stroke=INK, w=3.4, extra=""):
    return f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round" {extra}/>'
def line(pts, col=INK, w=2, extra=""): return shp(path(pts, False), "none", col, w, extra)
STITCH = 'stroke-dasharray="7 5"'
def fold(x0, y0, cx, cy, x1, y1, w=5, col="#1b1430", o=.55):
    """a crease: thick in the middle, thin at the ends"""
    return f'<path d="M{x0},{y0}Q{cx},{cy} {x1},{y1}Q{cx + w},{cy + abs(w) * .6} {x0},{y0}Z" fill="{col}" opacity="{o}"/>'
def dark(pts, o=.26, col="#1c1440"): return f'<path d="{path(pts)}" fill="{col}" opacity="{o}"/>'
_id = [0]
def cloth(outline, fill, inner="", w=4.2):
    """filled shape with everything in `inner` kept inside it, then the ink outline"""
    _id[0] += 1; c = f"c{_id[0]}"; d = path(outline)
    return f'<clipPath id="{c}"><path d="{d}"/></clipPath><path d="{d}" fill="{fill}"/><g clip-path="url(#{c})">{inner}</g>' + shp(d, "none", w=w)
def flip(g): return f'<g transform="scale(-1,1)">{g}</g>'
def ribbon(pts, w0, w1, fill, inner=""):
    """a cloth tail along a centre line"""
    L, R_ = [], []; n = len(pts)
    for i, p in enumerate(pts):
        a, b = pts[max(0, i - 1)], pts[min(n - 1, i + 1)]; l = math.hypot(b[0] - a[0], b[1] - a[1]) or 1
        nx, ny = -(b[1] - a[1]) / l, (b[0] - a[0]) / l; w = (w0 + (w1 - w0) * i / (n - 1)) / 2
        L.append((p[0] + nx * w, p[1] + ny * w)); R_.append((p[0] - nx * w, p[1] - ny * w))
    for s in (L, R_):
        s[0] = (*s[0], 1); s[-1] = (*s[-1], 1)
    return cloth(L + R_[::-1], fill, inner, 3.4)
def folds(rows, m, w, col="#1b1430", o=.55):
    return "".join(fold(f[0] * m, f[1], f[2] * m, f[3], f[4] * m, f[5], w * m, col, o) for f in rows)

# ---------------------------------------------------------------- motifs
def wave_edge(x0, x1, y, s):
    """a row of breaking waves, closed downwards"""
    d = f"M{x0},{y + 400}L{x0},{y}"; x = x0
    while x < x1:
        d += (f"C{x + .30 * s},{y - .05 * s} {x + .42 * s},{y - .62 * s} {x + .86 * s},{y - .60 * s}"
              f"C{x + 1.12 * s},{y - .58 * s} {x + 1.14 * s},{y - .26 * s} {x + .92 * s},{y - .24 * s}"
              f"C{x + 1.0 * s},{y - .36 * s} {x + .84 * s},{y - .46 * s} {x + .74 * s},{y - .32 * s}"
              f"C{x + .66 * s},{y - .16 * s} {x + .80 * s},{y} {x + s},{y}")
        x += s
    return d + f"L{x},{y + 400}Z"
def waves(x0, x1, y, s, c1, c2, foam):
    return (f'<path d="{wave_edge(x0 - s * .45, x1, y - s * .30, s)}" fill="{c2}" opacity=".75"/>'
            f'<path d="{wave_edge(x0, x1, y, s)}" fill="{c1}" stroke="{foam}" stroke-width="3.2"/>'
            f'<path d="{wave_edge(x0, x1, y + s * .55, s)}" fill="url(#scales)" stroke="{foam}" stroke-width="2" opacity=".9"/>')
def flames(x0, x1, y, h):
    """tongues of flame rising from y"""
    def row(k, amp, n):
        d = f"M{x0 - 20},{y + 300}L{x0 - 20},{y}"; w = (x1 - x0 + 40) / n
        for i in range(n):
            x = x0 - 20 + i * w; hh = amp * (.62 + .38 * math.sin(i * 2.4 + k))
            d += (f"C{x + .05 * w},{y - .45 * hh} {x + .75 * w},{y - .50 * hh} {x + .52 * w},{y - hh}"
                  f"C{x + 1.05 * w},{y - .72 * hh} {x + 1.12 * w},{y - .30 * hh} {x + w},{y - .08 * hh}")
        return d + f"L{x1 + 20},{y + 300}Z"
    return f'<path d="{row(0, h, 4)}" fill="#a81c1a"/><path d="{row(1.3, h * .72, 5)}" fill="#dd5a1c"/><path d="{row(2.6, h * .44, 6)}" fill="#f2b544"/>'
def crest_wave(x, y, r, col, bg="none"):
    return (f'<g transform="translate({x},{y}) scale({r / 100})"><circle r="96" fill="{bg}" stroke="{col}" stroke-width="9"/>'
            f'<path d="M-82,34C-52,30 -46,-46 14,-50C58,-52 66,-6 34,0C46,-18 22,-30 10,-10C0,10 24,34 82,30C70,62 40,84 0,84C-40,84 -70,64 -82,34Z" fill="{col}"/>'
            f'<path d="M-50,48C-20,58 20,58 52,48M-36,66C-12,73 14,73 36,66" stroke="{bg if bg != "none" else "#ece6d8"}" stroke-width="7" fill="none" stroke-linecap="round"/></g>')
def crest_flame(x, y, r, col, bg="none", core="#f2b544"):
    return (f'<g transform="translate({x},{y}) scale({r / 100})"><circle r="96" fill="{bg}" stroke="{col}" stroke-width="9"/>'
            f'<path d="M0,74C-46,74 -62,40 -52,8C-44,-14 -28,-18 -30,-46C-12,-40 -8,-22 -10,-8C6,-22 14,-46 2,-78C38,-56 62,-16 54,24C50,54 30,74 0,74Z" fill="{col}"/>'
            f'<path d="M2,64C-20,64 -30,44 -20,24C-14,12 -4,8 -2,-8C16,4 30,22 26,42C22,56 14,64 2,64Z" fill="{core}"/></g>')

# ================================================================ KAITO
K = dict(ivory="#ece6d8", navy="#1f2d5c", deep="#141d3f", sea="#3f6fae", foam="#dfeaf2", cord="#7fb4dc", tape="#d9d2c1")
SLEEVE = [(110, 350), (180, 383), (264, 430), (322, 520), (386, 642, 1), (234, 734, 1), (197, 652, 1)]
SIDE = [(188, 710), (174, 800), (170, 872), (194, 960), (210, 1052, 1)]
def k_shade():
    s = dark([(110, 700), (200, 640), (240, 760), (230, 1080), (120, 1080), (140, 900)])
    s += dark([(236, 735), (300, 660), (386, 642), (330, 560), (290, 600), (215, 640)], .22) + dark([(-236, 735), (-250, 690), (-215, 640), (-196, 655)], .25)
    rows = ((200, 640, 232, 610, 276, 600), (204, 652, 250, 650, 300, 640), (200, 640, 178, 600, 176, 560), (190, 700, 150, 716, 108, 700),
            (176, 800, 140, 822, 92, 812), (172, 846, 128, 840, 100, 852), (330, 560, 318, 612, 336, 660))
    for m in (1, -1):
        s += folds(rows, m, 6) + folds([(x, 905, x + 8, 960, x + 12, 1020) for x in (60, 104, 150)], m, 5)
    return s
def k_cuffs():
    g = ""
    for m in (1, -1):
        g += cloth([(m * 392, 632, 1), (m * 226, 734, 1), (m * 240, 760, 1), (m * 404, 660, 1)], K["navy"], line([(m * 232, 746), (m * 398, 646)], K["cord"], 2.4, STITCH), 3.6)
    return g
def k_jacket(back):
    hem = waves(-230, 240, 1046, 46, K["navy"], K["sea"], K["foam"]); st = lambda p: line(p, K["cord"], 2.2, STITCH)
    if back:
        o = [(-64, 326, 1), *neg(SLEEVE + SIDE), (0, 1066), *(SLEEVE + SIDE)[::-1], (64, 326, 1), (0, 340)]
        s = k_shade() + fold(0, 420, 8, 640, 0, 850, 4, o=.35) + hem + crest_wave(0, 560, 104, K["navy"], K["ivory"])
        collar = [(-74, 318, 1), (-40, 338), (0, 344), (40, 338), (74, 318, 1), (82, 352, 1), (40, 376), (0, 382), (-40, 376), (-82, 352, 1)]
        return cloth(o, K["ivory"], s) + cloth(collar, K["navy"], st([(-76, 338), (0, 364), (76, 338)])) + k_cuffs()
    under = [(-66, 322, 1), *neg(SLEEVE + SIDE), (0, 1064), (70, 1062, 1), (40, 800), (0, 570, 1), (-36, 450)]
    top = [(66, 322, 1), *SLEEVE, *SIDE, (60, 1068), (-74, 1068, 1), (-92, 980), (-132, 872, 1), (-96, 800), (-20, 610), (32, 470)]
    lu = [(-70, 316, 1), (-40, 450), (4, 575, 1), (-22, 640, 1), (-82, 470), (-116, 344, 1)]
    lt = [(70, 316, 1), (34, 470), (-20, 610), (-98, 800), (-134, 874, 1), (-92, 882, 1), (-54, 806), (26, 628), (82, 480), (116, 344, 1)]
    g = cloth(under, K["ivory"], k_shade() + hem) + cloth(lu, K["navy"], st([(-92, 334), (-62, 460), (-14, 600)]))
    g += cloth(top, K["ivory"], k_shade() + hem + dark([(-60, 760), (20, 640), (60, 700), (-40, 880)], .14))
    g += cloth(lt, K["navy"], st([(94, 334), (58, 474), (4, 620), (-76, 804), (-112, 876)]))
    return g + crest_wave(130, 520, 31, K["navy"]) + k_cuffs()
LEG = [(176, 890), (224, 1040), (250, 1190), (252, 1340), (266, 1480), (282, 1600), (276, 1652, 1), (182, 1668), (94, 1656, 1), (84, 1560), (60, 1420), (34, 1290), (12, 1160)]
def k_trousers(back):
    o = [(-176, 880, 1), (176, 880, 1), *LEG[1:], (0, 1092, 1), *mir(LEG[1:])]; s = ""
    rows = ((10, 1100, 70, 1120, 140, 1100), (14, 1130, 80, 1170, 150, 1180), (20, 1190, 80, 1240, 132, 1260), (248, 1300, 190, 1330, 120, 1318), (252, 1360, 196, 1376, 110, 1400),
            (258, 1440, 220, 1470, 160, 1480), (70, 1440, 120, 1470, 190, 1450), (210, 960, 196, 1040, 214, 1130), (120, 930, 128, 1010, 118, 1080))
    for m in (1, -1):
        s += dark([(m * a, b) for a, b in ((190, 900), (256, 1040), (300, 1400), (300, 1700), (220, 1700), (222, 1480), (206, 1300), (200, 1100))], .24 if m > 0 else .10)
        s += dark([(m * a, b) for a, b in ((0, 1080), (60, 1130), (84, 1300), (112, 1480), (118, 1680), (60, 1680), (30, 1300))], .20 if m < 0 else .30)
        s += folds(rows, m, 7)
    s += waves(-300, 300, 1560, 74, K["navy"], K["sea"], K["foam"])
    for m in (1, -1):
        s += line([(m * 210, 880), (m * 236, 1100), (m * 244, 1340), (m * 262, 1660)], INK, 1.8, 'opacity=".5"')
    if back: s += line([(0, 880), (0, 1095)], INK, 2.4, 'opacity=".6"')
    return cloth(o, K["ivory"], s)
def wraps(rows, col, inkc, step=22, tilt=16):
    g = ""
    for m in (1, -1):
        o = [(m * a, y) for y, a, b in rows] + [(m * b, y) for y, a, b in reversed(rows)]
        for i in (0, len(rows) - 1, len(rows), -1): o[i] = (*o[i][:2], 1)
        s = dark([(m * b - (18 if m > 0 else -8), y) for y, a, b in rows] + [(m * b + m * 30, y) for y, a, b in reversed(rows)], .28)
        y = rows[0][0] - 20
        while y < rows[-1][0] + 40:
            s += f'<path d="M{m * 60},{y + tilt}L{m * 260},{y - tilt}" stroke="{inkc}" stroke-width="2.4" opacity=".75"/>'; y += step
        g += cloth(o, col, s, 3.6)
    return g
def k_feet(back): return wraps([(1630, 114, 214), (1690, 130, 211), (1740, 134, 213), (1784, 140, 228), (1806, 143, 238)], K["tape"], "#5b5468")
def k_belt(back):
    s = "".join(line([(-190, y), (0, y + 16), (190, y)], K["sea"], 2.6) for y in (868, 890)) + dark([(90, 840), (200, 840), (200, 930), (120, 930)], .4)
    g = cloth([(-180, 850, 1), (0, 864), (180, 850, 1), (184, 906, 1), (0, 922), (-184, 906, 1)], K["navy"], s)
    if back: return g
    bar = lambda x, y: f'<path d="M{x - 40},{y}h80M{x - 40},{y + 16}h80" stroke="{K["ivory"]}" stroke-width="7"/>'
    g += ribbon([(-4, 900), (-34, 980), (-48, 1080), (-44, 1190)], 40, 46, K["navy"], bar(-46, 1150) + fold(-20, 930, -46, 1040, -52, 1130, 5, o=.8))
    g += ribbon([(12, 900), (40, 970), (62, 1060), (76, 1150)], 40, 46, K["navy"], f'<g transform="rotate(-10 72 1110)">{bar(72, 1106)}</g>' + fold(20, 930, 52, 1020, 66, 1090, 5, o=.8))
    knot = [(-40, 858), (0, 846), (42, 860), (48, 890), (34, 920), (0, 930), (-34, 918), (-46, 888)]
    return g + cloth(knot, K["navy"], fold(-36, 870, 0, 890, 34, 914, 8, o=.9) + line([(-38, 910), (0, 884), (38, 866)], K["sea"], 3))
def k_glove():
    o = [(458, 848, 1), (478, 906), (492, 958), (500, 1000), (502, 1046, 1), (478, 1052), (452, 1048, 1), (450, 1012), (440, 1008, 1), (421, 1002, 1), (417, 972), (420, 942), (396, 888, 1)]
    s = dark([(470, 840), (520, 900), (520, 1060), (484, 1060), (486, 980)], .4) + "".join(line([(380, y + 26), (510, y - 34)], K["ivory"], 9) for y in (892, 912, 932))
    s += cloth([(456, 1008), (478, 998), (506, 1004), (508, 1050), (480, 1056), (454, 1050)], K["sea"], "", 2.4) + line([(456, 1026), (504, 1022)], K["deep"], 2)
    return cloth(o, K["navy"], s, 3.8)
def k_band(back):
    if back:
        t1, t2 = [(6, 178), (70, 236), (136, 226), (226, 262), (300, 250)], [(8, 182), (58, 270), (120, 312), (180, 316), (252, 372)]
        g = cloth([(-86, 146, 1), (0, 160), (86, 146, 1), (86, 178, 1), (0, 194), (-86, 178, 1)], K["navy"], line([(-90, 162), (0, 177), (90, 162)], K["sea"], 2.4))
        g += ribbon(t1, 34, 42, K["navy"], line(t1, K["sea"], 2.6)) + ribbon(t2, 34, 42, K["navy"], line(t2, K["sea"], 2.6))
        return g + cloth([(-22, 160), (0, 152), (22, 160), (26, 180), (18, 196), (0, 202), (-18, 196), (-26, 180)], K["navy"], fold(-18, 170, 0, 184, 18, 192, 6, o=.9), 3.4)
    o = [(-70, 146, 1), (-40, 152), (0, 155), (40, 152), (70, 146, 1), (69, 172, 1), (40, 180), (0, 184), (-40, 180), (-69, 172, 1)]
    return cloth(o, K["navy"], line([(-74, 159), (0, 169), (74, 159)], K["sea"], 2.4) + dark([(34, 140), (80, 140), (80, 190), (44, 190)], .35)) + crest_wave(0, 168, 11, K["ivory"])
def k_tails():
    a, b = [(50, 200), (120, 236), (196, 214), (286, 246)], [(48, 210), (112, 270), (186, 272), (258, 322)]
    return ribbon(a, 30, 40, K["navy"], line(a, K["sea"], 2.6)) + ribbon(b, 30, 40, K["deep"], line(b, K["sea"], 2.6))

# ================================================================ REN
R = dict(red="#a3201f", dred="#6d1216", coal="#26232b", black="#15131a", gold="#d9a13c", ember="#dd5a1c", leather="#1d1a21")
V = [(120, 348), (212, 390, 1), (190, 470), (184, 560), (201, 628, 1), (186, 720), (170, 820), (168, 884), (196, 980), (228, 1120), (246, 1262, 1)]
def r_shade():
    s = dark([(100, 680), (210, 610), (230, 760), (270, 1290), (150, 1290), (150, 960), (120, 860)], .30) + dark([(150, 400), (220, 390), (210, 620), (170, 600)], .20)
    rows = ((196, 640, 150, 664, 96, 650), (188, 690, 140, 720, 90, 716), (178, 780, 130, 800, 84, 792), (170, 840, 128, 836, 80, 848),
            (186, 470, 150, 500, 130, 560), (150, 910, 170, 1050, 190, 1200), (100, 910, 116, 1040, 126, 1180))
    return s + "".join(folds(rows, m, 7, "#2a0508", .6) for m in (1, -1))
def flame_hem(m, h):
    d = f"M{m * 0},1330L{m * 0},1290"; x = 0
    while x < 270:
        d += (f"C{m * (x + 4)},{1288 - h * .5} {m * (x + 30)},{1284 - h * .5} {m * (x + 20)},{1282 - h}"
              f"C{m * (x + 46)},{1278 - h * .7} {m * (x + 50)},{1278 - h * .2} {m * (x + 44)},1274"); x += 44
    return d + f"L{m * 290},1330Z"
def r_hem(m): return f'<path d="{flame_hem(m, 74)}" fill="{R["black"]}"/><path d="{flame_hem(m, 38)}" fill="{R["gold"]}"/>'
def r_jacket(back):
    def bind(m):
        return line([(m * 214, 388), (m * 192, 470), (m * 186, 560), (m * 203, 630)], R["black"], 34) + line([(m * 197, 380), (m * 173, 470), (m * 167, 560), (m * 184, 640)], R["gold"], 3)
    if back:
        half = [(0, 330, 1), (62, 322, 1), *V, (110, 1300), (14, 1296, 1), (8, 1100), (0, 960, 1)]; g = ""
        for m in (-1, 1):
            g += cloth([(m * p[0], *p[1:]) for p in half], R["red"], r_shade() + bind(m) + r_hem(m) + line([(m * 14, 1300), (m * 8, 1100), (0, 950)], R["gold"], 8))
        g += f'<path d="M0,372V940" stroke="{R["red"]}" stroke-width="9"/>' + crest_flame(0, 560, 104, R["gold"], R["black"], R["red"])
        return g + cloth([(-70, 296, 1), (0, 316), (70, 296, 1), (78, 342, 1), (0, 366), (-78, 342, 1)], R["black"], line([(-76, 332), (0, 355), (76, 332)], R["gold"], 3))
    under = [(-60, 326, 1), *neg(V), (-160, 1300), (-84, 1300, 1), (-56, 1100), (-30, 900, 1), (60, 860, 1), (40, 420, 1), (0, 392, 1)]
    top = [(60, 326, 1), *V, (160, 1300), (84, 1300, 1), (56, 1100), (30, 905, 1), (-140, 890, 1), (-138, 760), (-126, 620), (-88, 500), (-30, 420), (2, 392, 1)]
    g = cloth(under, R["red"], r_shade() + bind(-1) + r_hem(-1) + line([(-84, 1300), (-56, 1100), (-30, 900)], R["gold"], 8))
    edge = [(4, 386), (-30, 420), (-88, 500), (-126, 620), (-138, 760), (-140, 892)]
    g += cloth(top, R["red"], r_shade() + bind(1) + r_hem(1) + line([(84, 1300), (56, 1100), (30, 905)], R["gold"], 8) + line(edge, R["black"], 40)
               + line([(26, 404), (-14, 434), (-70, 510), (-106, 624), (-117, 760), (-119, 892)], R["gold"], 3))
    for x, y, a in ((-62, 462, 38), (-116, 588, 18), (-136, 720, 4)):
        g += (f'<g transform="translate({x},{y}) rotate({a})"><path d="M-34,0h68" stroke="{INK}" stroke-width="15" stroke-linecap="round"/>'
              f'<path d="M-34,0h68" stroke="{R["gold"]}" stroke-width="9" stroke-linecap="round"/><circle r="10" fill="{R["gold"]}" stroke="{INK}" stroke-width="3"/></g>')
    col = [(70, 292, 1), (60, 330), (28, 356), (4, 362, 1), (2, 400, 1), (40, 392), (84, 352, 1)]; tr = [(78, 340), (44, 376), (4, 390)]
    g += cloth(neg(col), R["black"], line(neg(tr), R["gold"], 3)) + cloth(col, R["black"], line(tr, R["gold"], 3))
    return g + crest_flame(112, 512, 31, R["gold"], "none", R["gold"])
RL = [(176, 890), (218, 1040), (240, 1190), (240, 1320), (254, 1410), (252, 1478), (226, 1512, 1), (160, 1520), (94, 1512, 1), (76, 1440), (52, 1330), (30, 1230), (8, 1140)]
def r_trousers(back):
    o = [(-176, 880, 1), (176, 880, 1), *RL[1:], (0, 1088, 1), *mir(RL[1:])]; s = ""
    rows = ((8, 1100, 70, 1120, 140, 1096), (14, 1134, 80, 1170, 150, 1176), (24, 1200, 80, 1250, 130, 1262), (236, 1290, 180, 1318, 116, 1310),
            (240, 1350, 186, 1370, 104, 1386), (250, 1440, 200, 1466, 120, 1462), (200, 960, 188, 1040, 206, 1120))
    for m in (1, -1):
        s += dark([(m * a, b) for a, b in ((190, 900), (260, 1040), (280, 1540), (214, 1540), (212, 1300), (196, 1100))], .5 if m > 0 else .2, "#08060c")
        s += dark([(m * a, b) for a, b in ((0, 1080), (54, 1130), (80, 1300), (112, 1530), (50, 1530), (24, 1300))], .45, "#08060c")
        s += folds(rows, m, 7, "#000", .8) + folds([(a, b + 9, c, d + 9, e, f + 9) for a, b, c, d, e, f in rows], m, 3, "#6f6878", .55)
    s += flames(-262, -60, 1530, 330) if back else flames(60, 262, 1530, 330)
    if back: s += line([(0, 880), (0, 1090)], "#000", 2.6)
    return cloth(o, R["coal"], s)
def r_feet(back):
    g = wraps([(1500, 92, 224), (1540, 90, 227), (1590, 98, 223), (1640, 116, 216), (1690, 130, 212), (1740, 134, 213), (1770, 136, 219)], R["dred"], "#2b0508", 26, 12)
    for m in (1, -1):
        for y, a, b in ((1546, 86, 232), (1690, 126, 217)):
            g += cloth([(m * a, y + 6, 1), (m * b, y - 6, 1), (m * b, y + 20, 1), (m * a, y + 32, 1)], R["black"], line([(m * a, y + 19), (m * b, y + 7)], R["gold"], 2.4), 3)
    return g
def r_belt(back):
    s = dark([(80, 830), (200, 830), (200, 960), (110, 960)], .5, "#000") + line([(-190, 878), (0, 896), (190, 878)], R["gold"], 7)
    s += line([(-190, 850), (0, 866), (190, 850)], "#4a4552", 2.4) + line([(-190, 916), (0, 934), (190, 916)], "#4a4552", 2.4)
    g = cloth([(-178, 832, 1), (0, 848), (178, 832, 1), (186, 930, 1), (0, 948), (-186, 930, 1)], R["black"], s)
    if back: return g
    tail = [(128, 900), (138, 990), (128, 1090), (146, 1200)]
    g += ribbon(tail, 40, 54, R["black"], line(tail, R["gold"], 5) + f'<path d="M100,1176h100" stroke="{R["red"]}" stroke-width="13"/>')
    g += ribbon([(118, 900), (104, 970), (92, 1050)], 12, 12, R["gold"]) + "".join(line([(92 + k, 1052), (90 + k * 1.8, 1100)], R["gold"], 4) for k in (-6, -2, 2, 6))
    knot = [(92, 868), (124, 856), (156, 866), (162, 894), (150, 922), (122, 930), (96, 918), (88, 892)]
    return g + cloth(knot, R["black"], fold(96, 880, 124, 900, 154, 916, 8, "#5a5462", .8) + line([(92, 896), (124, 890), (160, 884)], R["gold"], 6))
def r_glove():
    o = [(424, 752, 1), (452, 812), (480, 896), (494, 958), (502, 1000), (504, 1046, 1), (478, 1052), (452, 1048, 1), (450, 1012), (440, 1008, 1), (420, 1002, 1), (416, 972), (420, 942), (390, 878), (334, 806, 1)]
    s = dark([(440, 740), (520, 860), (520, 1060), (486, 1060), (482, 960), (450, 860)], .5, "#000")
    for x0, y0, x1, y1 in ((340, 836, 460, 764), (368, 872, 480, 806), (396, 910, 494, 852)):
        s += line([(x0, y0), (x1, y1)], R["dred"], 15) + line([(x0, y0), (x1, y1)], R["gold"], 2.4)
    s += cloth([(454, 1004), (478, 992), (510, 1000), (512, 1052), (480, 1058), (452, 1052)], R["red"], line([(452, 1026), (512, 1022)], R["gold"], 2.6), 2.6)
    return cloth(o, R["leather"], s, 3.8)
def r_tie(back):
    if not back: return ""
    a, b = [(-6, 136), (-44, 178), (-64, 248), (-96, 318)], [(8, 136), (42, 188), (50, 258), (78, 342)]
    g = ribbon(a, 13, 17, R["red"], line(a, R["gold"], 2)) + ribbon(b, 13, 17, R["red"], line(b, R["gold"], 2))
    return g + cloth([(-24, 120), (0, 114), (24, 120), (26, 138), (0, 146), (-26, 138)], R["red"], line([(-28, 129), (28, 129)], R["gold"], 3), 3.2)
def r_arm(): return cloth([(-333, 606, 1), (-226, 660, 1), (-240, 690, 1), (-348, 634, 1)], R["black"], line([(-350, 616), (-222, 681)], R["gold"], 3.4), 3.4)

# ================================================================ single pieces, drawn larger
def glove_flat(main, pad, strap, lace, long, crest, palm):
    """fingerless glove with the fingers up, back of the hand or palm"""
    t = 560 if long else 420; skin = ""
    o = [(56, 120, 1), (52, 200), (62, 270), (78, 300), (70, 380), (48 if long else 66, t, 1), (150, t + 12), (252 if long else 234, t, 1), (230, 380), (222, 300), (236, 250), (276, 214), (306, 178, 1), (274, 140, 1), (242, 172), (246, 110, 1), (150, 92)]
    for x, y in ((58, 34), (105, 12), (152, 16), (199, 38)):
        skin += f'<rect x="{x}" y="{y}" width="44" height="{150 - y}" rx="21" fill="#c99373" stroke="{INK}" stroke-width="4"/>'
    skin += shp(path([(300, 184), (330, 150), (346, 112), (326, 100), (300, 122), (272, 146)]), "#c99373", w=4)
    s = dark([(200, 90), (330, 90), (330, t + 40), (190, t + 40), (214, 300)], .35, "#05040a") + "".join(line([(x, 96), (x, 128)], INK, 3) for x in (103, 150, 197))
    if palm: s += cloth([(84, 170), (150, 156), (214, 176), (206, 266), (150, 290), (92, 262)], pad, "", 3) + fold(90, 220, 150, 206, 206, 232, 8, o=.8)
    else: s += cloth([(60, 112), (150, 92), (242, 112), (240, 176), (150, 166), (62, 178)], pad, "".join(line([(x, 96), (x, 180)], INK, 3) for x in (103, 150, 197)) + line([(60, 168), (150, 156), (240, 166)], lace, 3), 3.4) + crest(150, 236, 34)
    for i in range(4 if long else 3):
        y = 312 + i * (62 if long else 34); r = [(30, y + 6), (150, y + 14), (270, y + 6)]
        s += line(r, strap, 24 if long else 19) + line(r, lace if long else INK, 2.6)
    return skin + cloth(o, main, s, 5)
def strip(main, edge, tailbar="", w=52):
    """belt or band laid out flat"""
    c = [(0, 0), (180, 8), (380, -4), (600, 4)]; return ribbon(c, w, w, main, line(c, edge, 3) + tailbar)
SCALES = (f'<pattern id="scales" width="28" height="14" patternUnits="userSpaceOnUse"><rect width="28" height="14" fill="{K["navy"]}"/>'
          + "".join(f'<circle cx="{x}" cy="{y}" r="{r}" fill="{K["navy"]}" stroke="{K["sea"]}" stroke-width="1.3"/>' for x, y in ((0, 14), (28, 14), (14, 21)) for r in (13, 9, 5)) + '</pattern>')

# ================================================================ sheets
SPEC = {
 "kaito": dict(name="KAITO", theme="Water", line="Calm, traditional karate fighter. Indigo waves rise from the hems.", bg="#e9e5dc", acc=K["navy"],
   order=[k_feet, k_trousers, k_jacket, k_belt], glove=k_glove, head=k_band, behind=k_tails, extra=lambda: "",
   parts=[("1", "Headband", "Navy, wave crest at the front, two long tails", "2 physics tails"), ("2", "Gi jacket", "Wrap front, elbow sleeves, navy lapel and cuffs", "skinned"),
          ("3", "Belt", "Navy, centre knot, ivory bars on the ends", "2 physics tails"), ("4", "Gloves", "Fingerless, blue knuckle pad, ivory wrist wrap", "skinned"),
          ("5", "Trousers", "Wide leg, wave pattern at the hem", "skinned"), ("6", "Ankle wraps", "Cotton tape, bare feet", "skinned")],
   pins=[((66, 164), (330, 120), "1"), ((-300, 520), (-455, 430), "2"), ((-52, 1100), (-400, 1120), "3"), ((478, 1030), (440, 1190), "4"), ((-262, 1400), (-420, 1400), "5"), ((216, 1730), (400, 1730), "6")],
   pal=[(K["ivory"], "Ivory cotton"), (K["navy"], "Indigo"), (K["sea"], "Sea blue"), (K["foam"], "Foam"), (K["tape"], "Raw tape")]),
 "ren": dict(name="REN", theme="Fire", line="Fast, aggressive fighter. Sleeveless coat with split tails.", bg="#e8e1da", acc=R["red"],
   order=[r_trousers, r_feet, r_jacket, r_belt], glove=r_glove, head=r_tie, behind=lambda: "", extra=r_arm,
   parts=[("1", "Hair cord", "Red and gold, tied round the ponytail", "moves with ponytail"), ("2", "Sleeveless coat", "Stand collar, side closing, gold toggles, split tails", "4 physics tails"),
          ("3", "Sash", "Wide black sash, gold cord, knot on the left hip", "1 physics tail"), ("4", "Gauntlets", "Fingerless leather to mid-forearm, red knuckle plate", "skinned"),
          ("5", "Trousers", "Black, gathered at the shin, flames on the left leg", "skinned"), ("6", "Shin wraps", "Dark red with two black straps, bare feet", "skinned"), ("7", "Arm band", "Black and gold, right arm only", "skinned")],
   pins=[((26, 130), (250, 60), "1b"), ((-140, 430), (-420, 380), "2"), ((146, 1150), (400, 1120), "3"), ((476, 860), (500, 700), "4"), ((-236, 1300), (-420, 1300), "5"), ((216, 1640), (400, 1660), "6"), ((-340, 640), (-478, 560), "7")],
   pal=[(R["red"], "Crimson"), (R["black"], "Black"), (R["coal"], "Charcoal"), (R["gold"], "Gold"), (R["ember"], "Ember")]),
}
W, H = 2800, 1800
def figure(who, back):
    p = SPEC[who]; img = f'<image href="base_{who}_{"back" if back else "front"}.png" x="-550" y="0" width="1100" height="1900"/>'
    g = ("" if back else p["behind"]()) + img + "".join(f(back) for f in p["order"]) + p["glove"]() + flip(p["glove"]()) + (flip(p["extra"]()) if back else p["extra"]()) + p["head"](back)
    for a, b, n in p["pins"]:
        if n.endswith("b") != back: continue
        g += (f'<path d="M{a[0]},{a[1]}L{b[0]},{b[1]}" stroke="{INK}" stroke-width="2.6"/><circle cx="{a[0]}" cy="{a[1]}" r="6" fill="{INK}"/>'
              f'<circle cx="{b[0]}" cy="{b[1]}" r="25" fill="{p["acc"]}" stroke="#fff" stroke-width="3"/><text x="{b[0]}" y="{b[1] + 10}" text-anchor="middle" font-size="29" font-weight="700" fill="#fff">{n[0]}</text>')
    return g
def T(x, y, s, size, w=400, c=INK, a="start", ex=""): return f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{w}" fill="{c}" text-anchor="{a}" {ex}>{s}</text>'
def put(x, y, s, b): return f'<g transform="translate({x},{y}) scale({s})">{b}</g>'
def sheet(who):
    p = SPEC[who]; ren = who == "ren"; A = p["order"]; X = 1890
    g = f'<rect width="{W}" height="{H}" fill="{p["bg"]}"/><rect x="1840" width="{W - 1840}" height="{H}" fill="#fbf9f5"/><rect width="18" height="{H}" fill="{p["acc"]}"/>'
    for x, b, t in ((480, False, "Front"), (1370, True, "Back")):
        g += f'<ellipse cx="{x}" cy="1693" rx="300" ry="24" fill="#000" opacity=".13"/>' + put(x, 215, .80, figure(who, b)) + T(x, 1765, t, 30, 600, a="middle")
    g += T(64, 128, p["name"], 104, 700, p["acc"], ex='letter-spacing="4"') + T(68, 176, p["theme"] + " outfit", 34, 600) + T(X, 84, p["line"], 26)
    def cell(x, y, w, h, t, body): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="{p["bg"]}"/>' + T(x + 18, y + 38, t, 25, 600) + body
    js, ts = (.34, .50) if ren else (.43, .43)
    g += cell(X, 116, 420, 420, "Coat" if ren else "Jacket", put(X + 210, 172 - 292 * js, js, A[2](False)))
    g += cell(X + 440, 116, 420, 420, "Trousers", put(X + 650, 178 - 880 * ts, ts, A[0 if ren else 1](False)))
    if ren: gl = lambda palm: glove_flat(R["leather"], R["red"], R["dred"], R["gold"], True, lambda x, y, r: crest_flame(x, y, r, R["gold"], "none", R["gold"]), palm)
    else: gl = lambda palm: glove_flat(K["navy"], K["sea"], K["ivory"], K["cord"], False, lambda x, y, r: crest_wave(x, y, r, K["cord"]), palm)
    gs = .48 if ren else .55
    g += cell(X, 556, 420, 350, "Gauntlets: back, palm" if ren else "Gloves: back, palm", put(X + 8, 612, gs, gl(False)) + put(X + 412, 612, gs, flip(gl(True))))
    x = X + 484
    if ren:
        b = T(x, 640, "Sash with gold cord", 21) + put(x, 680, .55, strip(R["black"], R["gold"], f'<path d="M560,-50v100" stroke="{R["red"]}" stroke-width="15"/>', 84)) + T(x, 748, "Shin wrap", 21) + put(x, 774, .55, strip(R["dred"], "#2b0508", "", 46))
        b += T(x, 834, "Hair cord", 21) + put(x, 860, .26, strip(R["red"], R["gold"], "", 40)) + T(x + 200, 834, "Arm band", 21) + put(x + 200, 862, .22, strip(R["black"], R["gold"], "", 110))
        g += cell(X + 440, 556, 420, 350, "Sash, wraps, cord", b)
    else:
        bar = "".join(f'<path d="M{q},-40v80" stroke="{K["ivory"]}" stroke-width="9"/>' for q in (24, 44, 556, 576))
        b = T(x, 640, "Headband", 21) + put(x, 666, .55, strip(K["navy"], K["sea"], "", 44) + crest_wave(300, 2, 17, K["ivory"])) + T(x, 734, "Belt", 21) + put(x, 764, .55, strip(K["navy"], K["sea"], bar, 60))
        g += cell(X + 440, 556, 420, 350, "Headband, belt, wraps", b + T(x, 832, "Ankle wrap", 21) + put(x, 858, .55, strip(K["tape"], "#8b8494", "", 34)))
    g += T(X, 966, "Pieces to model", 32, 700, p["acc"]); y = 1016; rh = 72 if ren else 82
    for n, t, d, ph in p["parts"]:
        g += f'<circle cx="{X + 22}" cy="{y + 8}" r="21" fill="{p["acc"]}"/>' + T(X + 22, y + 17, n, 25, 700, "#fff", "middle") + T(X + 62, y + 2, t, 26, 700) + T(X + 62, y + 32, d, 22, 400, "#4b4552") + T(X + 860, y + 2, ph, 22, 600, p["acc"], "end")
        y += rh; g += f'<path d="M{X + 62},{y - 28}H{X + 860}" stroke="#d8d1c6" stroke-width="1.5"/>'
    g += T(X, 1572, "Colours", 32, 700, p["acc"])
    for i, (c, t) in enumerate(p["pal"]):
        x = X + i * 174; g += f'<rect x="{x}" y="1592" width="158" height="92" rx="8" fill="{c}" stroke="#00000033" stroke-width="2"/>' + T(x, 1716, t, 22, 600) + T(x, 1742, c.upper(), 20, 400, "#5b5560")
    style = 'body{margin:0}svg{display:block}text{font-family:Bahnschrift,"Segoe UI",sans-serif}'
    return f'<!doctype html><meta charset="utf-8"><style>{style}</style><svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}"><defs>{SCALES}</defs>{g}</svg>'
for who in SPEC:
    with open(os.path.join(OUT, who + ".html"), "w", encoding="utf8") as f:
        f.write(sheet(who))
# repeating strip of Kaito's trouser waves for the cloth texture: 8 waves = 592 mm once round the leg, 240 mm up from the hem
strip_w = SCALES.replace('id="scales"', 'id="scales" patternTransform="scale(1.0068 1)"')
with open(os.path.join(OUT, "waves.html"), "w", encoding="utf8") as f:
    f.write(f'<!doctype html><style>body{{margin:0}}svg{{display:block}}</style><svg xmlns="http://www.w3.org/2000/svg" width="1776" height="720" viewBox="0 0 592 240">'
            f'<defs>{strip_w}</defs>{waves(-222, 814, 138, 74, K["navy"], K["sea"], K["foam"])}</svg>')
# Kaito's round wave crest alone, for the cloth textures
with open(os.path.join(OUT, "crest_wave.html"), "w", encoding="utf8") as f:
    f.write(f'<!doctype html><style>body{{margin:0}}svg{{display:block}}</style><svg xmlns="http://www.w3.org/2000/svg" width="768" height="768" viewBox="-102 -102 204 204">{crest_wave(0, 0, 100, K["navy"])}</svg>')
