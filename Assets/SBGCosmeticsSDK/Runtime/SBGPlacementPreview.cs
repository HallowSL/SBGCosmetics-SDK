using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>
    /// On the object 'Preview in Scene' creates for a head item, club or golf ball. Move (W), rotate (E) or scale (R) it
    /// with Unity's tools and the cosmetic's Placement Position / Rotation and Model Scale follow; edit those fields and
    /// this object follows. Only exists in the editor scene; nothing of it goes into the build.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [SelectionBase] // clicking the model in the Scene view selects this object, not the model inside it
    public class SBGPlacementPreview : MonoBehaviour
    {
        public SBGCosmeticDefinition definition;
        [Tooltip("Preview scale per 1.0 of Model Scale (Fit To Game Size factor x the prefab's own scale).")]
        public float scalePerModelScale = 1f;

#if UNITY_EDITOR
        private Vector3 _pos, _rot;
        private float _scale = -1f;

        private void OnEnable()
        {
            PullFromDefinition();
            UnityEditor.EditorApplication.update += Tick; // also when only the inspector changes
        }

        private void OnDisable() => UnityEditor.EditorApplication.update -= Tick;

        private void Tick()
        {
            if (this == null) { UnityEditor.EditorApplication.update -= Tick; return; }
            if (Application.isPlaying || definition == null) return;
            if (transform.hasChanged)
            {
                transform.hasChanged = false;
                PushToDefinition();
            }
            else if (definition.placementPosition != _pos || definition.placementRotation != _rot
                     || !Mathf.Approximately(definition.modelScale, _scale))
                PullFromDefinition(); // edited in the inspector or by Fit to Head
        }

        /// <summary>The cosmetic's fields → this transform.</summary>
        public void PullFromDefinition()
        {
            if (definition == null) return;
            _pos = definition.placementPosition;
            _rot = definition.placementRotation;
            _scale = definition.modelScale;
            transform.localPosition = _pos;
            transform.localRotation = Quaternion.Euler(_rot);
            transform.localScale = Vector3.one * (_scale * scalePerModelScale);
            transform.hasChanged = false;
        }

        /// <summary>This transform → the cosmetic's fields (uniform scale only: the axis you dragged wins).</summary>
        private void PushToDefinition()
        {
            var ls = transform.localScale;
            float last = _scale * scalePerModelScale;
            float s = ls.x;
            if (Mathf.Abs(ls.y - last) > Mathf.Abs(s - last)) s = ls.y;
            if (Mathf.Abs(ls.z - last) > Mathf.Abs(s - last)) s = ls.z;
            s = Mathf.Max(0.0001f, Mathf.Abs(s));
            if (ls != Vector3.one * s) { transform.localScale = Vector3.one * s; transform.hasChanged = false; }

            UnityEditor.Undo.RecordObject(definition, "Place cosmetic");
            definition.placementPosition = Round(transform.localPosition, 10000f);
            definition.placementRotation = Round(Wrap(transform.localEulerAngles), 100f);
            definition.modelScale = Mathf.Max(0.00001f, s / Mathf.Max(1e-9f, scalePerModelScale));
            UnityEditor.EditorUtility.SetDirty(definition);
            _pos = definition.placementPosition;
            _rot = definition.placementRotation;
            _scale = definition.modelScale;
        }

        private static Vector3 Wrap(Vector3 e)
        {
            float W(float a) { a %= 360f; if (a > 180f) a -= 360f; if (a < -180f) a += 360f; return a; }
            return new Vector3(W(e.x), W(e.y), W(e.z));
        }

        private static Vector3 Round(Vector3 v, float k) =>
            new Vector3(Mathf.Round(v.x * k) / k, Mathf.Round(v.y * k) / k, Mathf.Round(v.z * k) / k);
#endif
    }
}
