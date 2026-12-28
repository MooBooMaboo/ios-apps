# Duskline

A native Quest game about swinging through a city on two wrist winches. Original hero, gear and city. Built with Godot 4.7.1 and OpenXR, exported as a plain Android APK for Quest 2, 3, 3S and Pro.

## Play

| Quest | PC (for testing) | Does |
|---|---|---|
| Trigger | Left / right mouse | Throw a line and hold it. Let go to release. |
| Grip, line out | Shift | Reel in |
| Grip at a wall | | Hold on and climb |
| Yank your arm back | | Launch yourself along the line |
| Left stick | WASD | Walk, steer in the air |
| Right stick | Mouse | Turn |
| A / X | Space | Jump |
| B / Y / Menu | M | Menu |

The menu has three timed routes, free roam, time of day (dawn, day, dusk, night, or a cycle through all four), vignette, turning, swing assist and music.

## Install the APK

Turn on developer mode for the headset in the Meta Horizon phone app, plug it in, accept the prompt inside the headset, then:

    adb install -r build/duskline.apk

It shows up in the app library under Unknown Sources. SideQuest and Meta Quest Developer Hub can install it too.

## Build

    tools/build_apk.sh

The top of the script lists what it needs. It downloads the Godot export templates and the OpenXR vendors plugin on the first run, and makes a signing key in `build/`. An APK signed with a different key will not install over an old one: uninstall first.

## Run and test on a PC

    godot --path .                                     # play with mouse and keyboard
    godot --headless -s test/run.gd                    # physics tests, and the autopilot flies every route
    godot -s test/look.gd -- /tmp/out day canyon roof  # stills of the city
    godot -s test/film.gd -- /tmp/out 0 2 3 8 night    # frames from an autopilot flight
    godot -s test/hands.gd -- /tmp/out hold:palm:1     # glove poses
    godot --xr-mode on -s test/headset.gd              # plays the headset path; needs an OpenXR runtime

`test/headset.gd` also runs without a headset against [Monado](https://monado.freedesktop.org) with `SIMULATED_ENABLE=1 SIMULATED_LEFT=simple SIMULATED_RIGHT=simple XRT_COMPOSITOR_NULL=1 monado-service`.

## Where things are

- `src/tuning.gd` holds every number that shapes how swinging feels.
- `src/swinger.gd`, `src/line.gd`, `src/solid_world.gd` are the physics: 240 steps a second, no engine physics.
- `src/hand_view.gd` has the glove poses and the throw, catch and grip animation.
- `src/daylight.gd` has the four skies and the sun shadows.
- `tools/build_gloves.py` sculpts, unwraps, bakes and rigs the gloves (needs Python with `bpy numpy scipy pillow scikit-image`). `tools/build_audio.py` makes every sound (needs `numpy scipy soundfile`).

## Credits

Glove joint positions follow the generic hand model of [WebXR Input Profiles](https://github.com/immersive-web/webxr-input-profiles) (MIT). Engine: [Godot](https://godotengine.org) (MIT). Headset support: [Godot OpenXR Vendors plugin](https://github.com/GodotVR/godot_openxr_vendors) (MIT).
