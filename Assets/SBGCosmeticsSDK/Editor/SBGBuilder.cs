using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>
    /// Turns cosmetic definitions into a .sbgcos AssetBundle the SBGCosmetics plugin loads.
    /// Bundle contents per cosmetic: &lt;id&gt;.sbgcos.json (manifest TextAsset), the prefab/model with its meshes,
    /// materials, textures (pulled in as dependencies), the icon and the variation / face textures.
    /// </summary>
    public static class SBGBuilder
    {
        public const string TempRoot = "Assets/_SBGBuild";
        public const int ManifestFormat = 1;
        public const string Extension = ".sbgcos";

        public class Result
        {
            public bool Success;
            public string BundlePath, InstalledPath, PackagePath;
            public List<SBGIssue> Issues = new List<SBGIssue>();
        }

        public static Result BuildSingle(SBGCosmeticDefinition d, bool install, bool package)
        {
            var pack = ScriptableObject.CreateInstance<SBGCosmeticPack>();
            pack.packName = SBGSkinnedBaker.Safe(d.cosmeticId);
            pack.author = string.IsNullOrWhiteSpace(d.author) ? "Unknown" : d.author;
            pack.version = string.IsNullOrWhiteSpace(d.version) ? "1.0.0" : d.version;
            pack.packDescription = $"{d.displayName}: a custom {d.category} for Super Battle Golf.";
            pack.cosmetics.Add(d);
            d.changelog ??= new List<SBGChangelogEntry>();
            pack.changelog = d.changelog;
            pack.releaseNotes = d.releaseNotes;
            try { return BuildPack(pack, install, package); }
            finally
            {
                if (package && d.releaseNotes != pack.releaseNotes) { Undo.RecordObject(d, "Changelog"); d.releaseNotes = pack.releaseNotes; }
                if (package) { EditorUtility.SetDirty(d); AssetDatabase.SaveAssets(); }
                UnityEngine.Object.DestroyImmediate(pack);
            }
        }

        public static Result BuildPack(SBGCosmeticPack pack, bool install, bool package)
        {
            var result = new Result();
            var items = pack.cosmetics.Where(c => c != null).Distinct().ToList();
            if (items.Count == 0) { result.Issues.Add(new SBGIssue(SBGSeverity.Error, "The pack has no cosmetics.")); return result; }

            foreach (var c in items)
                // only when the list is empty, so bones you removed on purpose don't come back
                if (c.category == SBGCategory.Costume && c.costume != null && c.costume.autoFindJiggleBones &&
                    (c.costume.jiggleBones == null || c.costume.jiggleBones.Count == 0))
                {
                    int n = SBGJiggleTools.FindBones(c);
                    if (n > 0) result.Issues.Add(new SBGIssue(SBGSeverity.Info, $"[{c.cosmeticId}] Auto Find Jiggle Bones added {n} bone(s).", c));
                }

            foreach (var c in items)
                foreach (var i in SBGValidator.Validate(c))
                    result.Issues.Add(new SBGIssue(i.Severity, $"[{c.cosmeticId}] {i.Message}", i.Context));
            foreach (var g in items.GroupBy(c => c.cosmeticId).Where(g => g.Count() > 1))
                result.Issues.Add(new SBGIssue(SBGSeverity.Error, $"Cosmetic id '{g.Key}' is used twice in this pack."));
            if (SBGValidator.HasErrors(result.Issues)) return result;

            string bundleName = SBGSkinnedBaker.Safe(pack.packName).ToLowerInvariant();
            string tempDir = $"{TempRoot}/{bundleName}";
            try
            {
                EditorUtility.DisplayProgressBar("SBG Cosmetics SDK", "Writing manifests…", 0.1f);
                if (AssetDatabase.IsValidFolder(tempDir)) AssetDatabase.DeleteAsset(tempDir);
                Directory.CreateDirectory(tempDir);

                var assets = new List<string>();
                foreach (var c in items)
                {
                    c.SyncMaterialRows();
                    string manifestPath = $"{tempDir}/{SBGSkinnedBaker.Safe(c.cosmeticId)}.sbgcos.json";
                    File.WriteAllText(manifestPath, BuildManifest(c).ToString(), new UTF8Encoding(false));
                    assets.Add(manifestPath);
                    Add(assets, c.prefab);
                    Add(assets, c.icon);
                    Add(assets, c.faceTexture);
                    Add(assets, c.faceMask);
                    foreach (var v in c.variations.Where(v => v != null))
                    {
                        Add(assets, v.texture);
                        Add(assets, v.emissiveTexture);
                        foreach (var x in v.otherMaterials ?? new List<SBGVariationTexture>()) if (x != null) Add(assets, x.texture);
                    }
                    if (c.category == SBGCategory.Costume && c.costume?.skinColors != null)
                        foreach (var sw in c.costume.skinColors.Where(x => x != null).SelectMany(x => x.swaps).Where(x => x != null))
                        { Add(assets, sw.replacement); Add(assets, sw.texture); }
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                EditorUtility.DisplayProgressBar("SBG Cosmetics SDK", "Building AssetBundle (StandaloneWindows64)…", 0.35f);
                string buildDir = Path.GetFullPath(Path.Combine("Library", "SBGBuild", bundleName));
                if (Directory.Exists(buildDir)) Directory.Delete(buildDir, true);
                Directory.CreateDirectory(buildDir);
                var build = new AssetBundleBuild { assetBundleName = bundleName + Extension, assetNames = assets.Distinct().ToArray() };
                var manifest = BuildPipeline.BuildAssetBundles(buildDir, new[] { build },
                    BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64);
                string built = Path.Combine(buildDir, bundleName + Extension);
                if (manifest == null || !File.Exists(built))
                {
                    result.Issues.Add(new SBGIssue(SBGSeverity.Error, "BuildPipeline failed (see Console). Is 'Windows Build Support (Mono)' installed for this editor?"));
                    return result;
                }

                string outDir = Path.Combine(SBGSDKSettings.OutputFolder, SBGSkinnedBaker.Safe(pack.packName));
                Directory.CreateDirectory(outDir);
                result.BundlePath = Path.Combine(outDir, bundleName + Extension);
                File.Copy(built, result.BundlePath, true);

                if (install)
                {
                    EditorUtility.DisplayProgressBar("SBG Cosmetics SDK", "Installing into the game…", 0.8f);
                    if (!SBGSDKSettings.BepInExInstalled)
                        result.Issues.Add(new SBGIssue(SBGSeverity.Warning, $"BepInEx not found in '{SBGSDKSettings.BepInExPath}'. Skipped install."));
                    else
                    {
                        Directory.CreateDirectory(SBGSDKSettings.InstallPath);
                        result.InstalledPath = Path.Combine(SBGSDKSettings.InstallPath, bundleName + Extension);
                        File.Copy(built, result.InstalledPath, true);
                        if (!SBGSDKSettings.PluginInstalled)
                            result.Issues.Add(new SBGIssue(SBGSeverity.Warning, $"{SBGSDKSettings.PluginDll} is not in BepInEx/plugins. The cosmetics won't load without it."));
                    }
                }

                if (package)
                {
                    EditorUtility.DisplayProgressBar("SBG Cosmetics SDK", "Packaging for Thunderstore…", 0.9f);
                    foreach (var bad in BadDependencies(pack))
                        result.Issues.Add(new SBGIssue(SBGSeverity.Warning, $"Dependency '{bad}' isn't in Thunderstore's Author-Name-1.2.3 form. Thunderstore will reject the upload.", pack));
                    result.PackagePath = WriteThunderstorePackage(pack, items, built, outDir);
                }
                File.WriteAllText(Path.Combine(outDir, "build_report.txt"), Report(pack, items, result));
                result.Success = true;
                return result;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                result.Issues.Add(new SBGIssue(SBGSeverity.Error, "Build failed: " + e.Message));
                return result;
            }
            finally
            {
                if (AssetDatabase.IsValidFolder(tempDir)) AssetDatabase.DeleteAsset(tempDir);
                if (AssetDatabase.IsValidFolder(TempRoot) && !AssetDatabase.GetSubFolders(TempRoot).Any()) AssetDatabase.DeleteAsset(TempRoot);
                EditorUtility.ClearProgressBar();
            }
        }

        private static void Add(List<string> list, UnityEngine.Object o)
        {
            if (o == null) return;
            var p = AssetDatabase.GetAssetPath(o);
            if (!string.IsNullOrEmpty(p)) list.Add(p);
        }

        private static string P(UnityEngine.Object o) => o == null ? null : AssetDatabase.GetAssetPath(o).ToLowerInvariant();
        private static JArray F(params float[] v) => new JArray(v.Select(x => (object)Math.Round(x, 5)).ToArray());
        private static JArray C(Color c) => F(c.r, c.g, c.b, c.a);

        private static JArray Slots(SBGModelSlot s)
        {
            var a = new JArray();
            foreach (SBGModelSlot v in Enum.GetValues(typeof(SBGModelSlot)))
                if (v != SBGModelSlot.None && (s & v) == v) a.Add(v.ToString());
            return a;
        }

        public static JObject BuildManifest(SBGCosmeticDefinition d)
        {
            var j = new JObject
            {
                ["format"] = ManifestFormat,
                ["id"] = d.cosmeticId,
                ["displayName"] = d.displayName,
                ["description"] = d.description ?? "",
                ["author"] = d.author ?? "",
                ["version"] = d.version ?? "1.0.0",
                ["category"] = d.category.ToString(),
                ["icon"] = P(d.icon),
                ["cost"] = Math.Max(0, d.cost),
                ["teams"] = d.teams.ToString(),
                ["allowedInFreeForAll"] = d.allowedInFreeForAll,
            };
            if (!string.IsNullOrWhiteSpace(d.credit)) j["credit"] = d.credit;

            if (SBGCategories.IsFaceFeature(d.category))
            {
                j["texture"] = P(d.faceTexture);
                j["mask"] = P(d.faceMask);
                j["faceFlags"] = d.cyclops ? 1 : 0;
            }
            else j["prefab"] = P(d.prefab);
            j["modelScale"] = SBGValidator.FinalModelScale(d);
            SBGValidator.Placement(d, out var rot, out var center, out var offset);
            if (center != Vector3.zero) j["modelCenter"] = F(center.x, center.y, center.z);
            if (Quaternion.Angle(rot, Quaternion.identity) > 0.001f) j["modelRotation"] = F(rot.x, rot.y, rot.z, rot.w);
            if (offset != Vector3.zero) j["modelOffset"] = F(offset.x, offset.y, offset.z);

            if (SBGCategories.IsHeadSlot(d.category))
            {
                j["modelDisable"] = Slots(d.modelDisable);
                j["allowedCosmetics"] = Slots(d.allowedCosmetics);
                j["requireSkinColorTint"] = d.requireSkinColorTint;
                j["skinColorTintMaterialIndex"] = d.skinColorTintMaterialIndex;
            }

            if (SBGCategories.IsSkinned(d.category) && d.prefab != null)
            {
                var order = d.category == SBGCategory.Shoes ? SBGRig.Data.shoeBones : SBGRig.Data.bodyBones;
                j["renderer"] = "";
                j["boneNames"] = new JArray(order.Cast<object>().ToArray());
            }

            if (d.category == SBGCategory.Costume)
            {
                var c = d.costume ?? new SBGCostumeSettings();
                j["costume"] = new JObject
                {
                    ["mode"] = c.mode.ToString(),
                    ["scaleMode"] = c.scaleMode.ToString(),
                    ["scale"] = c.scale,
                    ["offset"] = F(c.offset.x, c.offset.y, c.offset.z),
                    ["heldItemsFollowHands"] = c.heldItemsFollowHands,
                    ["autoTPose"] = c.autoTPose,
                    ["heldItemRotation"] = c.heldItemRotation.ToString(),
                    ["showClub"] = c.showClub,
                    ["rightHandRotation"] = F(c.rightHandRotation.x, c.rightHandRotation.y, c.rightHandRotation.z),
                    ["leftHandRotation"] = F(c.leftHandRotation.x, c.leftHandRotation.y, c.leftHandRotation.z),
                    ["rightHandOffset"] = F(c.rightHandOffset.x, c.rightHandOffset.y, c.rightHandOffset.z),
                    ["leftHandOffset"] = F(c.leftHandOffset.x, c.leftHandOffset.y, c.leftHandOffset.z),
                    ["defaultSwatch"] = (int)c.defaultSwatch,
                    ["defaultButtonColor"] = ButtonColor(c.defaultButtonColorMode, c.defaultButtonColor, MainMaterial(d), null, null),
                    ["hideUnusedSkinColors"] = c.hideUnusedSkinColors,
                    ["jiggleBones"] = new JArray((c.jiggleBones ?? new List<SBGJiggleBone>()).Where(x => x != null && !string.IsNullOrWhiteSpace(x.Name)).Select(x => (object)new JObject
                    {
                        ["bone"] = x.Name, ["stiffness"] = x.stiffness, ["damping"] = x.damping, ["gravity"] = x.gravity, ["includeChildren"] = x.includeChildren,
                        ["maxAngle"] = x.maxAngle, ["inertia"] = x.inertia,
                    }).ToArray()),
                    ["skinColors"] = new JArray((c.skinColors ?? new List<SBGSkinColorVariant>()).Where(v => v != null).Select(v => (object)new JObject
                    {
                        ["index"] = (int)v.swatch,
                        ["buttonColor"] = VariantButtonColor(d, v),
                        ["swaps"] = new JArray(v.swaps.Where(x => x != null && x.material != null).Select(x => (object)new JObject
                        {
                            ["material"] = x.material.name,
                            ["replacement"] = P(x.replacement),
                            ["texture"] = P(x.texture),
                            ["color"] = x.overrideColor ? C(x.color) : null,
                        }).ToArray()),
                    }).ToArray()),
                };
            }

            var variations = new JArray();
            foreach (var v in d.variations.Where(v => v != null))
                variations.Add(new JObject
                {
                    ["menuColor"] = C(v.menuColor),
                    ["tint"] = C(v.tint == default ? Color.white : v.tint),
                    ["emissive"] = C(v.emissive),
                    ["texture"] = P(v.texture),
                    ["emissiveTexture"] = P(v.emissiveTexture),
                    ["materialIndex"] = v.materialIndex,
                    ["otherMaterials"] = new JArray((v.otherMaterials ?? new List<SBGVariationTexture>())
                        .Where(x => x != null && x.material != null && x.texture != null)
                        .Select(x => (object)new JObject { ["material"] = x.material.name, ["texture"] = P(x.texture) }).ToArray()),
                    ["teams"] = v.teams.ToString(),
                    ["allowedInFreeForAll"] = v.allowedInFreeForAll,
                });
            j["variations"] = variations;

            var mats = new JArray();
            foreach (var m in d.materials.Where(m => m != null && m.material != null))
                mats.Add(new JObject
                {
                    ["material"] = m.material.name, ["shader"] = m.ResolveShader(), ["skinTint"] = m.skinTint,
                    ["alphaCutout"] = m.alphaCutout == SBGAlphaMode.On || (m.alphaCutout == SBGAlphaMode.Auto && HasTransparentPixels(m.material)),
                    ["alphaCutoff"] = m.alphaCutoff,
                    ["emissionStrength"] = m.emissionStrength,
                });
            j["materials"] = mats;

            var names = new JObject();
            var descs = new JObject();
            foreach (var t in d.translations.Where(t => t != null && !string.IsNullOrWhiteSpace(t.localeCode)))
            {
                if (!string.IsNullOrWhiteSpace(t.displayName)) names[t.localeCode.Trim()] = t.displayName;
                if (!string.IsNullOrWhiteSpace(t.description)) descs[t.localeCode.Trim()] = t.description;
            }
            j["localizedNames"] = names;
            j["localizedDescriptions"] = descs;
            j["sdk"] = new JObject { ["unity"] = Application.unityVersion, ["builtUtc"] = DateTime.UtcNow.ToString("o") };
            return j;
        }

        // --------------------------------------------------------------------------- swatch dot colours
        /// <summary>The costume's most used material (most renderers / submeshes).</summary>
        private static Material MainMaterial(SBGCosmeticDefinition d) =>
            d.prefab == null ? null : d.prefab.GetComponentsInChildren<Renderer>(true)
                .SelectMany(r => r.sharedMaterials).Where(m => m != null)
                .GroupBy(m => m).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

        private static JToken VariantButtonColor(SBGCosmeticDefinition d, SBGSkinColorVariant v)
        {
            var c = ResolveVariantColor(d, v);
            return c.HasValue ? C(c.Value) : null;
        }

        private static JToken ButtonColor(SBGButtonColorMode mode, Color custom, Material mat, Texture tex, Color? tint)
        {
            var c = ResolveColor(mode, custom, mat, tex, tint);
            return c.HasValue ? C(c.Value) : null;
        }

        /// <summary>The dot colour the plugin gets for this swatch entry (null = keep the game's colour).</summary>
        internal static Color? ResolveVariantColor(SBGCosmeticDefinition d, SBGSkinColorVariant v)
        {
            var main = MainMaterial(d);
            var swaps = v.swaps ?? new List<SBGMaterialSwap>();
            var sw = swaps.FirstOrDefault(x => x != null && x.material == main) ?? swaps.FirstOrDefault(x => x != null);
            var mat = sw?.replacement != null ? sw.replacement : sw?.material ?? main;
            return ResolveColor(v.buttonColorMode, v.buttonColor, mat, sw?.texture, sw != null && sw.overrideColor ? sw.color : (Color?)null);
        }

        /// <summary>The dot colour for the default swatch (null = keep the game's colour).</summary>
        internal static Color? ResolveDefaultColor(SBGCosmeticDefinition d)
        {
            var c = d.costume ?? new SBGCostumeSettings();
            return ResolveColor(c.defaultButtonColorMode, c.defaultButtonColor, MainMaterial(d), null, null);
        }

        private static Color? ResolveColor(SBGButtonColorMode mode, Color custom, Material mat, Texture tex, Color? tint)
        {
            switch (mode)
            {
                case SBGButtonColorMode.Game: return null;
                case SBGButtonColorMode.Custom: return custom;
            }
            return AverageColor(mat, tex, tint);
        }

        /// <summary>True when the material's main texture has a noticeable share of see-through pixels (overlay/decal textures).</summary>
        internal static bool HasTransparentPixels(Material mat)
        {
            if (mat == null) return false;
            Texture tex = null;
            foreach (var p in new[] { "_MainTex", "_BaseMap", "_BaseColorMap" })
                if (mat.HasProperty(p) && mat.GetTexture(p) != null) { tex = mat.GetTexture(p); break; }
            if (tex == null) return false;
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti &&
                (!ti.DoesSourceTextureHaveAlpha() || ti.alphaSource == TextureImporterAlphaSource.None)) return false;

            var rt = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
                t.Apply();
                var px = t.GetPixels32();
                UnityEngine.Object.DestroyImmediate(t);
                int clear = px.Count(p => p.a < 128);
                return clear > px.Length / 100; // more than 1% see-through
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        /// <summary>Average colour of a material's main texture times its colour (alpha-weighted), via a tiny GPU downsample.</summary>
        internal static Color? AverageColor(Material mat, Texture tex, Color? tint)
        {
            if (tex == null && mat != null)
                foreach (var p in new[] { "_MainTex", "_BaseMap", "_BaseColorMap" })
                    if (mat.HasProperty(p) && mat.GetTexture(p) != null) { tex = mat.GetTexture(p); break; }
            Color col = tint ?? Color.white;
            if (!tint.HasValue && mat != null)
                foreach (var p in new[] { "_BaseColor", "_Color" })
                    if (mat.HasProperty(p)) { col = mat.GetColor(p); break; }
            if (tex == null) return mat != null || tint.HasValue ? col : (Color?)null;

            var rt = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var t = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
                t.Apply();
                var px = t.GetPixels();
                UnityEngine.Object.DestroyImmediate(t);
                float r = 0, g = 0, b = 0, w = 0;
                foreach (var p in px) { float a = Mathf.Max(p.a, 0.001f); r += p.r * a; g += p.g * a; b += p.b * a; w += a; }
                var avg = new Color(r / w, g / w, b / w, 1f);
                return new Color(avg.r * col.r, avg.g * col.g, avg.b * col.b, 1f);
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        // --------------------------------------------------------------------------- thunderstore
        private static readonly System.Text.RegularExpressions.Regex DepFormat =
            new System.Text.RegularExpressions.Regex(@"^[A-Za-z0-9_]+-[A-Za-z0-9_]+-\d+\.\d+\.\d+$");

        /// <summary>The settings' default dependencies plus the pack's own, one per package (the pack's version wins).</summary>
        public static string[] Dependencies(SBGCosmeticPack pack)
        {
            var byPackage = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            void Add(string dep)
            {
                dep = dep?.Trim();
                if (string.IsNullOrEmpty(dep)) return;
                int cut = dep.LastIndexOf('-');
                string key = cut > 0 ? dep.Substring(0, cut) : dep;
                if (!byPackage.ContainsKey(key)) order.Add(key);
                byPackage[key] = dep;
            }
            foreach (var d in SBGSDKSettings.ThunderstoreDependencies.Split(new[] { '\n', '\r', ',' }, StringSplitOptions.RemoveEmptyEntries)) Add(d);
            if (pack != null && pack.dependencies != null) foreach (var d in pack.dependencies) Add(d);
            return order.Select(k => byPackage[k]).ToArray();
        }

        /// <summary>Dependency strings that aren't in Thunderstore's Author-Name-1.2.3 form.</summary>
        public static IEnumerable<string> BadDependencies(SBGCosmeticPack pack) => Dependencies(pack).Where(d => !DepFormat.IsMatch(d));

        private static string WriteThunderstorePackage(SBGCosmeticPack pack, List<SBGCosmeticDefinition> items, string bundleFile, string outDir)
        {
            string name = SBGSkinnedBaker.Safe(pack.packName);
            string stage = Path.GetFullPath(Path.Combine("Library", "SBGBuild", "_ts_" + name));
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
            string pluginDir = Path.Combine(stage, "plugins", name);
            Directory.CreateDirectory(pluginDir);
            File.Copy(bundleFile, Path.Combine(pluginDir, Path.GetFileName(bundleFile)), true);

            var deps = Dependencies(pack);
            var ts = new JObject
            {
                ["name"] = name,
                ["version_number"] = Version(pack.version),
                ["website_url"] = pack.websiteUrl ?? "",
                ["description"] = Truncate(pack.packDescription ?? "Custom cosmetics for Super Battle Golf.", 250),
                ["dependencies"] = new JArray(deps),
            };
            File.WriteAllText(Path.Combine(stage, "manifest.json"), ts.ToString(), new UTF8Encoding(false));

            var md = new StringBuilder();
            md.AppendLine($"# {pack.packName}").AppendLine().AppendLine(pack.packDescription).AppendLine();
            md.AppendLine("Requires BepInEx 5 and the SBGCosmetics plugin.").AppendLine();
            md.AppendLine("| Cosmetic | Slot | Description |").AppendLine("|---|---|---|");
            foreach (var c in items) md.AppendLine($"| {c.displayName} | {c.category} | {(c.description ?? "").Replace("\n", " ").Replace("|", "/")} |");
            File.WriteAllText(Path.Combine(stage, "README.md"), md.ToString());

            string changelog = UpdateChangelog(pack, items);
            if (!string.IsNullOrEmpty(changelog)) File.WriteAllText(Path.Combine(stage, "CHANGELOG.md"), changelog, new UTF8Encoding(false));

            var icon = pack.icon != null ? pack.icon : items.Select(c => c.icon).FirstOrDefault(i => i != null);
            File.WriteAllBytes(Path.Combine(stage, "icon.png"), MakeIcon(icon));

            string zip = Path.Combine(outDir, $"{pack.author}-{name}-{Version(pack.version)}.zip");
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(stage, zip);
            Directory.Delete(stage, true);
            return zip;
        }

        internal static string UpdateChangelog(SBGCosmeticPack pack, List<SBGCosmeticDefinition> items)
        {
            pack.changelog ??= new List<SBGChangelogEntry>();
            string version = Version(pack.version);
            var snapshot = items.Select(x => $"{x.cosmeticId}@{Version(x.version)}").OrderBy(x => x).ToList();
            var last = pack.changelog.FirstOrDefault();
            if (last == null || last.version != version)
            {
                var names = items.GroupBy(x => x.cosmeticId).ToDictionary(g => g.Key, g => g.First());
                var before = (last?.snapshot ?? new List<string>()).Select(Split).Where(x => x.id != null).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().ver);
                var now = snapshot.Select(Split).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().ver);
                var lines = new List<string>();
                foreach (var l in (pack.releaseNotes ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
                    lines.Add(l.StartsWith("-") || l.StartsWith("*") ? l : "- " + l);
                foreach (var kv in now.Where(kv => !before.ContainsKey(kv.Key))) lines.Add($"- Added {Label(names, kv.Key)}");
                foreach (var kv in now.Where(kv => before.TryGetValue(kv.Key, out var b) && b != kv.Value)) lines.Add($"- Updated {Label(names, kv.Key)} ({before[kv.Key]} → {kv.Value})");
                foreach (var kv in before.Where(kv => !now.ContainsKey(kv.Key))) lines.Add($"- Removed {kv.Key}");
                if (last == null && lines.Count == 0) lines.Add("- Initial release");
                pack.changelog.Insert(0, new SBGChangelogEntry { version = version, date = DateTime.Now.ToString("yyyy-MM-dd"), text = string.Join("\n", lines), snapshot = snapshot });
                pack.releaseNotes = "";
                EditorUtility.SetDirty(pack);
            }
            else last.snapshot = snapshot;
            var md = new StringBuilder("# Changelog\n\n");
            foreach (var e in pack.changelog)
                md.Append($"## {e.version}" + (string.IsNullOrEmpty(e.date) ? "" : $" ({e.date})") + "\n\n").Append((e.text ?? "").Trim()).Append("\n\n");
            return md.ToString();

            (string id, string ver) Split(string s)
            {
                int at = s?.LastIndexOf('@') ?? -1;
                return at <= 0 ? (s, "") : (s.Substring(0, at), s.Substring(at + 1));
            }
            string Label(Dictionary<string, SBGCosmeticDefinition> n, string id) => n.TryGetValue(id, out var d) ? $"{d.displayName} ({d.category})" : id;
        }

        private static byte[] MakeIcon(Texture2D src)
        {
            var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                GL.Clear(true, true, new Color(0.13f, 0.45f, 0.25f, 1f));
                if (src != null) Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                var png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                return png;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        private static string Version(string v)
        {
            var m = Regex.Match(v ?? "", @"(\d+)\.(\d+)\.(\d+)");
            return m.Success ? m.Value : "1.0.0";
        }

        private static string Truncate(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        private static string Report(SBGCosmeticPack pack, List<SBGCosmeticDefinition> items, Result r)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Pack: {pack.packName} v{pack.version} by {pack.author}");
            sb.AppendLine($"Built: {DateTime.Now:u} with Unity {Application.unityVersion}");
            sb.AppendLine($"Bundle: {r.BundlePath}");
            if (r.InstalledPath != null) sb.AppendLine($"Installed: {r.InstalledPath}");
            if (r.PackagePath != null) sb.AppendLine($"Package: {r.PackagePath}");
            sb.AppendLine();
            foreach (var c in items) sb.AppendLine($"- {c.cosmeticId}  \"{c.displayName}\"  {c.category}");
            if (r.Issues.Count > 0)
            {
                sb.AppendLine().AppendLine("Notes:");
                foreach (var i in r.Issues) sb.AppendLine($"  [{i.Severity}] {i.Message}");
            }
            return sb.ToString();
        }
    }
}
