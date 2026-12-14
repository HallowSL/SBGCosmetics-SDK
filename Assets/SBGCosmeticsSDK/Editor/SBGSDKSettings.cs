using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>Per-machine SDK settings (EditorPrefs).</summary>
    public static class SBGSDKSettings
    {
        private const string Prefix = "SBGCosmeticsSDK.";
        public const string SdkRoot = "Assets/SBGCosmeticsSDK";
        public const string DataFolder = SdkRoot + "/Data";
        public const string RigJsonPath = DataFolder + "/player_rig.json";
        public const string InstallFolderName = "SBGCosmetics_Custom";
        public const string GameExe = "Super Battle Golf.exe";
        public const string PluginDll = "SBGCosmetics.dll";

        public static string GamePath
        {
            get => EditorPrefs.GetString(Prefix + "GamePath", @"D:\SteamGames\steamapps\common\Super Battle Golf");
            set => EditorPrefs.SetString(Prefix + "GamePath", value ?? "");
        }

        /// <summary>BepInEx folder override (mod manager profiles). Empty = &lt;game&gt;/BepInEx.</summary>
        public static string BepInExOverride
        {
            get => EditorPrefs.GetString(Prefix + "BepInEx", "");
            set => EditorPrefs.SetString(Prefix + "BepInEx", value ?? "");
        }

        public static string OutputFolder
        {
            get => EditorPrefs.GetString(Prefix + "OutputFolder", Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds")));
            set => EditorPrefs.SetString(Prefix + "OutputFolder", value ?? "");
        }

        public static string DefaultAuthor
        {
            get => EditorPrefs.GetString(SBGCosmeticDefinition.DefaultAuthorPref, "");
            set => EditorPrefs.SetString(SBGCosmeticDefinition.DefaultAuthorPref, value ?? "");
        }

        /// <summary>Thunderstore dependency strings, one per line.</summary>
        public static string ThunderstoreDependencies
        {
            get => EditorPrefs.GetString(Prefix + "TsDeps", "BepInEx-BepInExPack-5.4.2304\nHallow-SBGCosmetics-1.0.0");
            set => EditorPrefs.SetString(Prefix + "TsDeps", value ?? "");
        }

        public static bool GamePathValid => File.Exists(Path.Combine(GamePath, GameExe));
        public static string BepInExPath
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(BepInExOverride)) return BepInExOverride.Trim();
                var inGame = Path.Combine(GamePath, "BepInEx");
                if (File.Exists(Path.Combine(inGame, "core", "BepInEx.dll"))) return inGame;
                return DetectedProfiles().FirstOrDefault() ?? inGame;
            }
        }

        /// <summary>BepInEx folders of Super Battle Golf mod-manager profiles (Gale, Thunderstore Mod Manager, r2modman).</summary>
        public static string[] DetectedProfiles()
        {
            var appData = System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData);
            var roots = new[]
            {
                @"D:\Gale\super-battle-golf\profiles",
                Path.Combine(appData, "com.kesomannen.gale", "super-battle-golf", "profiles"),
                Path.Combine(appData, "Thunderstore Mod Manager", "DataFolder", "SuperBattleGolf", "profiles"),
                Path.Combine(appData, "r2modmanPlus-local", "SuperBattleGolf", "profiles"),
            };
            return roots.Where(Directory.Exists)
                .SelectMany(r => Directory.GetDirectories(r).OrderBy(d => Path.GetFileName(d) == "Default" ? 0 : 1))
                .Select(d => Path.Combine(d, "BepInEx"))
                .Where(d => File.Exists(Path.Combine(d, "core", "BepInEx.dll")))
                .ToArray();
        }
        public static bool BepInExInstalled => Directory.Exists(Path.Combine(BepInExPath, "core"));
        public static string InstallPath => Path.Combine(BepInExPath, "plugins", InstallFolderName);
        public static string DumpPath => Path.Combine(BepInExPath, "SBGCosmetics_Dump");

        public static bool PluginInstalled =>
            Directory.Exists(Path.Combine(BepInExPath, "plugins")) &&
            Directory.EnumerateFiles(Path.Combine(BepInExPath, "plugins"), PluginDll, SearchOption.AllDirectories).Any();
    }
}
