# Variations

Variations are the coloured dots under an item in the customization menu. Every slot except Costume can have them. There's no practical limit; the game itself uses up to 13.

Each variation has:

| Field | What it does |
|---|---|
| **Button Color** | The dot's colour in the menu. The Inspector shows a preview of the dot row. |
| **Tint** | Multiplies the material colour. White leaves it unchanged. |
| **Emissive** | Glow colour. |
| **Texture** | Replaces the main texture. |
| **Material Index** | Which material slot Tint / Texture / Emissive apply to, counting from 0. **-1 = every material.** |
| **Other Materials** | More texture swaps for the same dot, one per material (for example body + eyes). |

Tips:

- If a variation only changes part of the model, check **Material Index**. Use **-1** to change every material.
- Materials with the same name on different meshes of the model all change together.
- The first variation is the item's default look.

## Alpha cutout

For overlay meshes such as eyes, mouths, decals and leaves, set **Alpha Cutout** on the material row (Look ▸ Materials):

- **Auto** (default): turned on when the texture really has see-through pixels.
- **On / Off**: force it.

This removes the visible seams where an overlay mesh sits on the body.

## Skin colours

The 8 skin-colour dots under the golfer only show up for items that use them:

- On a material, turn on **Skin Tint** to tint it with the golfer's skin colour.
- On costumes, see [Costumes ▸ Skin Colors](Costumes#skin-colors).

Next: [Clubs and Balls](Clubs-and-Balls)
