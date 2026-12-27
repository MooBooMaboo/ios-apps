# LINEFALL

A first-person VR swinging and wall-running game with its own hero, city and gear: you are a
courier with a cable reel on each wrist and magnetic boots, delivering across a dusk city.

C++17, no engine, no assets: the city, the picture and every sound are generated.

## Status

| Part | State |
| --- | --- |
| Physics, city, routes, HUD, audio | done, tested |
| Stereo renderer (CPU, AVX2) | done, tested |
| Desktop version (gamepad or mouse + keyboard) | done; starts and draws, not yet played by a person |
| Quest app: OpenXR, motion controls, GPU renderer | builds; runs on a simulated headset; **not yet run on a real Quest** |
| PS5 / PS VR2 app and helper | built and packaged before the Quest work, not rebuilt since; **not yet run on a console** |

## Run

    sudo apt install clang libsdl2-dev
    make play      # desktop
    make test      # physics against theory, then a bot flies the game for 3 minutes

| Gamepad | Mouse + keyboard | |
| --- | --- | --- |
| L2 / R2 | left / right button | hold to fire a cable and hang on, let go to release |
| L1 / R1 | Shift | reel in |
| Left stick | WASD | run, steer; push into a wall to run on it |
| Cross | Space | jump, wall jump |
| Circle | Ctrl | tuck and dive |
| Right stick | mouse | turn (snap turn in VR) |
| Triangle | Tab | next route |
| Square | C | comfort view |
| Options | R | back to the start |

`F12` shows both eyes side by side.

## Meta Quest

For Quest 2, Pro, 3 and 3S, standalone, with both controllers tracked. Build on Linux x86-64; the
script fetches the Android tools itself:

    sudo apt install curl unzip zip openjdk-17-jre-headless
    ./scripts/build-quest.sh                      # writes dist/linefall-quest.apk

To install, turn on Developer Mode for the headset in the Meta Horizon phone app, connect it by USB,
accept the prompt in the headset, then:

    adb install -r dist/linefall-quest.apk        # it appears in the library under Unknown Sources
    adb logcat -s LINEFALL                        # start-up steps, frame rate, GPU time, eye size

An update installs over the old version only if both are signed with the same key; the script keeps
its key in `build/deps/linefall.keystore`. Otherwise run `adb uninstall com.linefall.quest` first.

| Controller | |
| --- | --- |
| Point, hold a trigger | fire that hand's cable and hang on; let go to release |
| Pull with your arm | pulls you along the cable |
| Grip | reel in |
| Left stick | run, steer; push into a wall to run on it |
| A / B | jump, wall jump / tuck and dive |
| Right stick | snap turn; press to recentre |
| X / Y | next route / comfort view |
| Press left stick | back to the start |

Each eye is drawn at 1.25 times the size the headset recommends, with 4x MSAA. The game measures
GPU time and moves between 0.8 and 1.45 times to hold the frame rate.

The gloves are generated at start-up: a distance field meshed with surface nets, skinned to 15 finger
bones, with a turning cable drum and a launcher that swivels to where you point. Fingers follow the
trigger, grip and touch sensors. The desktop and PS5 versions still draw the simpler box hands.

To check it without a headset (needs `libgles-dev libegl-dev libopenxr-dev`, Mesa and Monado):

    make build/gl_test && LIBGL_ALWAYS_SOFTWARE=1 ./build/gl_test build     # GPU picture against the CPU one
    make build/quest_linux                       # then run it with monado-service; EYE=1680x1760 SHOT=<dir> FRAMES=60

## PS5 + PS VR2

For a jailbroken PS5 with an ELF loader on port 9021 and a homebrew app launcher (kstuff and
ShadowMount+ or similar). Build on Linux x86-64:

    sudo apt install clang-18 lld-18 llvm-18 zlib1g-dev git curl unzip python3
    ./scripts/build-ps5.sh          # MIRROR=1 also shows the picture on the TV (experimental)

There are two ways to install it; use one, not both.

**As a .pkg.** Set `ULTRAPKG` to the `ultrapkg-tool` of
[PS5 UltraPack](https://github.com/knutwurst/ps5-ultrapack) (built from its
`backend/native/src/ultrapkg-tool` with the .NET SDK 9 or newer) and the script also writes
`dist/UP9000-PPSA97531_00-LINEFALL00000000-A0100-V0100.pkg`. Install it with your package installer.
On firmware 11.61 to 13.60 an installed PS5 package is reported to start only with a kstuff build
that supports PS5 packages there; with an older one it installs but does not start. Then do steps 2
and 3 below.

**As a folder.**

1. Copy `dist/PPSA97531` to `/data/homebrew/` on the console; the launcher adds a LINEFALL tile.
2. After each boot, send the helper: `nc -w 3 <ps5 address> 9021 < dist/linefall-helper.elf`
3. Turn the headset on, then start LINEFALL. The controls are the DualSense ones above, plus R3 to
   recentre. The cables aim where you look; the Sense controllers are not supported yet.

The game writes every start-up step and its result code to `/data/linefall/log.txt`. If it does not
start, that file says where it stopped.

An app may not look up functions in the headset libraries, so the helper reads their addresses from
the loader's symbol tables, by name, and passes them to the game over 127.0.0.1:9097. No firmware
version is hard-coded. The headset calls follow PS5VR (GPL-3.0), which was made for firmware 13.60;
its packaging tools and libc are fetched by the build script. The PS5 files here are GPL-3.0-or-later.

## Physics

Everything is a force on a 75 kg body at 240 steps a second; numbers are in `Tuning` (`src/player.h`).

- **Cable**: a stiff damped spring (EA = 300 kN) that only pulls, lies over building corners and
  lifts off again. The reel slips above 4.6 kN, so no catch exceeds about 6 g.
- **Winch**: a motor that slows under load. Reeling in through a swing adds speed, as on a real swing.
- **Wall run**: the boots pull you onto the wall, and everything your feet do is friction on that
  pull, including holding you up. As the charge fades (5 s) the run turns into an arc, then a slide.
- **Air**: quadratic drag; 42 m/s falling spread out, 75 m/s tucked.

## Files

    src/player.*    physics          src/city.*     city, ray casts
    src/game.*      rules, hands, HUD, routes
    src/render.*    CPU renderer     src/audio.*    sound synthesis
    src/gl/         GPU renderer     src/hands.*    glove and reel meshes, finger poses
    src/platform/   desktop, headless (test bot), quest, ps5
    quest/          Android manifest and icon
    helper/         the PS5 helper payload
    scripts/        Quest and PS5 builds
    tests/          physics and GPU renderer checks
