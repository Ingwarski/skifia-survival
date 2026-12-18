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

        static void ConfigureRendering()
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.renderingMode = RenderingMode.Forward;
            AssetDatabase.CreateAsset(renderer, "Assets/IslandForward.asset");
            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            pipeline.msaaSampleCount = 2;
            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = false;
            pipeline.upscalingFilter = UpscalingFilterSelection.Linear;
            pipeline.shadowDistance = 80f;
            pipeline.shadowCascadeCount = 2;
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
            EditorUtility.SetDirty(pipeline);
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

        public static void BuildMac()
        {
            if (Application.unityVersion != "6000.3.30f1" || !Application.isBatchMode ||
                EditorUserBuildSettings.activeBuildTarget != Target)
                throw new InvalidOperationException("Use the pinned macOS batch build");
            PlayerSettings.companyName = "Ingwarski";
            PlayerSettings.productName = "Скіфія Unity A";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.ingwarski.skifia.unitytrial");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.macRetinaSupport = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(Target, false);
            PlayerSettings.SetGraphicsAPIs(Target, new[] { GraphicsDeviceType.Metal });
            EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "ARM64");
            ConfigureRendering();
            CheckShaders();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = new IslandWorld(new GameObject("Probe").transform);
            IslandProbe.Run(world.Land, world.Grove, world.Walker, world.Replay);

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
            bootstrap.AddComponent<IslandTrial>();
            bootstrap.AddComponent<IslandRendering>();
            if (!EditorSceneManager.SaveScene(scene, Scene))
                throw new InvalidOperationException("Cannot save the launch scene");

            var folder = Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build")));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                target = Target,
                locationPathName = Path.Combine(folder.FullName, "Skifia-Unity-A.app"),
                options = BuildOptions.StrictMode
            });
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new InvalidOperationException("Mac build failed: " + report.summary.result);
            CheckShaders();
            Debug.Log($"UNITY_A_BUILD_OK editor={Application.unityVersion} bytes={report.summary.totalSize}");
        }
    }
}
