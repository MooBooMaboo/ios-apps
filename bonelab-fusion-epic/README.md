# BONELAB Fusion: Epic crossplay fork

A fork of [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) by Lakatrazz, where PC and Quest players join the same servers through Epic Online Services. Quest doesn't need a PC or FusionHelper.

It is based on upstream's unreleased 1.15.0 (`b2918372`), which contains the original Epic layer by Checkerboard. This folder only holds the changes, as patches. The scripts download the rest from upstream.

**Not yet tested in game.** The Epic layer compiles against Fusion's network code and its tests pass, but it has not been run on a headset or connected to Epic. The setting added to `ClientSettings.cs` and `MenuSettings.cs` has not been compiled, since that needs the game.

## Changes compared to upstream

| Problem | Fix |
| --- | --- |
| Large messages from two players could be spliced together | Fragments are reassembled per player |
| 32 incomplete messages blocked every other large message, including reliable ones | Lost packets can only ever affect the player who sent them |
| Any client could send the host messages that looked like they came from the server | Server messages are only accepted from the connected server |
| A failed join left you unable to join anything until a restart | Joins fail cleanly, with a 20 second timeout |
| Stopping a server while its lobby was being created left it in the browser | The lobby is destroyed as soon as it finishes creating |
| Every lobby key was sent as its own request, around ten at a time | One request for all of them, retried on failure |
| Friends only servers and the friends filter did nothing on Epic | Epic friends are supported |
| The Quest login accepted any HTTPS certificate, exposing the account token | Certificates are checked against the headset's own roots |
| The EOS SDK was called from several threads, and never released on logout | All calls are made on the main thread, and logging out cleans up |

New: Epic is the default layer on new installs, `Settings > Client > Networking` can allow direct connections (lower latency, but players can see each other's IP address; off by default), and `epic_credentials.json` can point the mod at your own Epic product.

The gamemode watch, prop ghosts, eye tracking, mod cache and other 1.15 features come from upstream.

## Build and install

PC, in PowerShell:

```powershell
.\build.ps1 -BonelabDir "C:\Program Files (x86)\Steam\steamapps\common\BONELAB"
```

This builds the fork, runs its tests, and installs the mod and the EOS SDK. The previous `LabFusion.dll` is kept as `LabFusion.dll.bak`.

Quest uses the same `LabFusion.dll`. With LemonLoader installed:

1. Copy `LabFusion.dll` into LemonLoader's `Mods` folder for BONELAB.
2. Copy the contents of `BONELAB-Fusion/LabFusion/FusionBundles/Assets/_Fusion/FusionResources/Android` into `_Fusion/FusionResources` inside the installed `Lakatrazz.FusionContent` pallet.
3. Log into Epic in the Fusion menu, then enter the code it shows at the given address on any device.

Fusion 1.15 needs Fusion Content 1.4.0 or newer. If mod.io only has an older version, build the pallet from `LabFusion/FusionBundles` in Unity.

To only get the source, or to run the tests on any system:

```bash
./setup.sh
dotnet run --project BONELAB-Fusion/EpicSupport.Tests
```

## Before you share it

By default this uses upstream's Epic product, so its players and servers show up together with upstream's. Ask Lakatrazz before releasing it that way, or create your own product by following `EpicSupport/Docs/Setup.md`. Everyone who plays together needs the same one.

## License

MIT, see [LICENSE](LICENSE). The EOS SDK is covered by Epic's own license and is not part of this folder.
