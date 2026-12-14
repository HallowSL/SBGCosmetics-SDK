using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>Jiggle row: bone (with dropdown) + children toggle, preset, and the three sliders (like the HANDS OVER SDK).</summary>
    [CustomPropertyDrawer(typeof(SBGJiggleBone))]
    public class SBGJiggleBoneDrawer : PropertyDrawer
    {
        private static float Line => EditorGUIUtility.singleLineHeight + 2f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => Line * 7f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var def = property.serializedObject.targetObject as SBGCosmeticDefinition;
            var bone = property.FindPropertyRelative("bone");
            var kids = property.FindPropertyRelative("includeChildren");
            var preset = property.FindPropertyRelative("preset");
            var stiff = property.FindPropertyRelative("stiffness");
            var damp = property.FindPropertyRelative("damping");
            var grav = property.FindPropertyRelative("gravity");
            var maxAngle = property.FindPropertyRelative("maxAngle");
            var inertia = property.FindPropertyRelative("inertia");

            EditorGUI.BeginProperty(position, label, property);
            var r = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);

            // line 1: bone + dropdown + children
            const float toggleW = 90f, dropW = 22f;
            var boneRect = new Rect(r.x, r.y, r.width - toggleW - dropW - 8, r.height);
            bone.stringValue = EditorGUI.TextField(boneRect, new GUIContent("Bone", "Tail base, ear, hair root, …"), bone.stringValue);
            var dropRect = new Rect(boneRect.xMax + 2, r.y, dropW, r.height);
            if (GUI.Button(dropRect, new GUIContent("▾", def != null && def.prefab != null ? $"Bones of {def.prefab.name}" : "Set the costume model first")))
            {
                var menu = new GenericMenu();
                var bones = SBGJiggleTools.CandidateBones(def);
                if (bones.Count == 0) menu.AddDisabledItem(new GUIContent("No free bones (all are driven by the Humanoid avatar)"));
                var so = property.serializedObject;
                var path = bone.propertyPath;
                foreach (var b in bones)
                {
                    var name = b;
                    menu.AddItem(new GUIContent(name.Replace("/", "∕")), name == bone.stringValue, () =>
                    {
                        so.Update();
                        so.FindProperty(path).stringValue = name;
                        so.ApplyModifiedProperties();
                    });
                }
                menu.DropDown(dropRect);
            }
            kids.boolValue = EditorGUI.ToggleLeft(new Rect(dropRect.xMax + 4, r.y, toggleW, r.height), "+ children", kids.boolValue);

            // line 2: preset
            r.y += Line;
            EditorGUI.BeginChangeCheck();
            EditorGUI.PropertyField(r, preset);
            if (EditorGUI.EndChangeCheck() && preset.enumValueIndex != (int)SBGJigglePreset.Custom)
            {
                var tmp = new SBGJiggleBone { preset = (SBGJigglePreset)preset.enumValueIndex };
                tmp.ApplyPreset();
                stiff.floatValue = tmp.stiffness; damp.floatValue = tmp.damping; grav.floatValue = tmp.gravity;
                maxAngle.floatValue = tmp.maxAngle; inertia.floatValue = tmp.inertia;
            }

            // lines 3-5: values (editing one switches the preset to Custom)
            EditorGUI.BeginChangeCheck();
            r.y += Line; EditorGUI.Slider(r, stiff, 0f, 1f);
            r.y += Line; EditorGUI.Slider(r, damp, 0f, 1f);
            r.y += Line; EditorGUI.Slider(r, grav, 0f, 1f);
            r.y += Line; EditorGUI.Slider(r, maxAngle, 1f, 90f);
            r.y += Line; EditorGUI.Slider(r, inertia, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) preset.enumValueIndex = (int)SBGJigglePreset.Custom;
            EditorGUI.EndProperty();
        }
    }

    public static class SBGJiggleTools
    {
        private static readonly Regex Splitter = new Regex(@"[^A-Za-z0-9]+|(?<=[a-z])(?=[A-Z])|(?<=[A-Za-z])(?=[0-9])");

        private static readonly (string[] words, SBGJigglePreset preset)[] Kinds =
        {
            (new[] { "ponytail", "braid", "pigtail", "twintail", "longhair" }, SBGJigglePreset.LongHair),
            (new[] { "hair", "bang", "bangs", "fringe", "ahoge", "sidehair", "forelock" }, SBGJigglePreset.Hair),
            (new[] { "breast", "breasts", "boob", "boobs", "bust", "oppai", "pecs" }, SBGJigglePreset.Breasts),
            (new[] { "belly", "fat", "stomach", "tummy" }, SBGJigglePreset.Belly),
            (new[] { "butt", "glute", "glutes", "buttock", "buttocks" }, SBGJigglePreset.Butt),
            (new[] { "tail", "tentacle" }, SBGJigglePreset.Tail),
            (new[] { "ear", "ears" }, SBGJigglePreset.Ears),
            (new[] { "antenna", "antennae", "whisker", "whiskers", "feeler" }, SBGJigglePreset.Antenna),
            (new[] { "cape", "cloak", "mantle" }, SBGJigglePreset.Cape),
            (new[] { "skirt", "coat", "cloth", "sleeve", "dress", "robe", "apron", "hood" }, SBGJigglePreset.Cloth),
            (new[] { "ribbon", "tie", "scarf", "tassel", "earring", "chain", "bell", "charm", "strap", "bow" }, SBGJigglePreset.Accessory),
            (new[] { "jiggle", "spring", "dyn", "dynamic", "physics", "phys", "swing" }, SBGJigglePreset.Soft),
        };

        // helper/effect points that some rigs carry (3ds Max biped, game exports): never jiggle these
        private static readonly string[] Ignore = { "nub", "footsteps", "end", "bullet", "hurt", "buff", "skill", "spell", "attack", "attact", "effect", "fx", "socket", "point", "locator" };

        // skeleton/helper names: never a jiggle chain even when unnamed-chain detection would match
        private static readonly string[] Structural =
        {
            "root", "hip", "hips", "pelvis", "spine", "chest", "torso", "body", "neck", "head", "shoulder", "clavicle", "clav", "arm",
            "upperarm", "forearm", "elbow", "wrist", "hand", "palm", "finger", "thumb", "index", "middle", "ring", "pinky", "little",
            "leg", "thigh", "knee", "calf", "shin", "ankle", "foot", "toe", "ball", "heel", "twist", "roll", "ik", "fk", "pole", "target",
            "helper", "ctrl", "control", "master", "main", "origin", "motion", "armature", "skeleton", "rig", "bip", "biped", "reference",
            // face rigs: eyelids, brows, lips, … are posed by expressions, not physics
            "jaw", "eye", "eyes", "eyelid", "lid", "lids", "brow", "brows", "eyebrow", "lash", "lashes", "lip", "lips", "mouth", "tongue",
            "teeth", "tooth", "cheek", "cheeks", "nose", "nostril", "chin", "face", "facial", "blink", "pupil", "iris", "smile", "corner",
            // weapons and props carried on the body
            "sword", "weapon", "wpn", "gun", "gunblade", "blade", "shield", "prop", "attach", "attachment", "sheath", "scabbard", "axe", "staff",
        };

        /// <summary>Animator with a Humanoid avatar in the costume model, plus the transforms that avatar drives.</summary>
        private static Transform ModelRoot(SBGCosmeticDefinition d, out HashSet<Transform> human)
        {
            human = new HashSet<Transform>();
            if (d == null || d.prefab == null) return null;
            var anim = d.prefab.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null && a.avatar.isHuman);
            var root = anim != null ? anim.transform : d.prefab.transform;
            if (anim != null)
            {
                var names = new HashSet<string>(anim.avatar.humanDescription.human.Select(h => h.boneName));
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (names.Contains(t.name)) human.Add(t);
            }
            return root;
        }

        /// <summary>Bones that can jiggle (not driven by the Humanoid avatar), in hierarchy order.</summary>
        public static List<string> CandidateBones(SBGCosmeticDefinition d)
        {
            var root = ModelRoot(d, out var human);
            if (root == null) return new List<string>();
            var renderers = new HashSet<Transform>(root.GetComponentsInChildren<Renderer>(true).Select(r => r.transform));
            return root.GetComponentsInChildren<Transform>(true)
                .Where(t => t != root && !human.Contains(t) && !renderers.Contains(t))
                .Select(t => t.name).Distinct().ToList();
        }

        /// <summary>
        /// Adds jiggle bones for costume bones whose names look like hair, tails, ears, breasts, skirts, …; and, for rigs with
        /// generic names (Bone001…), chains of skinned bones that hang off the body but aren't part of the Humanoid avatar.
        /// </summary>
        public static int FindBones(SBGCosmeticDefinition d, List<string> log = null)
        {
            var root = ModelRoot(d, out var human);
            if (root == null || d.costume == null) return 0;
            var weighted = new HashSet<Transform>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in smr.bones) if (b != null) weighted.Add(b);

            var humanByTransform = HumanBones(d);
            var hits = new Dictionary<Transform, SBGJigglePreset>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root || human.Contains(t)) continue;
                var tokens = Splitter.Split(t.name).Where(s => s.Length > 0).Select(s => s.ToLowerInvariant()).ToList();
                if (tokens.Any(Ignore.Contains)) continue;
                // a chain that contains body bones (a helper above the legs, the skeleton root, …) is never jiggle
                if (t.GetComponentsInChildren<Transform>(true).Any(c => c != t && human.Contains(c))) continue;
                bool found = false;
                foreach (var (words, preset) in Kinds)
                    if (words.Any(tokens.Contains)) { hits[t] = preset; found = true; break; }
                if (found) continue;

                // unnamed chain: a skinned bone with skinned bones under it, hanging off a humanoid bone, with no
                // skeleton-sounding name (k_root, hip, twist, …)
                if (tokens.Any(Structural.Contains)) continue;
                // off the head, only real strands (3+ bones deep) count: short head bones are usually face controls
                if (t.parent != null && humanByTransform.TryGetValue(t.parent, out var parentBone) &&
                    (parentBone == HumanBodyBones.Head || parentBone == HumanBodyBones.Neck) && ChainDepth(t) < 3) continue;
                if (weighted.Contains(t) && t.parent != null && human.Contains(t.parent) &&
                    t.GetComponentsInChildren<Transform>(true).Any(c => c != t && weighted.Contains(c)))
                    hits[t] = GuessByPlace(t.parent, humanByTransform);
            }

            var existing = new HashSet<string>((d.costume.jiggleBones ?? new List<SBGJiggleBone>()).Where(c => c != null).Select(c => c.bone));
            Undo.RecordObject(d, "Find jiggle bones");
            if (d.costume.jiggleBones == null) d.costume.jiggleBones = new List<SBGJiggleBone>();
            int added = 0;
            foreach (var kv in hits.OrderBy(k => Depth(k.Key, root)))
            {
                // topmost of each chain only; "+ children" covers the rest
                bool nested = false;
                for (var p = kv.Key.parent; p != null && p != root; p = p.parent) if (hits.ContainsKey(p)) { nested = true; break; }
                if (nested || existing.Contains(kv.Key.name)) continue;
                var c = new SBGJiggleBone { bone = kv.Key.name, preset = kv.Value, includeChildren = true };
                c.ApplyPreset();
                d.costume.jiggleBones.Add(c);
                existing.Add(c.bone);
                log?.Add($"Jiggle: {c.bone} ({c.preset})");
                added++;
            }
            EditorUtility.SetDirty(d);
            return added;
        }

        /// <summary>Which humanoid bone each transform is, for guessing unnamed chains.</summary>
        private static Dictionary<Transform, HumanBodyBones> HumanBones(SBGCosmeticDefinition d)
        {
            var map = new Dictionary<Transform, HumanBodyBones>();
            var anim = d.prefab != null ? d.prefab.GetComponentsInChildren<Animator>(true).FirstOrDefault(a => a.avatar != null && a.avatar.isHuman) : null;
            if (anim == null) return map;
            var byName = anim.transform.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var hb in anim.avatar.humanDescription.human)
            {
                int i = System.Array.IndexOf(HumanTrait.BoneName, hb.humanName);
                if (i >= 0 && byName.TryGetValue(hb.boneName, out var t)) map[t] = (HumanBodyBones)i;
            }
            return map;
        }

        /// <summary>Unnamed chain: a tail off the hips/lower spine, hair off the head, an ear off the head's side, else soft.</summary>
        private static SBGJigglePreset GuessByPlace(Transform parent, Dictionary<Transform, HumanBodyBones> human)
        {
            if (!human.TryGetValue(parent, out var hb)) return SBGJigglePreset.Soft;
            switch (hb)
            {
                case HumanBodyBones.Hips: case HumanBodyBones.Spine: return SBGJigglePreset.Tail;
                case HumanBodyBones.Head: case HumanBodyBones.Neck: return SBGJigglePreset.Hair;
                case HumanBodyBones.Chest: case HumanBodyBones.UpperChest: return SBGJigglePreset.Cloth;
                default: return SBGJigglePreset.Soft;
            }
        }

        /// <summary>Longest run of bones from t down (t itself = 1).</summary>
        private static int ChainDepth(Transform t)
        {
            int best = 0;
            for (int i = 0; i < t.childCount; i++) best = Mathf.Max(best, ChainDepth(t.GetChild(i)));
            return best + 1;
        }

        private static int Depth(Transform t, Transform root)
        {
            int n = 0;
            for (; t != null && t != root; t = t.parent) n++;
            return n;
        }

        private static readonly Dictionary<int, GameObject> LastPrefab = new Dictionary<int, GameObject>();

        /// <summary>Buttons under the costume settings.</summary>
        public static void DrawButtons(SBGCosmeticDefinition d, SerializedObject so)
        {
            // Auto Find: run once whenever the costume's model changes (and the first time it's shown)
            if (d.costume != null && d.costume.autoFindJiggleBones && d.prefab != null && Event.current.type == EventType.Layout)
            {
                int key = d.GetInstanceID();
                if (!LastPrefab.TryGetValue(key, out var last) || last != d.prefab)
                {
                    LastPrefab[key] = d.prefab;
                    so.ApplyModifiedProperties();
                    if (FindBones(d) > 0) so.Update();
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (d.costume != null)
                {
                    EditorGUI.BeginChangeCheck();
                    bool auto = GUILayout.Toggle(d.costume.autoFindJiggleBones, new GUIContent(" Auto Find", "Find jiggle bones automatically when the model is set and before every build (only adds missing ones)."), GUILayout.Width(90), GUILayout.Height(20));
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(d, "Auto Find Jiggle Bones");
                        d.costume.autoFindJiggleBones = auto;
                        EditorUtility.SetDirty(d);
                        if (auto) LastPrefab.Remove(d.GetInstanceID());
                        so.Update();
                    }
                }
                if (GUILayout.Button(new GUIContent("Find Jiggle Bones", "Adds tails, ears, hair, breasts, skirts, … found by bone name, plus unnamed bone chains hanging off the body."), GUILayout.Height(20)))
                {
                    so.ApplyModifiedProperties();
                    int n = FindBones(d);
                    so.Update();
                    EditorWindow.focusedWindow?.ShowNotification(new GUIContent(n > 0 ? $"Added {n} jiggle bone(s)" : "No jiggle bones found"));
                }
                var preview = Object.FindObjectsByType<SBGCostumePreview>(FindObjectsSortMode.None).FirstOrDefault();
                using (new EditorGUI.DisabledScope(d.costume?.jiggleBones == null || d.costume.jiggleBones.Count == 0))
                    if (GUILayout.Button(new GUIContent("Clear", "Remove every jiggle bone (Auto Find adds them again the next time the model changes or you build with an empty list)."), GUILayout.Width(50), GUILayout.Height(20)))
                    {
                        so.ApplyModifiedProperties();
                        Undo.RecordObject(d, "Clear jiggle bones");
                        d.costume.jiggleBones.Clear();
                        EditorUtility.SetDirty(d);
                        so.Update();
                    }
                using (new EditorGUI.DisabledScope(preview == null))
                    if (GUILayout.Button(new GUIContent("Refresh Preview", preview == null ? "Open a costume preview first (Preview in Scene)." : "Rebuild the costume preview with the current jiggle settings."), GUILayout.Height(20)))
                    {
                        so.ApplyModifiedProperties();
                        preview.settings = d.costume;
                        preview.Rebuild();
                    }
            }
            var free = new HashSet<string>(CandidateBones(d));
            foreach (var j in d.costume?.jiggleBones ?? new List<SBGJiggleBone>())
                if (j != null && !string.IsNullOrWhiteSpace(j.bone) && d.prefab != null && !free.Contains(j.bone))
                    EditorGUILayout.HelpBox($"Jiggle bone '{j.bone}' isn't a free bone of the model (missing, or driven by the Humanoid avatar), so it won't move.", MessageType.Warning);
        }
    }
}
