# Controls

## Recover controller input

During unpaused VR gameplay, release both sticks and then click them together.
In Classic, this opens VR Settings on **Input mode** without enabling motion gameplay.
Release both sticks again, choose Auto or Motion and close the panel with B.
From Classic, pressing F6 once selects Motion and pressing it twice selects Auto.

**Action hand & pointer** controls the world, watch and settings pointers as well
as held items. **Controller bindings** controls buttons and sticks separately.
A trigger click outside the panel no longer changes the highlighted setting.

## Interaction hints

In Motion mode the VR cursor tips use the button layout. **LT / RT** means the
left or right trigger for interacting and grabbing. **LG / RG** means grip for
inventory pickup. **LS / RS** means stick click for using an item. Classic keeps
the original game hints. The action hand determines where the ball and pointer appear.

## Standard Index layouts

Bindings select button/stick roles independently of the physical Action hand.
For standard left-handed play choose Left for both settings; for right-handed
play choose Right for both. Switching layouts releases motion input and requires
controls to return to neutral. Hands remain anatomically left/right.

| Control | Left bindings | Right bindings |
| --- | --- | --- |
| Interact / physical grab / throttle | Left trigger | Right trigger |
| Inventory pickup | Left grip squeeze | Right grip squeeze |
| Confirm / jump / handbrake | Left A | Right A |
| Cancel / exit machine or vehicle | Left B | Right B |
| Turn / watch tabs | Left thumbstick | Right thumbstick |
| Use / eat / drink / mount bicycle | Left stick click, then release | Right stick click, then release |
| Walk / menu navigation | Right thumbstick | Left thumbstick |
| Run / brake | Right trigger | Left trigger |
| Watch menu | Right grip squeeze | Left grip squeeze |
| Arcade card | Right A | Left A |
| Game menu | Right B | Left B |
| Teleport, when selected | Hold right stick click to aim, release | Hold left stick click to aim, release |
| VR settings | Click both sticks together | Click both sticks together |

Grip means a deliberate squeeze, using Index pressure rather than finger closure
alone. Actions depend on the game's active input map and context; they do not all
execute at once. Arcade contexts also use the two grips for machine buttons and
the card-side A for applicable machine nudge actions. Touchpads are unassigned.

The settings chord suppresses single-stick item use. Vertical stick look starts
disabled. To use a bicycle, aim at it with the selected Action hand and click/release
the action-button-side thumbstick: the trigger is Grab, not Use.

## Keyboard and classic input

| Key | Action |
| --- | --- |
| F5 | Toggle VR |
| F6 | Cycle Auto / Classic / Motion |
| F9 / XInput View (Back) | Recenter headset yaw |
| F11 | Detailed interaction/controller snapshot |
| F12 | Technical diagnostics |
| F1 | Cycle smooth / snap / stock turning |
| [ / ] | Adjust turn speed or snap angle |
| End | Toggle SkeeBall swing / stock meter |
| F4 | Toggle Super Hoops motion power |
| F7 | Toggle custom physics-grab path |
| F8 | Explicitly switch hand / head interaction aim |
| F10 | Toggle seated stick pitch, disabled initially |
| Home | Toggle tracked arm models |
| Insert | Toggle physical watch model, hidden initially |
| F2 | Toggle stereo sky dithering suppression |
| F3 | Toggle VR tutorial-panel suppression |

Classic mode keeps the game's normal gamepad and mouse/keyboard controls.
XInput View/Back support is not a universal mapping for every gamepad. Use Steam
Input to expose an Xbox-compatible device when appropriate.

![Index controller guide](images/Index-Controller-Guide-Left-Right.png)

## Arcade calibration

In Motion mode click both sticks, open **Arcade calibration**, then choose the cabinet.
Use the movement stick to select a row and adjust its value, or point and press the
interaction trigger. **Reset cabinet** restores the selected preset. **Back** returns
to VR Settings. Closing settings saves changes. Grip sideways, yaw and roll are
mirrored for the left action hand. The button layout is independent.

- **Larry’s Skee-Ball and UFO SkeeBowl** use separate grip presets. The ready ball follows the action hand before you press the trigger. Hold Interact, swing and release to roll low along the lane.
- **Down a Bot, Iceberg Bounce and Just Toss It** use a tracked ball. Adjust grip, aim and strength. Twisting the wrist can move the ball relative to the visible hand.
- **Whac-a-Bot** tracks the hammer. Adjust grip, yaw and pitch.
- **Shoot the Star** tracks the BB gun. Adjust grip, yaw, pitch and barrel roll.
- **Big Bass Wheelin’** uses a motion pull. Hold Interact, swing and release. Strength is adjustable.
- **Bumper Cars** uses the stock seat baseline plus **Play posture** and **Height offset** in the main panel.
- In Motion mode use the keyboard leaderboard binding to open the leaderboard.

The test build also includes the upstream changes to Super Hoops shot power and Power Puck aim.
Balloon Time, Basketball Shot, Islandtime Raceway and Duck Pool remain disabled as in preview.2.
