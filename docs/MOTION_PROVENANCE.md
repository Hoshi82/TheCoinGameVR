# Motion-control source provenance

Project: [The Coin Game VR Motion Controls](https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls) by BamaSuperman.
Imported source reference: [b88669c7e0c6b90a701ddafdfb44c3ed7b0ae5f4](https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls/tree/b88669c7e0c6b90a701ddafdfb44c3ed7b0ae5f4), 2026-11-27.
License at that exact reference: [MIT](https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls/blob/b88669c7e0c6b90a701ddafdfb44c3ed7b0ae5f4/LICENSE).
The upstream license is preserved verbatim in
[`BamaSuperman-MotionControls-MIT.txt`](../third_party_licenses/BamaSuperman-MotionControls-MIT.txt).
The original copyright and MIT permission/warranty notice are not removed.

## Reused and adapted implementation

The following files contain code carried over from or adapted from that source:

- `TheCoinGameVR/Class1.cs`: motion interop, lifecycle/render hooks and existing VR foundation.
- `TheCoinGameVR/MotionControls.cs`: controller samples, Rewired input hooks,
  hand-directed interaction, custom physics grab and tracking/world conversion.
- `TheCoinGameVR/VrTrackedHands.cs`: tracked arm models and arm posing.
- `TheCoinGameVR/VrArcadeAim.cs`: phaser and Power Puck aiming.
- `TheCoinGameVR/SkeeBallMotion.cs`, `SuperHoopsMotion.cs`, `CoinPusherButton.cs`:
  arcade-specific motion adaptations.
- `TheCoinGameVR/VrComfortSettings.cs`, `VrTurning.cs`, `VrWristwatch.cs`,
  `VrTutorialPanels.cs`: settings, turning, comfort options, watch UI and tutorial handling.
- `TCGVR_OpenXR/OpenXRBridge.cpp`: OpenXR action set, controller poses/actions,
  sampling and controller interop exports, in addition to the existing native VR foundation.
- Solution/project files include the additional managed modules and references.

## Integration changes in this project

Added optional Auto/Classic/Motion input, separate action-hand and button-layout
selection, Index bindings, safe input handoffs, mode notifications, left-hand item
visuals and card fitting, stock DragRigidbody pickup/holding redirection, and local
hand-model tilt. The additional helpers include MotionInputPolicy, VrInputToast,
MotionControlGate, MotionActionTransitions, MotionDiagnostics, VrHeldItems,
VrHeldItemMath, VrHandPoseMath, StockHandDrag and StockDragIL.
Existing fork modules were also modified to use the selected hand roles and to
preserve classic input behavior. This is an integration into Hoshi82's existing
repository, not a claim of independently creating BamaSuperman's motion expansion.

The source snapshot was reviewed and built locally. BamaSuperman's README reports
Quest 3/Virtual Desktop/VDXR tests of that separate project; those tests do not
establish compatibility of this integrated release. The v0.0.91 integration was tested with
Bigscreen Beyond 2e and Valve Index controllers as described in the main README.

## Arcade updates in v0.0.92

Additional source from [BamaSuperman v1.3.0-preview.2](https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls/releases/tag/v1.3.0-preview.2), December 8, 2026.
The uploaded [source ZIP](https://github.com/BamaSuperman/The-Coin-Game-VR-Motion-Controls/releases/download/v1.3.0-preview.2/TheCoinGameVR-MotionControls-v1.3.0-preview.2-source.zip)
has SHA-256 `1c86c49e8366b6fb6cac54e72757e65ae3779d5b0e110129e4092b35c32a3201`.
The Git tag alone lacks the complete arcade changes. The ZIP license matches the retained upstream MIT text byte for byte.

Adapted VrArcadeThrow, VrArcadeAim, VrTrackedHands, VrComfortSettings,
SkeeBallMotion, SuperHoopsMotion, MotionControls, Class1, the managed project
and OpenXRBridge. The integration uses the selected action hand, mirrors lateral
offsets and tool yaw/roll, keeps Index force bindings, and clears throw and tool
state on input handoffs. The release also includes VR settings access in Classic mode, layout-specific cursor prompts and a tracked Skee-Ball ready pose.
