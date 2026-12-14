using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    public static class SBGMenus
    {
        // only the golfer rig's own side-prefixed names count: "Spine1", "Neck", "Head" are in half the rigs out there
        private static readonly string[] GameBones = { "L_Thigh", "R_Thigh", "L_Knee", "R_Knee", "L_Shoulder", "R_Shoulder", "L_Clav", "R_Clav", "L_Forearm", "R_Forearm", "L_Wrist", "R_Wrist" };

        // Top of the Project window's right-click menu (priority 0), same spot as HANDS OVER ▸ Create Skin From Model.
        [MenuItem("Assets/SBG Cosmetics/Create Cosmetic From Model", false, 0)]
        public static void CreateFromSelection()
        {
            foreach (var go in Selection.GetFiltered<GameObject>(SelectionMode.Assets))
            {
                var path = AssetDatabase.GetAssetPath(go);
                if (string.IsNullOrEmpty(path)) continue;
                var d = ScriptableObject.CreateInstance<SBGCosmeticDefinition>();
                d.author = SBGSDKSettings.DefaultAuthor;
                d.displayName = ObjectNames.NicifyVariableName(go.name);
                d.category = Guess(go, out var smr);
                if (SBGCategories.IsSkinned(d.category)) d.skinnedSource = smr;
                else d.prefab = go;
                d.name = go.name;
                d.cosmeticId = d.AutoId();
                d.SyncMaterialRows();
                if (d.category == SBGCategory.Costume && d.costume != null && d.costume.autoFindJiggleBones) SBGJiggleTools.FindBones(d);

                string dir = Path.GetDirectoryName(path).Replace('\\', '/');
                string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{SBGSkinnedBaker.Safe(go.name)}.asset");
                AssetDatabase.CreateAsset(d, assetPath);
                if (SBGCategories.IsSkinned(d.category)) SBGSkinnedBaker.Bake(d, out var rep);
                AssetDatabase.SaveAssets();
                Debug.Log($"[SBG SDK] Created {d.category} cosmetic '{d.displayName}' ({assetPath}).");
                Selection.activeObject = d;
                SBGCreatorWindow.Open(d);
            }
        }

        /// <summary>
        /// Assets ▸ Create ▸ SBG Cosmetics ▸ Cosmetic Definition (the [CreateAssetMenu] on the definition, top of the
        /// Create menu like the HANDS OVER SDK). When it's used on a model, the new definition gets that model:
        /// prefab (or skinned source), category, materials, author and id.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void HookCreate()
        {
            SBGCosmeticDefinition.EditorCreated = d =>
            {
                if (d == null || AssetDatabase.Contains(d)) return;          // loading an existing asset
                if (d.prefab != null || d.skinnedSource != null) return;     // already set up
                if (string.IsNullOrWhiteSpace(d.author)) d.author = SBGSDKSettings.DefaultAuthor;
                var go = Selection.activeObject as GameObject;
                if (go == null || !AssetDatabase.Contains(go)) return;
                FillFromModel(d, go);
            };
        }

        /// <summary>Prefab/skinned source, category, display name, materials and id from a model asset.</summary>
        public static void FillFromModel(SBGCosmeticDefinition d, GameObject go)
        {
            d.displayName = ObjectNames.NicifyVariableName(go.name);
            d.category = Guess(go, out var smr);
            if (SBGCategories.IsSkinned(d.category)) d.skinnedSource = smr;
            else d.prefab = go;
            d.cosmeticId = d.AutoId();
            d.SyncMaterialRows();
            if (d.category == SBGCategory.Costume && d.costume != null && d.costume.autoFindJiggleBones) SBGJiggleTools.FindBones(d);
        }

        [MenuItem("Assets/SBG Cosmetics/Create Cosmetic From Model", true)]
        private static bool CanCreate() => Selection.GetFiltered<GameObject>(SelectionMode.Assets).Length > 0;

        /// <summary>Humanoid → Costume; skinned to game bones → Clothing/Shoes; otherwise Hat (name hints: club, ball, hair, glasses, beard).</summary>
        public static SBGCategory Guess(GameObject go, out SkinnedMeshRenderer smr)
        {
            smr = null;
            var anim = go.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null && a.avatar.isHuman);
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (anim != null) return SBGCategory.Costume; // a Humanoid model is always a costume
            bool gameBones = smrs.Any(s => s.bones != null && s.bones.Count(b => b != null && GameBones.Contains(b.name)) >= 6);
            if (gameBones)
            {
                smr = smrs.OrderByDescending(s => s.sharedMesh != null ? s.sharedMesh.vertexCount : 0).First();
                var n = go.name.ToLowerInvariant();
                return n.Contains("shoe") || n.Contains("boot") ? SBGCategory.Shoes : SBGCategory.Clothing;
            }
            // a full character rig that isn't set to Humanoid yet: still a costume (the validator says to switch the rig)
            if (smrs.Any(s => s.bones != null && s.bones.Length >= 15)) return SBGCategory.Costume;
            var name = go.name.ToLowerInvariant();
            if (name.Contains("club") || name.Contains("bat") || name.Contains("putter")) return SBGCategory.Club;
            if (name.Contains("ball")) return SBGCategory.Golfball;
            if (name.Contains("hair")) return SBGCategory.Hair;
            if (name.Contains("glass") || name.Contains("mask") || name.Contains("eye")) return SBGCategory.Face;
            if (name.Contains("beard") || name.Contains("mustache") || name.Contains("moustache")) return SBGCategory.FaceLower;
            if (name.Contains("head")) return SBGCategory.Head;
            return SBGCategory.Hat;
        }

        [MenuItem("SBG Cosmetics/Documentation", priority = 200)]
        public static void Docs()
        {
            var readme = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "README.md"));
            if (File.Exists(readme)) EditorUtility.OpenWithDefaultApp(readme);
            else EditorUtility.DisplayDialog("SBG Cosmetics", "README.md is next to the SDK folder (SBGCosmetics/README.md).", "OK");
        }
    }

    [CustomEditor(typeof(SBGCosmeticDefinition))]
    public class SBGCosmeticDefinitionEditor : UnityEditor.Editor
    {
        // PlayerCosmeticsSettings.skinColors[i].iconColor, read from the game (managers bundle)
        internal static readonly Color[] GameDotColors =
        {
            new Color(0.945f, 0.796f, 0.271f), // Yellow
            new Color(0.914f, 0.588f, 0.325f), // Orange
            new Color(0.914f, 0.325f, 0.329f), // Red
            new Color(0.812f, 0.588f, 0.925f), // Lilac
            new Color(0.882f, 0.463f, 0.871f), // Pink
            new Color(0.388f, 0.788f, 0.961f), // LightBlue
            new Color(0.311f, 0.315f, 0.865f), // Blue
            new Color(0.537f, 0.859f, 0.318f), // Green
        };

        /// <summary>Set by the Cosmetic Creator while it draws this inspector (it has no need for the button).</summary>
        internal static bool InsideCreator;

        private Color?[] _dots;
        private bool[] _custom;
        private bool[] _hidden;
        private string _note;
        private double _nextRefresh;

        public override void OnInspectorGUI()
        {
            var d = (SBGCosmeticDefinition)target;
            // Never make this depend on window focus: the colour picker takes focus, the controls shift,
            // and the picked colour gets delivered to the wrong control (that's why colours wouldn't stick).
            if (!InsideCreator && GUILayout.Button("Open in Cosmetic Creator")) SBGCreatorWindow.Open(d);
            var author = EditorGUILayout.DelayedTextField(new GUIContent("Default Author", "Filled into new cosmetics; their id is [author].[display name]. Saved for this computer, not in the asset."), SBGSDKSettings.DefaultAuthor);
            if (author != SBGSDKSettings.DefaultAuthor) SBGSDKSettings.DefaultAuthor = author;
            EditorGUILayout.Space(4);
            EditorGUI.BeginChangeCheck();
            DrawFields(d.category == SBGCategory.Costume);
            bool changed = EditorGUI.EndChangeCheck();
            if (d.category == SBGCategory.Costume)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Jiggle Bones", EditorStyles.boldLabel);
                SBGJiggleTools.DrawButtons(d, serializedObject);
                DrawDotPreview(d, changed);
            }
            else DrawVariationPreview(d);
        }

        /// <summary>
        /// Default inspector, minus the section that doesn't apply: costumes use Costume ▸ Skin Colors,
        /// everything else uses Variations (the colour dots above the game's cosmetic grid).
        /// </summary>
        private void DrawFields(bool isCostume)
        {
            serializedObject.Update();
            var it = serializedObject.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.propertyPath == "m_Script") continue;
                if (!isCostume && it.propertyPath == "costume") continue;
                if (isCostume && it.propertyPath == "variations") continue;
                if (it.propertyPath == "placementPosition")
                {
                    if (!SBGCategories.IsPlaceable(((SBGCosmeticDefinition)target).category)) continue;
                    EditorGUILayout.PropertyField(it, true);
                    continue;
                }
                if (it.propertyPath == "placementRotation")
                {
                    var def = (SBGCosmeticDefinition)target;
                    if (!SBGCategories.IsPlaceable(def.category)) continue;
                    EditorGUILayout.PropertyField(it, true);
                    DrawRotateButtons(it);
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Space(EditorGUIUtility.labelWidth);
                    if (SBGCategories.IsHeadSlot(def.category))
                        using (new EditorGUI.DisabledScope(def.prefab == null))
                            if (GUILayout.Button(new GUIContent("Fit to Head", "Scale the model to the golfer's head and put it where the game's own " + def.category + " items sit."), EditorStyles.miniButtonLeft))
                            {
                                serializedObject.ApplyModifiedProperties();
                                if (SBGValidator.FitToHead(def, out var scale, out var pos))
                                {
                                    Undo.RecordObject(def, "Fit to Head");
                                    def.modelScale = scale;
                                    def.placementPosition = pos;
                                    EditorUtility.SetDirty(def);
                                }
                                serializedObject.Update();
                                GUIUtility.ExitGUI();
                            }
                    if (GUILayout.Button(new GUIContent("Reset Placement", "Position and rotation back to 0, Model Scale back to 1."),
                            SBGCategories.IsHeadSlot(def.category) ? EditorStyles.miniButtonRight : EditorStyles.miniButton))
                    {
                        serializedObject.FindProperty("placementPosition").vector3Value = Vector3.zero;
                        it.vector3Value = Vector3.zero;
                        serializedObject.FindProperty("modelScale").floatValue = 1f;
                    }
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.HelpBox("Tip: 'Preview in Scene', then move (W), rotate (E) or scale (R) the selected model: these fields follow.", MessageType.None);
                    continue;
                }
                if (it.propertyPath == "cosmeticId")
                {
                    // always [author].[display name]: shown, not editable
                    using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(it, true);
                    continue;
                }
                EditorGUILayout.PropertyField(it, true);
            }
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Rotate by 90° buttons for Placement Rotation (for when you'd rather not fix it in Blender).</summary>
        private static void DrawRotateButtons(SerializedProperty rot)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(EditorGUIUtility.labelWidth);
            var v = rot.vector3Value;
            float Wrap(float a) { a %= 360f; return a < 0f ? a + 360f : a; }
            if (GUILayout.Button("X +90°", EditorStyles.miniButtonLeft)) rot.vector3Value = new Vector3(Wrap(v.x + 90f), v.y, v.z);
            if (GUILayout.Button("Y +90°", EditorStyles.miniButtonMid)) rot.vector3Value = new Vector3(v.x, Wrap(v.y + 90f), v.z);
            if (GUILayout.Button("Z +90°", EditorStyles.miniButtonMid)) rot.vector3Value = new Vector3(v.x, v.y, Wrap(v.z + 90f));
            if (GUILayout.Button("Reset", EditorStyles.miniButtonRight)) rot.vector3Value = Vector3.zero;
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>The variation dots the game will draw for this cosmetic (Menu Color of each variation).</summary>
        private static void DrawVariationPreview(SBGCosmeticDefinition d)
        {
            if (SBGCategories.IsFaceFeature(d.category)) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Menu Dot Preview", EditorStyles.boldLabel);
            var vars = (d.variations ?? new List<SBGVariation>()).Where(v => v != null).ToList();
            if (vars.Count == 0)
            {
                EditorGUILayout.HelpBox("No variations, so the game shows no colour dots. Add Variations: the first one is the default look " +
                    "(leave its Texture empty to keep the model's own), each extra one can swap the texture and/or tint.", MessageType.Info);
                return;
            }
            const float size = 26f, gap = 8f;
            var row = GUILayoutUtility.GetRect(vars.Count * (size + gap), size + 20f);
            var st = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 8 };
            for (int i = 0; i < vars.Count; i++)
            {
                var r = new Rect(row.x + 4 + i * (size + gap), row.y + 2, size, size);
                if (Event.current.type == EventType.Repaint)
                {
                    if (i == 0) { Handles.color = Color.white; Handles.DrawSolidDisc(r.center, Vector3.forward, size * 0.5f + 2f); }
                    var c = vars[i].menuColor; c.a = 1f;
                    Handles.color = c;
                    Handles.DrawSolidDisc(r.center, Vector3.forward, size * 0.45f);
                }
                GUI.Label(new Rect(r.x - gap / 2, r.yMax + 1, size + gap, 14), vars[i].texture != null ? "texture" : vars[i].tint != Color.white ? "tint" : "base", st);
            }
            EditorGUILayout.HelpBox("White ring = variation 0 (the default). Dot colours come from each variation's Menu Color.", MessageType.None);
        }

        /// <summary>The skin-colour dots exactly as the plugin will draw them in the Outfit menu.</summary>
        private void DrawDotPreview(SBGCosmeticDefinition d, bool changed)
        {
            // Auto colours need a GPU read, so refresh on edits and twice a second rather than every repaint
            if (changed) _nextRefresh = 0;
            if (_dots == null || (Event.current.type == EventType.Layout && EditorApplication.timeSinceStartup > _nextRefresh))
            {
                Refresh(d);
                _nextRefresh = EditorApplication.timeSinceStartup + 0.5;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Menu Dot Preview", EditorStyles.boldLabel);
            const float size = 26f, gap = 8f;
            var names = Enum.GetNames(typeof(SBGSkinColor));
            var row = GUILayoutUtility.GetRect(8 * (size + gap), size + 34f);
            var defaultSwatch = (int)(d.costume?.defaultSwatch ?? SBGSkinColor.Yellow);
            bool paint = Event.current.type == EventType.Repaint;
            for (int i = 0; i < 8; i++)
            {
                var r = new Rect(row.x + 4 + i * (size + gap), row.y + 2, size, size);
                if (!paint) { }
                else if (_hidden[i])
                {
                    Handles.color = new Color(1, 1, 1, 0.25f);
                    Handles.DrawWireDisc(r.center, Vector3.forward, size * 0.45f);
                }
                else
                {
                    if (i == defaultSwatch) { Handles.color = Color.white; Handles.DrawSolidDisc(r.center, Vector3.forward, size * 0.5f + 2f); }
                    var c = _dots[i] ?? GameDotColors[i];
                    c.a = 1f;
                    Handles.color = c;
                    Handles.DrawSolidDisc(r.center, Vector3.forward, size * 0.45f);
                }
                var label = new Rect(r.x - gap / 2, r.yMax + 1, size + gap, 14);
                var st = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 8 };
                GUI.Label(label, names[i].Length > 6 ? names[i].Substring(0, 6) : names[i], st);
                GUI.Label(new Rect(label.x, label.yMax, label.width, 14), _hidden[i] ? "hidden" : _custom[i] ? "yours" : "game", st);
            }
            EditorGUILayout.HelpBox(_note, MessageType.None);
            if (changed) Repaint();
        }

        private void Refresh(SBGCosmeticDefinition d)
        {
            _dots = new Color?[8];
            _custom = new bool[8];
            _hidden = new bool[8];
            var c = d.costume ?? new SBGCostumeSettings();
            var variants = (c.skinColors ?? new List<SBGSkinColorVariant>()).Where(v => v != null).ToList();
            int def = (int)c.defaultSwatch;

            // same rules as the plugin: default swatch colour first, a skinColors entry for that index wins
            try { _dots[def] = SBGBuilder.ResolveDefaultColor(d); } catch { }
            foreach (var v in variants)
            {
                int i = (int)v.swatch;
                if (i < 0 || i > 7) continue;
                Color? col = null;
                try { col = SBGBuilder.ResolveVariantColor(d, v); } catch { }
                if (col.HasValue) _dots[i] = col;
            }
            for (int i = 0; i < 8; i++) _custom[i] = _dots[i].HasValue;

            bool skinTint = d.materials != null && d.materials.Any(m => m != null && m.skinTint);
            bool hide = c.hideUnusedSkinColors && !skinTint;
            if (hide)
            {
                var used = new HashSet<int>(variants.Select(v => (int)v.swatch)) { def };
                for (int i = 0; i < 8; i++) _hidden[i] = !used.Contains(i);
            }

            var dup = variants.GroupBy(v => v.swatch).Where(g => g.Count() > 1).Select(g => g.Key.ToString()).ToList();
            _note = "White ring = default swatch. 'yours' = colour from this costume, 'game' = the game's own dot colour."
                + (c.hideUnusedSkinColors && skinTint ? "\nUnused dots stay visible because a material has Skin Tint on." : "")
                + (dup.Count > 0 ? "\nMore than one entry uses " + string.Join(", ", dup) + ": only the last one counts." : "");
        }
    }

    /// <summary>Imports BepInEx/SBGCosmetics_Dump (plugin config Developer.DumpGameData) into the SDK's Data folder.</summary>
    public static class SBGGameDump
    {
        [MenuItem("SBG Cosmetics/Import Game Dump", priority = 30)]
        public static void Import()
        {
            var dir = SBGSDKSettings.DumpPath;
            if (!Directory.Exists(dir))
            {
                EditorUtility.DisplayDialog("SBG Cosmetics", $"No dump in {dir}.\nSet Developer.DumpGameData = true in BepInEx/config/com.hallow.sbgcosmetics.cfg, start the game and open the customization menu once.", "OK");
                return;
            }
            int n = 0;
            foreach (var f in new[] { "player_rig.json", "game_cosmetics.json" })
            {
                var src = Path.Combine(dir, f);
                if (!File.Exists(src)) continue;
                File.Copy(src, Path.Combine(SBGSDKSettings.DataFolder, f), true);
                n++;
            }
            AssetDatabase.Refresh();
            SBGRig.Reload();
            EditorUtility.DisplayDialog("SBG Cosmetics", n == 0 ? "The dump folder has no data files yet." : $"Imported {n} file(s). Rebuild reference rigs and re-bake clothing if the bone order changed.", "OK");
        }
    }
}
