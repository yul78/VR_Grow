using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Sprout.Editor
{
    public static class QuestBuild
    {
        const BuildTargetGroup Group = BuildTargetGroup.Android;
        const BuildTarget Target = BuildTarget.Android;

        [MenuItem("Sprout/Configure Android")]
        public static void Configure()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.sproutlab.sprout");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.SetUseDefaultGraphicsAPIs(Target, false);
            PlayerSettings.SetGraphicsAPIs(Target, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.forceInternetPermission = false;
            EditorUserBuildSettings.buildAppBundle = false;

            if (!EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(
                    XRGeneralSettings.k_SettingsKey, out var root))
            {
                root = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(root, "Assets/Settings/SproutXR.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, root, true);
            }
            if (!root.HasManagerSettingsForBuildTarget(Group)) root.CreateDefaultManagerSettingsForBuildTarget(Group);
            var manager = root.ManagerSettingsForBuildTarget(Group);
            root.SettingsForBuildTarget(Group).InitManagerOnStart = true;
            if (!manager.activeLoaders.Any(l => l is OpenXRLoader) &&
                !XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, Group))
                throw new Exception("OpenXR loader not assigned");
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(root);
            FeatureHelpers.RefreshFeatures(Group);
            var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(Group);
            xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            xr.GetFeature<MetaQuestFeature>().enabled = true;
            xr.GetFeature<OpenXRCompositionLayersFeature>().enabled = true;
            xr.GetFeature<ARSessionFeature>().enabled = true;
            xr.GetFeature<ARCameraFeature>().enabled = true;
            xr.GetFeature<ARMeshFeature>().enabled = true;
            xr.GetFeature<ARPlaneFeature>().enabled = true;
            xr.GetFeature<HandTracking>().enabled = true;
            xr.GetFeature<OculusTouchControllerProfile>().enabled = true;
            EditorUtility.SetDirty(xr);

            AssetDatabase.SaveAssets();
            Debug.Log("Sprout: Android XR configuration saved.");
        }

        [MenuItem("Sprout/Build Quest APK")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != Target)
                throw new Exception("Switch to Android before building.");
            Configure();
            SmokeTests.Run();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Sprout.unity" },
                locationPathName = "Build/Sprout.apk", target = Target, options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"APK build failed: {report.summary.totalErrors} errors.");
            Debug.Log("Sprout: Quest APK built successfully.");
        }
    }
}
