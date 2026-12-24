using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSector.Editor
{
    /// <summary>
    /// Creates the URP assets once when the project is opened or built by CI.
    /// </summary>
    public static class ProjectSetup
    {
        private const string PipelinePath = "Assets/Settings/DEAD-SECTOR-URP.asset";

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.delayCall += EnsureUrpAssets;
        }

        [MenuItem("DEAD-SECTOR/Setup URP")]
        public static void EnsureUrpAssets()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset)
                return;
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath) != null)
            {
                UniversalRenderPipelineAsset existing = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                GraphicsSettings.defaultRenderPipeline = existing;
                QualitySettings.renderPipeline = existing;
                return;
            }
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipelineAsset.Create();
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
            if (pipeline.rendererDataList.Length > 0 && pipeline.rendererDataList[0] != null)
                AssetDatabase.AddObjectToAsset(pipeline.rendererDataList[0], pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("DEAD-SECTOR URP assets created.");
        }
    }
}
