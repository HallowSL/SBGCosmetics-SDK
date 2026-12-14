# Making a Cosmetic

## 1. Create the definition

Right-click your model in the Project window ▸ **SBG Cosmetics ▸ Create Cosmetic From Model**. It's at the top of the menu. You can also use **Create ▸ SBG Cosmetics ▸ Cosmetic Definition**.

The SDK guesses the slot:

| Model | Slot |
|---|---|
| Humanoid rig, or a skinned mesh with 15+ bones | Costume |
| Skinned to the golfer's bones | Clothing (or Shoes if the name says shoe/boot), baked right away |
| Name contains club / bat / putter | Club |
| Name contains ball | Golf ball |
| Name contains hair, glass / mask / eye, beard / mustache, head | Hair, Face, FaceLower, Head |
| Anything else | Hat |

Change the **Category** if the guess is wrong.

## 2. Fill it in

The definition opens in the **Cosmetic Creator** (**SBG Cosmetics ▸ Cosmetic Creator**). You can also edit it in the Inspector.

- **Id** is always `[author].[display name]` and updates itself. Set your name once as **Default Author** in Settings.
- **Display Name, Description, Author**: shown in the game's tooltip when you hover the item.
- **Icon**: click **Render Icon** for a 128×128 transparent icon, or assign your own.
- **Look ▸ Materials**: per material, choose the shader mode (Toon, Lit, Keep, or a game shader), **Skin Tint**, and **Alpha Cutout**.
- **Variations**: extra colour dots. See [Variations](Variations).
- **Translations**: names and descriptions for other game languages.

## 3. Check it

- **Validate** lists problems: wrong placement, bad bone counts, a missing Humanoid avatar, black tints, missing materials, and scripts (which won't load in the game).
- **Preview in Scene** shows it on the reference golfer. Costumes get a live preview that runs the same code as the game.

## 4. Build

- **Build & Install** writes the `.sbgcos` file and copies it into the game's `BepInEx/plugins/SBGCosmetics_Custom/`. Restart the game to see it.
- **Build Thunderstore Zip** makes a package ready to upload, with `manifest.json`, `README.md`, `CHANGELOG.md` and `icon.png`.

**Cosmetic Packs** (**Create ▸ SBG Cosmetics ▸ Cosmetic Pack**) put several cosmetics into one file and one Thunderstore package, with a changelog.

If your pack needs other Thunderstore mods, add them to the pack's **Dependencies** list as `Author-Name-1.2.3`. They're added to the default dependencies from the Creator window's Settings (BepInEx and SBGCosmetics). The pack inspector shows the final list that goes into the zip.

Next: [Slots](Slots)
