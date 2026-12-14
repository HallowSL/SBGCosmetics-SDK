# Getting Started

## What you need

- **Unity 6000.3.27f2**, the same version as the game. Bundles built with another version may not load. Install the **Windows Build Support (Mono)** module with it.
- **Super Battle Golf** with **BepInEx 5** and the **SBGCosmetics** plugin. A mod manager (Gale, r2modman, Thunderstore Mod Manager) works.

## Open the project

1. Clone or download this repository.
2. Open the folder in Unity Hub (**Add ▸ Add project from disk**) with 6000.3.27f2.
3. On first open, the SDK sets the project up for URP and Linear colour space. If that ever fails, run **SBG Cosmetics ▸ Project Setup (URP, Linear)**.

Already have a project? Copy `Assets/SBGCosmeticsSDK` into any URP project made with the same Unity version.

## Settings

Open **SBG Cosmetics ▸ Cosmetic Creator** and fill in the **Settings** section:

| Setting | What it's for |
|---|---|
| Game Folder | Where Super Battle Golf is installed |
| BepInEx Folder | Only needed for mod manager profiles. Mod manager profiles (Gale, r2modman, Thunderstore Mod Manager) are detected automatically. |
| Output Folder | Where built `.sbgcos` files go (default: `Builds/` next to `Assets`) |
| Default Author | Your name. It's filled into new cosmetics and makes their id `[author].[display name]` |
| Thunderstore Dependencies | Default dependencies for every Thunderstore zip (packs can add their own) |

## Reference rig

**SBG Cosmetics ▸ Create Reference Rig** builds the golfer's skeleton in its rest pose, with a simple box mannequin. Use it to place hats and to preview clothing and costumes. No game meshes are included.

**SBG Cosmetics ▸ Load Golfer From Game** (or the button in the Creator's Settings) swaps the box mannequin for the game's real golfer: body, shoes, head and face. It's read straight from your own game install each time the scene opens, so nothing from the game is copied into your project or the repository. Pick its skin colour with **Skin Color** on the reference rig. **SBG Cosmetics ▸ Use Box Mannequin** switches back.

**SBG Cosmetics ▸ Export Reference Rig FBX…** (needs the FBX Exporter package) writes it to FBX, so you can weight clothing to the real bone names in Blender.

## After a game update

1. In the plugin config, set `Developer.DumpGameData = true`, then start the game and open the customization menu.
2. In the SDK, click **Import Game Dump**.
3. If the golfer's bone order changed, re-bake your clothing and shoes.

Next: [Model Import](Model-Import)
