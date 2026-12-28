# Duskline, the Unity project

A VR game about swinging between buildings on two winch lines. Runs natively on Quest 2, 3, 3S and Pro, and on a PC with mouse and keyboard.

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

## Controls

| | Quest | PC |
|---|---|---|
| Throw a line | Trigger | Left / right mouse button |
| Reel in | Grip while a line is out | Shift or E |
| Grab, climb, vault | Grip near anything solid | automatic when you run at it |
| Move | Left stick | WASD |
| Turn | Right stick left / right | Mouse |
| Jump, flip in the air | A or X (the left stick picks the direction) | Space (WASD picks the direction) |
| Front / back flip | Right stick up / down | |
| Menu | B, Y or the menu button | M, Tab or Esc |
| See yourself from outside | | V |

Let go on the way up. Flips make some people queasy in VR: the menu has **Flips: legs only**, which keeps your view level.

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
| `Tools` | Python that made the models, sounds, lettering and the apartment's baked light |
| `Checks` | Runs the game's code without Unity: `cd Checks`, then `dotnet run -c Release` |

The city, traffic and body are built by code when the game starts, so the scene looks empty until you press Play.

The lettering is Barlow Semi Condensed, used under the SIL Open Font License; the licence is in `Assets/Duskline/Resources/UI`.
