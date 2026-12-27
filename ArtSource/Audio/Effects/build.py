import os, sys, zlib, csv, soundfile as sf
from sounds import *
out = sys.argv[1]; os.makedirs(out, exist_ok=True); rows = []
only = set(sys.argv[2:])
for name, (fn, k, lv, loop) in L.items():
    if only and name not in only: continue
    for v in range(k):
        r = np.random.default_rng(zlib.crc32(f'{name}{v}'.encode()))
        x = fn(r); x = filt(x, 28)
        x = master(x if loop else trim(x), lv)
        f = name + (f'_{v+1}' if k > 1 else '') + '.wav'
        sf.write(f'{out}/{f}', x.T, SR, subtype='PCM_16')
        X = np.abs(np.fft.rfft(x.mean(0))) ** 2; fr = np.fft.rfftfreq(x.shape[1], 1 / SR); T = X.sum()
        b = [100 * X[(fr >= a) & (fr < c)].sum() / T for a, c in ((0, 150), (150, 500), (500, 2000), (2000, 6000), (6000, 24000))]
        e = np.abs(x).max(0); pk = e.argmax() / SR * 1000
        rows.append([f, round(x.shape[1] / SR, 2), round(loudness(x), 1), round(20 * np.log10(e.max()), 1), round(pk)] + [round(q) for q in b]
                    + ['loop' if loop else ''])
w = csv.writer(sys.stdout); w.writerow('file sec loud peak peak_ms <150 150-500 500-2k 2-6k >6k use'.split()); w.writerows(rows)
