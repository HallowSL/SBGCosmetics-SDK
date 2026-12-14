using System.Collections.Generic;
using UnityEngine;

namespace SBGCosmeticsSDK
{
    /// <summary>Several cosmetics in one .sbgcos bundle / one Thunderstore package.</summary>
    [CreateAssetMenu(menuName = "SBG Cosmetics/Cosmetic Pack", fileName = "NewCosmeticPack", order = 1)]
    public class SBGCosmeticPack : ScriptableObject
    {
        public string packName = "MyCosmetics";
        public string author = "";
        public string version = "1.0.0";
        [TextArea(2, 4)] public string packDescription = "Custom cosmetics for Super Battle Golf.";
        public string websiteUrl = "";
        [Tooltip("Thunderstore icon (256x256). Defaults to the first cosmetic's icon.")]
        public Texture2D icon;
        public List<SBGCosmeticDefinition> cosmetics = new List<SBGCosmeticDefinition>();

        [Header("Release")]
        [TextArea(2, 6)] public string releaseNotes = "";
        public List<SBGChangelogEntry> changelog = new List<SBGChangelogEntry>();
    }
}
