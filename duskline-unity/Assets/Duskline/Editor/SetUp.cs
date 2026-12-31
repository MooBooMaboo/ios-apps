using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Duskline.Setup
{
    /// Gets the project ready by itself the first time it opens: render pipeline, headset support, materials, scene.
    /// Safe to run again at any time from Duskline > Set up again.
    [InitializeOnLoad]
    public static class SetUp
    {
        public const string Scene = "Assets/Duskline/Duskline.unity";
        const string Folder = "Assets/Duskline/Settings", Done = "ProjectSettings/DusklineSetUp.txt", Version = "1";

        static SetUp() { EditorApplication.update += Wait; }

        static void Wait()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.update -= Wait;
            if (Application.isBatchMode) return;                         // a build machine calls Everything itself
            if (File.Exists(Done) && File.ReadAllText(Done).Trim() == Version && File.Exists(Scene)) return;
            Everything();
        }

        [MenuItem("Duskline/Set up again", priority = 40)]
        public static void Everything()
        {
            int failed = 0;
            void Step(string what, Action act)
            {
                EditorUtility.DisplayProgressBar("Duskline", what, 0.5f);
                try { act(); } catch (Exception e) { failed++; Debug.LogError("Duskline set up: \"" + what + "\" failed. " + e); }
            }
            try
            {
                Step("Scene", MakeScene);                                // first, so there is something to press Play on whatever happens next
                Step("Render pipeline", Pipeline);
                Step("Player settings", Player);
                Step("Textures", ImportRules.Check);
                Step("Materials", Materials);
                Step("Headset support", () => { Headset(BuildTargetGroup.Standalone); Headset(BuildTargetGroup.Android); });
                AssetDatabase.SaveAssets();
            }
            finally { EditorUtility.ClearProgressBar(); }
            if (failed == 0) { File.WriteAllText(Done, Version); Debug.Log("Duskline is ready. Press Play."); }
            else Debug.LogError("Duskline: " + failed + " set up step(s) failed; see the messages above. Duskline > Set up again retries them.");
        }

        static void MakeScene()
        {
            if (!File.Exists(Scene))
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Duskline").AddComponent<Main>();
                EditorSceneManager.SaveScene(s, Scene);
            }
            else if (EditorSceneManager.GetActiveScene().path != Scene && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        }

        static void Pipeline()
        {
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            string rp = Folder + "/Duskline Renderer.asset", pp = Folder + "/Duskline Pipeline.asset";
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rp);
            if (data == null) { data = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(data, rp); }
            data.renderingMode = RenderingMode.Forward;
            data.depthPrimingMode = DepthPrimingMode.Disabled;
            data.intermediateTextureMode = IntermediateTextureMode.Auto;         // draw straight to the eyes
            data.shadowTransparentReceive = false;
            EditorUtility.SetDirty(data);

            var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pp);
            if (pipe == null) { pipe = UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(pipe, pp); }
            pipe.supportsHDR = false; pipe.supportsCameraDepthTexture = false; pipe.supportsCameraOpaqueTexture = false;
            pipe.msaaSampleCount = 4; pipe.renderScale = 1f; pipe.useSRPBatcher = true;
            pipe.gpuResidentDrawerMode = GPUResidentDrawerMode.Disabled;
            EditorUtility.SetDirty(pipe);

            GraphicsSettings.defaultRenderPipeline = pipe;
            int keep = QualitySettings.GetQualityLevel();
            for (int k = 0; k < QualitySettings.names.Length; k++) { QualitySettings.SetQualityLevel(k, false); QualitySettings.renderPipeline = pipe; }
            QualitySettings.SetQualityLevel(keep, false);
        }

        static void Player()
        {
            PlayerSettings.productName = "Duskline"; PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.runInBackground = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.mooboomaboo.duskline.unity");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29;
            PlayerSettings.Android.forceInternetPermission = Link.READY;                  // playing together on one Wi-Fi
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
        }

        /// One tuned copy of every look. They also tell Unity which shader variants to put in a build.
        static void Materials()
        {
            const string from = "Assets/Duskline/Resources/Shaders", to = "Assets/Duskline/Resources/Materials";
            Directory.CreateDirectory(to); AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { from }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid), mat = to + "/" + Path.GetFileNameWithoutExtension(path) + ".mat";
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (ShaderUtil.ShaderHasError(shader)) Debug.LogError("Duskline: shader " + path + " does not compile here", shader);
                var m = AssetDatabase.LoadAssetAtPath<Material>(mat);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, mat); }
                m.shader = shader; m.enableInstancing = true; EditorUtility.SetDirty(m);
            }
        }

        static void Headset(BuildTargetGroup group)
        {
            // Android's part only exists when the Android module is installed; the rest works without it.
            bool android = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            if (group == BuildTargetGroup.Android && !android)
                Debug.LogWarning("Duskline: Android Build Support is not installed, so you can play on this PC but not build for the headset yet. Add it in Unity Hub > Installs > Add modules.");

            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget all) || all == null)
            {
                const string path = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
                Directory.CreateDirectory("Assets/XR"); AssetDatabase.Refresh();
                all = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (all == null) { all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>(); AssetDatabase.CreateAsset(all, path); AssetDatabase.SaveAssets(); }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, all, true);
            }
            if (!all.HasSettingsForBuildTarget(group)) all.CreateDefaultSettingsForBuildTarget(group);
            if (!all.HasManagerSettingsForBuildTarget(group)) all.CreateDefaultManagerSettingsForBuildTarget(group);
            all.SettingsForBuildTarget(group).InitManagerOnStart = true;
            const string loader = "UnityEngine.XR.OpenXR.OpenXRLoader";
            if (!XRPackageMetadataStore.IsLoaderAssigned(loader, group) && !XRPackageMetadataStore.AssignLoader(all.ManagerSettingsForBuildTarget(group), loader, group))
                throw new Exception("OpenXR could not be switched on for " + group);
            EditorUtility.SetDirty(all);

            FeatureHelpers.RefreshFeatures(group);
            OpenXRSettings xr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (xr == null) throw new Exception("OpenXR has no settings for " + group);
            xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            xr.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            if (group == BuildTargetGroup.Android) xr.latencyOptimization = OpenXRSettings.LatencyOptimization.PrioritizeInputPolling;
            foreach (OpenXRFeature f in xr.GetFeatures<OpenXRFeature>())
            {
                if (f is OculusTouchControllerProfile || f is MetaQuestTouchPlusControllerProfile || f is MetaQuestTouchProControllerProfile || f is MetaQuestFeature || f is FoveatedRenderingFeature) f.enabled = true;
                if (f is MetaQuestFeature)
                {
                    // URP wants the pipeline's own way of drawing the edges of the view coarser.
                    var o = new SerializedObject(f); SerializedProperty q = o.FindProperty("m_foveatedRenderingApi");
                    if (q != null) { q.intValue = (int)OpenXRSettings.BackendFovationApi.SRPFoveation; o.ApplyModifiedPropertiesWithoutUndo(); }
                }
                EditorUtility.SetDirty(f);
            }
            EditorUtility.SetDirty(xr);
            if (group == BuildTargetGroup.Android && android && !xr.GetFeatures<OpenXRFeature>().Any(f => f is MetaQuestFeature && f.enabled)) throw new Exception("Meta Quest support could not be switched on");
        }
    }
}
