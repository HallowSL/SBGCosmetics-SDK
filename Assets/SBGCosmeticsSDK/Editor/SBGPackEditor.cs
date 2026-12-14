using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>Cosmetic Pack inspector: the pack's fields plus build buttons, so a pack builds straight from its own asset.</summary>
    [CustomEditor(typeof(SBGCosmeticPack))]
    public class SBGPackEditor : UnityEditor.Editor
    {
        private string _status = "";
        private List<SBGIssue> _issues = new List<SBGIssue>();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var pack = (SBGCosmeticPack)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Build", EditorStyles.boldLabel);
            int count = 0;
            foreach (var c in pack.cosmetics) if (c != null) count++;
            using (new EditorGUI.DisabledScope(count == 0))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Build & Install", GUILayout.Height(26))) Build(pack, true, false);
                if (GUILayout.Button("Build Thunderstore Zip", GUILayout.Height(26))) Build(pack, false, true);
                EditorGUILayout.EndHorizontal();
            }
            if (count == 0) EditorGUILayout.HelpBox("Add cosmetics to the pack to build it.", MessageType.None);

            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, MessageType.None);
            foreach (var i in _issues)
            {
                var type = i.Severity == SBGSeverity.Error ? MessageType.Error : i.Severity == SBGSeverity.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox(i.Message, type);
                if (i.Context != null && GUILayout.Button("Ping", GUILayout.Width(40))) EditorGUIUtility.PingObject(i.Context);
                EditorGUILayout.EndHorizontal();
            }
        }

        private void Build(SBGCosmeticPack pack, bool install, bool package)
        {
            // save pending edits first, so the build uses what the inspector shows
            serializedObject.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            var r = SBGBuilder.BuildPack(pack, install, package);
            _issues = r.Issues ?? new List<SBGIssue>();
            _status = r.Success
                ? "Built " + r.BundlePath + (r.InstalledPath != null ? "\nInstalled " + r.InstalledPath : "") + (r.PackagePath != null ? "\nPackage " + r.PackagePath : "")
                : "Build failed, see the issues below.";
            if (r.Success && r.PackagePath != null) EditorUtility.RevealInFinder(r.PackagePath);
            GUIUtility.ExitGUI(); // the build can change assets mid-layout
        }
    }
}
