using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Skifia.Prototypes
{
    // The generated scene contains only the bootstrap. Never serialize a played
    // world, a test obstacle or a checkpoint position into the standalone app.
    public static class BuildPrototype
    {
        const string Scene = "Assets/Island.unity";
        const BuildTarget Target = BuildTarget.StandaloneOSX;

        // Unity 6000.3 exposes Use MetalDisplayLink in the Mac Player inspector
        // as a serialized setting. Set it in the disposable project so Finder
        // launches use the same presentation path as instrumented launches.
        static void ConfigurePresentation(bool apply)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets.Length == 0 || !(assets[0] is PlayerSettings))
                throw new InvalidOperationException("Missing Mac Player settings");
            using var settings = new SerializedObject(assets[0]);
            var link = settings.FindProperty("metalUseMetalDisplayLink");
            if (link == null || link.propertyType != SerializedPropertyType.Boolean)
                throw new InvalidOperationException("Missing Use MetalDisplayLink in pinned Editor");
            if (apply)
            {
                link.boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                settings.Update();
            }
            var apis = PlayerSettings.GetGraphicsAPIs(Target);
            if (!link.boolValue || apis.Length != 1 || apis[0] != GraphicsDeviceType.Metal)
                throw new InvalidOperationException("Expected Metal with MetalDisplayLink enabled");
        }

        static void ConfigureRendering()
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.renderingMode = RenderingMode.Forward;
            AssetDatabase.CreateAsset(renderer, "Assets/IslandForward.asset");
            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            pipeline.supportsHDR = true;
            // In URP 17.3 the public getter has an internal setter.
            using (var shadowSettings = new SerializedObject(pipeline))
            {
                shadowSettings.FindProperty("m_SoftShadowsSupported").boolValue = true;
                shadowSettings.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!pipeline.supportsSoftShadows)
                throw new InvalidOperationException("Soft shadow variants must be included");
            pipeline.msaaSampleCount = 2;
            // Wave depth comes from the terrain itself. Avoid a redundant
            // camera depth copy on the high resolution lighting path.
            pipeline.supportsCameraDepthTexture = false;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.upscalingFilter = UpscalingFilterSelection.Linear;
            pipeline.shadowDistance = 105f;
            pipeline.shadowCascadeCount = 3;
            pipeline.cascade3Split = new Vector2(.16f, .43f);
            pipeline.mainLightShadowmapResolution = 2048;
            AssetDatabase.CreateAsset(pipeline, "Assets/IslandURP.asset");
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            // The trees, fog and ground materials are created after scene load.
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            settings.FindProperty("m_InstancingStripping").intValue = 2; // Keep All
            settings.FindProperty("m_FogStripping").intValue = 1; // Custom
            settings.FindProperty("m_FogKeepExp").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            // Keep the runtime-built harbour and patrols' URP shader in the player.
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) throw new InvalidOperationException("Missing URP Lit");
            AssetDatabase.CreateAsset(new Material(lit), "Assets/Resources/FieldLit.mat");
            // Preserve a transparent Lit variant for the non-colliding plan.
            var ghost = new Material(lit) { renderQueue = (int)RenderQueue.Transparent };
            ghost.SetOverrideTag("RenderType", "Transparent");
            ghost.SetFloat("_Surface", 1f);
            ghost.SetFloat("_ZWrite", 0f);
            ghost.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            ghost.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            ghost.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ghost.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            AssetDatabase.CreateAsset(ghost, "Assets/Resources/BuildGhost.mat");
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
        }

        static void AddColourProfile(GameObject root)
        {
            // Keep overrides in a real scene asset so the build inspects
            // exactly the same set of post-processing effects as the player.
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, "Assets/IslandLight.asset");
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            var colour = profile.Add<ColorAdjustments>();
            colour.postExposure.Override(.24f);
            colour.contrast.Override(6f);
            colour.saturation.Override(4f);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(.12f);
            bloom.scatter.Override(.54f);
            foreach (var component in profile.components)
                AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            var volume = root.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            AssetDatabase.SaveAssets();
        }

        static void CheckShaders()
        {
            foreach (string file in new[] { "Ground", "Sky", "Ocean", "Grove", "Cover" })
            {
                var shader = Resources.Load<Shader>(file);
                if (!shader || ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException("Missing or invalid shader " + file);
            }
        }

        // The shader reads RGB tangent normals and packed AO/roughness as
        // linear channels. Never let Unity swizzle the source to a normal map.
        static void ImportAlpineMaps()
        {
            foreach (string set in new[] { "cliff", "snow" })
            foreach (string layer in new[] { "diff", "nor_gl", "arm" })
            {
                string path = $"Assets/Resources/Alpine/{set}_{layer}.jpg";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer) throw new InvalidDataException("Missing alpine map " + path);
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = layer == "diff";
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!importer || importer.textureType != TextureImporterType.Default ||
                    importer.sRGBTexture != (layer == "diff") || !texture ||
                    texture.width != 1024 || texture.height != 1024 || texture.mipmapCount < 2)
                    throw new InvalidDataException("Unexpected alpine map import " + path);
            }
        }

        // SkyLight contains encoded radiance, not display RGB. Import once and
        // share a single GPU texture between both materials, without a CPU copy.
        static void ImportSky()
        {
            const string path = "Assets/Resources/SkyLight.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidDataException("Missing sky texture");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = 4096;
            var mac = importer.GetPlatformTextureSettings("Standalone");
            mac.overridden = true;
            mac.maxTextureSize = 4096;
            mac.format = TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(mac);
            importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture || texture.width != 4096 || texture.height != 4096 ||
                texture.mipmapCount != 13 || texture.isReadable)
                throw new InvalidDataException("Unexpected sky texture dimensions or mips");
        }

        public static void BuildMac()
        {
            if (Application.unityVersion != "6000.3.30f1" || !Application.isBatchMode ||
                EditorUserBuildSettings.activeBuildTarget != Target)
                throw new InvalidOperationException("Use the pinned macOS batch build");
            PlayerSettings.companyName = "Ingwarski";
            PlayerSettings.productName = "Скіфія Unity B";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.ingwarski.skifia.inventorytrial");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(Target, false);
            PlayerSettings.SetGraphicsAPIs(Target, new[] { GraphicsDeviceType.Metal });
            ConfigurePresentation(true);
            EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "ARM64");
            ImportAlpineMaps();
            ImportSky();
            ConfigureRendering();
            CheckShaders();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = new IslandWorld(new GameObject("Probe").transform);
            world.Grove.ProbeVisibility(world.Walker.Camera);
            IslandProbe.Run(world.Land, world.Grove, world.Walker, world.Replay);
            IslandCover.Probe(world.Land);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var field = new GameObject("Field probe").transform;
            var loaded = new IslandWorld(field);
            for (int i = 0; i < 30; ++i)
                loaded.Walker.Step(Vector2.zero, false, false, false, null, false);
            using (var trial = new FieldRun(field, loaded, null, 6, false))
            {
                while (!trial.Ended) trial.Step();
                var s = trial.State;
                var at = loaded.Walker.Position;
                float error = Vector2.Distance(new Vector2(at.x, -at.z), new Vector2(786, 1280));
                if (trial.Failed != null || s.actions_done != 54 || s.fittings != 60 || s.energy != 120 ||
                    s.blanks != 60 || s.door_open || s.vehicle_occupied || s.player_scrap != 6 ||
                    s.storage_scrap != 3 || error > .5f)
                    throw new InvalidOperationException($"Field probe at tick {s.tick}, drift {error} m, {trial.Failed}");
                Debug.Log($"OUTING_PROBE_OK {s.tick} ticks, drift {error} m");
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            var bootstrap = new GameObject("Скіфія");
            AddColourProfile(bootstrap);
            bootstrap.AddComponent<IslandTrial>();
            bootstrap.AddComponent<IslandRendering>();
            if (!EditorSceneManager.SaveScene(scene, Scene))
                throw new InvalidOperationException("Cannot save the launch scene");

            var folder = Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build")));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                target = Target,
                locationPathName = Path.Combine(folder.FullName, "Skifia-Unity-B.app"),
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new InvalidOperationException("Mac build failed: " + report.summary.result);
            ConfigurePresentation(false);
            Debug.Log("UNITY_B_METAL_SETTING_OK api=Metal metalUseMetalDisplayLink=1");
            CheckShaders();
            Debug.Log($"UNITY_B_BUILD_OK editor={Application.unityVersion} bytes={report.summary.totalSize}");
        }
    }
}
