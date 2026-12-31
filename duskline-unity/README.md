# Duskline, the Unity project

A VR game about swinging between buildings on two winch lines. Made for Quest 3, where it starts at full quality. It also runs natively on Quest 2, 3S and Pro, which step the detail down when they need to, and on a PC with mouse and keyboard.

## Open it

1. In **Unity Hub**, go to Installs > Install Editor and pick **Unity 6.3 LTS** (6000.3.31f1, or any later 6000.3). Tick **Android Build Support** and both boxes under it (OpenJDK, Android SDK & NDK Tools).
2. Unzip this folder somewhere with a short path, such as `C:\Duskline`. Windows trips over long ones.
3. In Hub, go to Projects > Add > Add project from disk, choose the folder that contains `Assets`, `Packages` and `ProjectSettings`, and open it.
4. The first open downloads packages and imports everything, so it takes a while. The project then sets itself up. Wait for **"Duskline is ready. Press Play."** in the Console.
5. Press **Play**, then click in the Game window.

If a set up step fails, the Console says which one. **Duskline > Set up again** retries them all and is always safe to run.

## Put it on the headset

1. Turn on developer mode for the headset in the Meta Horizon phone app, plug it in by USB, and allow USB debugging inside the headset.
2. In Unity, choose **Duskline > Build and run on the headset**. The first build is slow; later ones are much quicker.

**Duskline > Build Quest APK** only makes the file, at `Builds/Duskline.apk`. It installs next to the older Godot version instead of replacing it.

With Quest Link or Air Link running, and the Meta app set as the active OpenXR runtime, pressing Play in Unity shows the game in the headset without building anything.

## Play it on a Windows PC

**Duskline > Build for this PC** makes a Windows program at `Builds/PC`. Start `Duskline.exe`; it needs the other files beside it, so move the whole folder. It works without Unity.

- **In a headset**: connect it to the PC first (Quest Link, Air Link or Virtual Desktop), then start the game. It looks for a headset once, while it starts.
- **Without one** it opens in a window, with mouse and keyboard.

## The first time you play

The game opens on a roof over the city, by a neon sign with the main menu in it: **Play**, **New fight**, **Tutorial**, **Fights**, **Routes**, **Settings** and **Quit**. The menu button takes you back there at any time, through **Main menu**.

The first time, Play asks for your comfort settings and then starts the tutorial, on the roofs along an old harbour across the water from the city. It is fifteen short steps in four parts: get moving, fists and webs, they hit back, and the real thing. A card in front of you says what to do and with which button, and a little hero beside it makes the move until you have made it yourself. Whoever you practise on shows only the signs that step is about. Miss a jump and you are back on the last roof. You can skip a step, or leave.

**Tutorial** in the main menu starts at any part. The last five parts there are extra: more moves for whoever wants them, and "The new fight", which goes with the **Freeflow Test** in the Fights list.

The game saves by itself: how far you got in the tutorial, your best times and your settings. Stop half way and Play turns into **Continue**. Once the tutorial is finished or skipped, Play goes straight to the city. `Core/Lobby.cs` is the roof, `Game.Title` the menu.

## Controls

| | Quest | PC |
|---|---|---|
| Throw a line | Trigger | Left / right mouse button |
| Reel in | Grip while a line is out | Shift |
| Web zip: shoot forward along your line | Yank your arm back really hard | Q |
| Leave a line behind, to hang from or slide on | Hold A while you are on it | F while you hold it |
| Perch on a ledge or a line, both hands free | Hold it and crouch | Come down on it holding Ctrl |
| Punch, from a few steps away too | Swing your fist at somebody: straight, round, up or down | E, with A, D or S held for round and down |
| Uppercut | Swing your fist up | Shift + E |
| Go up with him | A or X while there are green arrows over his head | Space |
| Take a weapon | Web on it, then grip. Let go in the swing to throw it | A line on it, Shift. Let go to throw |
| Bring somebody to you | Web on them, yank that arm | A line on them, Q |
| Web shot: three hold somebody fast | Press the grip twice, quickly, then go on pressing | Shift twice, quickly |
| Slow motion | B on the right hand | R |
| Grab somebody, then throw them | Grip near an arm, a leg or the body, let go as you swing | Hold X, let go to throw |
| Grab, climb, vault | Grip near anything solid | automatic when you run at it |
| Move | Left stick | WASD |
| Turn | Right stick left / right | Mouse |
| Jump, flip in the air | A or X (the left stick picks the direction). On a line, tap it: you flip as you let go | Space (WASD picks the direction) |
| Front / back flip | Right stick up / down | |
| Run along a wall | Jump beside it and keep the left stick held along it | Space beside it, then W |
| Run up a wall | Run at it and press A or X | Space at it, then W |
| Jump off a wall | A or X while you are on it | Space |
| Menu | Y or the menu button | M, Tab or Esc |
| See yourself from outside | | V |

Let go on the way up. Flips make some people queasy in VR: the menu has **Flips: legs only**, which keeps your view level.

## Fights

**Menu > Fights** has five, each in its own place: Rooftop Rumble, Park Hold-Up, Riot Line, Overwatch and Heavy Lift. Your best time for each is kept.

It is a fist fight on top of physics: everybody is all body and weight, and your fists do damage by how fast they really move.

- Punch at somebody a few steps away and you fly at them. After the first hit he shows where the next one goes. A yellow ring is straight in, an arrow is a swing that way, two rings are both fists, a white web is one web. Go along with it and he cannot stop you. There are more than eighty such combos, on the ground, in the air and for the big one.
- Many combos do not stay with one man. The sign jumps to somebody else: turn to him, swing, and you fly there. Yellow arrows at the edge of your eye show which way to turn. After a big move the next man often has his sign already, and your combo goes on.
- Get out of the way of a blow and the sign is on whoever missed you. Any punch will do, it hits harder, and it gives you some health back.
- When he is nearly done he shows a star. That hit is a big move, and there are many of them. If your web wraps him up, punch his face as fast as you can. The last one standing gets a special ending.
- Going up is your choice: green arrows over his head, and A or X takes you up with him.
- Red lines beside his head: he is coming at you, so move. Lean, duck or step away. Empty hands stop nothing.
- Blue at the edge of your eye: somebody comes from the side. Punch straight out that way.
- Trigger: web on a weapon. Grip: it flies into your hand. It is good for one throw, one hit or one block, then it is gone.
- The big one is hit in the belly. His helmet comes off first, then he goes down on his knees, and he has endings of his own. His arm comes round: duck. Both fists up: jump.
- Drones drop when the last of the men who fly them is down.
- On normal and hard up to three of them come at once, the next wave does not wait for the last man, and your health comes back slowly. Get up somewhere they cannot reach and they throw things. Easy is gentler.
- Nobody dies. Whoever goes over an edge is caught by a line.

`Scripts/Core/Flesh.cs` is the body, `Fight.cs` the rules, `Combo.cs` and `Flow.cs` the combos, and `Bouts.cs` the five places and who comes.

## Your own music

Put `roam_intro.wav` and `roam_loop.wav` in `Assets/Duskline/Resources/OwnMusic`. The first plays once, the second goes round after it. You hear them at the main menu, whenever you swing, and in fights and on routes. Git ignores the folder.

Other sounds work the same way, in `Resources/OwnSounds`: `punch0.wav`, `punch1.wav` and so on, `heavy0.wav` for the hard ones, `fire0.wav` for shooting a web, `wallstep0.wav` for running on a wall, `strain.wav` for a web under tension (it goes round and round).

## The suit

The hero's own suit is teal and white with orange cord, and it is original. To wear another one, put its files in `Assets/Duskline/Resources/OtherSuit`, in the same `Models` and `Textures` folders and under the same names. The game wears that suit for as long as the folder is there. Delete the folder, and the game's own suit is back. Git ignores the folder, so a suit you keep for yourself is not pushed with the project.

A suit is one Python file with its colours and patterns, such as `Tools/hero/paint_rope.py`. `Tools/hero/build_hero.py` makes the body and mask from it, `Tools/hero/build_hands.py` the gloves and the shooters, and `Tools/pack_models.py` packs the result. These share code with the older Godot game, so run them from a copy of the whole repository, with `duskline` next to `duskline-unity`. A paint file can also say which cloth goes where: pebbled mesh, fine ribs or lens foil. The game tiles those over the suit at their true size, from `weave_orm.png`, which `Tools/build_weave.py` draws, so they stay sharp with your hand right in front of your face.

## How it keeps its frame rate

- What stands behind buildings, or is too far off to make out, is switched off and costs nothing to draw. `Scripts/View/Sight.cs` works it out as you move.
- Things further away change to simpler shapes, and far neighbours are drawn as one. Cars have four levels.
- When too many frames come late, the game steps the detail down until they do not. The steps are in `Scripts/Main.cs`.

## Where things are

| | |
|---|---|
| `Assets/Duskline/Scripts/Core` | Physics, city layout, traffic, trains, routes. No Unity objects in here. |
| `Assets/Duskline/Scripts/Core/Tuning.cs` | Every number that decides how swinging feels. Start here. |
| `Assets/Duskline/Scripts/View` | Body, hands, lines, city meshes, light, sound, HUD, minimap, menu |
| `Assets/Duskline/Scripts/Game.cs` | The game loop |
| `Assets/Duskline/Scripts/Main.cs` | The only component in the scene: headset and mouse input, haptics |
| `Assets/Duskline/Resources` | Shaders, models, textures, sounds |
| `Assets/Duskline/Editor` | First-time set up, import rules, the Duskline menu |
| `Tools` | Python that made the models, cars, surfaces, sounds, lettering and the apartment's baked light |
| `Tools/hero` | Python that made the hero: body, mask, gloves and shooters |
| `Tools/build_foes.py` | Makes the enemies and what they carry. Needs numpy, scipy, pillow and bpy; `foe_people.py` says who wears what |
| `Checks` | Runs the game's code without Unity: `cd Checks`, then `dotnet run -c Release`. `cost.py` counts what a view costs to draw. `dotnet run -c Release -- tutor` plays the whole tutorial; add `desk` for keyboard and mouse, `hz90` for another frame rate, `part1` to `part5` for two parts of it, `ends` for how it starts and finishes, or a move such as `Reel`. |

The city, traffic and body are built by code when the game starts, so the scene looks empty until you press Play.

The lettering is Barlow Semi Condensed, used under the SIL Open Font License; the licence is in `Assets/Duskline/Resources/UI`.

The hero's body starts from the MakeHuman base mesh, which its makers released into the public domain (CC0).
