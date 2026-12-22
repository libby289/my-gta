using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FeicuiCampus
{
    // CampusLighting supplies the actual game camera and key light. No scene search,
    // persistent bootstrap, or writes to the active URP asset or its renderer features.
    [DefaultExecutionOrder(320)]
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
        private WhiteBalance _white;
        private ShadowsMidtonesHighlights _tones;
        private FilmGrain _grain;
        private ScreenSpaceLensFlare _flare;
        private int _period;
        private Material _air;
        private CampusAirLight _airPass, _rainPass;
        private bool _weatherEnabled;
        private float _weatherWetness;
        private float _weatherHaze = 1f;
        private readonly Light[] _windowLights = new Light[2];
        private Texture2D _mullions;
        internal CampusInterior Room { get; set; }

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
            // Camera dithering is a per-frame noise pattern. It is useful for banding-heavy
            // gradients, but it becomes visible as shimmer when combined with TAA, alpha-clipped
            // foliage and the campus screen-space passes. Keep the image temporally stable.
            _data.dithering = false;
            _data.volumeLayerMask |= 1 << gameObject.layer;

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            _profile = volume.profile; // A new, private runtime profile on this scene's volume.
            _profile.name = "Campus · lighting and color";
            _profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            _grade = _profile.Add<ColorAdjustments>();
            _bloom = _profile.Add<Bloom>();
            // Keep the grade physically restrained. The campus already has a strong sky and
            // sun, so post should protect highlights and add only a small camera response.
            _bloom.clamp.Override(6f);
            _bloom.scatter.Override(.42f);
            var vignette = _profile.Add<Vignette>();
            vignette.intensity.Override(.035f);
            vignette.smoothness.Override(.28f);

            // Colour grading layers: subtle white-balance drift per period, almost-neutral
            // split toning, fine grain and a restrained flare so bright lamps stay believable.
            _white = _profile.Add<WhiteBalance>();
            _white.temperature.Override(1f);
            _white.tint.Override(0f);
            _tones = _profile.Add<ShadowsMidtonesHighlights>();
            _tones.shadows.Override(new Vector4(.97f, .99f, 1.03f, .01f));
            _tones.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            _tones.highlights.Override(new Vector4(1.02f, 1.01f, .98f, .01f));
            _grain = _profile.Add<FilmGrain>();
            _grain.type.Override(FilmGrainLookup.Thin2);
            _grain.intensity.Override(.035f);
            _grain.response.Override(.7f);
            _flare = _profile.Add<ScreenSpaceLensFlare>();
            _flare.intensity.Override(.07f);
            _flare.tintColor.Override(new Color(1f, .94f, .86f, 1f));
            _flare.firstFlareIntensity.Override(.24f);
            _flare.secondaryFlareIntensity.Override(.14f);
            _flare.warpedFlareIntensity.Override(.08f);
            _flare.vignetteEffect.Override(.12f);

            var scatter = Resources.Load<Shader>("CampusAirLight");
            if (scatter && scatter.isSupported)
            {
                _air = CoreUtils.CreateEngineMaterial(scatter);
                _airPass = new CampusAirLight(_air);
                _rainPass = new CampusAirLight(_air, pavement: true);
                // Keep the wet-pavement pass local and material-aware rather than using a
                // full-screen glossy veil. This is tuned for the existing road height band.
                _airPass.SetAirResponse(.86f);
                _rainPass.SetPavementResponse(.72f, .78f, .92f);
                RenderPipelineManager.beginCameraRendering += BeforeCamera;
            }
            _active = this;
            ApplyQuality();
        }

        internal void SetWeatherWetness(bool enabled, float wetness)
        {
            wetness = Mathf.Clamp01(wetness);
            if (_weatherEnabled == enabled && Mathf.Abs(_weatherWetness - wetness) < .004f) return;
            _weatherEnabled = enabled;
            _weatherWetness = wetness;
            _rainPass?.SetPavementResponse(enabled ? wetness : .72f, .78f, .92f);
        }

        internal void SetWeatherHaze(float multiplier)
        {
            multiplier = Mathf.Clamp(multiplier, .78f, 1f);
            if (Mathf.Abs(_weatherHaze - multiplier) < .002f) return;
            _weatherHaze = multiplier;
            float baseEnd = _period == 2 ? 590f : _period == 1 ? 763f : 960f;
            RenderSettings.fogEndDistance = baseEnd * _weatherHaze;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _view || !High || Room != null || !isActiveAndEnabled) return;
            if (_period != 2) _data.scriptableRenderer.EnqueuePass(_airPass);
            // The time-of-day pass preserves the existing dusk/night look. A weather state
            // can additionally enable the same bounded SSR at daytime without a full-screen gloss.
            if (_period != 0 || _weatherEnabled) _data.scriptableRenderer.EnqueuePass(_rainPass);
        }

        // Reuse two sun projections across every building. Nothing is allocated per floor or frame.
        private void LateUpdate()
        {
            Vector3? bank = High && _period != 2 && Room != null ? Room.WindowBank(_view.transform.position) : null;
            for (int i = 0; i < _windowLights.Length; ++i)
            {
                Light light = _windowLights[i];
                if (!bank.HasValue)
                {
                    if (light && light.enabled) light.enabled = false;
                    continue;
                }
                if (!light)
                {
                    if (!_mullions) _mullions = WindowCookie();
                    light = _windowLights[i] = CampusGeometry.Child(transform, "Window daylight").AddComponent<Light>();
                    light.type = LightType.Spot;
                    light.range = 13.25f;
                    light.innerSpotAngle = 35f;
                    light.spotAngle = 44f;
                    light.cookie = _mullions;
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = .8f;
                    light.shadowNormalBias = .27f;
                }
                light.enabled = true;
                var direction = new Vector3(1f, _period == 0 ? -.49f : -.32f, .15f);
                light.transform.SetPositionAndRotation(bank.Value + Room.Root.forward * (i == 0 ? -2.94f : 2.94f),
                    Room.Root.rotation * Quaternion.LookRotation(direction));
                light.color = RenderSettings.sun.color;
                light.intensity = _period == 0 ? 105f : 71f;
            }
        }

        private static Texture2D WindowCookie()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                { name = "Daylight · soft window cross", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float Pane(float t, float extent) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.008f, .065f, t)) *
                Mathf.SmoothStep(1, 0, Mathf.InverseLerp(extent - .12f, extent, t));
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
            {
                float u = Mathf.Abs((x + .5f) * 2f / size - 1f), v = Mathf.Abs((y + .5f) * 2f / size - 1f);
                byte mask = (byte)(255 * Pane(u, .74f) * Pane(v, .58f));
                pixels[y * size + x] = new Color32(mask, mask, mask, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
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
                // Keep TAA conservative. The campus contains alpha-clipped foliage, animated
                // characters and screen-space wet-surface passes; a large sub-pixel jitter and a
                // high history weight make those details shimmer instead of looking sharper.
                taa.quality = TemporalAAQuality.High;
                taa.baseBlendFactor = .60f;
                taa.jitterScale = .45f;
                taa.varianceClampScale = 1.08f;
                taa.mipBias = 0f;
                taa.contrastAdaptiveSharpening = .05f;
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
            // Film grain is intentionally disabled for both tiers. Its animated noise is not a
            // substitute for real camera response and was the source of full-screen grain shimmer
            // in otherwise static shots.
            if (_grain) _grain.intensity.Override(0f);
            _finishes?.SetQuality(High);
        }

        // Tier changes never rewrite the time of day, exposure, or window lighting.
        internal void SetPeriod(int period)
        {
            _period = period;
            bool night = period == 2, dusk = period == 1;
            _grade.postExposure.Override(night ? .18f : dusk ? .04f : 0f);
            _grade.contrast.Override(night ? -1f : dusk ? 2f : 1f);
            _grade.saturation.Override(night ? -2f : dusk ? 0f : -1f);
            _bloom.threshold.Override(night ? .98f : dusk ? 1.08f : 1.2f);
            _bloom.intensity.Override(night ? .22f : dusk ? .16f : .10f);
            // Split toning and white balance follow the clock: crisp cool-warm daylight,
            // amber dusk, cool moonlit night with a touch more lens flare.
            if (_white)
            {
                _white.temperature.Override(night ? -3f : dusk ? 4f : 1f);
                _white.tint.Override(night ? 2f : dusk ? 1f : 0f);
            }
            if (_tones)
            {
                _tones.shadows.Override(night ? new Vector4(.92f, .97f, 1.08f, .03f)
                    : dusk ? new Vector4(.95f, .97f, 1.05f, .02f)
                    : new Vector4(.97f, .99f, 1.03f, .01f));
                _tones.midtones.Override(night ? new Vector4(1f, 1f, 1.01f, 0f)
                    : dusk ? new Vector4(1.01f, 1f, .99f, .005f)
                    : new Vector4(1f, 1f, 1f, 0f));
                _tones.highlights.Override(night ? new Vector4(1.02f, 1.01f, 1.05f, .02f)
                    : dusk ? new Vector4(1.04f, .99f, .95f, .02f)
                    : new Vector4(1.02f, 1.01f, .98f, .01f));
            }
            // Keep a restrained flare response without letting bright pixels pulse as a visible
            // screen-space effect. The physical lighting and bloom carry the night-time cue.
            if (_flare) _flare.intensity.Override(High ? (night ? .08f : dusk ? .05f : .03f) : 0f);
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
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            if (_air) CoreUtils.Destroy(_air);
            if (_mullions) Destroy(_mullions);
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
