using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSector.Editor
{
    /// <summary>
    /// Creates the URP assets and a Resources material once when the project is opened or built by CI.
    /// The material keeps a shader alive when all geometry is generated at runtime.
    /// </summary>
    public static class ProjectSetup
    {
        private const string PipelinePath = "Assets/Settings/DEAD-SECTOR-URP.asset";
        private const string ResourcesFolder = "Assets/Resources";
        private const string MaterialPath = "Assets/Resources/DEAD-SECTOR-Material.mat";

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.delayCall += EnsureUrpAssets;
        }

        [MenuItem("DEAD-SECTOR/Setup URP")]
        public static void EnsureUrpAssets()
        {
            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
                pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create();
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                if (pipeline.rendererDataList != null && pipeline.rendererDataList.Length > 0 && pipeline.rendererDataList[0] != null)
                    AssetDatabase.AddObjectToAsset(pipeline.rendererDataList[0], pipeline);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            EnsureBootstrapMaterial();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("DEAD-SECTOR URP and bootstrap material are ready.");
        }

        private static void EnsureBootstrapMaterial()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                Directory.CreateDirectory(Path.Combine(projectRoot, "Assets/Resources"));
                AssetDatabase.Refresh();
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            if (shader == null)
            {
                Debug.LogError("DEAD-SECTOR editor setup could not find a shader for the bootstrap material.");
                return;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                material.name = "DEAD-SECTOR Bootstrap Material";
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            EditorUtility.SetDirty(material);
            Debug.Log("DEAD-SECTOR bootstrap material: " + material.name + " / " + shader.name);
        }
    }
}
