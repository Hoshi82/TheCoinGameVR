# The Coin Game VR

A community OpenXR PC VR mod for **The Coin Game**, by **Hoshi82**, developed with
support from Codex. Play with **gamepad / mouse and keyboard**, or choose optional
**6DoF motion controllers**. Left-handed and right-handed layouts are available.

**[Download latest release](https://github.com/Hoshi82/TheCoinGameVR/releases/latest)** ·
**[Installation](docs/INSTALLATION.md)** · **[Controls](docs/CONTROLS.md)** ·
**[Report a problem](https://github.com/Hoshi82/TheCoinGameVR/issues/new/choose)**

## Thanks to BamaSuperman

**Special thanks to BamaSuperman for building and sharing the
[motion-control expansion](https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls). This release builds on that work, which
made optional tracked-controller support much faster to bring into The Coin Game VR.**
BamaSuperman's motion implementation is reused and adapted under MIT; its original
license is retained. See [credits](CREDITS.md) and [source provenance](docs/MOTION_PROVENANCE.md).

## Motion controller features

- Optional tracked-controller input with Auto / Classic / Motion modes.
- Independent **Action hand** and **Controller bindings** settings for left/right play.
- Valve Index controls, tracked hands, hand-directed aiming and grabbing.
- Hand-aligned item/card visuals and adjustable hand-model tilt.
- An in-game VR settings panel, comfort/turning options and input notifications.
- Motion adaptations for supported arcade interactions, phaser aiming and swing-powered games.

Gamepad and mouse/keyboard remain usable. Existing automatic VR startup, recentering,
scene restoration, 16:9 menus and runtime-recommended eye resolution are retained.

## Install or update

1. Install the **Microsoft Visual C++ v14 Redistributable — X64** from
   [Microsoft's official page](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist/).
2. Close the game and back up any existing mod/loader installation.
3. Download the ZIP file ending in `-Windows-x64.zip` from the
   [latest release](https://github.com/Hoshi82/TheCoinGameVR/releases/latest).
4. Extract it into the folder containing `TheCoinGame.exe`, preserving its folders.
5. On update, replace **both** `Mods/TheCoinGameVR.dll` and `TCGVR_OpenXR.dll`.
   The previous native bridge does not provide the new motion-controller exports.
6. Start the headset/OpenXR runtime and launch the game normally through Steam.

**MelonLoader 0.7.3 is already included; no separate MelonLoader download is needed.**
Visual C++ runtime DLLs/installers, the game, settings, saves and user logs are not
included. Do not install GitHub's automatically generated Source code archive.

## Choose your input

**F6** cycles **Auto → Classic → Motion → Auto**. A brief notification shows the
selected mode and active input family. Motion notifications also name the layout
in parentheses, for example **Motion Controllers (Left-handed bindings)**.

- **Auto** starts with classic input and switches on deliberate controller input.
  Head/controller movement alone does not change modes. Mouse clicks, common
  keyboard actions and XInput gamepad activity select classic input again.
- **Classic** uses gamepad / mouse and keyboard.
- **Motion** selects tracked-controller input. Both controllers must be tracked.

Release controller controls before activating motion; after switching modes or
recovering tracking, release them again to arm input safely. Automatic handoff is
deferred while a custom physics-grab prop is held; F6 explicitly releases it.
Auto is not universal non-XInput controller detection: use explicit Classic mode
when necessary. Settings persist in `UserData/MelonPreferences.cfg`.

## Index controller guide

![Valve Index left- and right-handed controller bindings](docs/images/Index-Controller-Guide-Left-Right.png)

**[Open full-size guide](docs/images/Index-Controller-Guide-Left-Right.png)** · **[Full controls and keyboard shortcuts](docs/CONTROLS.md)**

The guide shows the conventional setup: set **Action hand** and **Controller
bindings** to the same side. Bindings select buttons/sticks; Action hand separately
selects the physical hand that aims and holds objects. Changing one no longer
implicitly changes the other. The controller picture is an AI-generated illustration.

## VR settings

**Click both thumbsticks together** to open VR Settings. The movement-side stick
navigates/adjusts values; the action-button-side B button closes the panel. The
footer shows the correct physical side for the selected layout. A single click
of the action-side stick, released without the two-stick chord, invokes **Use** —
including **mounting the bicycle** when aimed at it.

Settings include smooth/snap turning, speed/angle, walk/teleport, walk speed,
tunnel vision, posture/height, input mode, action hand, controller bindings and
**Hand tilt down**. Hand tilt is a local visual wrist adjustment: positive degrees
tilt down; default **+30°** is the tested Index preset, and **0°** restores the
earlier model orientation. This visual correction does not change controller aim
rays, positions or stick turn axes. Vertical stick look is disabled by default.

## Requirements and tested scope

- The Coin Game for Windows x64; tested game **1.0.11**, Unity **2022.3.62f3**, Mono.
- Windows 10/11 x64, configured OpenXR runtime and headset software; tested Windows 10.
- Microsoft Visual C++ v14 X64, installed separately as above.

The integrated motion build was tested with **Bigscreen Beyond 2e + Valve Index
controllers + SteamVR/OpenXR**. The user confirmed on-foot interaction, grabbing,
card/hand alignment, hand tilt, layout switching, golf cart use and bicycle mounting.
This does not establish exhaustive testing of every arcade game, bicycle driving,
post-vehicle roomscale, collision case or controller reconnection scenario.

The reused project separately reports Quest 3/VDXR tests; **this integrated release
has not been tested here on Quest 3 or other headsets/controllers**. Only Index and
Touch interaction profiles are currently suggested; other controller families are
not guaranteed. Legacy game builds, multiplayer compatibility and a fresh second
PC are unverified. The assembled ZIP is checked automatically; it has not had a
separate clean-install headset test.

Hand-attached static meshes and the club card have visual adapters; original item
gameplay/colliders are retained. Not every item animation, particle effect, camera
attachment or throwing interaction has a dedicated motion adapter. Eligible custom
physics-grab props and the stock spring dragger have separate hand-driven paths.
The physical watch model remains hidden by default and has no off-hand relocation.

## Troubleshooting and diagnostics

Use **F11** once in a failing state, then keep `MelonLoader/Latest.log` after exiting.
Include headset/runtime, game version, input mode, action hand, binding layout and
reproduction steps in an issue. **F12** adds technical diagnostics. Review logs for
personal paths/private data before sharing; these keys can cause a brief hitch.
If a stock object stays on head aim, check whether **F8** selected head aim.
See [installation, rollback and troubleshooting](docs/INSTALLATION.md).

## Source, version identity and licensing

Both C# and C++ projects are included. See [building](docs/BUILDING.md). The
[build details](docs/BUILD_IDENTITY.json) list the package version, internal mod
version and SHA-256 checksums for the tested DLLs and ZIP file.

Original mod code and the adapted motion implementation are MIT licensed, with
preserved notices. Other bundled components retain their own licenses; the mod's
MIT license does not relicense MelonLoader/OpenXR or their dependencies.
See [LICENSE](LICENSE), [credits](CREDITS.md), [provenance](docs/MOTION_PROVENANCE.md)
and [third-party notices](THIRD_PARTY_NOTICES.md).

This community project is not affiliated with or endorsed by devotid, Valve, Unity,
Bigscreen, Lava Gang or Khronos. The game and all external headset/runtime software
are separate products, not bundled here.
