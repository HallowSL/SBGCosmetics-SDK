# Slots

| Slot | What to make |
|---|---|
| **Hat, Hair, Head, Face, FaceLower** | A prefab with MeshRenderers, placed in golfer space on the reference rig (hats sit around 1.4–1.8 m up). **Model Disable** hides the golfer's own parts (for example Hair under a helmet). **Allowed Cosmetics** says which other head slots may stay on. |
| **Clothing / Shoes** | A mesh weighted to the golfer's bone names, then **Bake Skinned Mesh**. Baking re-orders it into the game's bone order (64 bones for the body, 67 for shoes). Extra bones like skirts and capes are merged into their nearest golfer bone. |
| **Club** | A mesh with the grip at the origin and the shaft along +Z. **Auto Align Club** and **Fit To Game Size** can do this for you. See [Clubs and Balls](Clubs-and-Balls). |
| **Golf ball** | A mesh. **Fit To Game Size** and **Center On Origin** size it like the game's balls (about 0.3 m across). |
| **Eyes, Mouth, Brows, Cheeks** | A texture and mask drawn on the golfer's face. Eyes can be *Cyclops*. |
| **Costume** | A full character that replaces the golfer. See [Costumes](Costumes). |

## Placing head items, clubs and balls

Click **Preview in Scene**: the model appears on the reference golfer (head, right hand, or next to it for balls) and is selected. Move it with **W**, turn it with **E** and scale it with **R**, using Unity's normal tools. The cosmetic's **Placement Position**, **Placement Rotation** and **Model Scale** fields follow as you drag; editing the fields moves the preview too.

- **Fit to Head** (head slots) scales and places the model where the game's own items of that slot sit: hats on top, glasses on the eyes, and so on. Fine-tune it afterwards in the preview.
- **X / Y / Z +90°** turn the model a quarter; **Reset Placement** undoes everything.
- Clubs: the placement is added on top of **Auto Align Club**. Balls: it's around the ball's centre.

Costumes use the body (Clothing) slot over the network and have their own **Costume** tab in the Outfit menu. Picking **None** there gives you the default clothes back.

Next: [Variations](Variations)
