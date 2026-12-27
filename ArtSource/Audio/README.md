# Sound

Every sound goes through `GameSound` (`Scripts/View/Sound`). It is presentation only: the simulation never reads it, and nothing in it touches the simulation.

## Where things go

| What | Where |
|---|---|
| Clips | `Assets/_Project/Audio/<Area>/<Id>.wav`, or `<Id>_1.wav`, `<Id>_2.wav` for takes of one sound. 48 kHz, 16 bit |
| Loudness, takes, loops | `Scripts/Editor/Sound/Sheets/<Area>Sheet.cs`, one `SoundRow` per id. No row: defaults |
| Bank (built, not edited) | `Assets/_Project/Resources/Sound/<Area>.asset`, by menu **Concept Haus > Sound > Build Banks** |
| Mixer | `Assets/_Project/Resources/Sound/GameMixer.mixer`: Music, Street, Menu, Fight (Moves, Effects, Intros, Finishers) |
| Sources and licences | `ArtSource/CREDITS.md` |

Areas: `Music`, `Street`, `Menu`, `Moves`, `Effects`, `Intros`, `Finishers`. Each has its own folder, sheet and bank.

Command line build: `-executeMethod ConceptHaus.Fighting.Editor.Sound.SoundMixerBuilder.BuildEverything`

## Playing

```csharp
GameSound.Play(SoundArea.Menu, "Move", volume, pan);              // not in 3D
GameSound.PlayAt(SoundArea.Moves, "Punch_Heavy", worldPosition);  // left or right as seen in the picture
var h = GameSound.Play(SoundArea.Effects, "Fire");                // Loop = true in the sheet
h.SetVolume(GameSound.Db(-6f)); h.SetPan(0.3f); h.Stop(0.15f);
```

An id without a clip is silent, so code and clips can arrive in any order.

- **Effects** need no code: `VfxSpawner.Spawn("Hit_Heavy", ...)` plays the clip `Hit_Heavy` of the area Effects. A looping one ends with its effect. `fx.Sound` is the handle. `silent: true` leaves it out. Painted words that are not library effects (move names, COUNTER, HITS): call `GameSound.PlayAt(SoundArea.Effects, "Word_Counter", at)` where the word appears.
- **Moves**: fill in `MoveSounds`. `Heard` gets every event exactly once, also under rollback. In `Picture`, ask `GameSound.Once(SoundMemory.Key(frame, player, what))` first.
- **Films** (entrances, finishers): a `SoundCues` list on the film's own clock. Call `Follow(t, mirror)` for every picture and `Stop(0.15f)` when it ends or is skipped. A cue with `bed: true` is kept in step with the clock.
- Online, `GameSound` itself swallows what a rollback plays a second time (`RollbackEcho`), for every clip of the fight areas that is not a loop. Nothing to do for it.
- Clips run on through a hit pause; only the pause menu stops them.
- Fight areas pause with the game, get lower in slow motion (`Slows`) and are cut when a new match begins.

## Music

`GameSound.Energy` goes from 0 to 1. Blows, specials and supers push it (`FightStir`), a sheet row can add to it (`Push`) or make the music step back (`Duck`, `DuckSeconds`). Every round has its own piece in three stems: `Round<n>_Calm`, `_Drive` and `_Peak` come in one after the other as it rises. `ArtSource/Audio/fight_music.py` makes them; a fourth round after a draw stays on the third piece.

- Entrance: one of three pieces (`MatchIntro.Music`), another one for every match, online from the shared seed. Its clips `IntroScore<entrance><piece>` belong to the area Intros and are cut to the picture. No street and no fight music until `Intro.CutTime`, then the fight music fades in.
- END IT: only a low, muffled pulse. Finisher film: silence, 0.7 s fade. `Menu/Win` plays with the winner's pose or name.

- Menus: `Tune_Menu`, `Tune_Select` and `Tune_Options`, one free piece each, and the sounds of the buttons. `ArtSource/Audio/menu_sounds.py` makes them from the files in `Sources`; its first lines say how to put another piece in.
- `MasterLimiter` on the listener keeps the whole mix under -1 dB. The same effect again within 8 frames plays 4 dB quieter.

## Making clips

`dotnet run --project ArtSource/Audio/SoundMaker -c Release -- <Area> [part of a name]`

Synthesises the clips from the classes in `SoundMaker/Recipes` and prints peak and loudness of each. Any other way of making a clip is fine too. Aim for the loudest 50 ms at about -21 dB for small sounds, -16 for normal ones and -13 for the biggest.
