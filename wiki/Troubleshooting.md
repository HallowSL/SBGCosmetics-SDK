# Troubleshooting

Start with the game log: `BepInEx/LogOutput.log` in the game folder or your mod manager profile. Lines from the plugin start with `[SBGCosmetics]`.

| Problem | Try |
|---|---|
| The item doesn't show up in the menu | Check that the plugin is installed and the `.sbgcos` file is under `BepInEx/plugins/`. Restart the game after **Build & Install**. |
| The item is invisible | Run **Validate**. Make sure the materials use a shader the game has (Toon or Lit). |
| A variation only changes part of the model | Set **Material Index** to -1, or add the other materials under **Other Materials**. |
| A variation turns the model black | The **Tint** is black. Set it to white. |
| A visible line where an overlay mesh (eyes, mouth) meets the body | Set the material's **Alpha Cutout** to Auto or On. |
| The model looks see-through | Switch its materials to the toon shader (**Prepare Model**) and rebuild. |
| A costume is hunched or bow-legged | Leave **Auto T-Pose** on, and check the bone mapping in **Rig ▸ Configure**. |
| A creature costume looks stretched or tiny | Use **FollowRig** mode and **Height** scale. |
| Held items are rotated oddly | Switch **Held Item Rotation**, or nudge with the hand offsets. |
| Jiggle on things that shouldn't move | Delete those entries, or **Clear** and **Find Jiggle Bones** again. |
| The Humanoid setup breaks a model | Set its rig back to Generic, then map it by hand or use **FollowRig**. |
| Nothing changes after updating the plugin source | Rebuild the plugin (`dotnet build -c Release`) with the game closed. |

Still stuck? Open an issue on the [SDK repository](https://github.com/HallowSL/SBGCosmetics-SDK/issues) with the game log and a screenshot.
