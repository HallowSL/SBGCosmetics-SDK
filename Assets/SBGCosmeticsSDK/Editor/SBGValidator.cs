using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    public static class SBGRig
    {
        private static SBGRigData _data;
        public static TextAsset Json => AssetDatabase.LoadAssetAtPath<TextAsset>(SBGSDKSettings.RigJsonPath);
        public static SBGRigData Data
        {
            get
            {
                if (_data == null && Json != null) _data = SBGRigData.Parse(Json.text);
                return _data;
            }
        }
        public static void Reload() => _data = null;
    }

    public static class SBGValidator
    {
        private static readonly Regex IdRegex = new Regex(@"^[a-z0-9_\-]+\.[a-z0-9_\-\.]+$");

        public static bool HasErrors(IEnumerable<SBGIssue> issues) => issues.Any(i => i.Severity == SBGSeverity.Error);

        public static List<SBGIssue> Validate(SBGCosmeticDefinition d)
        {
            var r = new List<SBGIssue>();
            void E(string m, Object c = null) => r.Add(new SBGIssue(SBGSeverity.Error, m, c ?? d));
            void W(string m, Object c = null) => r.Add(new SBGIssue(SBGSeverity.Warning, m, c ?? d));
            void I(string m, Object c = null) => r.Add(new SBGIssue(SBGSeverity.Info, m, c ?? d));

            if (string.IsNullOrWhiteSpace(d.cosmeticId) || !IdRegex.IsMatch(d.cosmeticId))
                E("Cosmetic id must look like 'yourname.cosmetic_name' (lower case letters, digits, _ - .).");
            if (string.IsNullOrWhiteSpace(d.displayName)) W("No display name.");
            if (string.IsNullOrWhiteSpace(d.author)) W("No author.");

            if (d.icon == null) W("No icon: the menu button will be empty. Use 'Render Icon'.");
            else
            {
                if (d.icon.width != d.icon.height) W($"Icon is {d.icon.width}x{d.icon.height}; base game icons are square 128x128.", d.icon);
                var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(d.icon)) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.Sprite) I("Icon isn't imported as a Sprite; the plugin will make one at runtime.", d.icon);
            }

            if (SBGCategories.IsFaceFeature(d.category))
            {
                if (d.faceTexture == null) E("Face features need a face texture.");
                if (d.faceMask == null) W("No face mask: the game uses it to cut the feature out of the face.");
                if (d.cyclops && d.category != SBGCategory.Eyes) W("Cyclops only means something for eyes.");
                return r;
            }

            if (d.prefab == null) { E("No prefab/model assigned."); return r; }

            // scripts can't travel in the bundle unless the game has them
            foreach (var mb in d.prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) { E("Prefab has a missing script."); continue; }
                var ns = mb.GetType().Namespace ?? "";
                if (!ns.StartsWith("UnityEngine") && !ns.StartsWith("TMPro"))
                    W($"Component '{mb.GetType().Name}' on '{mb.name}' is a custom script; it will be missing in game.", mb);
            }

            var rig = SBGRig.Data;
            if (d.category != SBGCategory.Costume && d.variations != null)
            {
                var modelMats = d.prefab != null ? new HashSet<Material>(d.prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null)) : new HashSet<Material>();
                for (int vi = 0; vi < d.variations.Count; vi++)
                {
                    var v = d.variations[vi];
                    if (v == null) continue;
                    if (v.tint.maxColorComponent < 0.05f && v.tint != default)
                        W($"Variation {vi}: Tint is black, so the model will render black on this dot. Use white to leave the colour unchanged.");
                    foreach (var x in v.otherMaterials ?? new List<SBGVariationTexture>())
                        if (x != null && x.material != null && modelMats.Count > 0 && !modelMats.Contains(x.material))
                            W($"Variation {vi}: Other Materials uses '{x.material.name}', which isn't on the model.");
                }
            }
            if (d.category != SBGCategory.Costume && d.costume?.skinColors != null && d.costume.skinColors.Count > 0)
                W("Skin Colors only apply to full-body costumes and are ignored here. Use Variations for colour options on this cosmetic.");
            switch (d.category)
            {
                case SBGCategory.Clothing:
                case SBGCategory.Shoes:
                {
                    var smr = d.prefab.GetComponent<SkinnedMeshRenderer>();
                    var order = d.category == SBGCategory.Shoes ? rig?.shoeBones : rig?.bodyBones;
                    if (smr == null || smr.sharedMesh == null) { E("Clothing/Shoes need a baked prefab with a SkinnedMeshRenderer on its root. Assign 'Skinned Source' and click 'Bake Skinned Mesh'."); break; }
                    if (order != null && smr.sharedMesh.bindposes.Length != order.Count)
                        E($"Mesh has {smr.sharedMesh.bindposes.Length} bones, the game's {(d.category == SBGCategory.Shoes ? "shoes" : "body")} renderer has {order.Count}. Bake it.");
                    if (!smr.sharedMesh.isReadable) W("Mesh isn't Read/Write enabled; the plugin can't remap it if the game's bone order changes.", smr.sharedMesh);
                    if (smr.sharedMesh.blendShapeCount > 0) I("Blend shapes are kept but the game doesn't drive them.");
                    if (smr.sharedMaterials.Length > 1) I("The game applies variation textures per material index (Material Index on variations).");
                    break;
                }
                case SBGCategory.Costume:
                {
                    var anim = d.prefab.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null);
                    if (d.prefab.GetComponentsInChildren<Animator>(true).Length == 0)
                        E($"'{d.prefab.name}' has no Animator (is it a baked clothing mesh?). Set Prefab to the costume's model FBX.");
                    else if (anim == null || !anim.avatar.isHuman)
                        E("Costumes need a Humanoid model: select the FBX ▸ Rig ▸ Animation Type = Humanoid ▸ Apply.");
                    else if (!anim.avatar.isValid)
                        E("The model's Humanoid avatar is invalid: select the FBX ▸ Rig ▸ Configure… and fix the red bones (Pose ▸ Enforce T-Pose often helps).");
                    if (d.prefab.GetComponentsInChildren<Renderer>(true).Length == 0) E("The costume has no renderers.");
                    var smrs = d.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    int verts = smrs.Where(s => s.sharedMesh != null).Sum(s => s.sharedMesh.vertexCount);
                    if (verts > 60000) W($"{verts} skinned vertices: heavy for an 8-player game. Consider decimating.");
                    if (d.costume.scale <= 0f) E("Costume scale must be > 0.");
                    var used = d.prefab.GetComponentsInChildren<Renderer>(true).SelectMany(x => x.sharedMaterials).Where(m => m != null).ToList();
                    foreach (var g in (d.costume.skinColors ?? new List<SBGSkinColorVariant>()).Where(v => v != null).GroupBy(v => v.swatch).Where(g => g.Count() > 1))
                        W($"Skin colour {g.Key} is listed {g.Count()} times; only the first is used.");
                    foreach (var v in (d.costume.skinColors ?? new List<SBGSkinColorVariant>()).Where(v => v != null))
                        foreach (var sw in v.swaps.Where(x => x != null))
                        {
                            if (sw.material == null) { E($"Skin colour {v.swatch}: a swap has no material."); continue; }
                            if (!used.Contains(sw.material)) W($"Skin colour {v.swatch}: '{sw.material.name}' isn't used by the costume.", sw.material);
                            if (sw.replacement == null && sw.texture == null && !sw.overrideColor) I($"Skin colour {v.swatch}: swap for '{sw.material.name}' changes nothing.");
                        }
                    break;
                }
                case SBGCategory.Club:
                {
                    var b = Bounds(d.prefab);
                    if (d.autoAlignClub) I("Auto Align Club: the thin end is used as the grip and the wide end as the head.");
                    else if (b.size.z < b.size.y) W("Game clubs point along +Z from the grip (pivot). This one is taller than long; check its orientation, or turn on Auto Align Club.");
                    float length = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    if (length > 0f && d.fitToGameSize)
                        I($"Club is {length:0.##} m long; it will be scaled x{FinalModelScale(d):0.###} to the game's ~{GameClubLength} m.");
                    else if (length * d.modelScale > GameClubLength * 1.5f || length * d.modelScale < GameClubLength * 0.6f)
                        W($"Club will be {length * d.modelScale:0.##} m long; game clubs are ~{GameClubLength} m. Turn on Fit To Game Size or change Model Scale.");
                    break;
                }
                case SBGCategory.Golfball:
                {
                    var b = Bounds(d.prefab);
                    float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                    if (size <= 0f) break;
                    if (d.fitToGameSize)
                        I($"Ball is {size:0.###} m across; it will be scaled x{FinalModelScale(d):0.###} to match the game's balls ({GameBallSize} m).");
                    else if (size * d.modelScale < GameBallSize * 0.75f || size * d.modelScale > GameBallSize * 1.4f)
                        W($"Ball will be {size * d.modelScale:0.###} m across; game balls are {GameBallSize} m. Turn on Fit To Game Size or change Model Scale.");
                    if (b.center.magnitude > 0.01f)
                    {
                        if (d.centerOnOrigin) I($"Ball is {b.center.magnitude:0.###} m off-centre; Center On Origin moves it back.");
                        else W("The ball isn't centred on the prefab origin. Turn on Center On Origin to fix it automatically.");
                    }
                    break;
                }
                default:
                {
                    var b = Bounds(d.prefab);
                    // where it ends up in game: Placement Position + Placement Rotation * (Model Scale * model)
                    var placed = d.placementPosition + Quaternion.Euler(d.placementRotation) * (b.center * FinalModelScale(d));
                    if (b.size != Vector3.zero && (placed.y < 0.9f || placed.y > 2.4f))
                        W($"This sits at Y {placed.y:0.00} on the golfer; the head is around Y 1.3-1.8. Use 'Fit to Head', or 'Preview in Scene' and move it onto the head.");
                    if (d.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0)
                        W("Skinned meshes in head slots don't follow the head bones; use plain MeshRenderers.");
                    break;
                }
            }

            foreach (var row in d.materials.Where(m => m != null && m.material != null))
            {
                if (row.shader == SBGShaderMode.Custom && string.IsNullOrWhiteSpace(row.customShader))
                    E($"Material '{row.material.name}' uses Custom shader mode without a shader name.", row.material);
                if (row.KeptOnLit)
                    I($"Material '{row.material.name}' is transparent, so it's built with the game's Lit shader instead of Toon (the toon shader is always solid).", row.material);
            }

            for (int i = 0; i < d.variations.Count; i++)
                if (d.variations[i] != null && d.variations[i].texture == null && d.variations[i].tint == Color.white)
                    I($"Variation {i} has no texture and a white tint (looks like the default).");
            return r;
        }

        /// <summary>
        /// Where the game's own head items sit on the golfer (measured from its hats, hair, glasses and masks):
        /// target width (x) and where a reference point of the model goes. Head is ~0.56 m wide, centred at z -0.1.
        /// </summary>
        private struct HeadFit { public float width; public Vector3 target; public int anchorY; public bool anchorFront; }

        private static HeadFit HeadFitFor(SBGCategory c)
        {
            switch (c)
            {
                case SBGCategory.Hair:      return new HeadFit { width = 0.66f, target = new Vector3(0f, 1.82f, -0.10f), anchorY = 1 };   // top of the hair on top of the head
                case SBGCategory.Head:      return new HeadFit { width = 0.68f, target = new Vector3(0f, 1.26f, -0.08f), anchorY = -1 };  // whole-head masks/helmets from the neck up
                case SBGCategory.Face:      return new HeadFit { width = 0.59f, target = new Vector3(0f, 1.52f, 0.21f), anchorY = 0, anchorFront = true }; // glasses: front of the face
                case SBGCategory.FaceLower: return new HeadFit { width = 0.50f, target = new Vector3(0f, 1.40f, 0.20f), anchorY = 0, anchorFront = true }; // masks, beards
                default:                    return new HeadFit { width = 0.62f, target = new Vector3(0f, 1.55f, -0.10f), anchorY = -1 }; // hats: brim on the head
            }
        }

        private static Bounds RotatedBounds(GameObject go, Quaternion r)
        {
            var pts = RootSpacePoints(go);
            if (pts.Count == 0) return new Bounds();
            var rs = go.transform.localScale;
            var b = new Bounds(r * Vector3.Scale(rs, pts[0]), Vector3.zero);
            for (int i = 1; i < pts.Count; i++) b.Encapsulate(r * Vector3.Scale(rs, pts[i]));
            return b;
        }

        /// <summary>Fit to Head: the Model Scale and Head Position that put this model where the game's own items of its slot sit.</summary>
        public static bool FitToHead(SBGCosmeticDefinition d, out float scale, out Vector3 position)
        {
            scale = 1f; position = Vector3.zero;
            if (d == null || d.prefab == null) return false;
            var b = RotatedBounds(d.prefab, Quaternion.Euler(d.placementRotation)); // root scale applied, Model Scale not
            if (b.size.x < 1e-5f) return false;
            var f = HeadFitFor(d.category);
            scale = Mathf.Clamp(f.width / b.size.x, 0.00001f, 100000f);
            var anchor = new Vector3(b.center.x, f.anchorY < 0 ? b.min.y : f.anchorY > 0 ? b.max.y : b.center.y, f.anchorFront ? b.max.z : b.center.z);
            position = f.target - anchor * scale;
            return true;
        }

        /// <summary>
        /// What the plugin applies to the model (manifest modelRotation / modelCenter / modelOffset): root-space point p goes to
        /// rot * (p - center) + offset, then everything is scaled by FinalModelScale and the prefab's own root scale.
        /// Combines the automatic part (club auto-align, ball centring) with Placement Position / Rotation, so that in the
        /// anchor's space (head, hand, ball centre) the model ends up at  position + Rotation * (scaled, auto-placed model).
        /// </summary>
        public static void Placement(SBGCosmeticDefinition d, out Quaternion rotation, out Vector3 center, out Vector3 offset)
        {
            rotation = Quaternion.identity; center = ModelCenter(d); offset = Vector3.zero;
            if (d == null || d.prefab == null) return;
            if (ClubAlignment(d, out var r0, out var c0, out var o0)) { rotation = r0; center = c0; offset = o0; }
            if (!SBGCategories.IsPlaceable(d.category)) return;
            var R = Quaternion.Euler(d.placementRotation);
            var k = d.prefab.transform.localScale * FinalModelScale(d);
            var P = d.placementPosition;
            rotation = R * rotation;
            offset = R * offset + new Vector3(k.x != 0 ? P.x / k.x : 0f, k.y != 0 ? P.y / k.y : 0f, k.z != 0 ? P.z / k.z : 0f);
        }

        /// <summary>Diameter of the base game balls (GolfBall_Tennis, _Billiard, _SoftBall meshes).</summary>
        public const float GameBallSize = 0.301f;

        /// <summary>Typical length of the base game clubs (grip to tip along +Z; they range 1.02-1.26 m).</summary>
        public const float GameClubLength = 1.12f;

        /// <summary>The scale the plugin applies to the model (manifest "modelScale").</summary>
        public static float FinalModelScale(SBGCosmeticDefinition d)
        {
            float s = Mathf.Max(0.00001f, d.modelScale);
            if (d.category == SBGCategory.Golfball && d.fitToGameSize && d.prefab != null)
            {
                var b = Bounds(d.prefab);
                float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (size > 0.0001f) s *= GameBallSize / size;
            }
            else if (d.category == SBGCategory.Club && d.fitToGameSize && d.prefab != null)
            {
                var b = Bounds(d.prefab);
                float length = Mathf.Max(b.size.x, b.size.y, b.size.z); // the longest side, so a mis-rotated club still fits
                if (length > 0.0001f) s *= GameClubLength / length;
            }
            if (d.category != SBGCategory.Golfball && d.category != SBGCategory.Club && !SBGCategories.IsHeadSlot(d.category)) s = 1f;
            return s;
        }

        /// <summary>
        /// Club auto-align: rotation + offsets so that root-space point p ends up at R*(p - center) + offset (before scaling):
        /// grip on the origin (handle slightly behind it, like the game's clubs), shaft along +Z, head towards +Y.
        /// </summary>
        public static bool ClubAlignment(SBGCosmeticDefinition d, out Quaternion rotation, out Vector3 center, out Vector3 offset)
        {
            rotation = Quaternion.identity; center = offset = Vector3.zero;
            if (d.category != SBGCategory.Club || !d.autoAlignClub || d.prefab == null) return false;
            var pts = RootSpacePoints(d.prefab);
            if (pts.Count < 4) return false;

            var min = pts[0]; var max = pts[0];
            foreach (var p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            var size = max - min;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            float len = size[axis];
            if (len < 1e-5f) return false;

            // the 15% at each end: the wider one is the head
            float lo = min[axis] + len * 0.15f, hi = max[axis] - len * 0.15f;
            var a = pts.Where(p => p[axis] <= lo).ToList();
            var b = pts.Where(p => p[axis] >= hi).ToList();
            float Spread(List<Vector3> s)
            {
                if (s.Count == 0) return 0f;
                float r = 0f;
                for (int k = 0; k < 3; k++) if (k != axis) r += s.Max(p => p[k]) - s.Min(p => p[k]);
                return r;
            }
            bool headAtMax = Spread(b) >= Spread(a);
            var grip = headAtMax ? a : b;
            var head = headAtMax ? b : a;
            var z = Vector3.zero; z[axis] = headAtMax ? 1f : -1f;

            // shaft line: the middle of the grip end
            var gripMid = Vector3.zero; foreach (var p in grip) gripMid += p; gripMid /= Mathf.Max(1, grip.Count);
            var headMid = Vector3.zero; foreach (var p in head) headMid += p; headMid /= Mathf.Max(1, head.Count);

            // head sticks out sideways from the shaft: that direction becomes +Y
            var side = headMid - gripMid; side[axis] = 0f;
            if (side.sqrMagnitude < 1e-10f)
            {
                // symmetric head: use its wider side
                int other1 = (axis + 1) % 3, other2 = (axis + 2) % 3;
                float w1 = head.Max(p => p[other1]) - head.Min(p => p[other1]);
                float w2 = head.Max(p => p[other2]) - head.Min(p => p[other2]);
                side = Vector3.zero; side[w1 >= w2 ? other1 : other2] = 1f;
            }
            var y = side.normalized;
            rotation = Quaternion.Inverse(Quaternion.LookRotation(z, y)); // maps z -> +Z, y -> +Y

            var gripEnd = gripMid; gripEnd[axis] = headAtMax ? min[axis] : max[axis];
            center = gripEnd;
            offset = new Vector3(0f, 0f, -0.12f * len); // a bit of handle behind the hand, like the game's clubs
            return true;
        }

        /// <summary>Every vertex of the prefab's meshes in its root's space (skinned meshes in their current pose).</summary>
        private static List<Vector3> RootSpacePoints(GameObject go)
        {
            var list = new List<Vector3>();
            var inst = Object.Instantiate(go);
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                var root = inst.transform;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) // the editor can read import meshes even without Read/Write
                        foreach (var v in mf.sharedMesh.vertices) list.Add(root.InverseTransformPoint(mf.transform.TransformPoint(v)));
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh == null) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    foreach (var v in m.vertices) list.Add(root.InverseTransformPoint(smr.transform.position + smr.transform.rotation * v));
                    Object.DestroyImmediate(m);
                }
                // unreadable meshes: fall back to the renderer bounds' corners
                if (list.Count == 0)
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        var b = r.bounds;
                        for (int i = 0; i < 8; i++)
                            list.Add(root.InverseTransformPoint(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
                    }
            }
            finally { Object.DestroyImmediate(inst); }
            return list;
        }

        /// <summary>The offset the plugin subtracts from the model (manifest "modelCenter"), in model space before scaling.</summary>
        public static Vector3 ModelCenter(SBGCosmeticDefinition d)
        {
            if (d.category != SBGCategory.Golfball || !d.centerOnOrigin || d.prefab == null) return Vector3.zero;
            var c = Bounds(d.prefab).center; // world space with the root at the origin, unrotated, root scale applied
            var rs = d.prefab.transform.localScale;
            c = new Vector3(rs.x != 0 ? c.x / rs.x : c.x, rs.y != 0 ? c.y / rs.y : c.y, rs.z != 0 ? c.z / rs.z : c.z); // root space
            return c.magnitude > 1e-4f ? c : Vector3.zero;
        }

        /// <summary>
        /// The model's size: world space with the root at the origin, unrotated, root scale applied.
        /// Measured from the actual vertices (skinned meshes in their posed shape), not renderer bounds: a skinned
        /// mesh's bounds box can be far off, e.g. 100x too big when the mesh object is scaled 100 (cm FBX exports).
        /// </summary>
        public static Bounds Bounds(GameObject go)
        {
            if (go == null || go.GetComponentsInChildren<Renderer>(true).Length == 0) return new Bounds();
            var pts = RootSpacePoints(go);
            if (pts.Count == 0) return new Bounds();
            var rs = go.transform.localScale;
            var b = new Bounds(Vector3.Scale(rs, pts[0]), Vector3.zero);
            for (int i = 1; i < pts.Count; i++) b.Encapsulate(Vector3.Scale(rs, pts[i]));
            return b;
        }
    }
}
