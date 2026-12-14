# Model Import

The first time you drop a model (FBX, OBJ, …) into the project, the SDK prepares it for you:

- **Materials:** embedded textures and materials are extracted into the model's own folder. Each extracted material is switched to `Custom/ToonShader`, the editor stand-in for the game's toon shader. It keeps:
  - the main texture and colour
  - the normal map
  - emission
  - alpha clip
  - backface culling
- **Rig:** rigged characters (a skinned mesh with 15 or more bones) are set to **Humanoid**. If Unity can't map the bones, which often happens with creatures, the model goes back to **Generic** and the Console says so. You can then map it yourself in **Rig ▸ Configure**.

Each model logs a line in the Console, for example:

`[SBG Cosmetics] Prepared 'Squall.fbx': Humanoid avatar, 4 material(s) extracted, 4 material(s) switched to the toon shader.`

## Only once

A model is marked as prepared after its first import, so later reimports never undo your own changes to its rig or materials.

## Menus

- **SBG Cosmetics ▸ Auto-Prepare Imported Models** turns automatic preparing on or off. It's on by default.
- Right-click a model ▸ **SBG Cosmetics ▸ Prepare Model (Toon Materials + Humanoid)** runs it by hand, also on models that were prepared before or imported before the SDK.

Materials stored inside other assets, and anything inside the SDK folder, are never changed.

Next: [Making a Cosmetic](Making-a-Cosmetic)
