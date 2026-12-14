using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>One custom cosmetic for Super Battle Golf. Build it with SBG Cosmetics ▸ Cosmetic Creator.</summary>
    [CreateAssetMenu(menuName = "SBG Cosmetics/Cosmetic Definition", fileName = "NewCosmetic", order = 0)]
    public class SBGCosmeticDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Always [author].[display name], kept up to date automatically. Changing the author or display name after release breaks players' saved loadouts.")]
        public string cosmeticId = "yourname.new_cosmetic";
        public string displayName = "New Cosmetic";
        [TextArea(2, 5)] public string description = "";
        public string author = "";
        public string version = "1.0.0";
        public SBGCategory category = SBGCategory.Hat;

        [Header("Menu")]
        [Tooltip("Button icon (128x128, transparent background). 'Render Icon' makes one.")]
        public Texture2D icon;
        [Tooltip("Credits shown when Shop.UseCredits is on in the plugin config.")]
        public int cost = 300;
        public SBGTeams teams = SBGTeams.Both;
        public bool allowedInFreeForAll = true;
        [Tooltip("Optional credit line (\"Model by ...\").")]
        public string credit = "";

        [Header("Model")]
        [Tooltip("Head slots / club / golf ball: the prefab.\nClothing / Shoes: the baked prefab (Bake Skinned Mesh).\nCostume: the Humanoid model or prefab.")]
        public GameObject prefab;
        [Tooltip("Golf ball: scale it to the game's balls (0.30 m across).\nClub: scale it to the game's clubs (~1.1 m long).\nTurn off to use Model Scale as is.")]
        [UnityEngine.Serialization.FormerlySerializedAs("fitToGameBallSize")]
        public bool fitToGameSize = true;
        [Tooltip("Golf ball: move the model so its centre sits on the origin (the game spins the ball around it).")]
        public bool centerOnOrigin = true;
        [Tooltip("Club: turn and move the model so it matches the game's clubs: grip at the origin, shaft along +Z, head sticking out along +Y. The thin end is taken as the grip, the wide end as the head.")]
        public bool autoAlignClub = true;
        [Tooltip("Extra size multiplier for head slots, clubs and golf balls (applied on top of Fit To Game Size).")]
        [Min(0.00001f)] public float modelScale = 1f; // tiny is fine: models made in centimetres need ~0.01 or less
        [Tooltip("Head slots, clubs and golf balls: moves the model, in metres (on the golfer's head, in the hand, or from the ball's centre).\nEasiest: 'Preview in Scene', then move it with Unity's Move tool (W). 'Fit to Head' fills this in for head slots.")]
        [UnityEngine.Serialization.FormerlySerializedAs("headPosition")]
        public Vector3 placementPosition;
        [Tooltip("Head slots, clubs and golf balls: turns the model, in degrees (clubs: on top of Auto Align Club).\nEasiest: 'Preview in Scene', then turn it with Unity's Rotate tool (E). The +90° buttons turn it a quarter.")]
        [UnityEngine.Serialization.FormerlySerializedAs("ballRotation")]
        public Vector3 placementRotation;

        [Header("Head slots")]
        [Tooltip("Default parts this model hides (e.g. a helmet hides Hair and Ears).")]
        public SBGModelSlot modelDisable = SBGModelSlot.None;
        [Tooltip("Other head slots that may stay equipped with this one (all = everything).")]
        public SBGModelSlot allowedCosmetics = SBGModelSlot.Head | SBGModelSlot.Hair | SBGModelSlot.Hat | SBGModelSlot.Face | SBGModelSlot.Ears | SBGModelSlot.FaceLower;
        public bool requireSkinColorTint;
        public int skinColorTintMaterialIndex = -1;

        [Header("Clothing / Shoes")]
        [Tooltip("Source SkinnedMeshRenderer weighted to the game skeleton (Bake Skinned Mesh reads it).")]
        public SkinnedMeshRenderer skinnedSource;

        [Header("Face features (Eyes, Mouth, Brows, Cheeks)")]
        public Texture2D faceTexture;
        public Texture2D faceMask;
        [Tooltip("Eyes only: single centred eye.")]
        public bool cyclops;

        [Header("Costume (full body)")]
        public SBGCostumeSettings costume = new SBGCostumeSettings();

        [Header("Look")]
        public List<SBGVariation> variations = new List<SBGVariation>();
        public List<SBGMaterialRow> materials = new List<SBGMaterialRow>();

        [Header("Translations")]
        public List<SBGTranslation> translations = new List<SBGTranslation>();

        [Header("Release")]
        [TextArea(2, 6)] public string releaseNotes = "";
        public List<SBGChangelogEntry> changelog = new List<SBGChangelogEntry>();

        /// <summary>Keeps one material row per material used by the prefab.</summary>
        public void SyncMaterialRows()
        {
            if (prefab == null) return;
            var used = prefab.GetComponentsInChildren<Renderer>(true)
                .Where(r => !(r is ParticleSystemRenderer))
                .SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            materials ??= new List<SBGMaterialRow>();
            materials.RemoveAll(r => r == null || r.material == null || !used.Contains(r.material));
            foreach (var m in used)
                if (materials.All(r => r.material != m))
                    materials.Add(new SBGMaterialRow { material = m, shader = DefaultMode(m) });
        }

        private static SBGShaderMode DefaultMode(Material m)
        {
            var n = m.shader != null ? m.shader.name : "";
            if (SBGMaterialRow.IsTransparentLit(m)) return SBGShaderMode.Lit; // the game's toon shader can't be see-through
            if (n == "Custom/ToonShader" || n.StartsWith("Universal Render Pipeline/Lit") || n == "Standard" || n.StartsWith("Universal Render Pipeline/Simple Lit"))
                return SBGShaderMode.Toon;
            return SBGShaderMode.Keep;
        }

        /// <summary>Editor pref the SDK settings store the default author in.</summary>
        public const string DefaultAuthorPref = "SBGCosmeticsSDK.Author";

        public static string DefaultAuthor
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetString(DefaultAuthorPref, "");
#else
                return "";
#endif
            }
        }

        /// <summary>Lower case id part: letters, digits, _ and -.</summary>
        public static string Slug(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var r = System.Text.RegularExpressions.Regex.Replace(s.Trim().ToLowerInvariant(), "[^a-z0-9_\\-]+", "_");
            return r.Trim('_');
        }

        /// <summary>[author].[display name], falling back to the model / asset name.</summary>
        public string AutoId()
        {
            var a = Slug(author);
            var m = Slug(displayName);
            if (m.Length == 0)
            {
                string model = prefab != null ? prefab.name : skinnedSource != null ? skinnedSource.name : faceTexture != null ? faceTexture.name : name;
                m = Slug(model);
            }
            if (m.Length == 0) m = "cosmetic";
            return (a.Length == 0 ? "yourname" : a) + "." + m;
        }

#if UNITY_EDITOR
        /// <summary>Set by the editor: fills a brand-new definition from the model selected in the Project window.</summary>
        public static System.Action<SBGCosmeticDefinition> EditorCreated;
        private void OnEnable() => EditorCreated?.Invoke(this);
#endif

        private void Reset()
        {
            author = DefaultAuthor;
            cosmeticId = AutoId();
        }

        private void OnValidate()
        {
            cosmeticId = AutoId();

            // switched to Costume after a clothing bake: the prefab is the baked mesh (no Animator), use the model itself
            if (category == SBGCategory.Costume && skinnedSource != null &&
                (prefab == null || prefab.GetComponentsInChildren<Animator>(true).Length == 0))
                prefab = skinnedSource.transform.root.gameObject;

            // Unity zero-fills new list entries instead of using the field defaults
            if (costume?.jiggleBones != null)
                foreach (var j in costume.jiggleBones)
                {
                    if (j == null || j.initialized) continue;
                    if (j.stiffness == 0f && j.damping == 0f && !j.includeChildren) { j.preset = SBGJigglePreset.Soft; j.ApplyPreset(); j.includeChildren = true; }
                    if (j.bone == null) j.bone = "";
                    j.initialized = true;
                }
            if (materials != null)
                foreach (var m in materials)
                {
                    if (m == null || m.initialized) continue;
                    if (m.emissionStrength == 0f && m.alphaCutoff == 0f) { m.emissionStrength = 1f; m.alphaCutoff = 0.5f; } // blank new row
                    m.initialized = true;
                }
            // preview the Emission Strength in the editor (the game reads it from the row, not the material)
            if (materials != null)
                foreach (var m in materials)
                {
                    if (m?.material == null || !m.material.HasProperty("_SBGEmissionStrength")) continue;
                    if (Mathf.Approximately(m.material.GetFloat("_SBGEmissionStrength"), m.emissionStrength)) continue;
                    m.material.SetFloat("_SBGEmissionStrength", m.emissionStrength);
#if UNITY_EDITOR
                    UnityEditor.EditorUtility.SetDirty(m.material);
#endif
                }
            if (variations != null)
                foreach (var v in variations)
                {
                    if (v == null || v.initialized) continue;
                    bool blank = v.menuColor == default && v.tint == default && v.texture == null && v.materialIndex == 0;
                    if (blank) { v.menuColor = Color.white; v.materialIndex = -1; v.allowedInFreeForAll = true; }
                    if (v.tint == default) v.tint = Color.white;
                    if (v.otherMaterials == null) v.otherMaterials = new List<SBGVariationTexture>();
                    v.initialized = true;
                }

            // picking a dot colour means you want it: switch that entry to Custom
            if (costume != null)
            {
                if (costume.defaultButtonColor != costume.lastDefaultButtonColor)
                {
                    if (costume.defaultButtonColorMode != SBGButtonColorMode.Custom) costume.defaultButtonColorMode = SBGButtonColorMode.Custom;
                    costume.lastDefaultButtonColor = costume.defaultButtonColor;
                }
                if (costume.skinColors != null)
                    foreach (var v in costume.skinColors)
                    {
                        if (v == null || v.buttonColor == v.lastButtonColor) continue;
                        if (v.buttonColorMode != SBGButtonColorMode.Custom) v.buttonColorMode = SBGButtonColorMode.Custom;
                        v.lastButtonColor = v.buttonColor;
                    }
            }
        }
    }
}
