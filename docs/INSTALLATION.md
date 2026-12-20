# Installation and troubleshooting

```text
THE COIN GAME VR — v0.0.92
Windows x64 package, 2026-12-20. Original mod: Hoshi82.
Motion expansion adapted from BamaSuperman; see CREDITS.md and license notices.
Included mod revision: exact user-tested 0.0.89 Arcade Test C.

REQUIREMENTS AND INSTALLATION
1. Install Microsoft Visual C++ v14 Redistributable X64 separately:
   https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist/
   https://aka.ms/vc14/vc_redist.x64.exe
2. Close the game. Back up existing mod files and settings.
3. Extract TheCoinGameVR-v0.0.92-Windows-x64.zip into the folder containing
   TheCoinGame.exe. Keep the folder structure. MelonLoader 0.7.3 is INCLUDED;
   you do not need to download MelonLoader separately. VC++ DLLs are NOT included.
4. Updating from an older mod: replace BOTH Mods/TheCoinGameVR.dll and
   TCGVR_OpenXR.dll. Keep/merge the supplied loader files too. Replacing just
   the managed DLL leaves the old native bridge without motion exports.
5. Start the headset/OpenXR runtime and run the game normally through Steam.
   VR starts automatically when ready. Do not install GitHub's Source code ZIP.

INPUT AND SETTINGS
F6 cycles Auto, Classic and Motion. Auto changes on deliberate input, not pose
movement. Gamepad / mouse+keyboard remain supported. Auto detects XInput and
common keyboard/mouse actions; use Classic explicitly for other gamepads.
Both motion controllers must be tracked. Release all controls after switching
input modes or recovering tracking. A short notification names the active mode
and the motion binding layout. F5 toggles VR; F9 / Xbox View (Back) recenters yaw.

Click both thumbsticks together to open VR Settings, including in Classic mode.
Choose Arcade calibration to adjust individual cabinets. Controller bindings selects
Left/Right button roles; Action hand & pointer selects the physical aiming/holding hand.
Set both to Left or both to Right for a standard setup. Single action-side stick
click + release is Use, including mounting the bicycle. The trigger is Grab.
Hand tilt down defaults to +30 degrees for Index; adjust in 5-degree steps.
0 degrees restores the earlier model angle. Positive means downward.
Full controls, context actions and a labeled Index image are in TheCoinGameVR_Docs.

TROUBLESHOOTING
If motion does not respond, verify both DLLs were updated, controller tracking is
valid, and controls have been released to neutral. Select Motion explicitly with
F6 if Auto does not pick up your device. F8 deliberately switches head/hand aim.
For a problem press F11 once in that state, then exit and keep MelonLoader/Latest.log.
F12 adds technical diagnostics. Include headset/runtime, game version, mode,
binding layout, action hand and reproduction steps. Review private paths before
sharing logs at https://github.com/Hoshi82/TheCoinGameVR/issues/new/choose

SCOPE AND LIMITATIONS
Tested integrated setup: The Coin Game 1.0.11, Unity 2022.3.62f3 Mono x64,
Windows 10, Bigscreen Beyond 2e, Valve Index controllers, SteamVR/OpenXR.
On-foot actions, hands/card, hand tilt, layout switching, golf cart and bicycle
mounting were confirmed. Bicycle driving/post-vehicle roomscale and all arcade
games are not exhaustively verified. Other headset/controller/runtime setups,
Legacy and multiplayer compatibility are not established for this integration.
The upstream motion project reports its own Quest 3/VDXR tests, which do not
constitute tests of this build. A fresh second-PC/clean-install test is pending.
Some item visuals, animations, particles and stock collisions retain game logic.

ROLLBACK AND UNINSTALL
Exit the game, then restore your backed-up managed AND native DLLs together.
If removing the mod completely, remove Mods/TheCoinGameVR.dll and TCGVR_OpenXR.dll.
If MelonLoader is not needed by other mods, restore the pre-mod installation or
remove its version.dll bootstrap and MelonLoader folder after backing them up.
Do not delete shared loader files when another mod depends on them. Settings live
in UserData/MelonPreferences.cfg; retain them or restore your own backup. No saves
are bundled or overwritten by this package. Game-file verification alone does
not necessarily remove extra mod files.

CREDITS
Special thanks to BamaSuperman for building and sharing the motion expansion:
https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls
MIT license and original notices are retained. MelonLoader/OpenXR/dependencies
keep their own licenses. Full credits and notices are in TheCoinGameVR_Docs.
```
