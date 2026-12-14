# SBGCosmetics SDK

A Unity SDK for making custom cosmetics for **Super Battle Golf**: hats, hair, face items, clothing, shoes, clubs, golf balls, face features, and full-body **costumes** that replace the whole golfer.

Custom items go through the game's own cosmetic system. They appear in the customization menu, are saved in loadouts, and sync in multiplayer to anyone with the same files.

You need the [SBGCosmetics plugin](https://github.com/HallowSL/SBGCosmetics-Plugin) installed in the game to load what you make.

## Quick start

1. Open this folder in **Unity 6000.3.27f2**, the game's version, with *Windows Build Support (Mono)* installed.
2. **SBG Cosmetics ▸ Cosmetic Creator** ▸ Settings: set your game folder and **Default Author**.
3. Drop a model into `Assets`. Its materials are switched to the toon shader, and characters get a Humanoid rig automatically.
4. Right-click the model ▸ **SBG Cosmetics ▸ Create Cosmetic From Model**.
5. Click **Validate**, then **Build & Install**, and start the game.

## Guides

See the **[Wiki](https://github.com/HallowSL/SBGCosmetics-SDK/wiki)** for full guides: model import, slots, variations, clubs and balls, costumes, jiggle bones and troubleshooting. The wiki pages also live in [`wiki/`](wiki).

### Updating the wiki

Run `publish-wiki.bat` (needs Git). It copies every page in `wiki/` to the GitHub wiki and pushes it. The first time, GitHub needs one page created by hand: open the repository's **Wiki** tab, click **Create the first page**, and save it.

## Layout

```
Assets/SBGCosmeticsSDK/
├─ Runtime/   cosmetic definitions and packs, reference rig, costume preview, retarget core (shared with the plugin)
├─ Editor/    Cosmetic Creator, model import, validator, builder, jiggle tools, skinned-mesh baker
├─ Shaders/   editor stand-in for the game's Custom/ToonShader
├─ Settings/  URP pipeline assets
└─ Data/      golfer rig, game cosmetics and shaders extracted from the game
```

## Credits

Made by **[HallowSL](https://github.com/HallowSL)**.
