# Jiggle Bones

Costume parts the golfer's animation doesn't move, like tails, hair, ears, breasts and cloth, can spring and sway.

## Finding them

- **Auto Find** (on by default) looks for jiggle bones whenever the costume's model changes, and again at build time if the list is empty. It only adds bones that aren't listed yet, so your own entries and tweaks stay.
- **Find Jiggle Bones** runs it now. **Clear** empties the list.
- It recognises names like tail, hair, ear, skirt, cape, breast and ribbon, and picks a preset for each.
- It skips skeleton bones, face bones (eyelids, jaw, …) and weapons and props (sword, gun, shield, sheath, …).
- It never adds a bone the golfer's animation already drives.

Check the list after Auto Find, and delete anything that shouldn't move.

## Each entry

| Field | What it does |
|---|---|
| **Bone** | The first bone of the part. Click ▾ to pick from the model's free bones. |
| **+ children** | Also jiggle everything under it (tails, hair strands). |
| **Preset** | Fills in the values below. Changing a value switches to Custom. |
| **Stiffness** | How hard it springs back. |
| **Damping** | How quickly the wobble dies down. Low = bouncy. |
| **Gravity** | How much it droops (0.3 ≈ 17° below its rest pose). |
| **Max Angle** | The furthest it can swing, in degrees. |
| **Inertia** | How much it lags when the golfer moves. 0 = moves with the body. |

## Presets

| Preset | Stiffness | Damping | Gravity | Max Angle | Inertia |
|---|---|---|---|---|---|
| Soft | 0.45 | 0.40 | 0 | 40 | 0.35 |
| Bouncy | 0.40 | 0.20 | 0 | 30 | 0.45 |
| Stiff | 0.75 | 0.50 | 0 | 20 | 0.25 |
| Floppy | 0.25 | 0.40 | 0.35 | 55 | 0.40 |
| Tail | 0.45 | 0.40 | 0.30 | 35 | 0.30 |
| Hair | 0.55 | 0.45 | 0.10 | 30 | 0.30 |
| Long Hair | 0.35 | 0.45 | 0.25 | 45 | 0.35 |
| Ears | 0.75 | 0.50 | 0 | 20 | 0.25 |
| Antenna | 0.60 | 0.25 | 0 | 25 | 0.30 |
| Breasts | 0.65 | 0.30 | 0.05 | 12 | 0.45 |
| Belly | 0.70 | 0.35 | 0 | 8 | 0.40 |
| Butt | 0.70 | 0.30 | 0 | 10 | 0.40 |
| Cloth | 0.40 | 0.50 | 0.30 | 40 | 0.30 |
| Cape | 0.25 | 0.50 | 0.40 | 60 | 0.35 |
| Accessory | 0.30 | 0.40 | 0.40 | 50 | 0.40 |

Turn on **Play** in the costume preview to see the jiggle in the editor. **Refresh Preview** applies list changes.

Next: [Troubleshooting](Troubleshooting)
