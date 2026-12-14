using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>
    /// Shows the game's real golfer on the reference rig, read straight from YOUR game install's asset bundles
    /// (same Unity version, so the editor can load them). Nothing is copied into the project: the meshes,
    /// materials and shaders are referenced while the editor runs and rebuilt when the scene opens.
    /// The game's meshes aren't CPU-readable, so they can't be saved as project assets anyway.
    /// </summary>
    [InitializeOnLoad]
    public static class SBGGameGolfer
    {
        // the game's PlayerCosmeticsSettings.skinColors[i].baseColor (what it sets as _Color on the head and body)
        private static readonly Color[] SkinBase =
        {
            new Color(0.9098f, 0.7490f, 0.2549f), new Color(0.9373f, 0.5333f, 0.2275f), new Color(0.9098f, 0.2667f, 0.2941f),
            new Color(0.6039f, 0.4039f, 0.9098f), new Color(0.9294f, 0.4706f, 0.8549f), new Color(0.3294f, 0.7176f, 0.8980f),
            new Color(0.3529f, 0.4549f, 0.9373f), new Color(0.5020f, 0.8627f, 0.2706f),
        };

        private const string ManagerPrefab = "game manager.prefab";
        private const string PreviewGolfer = "Player Preview";

        static SBGGameGolfer() { SBGReferenceRig.GameGolferBuilder = Build; }

        [MenuItem("SBG Cosmetics/Load Golfer From Game", priority = 22)]
        public static void LoadFromGame()
        {
            if (!SBGSDKSettings.GamePathValid)
            {
                EditorUtility.DisplayDialog("SBG Cosmetics", "Set your Super Battle Golf folder first (Cosmetic Creator > Settings > Game Folder).", "OK");
                return;
            }
            var rig = SBGWorkbench.CreateReferenceRig();
            Undo.RecordObject(rig, "Load golfer from game");
            rig.useGameGolfer = true;
            rig.showMannequin = true;
            EditorUtility.SetDirty(rig);
            rig.RebuildGeometry();
            var geo = rig.transform.Find("Geometry");
            bool ok = geo != null && geo.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name != "SBG_Mannequin");
            if (!ok) EditorUtility.DisplayDialog("SBG Cosmetics", "Couldn't load the golfer from the game; the box mannequin is shown instead. See the Console for why.", "OK");
        }

        [MenuItem("SBG Cosmetics/Use Box Mannequin", priority = 23)]
        public static void UseMannequin()
        {
            var rig = SBGWorkbench.CreateReferenceRig();
            Undo.RecordObject(rig, "Use box mannequin");
            rig.useGameGolfer = false;
            EditorUtility.SetDirty(rig);
            rig.RebuildGeometry();
        }

        private static string BundleDir => Path.Combine(SBGSDKSettings.GamePath, "Super Battle Golf_Data", "StreamingAssets", "aa", "StandaloneWindows64");

        private static string Find(string prefix)
        {
            if (!Directory.Exists(BundleDir)) return null;
            return Directory.GetFiles(BundleDir, prefix + "*.bundle").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        }

        /// <summary>Builds the golfer under geometry. Called by SBGReferenceRig.</summary>
        public static bool Build(SBGReferenceRig rig, Transform geometry)
        {
            if (!SBGSDKSettings.GamePathValid) { Debug.LogWarning("[SBG SDK] Game folder not set, using the box mannequin."); return false; }
            var managers = Find("managers_assets_all_");
            if (managers == null) { Debug.LogWarning("[SBG SDK] Couldn't find the game's managers bundle in " + BundleDir); return false; }

            var loaded = new List<AssetBundle>();
            try
            {
                EditorUtility.DisplayProgressBar("SBG Cosmetics", "Loading the golfer from the game…", 0.2f);
                // dependencies first: toon shader, body textures, Unity's built-in assets
                foreach (var dep in new[] { "shaders_assets_all_", "cosmeticstextureoverrides_assets_all_", "cosmeticscharacter_assets_all_" })
                {
                    var f = Find(dep);
                    if (f == null) continue;
                    var b = AssetBundle.LoadFromFile(f);
                    if (b != null) loaded.Add(b);
                }
                foreach (var f in Directory.GetFiles(BundleDir, "*unitybuiltin*.bundle"))
                {
                    var b = AssetBundle.LoadFromFile(f);
                    if (b != null) loaded.Add(b);
                }
                var mb = AssetBundle.LoadFromFile(managers);
                if (mb == null) { Debug.LogWarning("[SBG SDK] Unity couldn't open the game's bundle (already loaded, or a different Unity version than 6000.3.27f2?)."); return false; }
                loaded.Add(mb);

                EditorUtility.DisplayProgressBar("SBG Cosmetics", "Loading the golfer from the game…", 0.5f);
                var names = mb.GetAllAssetNames();
                var path = names.FirstOrDefault(n => n.EndsWith(ManagerPrefab, System.StringComparison.OrdinalIgnoreCase));
                if (path == null)
                {
                    Debug.LogWarning("[SBG SDK] The game's bundle has changed: no Game manager prefab. It has: " + string.Join(", ", names.Take(20)));
                    return false;
                }
                mb.LoadAsset<GameObject>(path); // pulls in the player prefabs it references

                var golfer = Resources.FindObjectsOfTypeAll<Transform>()
                    .FirstOrDefault(t => t.parent == null && t.name == PreviewGolfer && !t.gameObject.scene.IsValid());
                if (golfer == null) { Debug.LogWarning("[SBG SDK] The game's bundle has changed: no '" + PreviewGolfer + "' prefab."); return false; }

                EditorUtility.DisplayProgressBar("SBG Cosmetics", "Building the golfer…", 0.8f);
                var skin = SkinBase[Mathf.Clamp((int)rig.skinColor, 0, SkinBase.Length - 1)];
                int made = 0;
                var ball = golfer.Find("Ball"); // the menu preview's golf ball
                foreach (var src in golfer.GetComponentsInChildren<Renderer>(true))
                {
                    if (!ActiveInPrefab(src.transform, golfer) || !src.enabled) continue;
                    if (ball != null && src.transform.IsChildOf(ball)) continue;
                    if (src is SkinnedMeshRenderer s)
                    {
                        if (s.sharedMesh == null) continue;
                        var go = new GameObject(s.name) { hideFlags = HideFlags.DontSave };
                        go.transform.SetParent(geometry, false);
                        var smr = go.AddComponent<SkinnedMeshRenderer>();
                        smr.sharedMesh = s.sharedMesh;
                        smr.sharedMaterials = s.sharedMaterials.Select(m => Copy(m, skin)).ToArray();
                        smr.bones = s.bones.Select(b => b != null ? rig.Bone(b.name) : null).ToArray();
                        smr.rootBone = s.rootBone != null ? rig.Bone(s.rootBone.name) : rig.Bone("Root");
                        smr.updateWhenOffscreen = true;
                        made++;
                    }
                    else if (src is MeshRenderer mr && src.GetComponent<MeshFilter>() is var mf && mf != null && mf.sharedMesh != null)
                    {
                        // e.g. the face plane on the head: same spot on our rig (same bone names), held by a hidden child
                        var anchor = src.transform.parent != null ? GameHumanoid.FindDeep(rig.transform, src.transform.parent.name) : null;
                        if (anchor == null) continue;
                        var go = new GameObject(SBGReferenceRig.GamePartPrefix + src.name) { hideFlags = HideFlags.DontSave };
                        go.transform.SetParent(anchor, false);
                        go.transform.localPosition = src.transform.localPosition;
                        go.transform.localRotation = src.transform.localRotation;
                        go.transform.localScale = src.transform.localScale;
                        go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                        go.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials.Select(m => Copy(m, skin)).ToArray();
                        made++;
                    }
                }
                if (made == 0) { Debug.LogWarning("[SBG SDK] Found the game's golfer but none of its parts."); return false; }
                Debug.Log($"[SBG SDK] Golfer loaded from the game ({made} parts).");
                return true;
            }
            finally
            {
                // keep what the golfer uses, let go of the rest
                foreach (var b in loaded) if (b != null) b.Unload(false);
                EditorUtility.UnloadUnusedAssetsImmediate();
                EditorUtility.ClearProgressBar();
            }
        }

        private static bool ActiveInPrefab(Transform t, Transform root)
        {
            for (; t != null; t = t.parent)
            {
                if (!t.gameObject.activeSelf) return false;
                if (t == root) break;
            }
            return true;
        }

        /// <summary>A scene-only copy of the game's material: skin colour on, the game-only camera fade/dither off.</summary>
        private static Material Copy(Material m, Color skin)
        {
            if (m == null) return null;
            var c = new Material(m) { name = m.name, hideFlags = HideFlags.DontSave };
            c.DisableKeyword("_CAMERAFADE_ON");
            c.DisableKeyword("_DITHERALPHA_ON");
            if ((m.name == "Head" || m.name == "Body") && c.HasProperty("_Color")) c.SetColor("_Color", skin);
            return c;
        }
    }
}
