using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SBGCosmeticsSDK.Editor
{
    /// <summary>First-open setup: URP pipeline asset and linear colour space (the game is URP/Linear).</summary>
    [InitializeOnLoad]
    public static class SBGProjectSetup
    {
        private const string Done = "SBGCosmeticsSDK.SetupDone.v1";
        private const string PipelinePath = SBGSDKSettings.SdkRoot + "/Settings/SBG_URP.asset";
        private const string RendererPath = SBGSDKSettings.SdkRoot + "/Settings/SBG_URP_Renderer.asset";

        static SBGProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(Done, false)) return;
                SessionState.SetBool(Done, true);
                if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
                if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset)) EnsureUrp();
            };
        }

        [MenuItem("SBG Cosmetics/Project Setup (URP, Linear)", priority = 100)]
        public static void EnsureUrp()
        {
            try
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                if (asset == null)
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PipelinePath));
                    var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, RendererPath);
                    asset = UniversalRenderPipelineAsset.Create(rendererData);
                    AssetDatabase.CreateAsset(asset, PipelinePath);
                    AssetDatabase.SaveAssets();
                }
                GraphicsSettings.defaultRenderPipeline = asset;
                int current = QualitySettings.GetQualityLevel();
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = asset;
                }
                QualitySettings.SetQualityLevel(current, false);
                PlayerSettings.colorSpace = ColorSpace.Linear;
                Debug.Log("[SBG SDK] URP configured.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SBG SDK] Automatic URP setup failed (" + e.Message + "). Create the project from Unity Hub's 'Universal 3D' template and copy Assets/SBGCosmeticsSDK into it.");
            }
        }
    }
}
