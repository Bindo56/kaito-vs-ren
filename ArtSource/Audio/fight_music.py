"""Makes the music of the three rounds from the free pieces in Sources/FightMusic.

    python ArtSource/Audio/fight_music.py [folder for the clips]      needs ffmpeg, or the Python package imageio-ffmpeg

Every round gets three stems of exactly the same length: Round<n>_Calm always plays, _Drive and _Peak come in when the fight heats up.
All three together are the whole piece. Samurai Nights comes in single loops, so its stems are instruments; the other two are finished
mixes, so their stems are the low, middle and high part of the sound, and the music opens up as it rises.
To try another piece: put its file into Sources/FightMusic and change its line in MIXES, run this, then Concept Haus > Sound > Build Banks.
"""
import os, shutil, subprocess, sys, tempfile, zipfile
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCES = os.path.join(HERE, "Sources", "FightMusic")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "_Project", "Audio", "Music")
RATE = 44100
STEMS = "Calm", "Drive", "Peak"

# round: file, length of the loop in samples, where the sound is parted in Hz, gain in dB
MIXES = {
    2: ("thug_street.flac", 3984565, (420, 2600), -5.5),  # 32 bars at 85 beats a minute
    3: ("determination.wav", 3024000, (420, 2600), -6.0),  # 40 bars at 140 beats a minute, the whole file
}

# Samurai Nights: loops of 1, 2 or 3 units of 16 beats at 140 a minute, behind the silence every MP3 starts with.
UNIT, SKIP, UNITS = 302400, 2257, 12
SAMURAI_GAIN = -3.0
SAMURAI = {  # stem: (loop, its units, gain, the units of the piece it plays in)
    "Calm": [("Base-L1-Qin", 2, 1.6, range(12)), ("Beat-Line-1-V1", 1, 0.8, range(12)), ("Melody-L3-Qin", 1, 1.3, (2, 3, 6, 7, 10, 11))],
    "Drive": [("Beat-Line-1-V2", 1, 0.8, range(12)), ("Beat-Line-1-V1", 1, -0.8, range(12)), ("Melody-L1-ErHu", 3, 2.2, range(12))],
    "Peak": [("Melody-L2-DiZi", 3, 2.6, range(12)), ("Beat-Line-1-V2", 1, 0.25, range(12)), ("Base-L1-Qin", 2, 1.2, range(12))],
}


def ffmpeg():
    found = shutil.which("ffmpeg")
    if found:
        return found
    import imageio_ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def run(inputs, graph, outs):
    args = [ffmpeg(), "-y", "-loglevel", "error"]
    for i in inputs:
        args += ["-i", i]
    args += ["-filter_complex", graph]
    for label, name in outs:
        args += ["-map", f"[{label}]", "-map_metadata", "-1", "-ar", str(RATE), "-c:a", "libvorbis", "-q:a", "5", os.path.join(OUT, name + ".ogg")]
    subprocess.run(args, check=True)


def parted(number):
    file, length, (low, high), gain = MIXES[number]
    # the piece runs three times and the middle one is taken, so the filters sound the same at both ends of the loop
    graph = (f"[0:a]aformat=channel_layouts=stereo,aresample={RATE},apad,atrim=end_sample={length},asetpts=N/SR/TB,aloop=loop=2:size={length},volume={gain}dB,"
             f"acrossover=split={low} {high}:order=4th[a][b][c];")
    graph += ";".join(f"[{x}]atrim=start_sample={length}:end_sample={2 * length},asetpts=N/SR/TB[{x}o]" for x in "abc")
    run([os.path.join(SOURCES, file)], graph, [(x + "o", f"Round{number}_{s}") for x, s in zip("abc", STEMS)])


def samurai(stem, folder):
    parts, graph, inputs = SAMURAI[stem], "", []
    for i, (loop, units, gain, where) in enumerate(parts):
        inputs.append(os.path.join(folder, "SingleLoops", loop + ".mp3"))
        on = "+".join(f"between(n,{u * UNIT},{(u + 1) * UNIT - 1})" for u in where) if len(where) < UNITS else "1"
        graph += (f"[{i}:a]aformat=channel_layouts=stereo:sample_fmts=fltp,atrim=start_sample={SKIP}:end_sample={SKIP + units * UNIT},asetpts=N/SR/TB,"
                  f"aloop=loop={UNITS // units - 1}:size={units * UNIT},asetnsamples=n=100:p=0,volume='{gain}*({on})':eval=frame[p{i}];")
    graph += "".join(f"[p{i}]" for i in range(len(parts))) + f"amix=inputs={len(parts)}:duration=first:normalize=0,volume={SAMURAI_GAIN}dB,alimiter=limit=0.95:level=false:latency=true,atrim=end_sample={UNITS * UNIT}[out]"
    run(inputs, graph, [("out", "Round1_" + stem)])


with tempfile.TemporaryDirectory(dir=os.environ.get("CH_TEMP")) as folder, ThreadPoolExecutor(5) as pool:
    with zipfile.ZipFile(os.path.join(SOURCES, "samurai_nights.zip")) as z:
        z.extractall(folder)
    jobs = [pool.submit(parted, n) for n in MIXES] + [pool.submit(samurai, s, folder) for s in STEMS]
    for j in jobs:
        j.result()
print("made the music of the rounds")
