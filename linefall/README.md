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
| PS5 / PS VR2 platform layer | **not in this repository yet** |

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
    src/render.*    renderer         src/audio.*    sound synthesis
    src/platform/   desktop, headless (test bot)
    tests/          physics checks
