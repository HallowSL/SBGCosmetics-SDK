using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>SBG Cosmetics ▸ Cosmetic Creator: list, edit, validate, preview, bake, render icons, build & install.</summary>
    public class SBGCreatorWindow : EditorWindow
    {
        private Vector2 _listScroll, _scroll;
        private SBGCosmeticDefinition _selected;
        private UnityEditor.Editor _inspector;
        private List<SBGIssue> _issues = new List<SBGIssue>();
        private string _status = "";
        private bool _showSettings;
        private SBGCosmeticPack _pack;

        [MenuItem("SBG Cosmetics/Cosmetic Creator", priority = 0)]
        public static void Open() => GetWindow<SBGCreatorWindow>("SBG Cosmetics").minSize = new Vector2(760, 480);

        public static void Open(SBGCosmeticDefinition d)
        {
            var w = GetWindow<SBGCreatorWindow>("SBG Cosmetics");
            w.Select(d);
        }

        private void Select(SBGCosmeticDefinition d)
        {
            _selected = d;
            _issues.Clear();
            _status = "";
            if (_inspector != null) DestroyImmediate(_inspector);
            _inspector = d != null ? UnityEditor.Editor.CreateEditor(d) : null;
            Repaint();
        }

        private void OnDisable() { if (_inspector != null) DestroyImmediate(_inspector); }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            DrawList();
            EditorGUILayout.BeginVertical();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawSettings();
            DrawSelected();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawList()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(230));
            EditorGUILayout.LabelField("Cosmetics", EditorStyles.boldLabel);
            if (GUILayout.Button("+ New Cosmetic…")) CreateNew();
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
            var all = AssetDatabase.FindAssets("t:SBGCosmeticDefinition").Select(g => AssetDatabase.LoadAssetAtPath<SBGCosmeticDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(x => x != null).OrderBy(x => x.category).ThenBy(x => x.displayName).ToList();
            SBGCategory? last = null;
            foreach (var d in all)
            {
                if (last != d.category) { EditorGUILayout.LabelField(d.category.ToString(), EditorStyles.miniBoldLabel); last = d.category; }
                var style = d == _selected ? EditorStyles.selectionRect : EditorStyles.label;
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(d.icon != null ? d.icon : Texture2D.grayTexture, GUILayout.Width(24), GUILayout.Height(24));
                if (GUILayout.Button(string.IsNullOrEmpty(d.displayName) ? d.name : d.displayName, EditorStyles.label)) Select(d);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Pack", EditorStyles.boldLabel);
            _pack = (SBGCosmeticPack)EditorGUILayout.ObjectField(_pack, typeof(SBGCosmeticPack), false);
            using (new EditorGUI.DisabledScope(_pack == null))
            {
                if (GUILayout.Button("Build Pack & Install")) Report(SBGBuilder.BuildPack(_pack, true, false));
                if (GUILayout.Button("Build Pack Thunderstore Zip")) Report(SBGBuilder.BuildPack(_pack, false, true));
            }
            EditorGUILayout.EndVertical();
        }

        private void DrawSettings()
        {
            _showSettings = EditorGUILayout.BeginFoldoutHeaderGroup(_showSettings, "Settings");
            if (_showSettings)
            {
                SBGSDKSettings.GamePath = PathField("Game Folder", SBGSDKSettings.GamePath);
                SBGSDKSettings.BepInExOverride = PathField("BepInEx Folder (mod manager profile, optional)", SBGSDKSettings.BepInExOverride);
                SBGSDKSettings.OutputFolder = PathField("Output Folder", SBGSDKSettings.OutputFolder);
                SBGSDKSettings.DefaultAuthor = EditorGUILayout.TextField("Default Author", SBGSDKSettings.DefaultAuthor);
                EditorGUILayout.LabelField("Thunderstore Dependencies (one per line)");
                SBGSDKSettings.ThunderstoreDependencies = EditorGUILayout.TextArea(SBGSDKSettings.ThunderstoreDependencies, GUILayout.MinHeight(40));
                EditorGUILayout.HelpBox(
                    $"Game: {(SBGSDKSettings.GamePathValid ? "found" : "NOT FOUND")}   BepInEx: {(SBGSDKSettings.BepInExInstalled ? "installed" : "missing")}   " +
                    $"Plugin: {(SBGSDKSettings.PluginInstalled ? "installed" : "missing")}\nInstall folder: {SBGSDKSettings.InstallPath}", MessageType.None);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Import Game Dump")) SBGGameDump.Import();
                if (GUILayout.Button(new GUIContent("Load Golfer From Game", "Show the game's real golfer on the reference rig, read from your game install (nothing is copied into the project)."))) SBGGameGolfer.LoadFromGame();
                if (GUILayout.Button("Open Install Folder")) { Directory.CreateDirectory(SBGSDKSettings.InstallPath); EditorUtility.RevealInFinder(SBGSDKSettings.InstallPath); }
                if (GUILayout.Button("Launch Game")) LaunchGame();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private static string PathField(string label, string value)
        {
            EditorGUILayout.BeginHorizontal();
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button("…", GUILayout.Width(24)))
            {
                var p = EditorUtility.OpenFolderPanel(label, value, "");
                if (!string.IsNullOrEmpty(p)) value = p;
            }
            EditorGUILayout.EndHorizontal();
            return value;
        }

        private void DrawSelected()
        {
            if (_selected == null) { EditorGUILayout.HelpBox("Select or create a cosmetic on the left.\n\nRight-click a model in the Project window ▸ SBG Cosmetics ▸ Create Cosmetic From Model to start from an FBX/prefab.", MessageType.Info); return; }
            var d = _selected;
            EditorGUILayout.LabelField(d.displayName, EditorStyles.largeLabel);
            EditorGUILayout.HelpBox(SBGCategories.Describe(d.category), MessageType.None);

            // ------------------------------------------------------------- actions
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validate")) { _issues = SBGValidator.Validate(d); _status = _issues.Count == 0 ? "No problems found." : ""; }
            if (GUILayout.Button("Preview in Scene")) SBGWorkbench.Preview(d);
            if (GUILayout.Button("Render Icon")) { var i = SBGWorkbench.RenderIcon(d); _status = i != null ? "Icon rendered: " + AssetDatabase.GetAssetPath(i) : "Nothing to render."; }
            using (new EditorGUI.DisabledScope(!SBGCategories.IsSkinned(d.category)))
                if (GUILayout.Button("Bake Skinned Mesh")) { SBGSkinnedBaker.Bake(d, out var rep); _status = rep; }
            if (GUILayout.Button("Sync Materials")) { Undo.RecordObject(d, "Sync materials"); d.SyncMaterialRows(); EditorUtility.SetDirty(d); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.6f, 1f, 0.6f);
            if (GUILayout.Button("Build & Install", GUILayout.Height(26))) Report(SBGBuilder.BuildSingle(d, true, false));
            GUI.backgroundColor = Color.white;
            if (GUILayout.Button("Build Only", GUILayout.Height(26))) Report(SBGBuilder.BuildSingle(d, false, false));
            if (GUILayout.Button("Build Thunderstore Zip", GUILayout.Height(26))) Report(SBGBuilder.BuildSingle(d, false, true));
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, MessageType.Info);
            foreach (var i in _issues)
            {
                var type = i.Severity == SBGSeverity.Error ? MessageType.Error : i.Severity == SBGSeverity.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox(i.Message, type);
                if (i.Context != null && GUILayout.Button("Ping", GUILayout.Width(40))) EditorGUIUtility.PingObject(i.Context);
                EditorGUILayout.EndHorizontal();
            }

            // costume preview controls
            var preview = FindObjectsByType<SBGCostumePreview>(FindObjectsSortMode.None).FirstOrDefault();
            if (d.category == SBGCategory.Costume && preview != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Costume Preview", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                preview.testClip = (AnimationClip)EditorGUILayout.ObjectField("Test Clip (Humanoid)", preview.testClip, typeof(AnimationClip), false);
                preview.play = EditorGUILayout.Toggle("Play", preview.play);
                preview.normalizedTime = EditorGUILayout.Slider("Time", preview.normalizedTime, 0, 1);
                bool golfer = EditorGUILayout.Toggle("Show Golfer Mannequin", preview.showGolfer);
                var swatch = (SBGSkinColor)EditorGUILayout.EnumPopup("Skin Colour Swatch", preview.previewSkinColor);
                if (swatch != preview.previewSkinColor) { preview.previewSkinColor = swatch; preview.settings = d.costume; preview.ApplySkinColor(); }
                if (EditorGUI.EndChangeCheck())
                {
                    preview.showGolfer = golfer;
                    preview.SetGolferVisible(golfer);
                    preview.Tick(preview.normalizedTime);
                }
                if (GUILayout.Button("Apply Costume Settings to Preview")) { preview.settings = d.costume; preview.Rebuild(); }
                if (!string.IsNullOrEmpty(preview.Error)) EditorGUILayout.HelpBox(preview.Error, MessageType.Error);
                else EditorGUILayout.LabelField($"Scale {preview.Scale:0.###}");
                if (preview.play) { EditorApplication.QueuePlayerLoopUpdate(); Repaint(); }
            }

            EditorGUILayout.Space();
            if (_inspector != null)
            {
                SBGCosmeticDefinitionEditor.InsideCreator = true;
                try { _inspector.OnInspectorGUI(); }
                finally { SBGCosmeticDefinitionEditor.InsideCreator = false; }
            }
        }

        private void Report(SBGBuilder.Result r)
        {
            _issues = r.Issues;
            _status = r.Success
                ? "Built " + r.BundlePath + (r.InstalledPath != null ? "\nInstalled " + r.InstalledPath : "") + (r.PackagePath != null ? "\nPackage " + r.PackagePath : "")
                : "Build failed, see the issues below.";
            if (r.Success && r.PackagePath != null) EditorUtility.RevealInFinder(r.PackagePath);
        }

        private void CreateNew()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Cosmetic", "NewCosmetic", "asset", "Where to save the cosmetic definition?");
            if (string.IsNullOrEmpty(path)) return;
            var d = CreateInstance<SBGCosmeticDefinition>();
            d.author = SBGSDKSettings.DefaultAuthor;
            var baseName = Path.GetFileNameWithoutExtension(path);
            d.displayName = ObjectNames.NicifyVariableName(baseName);
            d.name = baseName;
            d.cosmeticId = d.AutoId();
            AssetDatabase.CreateAsset(d, path);
            AssetDatabase.SaveAssets();
            Select(d);
        }

        private static void LaunchGame()
        {
            var exe = Path.Combine(SBGSDKSettings.GamePath, SBGSDKSettings.GameExe);
            if (!File.Exists(exe)) { EditorUtility.DisplayDialog("SBG Cosmetics", "Game not found: " + exe, "OK"); return; }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { WorkingDirectory = SBGSDKSettings.GamePath, UseShellExecute = true });
        }
    }
}
