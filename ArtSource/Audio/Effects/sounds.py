"""One recipe per effect. Each takes a random generator so variants differ."""
from synth import *

# ---------- shared pieces ----------
def splat(r, size=1.0, wet=1.0):
    """Paint hitting a surface: slap, squelch, then droplets."""
    d = 0.16 + 0.22 * size
    slap = painted(r, d, [([(0, 3200 / size ** .3), (.05, 1500), (d, 700)], 1.6, [(0, 1), (d, .6)])], .4) * ad(d, .002, .07 + .05 * size)
    sq = painted(r, d, [([(0, 900), (.03, 1700), (.12, 600), (d, 420)], .8, [(0, .4), (.03, 1), (d, .3)])], .3) * ad(d, .008, .16 + .1 * size)
    sec = .35 + .45 * size
    drops = bubbles(r, sec, int(22 * size + 8), 650, 4200, (.03, sec * .75), .9, 9)
    spray = painted(r, sec, [([(0, 5000), (sec, 8000)], 1.6, [(0, 0), (.03, 1), (sec, 0)])], .8) * ad(sec, .015, sec * .7)
    return mix(sec + .1, (unit(slap), 0, .9), (unit(sq), .004, .9 * wet), (unit(drops), 0, .3 * wet), (unit(spray), .01, .2 * size + .1))

def splash(r, size=1.0):
    d = .5 + .6 * size
    crash = painted(r, d, [([(0, 1200), (.05, 3400), (d, 1500)], 2.4, [(0, 1), (d, .5)]), ([(0, 350), (d, 250)], 1.4, [(0, .9), (d * .5, 0)])], .7)
    crash *= ad(d, .006, .3 + .3 * size, .02)
    b = bubbles(r, d, int(60 * size + 25), 280, 2600, (.02, d * .8), .8, 12)
    fall = bubbles(r, d + .3, int(35 * size + 10), 900, 5000, (.15, d + .1), 1.1, 8, .9, 1.2)
    return mix(d + .35, (unit(crash), 0, .8), (unit(b), 0, .75), (unit(fall), .05, .32))

def water_rush(r, d, lo=300, hi=1800, peak=.4):
    x = painted(r, d, [([(0, lo), (d * peak, hi), (d, lo * 1.4)], 1.7, [(0, .05), (d * peak, 1), (d, 0)]),
                       ([(0, lo * 3), (d * peak, hi * 3), (d, lo * 4)], 1.8, [(0, 0), (d * peak, .35), (d, 0)])], .6)
    return mix(d, (unit(x), 0, .8), (unit(bubbles(r, d, int(110 * d), 240, 1900, (0, d * .85), .7, 12, .6, 1)), 0, .5))

def flame_roar(r, d, lo=110, hi=420, peak=.3, rate=16):
    x = painted(r, d, [([(0, lo), (d * peak, hi), (d, lo * 1.2)], 1.9, [(0, .1), (d * peak, 1), (d, 0)]),
                       ([(0, 700), (d * peak, 2400), (d, 900)], 2.0, [(0, 0), (d * peak, .3), (d, 0)])], .5)
    x *= flutter(r, d, rate, .45)
    c = crackle(r, d, [(0, 25), (d * peak, 80), (d, 18)])
    return mix(d, (np.tanh(1.8 * unit(x)), 0, .8), (unit(c), 0, .42))

def fireburst(r, size=1.0):
    d = .55 + .6 * size
    whoomp = boom(.4, 170, 62, .05, .2 + .15 * size, 2) * .55
    b = painted(r, d, [([(0, 900), (.06, 480), (d, 200)], 2.2, [(0, 1), (d, .5)]), ([(0, 4200), (d, 1600)], 1.8, [(0, .7), (d * .4, .1), (d, 0)])], .6)
    b *= ad(d, .004, .32 + .3 * size, .02) * flutter(r, d, 18, .35)
    c = crackle(r, d + .3, [(0, 170 * size), (.12, 110), (d + .3, 8)])
    return mix(d + .35, (whoomp, 0, .5), (np.tanh(2.2 * unit(b)), 0, .85), (flame_roar(r, d, 120, 420, .08), 0, .75), (unit(c), .015, .32))

def whoosh(r, d, f0, f1, f2, peak=.45, w=1.1):
    return unit(painted(r, d, [([(0, f0), (d * peak, f1), (d, f2)], w, [(0, 0), (d * peak * .6, .25), (d * peak, 1), (d, 0)])], .5))

def spray_can(r, d, attack=.01):
    """Aerosol: tight hiss with a little spit at the start."""
    x = painted(r, d, [([(0, 5200), (.04, 7200), (d, 6400)], 1.5, [(0, 1), (d, .8)]), ([(0, 2100), (d, 2500)], .7, [(0, .25), (d, .15)])], .35)
    e = np.minimum(t_(d) / attack, 1) * np.minimum((d - t_(d)) / .04, 1)
    return unit(x * e * flutter(r, d, 55, .16))

def spark(r, d=.35, f=2600):
    x = bell(r, d, f, [(1, 1, 1), (1.59, .8, .7), (2.33, .6, .5), (3.07, .4, .4)], d, .004)
    return mix(d, (unit(x), 0, .6), (unit(crackle(r, d, [(0, 220), (d, 20)], 2500, 9000)), 0, .5))

def taiko(r, f=62, d=.9):
    skin = painted(r, .12, [([(0, 1400), (.12, 300)], 1.6, [(0, 1), (.12, .1)])], .3) * ad(.12, .001, .08)
    return mix(d, (boom(d, f * 2.1, f, .035, d * .75, 2.2), 0, .9), (unit(skin), 0, .45), (boom(.3, f * 4, f * 2.4, .03, .2), 0, .22))

def reverse(x): return x[:, ::-1].copy()

# ---------- normal hits (paint on top of the body impact) ----------
def hit(size, metal=0.0, grit=0.0):
    def f(r):
        x = splat(r, size)
        L = [(x, 0, .9)]
        if metal: L.append((spark(r, .3 + .2 * metal, 2300), .006, .5 * metal))
        if grit: L.append((unit(painted(r, .3, [([(0, 1500), (.3, 500)], 1.5, [(0, 1), (.3, .3)])], .5) * ad(.3, .002, .2) ), 0, .7 * grit))
        return room(r, mix(x.shape[1] / SR + .1, *L), .3, .08)
    return f
def block(r):
    x = splat(r, .35, .5); k = bell(r, .22, 420, [(1, 1, 1), (1.7, .6, .6), (2.9, .4, .4)], .2)
    return room(r, mix(.5, (filt(x, None, 3000), 0, .8), (unit(k), .004, .3)), .25, .08)
def throw_tech(r): return room(r, mix(.8, (spark(r, .5, 1900), .0, .8), (splat(r, .6), .005, .7)), .45, .16)

# ---------- Kaito: water and ki ----------
def ki_charge(r, d=.42):
    pull = reverse(water_rush(r, d, 260, 1700, .25)); hum = tone(d, [(0, 170), (d, 345)], curve([(0, .1), (d * .9, 1), (d, .7)], t_(d)), fm=(2.01, [(0, .4), (d, 1.8)]), detune=.004)
    return room(r, mix(d + .05, (unit(pull), 0, .8), (unit(hum), 0, .4), (unit(bubbles(r, d, 60, 400, 2600, (0, d * .95), 1.2, 9, .7, .5)), 0, .4)), .35, .12)
def ki_muzzle(r):
    b = bell(r, .8, 392, BOWL, .7)
    return room(r, mix(.95, (whoosh(r, .38, 500, 2400, 600, .22), 0, .7), (splash(r, .55), .015, .8), (boom(.25, 210, 95, .04, .18), 0, .45), (unit(b), .01, .16)), .5, .14)
def ki_orb_loop(r):
    d = 1.75
    w = painted(r, d, [([(0, 620), (d, 620)], 1.3, [(0, 1), (d, 1)]), ([(0, 2600), (d, 2600)], 1.4, [(0, .3), (d, .3)])], .6)
    e = 1 + .35 * np.sin(2 * np.pi * 8 / 1.5 * t_(d)); hum = tone(d, [(0, 220), (d, 220)], np.ones(n(d)), detune=.004, fm=(1.5, [(0, .8), (d, .8)]))
    return loopable(mix(d, (unit(w) * e, 0, .7), (unit(bubbles(r, d, 170, 350, 2300, (0, d), .7, 11, .7, 1)), 0, .5), (unit(hum), 0, .2)))
def ki_hit(r):
    return room(r, mix(1.6, (splash(r, 1), 0, .95), (boom(.35, 180, 75, .05, .25), 0, .4), (unit(bell(r, 1, 523, BOWL, .8)), .01, .12)), .6, .16)
def ki_block(r): return room(r, mix(.9, (filt(splash(r, .45), None, 4500), 0, .9), (unit(bell(r, .4, 330, BOWL, .35)), 0, .18)), .3, .1)
def ki_fade(r): return room(r, mix(.9, (unit(bubbles(r, .7, 45, 500, 3200, (0, .6), 1.4, 9, .8, 1.5)), 0, .6), (whoosh(r, .5, 1500, 1100, 300, .1), 0, .4)), .4, .15)
def surge(r, d=.75):   # rising water
    up = painted(r, d, [([(0, 280), (d * .55, 2300), (d, 3600)], 1.6, [(0, .2), (d * .3, 1), (d, 0)])], .6)
    return room(r, mix(d + .4, (unit(up), 0, .8), (splash(r, .7), .02, .65), (unit(bubbles(r, d, 80, 350, 2800, (0, d * .9), 1.4, 11, .7, 1)), 0, .45)), .5, .13)
def water_kick(r): return room(r, mix(.6, (water_rush(r, .42, 380, 2100, .35), 0, .9), (whoosh(r, .3, 700, 3200, 900, .4), 0, .4)), .3, .08)
def ki_beam(r): return room(r, mix(1.5, (splash(r, 1), 0, .8), (water_rush(r, 1.1, 250, 1500, .2), 0, .8), (boom(.6, 150, 58, .08, .45, 2), 0, .7), (unit(bell(r, 1.2, 294, BOWL, 1)), 0, .16)), .7, .18)
def storm_loop(r):
    d = 2.25; w = painted(r, d, [([(0, 330), (d, 330)], 1.9, [(0, 1), (d, 1)]), ([(0, 1700), (d, 1700)], 1.7, [(0, .45), (d, .45)])], .8)
    e = 1 + .4 * np.sin(2 * np.pi * 1.5 * t_(d)); return loopable(mix(d, (unit(w) * e, 0, .8), (unit(bubbles(r, d, 260, 220, 1700, (0, d), .7, 13, .9, 1)), 0, .5)))

# ---------- Ren: fire ----------
def flame_charge(r, d=.42):
    pull = reverse(flame_roar(r, d, 130, 700, .2, 24)); return room(r, mix(d + .05, (unit(pull), 0, .8), (whoosh(r, d, 300, 1900, 2600, .92), 0, .45)), .3, .1)
def flame_muzzle(r): return room(r, mix(1, (whoosh(r, .4, 350, 1500, 300, .2, 1.5), 0, .7), (fireburst(r, .5), .01, .85)), .4, .12)
def flame_orb_loop(r):
    d = 1.75; w = painted(r, d, [([(0, 230), (d, 230)], 1.9, [(0, 1), (d, 1)]), ([(0, 1300), (d, 1300)], 1.6, [(0, .3), (d, .3)])], .5) * flutter(r, d, 17, .5)
    return loopable(mix(d, (np.tanh(1.8 * unit(w)), 0, .75), (unit(crackle(r, d, [(0, 65), (d, 65)])), 0, .4)))
def flame_hit(r): return room(r, mix(1.6, (fireburst(r, 1), 0, 1), (splat(r, .5, .5), .005, .25)), .5, .13)
def flame_block(r): return room(r, mix(.9, (filt(fireburst(r, .4), None, 4200), 0, .9)), .3, .1)
def flame_fade(r):
    s = painted(r, .7, [([(0, 4200), (.7, 6500)], 1.8, [(0, 1), (.7, 0)])], .6) * ad(.7, .02, .6); return room(r, mix(.85, (unit(s), 0, .4), (unit(crackle(r, .7, [(0, 50), (.7, 5)])), 0, .5), (flame_roar(r, .45, 120, 300, .1), 0, .5)), .3, .1)
def fire_rise(r, d=.8):
    up = painted(r, d, [([(0, 200), (d * .55, 1100), (d, 2100)], 2, [(0, .3), (d * .3, 1), (d, 0)])], .6) * flutter(r, d, 18, .35)
    return room(r, mix(d + .4, (np.tanh(2 * unit(up)), 0, .75), (fireburst(r, .6), .02, .65), (unit(crackle(r, d, [(0, 90), (d, 30)])), 0, .35)), .45, .12)
def fire_kick(r): return room(r, mix(.65, (flame_roar(r, .46, 190, 850, .3, 22), 0, .9), (whoosh(r, .3, 500, 2400, 700, .4), 0, .4)), .3, .08)
def heel_burst(r): return room(r, mix(1.4, (whoosh(r, .3, 600, 2600, 500, .3), 0, .4), (fireburst(r, .9), .03, .95), (flame_roar(r, .9, 110, 380, .15), .05, .5)), .5, .13)
def burn_loop(r):
    d = 2.25; w = painted(r, d, [([(0, 190), (d, 190)], 2, [(0, 1), (d, 1)]), ([(0, 3000), (d, 3000)], 2, [(0, .14), (d, .14)])], .6) * flutter(r, d, 11, .5)
    return loopable(mix(d, (unit(w), 0, .6), (unit(crackle(r, d, [(0, 34), (d, 34)], 700, 6000)), 0, .6)))
def inferno(r): return room(r, mix(2, (fireburst(r, 1.4), 0, .9), (flame_roar(r, 1.5, 90, 520, .2, 12), 0, .8), (boom(.7, 140, 48, .09, .55, 2), 0, .75)), .8, .18)

# ---------- element against element ----------
def clash(r):   # water meets fire: burst, then steam
    steam = painted(r, 1.3, [([(0, 5200), (1.3, 3600)], 1.8, [(0, .2), (.1, 1), (1.3, 0)])], .8) * ad(1.3, .05, 1.1)
    return room(r, mix(1.6, (splash(r, .7), 0, .65), (fireburst(r, .7), .005, .65), (unit(steam), .05, .4), (spark(r, .5, 1700), 0, .3)), .7, .18)

# ---------- Drive ----------
def di_start(r):
    d = .5; swell = tone(d, [(0, 58), (d, 118)], curve([(0, .1), (d * .92, 1), (d, .3)], t_(d)), 'saw', .006)
    return room(r, mix(.75, (filt(unit(swell), None, 700), 0, .6), (spray_can(r, .46), .02, .34), (reverse(splat(r, .8))[:, -n(.45):], .04, .5), (taiko(r, 70, .5), 0, .5)), .5, .14)
def di_hit(r): return room(r, mix(1.9, (boom(.8, 160, 44, .07, .6, 2.6), 0, 1), (splat(r, 1.6), .003, .9), (splash(r, 1), .03, .4), (spark(r, .6, 1500), 0, .22)), .9, .2)
def di_punish(r):
    glass = mix(1, *[(unit(bell(r, .5, r.uniform(1500, 5200), [(1, 1, 1), (2.3, .5, .5)], .35)), r.random() ** 2 * .45, r.uniform(.1, .4)) for _ in range(16)])
    return room(r, mix(2.4, (boom(1, 180, 38, .09, .85, 3), 0, 1), (splat(r, 1.8), .003, .85), (unit(glass), .02, .42), (taiko(r, 48, 1.1), .0, .6)), 1.3, .26)
def di_block(r): return room(r, mix(1.2, (boom(.5, 140, 60, .05, .35, 2), 0, .8), (filt(splat(r, 1.1), None, 3500), 0, .8), (unit(bell(r, .5, 260, GONG, .4)), 0, .25)), .5, .15)
def parry_start(r): return room(r, mix(.6, (whoosh(r, .22, 900, 3800, 5200, .7), 0, .4), (unit(bell(r, .5, 1175, BOWL, .4)), .04, .5)), .4, .16)
def parry_loop(r):
    d = 1.75; h = tone(d, [(0, 588), (d, 588)], 1 + .3 * np.sin(2 * np.pi * 6 / 1.5 * t_(d)), detune=.003, fm=(2, [(0, .5), (d, .5)]))
    w = painted(r, d, [([(0, 3300), (d, 3300)], 1, [(0, 1), (d, 1)])], .8); return loopable(mix(d, (unit(h), 0, .4), (unit(w), 0, .3)))
def parry_hit(r): return room(r, mix(1.4, (unit(bell(r, 1.2, 880, [(1, 1, 1), (2.01, .7, .8), (2.76, .6, .6), (5.4, .4, .35)], 1)), 0, .7), (spark(r, .4, 3100), 0, .5), (splat(r, .5, .6), .004, .4)), .8, .22)
def rush_start(r): return room(r, mix(.95, (whoosh(r, .55, 300, 2600, 420, .22, 1.6), 0, .9), (spray_can(r, .5), .02, .36), (boom(.25, 190, 80, .04, .18), 0, .45)), .4, .1)
def rush_hit(r): return room(r, mix(.95, (splat(r, 1.1), 0, .9), (whoosh(r, .25, 900, 4200, 1200, .2), 0, .35), (spark(r, .3, 2600), 0, .25)), .4, .1)
def burnout(r):
    d = 1.3; p = tone(d, [(0, 420), (.25, 230), (d, 48)], ad(d, .005, 1.2), 'saw', .008, (0.5, [(0, 2.5), (d, .3)]))
    st = painted(r, d, [([(0, 5000), (d, 2200)], 1.7, [(0, 0), (.2, 1), (d, 0)])], .8)
    return room(r, mix(1.6, (filt(unit(p), None, 2600), 0, .75), (unit(st), .05, .45), (taiko(r, 55, .7), 0, .5)), .7, .18)
def burnout_loop(r):
    d = 2.25; s = painted(r, d, [([(0, 3800), (d, 3800)], 1.8, [(0, 1), (d, 1)]), ([(0, 420), (d, 420)], 1.4, [(0, .5), (d, .5)])], .8) * flutter(r, d, 5, .6); return loopable(s)

# ---------- supers, K.O., win ----------
def super_kaito(r): return room(r, mix(2.3, (taiko(r, 58, 1), 0, .85), (unit(bell(r, 2, 196, GONG, 1.9)), 0, .42), (unit(bell(r, 1.8, 587, BOWL, 1.6)), .02, .16), (water_rush(r, 1.2, 240, 1900, .5), .05, .7), (reverse(splash(r, .8))[:, -n(.8):], .1, .35)), 1.4, .24)
def super_ren(r): return room(r, mix(2.3, (taiko(r, 52, 1), 0, .85), (unit(bell(r, 2, 147, GONG, 1.9)), 0, .45), (flame_roar(r, 1.4, 100, 700, .5, 14), .05, .8), (fireburst(r, .7), .0, .4)), 1.3, .22)
def super_hit_kaito(r): return room(r, mix(1.3, (splash(r, .9), 0, .9), (boom(.35, 190, 70, .05, .25, 2), 0, .55), (splat(r, .9), 0, .4)), .5, .14)
def super_hit_ren(r): return room(r, mix(1.3, (fireburst(r, .9), 0, .95), (splat(r, .8, .5), 0, .3)), .5, .14)
def super_last_kaito(r): return room(r, mix(3, (boom(1.2, 190, 36, .1, 1, 3), 0, 1), (splash(r, 1.8), 0, .9), (water_rush(r, 1.8, 180, 1300, .15), .05, .6), (taiko(r, 46, 1.2), 0, .6), (unit(bell(r, 2.4, 147, GONG, 2.2)), 0, .26)), 1.8, .28)
def super_last_ren(r): return room(r, mix(3, (boom(1.2, 190, 36, .1, 1, 3), 0, 1), (inferno(r), 0, .95), (taiko(r, 46, 1.2), 0, .6), (unit(bell(r, 2.4, 110, GONG, 2.2)), 0, .28)), 1.7, .26)
def ko(r): return room(r, mix(3.2, (boom(1.6, 210, 32, .12, 1.4, 3.2), 0, 1), (splat(r, 2), .002, .8), (unit(bell(r, 2.8, 98, GONG, 2.6)), 0, .38), (taiko(r, 42, 1.4), 0, .7), (unit(painted(r, 2, [([(0, 6000), (2, 900)], 2.2, [(0, .7), (2, 0)])], .9) * ad(2, .01, 1.7)), .03, .28)), 2.2, .3)
def win_kaito(r): return room(r, mix(3, (water_rush(r, 2.2, 260, 1500, .3), 0, .8), (splash(r, 1.1), .15, .5), (unit(bell(r, 2.6, 294, BOWL, 2.4)), .1, .2)), 1.2, .22)
def win_ren(r): return room(r, mix(3, (flame_roar(r, 2.3, 100, 480, .2, 10), 0, .9), (fireburst(r, 1), .08, .55)), 1, .2)

# ---------- painted words ----------
def name_special(r): return room(r, mix(.6, (spray_can(r, .2, .004), 0, .45), (splat(r, .45), .05, .6)), .25, .08)
def name_super(r): return room(r, mix(1.3, (spray_can(r, .34, .004), 0, .5), (splat(r, 1.2), .07, .75), (taiko(r, 66, .7), .07, .6)), .7, .18)
def number(r): return mix(.16, (unit(bubbles(r, .14, 3, 700, 1200, (0, .012), 1.2, 22, .3)), 0, .8), (splat(r, .15)[:, :n(.12)], 0, .35))
def hits_tick(r): return mix(.14, (unit(painted(r, .1, [([(0, 4800), (.1, 2400)], 1, [(0, 1), (.1, .3)])], .3) * ad(.1, .001, .05)), 0, .7), (unit(bell(r, .12, 1760, [(1, 1, 1), (2.4, .4, .5)], .09)), 0, .3))
def counter(r): return room(r, mix(.8, (spray_can(r, .13, .003), 0, .4), (splat(r, .6), .03, .7), (unit(bell(r, .6, 740, [(1, 1, 1), (1.5, .7, .8), (2.76, .4, .5)], .5)), .03, .35)), .4, .14)
def punish(r): return room(r, mix(1.2, (counter(r), 0, .8), (taiko(r, 60, .7), .03, .7), (spark(r, .5, 1500), .03, .3)), .6, .18)
def round_call(r): return room(r, mix(1.2, (spray_can(r, .3, .004), 0, .45), (splat(r, 1), .06, .7), (taiko(r, 74, .7), .06, .65)), .8, .2)
def wipe(r): return room(r, mix(.95, (whoosh(r, .7, 500, 2100, 800, .5, 1.7), 0, .8), (unit(painted(r, .7, [([(0, 3000), (.7, 4800)], 1.2, [(0, 0), (.3, 1), (.7, 0)])], .8) * flutter(r, .7, 90, .8)), 0, .35)), .3, .08)

# ---------- timed to the moves ----------
def aimed(x, peak, sec):
    """Shift a swell so its loudest moment falls on the blow, `peak` seconds after the move starts."""
    w = n(.03); e = np.convolve(np.abs(x).max(0) ** 2, np.ones(w) / w, "same"); k = int(np.argmax(e)); at = n(peak)
    y = np.zeros((2, max(n(sec), x.shape[1] + max(at - k, 0))))
    if at >= k: y[:, at - k:at - k + x.shape[1]] = x
    else:
        c = x[:, k - at:]; y[:, :c.shape[1]] = c; f = min(n(.03), at + 1); y[:, :f] *= np.linspace(0, 1, f)
    return y
def swing(kind, peak, after=.35):
    """Trail of a special strike: grows with the limb, crests at the blow, then runs off."""
    def f(r):
        d = peak + after
        x = water_rush(r, d, 300, 2000, peak / d) if kind == 'water' else flame_roar(r, d, 140, 800, peak / d, 20)
        w = whoosh(r, d, 500, 3000, 700, peak / d)
        return room(r, aimed(mix(d, (unit(x), 0, .9), (w, 0, .45)), peak, d), .3, .08)
    return f
def parry_up(r):
    d = 1.1; h = tone(d, [(0, 588), (d, 588)], ad(d, .05, .9), detune=.004, fm=(2, [(0, .8), (d, .2)]))
    return room(r, mix(1.2, (parry_start(r), 0, .9), (unit(h), .03, .25)), .5, .15)
def clash_water(r): return room(r, mix(1.4, (splash(r, 1), 0, .9), (boom(.4, 200, 70, .05, .3, 2), 0, .5), (spark(r, .5, 1700), 0, .25)), .7, .18)
def clash_fire(r):
    steam = painted(r, 1.3, [([(0, 5200), (1.3, 3600)], 1.8, [(0, .2), (.1, 1), (1.3, 0)])], .8) * ad(1.3, .05, 1.1)
    return room(r, mix(1.6, (fireburst(r, .9), .005, .85), (unit(steam), .05, .45)), .7, .18)
def di_wind(r): return aimed(di_start(r)[:, :n(.56)] * curve([(0, 1), (.42, 1), (.56, 0)], np.arange(n(.56)) / SR), .41, .56)

def ground_fire(r):
    d = 2.25; w = painted(r, d, [([(0, 240), (d, 240)], 2, [(0, 1), (d, 1)]), ([(0, 1500), (d, 1500)], 1.8, [(0, .35), (d, .35)])], .6) * flutter(r, d, 14, .5)
    return loopable(mix(d, (np.tanh(1.8 * unit(w)), 0, .8), (unit(crackle(r, d, [(0, 90), (d, 90)])), 0, .35)))

# effect id: (recipe, takes, loudness dB, loop)
L = {
 'Hit_Light': (hit(.3), 4, -24, 0), 'Hit_Medium': (hit(.6), 4, -21, 0), 'Hit_Heavy': (hit(1.0, 0, .3), 4, -18, 0),
 'Hit_Counter': (hit(.9, .7, .2), 3, -17, 0), 'Hit_Punish': (hit(1.3, .9, .4), 3, -16, 0), 'Block': (block, 4, -23, 0), 'ThrowTech': (throw_tech, 2, -18, 0),
 'Drive_ImpactAura': (di_wind, 2, -18, 0), 'Drive_ImpactSplash': (di_hit, 2, -14, 0), 'Drive_ImpactPunish': (di_punish, 2, -13, 0), 'Drive_ImpactBlock': (di_block, 2, -17, 0),
 'Drive_Parry': (parry_up, 2, -24, 0), 'Drive_ParryHit': (parry_hit, 3, -17, 0), 'Drive_Rush': (rush_start, 2, -19, 0), 'Drive_RushHit': (rush_hit, 3, -18, 0),
 'Burnout': (burnout, 1, -17, 0), 'KO_Burst': (ko, 1, -11, 0),
 'Kaito_KiCharge': (lambda r: ki_charge(r, .22), 2, -23, 0), 'Kaito_KiThrow': (ki_muzzle, 3, -19, 0), 'Kaito_KiOrb': (ki_orb_loop, 1, -28, 1),
 'Kaito_KiHit': (ki_hit, 4, -17, 0), 'Kaito_KiBlock': (ki_block, 3, -21, 0), 'Kaito_KiClash': (clash_water, 2, -17, 0), 'Kaito_KiDissipate': (ki_fade, 2, -26, 0),
 'Kaito_RisingFist': (surge, 2, -20, 0), 'Kaito_CycloneKick': (swing('water', .217, .5), 3, -21, 0), 'Kaito_SpearKick': (swing('water', .283), 3, -21, 0),
 'Kaito_StormFocus': (storm_loop, 1, -24, 1), 'Kaito_SuperAura': (super_kaito, 1, -14, 0), 'Kaito_SuperHit': (super_last_kaito, 1, -12, 0), 'Cine_WinKaito': (win_kaito, 1, -20, 0),
 'Ren_FlameCharge': (lambda r: flame_charge(r, .22), 2, -23, 0), 'Ren_FlameThrow': (flame_muzzle, 3, -19, 0), 'Ren_FlameOrb': (flame_orb_loop, 1, -28, 1),
 'Ren_FlameHit': (flame_hit, 4, -17, 0), 'Ren_FlameBlock': (flame_block, 3, -21, 0), 'Ren_FlameClash': (clash_fire, 2, -17, 0), 'Ren_FlameDissipate': (flame_fade, 2, -26, 0),
 'Ren_RisingFlame': (fire_rise, 2, -20, 0), 'Ren_CycloneKick': (swing('fire', .217, .5), 3, -21, 0), 'Ren_DragonHeel': (swing('fire', .25), 3, -21, 0),
 'Ren_GroundFire': (ground_fire, 1, -24, 1), 'Ren_Burn': (burn_loop, 1, -29, 1),
 'Ren_SuperAura': (super_ren, 1, -14, 0), 'Ren_SuperHit': (super_last_ren, 1, -12, 0), 'Cine_WinRen': (win_ren, 1, -20, 0),
 'Word_Move': (name_special, 3, -25, 0), 'Word_Super': (name_super, 2, -19, 0), 'Word_Number': (number, 4, -29, 0), 'Word_Hits': (hits_tick, 3, -30, 0),
 'Word_Counter': (counter, 2, -21, 0), 'Word_Punish': (punish, 2, -18, 0), 'Word_Wipe': (wipe, 2, -23, 0),
}
# the muzzle spawns with the wind-up, so it carries the wind-up; the throw plays when the ball leaves the hands
L['Ren_FlameMuzzle'] = L.pop('Ren_FlameCharge')
