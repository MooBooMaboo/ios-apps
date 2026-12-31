# Duskline combat plan: "Freeflow"

Instructions for a Claude that will build this in the Duskline Unity project. Written 31 December 2026 after reading `GUIDE.md`, `HANDOFF.md`, the fight code and running the project's own checks on a copy. Nothing in the real project was changed.

**Kai: paste this to the other Claude, with this file attached.**

> Read DUSKLINE-COMBAT-PLAN.md completely, then `duskline-unity\GUIDE.md` and `duskline-unity\HANDOFF.md`. Build phase 0 and phase 1 only, as a separate test fight. Leave the existing five fights exactly as they are. Tell me the plan in a few plain sentences first, run the checks, then stop so I can try it in the headset. Do not start phase 2 until I say how phase 1 felt.

How sure each claim is:

- **[measured]** run on a copy of the project with the `Checks` program
- **[code]** read directly in the source
- **[guide]** written in the project's own notes
- **[guess]** a starting number that still needs tuning in the headset

---

## 1. The goal

Arkham-style flow, done with your own hands, as Spider-Man. You are never stuck, never waiting and never told off for a real punch. The enemies' bodies tell you what to do, and webs keep them in play.

What Kai has said, from the notes and this chat:

| Kai's words | What it means for the build |
|---|---|
| "arkem combat so far feels that best" | Keep the lunge, the rhythm and going from man to man |
| "it needs to be smooth and good feeling" | Section 6 matters more than any new move |
| "to compalacted we need to simplavy things but not dumb them down" | Fewer signs and rules, same depth |
| "enimes go down way to easy" | Do not raise damage. Use the hit counts in section 7 |
| "its mostly a spider man fist fighting game" | Fists and webs. A taken weapon is only thrown |
| "remove the atck coming from the head down" | No overhead punches |
| "canned animations for the big moves so they feel and look big and special" | Keep the big moves in `Acts.cs` |
| "i like the comic book style" | Keep `Pow`, `Trails` and `Rush` in `FoeView.cs` |

---

## 2. What is wrong now

| # | Problem | Evidence |
|---|---|---|
| 1 | **Every enemy looks the same while you hit him.** Both fists drop to about 0.8 m and stay there for the whole string, so his body tells you nothing and you need floating signs. | [measured] Fists go from 1.3 m to 0.79 to 0.87 m and stay there for at least 0.9 s. Cause: the `f.dazed` block, `Flesh.cs` line 358 |
| 2 | **A fast one-two does not count properly.** The second punch lands and hurts, but the string does not move on. | [measured] Second punch 0.10 to 0.20 s later: 0 of 80 moved the string on. At 0.24 s and later: 80 of 80. Cause: `SOON = 0.22f` in `Combo.cs`, used in `Beat` |
| 3 | **A real punch can feel like a mistake.** The first punch that misses the sign does very little, the sign shakes its head and the controller gives an error buzz. | [measured] Sign asks for a hook: a hook does 21.9 of 60, a jab does 3.4. [code] `Hit.Off` in `Game.cs` line 782 |
| 4 | **Too much to read.** 85 patterns, plus stars, web signs, blue sides, red lines, green arrows, amber arrows and sparks. | [code] `Tunes` 36, `Giant` 15, `Above` 16, `Passes` 18 |
| 5 | **Swinging and fighting are separate.** A swing kick hurts, but does not start or continue a string. | [measured] Kicks at 12 to 25 m/s did 44 to 60 damage. The string count stayed at 0 |
| 6 | **A quick web tap does nothing.** Tap the trigger at a man and the web lets go at once. | [code] `quick` in `LetGo`, `Fight.cs` line 952. This is a free button for the web leash |
| 7 | **Headset performance is unknown.** Bad frame timing alone can make combat feel wrong. | [guide] "On a headset nothing is measured yet", and Kai called an earlier build "a little choppy on quest 3" |

Do not overstate problem 3. `Fits` forgives: a third try nearly always counts. The notes say about 6 swings per man on the signs and about 8 with careless swings. The fault is how the first "wrong" punch *feels*, not that the fight cannot be won.

---

## 3. The design

### The one rule

> **Hit him where his hands are not.**

That sentence replaces the 85 patterns. A new player can guess it without a tutorial.

### Four verbs

| Verb | What you do | What it gives |
|---|---|---|
| **Hit** | Any real punch | Always lands, always continues the combo. Better if it goes into the opening |
| **Web** | Trigger: tap to leash, hold and pull to bring him in | Keeps people in play and closes distance |
| **Dodge** | Move your real head or body | The man who missed is wide open |
| **Leap** | Punch from far away, or swing in | Takes you to the next man |

Do not add a fifth verb. Depth comes from combining these.

### Diagram 1: the loop

```mermaid
flowchart TD
    A[Enter: swing kick, lunge or web pull] --> B[First hit lands]
    B --> C[His body reacts and an opening shows]
    C --> D{What do you do?}
    D -->|Hit the opening| E[Big reaction, new opening]
    D -->|Any other real punch| F[Smaller reaction, same opening]
    D -->|Red lines: lean away| G[He misses and is wide open]
    E --> H{Nearly done?}
    F --> H
    G --> E
    H -->|No| C
    H -->|Yes| I[Knees give way: any swing starts a big move]
    I --> J[You throw the last blow yourself]
    J --> K[Next man is already stepping in]
    K -->|Punch towards him: lunge| B
    K -->|Tap web: leash| L[Pull or sling him]
    L --> B
```

At every box the player can act straight away. If you add a box where they can only watch, the design is broken.

### Diagram 2: the openings

Seen from your eyes. He is facing you. `o` is his fist, `X` is where to hit.

```
FACE            BELLY           SIDE RIGHT      SIDE LEFT       UNDER           WIDE

  (X)            o( )o           o( )X           X( )o                            ( )
  /|\             \|/             \|\             /|/             ___           o--|--o
 o | o             X               | \           / |             /( )\             X
   |               |               |  o         o  |             o X o             |
  / \             / \             / \             / \             / \             / \

hands low       hands high      arm on your     arm on your     folded over     arms flung out
straight punch  straight punch  right is down:  left is down:   uppercut from   both fists to
to the face     to the belly    right hook      left hook       below           the chest
```

| Opening | Existing `Swing` | `low` | How it must look |
|---|---|---|---|
| Face | `Jab` | false | Hands low, chin out |
| Belly | `Jab` | true | Both hands up at his face, leaning back |
| SideRight | `Left` | false | The arm on your right hangs down, he tips that way |
| SideLeft | `Right` | false | The arm on your left hangs down, he tips that way |
| Under | `Upper` | false | Folded over, face down |
| Wide | `Both` | false | Arms flung out, stumbling back |
| Spent | `Last` | false | Knees gone, head rolling. This replaces the floating star |

Watch the names: `Swing.Left` means the fist travels to *your left*, so it comes from your right and hits the side on your right.

### Diagram 3: which opening comes next

The next opening is caused by the punch he just took. Players learn it as cause and effect, not as a pattern to memorise.

```mermaid
stateDiagram-v2
    [*] --> Face
    Face --> Belly: straight snaps his head back, hands fly up
    Face --> Side: he turns away from it
    Belly --> Under: he folds over your fist
    Belly --> Side: he twists off it
    Under --> Wide: his head goes up, arms go out
    Under --> Face: he sways upright
    Side --> OtherSide: he spins past
    Side --> Belly: he covers his head
    OtherSide --> Wide: he loses his balance
    OtherSide --> Belly: he covers his head
    Wide --> Leashed: both fists send him off
    Leashed --> Face: the web brings him back
    note right of Wide
        A clean dodge jumps
        straight to Wide
    end note
```

| Hit into | Next opening, with chance [guess] |
|---|---|
| Face | Belly 0.6, a side 0.4 (the side opposite the hand that hit) |
| Belly | Under 0.7, a side 0.3 |
| Under | Wide 0.6, Face 0.4 |
| A side | The other side 0.5, Belly 0.3, Wide 0.2 |
| Wide | He flies off. Leashed: he comes back as Face. Not leashed: the string passes to the next man |

Rules:

- Never the same opening twice in a row on one man.
- Not more than two sides in a row.
- A punch that misses the opening leaves the opening as it is. It never resets or punishes.
- When he is under `READY` health he goes to Spent at once.

The classic straight, belly, uppercut, send him flying, web him back comes out of this by itself.

---

## 4. The systems

### 4.1 What a hit does

| | Into the opening | Any other real punch |
|---|---|---|
| Damage factor [guess] | 1.0 | 0.6 |
| Combo count | +1 | +1 |
| Keeps the string alive | yes | yes |
| Next opening | changes at once | stays |
| Feedback | `Hit.Along`: higher tone each time, comic burst, strong buzz | Normal punch sound, spark and buzz. **Never** `Hit.Off` |
| Focus | +3 | +1 |

- Remove the `ask > SOON` gate in this mode. Speed is not a mistake.
- Reward rhythm, never demand it. If a hit lands 0.25 to 0.60 s after the last one, add a brighter sound and +2 focus. Do not show a timing bar.
- "Real punch" stays what `Thrown` says now: 2.2 m/s and 12 cm. Do not make it stricter.

### 4.2 The web leash

This is what makes it Spider-Man and not just boxing. A quick tap of the trigger at a man (the `quick` case that does nothing today) leaves the web on him. The hand is then free to punch.

```mermaid
stateDiagram-v2
    [*] --> None
    None --> Slack: tap a web at him, or pull him in
    Slack --> Out: you knock him away
    Slack --> Whip: he is in the air and your arm swings sideways
    Out --> Taut: 3.2 m away
    Taut --> Back: short hang, then it pulls
    Back --> Out: punch him as he arrives
    Back --> Slack: he lands in front of you
    Whip --> None: he hits a friend or a wall
    Slack --> None: 6 s, blade cuts it, over 9 m, or he is out
```

```
 side view of one leash cycle                                 time
 you                                him
  O--fist-> X                                                0.00  both fists, he flies
  O ~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~ \o/                      0.45  web goes tight at 3.2 m
  O =============================== \o/  (hang, slow)        0.55  0.10 s hang
  O ~~~~~~~~~~~~~~ <-- o/                                    0.80  flying back
  O--fist-> X                                                1.05  hit him again, or let him land
```

| Number | Start value [guess] | Note |
|---|---|---|
| Leashes at once | 1 | A new one replaces the old one |
| Life | 6 s | Refreshed by every hit on him |
| Tight at | 3.2 m | |
| Hang | 0.10 s | Only he slows down, never you |
| Way back | 0.34 s + 0.05 s per metre | Same formula as the `pure` branch of `Yank`: 0.50 s from 3.2 m |
| Hits as he comes back | 3 at most | Each counts as a hit into the opening, x1.5 |
| Whip | Hand over 2.2 m/s sideways | `Webs` already steers people in the air this way |

- Pulling somebody in (hold and pull, already works) should also leave him leashed.
- Keep two webs and a clap (`Claps`), double grip for web shots, and both arms to fly to him.
- Turn off `Chain` and the automatic web sign in this mode. The leash does that job.
- Never leash the big one. Shield and gun: the web still takes the item first, as now.

### 4.3 Dodge

Most of this exists: real enemy hands that must touch you (`Blows.cs`), `Hit.Dodge`, `Missed` and `Repay` in `Flow.cs`.

- A clean dodge puts him in **Wide** for 2.4 s (`OPEN`) and slows the enemies for 0.45 s.
- It never ends your string, even if it was on somebody else.
- You may punch during the dodge. Nothing about leaning locks your hands.
- Red lines beside his head stay the only warning. Red always means "move" and nothing else is ever red.

### 4.4 Swinging into the fight

- A swing kick (`Feet`, `Fight.cs` line 935) counts as the first hit: `beat` +1, string alive, he goes to **Wide**, and the next man steps in.
- `Feet` does not touch your speed. Keep it that way so you can kick through one man and web on.
- A kick while a string is running continues it.
- Slingshot attack (later): `T.SLING_LIFT = 0.45f` forces every launch at least about 24 degrees upwards, so you fly over people nearby. With an enemy inside about 12 degrees of the launch direction, aim at his chest instead.

### 4.5 The enemies

```mermaid
stateDiagram-v2
    [*] --> Circle
    Circle --> StepIn: he is next
    StepIn --> Open: you hit him
    Open --> Open: more hits
    Open --> Spent: under READY health
    Spent --> [*]: big move
    Circle --> Windup: his turn to attack, red lines
    Windup --> Strike
    Windup --> Open: you hit him first
    Strike --> Wide: he misses you
    Strike --> Circle: he hits you
    Wide --> Open: you hit him
    Wide --> Circle: 2.4 s pass
```

```
 top view: who stands where

              (1)      (2)        1 = the man you are hitting, 0.9 to 1.0 m away
               |      /           2 = the next man, steps in about 45 degrees
               |    /                 to the side, where you can see him
               |  /
              YOU
            .     .               3, 4 = the others, circling at 2 to 3 m
         .           .                   at most ONE of them winding up outside
      (3)             (4)                your view, with sound and buzz
```

| Rule | Value [guess] |
|---|---|
| Attacking at once | 2 at most, 1 while a string is over 3 hits long |
| Two blows landing on you | Never closer together than 0.6 s |
| Attack from outside your view | One at a time, windup 25 % longer |
| Man you are hitting | Does not attack (already so, `Ready`) |
| Next man | Walks up during your string (already so, `Steps`), and raises his hands when it is his turn |
| Nobody hits you | For 0.5 s after a big move ends |

Each kind should ask for one verb. Test fight: only Runners. Later: shield wants a web, blade wants a dodge, gunman wants a leap or web, baton wants the side or back. Never two new ideas in one wave.

### 4.6 Big moves

- Keep all of them and the special one for the last man (`Lone`).
- **You throw the last blow.** Before the final `Slam`, hold him in the pose for up to 0.8 s until you swing. Your swing direction decides where he goes. No swing: it finishes by itself. `Barrage` already waits for fists (`Act.bag`, `Bagged`, `Pummel` in `Acts.cs`), so copy that mechanism.
- Ordinary men get the shorter ones. [code] Lengths run from 1.02 s (Cannon) to 1.84 s (Pinball). Last-man moves run from 1.68 to 2.50 s.
- You can hit the next man no later than 0.35 s after a big move starts.
- Not twice the same one within four.

### 4.7 What you see

| Keep | Remove in this mode | Change |
|---|---|---|
| Red lines (`Sense`) | Gold rings and strokes (`Next`) | The star becomes the Spent pose plus a glow |
| Comic bursts (`Pow`) | Head-shaking signs (`off`) | Amber arrow only when the next man is out of view |
| Fist trails (`Trails`) | Green arrows (`Lifts`) | |
| Speed lines (`Rush`) | Web sign | |

**Late help:** if nobody has hit the opening after 0.6 s, a soft warm patch fades in *on his body* at that spot. Easy: always on. Normal: after 0.6 s. Hard: never. It lies on him, it does not float.

If two things want attention at once, this order wins:

```
 1  red lines: move now
 2  leashed man flying back at you
 3  opening on the man in front of you
 4  next man stepping in
 5  everything else: hide it
```

---

## 5. Diagram: where it goes in the code

```mermaid
flowchart LR
    subgraph Game["Game.cs"]
        G1["line 707: set fight.free for the test fight only"]
        G2["Blows: sounds and buzz"]
    end
    subgraph Core["Core"]
        S["Fight.Step"]
        L["Combo.Lapse"]
        F["Fight.Fists, Smack"]
        B["Combo.Beat"]
        N1["NEW Openings.cs"]
        N2["NEW Leash.cs"]
        W["Fight.LetGo, Webs, Yank"]
        M["Flow.Missed"]
        K["Fight.Feet"]
    end
    subgraph Pose["Flesh.cs"]
        P["Stance.Aim, dazed block"]
    end
    subgraph View["FoeView.cs"]
        V["Next, Lifts, Leads: hidden when free"]
        V2["NEW late patch"]
    end
    G1 --> S
    S --> L --> N1
    S --> F --> B -->|free| N1
    N1 -->|opening on the Foe| P
    N1 --> V2
    N1 --> G2
    W -->|tap| N2
    N2 -->|he comes back| N1
    M -->|Wide| N1
    K -->|Wide| N1
```

Line numbers are from 31 December 2026. Search for the name if they have moved.

| Where | Change |
|---|---|
| `Core/Fight.cs` | `public bool free;` next to `pure` |
| `Game.cs` 707 | `fight.free = bout != null && bout.plan.id == "freeflow";` in the line that already sets `fight.pure` |
| `Core/Bouts.cs` `All` | Add **last**, so the other fights keep their roofs: id `freeflow`, name `Freeflow Test`, `Place.Roof`, room 90, small 2, waves `RRR` |
| `Core/Foe.cs` | `public Opening opening;` and `internal float opened;` |
| `Core/Openings.cs` (new) | The enum, the table from diagram 3, `Opened(Foe)`, `FreeHit(...)`. Part of `partial class Fight` |
| `Core/Combo.cs` `Beat` 218 | First line: when `free`, call `FreeHit` and return |
| `Core/Combo.cs` `Wants` 160 | When `free`, return the `Swing` for that man's opening. Then `next`, `Cue`, `Meant` and the test player in `Bouting.cs` keep working |
| `Core/Combo.cs` `low` and `due` | Set both from the man in front of you every frame when `free`. `Cue` ignores a man who is not nearly done while `due` is `Any`, so leave it `Any` only before the first punch |
| `Core/Combo.cs` `Meant` 359 | It helps punches that only just miss, but only if they match the sign (`Fits`). When `free`: help every real punch |
| `Core/Combo.cs` `ask` | Set to 0 when an opening changes. It then says how long the opening has shown, which the late patch needs |
| `Core/Combo.cs` `Lapse` 111 | `dazed` also for `To` and for whoever just missed you, not only `mark`. No `Chain` when `free` |
| `Core/Combo.cs` `Spent` 162 | When `free`: true as soon as health is under `Nearly` |
| `Core/Flesh.cs` 358 | The poses from section 9, straight after the `dazed` block |
| `Core/Flow.cs` `Missed` 58 | When `free`: opening = Wide |
| `Core/Fight.cs` `Feet` 935 | When `free`: count the kick and open him |
| `Core/Leash.cs` (new) | Diagram in 4.2 |
| `Core/Fight.cs` `LetGo` 952 | When `free` and `quick` and it is a person: leash him instead of letting go |
| `Core/Fight.cs` `Clear` 47 | Reset the new fields |

Everything new sits behind `free`. With `free` off, the game must behave exactly as before.

---

## 6. Smoothness: the part that decides whether it feels good

### Diagram: one punch

```
 ms   -130        0            45..110         ~300            ~400
       |          |               |              |               |
 YOU   lunge      CONTACT         arm keeps moving freely, always
       starts     |
 HAND             buzz + sound + spark, same frame
 HIM              |--- freeze --->|-- thrown by the hit -->|-- new opening readable
 VIEW  ........ never shaken, never slowed, never turned ...............
 NEXT MAN                          steps in ------------------------> ready
```

### Budgets

| What | Limit |
|---|---|
| Contact to sound, buzz and spark | Same frame |
| Punch starts to lunge starts | As soon as it is clearly a punch, as now |
| Lunge start to contact | 111 ms from 1.8 m, 211 ms from 8 m today [guide]. Do not get slower |
| Enemy freeze on a hit | 45 to 110 ms (`Count`), enemies only |
| New opening readable after contact | 0.30 s target. See the measured times in section 9 |
| Longest time you can do nothing useful | 0.35 s, big moves included |
| Same hand can hit again | After 0.35 s or as soon as it is pulled back (`Fists`), as now |
| Slow motion | At most once in 2 s outside of dodges |

### Rules

1. **Interrupt anything.** Punch, dodge, web and jump work during every enemy animation. Never store "the player is busy".
2. **No dead ends.** Every state has a way out that starts within 0.35 s.
3. **Blend, never snap.** Every pose goes through the springs in `Stance` (`G.Settle`). Never set a joint directly.
4. **Reaction first, opening second.** The body impulse pushes him the way the fist went. The opening grows out of that movement. If he is hit from the right and leans right, it looks fake.
5. **The camera belongs to the player.** No shake, no zoom, no forced turn. Freeze and slow motion apply to enemies.
6. **Layer the feedback.** Contact, then body, then a small tail. Rising pitch with the combo is already there, keep it.
7. **Frame rate comes first.** At 72 Hz a frame is 13.9 ms. A late frame during a punch is felt as a bad punch.

---

## 7. Balance

[measured] Landed punches on a plain thug (60 health) before the star shows, 16 runs each. The star punch comes on top.

| Settings | Fist 4.5 m/s | Fist 5.7 m/s | Fist 7 m/s |
|---|---|---|---|
| Today, following signs (`ON` 1.6) | 4 | 3 | 3 |
| 1.2, following | 6 | 4 | 3 |
| **1.0, following** | 6 | 4 | 3 |
| 1.0 / 0.6, never following | 7 | 6 | 3 |

- Start with **1.0 into the opening and 0.6 for the rest**.
- Kai has said enemies go down too easily, so start with thug health **75** in this mode, for about 5 openings plus the final blow. [guess, calculated, not simulated]
- `Fits` accepts some "wrong" swings on the second and third try, so the last row is a little lower than pure 0.6 damage would give.
- Very hard punches end it too fast in every setting. If that shows up in the headset, lower the 2.5 cap in `Bite`, not the overall damage.
- Make these new fields for this mode. **Do not edit the shared constants.** Changing them to 1.0 and 0.6 broke one existing check (`flow`, 120 Hz, "he misses you").
- Changing `SOON` to 0.08 broke nothing in `flow`, `rhythm`, `combo`, `fight` and `air`.

---

## 8. Build order

```mermaid
flowchart LR
    P0["0 Backup and measure"] --> P1["1 Openings"]
    P1 --> T1{"Kai tries it"}
    T1 -->|feels better| P2["2 Leash"]
    T1 -->|not yet| P1
    P2 --> T2{"Kai tries it"}
    T2 -->|feels better| P3["3 Dodge and swing entry"]
    T2 -->|not yet| P2
    P3 --> T3{"Kai tries it"}
    T3 --> P4["4 Your own last blow"]
    P4 --> P5["5 Other enemies, then the other fights and tutorial"]
```

One idea per headset test. If three things change at once, nobody can say which one felt wrong. That has probably been part of the problem so far.

**Phase 0: backup and measure**
1. Copy `Assets\Duskline\Scripts` and `Checks` to `Private\before-openings\`.
2. Run the checks and note the result. On my copy `flow rhythm combo fight moves air` had 0 failures.
3. Ask Kai to play one existing fight on the headset and read the `Duskline frames` log line (`HANDOFF.md` section 7). If it misses frames in a fight, tell Kai before building more.

**Phase 1: openings only**
1. The mode flag, the test fight, the enum and the table.
2. The poses. Look at each one from 1 m away in Unity before going on. If you cannot name the opening in half a second from a picture, exaggerate the pose.
3. `FreeHit`, any punch counts, no `SOON`, no `Hit.Off`.
4. Hide the old signs, add the late patch.
5. Checks, pictures for Kai, stop.

**Phase 2: leash.** Slack, Out, Taut, Back first. Whip after that works.

**Phase 3: dodge into Wide, kicks into strings.** Slingshot attack only if Kai wants it.

**Phase 4: you throw the last blow.**

**Phase 5: spread.** Shield, blade, gun and baton one at a time. Then the other fights. The tutorial comes last: one step for "hit him where his hands are not", one for the leash, one for the dodge. After Kai agrees, the old patterns can go.

Ideas for much later, not now: fights on a moving truck, thugs running over roofs, a crane fight.

### Checks to add: group `openings`

| Check | Passes when |
|---|---|
| Fast one-two | Punches 0.10, 0.15 and 0.20 s apart both land and both count, 72 and 120 Hz |
| Every punch counts | 30 random real punches: the combo never drops, `Hit.Off` never fires |
| Poses differ | Any two openings: a fist or the head differs by at least 0.35 m |
| Poses hold | 10 of 10 men stay on their feet in every opening |
| Readable | Fists within 15 cm of the pose 0.35 s after contact |
| Table | 1000 steps: never the same twice, never three sides in a row, every opening appears |
| Attack and opening | Nobody shows red lines and an opening at the same time |
| Leash | Sent off, back in front of you in 0.9 to 1.3 s, 20 of 20. Never through a wall, never over the roof edge |
| Kick | A kick at 12 m/s starts a string and opens him |
| Whole fight | The test player wins Freeflow Test, 8 seeds, 72 and 120 Hz, no dead time over 0.35 s |
| Nothing else changed | All old groups give the same result as in phase 0 |

---

## 9. Tested poses

I tried these on the copy: a thug at 1 m, hit with a jab, 10 runs each. All stayed on their feet 10 of 10. Coordinates are in his space, in metres: **x+ is his right, y is up, z- is towards you**.

| Opening | Left hand | Right hand | bend | crouch | twist | roll |
|---|---|---|---|---|---|---|
| Face | -0.34, 1.08, -0.22 | 0.34, 1.08, -0.22 | -0.12 | 0.05 | 0 | 0 |
| Belly | -0.09, 1.58, -0.24 | 0.09, 1.58, -0.24 | 0.10 | 0.03 | 0 | 0 |
| SideRight (`Swing.Left`) | -0.46, 0.86, 0.04 | 0.08, 1.56, -0.26 | -0.05 | 0.07 | 0.30 | 0.18 |
| SideLeft (`Swing.Right`) | -0.08, 1.56, -0.26 | 0.46, 0.86, 0.04 | -0.05 | 0.07 | -0.30 | -0.18 |
| Under | -0.24, 0.98, -0.30 | 0.24, 0.98, -0.30 | -0.48 | 0.14 | 0 | 0 |
| Wide | -0.52, 1.36, -0.05 | 0.52, 1.36, -0.05 | 0.18 | 0.03 | 0 | 0 |
| Spent | -0.27, 0.80, -0.06 | 0.27, 0.80, -0.06 | -0.20 | 0.26 | 0 | slow sway |

[measured] Seconds from contact until both fists were within 15 cm of the final pose:

| Hand spring | Face | Belly | SideRight | SideLeft | Under | Wide | Spent |
|---|---|---|---|---|---|---|---|
| 12 (today) | 0.36 | 0.61 | 0.42 | 0.60 | 0.25 | 0.32 | 0.31 |
| 18 | 0.35 | 0.44 | 0.21 | 0.65 | 0.21 | 0.24 | 0.26 |
| 24 | 0.49 | 0.35 | 0.33 | 0.40 | 0.18 | 0.19 | 0.25 |

What this shows:

- Start with a hand spring between 18 and 24, only while an opening shows. The values jump around because the punch also knocks the arms about.
- No single value brings every pose under 0.35 s. At 18, Belly and SideLeft are late. At 24, Face and SideLeft are late. **SideLeft is the slowest** and needs the most work. Setting the spring per pose is fine.
- **Face and Under are too alike**: biggest difference 0.24 m. Bend Under further (try -0.65) and drop the head. Under and Spent are also close, 0.34 m.
- Every other pair differs by 0.39 m or more.
- The test also moved the head 2 to 6 cm: forwards for Face, down and forwards for Under and Spent, towards the open side for the two sides.
- These are numbers from the simulation. Nobody has seen these poses yet, so judge them by eye in Unity.

The shape that worked, placed in `Stance.Aim` after the `dazed` block and before the springs:

```csharp
if (f.opening != Opening.None && f.dazed > 0f)
{
    float k = G.Smooth(0f, 1f, f.dazed);
    Pose q = Pose.For(f.opening, now);
    l = Vector3.Lerp(l, q.left, k);
    r = Vector3.Lerp(r, q.right, k);
    bend = Mathf.Lerp(bend, q.bend, k);
    crouch = Mathf.Lerp(crouch, q.crouch, k);
    twist = Mathf.Lerp(twist, q.twist, k);
}
```

`_roll` and `_nod` are settled *before* this point, so set their targets earlier or they will be ignored.

---

## 10. Headset test for Kai

Play the old Rooftop Rumble once, then Freeflow Test twice. Answer from the gut:

1. Did you ever punch and feel nothing happened?
2. Could you tell where to hit without thinking?
3. Did you ever wait for something?
4. When you got hit, was it your fault?
5. Did the thugs go down too fast, too slow or right?
6. Did it feel like Spider-Man or like boxing?
7. Which one moment felt best? Which one felt worst?

| Kai says | Look here first |
|---|---|
| "punches feel weak" | Same-frame sound and buzz, freeze time, `body.Hit` strength. Not damage |
| "floaty", "jello" | Joint limits, reaction direction, freeze too short |
| "it feels laggy" | Frame log first, then lunge start, then late hands (`LateHand`) |
| "i dont know where to hit" | Exaggerate the poses, shorten the late patch to 0.4 s |
| "i just flail and win" | Bigger reactions for openings. Do **not** punish flailing |
| "too easy" | Health up or gaps between attacks shorter. Not faster windups |
| "i get hit from nowhere" | One hidden attacker at most, longer windup, louder side sound |
| "repetitive" | Check the odds in diagram 3 and that big moves do not repeat |
| "too complicated" | Remove something. Never explain more |
| "makes me sick" | Lunge distance and easing. Check that nothing moves the camera |

---

## 11. Rules and traps

**From Kai**
- Plain, short words. No emojis. Say the plan before starting, send pictures while working.
- **No comments in new code.** Leave existing ones alone.
- PowerShell, never Command Prompt.
- Test in Unity on the PC with the headset first. APK only after his OK.
- No blocking, no front counter, no overhead punch, no floating prompts, VR only.
- Commit only when asked. No pull requests.

**Project**
- The notes say `C:\Duskline`. The folder is now `G:\Duskline`. Check every path in the helper scripts, and whether `C:\DuskBuild` still exists.
- There is a lot of uncommitted work. **Never reset, stash or check out over it.**
- The GitHub repo is public. Never commit `GUIDE.md`, `HANDOFF.md`, `Private/`, the fan suit, music, hit sounds or an APK. Stage by path.
- The headset is shared with family: install with `adb install -r --user 0`.
- Kai's own save is in PlayerPrefs. Write the values down before testing and put them back.
- Many methods are one very long line. A `//` in the middle silently switches off the rest of the line. This has already caused two bugs.
- C# 9 only. `Core` makes no engine calls beyond the math types, or the checks will not build.
- If the checks cannot restore packages offline: `dotnet restore --source <an empty folder> -p:UseAppHost=false`, then `dotnet build -c Release --no-restore -p:UseAppHost=false`.
- `rumble` and the other full fights need the files in `Resources\Models`.
- Passing checks proves it works, not that it feels good. Only Kai can say that.

**Do not**
- Add more patterns, signs, meters or buttons.
- Change the old fights "while you are at it".
- Copy poses, sounds or animation from Arkham games. Take the principles only.
- Say it feels good. You have not worn the headset.

---

## 12. Done means

1. Somebody who has never played can beat Freeflow Test after hearing one sentence: *hit him where his hands are not*.
2. No floating sign is needed on normal.
3. A fast one-two always counts twice.
4. There is never more than 0.35 s in which the player can only watch.
5. The frame log on the headset shows no late frames in a fight with four men.
6. Kai wants to play it again without being asked.
