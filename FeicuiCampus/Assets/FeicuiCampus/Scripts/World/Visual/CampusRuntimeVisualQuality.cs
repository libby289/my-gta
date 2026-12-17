using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FeicuiCampus
{
    // CampusLighting supplies the actual game camera and key light. No scene search,
    // persistent bootstrap, or writes to the active URP asset or its renderer features.
    [DisallowMultipleComponent]
    internal sealed class CampusRuntimeVisualQuality : MonoBehaviour
    {
        private static CampusRuntimeVisualQuality _active;
        internal static bool High { get; private set; } = true;

        private CampusSurfaceFinishes _finishes;
        private Material _sky, _previousSky;
        private Camera _view;
        private UniversalAdditionalCameraData _data;
        private UniversalAdditionalLightData _key;
        private VolumeProfile _profile;
        private ColorAdjustments _grade;
        private Bloom _bloom;
        private int _period;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            // Also runs with domain reload disabled. A scene reload keeps the chosen tier.
            _active = null;
            High = true;
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (arg.Equals("-feicui-quality=balanced", StringComparison.OrdinalIgnoreCase)) High = false;
                if (arg.Equals("-feicui-quality=high", StringComparison.OrdinalIgnoreCase)) High = true;
            }
        }

        internal static void Toggle()
        {
            High = !High;
            if (!_active) return;
            _active.ApplyQuality();
            _active.ResetHistory();
        }

        internal void Initialize(Camera view, Light sun, Material sky)
        {
            _sky = sky;
            _previousSky = RenderSettings.skybox;
            if (_sky) RenderSettings.skybox = _sky;
            _view = view;
            _key = sun.GetUniversalAdditionalLightData();
            _key.usePipelineSettings = false; // Use the sun's bias, not the global bias for every light.
            _data = view.GetUniversalAdditionalCameraData();
            _data.renderPostProcessing = true;
            _data.dithering = true;
            _data.volumeLayerMask |= 1 << gameObject.layer;

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            _profile = volume.profile; // A new, private runtime profile on this scene's volume.
            _profile.name = "Campus · lighting and color";
            _profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            _grade = _profile.Add<ColorAdjustments>();
            _bloom = _profile.Add<Bloom>();
            _bloom.clamp.Override(10f);
            _bloom.scatter.Override(.55f);
            var vignette = _profile.Add<Vignette>();
            vignette.intensity.Override(.085f);
            vignette.smoothness.Override(.33f);

            _active = this;
            ApplyQuality();
        }

        private void Start()
        {
            // Exterior FBXs are instantiated later in CampusGame.Awake, before this Start.
            _finishes = new CampusSurfaceFinishes();
            _finishes.Bind(transform.parent);
            _finishes.SetQuality(High);
            _finishes.SetPeriod(_period);
        }

        private void ApplyQuality()
        {
            _key.softShadowQuality = High ? SoftShadowQuality.High : SoftShadowQuality.Medium;
            _data.requiresColorOption = High ? CameraOverrideOption.UsePipelineSettings : CameraOverrideOption.Off;
            bool temporal = High && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp
                && urp.msaaSampleCount == 1 && !_view.allowDynamicResolution
                && _data.renderType == CameraRenderType.Base && _data.cameraStack?.Count == 0;
            if (temporal)
            {
                _data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                ref var taa = ref _data.taaSettings;
                taa.quality = TemporalAAQuality.VeryHigh;
                // URP 17.6 exposes history weight, i.e. 1 - current frame influence.
                taa.baseBlendFactor = .84f;
                taa.jitterScale = .9f;
                taa.varianceClampScale = .88f;
                taa.mipBias = -.18f;
                taa.contrastAdaptiveSharpening = .19f;
            }
            else
            {
                _data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                _data.antialiasingQuality = High ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            }

            // Inherit the HQ composite from PC_RPAsset. Only that variant has an active
            // Bloom in the project's profiles when URP strips unused post-processing.
            _bloom.filter.Override(High ? BloomFilterMode.Gaussian : BloomFilterMode.Dual);
            _bloom.downscale.Override(High ? BloomDownscaleMode.Half : BloomDownscaleMode.Quarter);
            _bloom.maxIterations.Override(High ? 6 : 4);
            _finishes?.SetQuality(High);
        }

        // Tier changes never rewrite the time of day, exposure, or window lighting.
        internal void SetPeriod(int period)
        {
            _period = period;
            bool night = period == 2, dusk = period == 1;
            _grade.postExposure.Override(night ? .24f : dusk ? .09f : .06f);
            _grade.contrast.Override(night ? -2f : dusk ? 3f : 5f);
            _grade.saturation.Override(night ? -5f : dusk ? 1f : -2f);
            _bloom.threshold.Override(night ? .94f : dusk ? 1.04f : 1.22f);
            _bloom.intensity.Override(night ? .32f : dusk ? .23f : .12f);
            _finishes?.SetPeriod(period);
            ResetHistory();
        }

        private void ResetHistory()
        {
            // The setter increments a frame counter, so don't queue multiple clears.
            if (_data.antialiasing == AntialiasingMode.TemporalAntiAliasing && !_data.resetHistory)
                _data.resetHistory = true;
        }

        private void OnDestroy()
        {
            if (_active == this) _active = null;
            _finishes?.Release();
            if (_sky)
            {
                if (RenderSettings.skybox == _sky) RenderSettings.skybox = _previousSky;
                Destroy(_sky);
            }
            if (!_profile) return;
            foreach (var component in _profile.components)
                if (component) Destroy(component);
            Destroy(_profile);
        }
    }
}
