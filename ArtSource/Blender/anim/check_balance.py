"""Reports how far each clip key pose's centre of mass sits outside the planted feet.
Run: blender -b Kaito.blend --factory-startup -P check_balance.py -- <report.txt> [modules...]"""
import importlib, os, sys
import bpy
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from pose_lib import Poser
from balance import com, support_target
argv = sys.argv[sys.argv.index("--") + 1:]
out = open(argv[0], "w")
mods = argv[1:] or ["clips_basic", "clips_core", "clips_normals", "clips_air"]
rig = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE'); p = Poser(rig)
for mod in mods:
    for name, clip in importlib.import_module(mod).CLIPS.items():
        rows = []
        for frame, pose in clip["keys"]:
            m = p.solve(pose)
            raw = p._solve(pose)
            shift = (m["Hips"].translation - raw["Hips"].translation).length
            tgt, d, feet = support_target(m, p.rest)
            rows.append(f"f{frame}:{'air' if tgt is None else ('%.1fcm' % (d * 100))}[{''.join(s[0] for s in feet)}]"
                        + (f"+{shift * 100:.0f}" if shift > 0.005 else ""))
        out.write(f"{mod}.{name}: " + " ".join(rows) + "\n"); out.flush()
out.write("DONE\n"); out.close()
