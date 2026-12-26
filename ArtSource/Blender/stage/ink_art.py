"""Drawn pictures for the ink street: shop fronts, posters, wall patterns, the tram."""

from ink_kit import *

INK = "#17161c"
PAP = "#f4f0e6"
G1 = "#d9d5cb"
G2 = "#a9a59d"
G3 = "#6d6a66"
RED = "#d8161b"
_t = {}


def tf(k, s):
    return ImageFont.truetype(FONT[k], int(s))


def mk(key, w, h, fn, rough=0.8, seed=None):
    if key in MATS:
        return MATS[key]
    import zlib

    r = random.Random(zlib.crc32(key.encode()))
    return flat(key, "#fff", rough, 0, art(w, h, lambda im, d: fn(im, d, r)))


def pattern(kind):
    def f(im, d, r):
        W = H = 512
        if kind == "brick":
            d.rectangle((0, 0, W, H), fill="#e4e0d6")
            for y in range(8):
                for x in range(-1, 5):
                    a = x * 128 + (y % 2) * 64
                    c = r.choice(["#efebe1", "#e6e2d8", "#d8d4ca", "#efebe1", "#c4c0b7"])
                    d.rectangle((a + 3, y * 64 + 3, a + 125, y * 64 + 61), fill=c, outline=G3, width=3)
        if kind == "tile":
            d.rectangle((0, 0, W, H), fill=G3)
            for y in range(8):
                for x in range(8):
                    d.rectangle((x * 64 + 2, y * 64 + 2, x * 64 + 62, y * 64 + 62), fill=r.choice(["#f2eee4", "#ebe7dd", "#e2ded4", "#cfcbc1"]))
        if kind == "plank":
            d.rectangle((0, 0, W, H), fill="#d6d1c6")
            for x in range(0, W, 64):
                d.rectangle((x, 0, x + 61, H), fill=r.choice(["#ddd8cd", "#cfcabf", "#e6e1d6"]))
                d.line((x + 62, 0, x + 62, H), fill=INK, width=4)
                for q in range(5):
                    a = x + r.randint(8, 54)
                    y = r.randint(0, H)
                    d.line((a, y, a + r.randint(-3, 3), y + r.randint(60, 200)), fill=G2, width=2)
        if kind == "panel":
            d.rectangle((0, 0, W, H), fill="#eeeae0")
            d.rectangle((3, 3, W - 4, H - 4), outline=G3, width=4)
            for q in range(7):
                x = r.randint(20, W - 20)
                l = r.randint(40, 240)
                d.line((x, 4, x + r.randint(-4, 4), 4 + l), fill=G1, width=r.randint(3, 12))
            for x, y in ((30, 30), (W - 30, 30), (30, H - 30), (W - 30, H - 30)):
                d.ellipse((x - 6, y - 6, x + 6, y + 6), fill=G3)
        if kind == "ribs":
            d.rectangle((0, 0, W, H), fill="#dcd8ce")
            for y in range(0, H, 32):
                d.rectangle((0, y, W, y + 15), fill="#eeeae0")
                d.line((0, y + 16, W, y + 16), fill=G3, width=3)
        if kind == "pave":
            d.rectangle((0, 0, W, H), fill=G2)
            for y in range(4):
                for x in range(-1, 3):
                    a = x * 256 + (y % 2) * 128
                    d.rectangle((a + 3, y * 128 + 3, a + 253, y * 128 + 125), fill=r.choice(["#dedad0", "#d3cfc5", "#e6e2d8"]))
        if kind == "tact":
            d.rectangle((0, 0, W, H), fill="#cbc7bd")
            d.rectangle((2, 2, W - 3, H - 3), outline=G3, width=5)
            for x in range(4):
                for y in range(4):
                    d.ellipse((x * 128 + 30, y * 128 + 30, x * 128 + 98, y * 128 + 98), fill=PAP, outline=G3, width=5)
        if kind == "road":
            d.rectangle((0, 0, W, H), fill="#77746e")
            for q in range(900):
                x, y = r.randint(0, W), r.randint(0, H)
                s = r.randint(1, 3)
                d.ellipse((x, y, x + s, y + s), fill=r.choice(["#a19e97", "#76736e", "#5d5b57"]))
            for q in range(2):
                x, y = r.randint(0, W), r.randint(0, H)
                for s in range(9):
                    nx, ny = x + r.randint(-40, 40), y + r.randint(5, 40)
                    d.line((x, y, nx, ny), fill="#45433f", width=3)
                    x, y = nx, ny

    return mk("pt_" + kind, 512, 512, f)


def shopfront(kind, seed):
    """what you see through a shop window, 1024 x 768"""
    W, H = 1024, 768

    def shelf(d, y):
        d.rectangle((0, y, W, y + 12), fill=PAP, outline=INK, width=3)

    def f(im, d, r):
        d.rectangle((0, 0, W, H), fill="#c9c5bb")
        for x in range(60, W, 190):
            d.rectangle((x, 6, x + 120, 22), fill="#ffffff", outline=INK, width=3)
        if kind == "camera":
            for y in (190, 330, 470, 610):
                x = 14
                while x < W - 90:
                    w = r.randint(62, 104)
                    h = r.randint(46, 72)
                    b = r.choice([INK, INK, G3, PAP])
                    y0 = y - h
                    l = PAP if b != PAP else INK
                    d.rectangle((x + w * 0.3, y0 - 12, x + w * 0.62, y0 + 2), fill=b, outline=INK, width=3)
                    d.rounded_rectangle((x, y0, x + w, y), 7, fill=b, outline=INK, width=3)
                    cx, cy, q = x + w * 0.48, y0 + h * 0.55, h * 0.36
                    for k, c in ((1, PAP), (0.76, INK), (0.42, G2), (0.16, PAP)):
                        d.ellipse((cx - q * k, cy - q * k, cx + q * k, cy + q * k), fill=c, outline=INK, width=2)
                    if r.random() < 0.5:
                        d.rectangle((x + 8, y + 14, x + 52, y + 32), fill=RED if r.random() < 0.5 else PAP, outline=INK, width=2)
                    x += w + r.randint(8, 22)
                shelf(d, y)
        elif kind == "ramen":
            for i in range(11):
                x = 20 + i * 92
                t = r.choice(["味噌", "塩", "醤油", "餃子", "豚骨", "丼", "麦酒", "炒飯", "替玉"])
                d.rectangle((x, 34, x + 58, 210), fill=PAP, outline=INK, width=3)
                for k, c in enumerate(t):
                    d.text((x + 29, 75 + k * 58), c, font=tf("d", 44), fill=RED if i % 4 == 0 else INK, anchor="mm")
            for y in (330,):
                for i in range(12):
                    x = 18 + i * 84
                    h = r.randint(56, 84)
                    d.rounded_rectangle((x + 8, y - h + 18, x + 44, y), 6, fill=r.choice([INK, G3, PAP]), outline=INK, width=3)
                    d.rectangle((x + 19, y - h, x + 33, y - h + 20), fill=INK)
                shelf(d, y)
            d.ellipse((410, 366, 560, 520), fill=PAP, outline=INK, width=5)
            d.ellipse((440, 378, 530, 452), fill=G1, outline=INK, width=4)
            d.rectangle((430, 350, 540, 392), fill=PAP, outline=INK, width=4)
            d.polygon([(400, 500), (570, 500), (610, 620), (360, 620)], fill=PAP, outline=INK)  # cook
            for a, b in ((462, 412), (508, 412)):
                d.ellipse((a - 4, b - 4, a + 4, b + 4), fill=INK)
            for k in range(4):
                x = 110 + k * 250
                for s in range(3):
                    d.arc((x + s * 26, 430 + r.randint(0, 30), x + 40 + s * 26, 560), 200, 340, fill=G3, width=4)
            d.rectangle((0, 590, W, 640), fill=PAP, outline=INK, width=4)
            for k in range(6):
                x = 60 + k * 165
                d.pieslice((x, 520, x + 110, 650), 0, 180, fill=RED if k % 2 else PAP, outline=INK, width=4)
                d.ellipse((x, 572, x + 110, 598), fill=G1, outline=INK, width=4)
            for x in range(0, W, 64):
                d.rectangle((x, 640, x + 62, H), fill="#b5b1a8", outline=INK, width=3)
        elif kind == "books":
            for y in (170, 300, 430, 560, 690):
                x = 6
                while x < W - 20:
                    if r.random() < 0.16 and x < W - 120:
                        w = 78
                        h = 100
                        c = r.choice([PAP, G2, INK])
                        d.rectangle((x, y - h, x + w, y), fill=c, outline=INK, width=3)
                        k = PAP if c == INK else INK
                        d.ellipse((x + 18, y - 80, x + 60, y - 38), fill=G1 if c != G2 else PAP, outline=INK, width=3)
                        [d.polygon([(x + 20 + q * 10, y - 66), (x + 24 + q * 10, y - 92), (x + 32 + q * 10, y - 66)], fill=INK) for q in range(4)]
                        d.rectangle((x + 8, y - 28, x + w - 8, y - 10), fill=RED if r.random() < 0.5 else k)
                    else:
                        w = r.randint(13, 28)
                        h = r.randint(78, 108)
                        c = r.choice([PAP, PAP, G1, G2, G3, INK, RED if r.random() < 0.25 else PAP])
                        d.rectangle((x, y - h, x + w, y), fill=c, outline=INK, width=2)
                        d.line((x + w / 2, y - h + 14, x + w / 2, y - h * 0.4), fill=PAP if c in (INK, G3, RED) else INK, width=max(2, w // 5))
                    x += w + 1
                shelf(d, y)
        elif kind == "game":
            for k in range(4):
                x = 14 + k * 252
                d.rounded_rectangle((x, 70, x + 236, H - 20), 14, fill=PAP, outline=INK, width=6)
                d.rectangle((x + 14, 86, x + 222, 140), fill=RED if k % 2 else INK)
                d.text((x + 118, 113), r.choice(["闘", "拳", "賞", "景品"]), font=tf("d", 44), fill=PAP, anchor="mm")
                d.rectangle((x + 18, 156, x + 218, 520), fill="#b9b5ac", outline=INK, width=4)
                d.line((x + 118, 156, x + 118, 250), fill=INK, width=6)
                d.arc((x + 80, 240, x + 156, 316), 180, 360, fill=INK, width=7)
                for q in range(15):
                    a, b, s = x + 44 + r.randint(0, 146), r.randint(400, 490), r.randint(22, 32)
                    d.ellipse((a - s * 0.75, b - s * 1.35, a - s * 0.15, b - s * 0.5), fill=PAP, outline=INK, width=3)
                    d.ellipse((a + s * 0.15, b - s * 1.35, a + s * 0.75, b - s * 0.5), fill=PAP, outline=INK, width=3)
                    d.ellipse((a - s, b - s, a + s, b + s), fill=r.choice([PAP, G1, G2]), outline=INK, width=3)
                    [d.ellipse((a + e - 3, b - 6, a + e + 3, b), fill=INK) for e in (-8, 8)]
                d.rectangle((x + 18, 536, x + 218, 600), fill=G2, outline=INK, width=4)
                d.ellipse((x + 50, 548, x + 80, 578), fill=RED, outline=INK, width=3)
                d.line((x + 160, 580, x + 160, 540), fill=INK, width=8)
                d.ellipse((x + 146, 522, x + 174, 550), fill=INK)
                d.rectangle((x + 60, 630, x + 176, 720), fill=INK)
        elif kind == "drug":
            for y in (180, 300, 420, 540, 660):
                x = 8
                while x < W - 60:
                    w = r.randint(34, 70)
                    h = r.randint(50, 86)
                    c = r.choice([PAP, PAP, G1, G2, INK])
                    n = r.randint(1, 3)
                    for q in range(n):
                        if x + w > W:
                            break
                        d.rectangle((x, y - h, x + w, y), fill=c, outline=INK, width=2)
                        k = PAP if c == INK else INK
                        d.ellipse((x + w * 0.25, y - h * 0.8, x + w * 0.75, y - h * 0.45), fill=RED if (w % 4 == 0) else G3)
                        d.line((x + 6, y - h * 0.25, x + w - 6, y - h * 0.25), fill=k, width=4)
                        x += w + 2
                    x += 4
                shelf(d, y)
                [d.rectangle((a, y + 14, a + 34, y + 30), fill=RED if r.random() < 0.3 else PAP, outline=INK, width=2) for a in range(10, W, 74)]
        for x in (340, 684):
            d.rectangle((x - 7, 0, x + 7, H), fill=PAP, outline=INK, width=3)

    return mk(f"sf_{kind}_{seed}", W, H, f, 0.6)


def poster(i):
    def f(im, d, r):
        W, H = 360, 512
        k = i % 8
        bg = [RED, PAP, INK, PAP, PAP, G2, PAP, INK][k]
        fg = PAP if bg in (RED, INK) else INK
        d.rectangle((0, 0, W, H), fill=bg)
        if k in (0, 2):
            d.polygon(
                [(180 + (178 if a % 2 else 142) * math.cos(a * math.pi / 14), 225 + (200 if a % 2 else 150) * math.sin(a * math.pi / 14)) for a in range(28)],
                fill=fg,
            )
            d.ellipse((66, 116, 294, 344), fill=bg, outline=fg, width=8)
            d.text((180, 230), "拳" if k == 0 else "闘", font=tf("r", 170), fill=fg, anchor="mm")
            d.rectangle((0, 400, W, H), fill=bg)
            d.text((180, 456), "格闘大会", font=tf("d", 74), fill=fg, anchor="mm")
        elif k == 1:
            [d.text((180, 95 + q * 108), c, font=tf("d", 104), fill=RED, anchor="mm") for q, c in enumerate("大売出し")]
        elif k == 3:
            d.ellipse((60, 60, 300, 300), fill=G1, outline=INK, width=6)
            [d.polygon([(70 + q * 34, 150), (80 + q * 34, 30), (112 + q * 34, 150)], fill=INK) for q in range(6)]
            [d.ellipse((a - 13, 180, a + 13, 216), fill=INK) for a in (135, 225)]
            d.arc((140, 210, 220, 262), 20, 160, fill=INK, width=6)
            d.text((180, 390), "新発売", font=tf("d", 96), fill=RED, anchor="mm")
        elif k == 4:
            [d.text((180, 140 + q * 200), c, font=tf("d", 170), fill=INK, anchor="mm") for q, c in enumerate("求人")]
        elif k == 5:
            d.pieslice((70, 200, 290, 400), 0, 180, fill=PAP, outline=INK, width=8)
            [d.arc((90 + q * 50, 90, 130 + q * 50, 210), 100, 260, fill=INK, width=8) for q in range(4)]
            d.text((180, 445), "一杯", font=tf("b", 90), fill=INK, anchor="mm")
        elif k == 6:
            for q in range(7):
                d.rectangle((30, 120 + q * 52, 330 if q % 3 else 230, 140 + q * 52), fill=G3)
            d.text((180, 64), "営業中", font=tf("d", 84), fill=INK, anchor="mm")
        else:
            [d.text((180, 140 + q * 220), c, font=tf("b", 210), fill=PAP, anchor="mm") for q, c in enumerate("夜祭")]
        d.rectangle((3, 3, W - 4, H - 4), outline=INK, width=7)

    return mk(f"po_{i%8}", 360, 512, f)


def blinds(i):
    def f(im, d, r):
        W, H = 384, 384
        k = i % 7
        d.rectangle((0, 0, W, H), fill=[INK, "#8d8a83", "#4a4843", INK, "#bdb9af", "#8d8a83", INK][k])
        if k in (0, 3, 6):
            [d.polygon([(a, 0), (a + 70, 0), (a - 60, H), (a - 130, H)], fill="#4a4843") for a in (150, 330)]  # reflection
        if k in (1, 5):
            [d.rectangle((0, y, W, y + 9), fill=PAP) or d.line((0, y + 11, W, y + 11), fill=INK, width=2) for y in range(0, H if k == 1 else 230, 18)]
        if k in (2, 4):
            for s in (0, 1):
                for q in range(6):
                    a = s * (W - 150) + q * 25
                    d.rectangle((a, 0, a + 24, H), fill=PAP if q % 2 else G1, outline=INK, width=2)
        if k == 3:
            d.ellipse((150, 150, 230, 240), fill=PAP)
            d.rounded_rectangle((110, 236, 270, H), 40, fill=PAP)  # someone at the window
        if k == 6:
            [d.rectangle((40 + q * 110, H - 120, 130 + q * 110, H), fill=PAP, outline=INK, width=4) for q in range(3)]

    return mk(f"bl_{i%7}", 384, 384, f, 0.5)


def fan():
    def f(im, d, r):
        d.rectangle((0, 0, 320, 256), fill="#efebe1")
        d.ellipse((30, 16, 254, 240), fill="#5d5a56", outline=INK, width=7)
        for a in range(5):
            t = a * 1.2566
            d.pieslice((44, 30, 240, 226), math.degrees(t), math.degrees(t) + 38, fill=G1)
        for q in (100, 72, 44):
            d.ellipse((142 - q, 128 - q, 142 + q, 128 + q), outline=INK, width=4)
        d.ellipse((124, 110, 160, 146), fill=PAP, outline=INK, width=5)
        [d.line((272, 40 + y * 18, 306, 40 + y * 18), fill=INK, width=5) for y in range(9)]

    return mk("fan", 320, 256, f)


def drinks(i):
    def f(im, d, r):
        W, H = 512, 860
        b = [RED, PAP, "#3a3835"][i % 3]
        d.rectangle((0, 0, W, H), fill=b)
        d.rectangle((28, 70, W - 28, 500), fill=PAP, outline=INK, width=7)
        d.text((W / 2, 38), ["つめた〜い", "自動販売", "飲料"][i % 3], font=tf("p", 46), fill=PAP if b != PAP else INK, anchor="mm")
        for y in (205, 340, 475):
            for q in range(7):
                x = 44 + q * 61
                h = r.randint(78, 104)
                c = r.choice([INK, G2, RED if i % 3 else G3, PAP, G3])
                d.rounded_rectangle((x, y - h, x + 46, y - 8), 8, fill=c, outline=INK, width=3)
                d.rectangle((x + 13, y - h - 10, x + 33, y - h + 4), fill=INK)
                d.rectangle((x + 5, y - h * 0.62, x + 41, y - h * 0.4), fill=PAP, outline=INK, width=2)
                d.rectangle((x + 4, y - 4, x + 42, y + 7), fill=RED if r.random() < 0.4 else G1, outline=INK, width=2)
        d.rectangle((370, 530, 470, 640), fill=G1, outline=INK, width=5)
        d.rectangle((396, 550, 444, 562), fill=INK)
        d.ellipse((400, 580, 440, 620), fill=INK)
        d.rectangle((50, 690, 350, 800), fill=INK, outline=G2, width=8)
        d.text((190, 590), "冷", font=tf("d", 110), fill=PAP if b != PAP else INK, anchor="mm")

    return mk(f"dr_{i%3}", 512, 860, f, 0.5)


def tramside():
    def f(im, d, r):
        W, H = 2048, 560
        d.rectangle((0, 0, W, H), fill=PAP)
        d.rectangle((0, 330, W, 470), fill="#3a3835")
        d.rectangle((0, 318, W, 326), fill=INK)
        d.rectangle((0, 474, W, 480), fill=INK)
        for q in range(7):
            x = 40 + q * 286
            if q in (1, 4):
                d.rectangle((x, 50, x + 230, 520), fill="#e4e0d6", outline=INK, width=7)
                d.line((x + 115, 50, x + 115, 520), fill=INK, width=6)
                [d.rounded_rectangle((x + 14 + s * 115, 76, x + 101 + s * 115, 400), 10, fill="#4a4843", outline=INK, width=5) for s in (0, 1)]
                [d.polygon([(x + 30 + s * 115, 76), (x + 60 + s * 115, 76), (x + 30 + s * 115, 260)], fill=G2) for s in (0, 1)]
            else:
                d.rounded_rectangle((x, 70, x + 246, 296), 16, fill="#4a4843", outline=INK, width=7)
                d.line((x, 130, x + 246, 130), fill=INK, width=5)
                d.polygon([(x + 150, 74), (x + 200, 74), (x + 90, 290), (x + 40, 290)], fill="#7b7872")
                for p in range(r.randint(1, 3)):
                    a = x + 50 + p * 70
                    d.ellipse((a - 24, 170, a + 24, 226), fill=PAP, outline=INK, width=4)
                    d.pieslice((a - 27, 162, a + 27, 222), 180, 360, fill=INK)
                    d.rounded_rectangle((a - 40, 228, a + 40, 296), 16, fill=r.choice([PAP, G2]), outline=INK, width=4)
        d.rectangle((900, 346, 1500, 456), fill=PAP, outline=INK, width=6)
        d.text((1200, 400), "格闘祭 十二月", font=tf("d", 84), fill=INK, anchor="mm")
        d.text((176, 402), "二〇一", font=tf("d", 80), fill=PAP, anchor="mm")

    return mk("tramside", 2048, 560, f, 0.6)


def tramfront():
    def f(im, d, r):
        W, H = 512, 640
        d.rectangle((0, 0, W, H), fill=PAP)
        d.rectangle((120, 18, 392, 92), fill=INK)
        d.text((256, 54), "中央通", font=tf("d", 62), fill=PAP, anchor="mm")
        d.rounded_rectangle((40, 112, 472, 340), 22, fill="#4a4843", outline=INK, width=9)
        d.polygon([(300, 118), (390, 118), (230, 334), (140, 334)], fill="#7b7872")
        d.line((256, 112, 256, 340), fill=INK, width=8)
        d.ellipse((110, 176, 186, 262), fill=PAP, outline=INK, width=5)
        d.rectangle((104, 164, 192, 200), fill=INK)
        d.rounded_rectangle((84, 262, 216, 338), 20, fill=G1, outline=INK, width=5)
        d.rectangle((0, 372, W, 520), fill="#3a3835")
        for x in (90, 422):
            d.ellipse((x - 40, 406, x + 40, 486), fill=PAP, outline=INK, width=8)
            d.ellipse((x - 20, 426, x + 20, 466), fill=G1, outline=INK, width=4)
        d.text((256, 446), "201", font=tf("d", 80), fill=PAP, anchor="mm")
        [d.line((0, y, W, y), fill=INK, width=5) for y in (560, 590)]

    return mk("tramfront", 512, 640, f, 0.6)
