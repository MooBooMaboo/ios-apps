# Install guide

Everyone who plays together needs the same `LabFusion.dll`. The download has one folder for PC and one for Quest.

**You need**

- BONELAB on Patch 6 or its hotfix
- A free Epic Games account for each device, because you can't see a server you host in your own server list
- A free mod.io account, logged in inside BONELAB
- MelonLoader (PC) or LemonLoader (Quest)

BoneLib, FusionHelper and Fusion's auto updater (`LabFusionUpdater.dll`) aren't needed. Remove the auto updater if you have it, since it can replace this version with the official one.

## PC

1. Install the [.NET 6 Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/6.0).
2. Download and open [MelonLoader.Installer.exe](https://github.com/LavaGang/MelonLoader.Installer/releases/latest/download/MelonLoader.Installer.exe), choose BONELAB, and install version 0.6.6 or newer.
3. Start BONELAB once, wait for the main menu, then close it. The first start takes a few minutes.
4. Copy `PC/Mods/LabFusion.dll` into the `Mods` folder next to the game, replacing the old one. On Steam that is `C:\Program Files (x86)\Steam\steamapps\common\BONELAB\Mods`.
5. Press `Win + R`, enter `%USERPROFILE%\AppData\LocalLow\Stress Level Zero\BONELAB`, and copy the `PC/Fusion` folder there. Merge it if there already is one.
   This file should now exist: `...\BONELAB\Fusion\_Fusion\FusionResources\Epic\lib\x86_64\EOSSDK-Win64-Shipping.dll`
6. Start BONELAB and log into mod.io in the game (Void G114 or BONELAB Hub). Install **Fusion Content**, and optionally **Fusion Cosmetics**. Fusion also downloads Fusion Content by itself if it is missing.
7. Restart the game.

## Quest 2, 3 and 3S

1. Turn on developer mode for the headset in the Meta Horizon phone app, then connect it to a computer with a USB cable and allow access in the headset. [SideQuest](https://sidequestvr.com/) can install the APK and copy files.
2. **Back up your save.** Patching the game deletes all of its data. Copy `Android/data/com.StressLevelZero.BONELAB/files` to your computer.
3. Install the LemonLoader APK from its [releases page](https://github.com/LemonLoader/MelonLoader/releases/latest).
4. In the headset, open the MelonLoader Installer, choose BONELAB, and select **Patch**.
5. Start BONELAB once, wait for the main menu, then close it. The first start takes several minutes.
6. Copy `Quest/Mods/LabFusion.dll` into `MelonLoader/com.StressLevelZero.BONELAB/Mods` on the headset.
7. Copy the `Quest/Fusion` folder into `Android/data/com.StressLevelZero.BONELAB/files` on the headset.
   This file should now exist: `.../files/Fusion/_Fusion/FusionResources/Epic/lib/arm64/libEOSSDK.so`
8. Start BONELAB, log into mod.io in the game, and install **Fusion Content**. Then restart the game.

With `adb`, steps 6 and 7 are:

```
adb push Quest/Mods/LabFusion.dll /sdcard/MelonLoader/com.StressLevelZero.BONELAB/Mods/
adb push Quest/Fusion /sdcard/Android/data/com.StressLevelZero.BONELAB/files/
```

## Play together

1. On both devices, open the menu in game, go to preferences, and open Fusion.
2. If the target layer isn't **Epic Online Services**, select **Change Layer** until it is. Then log in.
   - PC: finish the login in the window that opens.
   - Quest: open the address it shows on any device and enter the code.
3. On one device, start a public server. On the other, find it in the server list and join.

## If something doesn't work

| Problem | Fix |
| --- | --- |
| No Fusion option in the menu | Fusion Content is missing or older than 1.3.0. Install it from mod.io and restart |
| The log says `The networking libraries are missing!` | The `Fusion` folder is in the wrong place. The message includes the right path |
| Epic stopped working after Fusion Content updated | Fusion uses the libraries from Fusion Content 1.4.0 and newer. Reinstall Fusion Content |
| You can't see the server | Check that both use the same `LabFusion.dll` and the Epic layer, with different Epic accounts |

The PC log is `BONELAB\MelonLoader\Latest.log`. On Quest, look for `Latest.log` inside `MelonLoader/com.StressLevelZero.BONELAB`.
