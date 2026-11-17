# Installer

`KingdomAccess-Setup.exe` installs, repairs, updates and removes Kingdom Access, together with the one
BepInEx version tested with the current game. One file, no dependency: C# 5, compiled with the compiler
that comes with Windows. Every window is a standard Windows one, usable with a screen reader and the keyboard.
Its texts are in French and English.

## Build and test

```
python tools/make_release.py          # the mod archive, in dist/
python installer/build.py             # dist/KingdomAccess-Setup.exe, which holds that archive
python installer/test_installer.py    # fake game, fake Steam, fake GitHub; no window, nothing real touched
```

## What it does in the game folder

- BepInEx: `loader.txt` holds the version, address and fingerprints. Missing: downloaded and installed.
  Other version: replaced, the old one goes to `BepInEx\KingdomAccess-backups\<date>`. Later build than the
  tested one: kept, unless listed as broken. Other mods and all settings stay.
- The archive can also be put beside the installer, to install without internet.
- `installed-files.txt`, beside the mod, lists what was installed. Sounds replaced by the player are kept.
- If anything fails, every file goes back to its place.
- Uninstalling asks before deleting the settings, and before removing BepInEx when no other mod uses it.

**New BepInEx version**, once confirmed in the game:
`python installer/pin_loader.py <archive.zip> <address> "<version>" <broken builds>`.

## Options

| Option | Effect |
|---|---|
| (none) | Window with the available actions |
| `--quiet` | Installs or repairs without any question; fails if the game is running |
| `--quiet --wait` | Same, but waits for the game to be closed |
| `--uninstall` | Uninstalls; with `--quiet`, keeps the settings unless `--purge` is given |
| `--auto` | For the mod only, see below |
| `--dir <folder>` | Game folder, instead of searching for it |

## Automatic update: what the mod has to do

At startup, if its setting allows it, start the installed copy and do not wait for it:

```csharp
var setup = Path.Combine(pluginDir, "KingdomAccess-Setup.exe");
if (File.Exists(setup)) Process.Start(new ProcessStartInfo(setup, "--auto") { UseShellExecute = true });
```

It never shows a window. If a newer release exists, it is downloaded and checked, then installed once the
game is closed. The installer leaves one line in `update-status.txt`, beside the mod, that the mod can read out:

- `pending 0.14.0`: will be installed when the game is closed;
- `installed 0.14.0 0.13.0`: done, new and old version (delete the file once announced);
- `failed <reason>`: the previous version is still there.

A build copied over an installed version (`dotnet build`) is never replaced by `--auto`.

## Publishing

The update reads the latest GitHub release: tag `v<version>`, with `KingdomAccess-Setup.exe` attached under that
exact name. Drafts and pre-releases are not offered. The file is not signed: SmartScreen can warn at the first run
("More info", then "Run anyway").
