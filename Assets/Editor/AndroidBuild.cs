using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSector.Editor
{
    /// <summary>
    /// GameCI-compatible Android entry point. It deliberately does not log signing values.
    /// </summary>
    public static class AndroidBuild
    {
        [MenuItem("DEAD-SECTOR/Build Android APK")]
        public static void Build()
        {
            try
            {
                ProjectSetup.EnsureUrpAssets();
                ConfigureAndroidBuild();
                ApplyBuildArguments();
                string outputPath = GetArgument("customBuildPath") ?? "build/Android/DEAD-SECTOR.apk";
                EditorUserBuildSettings.buildAppBundle = outputPath.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
                const string mainScene = "Assets/Scenes/Main.unity";
                List<string> scenes = new List<string>();
                foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                    if (scene.enabled)
                        scenes.Add(scene.path);
                if (!scenes.Contains(mainScene))
                    throw new InvalidOperationException("The main menu scene must be enabled in Editor Build Settings.");
                scenes.Remove(mainScene);
                scenes.Insert(0, mainScene);
                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = scenes.ToArray(),
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildResult result = report.summary.result;
                Debug.Log("DEAD-SECTOR Android build result: " + result + " | " + report.summary.outputPath);
                EditorApplication.Exit(result == BuildResult.Succeeded ? 0 : 101);
            }
            catch (Exception exception)
            {
                Debug.LogError("DEAD-SECTOR Android build failed: " + exception);
                EditorApplication.Exit(102);
            }
        }

        private static void ConfigureAndroidBuild()
        {
            // Preserve ARMv7/ARM64 devices and include x86_64 for the CI emulator.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
            // SwiftShader emulation is more predictable with OpenGL ES than Vulkan.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            // Do not request immersive mode before Android has a user gesture. A fresh
            // device can otherwise show a fullscreen confirmation over the first scene.
            PlayerSettings.Android.startInFullscreen = false;
            Debug.Log("DEAD-SECTOR Android configuration: OpenGLES3; ARMv7 + ARM64 + x86_64; startFullscreen=False");
        }

        private static void ApplyBuildArguments()
        {
            string buildVersion = GetArgument("buildVersion");
            if (!string.IsNullOrEmpty(buildVersion) && buildVersion != "none")
                PlayerSettings.bundleVersion = buildVersion;
            string versionCode = GetArgument("androidVersionCode");
            int parsedVersionCode;
            if (int.TryParse(versionCode, out parsedVersionCode) && parsedVersionCode > 0)
                PlayerSettings.Android.bundleVersionCode = parsedVersionCode;
            string targetSdk = GetArgument("androidTargetSdkVersion");
            if (!string.IsNullOrEmpty(targetSdk))
            {
                try
                {
                    PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)Enum.Parse(typeof(AndroidSdkVersions), targetSdk);
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("Unknown Android target SDK argument; using the project setting.");
                }
            }
            string keystoreName = GetArgument("androidKeystoreName");
            if (!string.IsNullOrEmpty(keystoreName))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = keystoreName;
                PlayerSettings.Android.keystorePass = GetArgument("androidKeystorePass") ?? string.Empty;
                PlayerSettings.Android.keyaliasName = GetArgument("androidKeyaliasName") ?? string.Empty;
                PlayerSettings.Android.keyaliasPass = GetArgument("androidKeyaliasPass") ?? string.Empty;
            }
        }

        private static string GetArgument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            string flag = "-" + name;
            for (int i = 0; i < arguments.Length - 1; i++)
                if (arguments[i] == flag && !arguments[i + 1].StartsWith("-", StringComparison.Ordinal))
                    return arguments[i + 1];
            return null;
        }
    }
}
