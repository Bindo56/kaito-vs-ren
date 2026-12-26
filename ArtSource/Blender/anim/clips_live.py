"""The clips the game plays, one table per animation folder. Several modules define the same clip; the last one listed wins."""
import importlib

MODULES = {
    "Shared": ("clips_basic", "clips_core", "clips_normals", "clips_air", "clips_moves", "clips_feel", "clips_feel_normals",
               "clips_feel_air", "clips_feel_specials", "clips_feel_reactions", "clips_feel_throws", "clips_finish"),
    "Finish": ("clips_finish",),
    "Kaito": ("clips_kaito", "clips_kaito_entrance", "clips_kaito_moves", "clips_feel_kaito", "clips_feel_throw_kaito", "clips_landing_kaito"),
    "Ren": ("clips_ren", "clips_ren_entrance", "clips_ren_moves", "clips_feel_ren", "clips_feel_throw_ren", "clips_landing_ren"),
}


def table(group, part=0, parts=1):
    """{clip name: clip} for a folder; with parts, every so many of them, to build in several runs side by side."""
    clips = {}
    for module in MODULES[group]:
        clips.update(importlib.import_module(module).CLIPS)
    return {name: clips[name] for name in sorted(clips)[part::parts]}
