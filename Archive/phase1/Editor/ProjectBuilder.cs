using System.IO;
using Rewind.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Rewind.EditorTools
{
    /// <summary>Creates project settings, assets and the game scene from code, so they can be rebuilt at any time.</summary>
    public static class ProjectBuilder
    {
        const string Settings = "Assets/Rewind/Settings", ScenePath = "Assets/Rewind/Game.unity";

        [MenuItem("Rewind/Rebuild Scene")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(Settings);
            ConfigurePlayer();
            ConfigureRendering();
            BuildScene();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Rewind/Build Windows Preview")]
        public static void BuildWindows()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/REWIND.exe",
                target = BuildTarget.StandaloneWindows64
            });
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new System.Exception("Build failed: " + report.summary.result);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "REWIND";
            PlayerSettings.companyName = "Rewind";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            // Desktop preview opens as a phone-shaped window.
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 450;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;

            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty input = settings.FindProperty("activeInputHandler");
            if (input != null) input.intValue = 1; // Input System package
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureRendering()
        {
            var renderer = LoadOrCreate<UniversalRendererData>(Settings + "/Renderer.asset", () => ScriptableObject.CreateInstance<UniversalRendererData>());
            var pipeline = LoadOrCreate<UniversalRenderPipelineAsset>(Settings + "/Pipeline.asset", () => UniversalRenderPipelineAsset.Create(renderer));
            // The look is entirely in one shader, so everything expensive is off.
            pipeline.supportsHDR = false;
            pipeline.msaaSampleCount = 1;
            pipeline.shadowDistance = 0f;
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            int level = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
                QualitySettings.vSyncCount = 1;
            }
            QualitySettings.SetQualityLevel(level, false);
        }

        static void BuildScene()
        {
            // First: opening a scene unloads assets nothing references yet, which would break the links below.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = LoadOrCreate<GameConfig>(Settings + "/GameConfig.asset", () => ScriptableObject.CreateInstance<GameConfig>());
            var material = LoadOrCreate<Material>(Settings + "/GlowShape.mat", () => new Material(Shader.Find("Rewind/GlowShape")));

            RenderSettings.skybox = null;

            var game = new GameObject("Game Manager").AddComponent<GameManager>();
            Link(game, "_config", config);

            var cameraObject = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = config.ForwardBottom;
            camera.fieldOfView = 32f;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 120f;
            var rig = cameraObject.AddComponent<CameraRig>();
            Link(rig, "_game", game);

            var world = new GameObject("World").AddComponent<WorldRenderer>();
            Link(world, "_game", game);
            Link(world, "_camera", rig);
            var meshRenderer = world.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;

            Link(new GameObject("Audio").AddComponent<AudioManager>(), "_game", game);
            BuildUI(game, camera);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void BuildUI(GameManager game, Camera camera)
        {
            var canvasObject = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 2f;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            var safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvasObject.transform, false);
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            var ui = canvasObject.AddComponent<UIManager>();
            Link(ui, "_game", game);
            Link(ui, "_safeArea", safe);
            Link(ui, "_score", Label(safe, "Score", 1f, -150, 150, 1f));
            Link(ui, "_best", Label(safe, "Best", 1f, -265, 38, 0.55f));
            Link(ui, "_title", Label(safe, "Title", 0.7f, 0, 130, 1f, "R E W I N D"));
            Link(ui, "_message", Label(safe, "Message", 0.6f, 0, 64, 1f));
            Link(ui, "_hint", Label(safe, "Hint", 0f, 170, 46, 0f));
        }

        static Text Label(Transform parent, string name, float anchorY, float offsetY, int size, float alpha, string value = "")
        {
            var text = new GameObject(name, typeof(Text)).GetComponent<Text>();
            var rect = text.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, anchorY);
            rect.anchorMax = new Vector2(1f, anchorY);
            rect.sizeDelta = new Vector2(0f, size * 1.4f);
            rect.anchoredPosition = new Vector2(0f, offsetY);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = new Color(1f, 1f, 1f, alpha);
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void Link(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            if (value == null) throw new System.ArgumentNullException(field);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null) throw new System.ArgumentException($"{target.GetType().Name} has no field {field}");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
