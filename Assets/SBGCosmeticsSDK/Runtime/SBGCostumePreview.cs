using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>
    /// Editor preview of a full-body costume: the same retarget code the plugin runs in game, driven by a Humanoid
    /// test clip played on the reference golfer rig. Created by Cosmetic Creator ▸ Preview.
    /// </summary>
    [ExecuteAlways]
    public class SBGCostumePreview : MonoBehaviour
    {
        public SBGReferenceRig rig;
        public GameObject costume;
        public SBGCostumeSettings settings = new SBGCostumeSettings();
        [Tooltip("Any Humanoid clip (Mixamo, Unity starter assets...). Leave empty to see the rest pose.")]
        public AnimationClip testClip;
        [Range(0f, 1f)] public float normalizedTime;
        public bool play = true;
        public bool showGolfer;
        [Tooltip("Preview a skin-colour swatch (swaps only; the game's tint isn't simulated).")]
        public SBGSkinColor previewSkinColor = SBGSkinColor.Yellow;

        [NonSerialized] private Dictionary<Renderer, Material[]> _originalMats;

        [NonSerialized] private CostumeRig _costumeRig;
        [NonSerialized] private SpringBones _jiggle;
        [NonSerialized] private Avatar _tposeAvatar;
        [NonSerialized] private float _jiggleDt;
        [NonSerialized] private Transform _proxy;
        [NonSerialized] private Avatar _gameAvatar;
        [NonSerialized] private string _error;
        [NonSerialized] private double _lastTime;

        public string Error => _error;
        public float Scale => _costumeRig != null ? _costumeRig.Scale : 1f;

        public void Rebuild()
        {
            Teardown();
            _error = null;
            if (rig == null || costume == null) { _error = "Assign the reference rig and the costume instance."; return; }
            try
            {
                rig.ResetPose();
                var data = rig.Data;
                _proxy = GameHumanoid.BuildProxy(rig.name, data.RestBones(), null);
                _proxy.gameObject.hideFlags = HideFlags.HideAndDontSave;
                _proxy.position = new Vector3(0, -1000, 0);
                GameHumanoid.ApplyTPose(_proxy);
                _gameAvatar = GameHumanoid.BuildAvatar(_proxy);
                _gameAvatar.hideFlags = HideFlags.HideAndDontSave;

                // TryGetComponent: GetComponent returns a 'fake null' in the editor that '??' doesn't catch
                if (!rig.TryGetComponent<Animator>(out var rigAnimator)) rigAnimator = rig.gameObject.AddComponent<Animator>();
                rigAnimator.avatar = _gameAvatar;
                rigAnimator.applyRootMotion = false;

                var modelAnimator = costume.GetComponentInChildren<Animator>(true);
                if (modelAnimator == null || modelAnimator.avatar == null || !modelAnimator.avatar.isHuman)
                    throw new InvalidOperationException("The costume has no Animator with a Humanoid avatar (set Rig ▸ Animation Type = Humanoid).");
                modelAnimator.enabled = false;
                if (costume.transform.parent != rig.transform) costume.transform.SetParent(rig.transform, false);

                var modelAvatar = modelAnimator.avatar;
                if (settings.autoTPose)
                {
                    _tposeAvatar = GameHumanoid.TPoseAvatar(modelAnimator.transform, modelAvatar);
                    if (_tposeAvatar != null) { _tposeAvatar.hideFlags = HideFlags.HideAndDontSave; modelAvatar = _tposeAvatar; }
                }
                _costumeRig = new CostumeRig(rig.transform, _gameAvatar, _proxy, modelAnimator.transform, modelAvatar,
                    (RetargetMode)(int)settings.mode, (CostumeScaleMode)(int)settings.scaleMode, settings.scale, settings.offset, modelAnimator);
                SetGolferVisible(showGolfer);
                var human = new HashSet<Transform>();
                foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
                    if (b != HumanBodyBones.LastBone && modelAnimator.GetBoneTransform(b) is Transform ht && ht != null) human.Add(ht);
                _jiggle = settings.jiggleBones != null && settings.jiggleBones.Count > 0
                    ? new SpringBones(modelAnimator.transform, settings.jiggleBones.Where(j => j != null).Select(j => new SpringBoneSettings
                        { bone = j.Name, stiffness = j.stiffness, damping = j.damping, gravity = j.gravity, includeChildren = j.includeChildren, maxAngle = j.maxAngle, inertia = j.inertia }), human)
                    : null;
                _jiggle?.Reset();
                _originalMats = costume.GetComponentsInChildren<Renderer>(true).ToDictionary(r => r, r => r.sharedMaterials);
                ApplySkinColor();
                Tick(0f);
            }
            catch (Exception e)
            {
                _error = e.Message;
                Debug.LogError("[SBG SDK] Costume preview: " + e.Message);
                Teardown();
            }
        }

        /// <summary>Shows the swaps of <see cref="previewSkinColor"/> on the preview instance (editor-only material copies).</summary>
        public void ApplySkinColor()
        {
            if (_originalMats == null) return;
            var v = settings?.skinColors?.FirstOrDefault(x => x != null && x.swatch == previewSkinColor);
            foreach (var kv in _originalMats)
            {
                if (kv.Key == null) continue;
                var mats = kv.Value.Select(m =>
                {
                    var sw = v?.swaps?.FirstOrDefault(x => x != null && x.material == m);
                    if (m == null || sw == null) return m;
                    var copy = new Material(sw.replacement != null ? sw.replacement : m) { hideFlags = HideFlags.DontSave };
                    if (sw.texture != null) { if (copy.HasProperty("_MainTex")) copy.SetTexture("_MainTex", sw.texture); if (copy.HasProperty("_BaseMap")) copy.SetTexture("_BaseMap", sw.texture); }
                    if (sw.overrideColor) { if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", sw.color); if (copy.HasProperty("_Color")) copy.SetColor("_Color", sw.color); }
                    return copy;
                }).ToArray();
                kv.Key.sharedMaterials = mats;
            }
        }

        public void SetGolferVisible(bool visible)
        {
            if (rig == null) return;
            var geo = rig.transform.Find("Geometry");
            if (geo != null) geo.gameObject.SetActive(visible);
        }

        private void Teardown()
        {
            if (_originalMats != null)
                foreach (var kv in _originalMats) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            _originalMats = null;
            _costumeRig?.Dispose();
            _costumeRig = null;
            if (_tposeAvatar != null) DestroyImmediate(_tposeAvatar);
            _tposeAvatar = null;
            _jiggle = null;
            if (_proxy != null) DestroyImmediate(_proxy.gameObject);
            _proxy = null;
            if (_gameAvatar != null) DestroyImmediate(_gameAvatar);
            _gameAvatar = null;
        }

        private void OnDisable() => Teardown();

        private void Update()
        {
            if (_costumeRig == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            float dt = (float)Math.Min(0.1, now - _lastTime);
            _lastTime = now;
            if (play && testClip != null && testClip.length > 0f)
                normalizedTime = Mathf.Repeat(normalizedTime + dt / testClip.length, 1f);
            _jiggleDt = play ? dt : 0f;
            Tick(normalizedTime);
        }

        public void Tick(float t)
        {
            if (_costumeRig == null || rig == null) return;
            if (testClip != null) testClip.SampleAnimation(rig.gameObject, t * testClip.length);
            else rig.ResetPose();
            _costumeRig.Drive();
            _jiggle?.Update(_jiggleDt);
            _jiggleDt = 0f;
        }
    }
}
