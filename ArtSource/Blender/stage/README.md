# The ink street

The black and white Japanese street of the fight and of both entrances. All of it is made by these scripts; no bought or downloaded models are in it.

| File | What it makes |
| --- | --- |
| `ink_kit.py` | meshes put together from quads, signs drawn with fonts |
| `ink_art.py` | drawn pictures: shop fronts, posters, wall patterns, the tram |
| `street.py` | the street: ground, houses, poles and wires, tram, skyline |
| `extras.py` | lanterns, banners, bench, bins, the cat |
| `people.py` | crowd, passers-by, birds, loose pages, steam |
| `export.py` | writes `Assets/_Project/Art/Stages/InkStreet` |

    pip install bpy pillow numpy
    python3 export.py

Put these fonts into a folder `fonts` beside the scripts (or name it in `STAGE_FONTS`). All are free under the SIL Open Font License, from github.com/google/fonts:
Dela Gothic One, Reggae One, Yuji Boku, RocknRoll One, Mochiy Pop One, each as `<Name>-Regular.ttf`. Only pictures drawn with them go into the game.

In Unity: **Concept Haus > Stage > Build Ink Street** makes the materials and the prefab, **Put Ink Street into the Scenes** places it in Main and Practice.
