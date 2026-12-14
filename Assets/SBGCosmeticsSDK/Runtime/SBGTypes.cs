using System;
using System.Collections.Generic;
using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>Where the cosmetic goes. Mirrors the game's PlayerCosmeticsMetadata.Category plus Costume (full body).</summary>
    public enum SBGCategory
    {
        Hat, Hair, Head, Face, FaceLower, Clothing, Shoes, Club, Golfball, Eyes, Mouth, Brows, Cheeks, Costume
    }

    public enum SBGTeams { Both, Red, Blue, Neither }

    /// <summary>PlayerCosmeticObject.ModelSlot (head-slot models).</summary>
    [Flags]
    public enum SBGModelSlot
    {
        None = 0, Head = 1, Hair = 2, Hat = 4, Face = 8, Ears = 16, FaceLower = 32,
    }

    public enum SBGShaderMode
    {
        /// <summary>The game's Custom/ToonShader with the base game's toon settings (recommended).</summary>
        Toon,
        /// <summary>The game's URP/Lit.</summary>
        Lit,
        /// <summary>Leave the material alone (custom shader inside the bundle).</summary>
        Keep,
        /// <summary>Bind a game shader by name.</summary>
        Custom,
    }

    public enum SBGRetargetMode { Muscle, FollowRig }
    public enum SBGScaleMode { Hips = 0, Head = 1, None = 2, Height = 3 }

    [Serializable]
    public class SBGVariation
    {
        [Tooltip("Colour of this variation's dot in the cosmetics menu.")]
        public Color menuColor = Color.white;
        [Tooltip("Multiplies the material colour (white = unchanged).")]
        public Color tint = Color.white;
        public Color emissive = Color.black;
        [Tooltip("Replaces the main texture of the material at Material Index (-1 = every material).")]
        public Texture2D texture;
        public Texture2D emissiveTexture;
        [Tooltip("Which material slot of the model Texture/Tint/Emissive apply to, counting from 0 in the renderer's material list. -1 = every material.")]
        public int materialIndex = -1;
        [Tooltip("More texture swaps for this same dot, one per material (e.g. body + eyes).")]
        public List<SBGVariationTexture> otherMaterials = new List<SBGVariationTexture>();
        public SBGTeams teams = SBGTeams.Both;
        public bool allowedInFreeForAll = true;
        // new list entries come in zeroed (black tint, slot 0); this marks the ones that got their defaults
        [SerializeField, HideInInspector] internal bool initialized;
    }

    [Serializable]
    public class SBGVariationTexture
    {
        public Material material;
        public Texture2D texture;
    }

    [Serializable]
    public class SBGMaterialRow
    {
        public Material material;
        public SBGShaderMode shader = SBGShaderMode.Toon;
        [Tooltip("Shader name for Custom mode (must exist in the game).")]
        public string customShader = "";
        [Tooltip("Toon: tint with the golfer's skin colour (uses _TintMask, white = fully tinted).")]
        public bool skinTint;
        [Tooltip("Toon: cut out see-through pixels of the main texture (overlay meshes like eyes, mouths, decals, leaves).\nAuto = on when the texture actually has transparent pixels.")]
        public SBGAlphaMode alphaCutout = SBGAlphaMode.Auto;
        [Range(0.01f, 0.99f)] public float alphaCutoff = 0.5f;
        [Tooltip("Toon: multiplies the emissive map's glow. 1 = as painted, 2-4 = clearly lit up, 0 = no glow.")]
        [Range(0f, 10f)] public float emissionStrength = 1f;
        [SerializeField, HideInInspector] internal bool initialized;

        /// <summary>A URP Lit / Simple Lit material set to Surface Type: Transparent (glass, visors, bubbles).</summary>
        public static bool IsTransparentLit(Material m)
        {
            if (m == null || m.shader == null) return false;
            var n = m.shader.name;
            return (n.StartsWith("Universal Render Pipeline/Lit") || n.StartsWith("Universal Render Pipeline/Simple Lit"))
                   && m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f;
        }

        /// <summary>True when Toon is picked for a transparent Lit material: it's built as Lit, since the game's toon shader is always solid.</summary>
        public bool KeptOnLit => shader == SBGShaderMode.Toon && IsTransparentLit(material);

        public string ResolveShader()
        {
            if (KeptOnLit) return "Lit";
            switch (shader)
            {
                case SBGShaderMode.Lit: return "Lit";
                case SBGShaderMode.Keep: return "Keep";
                case SBGShaderMode.Custom: return string.IsNullOrWhiteSpace(customShader) ? "Keep" : customShader.Trim();
                default: return "Toon";
            }
        }
    }

    [Serializable]
    public class SBGCostumeSettings
    {
        [Tooltip("Muscle: Unity Humanoid retarget, best for human-shaped models.\nFollowRig: copies bone rotations and keeps the model's own proportions (creatures, chibis, mascots).")]
        public SBGRetargetMode mode = SBGRetargetMode.Muscle;
        [Tooltip("How the model is sized against the golfer.\nHeight: same overall height as the golfer (best default).\nHips / Head: match that joint's height (Hips makes short-legged creatures huge).\nNone: the model's own size.")]
        public SBGScaleMode scaleMode = SBGScaleMode.Height;
        public float scale = 1f;
        public Vector3 offset;
        [Tooltip("Rebuild the model's Humanoid avatar from a T-pose (arms out, legs straight) before retargeting. Fixes models exported in an A-pose or crouched, which otherwise come out hunched and bow-legged. Same as Unity's Configure ▸ Enforce T-Pose, done for you.")]
        public bool autoTPose = true;
        [Tooltip("Move the club and held items onto the model's hands.")]
        public bool heldItemsFollowHands = true;
        [Tooltip("Game: held items keep the golfer animation's angle and only move to the costume's hand (best for creatures).\nHand: they also turn with the costume's hand bone.")]
        public SBGHeldItemRotation heldItemRotation = SBGHeldItemRotation.Game;
        public bool showClub = true;
        public Vector3 rightHandRotation;
        public Vector3 leftHandRotation;
        [Tooltip("Nudge held items in the right hand (metres). Items are already moved out to fit big hands automatically.")]
        public Vector3 rightHandOffset;
        [Tooltip("Nudge held items in the left hand (metres).")]
        public Vector3 leftHandOffset;

        [Tooltip("Per skin-colour swatch (the 8 colour dots under the golfer preview): swap materials, textures or colours.\nMaterials with 'Skin Tint' on (Look ▸ Materials) are also tinted by the game's own swatch colour.")]
        public List<SBGSkinColorVariant> skinColors = new List<SBGSkinColorVariant>();

        [Tooltip("Spring jiggle for parts the golfer's animation doesn't move: tail, ears, hair, cloth. Pick the first bone of each part.")]
        public List<SBGJiggleBone> jiggleBones = new List<SBGJiggleBone>();
        [Tooltip("Find jiggle bones automatically (tails, ears, hair, breasts, skirts, …) whenever the costume's model is set or changed, and at build time if the list is empty.\nOnly adds bones that aren't in the list yet; your own entries and tweaks are kept.")]
        [HideInInspector] public bool autoFindJiggleBones = true; // drawn next to 'Find Jiggle Bones'
        [Tooltip("The swatch that shows the costume's own materials (no swaps).")]
        public SBGSkinColor defaultSwatch = SBGSkinColor.Yellow;
        [Tooltip("Colour of the default swatch's dot while the costume is worn.")]
        public SBGButtonColorMode defaultButtonColorMode = SBGButtonColorMode.Auto;
        [Tooltip("Used in Custom mode. Picking a colour switches the mode to Custom.")]
        public Color defaultButtonColor = Color.white;
        [SerializeField, HideInInspector] internal Color lastDefaultButtonColor = Color.white;
        [Tooltip("Hide the colour dots this costume doesn't use (Default Swatch + the swatches listed above). Ignored when a material uses Skin Tint.")]
        public bool hideUnusedSkinColors = true;
    }

    /// <summary>The game's skin-colour swatches in menu order.</summary>
    public enum SBGSkinColor
    {
        Yellow = 0, Orange = 1, Red = 2, Lilac = 3, Pink = 4, LightBlue = 5, Blue = 6, Green = 7,
    }

    public enum SBGAlphaMode { Auto, Off, On }

    public enum SBGHeldItemRotation { Game, Hand }

    /// <summary>Old values (Custom..Floppy) keep their numbers so existing assets stay the same.</summary>
    public enum SBGJigglePreset
    {
        Custom, Soft, Bouncy, Stiff, Floppy,
        Tail, Hair, LongHair, Ears, Antenna, Breasts, Belly, Butt, Cloth, Cape, Accessory,
    }

    /// <summary>A bone (and optionally everything under it) that springs around: tail, ears, hair, cloth. Costumes only.</summary>
    [Serializable]
    public class SBGJiggleBone
    {
        [Tooltip("Exact name of a bone in the costume model: tail base, ear, hair root, skirt panel, …")]
        public string bone = "";
        [Tooltip("Also jiggle every bone under it (tails, hair strands). Bones the golfer's animation drives are never jiggled.")]
        public bool includeChildren = true;
        [Tooltip("Pick what the bone is; the values below are filled in for it. Changing a value switches to Custom.")]
        public SBGJigglePreset preset = SBGJigglePreset.Soft;
        [Tooltip("How hard it springs back to its rest shape.")] [Range(0f, 1f)] public float stiffness = 0.45f;
        [Tooltip("How quickly the wobble dies down. Low = bouncy.")] [Range(0f, 1f)] public float damping = 0.4f;
        [Tooltip("How much it droops: 0.3 hangs about 17° below its rest pose, 1 about 45° (limited by Max Angle).")] [Range(0f, 1f)] public float gravity = 0f;
        [Tooltip("Furthest it can swing away from its rest pose, in degrees. Keeps things from flailing.")] [Range(1f, 90f)] public float maxAngle = 40f;
        [Tooltip("How much it lags when the whole golfer moves (running, jumping, getting hit). 0 = moves with the body, 1 = full physics.")]
        [Range(0f, 1f)] public float inertia = 0.35f;
        [SerializeField, HideInInspector] internal bool initialized;

        public string Name => bone;

        public void ApplyPreset()
        {
            //                                     stiffness damping gravity maxAngle inertia
            switch (preset)
            {
                case SBGJigglePreset.Soft:      Set(0.45f, 0.40f, 0.00f, 40f, 0.35f); break;
                case SBGJigglePreset.Bouncy:    Set(0.40f, 0.20f, 0.00f, 30f, 0.45f); break;
                case SBGJigglePreset.Stiff:     Set(0.75f, 0.50f, 0.00f, 20f, 0.25f); break;
                case SBGJigglePreset.Floppy:    Set(0.25f, 0.40f, 0.35f, 55f, 0.40f); break;
                case SBGJigglePreset.Tail:      Set(0.45f, 0.40f, 0.30f, 35f, 0.30f); break;
                case SBGJigglePreset.Hair:      Set(0.55f, 0.45f, 0.10f, 30f, 0.30f); break;
                case SBGJigglePreset.LongHair:  Set(0.35f, 0.45f, 0.25f, 45f, 0.35f); break;
                case SBGJigglePreset.Ears:      Set(0.75f, 0.50f, 0.00f, 20f, 0.25f); break;
                case SBGJigglePreset.Antenna:   Set(0.60f, 0.25f, 0.00f, 25f, 0.30f); break;
                case SBGJigglePreset.Breasts:   Set(0.65f, 0.30f, 0.05f, 12f, 0.45f); break;
                case SBGJigglePreset.Belly:     Set(0.70f, 0.35f, 0.00f, 8f,  0.40f); break;
                case SBGJigglePreset.Butt:      Set(0.70f, 0.30f, 0.00f, 10f, 0.40f); break;
                case SBGJigglePreset.Cloth:     Set(0.40f, 0.50f, 0.30f, 40f, 0.30f); break;
                case SBGJigglePreset.Cape:      Set(0.25f, 0.50f, 0.40f, 60f, 0.35f); break;
                case SBGJigglePreset.Accessory: Set(0.30f, 0.40f, 0.40f, 50f, 0.40f); break;
            }
        }

        private void Set(float s, float d, float g, float a, float i) { stiffness = s; damping = d; gravity = g; maxAngle = a; inertia = i; }
    }

    public enum SBGButtonColorMode
    {
        /// <summary>Average colour of the swatch's texture/material, worked out at build time.</summary>
        Auto,
        /// <summary>The colour you pick.</summary>
        Custom,
        /// <summary>Keep the game's own dot colour.</summary>
        Game,
    }

    [Serializable]
    public class SBGSkinColorVariant
    {
        public SBGSkinColor swatch = SBGSkinColor.Yellow;
        [Tooltip("Colour of this swatch's dot in the menu while the costume is worn.")]
        public SBGButtonColorMode buttonColorMode = SBGButtonColorMode.Auto;
        [Tooltip("Used in Custom mode. Picking a colour switches the mode to Custom.")]
        public Color buttonColor = Color.white;
        [SerializeField, HideInInspector] internal Color lastButtonColor = Color.white;
        public List<SBGMaterialSwap> swaps = new List<SBGMaterialSwap>();
    }

    [Serializable]
    public class SBGMaterialSwap
    {
        [Tooltip("The costume material to change.")]
        public Material material;
        [Tooltip("Optional: use this material instead.")]
        public Material replacement;
        [Tooltip("Optional: replace the main texture.")]
        public Texture2D texture;
        public bool overrideColor;
        public Color color = Color.white;
    }

    [Serializable]
    public class SBGTranslation
    {
        [Tooltip("Locale code as used by the game: en, fr, de, es-ES, es-419, it, ja, ko, pl, pt-BR, ru, th, tr, uk, vi, id, ms, zh-CN, zh-TW")]
        public string localeCode = "fr";
        public string displayName = "";
        [TextArea] public string description = "";
    }

    [Serializable]
    public class SBGChangelogEntry
    {
        public string version;
        public string date;
        [TextArea(2, 8)] public string text;
        public List<string> snapshot = new List<string>();
    }

    public enum SBGSeverity { Info, Warning, Error }

    public class SBGIssue
    {
        public SBGSeverity Severity;
        public string Message;
        public UnityEngine.Object Context;
        public SBGIssue(SBGSeverity s, string m, UnityEngine.Object ctx = null) { Severity = s; Message = m; Context = ctx; }
    }

    public static class SBGCategories
    {
        public static bool IsHeadSlot(SBGCategory c) =>
            c == SBGCategory.Head || c == SBGCategory.Hat || c == SBGCategory.Hair || c == SBGCategory.Face || c == SBGCategory.FaceLower;
        public static bool IsFaceFeature(SBGCategory c) =>
            c == SBGCategory.Eyes || c == SBGCategory.Mouth || c == SBGCategory.Brows || c == SBGCategory.Cheeks;
        public static bool IsSkinned(SBGCategory c) => c == SBGCategory.Clothing || c == SBGCategory.Shoes;
        public static bool HasModel(SBGCategory c) => !IsFaceFeature(c);
        /// <summary>Slots whose model can be moved/turned/scaled (Placement fields, Preview in Scene handles).</summary>
        public static bool IsPlaceable(SBGCategory c) => IsHeadSlot(c) || c == SBGCategory.Club || c == SBGCategory.Golfball;

        public static string Describe(SBGCategory c)
        {
            switch (c)
            {
                case SBGCategory.Hat: case SBGCategory.Hair: case SBGCategory.Head: case SBGCategory.Face: case SBGCategory.FaceLower:
                    return "A prefab parented to the head. Author it in player space: the golfer stands at the origin facing +Z, the head is around Y 1.3-1.8 (use SBG Cosmetics ▸ Create Reference Rig).";
                case SBGCategory.Clothing:
                    return "A SkinnedMeshRenderer weighted to the game skeleton (bone names like Root, Spine1, L_Shoulder). It replaces the body mesh. Bake it with 'Bake Skinned Mesh'.";
                case SBGCategory.Shoes:
                    return "A SkinnedMeshRenderer weighted to the game skeleton's legs/feet. It replaces the shoes mesh.";
                case SBGCategory.Club:
                    return "A mesh prefab. Pivot = grip, the shaft runs along +Z (game clubs are ~1 m long).";
                case SBGCategory.Golfball:
                    return "A mesh prefab centred on the origin, radius about 0.15.";
                case SBGCategory.Eyes: case SBGCategory.Mouth: case SBGCategory.Brows: case SBGCategory.Cheeks:
                    return "A face texture + mask drawn on the golfer's face plane (same layout as the game's face textures).";
                case SBGCategory.Costume:
                    return "A full-body Humanoid model (Rig ▸ Animation Type = Humanoid) that replaces the whole golfer and follows the golfer's animation.";
            }
            return "";
        }
    }
}
