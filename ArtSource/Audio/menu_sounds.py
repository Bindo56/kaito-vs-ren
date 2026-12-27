"""Makes the music of the menus and the sounds of their buttons from the free files in Sources/MenuMusic and Sources/Buttons.

    python ArtSource/Audio/menu_sounds.py            needs ffmpeg, or the Python package imageio-ffmpeg

To try another piece: put its file into Sources/MenuMusic, change its line in TUNES, run this, then Concept Haus > Sound > Build Banks.
"""
import os, shutil, subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
MUSIC, BUTTONS = os.path.join(HERE, "Sources", "MenuMusic"), os.path.join(HERE, "Sources", "Buttons")
OUT = os.path.join(HERE, "..", "..", "Assets", "_Project", "Audio")

# clip: file, first second, seconds until it repeats itself, seconds over which the end runs into the beginning, gain in dB
# A gain brings the piece to about -18 LUFS.
TUNES = {
    "Tune_Menu": ("japanese_modern_loop.mp3", 0, 156.0, 0, 5.4),
    "Tune_Select": ("pause_menu_music.ogg", 0, None, 0, -0.9),
    "Tune_Options": ("japanese_lofi_hiphop.mp3", 13.0, 76.8, 0.6, -8.2),
}
# clip: (file, seconds to leave out at its start, speed, gain in dB), more than one is played together
SOUNDS = {
    "Move_1": [("drop_002.ogg", 0, 1, -7)],
    "Move_2": [("drop_003.ogg", 0, 1, -7)],
    "Move_3": [("drop_004.ogg", 0, 1, -7)],
    "Select": [("switch_003.ogg", 0, 1, -4), ("click3.wav", 0.02, 1, -8)],
    "Switch": [("switch_007.ogg", 0, 1, -4), ("click3.wav", 0.02, 1, -8)],
    "Back": [("minimize_008.ogg", 0.02, 1, -5)],
    "Level": [("pluck_001.ogg", 0, 0.75, -6)],
}


def ffmpeg():
    found = shutil.which("ffmpeg")
    if found:
        return found
    import imageio_ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def run(inputs, graph, out):
    args = [ffmpeg(), "-y", "-loglevel", "error"]
    for i in inputs:
        args += ["-i", i]
    codec = ["-c:a", "libvorbis", "-q:a", "6"] if out.endswith(".ogg") else ["-c:a", "pcm_s16le"]
    subprocess.run(args + ["-filter_complex", graph, "-map", "[out]", "-map_metadata", "-1", "-ar", "44100"] + codec + [out], check=True)


def tune(name, file, start, length, blend, gain):
    level = f"volume={gain}dB,alimiter=limit=0.89:level=false:attack=3:release=60"
    if length is None:
        graph = f"[0:a]aformat=channel_layouts=stereo,{level}[out]"
    elif not blend:
        graph = f"[0:a]aformat=channel_layouts=stereo,atrim={start}:{start + length},asetpts=PTS-STARTPTS,{level}[out]"
    else:  # the last bit fades into what comes right before the first second, so the jump back is not heard
        graph = (f"[0:a]aformat=channel_layouts=stereo,{level},asplit[a][b];"
                 f"[a]atrim={start}:{start + length},asetpts=PTS-STARTPTS,afade=t=out:st={length - blend}:d={blend}:curve=qsin[body];"
                 f"[b]atrim={start - blend}:{start},asetpts=PTS-STARTPTS,afade=t=in:d={blend}:curve=qsin,adelay={int((length - blend) * 1000)}:all=1[lead];"
                 f"[body][lead]amix=inputs=2:duration=first:normalize=0[out]")
    run([os.path.join(MUSIC, file)], graph, os.path.join(OUT, "Music", name + ".ogg"))


def sound(name, parts):
    graph = ""
    for i, (_, skip, speed, gain) in enumerate(parts):
        graph += f"[{i}:a]aformat=channel_layouts=stereo,aresample=44100,atrim=start={skip},asetpts=PTS-STARTPTS,asetrate={int(44100 * speed)},aresample=44100,volume={gain}dB[p{i}];"
    graph += "".join(f"[p{i}]" for i in range(len(parts))) + f"amix=inputs={len(parts)}:duration=longest:normalize=0,alimiter=limit=0.89:level=false[out]"
    run([os.path.join(BUTTONS, p[0]) for p in parts], graph, os.path.join(OUT, "Menu", name + ".wav"))


for n, t in TUNES.items():
    tune(n, *t)
for n, p in SOUNDS.items():
    sound(n, p)
print("made", ", ".join([*TUNES, *SOUNDS]))
