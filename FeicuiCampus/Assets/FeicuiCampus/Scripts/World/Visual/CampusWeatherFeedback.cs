using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // A visual-only weather layer. It deliberately owns no gameplay state, colliders,
    // input bindings or simulation forces; the command-line switch makes QA deterministic.
    internal enum CampusWeatherState
    {
        Clear,
        AfterRain,
        Rain
    }

    [DefaultExecutionOrder(330)]
    [DisallowMultipleComponent]
    internal sealed class CampusWeatherFeedback : MonoBehaviour
    {
        private Camera _camera;
        private CampusRuntimeVisualQuality _quality;
        private ParticleSystem _rain;
        private ParticleSystemRenderer _rainRenderer;
        private Material _rainMaterial;
        private CampusWeatherState _state;
        private bool _indoors;
        private float _afterRainWetness;
        private float _lastRate = -1f;
        private bool _lastVisible;

        internal CampusWeatherState State => _state;
        internal static string StateName(CampusWeatherState state) => state switch
        {
            CampusWeatherState.Rain => "rain",
            CampusWeatherState.AfterRain => "after-rain",
            _ => "clear"
        };

        internal static CampusWeatherFeedback Create(Transform parent, Camera camera, CampusLighting lighting)
        {
            var weather = parent.gameObject.AddComponent<CampusWeatherFeedback>();
            weather.Initialize(camera, lighting);
            return weather;
        }

        internal void SetInterior(bool inside)
        {
            _indoors = inside;
            UpdateVisibility(force: true);
        }

        private void Initialize(Camera camera, CampusLighting lighting)
        {
            _camera = camera;
            _quality = lighting.Quality;
            _state = ParseState();
            _afterRainWetness = _state == CampusWeatherState.AfterRain ? .72f : 0f;
            if (_state == CampusWeatherState.Rain)
                CreateRain();
            ApplyWeatherParameters();
            Debug.Log($"Campus weather | state={StateName(_state)} | dynamicRain={_rain != null} | " +
                $"quality={(CampusRuntimeVisualQuality.High ? "high" : "balanced")}");
        }

        private void Update()
        {
            if (!_quality || !_camera) return;
            if (_state == CampusWeatherState.AfterRain && _afterRainWetness > .30f)
                _afterRainWetness = Mathf.MoveTowards(_afterRainWetness, .30f, Time.unscaledDeltaTime * .0035f);
            ApplyWeatherParameters();
            UpdateVisibility(force: false);
        }

        private void ApplyWeatherParameters()
        {
            if (!_quality) return;
            bool active = _state != CampusWeatherState.Clear;
            float wetness = _state switch
            {
                CampusWeatherState.Rain => .88f,
                CampusWeatherState.AfterRain => _afterRainWetness,
                _ => 0f
            };
            _quality.SetWeatherWetness(active, wetness);
            _quality.SetWeatherHaze(_state == CampusWeatherState.Rain ? .88f :
                _state == CampusWeatherState.AfterRain ? .96f : 1f);
        }

        private void UpdateVisibility(bool force)
        {
            if (!_rain || !_camera) return;
            bool visible = _state == CampusWeatherState.Rain && !_indoors;
            float rate = visible ? (CampusRuntimeVisualQuality.High ? 250f : 96f) : 0f;
            if (force || Mathf.Abs(rate - _lastRate) > .5f)
            {
                var emission = _rain.emission;
                emission.rateOverTime = rate;
                _lastRate = rate;
            }
            if (force || visible != _lastVisible)
            {
                if (visible)
                {
                    if (!_rain.isPlaying) _rain.Play(true);
                }
                else if (_rain.isPlaying)
                    _rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _lastVisible = visible;
            }
            if (visible)
                _rain.transform.SetPositionAndRotation(_camera.transform.position + Vector3.up * 11f,
                    Quaternion.identity);
        }

        private void CreateRain()
        {
            var host = new GameObject("Campus · rain streaks");
            host.transform.SetParent(transform, false);
            _rain = host.AddComponent<ParticleSystem>();
            var main = _rain.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 520;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.62f, 1.02f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.012f, .024f);
            main.startColor = new Color(0.72f, .84f, 1f, .28f);
            main.gravityModifier = 0f;

            var emission = _rain.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = _rain.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, .08f, 30f);

            var velocity = _rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(1.15f);
            velocity.y = new ParticleSystem.MinMaxCurve(-22f);
            velocity.z = new ParticleSystem.MinMaxCurve(.55f);

            var color = _rain.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(.72f, .84f, 1f), 0f),
                    new GradientColorKey(new Color(.82f, .90f, 1f), .72f),
                    new GradientColorKey(new Color(.82f, .90f, 1f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(.28f, .08f),
                    new GradientAlphaKey(.18f, .78f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = gradient;

            _rainRenderer = _rain.GetComponent<ParticleSystemRenderer>();
            _rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            _rainRenderer.lengthScale = 2.4f;
            _rainRenderer.velocityScale = .055f;
            _rainRenderer.cameraVelocityScale = 0f;
            _rainMaterial = MakeMaterial("Campus · rain material", new Color(.70f, .84f, 1f, .40f));
            if (!_rainMaterial)
            {
                Destroy(host);
                _rain = null;
                Debug.LogWarning("Campus weather: particle shader unavailable; rain streaks disabled.");
                return;
            }
            _rainRenderer.sharedMaterial = _rainMaterial;
        }

        private static Material MakeMaterial(string name, Color color)
        {
            Material template = Resources.Load<Material>("FeicuiLitEmissive") ??
                Resources.Load<Material>("FeicuiLit");
            Shader shader = template && template.shader ? template.shader :
                (Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                 Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default"));
            if (!shader) return null;
            var material = template && template.shader == shader ? new Material(template) : new Material(shader);
            material.name = name;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private static CampusWeatherState ParseState()
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                const string prefix = "-feicui-weather=";
                if (!arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string value = arg.Substring(prefix.Length).Trim().ToLowerInvariant();
                return value switch
                {
                    "rain" or "rainy" => CampusWeatherState.Rain,
                    "after-rain" or "after_rain" or "afterrain" => CampusWeatherState.AfterRain,
                    _ => CampusWeatherState.Clear
                };
            }
            return CampusWeatherState.Clear;
        }

        private void OnDestroy()
        {
            if (_rainMaterial) Destroy(_rainMaterial);
        }
    }
}


