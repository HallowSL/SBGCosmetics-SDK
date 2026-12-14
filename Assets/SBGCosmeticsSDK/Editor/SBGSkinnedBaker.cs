using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>
    /// Bakes a clothing/shoes SkinnedMeshRenderer into the exact bone order of the game's body (64) or shoes (67)
    /// renderer. The game swaps clothing by assigning a new sharedMesh to its own renderer, so the bone indices must
    /// line up. Bones the game doesn't have (e.g. a skirt bone) are merged into their closest game ancestor.
    /// </summary>
    public static class SBGSkinnedBaker
    {
        public static bool Bake(SBGCosmeticDefinition d, out string report)
        {
            report = "";
            var rig = SBGRig.Data;
            if (rig == null) { report = "Rig data missing (Data/player_rig.json)."; return false; }
            var src = d.skinnedSource;
            if (src == null && d.prefab != null) src = d.prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (src == null || src.sharedMesh == null) { report = "Assign 'Skinned Source' (a SkinnedMeshRenderer weighted to the game skeleton)."; return false; }

            var order = d.category == SBGCategory.Shoes ? rig.shoeBones : rig.bodyBones;
            var index = new Dictionary<string, int>();
            for (int i = 0; i < order.Count; i++) index[order[i]] = i;

            var srcBones = src.bones;
            if (srcBones == null || srcBones.Length == 0) { report = "The source renderer has no bones."; return false; }
            var map = new int[srcBones.Length];
            var merged = new List<string>();
            int exact = 0;
            for (int i = 0; i < srcBones.Length; i++)
            {
                var t = srcBones[i];
                string found = null;
                for (var x = t; x != null; x = x.parent)
                {
                    var n = Clean(x.name);
                    if (index.ContainsKey(n)) { found = n; break; }
                }
                if (found == null) { found = "Root"; merged.Add($"{(t != null ? t.name : "null")} → Root"); }
                else if (t != null && Clean(t.name) != found) merged.Add($"{t.name} → {found}");
                else exact++;
                map[i] = index.TryGetValue(found, out var j) ? j : 0;
            }
            if (exact == 0) { report = "None of the source bones are named like the game's (Root, Spine1, L_Shoulder...). Weight the mesh to the Reference Rig."; return false; }

            var mesh = Object.Instantiate(src.sharedMesh);
            mesh.name = d.cosmeticId + "_" + d.category;
            var w = mesh.boneWeights;
            for (int v = 0; v < w.Length; v++)
            {
                var b = w[v];
                b.boneIndex0 = map[Mathf.Clamp(b.boneIndex0, 0, map.Length - 1)];
                b.boneIndex1 = map[Mathf.Clamp(b.boneIndex1, 0, map.Length - 1)];
                b.boneIndex2 = map[Mathf.Clamp(b.boneIndex2, 0, map.Length - 1)];
                b.boneIndex3 = map[Mathf.Clamp(b.boneIndex3, 0, map.Length - 1)];
                w[v] = Merge(b);
            }

            // bind poses: the source's own for bones it has, the game's rest for the others (unused by any vertex)
            var srcBind = src.sharedMesh.bindposes;
            var bind = new Matrix4x4[order.Count];
            var set = new bool[order.Count];
            for (int i = 0; i < srcBones.Length && i < srcBind.Length; i++)
            {
                if (srcBones[i] == null || Clean(srcBones[i].name) != order[map[i]] || set[map[i]]) continue;
                bind[map[i]] = srcBind[i];
                set[map[i]] = true;
            }
            for (int j = 0; j < order.Count; j++)
                if (!set[j]) bind[j] = rig.RestInRoot(order[j]).inverse;
            mesh.bindposes = bind;
            mesh.boneWeights = w;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false); // keep it readable

            // assets next to the definition
            string dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(d)).Replace('\\', '/') + "/Baked";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(dir).Replace('\\', '/'), "Baked");
            string meshPath = $"{dir}/{Safe(d.cosmeticId)}_{d.category}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(Safe(d.cosmeticId) + "_" + d.category);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.sharedMaterials = src.sharedMaterials;
            string prefabPath = $"{dir}/{Safe(d.cosmeticId)}_{d.category}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);

            Undo.RecordObject(d, "Bake skinned mesh");
            d.prefab = prefab;
            d.SyncMaterialRows();
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();

            report = $"Baked {mesh.vertexCount} vertices onto the game's {(d.category == SBGCategory.Shoes ? "shoes" : "body")} bone order ({order.Count} bones, {exact} matched by name)." +
                     (merged.Count > 0 ? "\nMerged into parents: " + string.Join(", ", merged.Distinct().Take(20)) + (merged.Count > 20 ? "…" : "") : "");
            return true;
        }

        private static string Clean(string n)
        {
            // Blender exports sometimes prefix the armature name ("Armature:L_Thigh") or add ".001"
            int colon = n.LastIndexOf(':');
            if (colon >= 0) n = n.Substring(colon + 1);
            int dot = n.LastIndexOf('.');
            if (dot > 0 && int.TryParse(n.Substring(dot + 1), out _)) n = n.Substring(0, dot);
            return n;
        }

        /// <summary>After remapping, several slots can point at the same bone: add their weights together.</summary>
        private static BoneWeight Merge(BoneWeight b)
        {
            var acc = new Dictionary<int, float>();
            void Add(int i, float w) { if (w <= 0) return; acc[i] = (acc.TryGetValue(i, out var x) ? x : 0) + w; }
            Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
            var list = acc.OrderByDescending(kv => kv.Value).Take(4).ToList();
            float sum = list.Sum(kv => kv.Value);
            if (sum <= 0) return new BoneWeight { boneIndex0 = 0, weight0 = 1 };
            var r = new BoneWeight();
            for (int k = 0; k < list.Count; k++)
            {
                float w = list[k].Value / sum;
                switch (k)
                {
                    case 0: r.boneIndex0 = list[k].Key; r.weight0 = w; break;
                    case 1: r.boneIndex1 = list[k].Key; r.weight1 = w; break;
                    case 2: r.boneIndex2 = list[k].Key; r.weight2 = w; break;
                    case 3: r.boneIndex3 = list[k].Key; r.weight3 = w; break;
                }
            }
            return r;
        }

        public static string Safe(string s) => System.Text.RegularExpressions.Regex.Replace(string.IsNullOrWhiteSpace(s) ? "cosmetic" : s.Trim(), "[^A-Za-z0-9_]+", "_");
    }
}
