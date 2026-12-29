# Kaito vs Ren

A 1v1 fighting game in **Unity 6 (C#, URP)**. Two rival martial artists, water against fire, with full move lists, combos, supers, finishers, a CPU with 8 levels and online play with rollback.

The gameplay takes its inspiration from Street Fighter 6. The two fighters are original characters, built on free base models that are credited below. Animations, effects, stage and code were made for this project. It is a non-commercial demo and has no connection to Capcom.

[![Watch the gameplay video](docs/media/watch.jpg)](https://bindo56.github.io/kaito-vs-ren/)

*A whole match, uncut: Ren against the level 8 CPU. Sound on. Ren's inputs are scripted and both Super gauges start full, so that every kind of move is seen.*

**Download in HD, 1080p at 60 fps:** [Ren, 2:22, 203 MB](https://github.com/Bindo56/kaito-vs-ren/releases/download/v1.0.0/Ren_vs_CPU8_1080p.mp4) · [Kaito, 3:58, 350 MB](https://github.com/Bindo56/kaito-vs-ren/releases/download/v1.0.0/Kaito_vs_CPU8_1080p.mp4)

| | |
|---|---|
| **Engine** | Unity 6000.0.63f1, Universal Render Pipeline |
| **Modes** | Player vs CPU, two players on one PC, online, training |
| **Core** | Deterministic 60 Hz simulation in plain C#, integer math only |
| **Online** | Peer-to-peer rollback over Unity Relay |
| **Tests** | More than 2,500 automated test cases |
| **Money spent on assets, plugins and services** | **0** |

**Contents:** [Architecture](#architecture) · [Modelling and the 2 UV sets](#modelling-and-the-2-uv-sets) · [Animation](#animation) · [VFX](#vfx) · [How punches connect](#how-punches-connect) · [Combos](#how-combos-work) · [Intros and finishers](#intros-finishers-and-menus) · [CPU](#how-the-cpu-reacts) · [Online](#how-online-works) · [Zero cost](#made-at-zero-cost) · [Run it](#run-it) · [Credits](#credits)

---

## Architecture

The fight is a simulation that knows nothing about Unity. The same inputs always give the same match, and rollback, the CPU and the combo tests all depend on that.

```mermaid
flowchart TB
  subgraph IN["Who controls a fighter"]
    DEV["Keyboard or gamepad"]
    CPU["CPU, levels 1 to 8"]
    REM["Online opponent"]
  end
  RUN["MatchRunner, 60 ticks a second"]
  subgraph SIM["Simulation, plain C#"]
    STEP["Step: input, states, movement, hits, gauges"]
    STATE[("GameState")]
    EVT["Events: hit, block, parry, K.O."]
  end
  DATA["Move data: frames, boxes, cancels, damage"]
  subgraph VIEW["View, only reads"]
    ANIM["Fighters and animation"]
    FX["Effects and sound"]
    HUD["HUD and camera"]
  end
  DEV --> RUN
  CPU --> RUN
  REM --> RUN
  RUN --> STEP
  DATA --> STEP
  STEP <--> STATE
  STEP --> EVT
  STATE --> ANIM
  STATE --> HUD
  EVT --> FX
  STATE -. "seen late" .-> CPU
```

- Only the simulation changes the game state. Models, effects and HUD draw what it says.
- Keyboard, CPU and network all hand over the same thing: one set of buttons per tick. The simulation cannot tell them apart.
- No PhysX and no ragdoll in gameplay. Hits are integer boxes read per frame.

---

## Modelling and the 2 UV sets

Both fighters share **one body and one skeleton**. Every piece of clothing is its own skinned mesh, so an outfit can be swapped in Unity. The steps are Python scripts run in Blender, so any step can be built again.

![Outfit sheets of Kaito and Ren](docs/media/outfit-sheets.jpg)

```mermaid
flowchart TB
  A["Base body and head"] --> B["Outfit sheets, 2D"]
  B --> C["Clothes draped with cloth simulation"]
  C --> D["UV1: textures"]
  C --> E["UV2: gradient"]
  D --> F["1024 px textures baked in Blender"]
  F --> G["Unity: outfit pieces bound to the shared skeleton"]
  E --> G
  G --> H["Covered skin hidden, spring bones on belt, headband and coat"]
```

Every mesh carries two UV sets that do different jobs:

| UV set | Layout | Used for |
|---|---|---|
| **UV1** | Normal unwrap in islands | Skin and cloth textures: colour, normal, mask |
| **UV2** | A gradient without seams. V runs from the soles (0) to the top of the head (1), U from the chest (0) to the fingertips (1) | Body effects. Move one number and fire, ki or paint climbs the whole body, across skin and clothes, with no extra texture |

![UV1 texture and checker, then a UV2 sweep from feet to head](docs/media/two-uv-sets.jpg)

**Clothes on a moving body.** Ren's coat used to break over a bent knee. Now it lies on the leg:

![Ren's coat over the bent knee before and after](docs/media/coat-knee.jpg)

---

## Animation

The clips are made with Python scripts in Blender. In Unity each clip is read at the frame the simulation is on, so the picture and the hit boxes stay together, in slow motion and after a rollback too.

**A landing in 8 drawings.** A jumping punch comes down on one knee, then the head leads the way up. The number is the count of frames since the landing:

![Landing after a jumping punch, both fighters, frame by frame](docs/media/landing-frames.jpg)

**Found and fixed.** Every move was looked at in pictures. Strikes that went through a body or missed the guard were corrected, and hits without a reaction got one:

![Eight animation fixes before and after](docs/media/animation-before-after.jpg)

![Throw escape frame by frame, before and after](docs/media/throw-escape.jpg)

---

## VFX

Hits, fire and ki are **3D paint**: solid meshes with a hand-painted look instead of soft glowing particles.

![Effects in a match](docs/media/vfx.jpg)

- **Drawn like animation on twos.** Each drawing is held for a few frames, then swapped for the next mesh.
- **Paint that behaves like paint.** Strokes are painted on along their length, wiped off, or eaten away along the bristles by the shader.
- **Trails follow the real limb.** The trail records the path of the hand or foot, and the shader bends a mesh along it.
- **The fighters stay readable.** In the first frames of a hit only a small accent sits at the point of contact, then the paint opens behind both bodies.
- **Every impact waits out the hit pause**, so the effect and the freeze belong together.

---

## How punches connect

A hit has two halves. The simulation decides **if** it lands, and the view makes the strike **touch** the body.

```mermaid
flowchart TD
  A["Hitbox overlaps hurtbox on this frame"] --> B{"Blocked, parried, armoured or invulnerable?"}
  B -- "yes" --> C["Block, parry or absorb"]
  B -- "no" --> D{"What was the victim doing?"}
  D -- "starting an attack" --> E["Counter"]
  D -- "recovering" --> F["Punish Counter"]
  D -- "nothing" --> G["Hit"]
  E --> H["Damage, stun, pushback, hit pause"]
  F --> H
  G --> H
  H --> I["Hand or foot moved onto the body, reaction, paint and sound"]
```

1. **Boxes, not colliders.** Each move lists its boxes per frame. A check is a few integer comparisons.
2. **Contact correction.** On a hit the striking limb is pulled onto the victim by two-bone IK, at most 18 cm on the ground and 32 cm in the air. Strikes that would go through the body stop at it by bending the elbow or knee.
3. **Hit pause.** Both fighters freeze on contact: 10 frames for a light, 13 for a medium, 18 for a heavy and 24 for a Drive Impact. A blocked hit holds for 78% of that.
4. **Reactions snap.** The victim is in the hit pose on the frame of contact, with no blend. That snap is what reads as impact.

The correction is drawn only. It never changes who gets hit, so it is safe online.

**Before and after.** A medium punch, a heavy punch and a heavy kick from close, normal and far range, 6 frames into the hit pause. The number is how far the limb goes into the body. At 60 cm the arm or leg used to come out of the other side by up to 84 cm; now it stops 14 to 15 cm in and reads as a solid hit.

![Contact of three attacks from three ranges, before and after](docs/media/contact-before-after.jpg)

**The move list is checked the same way.** One picture per move at the moment of contact, for both fighters, blocks and throws included:

![Contact frames of the moves of both fighters](docs/media/all-moves.jpg)

*Sheets on the grey stage are test pictures from development. Some show older effects.*

---

## How combos work

```mermaid
flowchart TB
  A["Buttons"] --> B["Input history, 32 frames"]
  B --> C["Motion parser: 236, 623, 214"]
  C --> D["Buffer, 4 frames"]
  D --> E{"Can act, or cancel window open?"}
  E -- "yes" --> F["Move starts on this frame"]
  E -- "not yet" --> D
```

- **Links:** the next move comes out before the victim's stun ends. If a hit leaves you 7 frames ahead and the next move takes 6 to come out, you have a 2-frame window.
- **Cancels:** a hit opens a window in which a normal can turn into a special, a super or a Drive Rush.
- **Buffer:** a command pressed up to 4 frames early waits and starts on the first possible frame.
- **Juggles:** each hit in the air uses up juggle points, so no combo is endless.
- **Scaling:** every further hit does less damage: 100, 100, 80, 70, 60 percent and down to 10.

One of Ren's routes in a match, move by move. The Drive Rush cancels the low kick, Cyclone Kick throws Kaito up, and Flame Rising Fist catches him in the air:

![A 5-hit combo in six pictures](docs/media/combo-frames.jpg)

28 combo routes (16 for Kaito, 12 for Ren) are written as short scripts, for example `2MP h 214KK h r3 623HP h`. Automated tests play them in the simulation and check them.

---

## Intros, finishers and menus

![Two match intros](docs/media/intros.jpg)

The knockout that decides the match opens a finisher:

![Three finishers in five pictures each](docs/media/finishers.jpg)

<details>
<summary><b>Planning sheets:</b> finisher storyboards, intro shots and camera angles</summary>

The storyboards came first. Some details changed on the way into the game.

![Storyboard of Washed Away](docs/media/plan-washed-away.jpg)

![Storyboard of Frozen Solid](docs/media/plan-frozen-solid.jpg)

![Storyboard of Burnt Page](docs/media/plan-burnt-page.jpg)

Both intros shot by shot, on the test stage, and the camera angles that were tried:

![Shots of the dark intro](docs/media/intro-dark-shots.jpg)

![Shots of the street intro](docs/media/intro-street-shots.jpg)

![Ten camera angles](docs/media/intro-angles.jpg)

</details>

![Fighter select, stage select and versus screen](docs/media/menus.jpg)

---

## How the CPU reacts

The CPU presses buttons like a player. It does not read your inputs: it sees you **as you were some frames ago**.

```mermaid
flowchart TB
  A[("Past game states")] -- "seen late" --> B["Eyes"]
  B --> C["Situation: far, close, jumped at, waking up"]
  C --> D["Deck of cards for it"]
  D --> E["One card: poke, combo, throw, parry"]
  E --> F["Hands that can slip"]
  F --> G["Buttons"]
```

| Level | Sees you late by | Extra wait before answering | Blocks | Drops a link |
|---|---|---|---|---|
| 1 | 40 frames | 0 to 14 | 15% | never tries one |
| 4 | 24 frames | 0 to 8 | 55% | 18% |
| 6 | 17 frames | 0 to 5 | 75% | 7% |
| 8 | **12 frames (0.2 s)** | **0 to 2** | 94% | 2% |

- Its own body it knows at once, as a player does: being hit, its gauges, whether its attack touched.
- Levels 7 and 8 notice habits. Jump in too often and more anti-airs come.
- Before a match every combo route is tried in the simulation, so the CPU knows its real range and damage.

---

## How online works

Two players, no game server. Each PC runs the whole match and sends the other only its **buttons**. Health, positions and hits are never sent: both PCs work them out from the same buttons and get the same answer.

![One online match seen on both screens](docs/media/online-two-screens.jpg)

### 1. The parts

```mermaid
flowchart TB
  M["Online menu, on both PCs"] --> AUTH["Authentication: sign in without an account"]
  AUTH --> SES["Sessions: rooms, codes, ready, match ticket"]
  SES --> REL["Relay: passes packets between the two PCs"]
  REL <-- "buttons" --> R1["Player 1: rollback session"]
  REL <-- "buttons" --> R2["Player 2: rollback session"]
  R1 --> S1["Whole match simulation"]
  R2 --> S2["Whole match simulation"]
```

Authentication, Sessions and Relay are Unity Gaming Services, used on the free tier. Relay is a meeting point on the internet. Both players connect out to it, so nobody has to open a port or show their address to the other.

The rollback code is my own, in plain C# with no Unity objects. It sees the network only as "send bytes, receive bytes", so tests can swap Relay for a fake network.

### 2. From the menu to the fight

![Room screens](docs/media/online-room.jpg)

- **Four ways in:** quick match, create a room (public or private), browse open rooms, or type a code. Quick match joins an open room, or opens one if there is none.
- **Same version only.** At start the game plays a fixed 1,200-frame script and turns the result into a short fingerprint. Two builds with other rules or move data get another fingerprint and cannot meet, because their matches would drift apart.

```mermaid
sequenceDiagram
  participant H as Host, player 1
  participant S as Session
  participant G as Guest, player 2
  H->>S: Create room
  G->>S: Join
  H->>S: Kaito, ready
  G->>S: Ren, ready
  H->>S: Start: open Relay
  H->>S: Match ticket: seed, sides, fighters
  S->>G: Match ticket
  H->>G: Hello
  G->>H: Hello
  Note over H,G: Both have heard each other: the entrance begins
  Note over H,G: Ping is measured, input delay is chosen
  H->>G: Buttons, 60 times a second
  G->>H: Buttons, 60 times a second
```

The **match ticket** is written once by the host and read by both, so no PC has to guess who plays which side. Its **seed** also decides chance: which intro plays, when the tram passes and where paint lands are the same on both screens. If one player skips the entrance, it ends for both.

### 3. Rollback: no waiting for the other player

A packet takes time to arrive. Waiting for it would make every button feel slow, so the game **guesses and corrects**.

```mermaid
flowchart TD
  A["Read your buttons, they count 1 to 3 frames later"] --> B["Opponent's buttons not here yet: guess the same as last time"]
  B --> C["Save the state, play the frame, show it"]
  C --> D{"Real buttons arrive. Was the guess right?"}
  D -- "yes" --> A
  D -- "no" --> E["Load the state of the first wrong frame"]
  E --> F["Play every frame since then again with the real buttons"]
  F --> A
```

The guess is usually right, because players hold a direction or a button for many frames. An example where it is wrong:

| Step | What happens |
|---|---|
| Frame 100 has been shown | Ren's real buttons are known up to frame 96. For 97 to 100 the game guessed "still walking" |
| A packet arrives | It holds his buttons for 97 to 100. He pressed heavy punch on 98 |
| Rollback | The state of frame 98 is loaded. Frames 98, 99 and 100 are played again with the punch |
| Frame 101 | Shown on time. The punch is already a few frames in |

This works because the whole match is **one plain struct** without references: saving a frame is one copy, loading it is another. The last 16 frames are kept, and the session allocates no memory during a fight.

### 4. Keeping both PCs together

| Problem | What the game does |
|---|---|
| **High ping** | The input delay follows the ping, measured during the entrance: 1 frame under 60 ms, 2 under 120 ms, 3 above. Each side gets its own |
| **Very late packets** | At most 8 frames are guessed. After that the game waits for the other side |
| **Lost packets** | Nothing is asked for again. Every packet repeats all buttons the other side has not confirmed, up to 16 frames |
| **One PC runs ahead** | Each side compares how far ahead it is, averaged over 32 ticks. The one in front skips a tick now and then, at most one in 8 |
| **The two matches differ** | Every 16 frames both send a hash of the full state for a frame that is final. A difference is counted and logged with its frame number |
| **Packets from the last match** | Each packet carries a tag made from the match seed, so a rematch ignores old ones |

**One packet, 60 times a second, 53 bytes at most:**

| Match tag | Type | Frame | First input frame | Input count | Confirmed up to | Frames ahead | Time stamp, echo | Buttons |
|---|---|---|---|---|---|---|---|---|
| 2 | 1 | 4 | 4 | 1 | 4 | 1 | 2 + 2 | 2 per frame |

That is about 3 KB a second each way, before the network's own headers. The time stamp comes back in the other side's next packet, and that is how ping is measured.

### 5. Hiding the corrections

A rollback must not be seen or heard as a glitch:

- **Every hit is shown once.** The simulation reports events such as "hit" or "block". When frames are played again, only events that are new reach the effects and the sound.
- **An echo stays silent.** If the corrected hit falls a frame or two earlier or later, it is known to be the same hit and its sound does not play twice.
- **K.O. waits until it is certain.** Its flash and cry cannot be taken back, so they play once no late packet can change the result.
- **Animation reads the state**, so a corrected frame draws the right pose and blends from what was on screen.

### 6. When something goes wrong

- No packet for a second: "Waiting for the other player" appears.
- No connection for 10 seconds, or the other player leaves: the match ends with a message and you are back in the room.
- After a match both choose again: rematch, back to the room, or leave.

### 7. How it was tested

| Test | Result it checks |
|---|---|
| 10,000 frames at 100 ms ping, with jitter and 2% of packets lost | No desync, and the same result as the match played offline |
| No delay at all | Not one rollback |
| One PC starts 20 frames late | Both end within 2 frames of each other |
| The other side goes silent | The game stops after 8 guessed frames |
| Two different starting states | The desync check finds it |
| Rematch with old packets still on the way | They are ignored |

Whole matches, a rematch and both intros were also played between two copies of the game over the real Relay, with extra lag and packet loss, without a desync.

**Limits:** those two copies ran on one PC, so a match between two homes is still to be tried. Now and then a small effect differs between the screens, when a late block was first shown as a hit. The match itself stays the same.

---

## Made at zero cost

No asset, plugin or service was paid for.

| Part | Made with |
|---|---|
| Engine | Unity 6, free at this size |
| Models, clothes, textures, animation | Blender and Python scripts, from a free base body and a CC0 head |
| Effects | Own meshes from Blender and own shaders |
| Sound effects | Synthesised in code, plus CC0 recordings |
| Music | Free pieces from OpenGameArt, credited below |
| Fonts | SIL Open Font License |
| Online | Free tier of Unity Gaming Services |

---

## Run it

**Play:** download the Windows build from [Releases](../../releases).

**Read or open the project:** clone with [Git LFS](https://git-lfs.com) and open it in Unity 6000.0.63f1, scene `Assets/_Project/Scenes/Main.unity`. The fighters' body model is not included, because its licence does not allow sharing the file, so the fighters are missing in the Editor. Code, move data, animations, clothes, effects, stage and sound are all here. The tests that pose a fighter need the body too; those for the rules, combos, CPU and online play run without it. To play online from the Editor, link the project to your own Unity Cloud project first.

| | Player 1 | Player 2 |
|---|---|---|
| Move | WASD | Arrow keys |
| Light, medium, heavy punch | U I O | Numpad 4 5 6 |
| Light, medium, heavy kick | J K L | Numpad 1 2 3 |
| Parry | P | Numpad + |
| Drive Impact | ; | Numpad Enter |

---

## Credits

**Models**
- Base body: "Male Muscular Anatomy" by dakarmirajendra, Sketchfab, Free Standard licence
- Head, eyes and teeth: Human Base Meshes by Blender Studio, CC0

**Music** (shortened, split into layers and evened out for the game)
- "Samurai Nights" by [Majadroid](https://opengameart.org/content/samurai-nights), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- "Ninja Anthem EDM Beat" by [SOUND AIRYLUVS by ISAo](https://opengameart.org/content/ninja-anthem-edm-beat), [OGA-BY 3.0](https://opengameart.org/content/oga-by-30-faq)
- "Samurai" by [TAD](https://opengameart.org/content/samurai), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- "Blackmoor Ninjas" by [Matthew Pablo](https://opengameart.org/content/blackmoor-ninjas-battle-theme), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)
- "Taiko drums" by [jobro, cut by congusbongus](https://opengameart.org/content/taiko-drums-seamless-loop), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)
- "Japanese Modern loop" by [F_kaiba](https://opengameart.org/content/japanese-modern-loop), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- CC0: "Boss Battle #9" by nene, "Pause Menu Music" by CleytonKauffman, "Japanese Lofi HipHop Track" by pickentcode

**Sound recordings** (CC0 or public domain): Kenney, Ben Burnes, rubberduck, Team Forbidden, Plop Grizzly and others. The full list is in [ArtSource/CREDITS.md](ArtSource/CREDITS.md).
