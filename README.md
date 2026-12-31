<p align="center"><img src="docs/banner.svg" alt="SANABI on Android, unofficial fan port" width="100%"></p>

<p align="center">
  <img alt="Needs SANABI 1.3.53 from Steam" src="https://img.shields.io/badge/needs-Steam%20version%201.3.53-2b2f36">
  <img alt="Android 10 or newer" src="https://img.shields.io/badge/Android-10%20or%20newer-2b2f36">
  <img alt="64-bit phones" src="https://img.shields.io/badge/phone-64--bit-2b2f36">
  <img alt="Free, no ads" src="https://img.shields.io/badge/free-no%20ads-2b2f36">
</p>

<h3 align="center">Play your own PC copy of SANABI on your Android phone</h3>

<p align="center">
  <a href="../../releases">Download</a> &nbsp;·&nbsp;
  <a href="STATUS.md">What works</a> &nbsp;·&nbsp;
  <a href="docs/touch-controls.md">Touch controls</a>
</p>

> [!IMPORTANT]
> **You need the game.** The app contains no levels, pictures, music or sound of SANABI. It makes the phone version from the files of your own Steam copy. No copy yet? [Get SANABI on Steam](https://store.steampowered.com/app/1562700/).

## Features

- **Runs directly on the phone**, without an emulator
- **Touch controls** made for the hook: drag to aim, lift to fire. Move, resize, fade and hide the buttons as you like
- **Tutorials show the touch buttons**, in the story and in the DLC
- **Gamepad support**, with your own choice of buttons
- **Wide picture** that fills the screen of long phones, or the original 16:9
- **No FPS cap:** as fast as your screen can show, or a limit of 90, 60 or 30
- **Settings for your phone:** resolution, potato mode, FPS display, Vulkan or OpenGL ES
- **Snapdragon phones:** choose your own Turnip graphics driver (experimental, off by default)
- **Save games:** export and import them, also from the PC version
- **Private:** no ads, no internet access. Your PC files are only read, never changed

## What you need

- **Game:** SANABI for Windows from Steam, **version 1.3.53** (Steam build 21675470), without mods
- **Phone:** 64-bit, Android 10 or newer, with 8 GB of memory. Phones with less are not tested
- **Free space:** about 8 GB while converting, about 4 GB afterwards

### Which game version?

| | Needed |
|---|---|
| Game version | **1.3.53**, shown in the bottom right corner of the title menu |
| Steam build ID | **21675470** |
| Platform | Windows |
| Mods | None |
| Spin-off *A Haunted Day* | Nothing extra to download: its files come with the game |

Let Steam update the game before you copy the files. Other versions do not work: the app checks the files and tells you if they do not fit. If Steam gets a newer version than 1.3.53, the app needs an update first.

So far the app is tested on **one phone, a Google Pixel 9a**.

## Install

1. **Find the game on your PC.** Check that it is version 1.3.53. In Steam, right-click SANABI, then **Manage** and **Browse local files**.
2. **Copy the whole folder `SNB_Data`** to your phone, into a new folder such as `Documents/SANABI`. Android does not let apps open the `Download` folder itself.
3. **Download the APK** from the [releases page](../../releases), install it and open the app.
4. Tap **Choose game folder**, choose that folder and wait for the conversion.
5. Tap **Play**.

You can delete the copied PC files afterwards. Some updates need them again.

> [!WARNING]
> **To update, install the new APK over the old one.** Uninstalling the app deletes your saves. **Save games** and **Export saves** in the app make a backup.

## For developers

| Folder | Content |
|---|---|
| `src/launcher` | The app's start screen: finds the game files, converts them, starts the game |
| `src/converter` | The converter: reads Unity 2019.4 packs, changes picture formats, copies the rest as it is |
| `src/pack` | `recipe.py` lists where the program's pictures are in the PC files, so the app does not have to contain them; `pack_launcher.py` packs the app |
| `src/driver` | Loads the player's own Vulkan driver, with [libadrenotools](https://github.com/bylaws/libadrenotools) |
| `src/touch` | Touch and gamepad controls, icons, wide picture, settings and speed fixes |

The code is here to read and reuse. It does not build into a game by itself: it refers to parts of the game that are not included.

## Licence

The code and documents in this repository are under the [MIT License](LICENSE). It does **not** cover:

- SANABI itself: its name, story, pictures, music, sound and program code belong to their owners
- the finished app (APK) as a whole: it also contains program parts of the game and of other companies: see [LICENCES-THIRD-PARTY.txt](LICENCES-THIRD-PARTY.txt)

---

SANABI is made by WONDER POTION. This is a free fan project. It is not made or supported by WONDER POTION or the publisher, so please do not ask them for help with it. If they ask for it, the project is taken down.
