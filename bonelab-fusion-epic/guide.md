# BONELAB Fusion Epic: full setup guide

This mod lets PC and Quest players join the same BONELAB servers. It is a modified version of BONELAB Fusion that connects through Epic Games, so Quest doesn't need a PC running in the background.

It hasn't been tested in the game yet, so something may go wrong. If it does, see [If something doesn't work](#if-something-doesnt-work).

**Which parts do you need?**

- Playing on PC: Part 1, Part 2, Part 4
- Playing on Quest: Part 1, Part 3, Part 4
- Making our own private server list: Part 5. This is optional, and only one person has to do it

You don't have to sign the DLL, rent a server, or open any ports. The player who creates a server is the host.

---

## Part 1: What you need

1. **BONELAB**, updated to the newest version. If you ever chose a beta or older version, switch back to the normal one.
2. **The zip for your device.** Ask the person who sent you this guide for it:
   - PC: `BONELAB-Fusion-Epic-PC.zip`
   - Quest: `BONELAB-Fusion-Epic-Quest.zip`
3. **A free Epic Games account**, from [epicgames.com](https://www.epicgames.com). Every player needs their own.
4. **A free mod.io account**, from [mod.io](https://mod.io).

Extract the zip before you start. On Windows, right-click it and choose **Extract All**.

You don't need BoneLib or FusionHelper. If you already use Fusion:

- Delete `LabFusionUpdater.dll` from the `Plugins` folder, because it can replace this version with the official one.
- Keep a copy of your old `LabFusion.dll` if you want to go back later.

---

## Part 2: Install on PC

### 1. Install MelonLoader

1. Install the [.NET 6 Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/6.0).
2. Download and open the [MelonLoader installer](https://github.com/LavaGang/MelonLoader.Installer/releases/latest/download/MelonLoader.Installer.exe).
3. Choose **BONELAB**, and install version **0.6.6 or newer**.
4. Start BONELAB and wait for the main menu. The first start takes a few minutes.
5. Close the game. There should now be a `Mods` folder next to the game.

### 2. Copy the mod

1. Open the game's folder. In Steam, right-click BONELAB, then choose **Manage > Browse local files**.
2. Copy `PC/Mods/LabFusion.dll` from the extracted zip into the `Mods` folder. Replace the old one if it asks.

### 3. Copy the Epic files

1. Press **Win + R**, paste this, and press Enter:

   ```
   %USERPROFILE%\AppData\LocalLow\Stress Level Zero\BONELAB
   ```

2. Copy the whole `PC/Fusion` folder from the zip into the folder that opened. If there already is a `Fusion` folder, let Windows merge them.
3. Check that this file exists inside it:

   ```
   Fusion\_Fusion\FusionResources\Epic\lib\x86_64\EOSSDK-Win64-Shipping.dll
   ```

### 4. Install Fusion Content

1. Start BONELAB and go to **Void G114** or **BONELAB Hub**.
2. Log into mod.io there.
3. Install the mod named **Fusion Content**. **Fusion Cosmetics** is optional.
4. Restart the game, then continue with Part 4.

---

## Part 3: Install on Quest

You need a computer and a USB cable for this part.

### 1. Prepare the headset

1. In the **Meta Horizon** app on your phone, turn on **developer mode** for the headset. Meta may ask you to verify your account first.
2. Connect the headset to the computer.
3. Put the headset on and allow USB debugging and file access when it asks.
4. Install [SideQuest](https://sidequestvr.com) on the computer. It can install APK files and copy files to the headset.

### 2. Back up your save

> **Don't skip this. Installing LemonLoader deletes all BONELAB data on the headset, including your save and mods.**

Copy this folder from the headset to your computer:

```
Android/data/com.StressLevelZero.BONELAB/files
```

### 3. Install LemonLoader

1. Download the APK from the [LemonLoader releases page](https://github.com/LemonLoader/MelonLoader/releases/latest), and install it with SideQuest.
2. In the headset, open **MelonLoader Installer**. It may be under **Unknown Sources** in your app library.
3. Choose **BONELAB**, then **Patch**, and follow the steps it shows.
4. Start BONELAB and wait for the main menu. The first start takes several minutes, and may look frozen.
5. Close the game.

### 4. Copy the mod and the Epic files

| Copy this from the zip | Into this folder on the headset |
| --- | --- |
| `Quest/Mods/LabFusion.dll` | `MelonLoader/com.StressLevelZero.BONELAB/Mods` |
| The whole `Quest/Fusion` folder | `Android/data/com.StressLevelZero.BONELAB/files` |

Then check that this file exists on the headset:

```
Android/data/com.StressLevelZero.BONELAB/files/Fusion/_Fusion/FusionResources/Epic/lib/arm64/libEOSSDK.so
```

If you use `adb`, run these in the extracted folder instead:

```
adb push Quest/Mods/LabFusion.dll /sdcard/MelonLoader/com.StressLevelZero.BONELAB/Mods/
adb push Quest/Fusion /sdcard/Android/data/com.StressLevelZero.BONELAB/files/
```

### 5. Install Fusion Content

1. Start BONELAB and go to **Void G114** or **BONELAB Hub**.
2. Log into mod.io there.
3. Install the mod named **Fusion Content**. **Fusion Cosmetics** is optional.
4. Restart the game, then continue with Part 4.

---

## Part 4: Log in and play

### Log in

1. In the game, open the menu, then **Preferences > Fusion**.
2. Look at **Target Layer**. If it isn't **Epic Online Services**, press **Change Layer** until it is.
3. Press **Log In**.
   - **PC:** finish logging in on the Epic page that opens.
   - **Quest:** a message shows a web address and a code. Open the address on your phone or computer, log into Epic, and enter the code before it expires.

You normally only have to do this once.

### Host a server

1. In the Fusion menu, set **Privacy** to public.
2. Press **Create Server**.

### Join a server

1. Find the server in the Fusion menu's server list.
2. Press **Join**.

Everyone needs the same version of this mod. You can't see your own server in the list, so test it with two people, or with two devices that use different Epic accounts.

---

## Part 5: Make our own Epic product (optional)

The mod already works with the original Fusion's Epic setup, so **try Part 4 first**. Only do this part if we want our own separate server list, or if Epic refuses the built-in setup.

One person does steps 1 to 5. Everyone does step 6.

### 1. Create the product

1. Go to [dev.epicgames.com](https://dev.epicgames.com/en-US), open **Dev Portal**, and log in.
2. Create an **organization** if you don't have one.
3. Create a **product**. The name can be anything that isn't someone else's brand.

### 2. Create the client

1. Open the product, then **Product Settings > Clients**.
2. Add a **client policy**. Choose the type **Peer2Peer** and save it.
3. Add a **client**, choose the policy you just made, and save it.

### 3. Set up the login

1. Open **Epic Account Services** for the product, and set up its application.
2. Under permissions, turn on **Basic Profile** and **Friends**.
3. Under linked clients, choose the client from step 2, and save.

### 4. Add the other players

Until Epic has reviewed the application, **only members of your organization can log in**. Invite the Epic account of every player to the organization, with as few permissions as possible. They have to accept the invitation.

To let anyone log in, submit the application for Epic's [brand review](https://dev.epicgames.com/docs/epic-account-services/brand-review/brand-review-process).

### 5. Make the credentials file

1. Open **Product Settings > SDK Download & Credentials**.
2. In Notepad, make a file named `epic_credentials.json` with the values from that page:

   ```json
   {
     "ProductId": "paste here",
     "ClientId": "paste here",
     "ClientSecret": "paste here",
     "SandboxId": "paste here",
     "DeploymentId": "paste here"
   }
   ```

   The sandbox and the deployment have to belong together. In Notepad, set **Save as type** to **All files**, or it will be named `epic_credentials.json.txt`.
3. Send the file to the other players in a private message. **Never post it publicly**, because it contains your client secret.

### 6. Install the credentials file (everyone)

Put the file directly in the `Fusion` folder:

| Device | Folder |
| --- | --- |
| PC | `%USERPROFILE%\AppData\LocalLow\Stress Level Zero\BONELAB\Fusion` |
| Quest | `Android/data/com.StressLevelZero.BONELAB/files/Fusion` |

Restart the game and log in again. You will only see servers from players who have the same file. To go back to the normal server list, delete the file and restart.

---

## If something doesn't work

| Problem | What to try |
| --- | --- |
| The game doesn't start with MelonLoader on PC | Install the .NET 6 Runtime (x64), then check that MelonLoader is 0.6.6 or newer |
| There is no Fusion option in Preferences | Check that `LabFusion.dll` is in the right `Mods` folder |
| The Fusion menu doesn't open | Install **Fusion Content** from mod.io and restart. It has to be version 1.3.0 or newer |
| **Epic Online Services** isn't one of the layers, or the log says `The networking libraries are missing!` | The `Fusion` folder is in the wrong place, or wasn't copied completely |
| The Epic login fails | Try again, and check the headset's date and time. If you did Part 5, check that your account is in the organization and that all five values are right |
| The login code expired | Press **Log In** again for a new one |
| You can't see the server | Check that both players use the same `LabFusion.dll` and the Epic layer, use different Epic accounts, and that the server is public. If one of you has `epic_credentials.json`, both need the same one |
| Joining stops after about 20 seconds | The connection failed. Have the host create the server again, or try another network |
| It stopped working after an update | The official version may have replaced this one. Delete `LabFusionUpdater.dll` and copy `LabFusion.dll` again |

**Still stuck?** Send the log file from right after the problem happened:

- **PC:** `MelonLoader\Latest.log` in the game's folder
- **Quest:** look for `Latest.log` inside `MelonLoader/com.StressLevelZero.BONELAB`

Check the log before you post it anywhere public, since it can contain your username.

## Uninstall

- **PC:** delete `LabFusion.dll` from the `Mods` folder.
- **Quest:** delete `LabFusion.dll` from the headset's `Mods` folder. To remove LemonLoader too, uninstall BONELAB and install it again from the Meta store. This also deletes your save.

## Credits

BONELAB Fusion is made by Lakatrazz, and the original Epic layer by Checkerboard. This is an unofficial version, so please don't ask them for help with it.
