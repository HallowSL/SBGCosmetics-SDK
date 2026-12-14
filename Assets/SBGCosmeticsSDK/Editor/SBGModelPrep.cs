using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>
    /// Gets a freshly imported model ready for the SDK:
    ///   • embedded textures and materials are extracted next to the model
    ///   • every extracted material is switched to Custom/ToonShader, keeping its texture, colour, normal map, emission and alpha clip
    ///   • a rigged character (a skinned mesh with 15+ bones) gets a Humanoid avatar; if Unity can't map it, it goes back to Generic
    /// Runs once per model on its first import (marked in the importer's userData so your own changes later are never undone),
    /// and on demand from Assets ▸ SBG Cosmetics ▸ Prepare Model.
    /// </summary>
    public class SBGModelPrep : AssetPostprocessor
    {
        private const string Marker = "SBGPrepared";
        private const string Toon = "Custom/ToonShader";
        private static readonly List<string> Queue = new List<string>();
        private static readonly HashSet<string> Busy = new HashSet<string>();

        public static bool AutoPrepare
        {
            get => EditorPrefs.GetBool("SBGCosmeticsSDK.AutoPrepareModels", true);
            set => EditorPrefs.SetBool("SBGCosmeticsSDK.AutoPrepareModels", value);
        }

        private void OnPostprocessModel(GameObject g)
        {
            if (!AutoPrepare || Busy.Contains(assetPath)) return;
            if (!assetPath.StartsWith("Assets/") || assetPath.StartsWith(SBGSDKSettings.SdkRoot + "/")) return;
            var importer = assetImporter as ModelImporter;
            if (importer == null || IsMarked(importer)) return;
            if (Queue.Contains(assetPath)) return;
            Queue.Add(assetPath);
            if (Queue.Count == 1) EditorApplication.delayCall += Flush; // after the import finishes
        }

        private static void Flush()
        {
            var paths = Queue.ToList();
            Queue.Clear();
            foreach (var p in paths) Prepare(p, false);
        }

        [MenuItem("Assets/SBG Cosmetics/Prepare Model (Toon Materials + Humanoid)", false, 1)]
        private static void PrepareSelected()
        {
            foreach (var go in Selection.GetFiltered<GameObject>(SelectionMode.Assets))
            {
                var p = AssetDatabase.GetAssetPath(go);
                if (AssetImporter.GetAtPath(p) is ModelImporter) Prepare(p, true);
            }
        }

        [MenuItem("Assets/SBG Cosmetics/Prepare Model (Toon Materials + Humanoid)", true)]
        private static bool CanPrepareSelected() =>
            Selection.GetFiltered<GameObject>(SelectionMode.Assets).Any(g => AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(g)) is ModelImporter);

        [MenuItem("SBG Cosmetics/Auto-Prepare Imported Models", priority = 40)]
        private static void ToggleAuto() => AutoPrepare = !AutoPrepare;

        [MenuItem("SBG Cosmetics/Auto-Prepare Imported Models", true)]
        private static bool ToggleAutoCheck()
        {
            Menu.SetChecked("SBG Cosmetics/Auto-Prepare Imported Models", AutoPrepare);
            return true;
        }

        private static bool IsMarked(ModelImporter i) => (i.userData ?? "").Contains(Marker);

        /// <param name="manual">From the menu: also re-runs on models that were prepared before.</param>
        public static void Prepare(string path, bool manual)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || (!manual && IsMarked(importer))) return;
            Busy.Add(path);
            try
            {
                var folder = Path.GetDirectoryName(path).Replace('\\', '/');
                var notes = new List<string>();

                // 1) mark it (first, so the reimports below don't queue it again) and pick the rig type
                if (!IsMarked(importer)) importer.userData = string.IsNullOrEmpty(importer.userData) ? Marker : importer.userData + ";" + Marker;
                if (importer.materialImportMode == ModelImporterMaterialImportMode.None)
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                bool wantHuman = LooksLikeCharacter(path) && importer.animationType != ModelImporterAnimationType.Human;
                if (wantHuman)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                }
                importer.SaveAndReimport();

                if (wantHuman)
                {
                    var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                    if (avatar != null && avatar.isValid && avatar.isHuman) notes.Add("Humanoid avatar");
                    else
                    {
                        importer.animationType = ModelImporterAnimationType.Generic;
                        importer.SaveAndReimport();
                        notes.Add("Unity couldn't map it as Humanoid, left as Generic (map the bones in Rig ▸ Configure)");
                    }
                }

                // 2) embedded textures out first, so the extracted materials point at real texture assets
                if (HasEmbeddedTextures(path))
                {
                    if (importer.ExtractTextures(folder)) // next to the model
                    {
                        AssetDatabase.Refresh();
                        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                        notes.Add("textures extracted");
                    }
                }

                // 3) materials out
                var mats = new List<Material>();
                var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToList();
                if (embedded.Count > 0)
                {
                    var matDir = folder; // next to the model
                    foreach (var m in embedded)
                    {
                        var dest = AssetDatabase.GenerateUniqueAssetPath($"{matDir}/{Safe(m.name)}.mat");
                        var err = AssetDatabase.ExtractAsset(m, dest);
                        if (string.IsNullOrEmpty(err)) AssetDatabase.WriteImportSettingsIfDirty(path);
                    }
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    notes.Add($"{embedded.Count} material(s) extracted");
                }
                // already-external (remapped) materials count too
                importer = (ModelImporter)AssetImporter.GetAtPath(path);
                foreach (var kv in importer.GetExternalObjectMap())
                    if (kv.Value is Material em && !mats.Contains(em)) mats.Add(em);

                // 4) toon shader
                var toon = Shader.Find(Toon);
                if (toon == null) notes.Add("Custom/ToonShader not found, materials left as they are");
                else
                {
                    int swapped = 0;
                    foreach (var m in mats)
                    {
                        if (m == null || m.shader == toon) continue;
                        if (!AssetDatabase.GetAssetPath(m).EndsWith(".mat")) continue; // never touch materials inside other assets
                        ToToon(m, toon);
                        swapped++;
                    }
                    if (swapped > 0) notes.Add($"{swapped} material(s) switched to the toon shader");
                }
                AssetDatabase.SaveAssets();

                Debug.Log($"[SBG Cosmetics] Prepared '{Path.GetFileName(path)}': " + (notes.Count > 0 ? string.Join(", ", notes) : "nothing to do") + ".",
                          AssetDatabase.LoadMainAssetAtPath(path));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[SBG Cosmetics] Couldn't prepare '{path}': {e.Message}");
            }
            finally { Busy.Remove(path); }
        }

        /// <summary>A rigged character: a skinned mesh with 15+ bones (same rule the cosmetic guesser uses for costumes).</summary>
        private static bool LooksLikeCharacter(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return go != null && go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.bones != null && s.bones.Length >= 15);
        }

        private static bool HasEmbeddedTextures(string path) =>
            AssetDatabase.LoadAllAssetRepresentationsAtPath(path).Any(o => o is Texture);

        private static string EnsureFolder(string parent, string name)
        {
            var p = $"{parent}/{name}";
            if (!AssetDatabase.IsValidFolder(p)) AssetDatabase.CreateFolder(parent, name);
            return p;
        }

        private static string Safe(string n)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
            return string.IsNullOrWhiteSpace(n) ? "Material" : n;
        }

        /// <summary>Switches a material to the toon shader, carrying over what the old shader had.</summary>
        public static void ToToon(Material m, Shader toon)
        {
            Texture Tex(params string[] names) { foreach (var n in names) if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n); return null; }
            Color? Col(params string[] names) { foreach (var n in names) if (m.HasProperty(n)) return m.GetColor(n); return null; }
            float F(string n, float d) => m.HasProperty(n) ? m.GetFloat(n) : d;

            var main = Tex("_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo");
            var color = Col("_BaseColor", "_Color") ?? Color.white;
            var normal = Tex("_BumpMap", "_NormalMap");
            var emitOn = m.IsKeywordEnabled("_EMISSION") || m.globalIlluminationFlags == MaterialGlobalIlluminationFlags.RealtimeEmissive
                         || m.globalIlluminationFlags == MaterialGlobalIlluminationFlags.BakedEmissive;
            var emitTex = Tex("_EmissionMap", "_EmissiveColorMap");
            var emitCol = Col("_EmissionColor", "_EmissiveColor") ?? Color.black;
            // alpha clip: URP _AlphaClip, Standard cutout mode (1), or a clip keyword
            bool clip = F("_AlphaClip", 0) > 0.5f || (m.HasProperty("_Mode") && Mathf.RoundToInt(m.GetFloat("_Mode")) == 1)
                        || m.IsKeywordEnabled("_ALPHATEST_ON");
            float cutoff = F("_Cutoff", 0.5f);
            float cull = F("_Cull", 2);

            Undo.RecordObject(m, "Switch to toon shader");
            m.shader = toon;
            m.shaderKeywords = new string[0];
            m.renderQueue = -1;
            if (main != null) { m.SetTexture("_MainTex", main); m.SetTexture("_BaseMap", main); }
            color.a = 1f;
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            if (normal != null) m.SetTexture("_NormalMap", normal);
            if (emitOn && (emitTex != null || emitCol.maxColorComponent > 0.01f))
            {
                if (emitTex != null) m.SetTexture("_EmissiveTex", emitTex);
                m.SetColor("_Emissive_Color", emitTex != null && emitCol.maxColorComponent <= 0.01f ? Color.white : emitCol);
            }
            m.SetFloat("_AlphaCutoffEnable", clip ? 1 : 0);
            if (clip) m.EnableKeyword("_ALPHACUTOFFENABLE_ON");
            m.SetFloat("_Clipping_Level", cutoff);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_Cull", cull);
            EditorUtility.SetDirty(m);
        }
    }
}
