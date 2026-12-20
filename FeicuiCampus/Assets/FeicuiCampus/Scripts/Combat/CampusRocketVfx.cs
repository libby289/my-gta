using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// Pooled, runtime-generated URP effects for the fictional rocket. No external assets or
    /// packages are required; materials and particle systems are built once and reused.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusRocketVfx : MonoBehaviour
    {
        private enum EffectKind { Flight, Explosion }

        private static readonly Stack<CampusRocketVfx> FlightPool = new Stack<CampusRocketVfx>(12);
        private static readonly Stack<CampusRocketVfx> ExplosionPool = new Stack<CampusRocketVfx>(12);
        private static Material additiveMaterial;
        private static Material smokeMaterial;
        private static Material ringMaterial;
        private static bool materialsReady;

        private EffectKind kind;
        private ParticleSystem sparks;
        private ParticleSystem smoke;
        private ParticleSystem embers;
        private ParticleSystem flash;
        private ParticleSystem dust;
        private ParticleSystem debris;
        private ParticleSystem shockwave;
        private LineRenderer coreTrail;
        private Light dynamicLight;
        private Transform follow;
        private Vector3 lastPosition;
        private Vector3 lastDirection = Vector3.forward;
        private Color energyColor;
        private Color smokeColor;
        private float startedAt;
        private float releaseAt;
        private bool playing;

        public bool IsPlaying => playing;
        public bool IsFlightEffect => kind == EffectKind.Flight;

        /// <summary>Prewarms both pools without spawning any gameplay projectiles.</summary>
        public static void Prewarm(int flightCount = 4, int explosionCount = 4)
        {
            for (int i = 0; i < Mathf.Max(0, flightCount); i++) FlightPool.Push(Create(EffectKind.Flight));
            for (int i = 0; i < Mathf.Max(0, explosionCount); i++) ExplosionPool.Push(Create(EffectKind.Explosion));
        }

        public static CampusRocketVfx AcquireFlight(Transform projectile, Color energy, Color smokeTint)
        {
            CampusRocketVfx fx = FlightPool.Count > 0 ? FlightPool.Pop() : Create(EffectKind.Flight);
            fx.PlayFlight(projectile, energy, smokeTint);
            return fx;
        }

        public static CampusRocketVfx PlayExplosion(Vector3 position, Vector3 normal, float scale,
            Color energy, Color smokeTint)
        {
            CampusRocketVfx fx = ExplosionPool.Count > 0 ? ExplosionPool.Pop() : Create(EffectKind.Explosion);
            fx.PlayImpact(position, normal, Mathf.Clamp(scale, .4f, 3.5f), energy, smokeTint);
            return fx;
        }

        public void PlayFlight(Transform projectile, Color energy, Color smokeTint)
        {
            kind = EffectKind.Flight;
            follow = projectile;
            energyColor = energy;
            smokeColor = smokeTint;
            lastPosition = projectile != null ? projectile.position : transform.position;
            lastDirection = projectile != null ? projectile.forward : Vector3.forward;
            transform.SetPositionAndRotation(lastPosition, Quaternion.LookRotation(lastDirection, Vector3.up));
            transform.localScale = Vector3.one;
            SetParticleTint(energyColor, smokeColor);
            ConfigureFlightParticles();
            playing = true;
            startedAt = Time.time;
            releaseAt = float.PositiveInfinity;
            gameObject.SetActive(true);
        }

        /// <summary>Updates a pooled flight effect; callers may pass a fixed-step delta.</summary>
        public void SetFlightState(Vector3 position, Vector3 direction, float deltaTime)
        {
            if (!playing || kind != EffectKind.Flight) return;
            Vector3 move = position - lastPosition;
            Vector3 axis = direction.sqrMagnitude > .001f ? direction.normalized : lastDirection;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(axis, Vector3.up));
            coreTrail.SetPosition(0, -axis * .45f);
            coreTrail.SetPosition(1, Vector3.zero);

            float distance = move.magnitude;
            int puffs = Mathf.Clamp(Mathf.CeilToInt(distance * 4.5f), 1, 4);
            for (int i = 0; i < puffs; i++)
            {
                float t = puffs == 1 ? 1f : (float)i / (puffs - 1);
                Vector3 point = Vector3.Lerp(lastPosition, position, t) - axis * (.08f + .22f * t);
                Emit(smoke, point, -axis * (.35f + .2f * t) + Vector3.up * .08f,
                    .10f + .08f * t, .44f + .12f * t, smokeColor);
                Emit(embers, point, -axis * .8f + Vector3.up * .15f,
                    .035f, .16f, energyColor);
            }

            dynamicLight.intensity = Mathf.Lerp(.35f, 1.15f, .5f + .5f * Mathf.Sin(Time.time * 38f));
            dynamicLight.range = .9f;
            lastPosition = position;
            lastDirection = axis;
        }

        public void PlayImpact(Vector3 position, Vector3 normal, float scale,
            Color energy, Color smokeTint)
        {
            kind = EffectKind.Explosion;
            follow = null;
            energyColor = energy;
            smokeColor = smokeTint;
            Vector3 n = normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(n, Mathf.Abs(n.y) < .95f ? Vector3.up : Vector3.right));
            transform.localScale = Vector3.one;
            SetParticleTint(energyColor, smokeColor);
            ConfigureExplosionParticles(scale, n);
            startedAt = Time.time;
            releaseAt = Time.time + 2.35f;
            playing = true;
            gameObject.SetActive(true);
        }

        public void Release()
        {
            if (!playing && !gameObject.activeSelf) return;
            playing = false;
            follow = null;
            if (sparks != null) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (embers != null) embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (flash != null) flash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (debris != null) debris.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (shockwave != null) shockwave.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (dynamicLight != null) dynamicLight.enabled = false;
            gameObject.SetActive(false);
            if (kind == EffectKind.Flight) FlightPool.Push(this);
            else ExplosionPool.Push(this);
        }

        private void Update()
        {
            if (!playing) return;
            if (kind == EffectKind.Flight)
            {
                if (follow == null)
                {
                    Release();
                    return;
                }
                Vector3 move = follow.position - lastPosition;
                SetFlightState(follow.position, move.sqrMagnitude > .001f ? move.normalized : follow.forward, Time.deltaTime);
                return;
            }

            float remaining = Mathf.Max(0f, releaseAt - Time.time);
            if (dynamicLight != null)
            {
                dynamicLight.intensity = Mathf.Lerp(0f, 7.5f, Mathf.Clamp01(remaining * 4.2f)) *
                    (.76f + .24f * Mathf.Sin(Time.time * 67f));
                dynamicLight.range = Mathf.Lerp(.4f, 8.5f, Mathf.Clamp01(remaining * 1.7f));
            }
            if (Time.time >= releaseAt) Release();
        }

        private static CampusRocketVfx Create(EffectKind effectKind)
        {
            EnsureMaterials();
            GameObject root = new GameObject(effectKind == EffectKind.Flight ?
                "Campus Rocket Flight VFX (Pooled)" : "Campus Rocket Explosion VFX (Pooled)");
            root.hideFlags = HideFlags.DontSave;
            CampusRocketVfx fx = root.AddComponent<CampusRocketVfx>();
            fx.kind = effectKind;
            fx.Build(effectKind);
            root.SetActive(false);
            return fx;
        }

        private void Build(EffectKind effectKind)
        {
            if (effectKind == EffectKind.Flight)
            {
                smoke = MakeParticle("Trail Smoke", smokeMaterial, 256, ParticleSystemRenderMode.Billboard);
                embers = MakeParticle("Trail Embers", additiveMaterial, 128, ParticleSystemRenderMode.Billboard);
                sparks = MakeParticle("Trail Sparks", additiveMaterial, 64, ParticleSystemRenderMode.Billboard);
                coreTrail = gameObject.AddComponent<LineRenderer>();
                coreTrail.useWorldSpace = false;
                coreTrail.positionCount = 2;
                coreTrail.startWidth = .085f;
                coreTrail.endWidth = .015f;
                coreTrail.material = additiveMaterial;
                coreTrail.startColor = new Color(1f, .56f, .18f, .95f);
                coreTrail.endColor = new Color(1f, .12f, .02f, 0f);
                dynamicLight = gameObject.AddComponent<Light>();
                dynamicLight.type = LightType.Point;
                dynamicLight.color = new Color(1f, .23f, .07f);
                dynamicLight.shadows = LightShadows.None;
                dynamicLight.enabled = false;
                return;
            }

            flash = MakeParticle("Explosion Flash", additiveMaterial, 16, ParticleSystemRenderMode.Billboard);
            sparks = MakeParticle("Explosion Sparks", additiveMaterial, 192, ParticleSystemRenderMode.Billboard);
            debris = MakeParticle("Building Debris", smokeMaterial, 128, ParticleSystemRenderMode.Billboard);
            dust = MakeParticle("Dust Cloud", smokeMaterial, 256, ParticleSystemRenderMode.Billboard);
            shockwave = MakeParticle("Shockwave Ring", ringMaterial, 4, ParticleSystemRenderMode.Billboard);
            dynamicLight = gameObject.AddComponent<Light>();
            dynamicLight.type = LightType.Point;
            dynamicLight.color = new Color(1f, .28f, .08f);
            dynamicLight.shadows = LightShadows.None;
            dynamicLight.enabled = false;
        }

        private void ConfigureFlightParticles()
        {
            SetEmission(smoke, false);
            SetEmission(embers, false);
            SetEmission(sparks, false);
            sparks.Clear(true);
            smoke.Clear(true);
            embers.Clear(true);
            dynamicLight.enabled = true;
            coreTrail.enabled = true;
            coreTrail.startWidth = .085f;
            coreTrail.endWidth = .012f;
        }

        private void ConfigureExplosionParticles(float scale, Vector3 normal)
        {
            StopAndClear(flash);
            StopAndClear(sparks);
            StopAndClear(debris);
            StopAndClear(dust);
            StopAndClear(shockwave);
            dynamicLight.enabled = true;
            if (coreTrail != null) coreTrail.enabled = false;

            Emit(flash, Vector3.zero, Vector3.zero, .95f * scale, .16f, Color.white);
            Emit(shockwave, normal * .03f, normal * (1.8f * scale), .4f * scale, .42f, new Color(1f, .44f, .15f, .8f));
            Emit(dust, normal * .08f, normal * (.8f * scale), 1.2f * scale, 1.45f, smokeColor);
            Emit(dust, normal * .16f, normal * (.4f * scale), .75f * scale, 1.9f, new Color(.3f, .28f, .25f, .75f));

            int count = Mathf.Clamp(Mathf.RoundToInt(30f * scale), 24, 72);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f;
                float radial = .24f + .76f * ((i % 7) / 6f);
                Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < .92f ? Vector3.up : Vector3.right).normalized;
                Vector3 bitangent = Vector3.Cross(normal, tangent);
                Vector3 radialDirection = (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * radial;
                Vector3 velocity = (normal * (.55f + (i % 5) * .13f) + radialDirection) * (2.1f * scale);
                Emit(sparks, normal * .08f, velocity, .035f + (i % 3) * .018f, .28f + (i % 5) * .055f, energyColor);
                Emit(debris, normal * .1f, velocity * (.55f + (i % 4) * .08f), .065f + (i % 4) * .025f,
                    .8f + (i % 4) * .15f, new Color(.24f, .23f, .21f, 1f));
            }
            dynamicLight.intensity = 7.5f * scale;
            dynamicLight.range = 8.5f * scale;
            dynamicLight.enabled = true;
        }

        private ParticleSystem MakeParticle(string name, Material material, int max, ParticleSystemRenderMode renderMode)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(transform, false);
            ParticleSystem system = child.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = .1f;
            main.startColor = Color.white;
            main.gravityModifier = 0f;
            main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = renderMode;
            renderer.material = material;
            renderer.alignment = ParticleSystemRenderSpace.View;
            return system;
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity,
            float size, float lifetime, Color color)
        {
            if (system == null) return;
            if (!system.isPlaying) system.Play(false);
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime,
                startColor = color,
                rotation = 0f,
                angularVelocity = 0f
            };
            system.Emit(emit, 1);
        }

        private static void SetEmission(ParticleSystem system, bool enabled)
        {
            if (system == null) return;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = enabled;
        }

        private static void StopAndClear(ParticleSystem system)
        {
            if (system == null) return;
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.Clear(true);
        }

        private void SetParticleTint(Color energy, Color smokeTint)
        {
            if (sparks != null)
            {
                ParticleSystem.MainModule main = sparks.main;
                main.startColor = energy;
            }
            if (embers != null)
            {
                ParticleSystem.MainModule main = embers.main;
                main.startColor = energy;
            }
            if (flash != null)
            {
                ParticleSystem.MainModule main = flash.main;
                main.startColor = Color.white;
            }
            if (smoke != null)
            {
                ParticleSystem.MainModule main = smoke.main;
                main.startColor = smokeTint;
            }
            if (dust != null)
            {
                ParticleSystem.MainModule main = dust.main;
                main.startColor = smokeTint;
            }
        }

        private static void EnsureMaterials()
        {
            if (materialsReady) return;
            additiveMaterial = MakeParticleMaterial("Rocket VFX Additive", new Color(1f, .35f, .08f, 1f), true);
            smokeMaterial = MakeParticleMaterial("Rocket VFX Smoke", new Color(.22f, .2f, .18f, .86f), false);
            ringMaterial = MakeParticleMaterial("Rocket VFX Shockwave", new Color(1f, .48f, .18f, .75f), true);
            materialsReady = true;
        }

        private static Material MakeParticleMaterial(string name, Color color, bool additive)
        {
            // Runtime-generated materials must survive player shader stripping. Prefer a
            // Resources material whose shader is serialized into the build, then fall back
            // through Shader.Find only for editor/dev environments. Never pass a null shader
            // to Material's constructor (that used to abort the player during startup).
            Material template = Resources.Load<Material>(additive ? "FeicuiLitEmissive" : "FeicuiLit");
            Material material = template != null && template.shader != null
                ? new Material(template)
                : CreateShaderFallback(name);
            if (material == null)
            {
                Debug.LogWarning("Campus rocket VFX material could not find a supported shader: " + name);
                return null;
            }

            material.name = name;
            material.hideFlags = HideFlags.DontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor") && additive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 4.5f);
            }
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", additive ? 1f : 0f);
            if (material.HasProperty("_SrcBlend")) material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return material;
        }

        private static Material CreateShaderFallback(string name)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                Shader.Find("Universal Render Pipeline/Unlit") ??
                Shader.Find("Particles/Standard Unlit") ??
                Shader.Find("Sprites/Default") ??
                Shader.Find("Unlit/Color") ??
                Shader.Find("Hidden/InternalErrorShader");
            return shader != null ? new Material(shader) : null;
        }
    }
}


