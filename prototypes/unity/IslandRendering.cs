using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Skifia.Prototypes
{
    // URP scales the camera before the screen-space interface is drawn.
    [RequireComponent(typeof(IslandTrial))]
    public sealed class IslandRendering : MonoBehaviour
    {
        IslandTrial trial;
        UniversalRenderPipelineAsset pipeline;
        int width, height;
        bool detailed;

        void Start()
        {
            trial = GetComponent<IslandTrial>();
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new InvalidOperationException("Expected the island URP profile");
            UniversalAdditionalCameraData data = trial.View.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            trial.View.allowMSAA = true;
            trial.View.allowHDR = true;
            trial.View.allowDynamicResolution = false;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
            var profile = GetComponent<Volume>().sharedProfile;
            if (!profile || !profile.TryGet(out Tonemapping tone) || !profile.TryGet(out Bloom bloom) ||
                !profile.TryGet(out ColorAdjustments colour) || tone.mode.value != TonemappingMode.Neutral ||
                !bloom.IsActive() || !colour.IsActive())
                throw new InvalidOperationException("Missing island light profile");
            Debug.Log($"SKIFIA_LIGHT shadows={pipeline.shadowDistance} cascades={pipeline.shadowCascadeCount} atlas={pipeline.mainLightShadowmapResolution} hdr={pipeline.supportsHDR} tone={tone.mode.value} bloom={bloom.intensity.value}");
            ApplyScale();
        }

        void LateUpdate()
        {
            if (width != Screen.width || height != Screen.height || detailed != trial.Detailed)
                ApplyScale();
        }

        void ApplyScale()
        {
            width = Screen.width;
            height = Screen.height;
            detailed = trial.Detailed;
            float fit = Mathf.Min((detailed ? 1920f : 1600f) / Mathf.Max(1, width),
                                  (detailed ? 1200f : 1000f) / Mathf.Max(1, height));
            pipeline.renderScale = Mathf.Min(fit, 1f);
            Debug.Log($"UNITY_A_RENDER output={width}x{height} scale={pipeline.renderScale} msaa={pipeline.msaaSampleCount}");
        }
    }
}
