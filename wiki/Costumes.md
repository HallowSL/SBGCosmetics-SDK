# Costumes

A costume replaces the whole golfer with your own character and plays the golfer's animations on it.

## The model

- Use a rigged character with a **Humanoid** avatar (Mixamo, VRoid/VRM, game rips, …). [Model Import](Model-Import) sets this up for you.
- Make sure Unity mapped the bones correctly (**Rig ▸ Configure**). For creatures Unity can't map, map them by hand.
- A-pose or crouched models are fine: **Auto T-Pose** fixes them (below).

## Settings

| Setting | What it does |
|---|---|
| **Mode** | **Muscle**: Unity Humanoid retargeting, best for human-shaped characters. **FollowRig**: copies bone rotations and keeps the model's own proportions; use it for creatures, chibis and mascots. |
| **Scale Mode** | **Height** (best default): the same height as the golfer. **Hips / Head**: match that joint's height. **None**: the model's own size. |
| **Scale / Offset** | Extra size and position adjustment. |
| **Auto T-Pose** | On by default. Rebuilds the avatar from a T-pose (arms out, legs straight) before retargeting. This fixes models exported in an A-pose, which otherwise come out hunched and bow-legged. |
| **Held Items Follow Hands** | Moves the club and held items onto the costume's hands. |
| **Held Item Rotation** | **Game**: items keep the golfer's angle and only move to the costume's hand (best for creatures). **Hand**: they also turn with the costume's hand. |
| **Right / Left Hand Offset** | Nudges held items, in metres. Items are moved out to fit big hands automatically. |
| **Jiggle Bones** | Tails, hair, ears and cloth. See [Jiggle Bones](Jiggle-Bones). |

Costumes also grow with the Jumbo Burger, and get the game's stealth and outline effects.

## Skin colors

The 8 skin-colour dots under the golfer can change a costume:

- **Skin Colors**: per dot, swap a material for another material, a different texture, and/or a colour.
- **Default Swatch**: the dot that shows the costume's own materials.
- **Hide Unused Skin Colors**: hides dots the costume doesn't use.
- Materials with **Skin Tint** on are tinted by the game's own skin colour.

## Preview

**Preview in Scene** puts the costume on the reference golfer, using the same code as the game. Drop any Humanoid animation into **Test Clip** to watch it move. Click **Apply Costume Settings to Preview** after changing settings.

## Rigs with loose bones

Some rigs hang parts (coat tails, belts) off a bone that sits **beside** the hips instead of under them. The plugin pins those bones to the hips so they move with the body. The game log shows how many it pinned.

Next: [Jiggle Bones](Jiggle-Bones)
