using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>Scene helpers: reference rig, previews, icon rendering, reference rig FBX export.</summary>
    public static class SBGWorkbench
    {
        public const string RigName = "SBG Reference Golfer";
        public const string PreviewName = "SBG Preview";

        [MenuItem("SBG Cosmetics/Create Reference Rig", priority = 20)]
        public static SBGReferenceRig CreateReferenceRig()
        {
            var existing = Object.FindObjectsByType<SBGReferenceRig>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (existing != null) { Selection.activeObject = existing.gameObject; return existing; }
            var go = new GameObject(RigName);
            Undo.RegisterCreatedObjectUndo(go, "Create reference rig");
            var rig = go.AddComponent<SBGReferenceRig>();
            rig.rigJson = SBGRig.Json;
            rig.Build();
            Selection.activeObject = go;
            return rig;
        }

        /// <summary>Exports the reference rig (+ mannequin skinned to it) as FBX so you can weight clothing in Blender. Needs com.unity.formats.fbx.</summary>
        [MenuItem("SBG Cosmetics/Export Reference Rig FBX…", priority = 21)]
        public static void ExportReferenceRig()
        {
            var exporter = System.Type.GetType("UnityEditor.Formats.Fbx.Exporter.ModelExporter, Unity.Formats.Fbx.Editor");
            var method = exporter?.GetMethods().FirstOrDefault(m => m.Name == "ExportObject" && m.GetParameters().Length == 2);
            if (method == null)
            {
                EditorUtility.DisplayDialog("FBX Exporter missing", "Install the 'FBX Exporter' package (com.unity.formats.fbx) from the Package Manager, then try again.", "OK");
                return;
            }
            var path = EditorUtility.SaveFilePanel("Export reference rig", "", "SBG_ReferenceRig.fbx", "fbx");
            if (string.IsNullOrEmpty(path)) return;
            var rig = CreateReferenceRig();
            rig.showMannequin = true;
            rig.Build();
            method.Invoke(null, new object[] { path, rig.gameObject });
            EditorUtility.RevealInFinder(path);
        }

        // ------------------------------------------------------------------------------ previews
        public static void Preview(SBGCosmeticDefinition d)
        {
            if (EditorSceneManager.GetActiveScene().isDirty == false && string.IsNullOrEmpty(EditorSceneManager.GetActiveScene().path))
            { /* untitled scene, fine */ }
            var rig = CreateReferenceRig();
            rig.ResetPose();
            var old = GameObject.Find(PreviewName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            foreach (var cp in Object.FindObjectsByType<SBGCostumePreview>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Undo.DestroyObjectImmediate(cp.gameObject);
            var geo = rig.transform.Find("Geometry");
            if (geo != null) geo.gameObject.SetActive(true);
            // the plain club: hidden while a custom club or a costume (which has its own hands) is shown
            var placeholder = rig.EnsurePlaceholderClub();
            if (placeholder != null) placeholder.gameObject.SetActive(d.category != SBGCategory.Club && d.category != SBGCategory.Costume);

            if (d.prefab == null && !SBGCategories.IsFaceFeature(d.category)) { Debug.LogWarning("[SBG SDK] Nothing to preview: no prefab."); return; }
            GameObject inst = null, handle = null;
            switch (d.category)
            {
                case SBGCategory.Costume:
                {
                    inst = (GameObject)PrefabUtility.InstantiatePrefab(d.prefab);
                    inst.name = PreviewName;
                    var host = new GameObject("SBG Costume Preview");
                    var p = host.AddComponent<SBGCostumePreview>();
                    p.rig = rig;
                    p.costume = inst;
                    p.settings = d.costume;
                    inst.transform.SetParent(rig.transform, false);
                    p.Rebuild();
                    Selection.activeObject = host;
                    Undo.RegisterCreatedObjectUndo(host, "Preview");
                    return;
                }
                case SBGCategory.Clothing:
                case SBGCategory.Shoes:
                {
                    var src = d.prefab.GetComponent<SkinnedMeshRenderer>();
                    if (src == null) { Debug.LogWarning("[SBG SDK] Bake the skinned mesh first."); return; }
                    inst = new GameObject(PreviewName);
                    inst.transform.SetParent(rig.transform, false);
                    var smr = inst.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = src.sharedMesh;
                    smr.sharedMaterials = src.sharedMaterials;
                    var order = d.category == SBGCategory.Shoes ? SBGRig.Data.shoeBones : SBGRig.Data.bodyBones;
                    smr.bones = order.Select(rig.Bone).ToArray();
                    smr.rootBone = rig.Bone("Root");
                    smr.updateWhenOffscreen = true;
                    break;
                }
                case SBGCategory.Club:
                    inst = PlacedPreview(d, rig.Bone("Tool1") ?? rig.Bone("R_Wrist"), Vector3.zero, out handle);
                    break;
                case SBGCategory.Golfball:
                    inst = PlacedPreview(d, null, new Vector3(0.6f, 0.15f, 0.4f), out handle);
                    break;
                default:
                    if (SBGCategories.IsFaceFeature(d.category)) { Selection.activeObject = d.faceTexture; return; }
                    inst = PlacedPreview(d, rig.HeadCosmeticsRoot ?? rig.transform, Vector3.zero, out handle);
                    break;
            }
            if (inst != null)
            {
                Undo.RegisterCreatedObjectUndo(inst, "Preview");
                Selection.activeObject = handle != null ? handle : inst;
                SceneView.lastActiveSceneView?.FrameSelected();
                if (handle != null && Tools.current == Tool.View) Tools.current = Tool.Move;
            }
        }

        /// <summary>
        /// Head item / club / ball preview, placed exactly like the plugin does in game. The selected object carries
        /// SBGPlacementPreview: move/rotate/scale it and the cosmetic's Placement fields and Model Scale follow.
        /// Layout: anchor (head / hand / a spot by the golfer) → "Placement" (position, rotation, scale) → model (auto-align / centring).
        /// </summary>
        private static GameObject PlacedPreview(SBGCosmeticDefinition d, Transform anchor, Vector3 spot, out GameObject handle)
        {
            GameObject root;
            Transform parent = anchor;
            if (anchor == null)
            {
                root = new GameObject(PreviewName);
                root.transform.position = spot;
                parent = root.transform;
            }
            else root = null;
            var place = new GameObject(anchor == null ? "Placement (move me)" : PreviewName);
            place.transform.SetParent(parent, false);
            if (root == null) root = place;

            float k = d.prefab.transform.localScale.x;
            var pp = place.AddComponent<SBGPlacementPreview>();
            pp.definition = d;
            pp.scalePerModelScale = SBGValidator.FinalModelScale(d) / Mathf.Max(1e-6f, d.modelScale) * k;
            pp.PullFromDefinition();

            var model = (GameObject)PrefabUtility.InstantiatePrefab(d.prefab, place.transform);
            var rot = Quaternion.identity; var center = SBGValidator.ModelCenter(d); var offset = Vector3.zero;
            if (SBGValidator.ClubAlignment(d, out var r0, out var c0, out var o0)) { rot = r0; center = c0; offset = o0; }
            model.transform.localRotation = rot;
            model.transform.localPosition = rot * -center + offset;
            model.transform.localScale = Vector3.one;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= HideFlags.NotEditable;
            handle = place;
            return root;
        }

        // ------------------------------------------------------------------------------ icons
        public static Texture2D RenderIcon(SBGCosmeticDefinition d, int size = 128)
        {
            if (SBGCategories.IsFaceFeature(d.category))
                return SaveIcon(d, Resize(d.faceTexture, size));

            var root = new GameObject("SBG_IconStage") { hideFlags = HideFlags.HideAndDontSave };
            const int layer = 31;
            try
            {
                GameObject subject;
                if (SBGCategories.IsSkinned(d.category))
                {
                    var rigGo = new GameObject("rig");
                    rigGo.transform.SetParent(root.transform, false);
                    var rig = rigGo.AddComponent<SBGReferenceRig>();
                    rig.rigJson = SBGRig.Json;
                    rig.showMannequin = false;
                    rig.Build();
                    var src = d.prefab.GetComponent<SkinnedMeshRenderer>();
                    subject = new GameObject("subject");
                    subject.transform.SetParent(rigGo.transform, false);
                    var smr = subject.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = src.sharedMesh;
                    smr.sharedMaterials = src.sharedMaterials;
                    var order = d.category == SBGCategory.Shoes ? SBGRig.Data.shoeBones : SBGRig.Data.bodyBones;
                    smr.bones = order.Select(rig.Bone).ToArray();
                    smr.rootBone = rig.Bone("Root");
                }
                else
                {
                    subject = Object.Instantiate(d.prefab, root.transform);
                    foreach (var a in subject.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                    if (d.category == SBGCategory.Golfball) subject.transform.localRotation = Quaternion.Euler(d.placementRotation) * subject.transform.localRotation;
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

                var renderers = subject.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return null;
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);

                var camGo = new GameObject("cam");
                camGo.transform.SetParent(root.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.12f + 0.001f;
                var dir = d.category == SBGCategory.Club ? new Vector3(1f, 0.2f, 0f).normalized : new Vector3(-0.35f, 0.15f, 1f).normalized;
                cam.transform.position = b.center + dir * (b.extents.magnitude * 3f + 1f);
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = b.extents.magnitude * 8f + 10f;

                var lightGo = new GameObject("light");
                lightGo.transform.SetParent(root.transform, false);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.3f;
                light.transform.rotation = Quaternion.LookRotation(-dir + Vector3.down * 0.6f);
                light.cullingMask = 1 << layer;

                var rt = RenderTexture.GetTemporary(size * 2, size * 2, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var big = new Texture2D(size * 2, size * 2, TextureFormat.RGBA32, false);
                big.ReadPixels(new Rect(0, 0, size * 2, size * 2), 0, 0);
                big.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                var tex = Resize(big, size);
                Object.DestroyImmediate(big);
                return SaveIcon(d, tex);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static Texture2D Resize(Texture src, int size)
        {
            if (src == null) return null;
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return t;
        }

        private static Texture2D SaveIcon(SBGCosmeticDefinition d, Texture2D tex)
        {
            if (tex == null) return null;
            string dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(d)).Replace('\\', '/');
            string path = $"{dir}/{SBGSkinnedBaker.Safe(d.cosmeticId)}_icon.png";
            File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Undo.RecordObject(d, "Icon");
            d.icon = icon;
            EditorUtility.SetDirty(d);
            return icon;
        }
    }
}
