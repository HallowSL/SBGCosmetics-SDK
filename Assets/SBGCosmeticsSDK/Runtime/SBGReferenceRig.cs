using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>
    /// The golfer's skeleton in its rest pose, built from Data/player_rig.json, with a simple skinned mannequin
    /// (boxes rigidly weighted to the game bones, in the game's body bone order). Use it to place head cosmetics,
    /// as the armature to weight clothing to (export it to FBX), and as the target of the costume preview.
    /// None of the game's meshes are used.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class SBGReferenceRig : MonoBehaviour
    {
        public TextAsset rigJson;
        public bool showMannequin = true;
        public bool showBones = true;
        [Tooltip("A plain golf club at the game's size in the golfer's right hand, to compare clubs and held items against. Hidden while a custom club or costume is previewed.")]
        public bool showClub = true;
        [Tooltip("Show the game's real golfer (body, shoes, head, face) instead of the box mannequin. It's loaded straight from your own game install each time; nothing from the game is copied into the project. 'SBG Cosmetics > Load Golfer From Game' turns it on.")]
        public bool useGameGolfer;
        [Tooltip("Skin colour of the game golfer (the game's 8 skin swatches).")]
        public SBGSkinColor skinColor = SBGSkinColor.Yellow;

        /// <summary>Set by the editor: builds the game's golfer under the given Geometry object. Returns false if it couldn't (no game, wrong version).</summary>
        public static System.Func<SBGReferenceRig, Transform, bool> GameGolferBuilder;
        public const string PlaceholderClubName = "SBG_PlaceholderClub";
        public Color boneColor = new Color(1f, 0.75f, 0.1f, 1f);

        [System.NonSerialized] private SBGRigData _data;
        public SBGRigData Data => _data ??= rigJson != null ? SBGRigData.Parse(rigJson.text) : null;

        public Transform BonesRoot => transform.Find("Bones");
        public Transform HeadCosmeticsRoot => GameHumanoid.FindDeep(transform, SBGRigData.HeadCosmeticsRoot);

        public Transform Bone(string name) => GameHumanoid.FindDeep(BonesRoot, name);

        /// <summary>(Re)builds Bones/ and the mannequin.</summary>
        public void Build()
        {
            _data = null;
            var data = Data;
            if (data == null) { Debug.LogError("[SBG SDK] Reference rig has no rig JSON."); return; }
            var old = BonesRoot;
            if (old != null) DestroyImmediate(old.gameObject);
            var oldGeo = transform.Find("Geometry");
            if (oldGeo != null) DestroyImmediate(oldGeo.gameObject);

            var proxy = GameHumanoid.BuildProxy("tmp", data.RestBones(), null);
            var bones = proxy.Find("Bones");
            bones.SetParent(transform, false);
            DestroyImmediate(proxy.gameObject);

            BuildGeometry(data);
            if (showClub) EnsurePlaceholderClub();
        }

        /// <summary>(Re)builds only Geometry/ (game golfer or box mannequin), keeping the bones and whatever is attached to them.</summary>
        public void RebuildGeometry()
        {
            var data = Data;
            if (data == null || BonesRoot == null) { Build(); return; }
            var oldGeo = transform.Find("Geometry");
            if (oldGeo != null) DestroyImmediate(oldGeo.gameObject);
            BuildGeometry(data);
        }

        /// <summary>Game golfer parts that sit on bones (e.g. the face plane) instead of under Geometry.</summary>
        public const string GamePartPrefix = "SBG_Game_";

        private void BuildGeometry(SBGRigData data)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name.StartsWith(GamePartPrefix)).ToList())
                if (t != null) DestroyImmediate(t.gameObject);
            if (!showMannequin) return;
            if (useGameGolfer && GameGolferBuilder != null)
            {
                var geo = new GameObject("Geometry");
                geo.transform.SetParent(transform, false);
                geo.hideFlags = HideFlags.DontSave; // the game's meshes are never saved into the scene; rebuilt on open
                bool ok = false;
                try { ok = GameGolferBuilder(this, geo.transform); }
                catch (System.Exception e) { Debug.LogWarning("[SBG SDK] Couldn't load the golfer from the game: " + e.Message); }
                if (ok) return;
                DestroyImmediate(geo);
            }
            BuildMannequin(data);
        }

#if UNITY_EDITOR
        private void OnEnable()
        {
            // the game golfer isn't saved with the scene: put it back when the scene opens
            if (!useGameGolfer || !showMannequin || transform.Find("Geometry") != null || BonesRoot == null) return;
            UnityEditor.EditorApplication.delayCall += () => { if (this != null && transform.Find("Geometry") == null) RebuildGeometry(); };
        }
#endif

        /// <summary>
        /// The plain club in the right hand (Tool1), built if missing: grip at the origin, shaft along +Z, head towards +Y,
        /// ~1.12 m long like the game's clubs. Returns null when showClub is off.
        /// </summary>
        public Transform EnsurePlaceholderClub()
        {
            var hand = Bone("Tool1") ?? Bone("R_Wrist");
            if (hand == null) return null;
            var existing = hand.Find(PlaceholderClubName);
            if (!showClub)
            {
                if (existing != null) DestroyImmediate(existing.gameObject);
                return null;
            }
            if (existing != null) return existing;

            var club = new GameObject(PlaceholderClubName).transform;
            club.SetParent(hand, false);
            var shader = Shader.Find("Custom/ToonShader") ?? Shader.Find("Universal Render Pipeline/Lit");
            var metal = new Material(shader) { name = "SBG_ClubMetal", color = new Color(0.75f, 0.77f, 0.8f) };
            var grip = new Material(shader) { name = "SBG_ClubGrip", color = new Color(0.15f, 0.15f, 0.17f) };
            const float len = 1.12f;
            float back = -0.12f * len, tip = back + len; // a bit of handle behind the hand, like the game's clubs
            Part(club, PrimitiveType.Cylinder, metal, new Vector3(0, 0, (back + tip) * 0.5f), Quaternion.Euler(90, 0, 0), new Vector3(0.022f, len * 0.5f, 0.022f));
            Part(club, PrimitiveType.Cylinder, grip, new Vector3(0, 0, back + 0.14f), Quaternion.Euler(90, 0, 0), new Vector3(0.034f, 0.14f, 0.034f));
            Part(club, PrimitiveType.Cube, metal, new Vector3(0, 0.045f, tip), Quaternion.identity, new Vector3(0.035f, 0.11f, 0.07f));
            foreach (var t in club.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSaveInBuild;
            return club;
        }

        private static void Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            go.name = type == PrimitiveType.Cube ? "Head" : "Shaft";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public void ResetPose()
        {
            var data = Data;
            if (data == null || BonesRoot == null) { Build(); return; }
            foreach (var b in data.skeleton)
            {
                var t = transform.Find(b.path);
                if (t == null) continue;
                t.localPosition = b.Position;
                t.localRotation = b.Rotation;
                t.localScale = b.Scale;
            }
        }

        // ---------------------------------------------------------------------------------- mannequin
        private void BuildMannequin(SBGRigData data)
        {
            var geo = new GameObject("Geometry").transform;
            geo.SetParent(transform, false);
            var go = new GameObject("SBG_Mannequin");
            go.transform.SetParent(geo, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();

            var order = data.bodyBones;
            var bones = order.Select(Bone).ToArray();
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var weights = new List<BoneWeight>();
            var root = transform;

            Vector3 P(string n) { var b = Bone(n); return b != null ? root.InverseTransformPoint(b.position) : Vector3.zero; }
            void Limb(string bone, string child, float w)
            {
                int i = order.IndexOf(bone);
                if (i < 0 || Bone(bone) == null || Bone(child) == null) return;
                AddBox(verts, tris, weights, P(bone), P(child), w, i);
            }
            void Blob(string bone, Vector3 center, Vector3 size)
            {
                int i = order.IndexOf(bone);
                if (i < 0) return;
                AddCube(verts, tris, weights, center, size, i);
            }

            Blob("Root", P("Root") + new Vector3(0, -0.02f, 0), new Vector3(0.30f, 0.16f, 0.2f));
            Limb("Spine1", "Spine2", 0.26f);
            Limb("Spine2", "Chest", 0.28f);
            Limb("Chest", "Neck", 0.30f);
            Limb("Neck", "Head", 0.10f);
            // the golfer's head is big: eyes at ~1.5 m, hats sit up to ~1.85 m
            Blob("Head", new Vector3(0f, 1.52f, 0.0f), new Vector3(0.62f, 0.56f, 0.56f));
            foreach (var s in new[] { "L_", "R_" })
            {
                Limb(s + "Clav", s + "Shoulder", 0.07f);
                Limb(s + "Shoulder", s + "Forearm", 0.08f);
                Limb(s + "Forearm", s + "Wrist", 0.07f);
                Blob(s + "Wrist", Vector3.Lerp(P(s + "Wrist"), P(s + "Middle1"), 0.6f), Vector3.one * 0.09f);
                foreach (var f in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
                {
                    Limb(s + f + "1", s + f + "2", 0.025f);
                    Limb(s + f + "2", s + f + "3", 0.022f);
                    Limb(s + f + "3", s + f + "4", 0.02f);
                }
                Limb(s + "Thigh", s + "Knee", 0.11f);
                Limb(s + "Knee", s + "Ankle", 0.09f);
                Limb(s + "Ankle", s + "Toe", 0.09f);
                Limb(s + "Toe", s + "Toe_End", 0.08f);
            }

            var mesh = new Mesh { name = "SBG_Mannequin" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bones.Select(b => b != null ? b.worldToLocalMatrix * root.localToWorldMatrix : Matrix4x4.identity).ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = Bone("Root");
            smr.updateWhenOffscreen = true;
            var shader = Shader.Find("Custom/ToonShader") ?? Shader.Find("Universal Render Pipeline/Lit");
            smr.sharedMaterial = new Material(shader) { name = "SBG_Mannequin", color = new Color(0.8f, 0.8f, 0.85f) };
            go.hideFlags = HideFlags.DontSaveInBuild;
        }

        private static void AddBox(List<Vector3> v, List<int> t, List<BoneWeight> w, Vector3 a, Vector3 b, float thick, int bone)
        {
            var dir = b - a;
            float len = dir.magnitude;
            if (len < 1e-4f) return;
            var rot = Quaternion.FromToRotation(Vector3.up, dir / len);
            AddCubeRotated(v, t, w, (a + b) * 0.5f, new Vector3(thick, len, thick), rot, bone);
        }

        private static void AddCube(List<Vector3> v, List<int> t, List<BoneWeight> w, Vector3 c, Vector3 size, int bone) =>
            AddCubeRotated(v, t, w, c, size, Quaternion.identity, bone);

        private static void AddCubeRotated(List<Vector3> v, List<int> t, List<BoneWeight> w, Vector3 c, Vector3 size, Quaternion rot, int bone)
        {
            var h = size * 0.5f;
            // 6 faces, 4 verts each (hard edges)
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var f in n)
            {
                var u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                var r = Vector3.Cross(f, u);
                int start = v.Count;
                Vector3 Corner(float a, float b) => c + rot * Vector3.Scale(f + r * a + u * b, h);
                v.Add(Corner(-1, -1)); v.Add(Corner(1, -1)); v.Add(Corner(1, 1)); v.Add(Corner(-1, 1));
                t.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                for (int i = 0; i < 4; i++) w.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
            }
        }

        private void OnDrawGizmos()
        {
            if (!showBones || BonesRoot == null) return;
            Gizmos.color = boneColor;
            foreach (var t in BonesRoot.GetComponentsInChildren<Transform>())
            {
                if (t.parent == null || t == BonesRoot || t.parent == BonesRoot) continue;
                Gizmos.DrawLine(t.parent.position, t.position);
            }
            var hr = HeadCosmeticsRoot;
            if (hr != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(hr.position, 0.03f);
            }
        }
    }
}
