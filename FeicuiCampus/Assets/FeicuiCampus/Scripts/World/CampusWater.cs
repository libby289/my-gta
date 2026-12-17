using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    public sealed class CampusWater : MonoBehaviour
    {
        // Keep in sync with the fixed arrays in LakeWater.shader. Old events are overwritten on overflow.
        private const int RippleCapacity = 32;
        private static readonly int RippleCount = Shader.PropertyToID("_LakeRippleCount");
        private static readonly int RippleBounds = Shader.PropertyToID("_LakeRippleBounds");
        private static readonly int RippleOriginAge = Shader.PropertyToID("_LakeRippleOriginAge");
        private static readonly int RippleHeading = Shader.PropertyToID("_LakeRippleHeading");
        private static readonly Color32 SprayPale = new Color32(193, 220, 220, 220);
        private static readonly Color32 SprayTeal = new Color32(116, 169, 174, 185);
        private static CampusWater _active;

        private enum RippleKind { Entry, Stroke, Swan }

        private struct Ripple
        {
            internal Vector2 Origin, Heading;
            internal float Start, Life, Strength, Reach;
            internal RippleKind Kind;
        }

        private readonly Ripple[] _ripples = new Ripple[RippleCapacity];
        private readonly Vector4[] _originAge = new Vector4[RippleCapacity];
        private readonly Vector4[] _headings = new Vector4[RippleCapacity];
        private readonly System.Random _random = new System.Random(2719);
        private Material _surface, _sprayMaterial;
        private ParticleSystem _spray;
        private int _nextRipple, _publishedCount;

        public static void Build(Transform waterParent, CampusMaterials materials)
        {
            if (!waterParent || materials == null || waterParent.GetComponentInChildren<CampusWater>(true)) return;

            var lake = CampusGeometry.Child(waterParent, "Liren Lake · surface effects").AddComponent<CampusWater>();
            lake.gameObject.layer = 4;
            if (materials.Water && materials.Water.HasProperty(RippleCount))
            {
                lake._surface = materials.Water;
                lake._surface.SetFloat(RippleCount, 0);
                lake.BuildSpray();
            }
            CampusSwans.Build(lake.transform, materials, lake);
        }

        // Strength is normalized. The centre may be on the bank lip; the water mesh clips the rings.
        internal static void Splash(Vector3 world, Vector3 direction, float strength)
        {
            if (!_active || !_active._surface || !(strength > 0) || !(CampusLayout.LakeDistance(world) <= .65f)) return;

            strength = Mathf.Clamp01(strength);
            Vector2 heading = Horizontal(direction);
            _active.AddRipple(world, heading, RippleKind.Entry, strength, 1.45f, 4.4f);
            _active.EmitSpray(world, heading, strength, Mathf.RoundToInt(Mathf.Lerp(8, 27, strength)), true);
        }

        internal static void Stroke(Vector3 world, Vector3 direction)
        {
            if (!_active || !_active._surface || !(CampusLayout.LakeDistance(world) < 0)) return;

            Vector2 heading = Horizontal(direction);
            _active.AddRipple(world, heading, RippleKind.Stroke, .86f, 1.48f, 4.5f);
            _active.EmitSpray(world, heading, .32f, 4, false);
        }

        internal void SwanWake(Vector3 world, Vector3 direction)
        {
            if (_surface) AddRipple(world, Horizontal(direction), RippleKind.Swan, .60f, 1.72f, 3.2f);
        }

        private static Vector2 Horizontal(Vector3 direction)
        {
            var heading = new Vector2(direction.x, direction.z);
            return heading.sqrMagnitude > .0001f ? heading.normalized : Vector2.up;
        }

        private void OnEnable()
        {
            _active = this;
            if (_spray) _spray.Play(false);
        }

        private void OnDisable()
        {
            if (_active == this) _active = null;
            if (_surface) _surface.SetFloat(RippleCount, 0);
            if (_spray) _spray.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            Array.Clear(_ripples, 0, _ripples.Length);
            _nextRipple = _publishedCount = 0;
        }

        private void OnDestroy()
        {
            if (_sprayMaterial) Destroy(_sprayMaterial);
        }

        private void AddRipple(Vector3 world, Vector2 heading, RippleKind kind, float strength, float life, float reach)
        {
            _ripples[_nextRipple] = new Ripple
            {
                Origin = new Vector2(world.x, world.z), Heading = heading, Start = Time.time,
                Life = life, Strength = strength, Reach = reach, Kind = kind
            };
            _nextRipple = (_nextRipple + 1) % RippleCapacity;
        }

        private void LateUpdate()
        {
            if (!_surface) return;

            float now = Time.time;
            int count = 0;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < RippleCapacity; i++)
            {
                Ripple ripple = _ripples[i];
                float elapsed = now - ripple.Start;
                if (elapsed >= ripple.Life) continue;

                Vector2 padding = Vector2.one * ripple.Reach;
                min = Vector2.Min(min, ripple.Origin - padding);
                max = Vector2.Max(max, ripple.Origin + padding);
                _originAge[count] = new Vector4(ripple.Origin.x, ripple.Origin.y, elapsed / ripple.Life, ripple.Strength);
                _headings[count] = new Vector4(ripple.Heading.x, ripple.Heading.y, (int)ripple.Kind, ripple.Reach * ripple.Reach);
                ++count;
            }

            if (count > 0)
            {
                _surface.SetVectorArray(RippleOriginAge, _originAge);
                _surface.SetVectorArray(RippleHeading, _headings);
                _surface.SetVector(RippleBounds, new Vector4(min.x, min.y, max.x, max.y));
            }
            if (count != _publishedCount) _surface.SetFloat(RippleCount, count);
            _publishedCount = count;
        }

        private void BuildSpray()
        {
            _sprayMaterial = new Material(_surface.shader) { name = "Liren Lake · spray", renderQueue = (int)RenderQueue.Transparent };
            _sprayMaterial.SetOverrideTag("RenderType", "Transparent");
            _sprayMaterial.SetFloat("_LakeSpray", 1);
            _sprayMaterial.SetFloat("_LakeSrcBlend", (int)BlendMode.SrcAlpha);
            _sprayMaterial.SetFloat("_LakeDstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _sprayMaterial.SetFloat("_LakeZWrite", 0);

            var emitter = CampusGeometry.Child(transform, "Pooled lake droplets");
            emitter.layer = gameObject.layer;
            _spray = emitter.AddComponent<ParticleSystem>();
            _spray.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _spray.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.gravityModifier = .9f;
            main.maxParticles = 160;

            var automaticEmission = _spray.emission;
            automaticEmission.enabled = false;
            var shape = _spray.shape;
            shape.enabled = false;

            var size = _spray.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
                new Keyframe(0, .8f), new Keyframe(.18f, 1), new Keyframe(.55f, .74f), new Keyframe(1, 0)));

            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _sprayMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.45f;
            renderer.velocityScale = .12f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (isActiveAndEnabled) _spray.Play(false);
        }

        private void EmitSpray(Vector3 world, Vector2 heading, float strength, int count, bool impact)
        {
            if (!_spray) return;

            world.y = CampusLayout.WaterHeight + .035f;
            var forward = new Vector3(heading.x, 0, heading.y);
            for (int i = 0; i < count; ++i)
            {
                float angle = Random01() * 2f * Mathf.PI;
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float up = impact ? Mathf.Lerp(1.15f, 3.9f, Random01()) * Mathf.Lerp(.66f, 1.1f, strength)
                    : Mathf.Lerp(.75f, 1.4f, Random01());
                var drop = new ParticleSystem.EmitParams
                {
                    position = world + radial * (impact ? .16f : .22f) + forward * .12f,
                    velocity = radial * Mathf.Lerp(.45f, impact ? 2.8f : 1.3f, Random01()) + forward * (.5f + strength)
                        + Vector3.up * up,
                    startLifetime = Mathf.Min(.82f, .11f + up * .188f),
                    startSize = Mathf.Lerp(.045f, impact ? .14f : .085f, Random01()) * Mathf.Lerp(.72f, 1.1f, strength),
                    startColor = Color32.Lerp(SprayTeal, SprayPale, Random01())
                };
                _spray.Emit(drop, 1);
            }
        }

        private float Random01() => (float)_random.NextDouble();
    }
}
