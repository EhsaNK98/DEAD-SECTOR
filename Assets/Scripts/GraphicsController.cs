using UnityEngine;

namespace DeadSector
{
    public static class GraphicsController
    {
        public static string[] PresetNames = { "Ultra", "High", "Medium", "Low", "Custom" };

        public static void Apply(GraphicsSettingsData settings)
        {
            if (settings == null)
                return;
            int preset = Mathf.Clamp(settings.preset, 0, 3);
            if (QualitySettings.names.Length > 0)
                QualitySettings.SetQualityLevel(preset, true);
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = (ShadowQuality)Mathf.Clamp(settings.shadowQuality, 0, 4);
            QualitySettings.masterTextureLimit = Mathf.Clamp(settings.textureQuality, 0, 3);
            QualitySettings.antiAliasing = Mathf.Clamp(settings.antiAliasing, 0, 8);
            QualitySettings.resolutionScalingFixedDPIFactor = Mathf.Clamp01(settings.resolutionScale);
            Application.targetFrameRate = Mathf.Clamp(settings.frameRateLimit, 30, 120);
            // Dynamic resolution is a player setting; actual scaling remains bounded and measurable.
            if (!settings.dynamicResolution)
                QualitySettings.resolutionScalingFixedDPIFactor = Mathf.Clamp01(settings.resolutionScale);
        }

        public static GraphicsSettingsData Preset(int index)
        {
            GraphicsSettingsData settings = new GraphicsSettingsData();
            settings.preset = Mathf.Clamp(index, 0, 4);
            switch (settings.preset)
            {
                case 0:
                    settings.resolutionScale = 1.0f;
                    settings.shadowQuality = 4;
                    settings.textureQuality = 0;
                    settings.effectsQuality = 2;
                    settings.antiAliasing = 4;
                    settings.frameRateLimit = 90;
                    break;
                case 1:
                    settings.resolutionScale = 0.9f;
                    settings.shadowQuality = 3;
                    settings.textureQuality = 1;
                    settings.effectsQuality = 1;
                    settings.antiAliasing = 2;
                    settings.frameRateLimit = 60;
                    break;
                case 2:
                    settings.resolutionScale = 0.8f;
                    settings.shadowQuality = 2;
                    settings.textureQuality = 1;
                    settings.effectsQuality = 1;
                    settings.antiAliasing = 0;
                    settings.frameRateLimit = 60;
                    break;
                case 3:
                    settings.resolutionScale = 0.65f;
                    settings.shadowQuality = 1;
                    settings.textureQuality = 2;
                    settings.effectsQuality = 0;
                    settings.antiAliasing = 0;
                    settings.frameRateLimit = 60;
                    break;
                default:
                    settings.preset = 4;
                    break;
            }
            return settings;
        }
    }
}
