using System.Collections.Generic;
using UnityEngine;
using Shape = FeicuiCampus.Combat.RocketFXBatch.Shape;

namespace FeicuiCampus.Combat
{
    /// <summary>Visuals only. World-space launch, flight and contact effects share one bounded idle pool.</summary>
    [DisallowMultipleComponent]
    public sealed class CampusRocketVfx : MonoBehaviour
    {
        private enum EffectKind { Flight, Explosion, Launch }

        private struct WakePoint
        {
            public Vector3 position;
            public float born;
            public int index;
        }

        private const int SpareLimit = 24;
        private const float TailInset = .32f;
        private const float Spacing = .68f;
        private const float WakeLife = .84f;
        private const float ImpactLife = 2.65f;
        private const float LaunchLife = .69f;
        private const float GoldenAngle = 2.399963f;
        private static readonly List<CampusRocketVfx> Idle = new(SpareLimit);
        private static readonly Color Honey = new(1f, .74f, .32f);
        private static readonly Color Chalk = new(.79f, .78f, .74f);
        private static readonly Color Loam = new(.65f, .55f, .44f);
        private static int instances;

        private readonly WakePoint[] path = new WakePoint[96];
        private RocketFXBatch batch;
        private Light pulse;
        private EffectKind kind;
        private Transform follow;
        private Color energyColor, smokeColor;
        private Vector3 origin, axis, right, up;
        private float startedAt, seed, scale, nozzleOffset, rearDistance;
        private int first, count, sampleIndex, manualFrame, drawnFrame;
        private float untilNext, travelled;
        private bool playing, draining;

        public bool IsPlaying => playing;
        public bool IsFlightEffect => kind == EffectKind.Flight;

        /// <summary>Ensure capacity, including one launch pulse. Safe to call again for another controller.</summary>
        public static void Prewarm(int flightCount = 4, int explosionCount = 4)
        {
            int target = Mathf.Min(SpareLimit, Mathf.Clamp(flightCount, 0, SpareLimit) +
                Mathf.Clamp(explosionCount, 0, SpareLimit) + (flightCount > 0 ? 1 : 0));
            while (instances < target) Create().Park();
        }

        public static CampusRocketVfx AcquireFlight(Transform projectile, Color energy, Color smokeTint)
            => AcquireFlight(projectile, energy, smokeTint, TailInset);

        /// <summary>Offset is the distance behind the projectile pivot in world metres. Use zero for a nozzle socket.</summary>
        public static CampusRocketVfx AcquireFlight(Transform projectile, Color energy, Color smokeTint, float nozzleOffset)
        {
            CampusRocketVfx fx = Take();
            fx.StartFlight(projectile, energy, smokeTint, nozzleOffset);
            return fx;
        }

        public static CampusRocketVfx PlayExplosion(Vector3 position, Vector3 normal, float scale,
            Color energy, Color smokeTint)
        {
            CampusRocketVfx fx = Take();
            fx.PlayImpact(position, normal, scale, energy, smokeTint);
            return fx;
        }

        /// <summary>For a standalone muzzle, omit rearDistance to suppress the behind-shoulder vent.</summary>
        public static CampusRocketVfx PlayLaunch(Vector3 muzzle, Vector3 direction, Color energy,
            Color smokeTint, float rearDistance = 0f)
        {
            CampusRocketVfx fx = Take();
            fx.Begin(EffectKind.Launch, muzzle, direction, energy, smokeTint);
            fx.rearDistance = Mathf.Max(0f, rearDistance);
            fx.Draw();
            return fx;
        }

        public void PlayFlight(Transform projectile, Color energy, Color smokeTint)
            => StartFlight(projectile, energy, smokeTint, TailInset);

        private void StartFlight(Transform projectile, Color energy, Color smokeTint, float inset)
        {
            nozzleOffset = Mathf.Max(0f, inset);
            Vector3 forward = projectile ? projectile.forward : Vector3.forward;
            Vector3 pivot = projectile ? projectile.position : transform.position;
            Begin(EffectKind.Flight, pivot - forward * nozzleOffset, forward, energy, smokeTint);
            follow = projectile;
            Draw();
        }

        /// <summary>Optional explicit stepping. LateUpdate follows the transform only if not already stepped.</summary>
        public void SetFlightState(Vector3 position, Vector3 direction, float deltaTime)
        {
            if (!playing || kind != EffectKind.Flight) return;
            manualFrame = Time.frameCount;
            if (direction.sqrMagnitude > .00001f) axis = direction.normalized;
            Vector3 nozzle = position - axis * nozzleOffset;
            float distance = Vector3.Distance(nozzle, origin);
            if (distance < .0001f) return;

            // Arc-length sampling, including leftover distance. Never bridge a teleport or a pool reset.
            if (distance > Mathf.Max(12f, Mathf.Min(deltaTime, .16f) * 180f))
                ClearPath();
            else
            {
                float now = Time.time;
                while (untilNext <= distance)
                {
                    if (count == path.Length) DropOldest();
                    float t = untilNext / distance;
                    path[(first + count) % path.Length] = new WakePoint
                    {
                        position = Vector3.Lerp(origin, nozzle, t),
                        born = now - Mathf.Clamp(deltaTime, 0f, .25f) * (1f - t),
                        index = sampleIndex++
                    };
                    count++;
                    untilNext += Spacing;
                }
                untilNext -= distance;
                travelled += distance;
            }
            origin = nozzle;
            drawnFrame = -1;
        }

        public void PlayImpact(Vector3 position, Vector3 normal, float scale, Color energy, Color smokeTint)
        {
            Begin(EffectKind.Explosion, position, normal, energy, smokeTint);
            this.scale = Mathf.Clamp(scale, .4f, 3.5f);
            Draw();
        }

        /// <summary>Detach immediately. Existing wake samples dissipate in place before the host is recycled.</summary>
        public void Release()
        {
            if (!playing) return;
            if (kind == EffectKind.Flight && manualFrame != Time.frameCount &&
                follow && follow.gameObject.activeInHierarchy)
            {
                // A sweep can hit between the previous frame and the next explicit flight step.
                SetFlightState(follow.position, axis, Time.deltaTime);
            }
            follow = null;
            playing = false;
            pulse.enabled = false;
            draining = kind == EffectKind.Flight && count != 0;
            if (draining) Draw();
            else Park();
        }

        private static CampusRocketVfx Create()
        {
            // Keep hosts scene-owned so unloading the scene releases the pool and shared render data.
            var root = new GameObject("Campus Rocket FX · pooled");
            CampusRocketVfx fx = root.AddComponent<CampusRocketVfx>();
            fx.Build();
            return fx;
        }

        private static CampusRocketVfx Take()
        {
            while (Idle.Count != 0)
            {
                int last = Idle.Count - 1;
                CampusRocketVfx fx = Idle[last];
                Idle.RemoveAt(last);
                if (fx) return fx;
            }
            return Create();
        }

        private void Build()
        {
            batch = new RocketFXBatch(gameObject);
            pulse = gameObject.AddComponent<Light>();
            pulse.enabled = false;
            pulse.type = LightType.Point;
            pulse.shadows = LightShadows.None;
            instances++;
        }

        private void Begin(EffectKind effect, Vector3 position, Vector3 direction, Color energy, Color smokeTint)
        {
            if (batch == null) Build();
            if (!gameObject.activeSelf) Idle.Remove(this); // also allow explicitly restarting a returned instance
            kind = effect;
            follow = null;
            playing = true;
            draining = false;
            startedAt = Time.time;
            manualFrame = drawnFrame = -1;
            seed = Mathf.Repeat(seed + .381966f + startedAt * .13f, 1f);
            ClearPath();
            origin = position;
            axis = direction.sqrMagnitude > .00001f ? direction.normalized : Vector3.up;
            right = Vector3.Cross(Mathf.Abs(axis.y) < .95f ? Vector3.up : Vector3.forward, axis).normalized;
            up = Vector3.Cross(axis, right);
            energyColor = energy;
            smokeColor = smokeTint;
            pulse.color = Color.Lerp(energy, Honey, .38f);
            transform.SetPositionAndRotation(position, Quaternion.identity);
            transform.localScale = Vector3.one;
            gameObject.SetActive(true);
        }

        private void ClearPath()
        {
            first = count = sampleIndex = 0;
            travelled = 0f;
            untilNext = 1.1f;
        }

        private void DropOldest()
        {
            first = (first + 1) % path.Length;
            count--;
        }

        private void Park()
        {
            playing = draining = false;
            follow = null;
            pulse.enabled = false;
            gameObject.SetActive(false);
            if (Idle.Count < SpareLimit) Idle.Add(this);
            else Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (batch == null) return;
            Idle.Remove(this);
            batch.Dispose();
            instances--;
        }

        private void LateUpdate()
        {
            if (!playing && !draining) return;
            if (playing && kind == EffectKind.Flight && manualFrame != Time.frameCount)
            {
                if (!follow || !follow.gameObject.activeInHierarchy)
                {
                    Release();
                    return;
                }
                SetFlightState(follow.position, follow.forward, Time.deltaTime);
            }
            if (drawnFrame != Time.frameCount) Draw();
        }

        private void Draw()
        {
            drawnFrame = Time.frameCount;
            float t = Time.time - startedAt;
            if (kind == EffectKind.Flight)
            {
                while (count != 0 && Time.time - path[first].born >= WakeLife) DropOldest();
                if (draining && count == 0) { Park(); return; }
            }
            else if (t >= (kind == EffectKind.Explosion ? ImpactLife : LaunchLife)) { Park(); return; }

            Vector3 pivot = origin;
            if (kind == EffectKind.Explosion) pivot += axis * (.48f * scale);
            transform.position = pivot;
            batch.Begin(pivot);
            if (kind == EffectKind.Flight) DrawFlight(t);
            else if (kind == EffectKind.Launch) DrawLaunch(t);
            else DrawExplosion(t);
            batch.End();
        }

        private void LightPulse(float power, float range)
        {
            bool lit = power > .02f;
            if (pulse.enabled != lit) pulse.enabled = lit;
            if (!lit) return;
            pulse.intensity = power * (1f + .055f * Mathf.Sin(Time.time * 43f + seed * 6.28f));
            pulse.range = range;
        }

        private static Color Opacity(Color c, float opacity)
        {
            c.a *= Mathf.Clamp01(opacity);
            return c;
        }

        private static float Fade(float t) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        private static float Expand(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
        private float Phase(int i) => Mathf.Repeat(seed + i * .618034f, 1f);
        private Vector3 Radial(float angle) => right * Mathf.Cos(angle) + up * Mathf.Sin(angle);

        private void DrawFlight(float t)
        {
            Vector3 last = default;
            float lastWidth = 0f;
            float now = Time.time;
            Color vapour = Color.Lerp(smokeColor, Chalk, .58f);
            for (int i = 0; i < count; i++)
            {
                WakePoint point = path[(first + i) % path.Length];
                float age = Mathf.Clamp01((now - point.born) / WakeLife);
                float phase = point.index * .53f + seed * 6f;
                Vector3 curl = new Vector3(Mathf.Cos(phase), Mathf.Sin(phase), Mathf.Sin(phase * .58f));
                Vector3 p = point.position + age * (.16f * curl + Vector3.up * (.1f + .56f * age));
                float width = .092f + age * (.42f + .08f * Mathf.Sin(phase));
                float fade = Fade(age);
                Color tint = Color.Lerp(vapour, smokeColor, .44f * age);
                if (i != 0)
                {
                    batch.Strip(Shape.Wake, last, p, lastWidth, width, age, Opacity(tint, .78f * fade),
                        (point.index - 1) * .093f, point.index * .093f);
                }
                if ((point.index & 1) == 0)
                    batch.Puff(Shape.Smoke, p + curl * (.36f * width), width * 1.82f, age,
                        Phase(point.index), Opacity(tint, .32f * fade));
                if (age < .18f && point.index % 3 == 0)
                {
                    Vector3 cinder = p + curl * (age * 2.4f);
                    batch.Strip(Shape.Spark, cinder - axis * .23f, cinder, .003f, .019f, age,
                        Opacity(energyColor, Fade(age / .18f)));
                }
                last = p;
                lastWidth = width;
            }
            if (draining) return;

            // Two moving flame skins read in profile; the small hot disc survives an axial chase camera.
            float beat = .5f + .32f * Mathf.Sin(t * 61f) + .18f * Mathf.Sin(t * 103f);
            float length = Mathf.Min(.36f + travelled, 1.24f + .42f * beat);
            Vector3 tip = origin - axis * length;
            batch.Strip(Shape.Jet, origin, tip, .165f, .052f, t, Opacity(energyColor, .74f));
            batch.Strip(Shape.Jet, origin, Vector3.Lerp(origin, tip, .56f), .079f, .014f, t * 1.3f, Honey);
            batch.Puff(Shape.Fire, Vector3.Lerp(origin, tip, .64f), .16f + .06f * beat, .36f, t, Opacity(energyColor, .72f));
            batch.Puff(Shape.Flare, origin, .31f + .065f * beat, 0f, seed, Color.Lerp(energyColor, Honey, .33f));
            LightPulse(.82f + .75f * beat, 1.65f);
        }

        private void DrawLaunch(float t)
        {
            float age = t / LaunchLife;
            float flash = Fade(t / .13f);
            for (int i = 0; i < 8; i++)
            {
                float f = Phase(i);
                Vector3 drift = Radial(i * GoldenAngle + seed) * (.13f + .22f * f);
                Vector3 p = origin + (axis * (.24f + f * .49f) + drift) * Expand(age) + Vector3.up * age * .34f;
                batch.Puff(Shape.Smoke, p, .11f + .37f * age, age, f,
                    Opacity(Color.Lerp(smokeColor, Chalk, .63f), .36f * Fade(age)));
                if (age < .38f)
                {
                    Vector3 spark = origin + (axis * (.58f + f) + drift) * Expand(age / .38f);
                    batch.Strip(Shape.Spark, spark - axis * .17f, spark, .002f, .014f, age, Opacity(Honey, Fade(age / .38f)));
                }
            }
            if (rearDistance > 0f)
            {
                Vector3 rear = origin - axis * rearDistance;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = rear + (Radial(i * GoldenAngle) * .28f - axis * (.48f + Phase(i))) * Expand(age);
                    batch.Puff(Shape.Smoke, p, .16f + .51f * age, age, Phase(i), Opacity(Chalk, .48f * Fade(age)));
                }
                batch.Strip(Shape.Jet, rear, rear - axis * .92f, .11f, .26f, t, Opacity(energyColor, flash));
            }
            batch.Strip(Shape.Jet, origin, origin + axis * .85f, .14f, .23f, t, Opacity(energyColor, flash));
            batch.Puff(Shape.Flare, origin + axis * .12f, .44f + .24f * age, age, seed, Opacity(Honey, flash));
            LightPulse(6.5f * flash, 3.8f);
        }

        private void DrawExplosion(float t)
        {
            // The pressure front is deliberately short and low-energy. The visible read is
            // carried by depth-faded dust and soot, not by two perfectly clean neon rings.
            float shock = Mathf.Clamp01(t / .28f);
            if (shock < 1f)
            {
                float wobble = Mathf.Sin(seed * 8.1f + t * 19f) * .06f * scale;
                Vector3 centre = origin + axis * (.075f * scale) + right * wobble;
                batch.Ring(centre, right, up, (.24f + 4.9f * Expand(shock)) * scale,
                    shock, Opacity(Color.Lerp(Honey, Chalk, .58f), .38f * Fade(shock)));
            }
            float roll = Mathf.Clamp01(t / 1.12f);
            if (roll < 1f)
            {
                Vector3 drift = right * (Mathf.Sin(seed * 5.7f + t * 4.3f) * .1f * scale);
                batch.Ring(origin + axis * (.055f * scale) + drift, right, up,
                    (.34f + 3.65f * Expand(roll)) * scale, roll,
                    Opacity(Color.Lerp(Loam, smokeColor, .48f), .22f * Fade(roll)));
            }

            // A soft shell balloons off the impact, with different birth phases so the
            // silhouette keeps moving after the first flash instead of stamping one disc.
            float shell = Mathf.Clamp01(t / .62f);
            if (shell < 1f)
            {
                for (int i = 0; i < 11; i++)
                {
                    float f = Phase(i + 31);
                    Vector3 dir = (Radial(i * GoldenAngle + seed * 2.3f) * (.58f + .42f * f) +
                        axis * (.18f + .74f * Phase(i * 3))).normalized;
                    float reach = scale * (.46f + 2.35f * Expand(shell)) * (.78f + .5f * f);
                    Vector3 p = origin + dir * reach + axis * (.1f * scale);
                    batch.Puff(Shape.Smoke, p, scale * (.3f + .86f * Expand(shell)) * (.72f + .5f * f),
                        shell, f, Opacity(Color.Lerp(smokeColor, Chalk, .14f), .34f * Fade(shell)));
                }
            }

            // The contact skirt is uneven and hugs the hit plane. It is the main visual
            // bridge between the explosion and the surrounding ground/building surface.
            for (int i = 0; i < 18; i++)
            {
                float f = Phase(i);
                float age = t / (1.08f + .58f * f);
                if (age >= 1f) continue;
                Vector3 outward = Radial((i + seed * 1.7f) * .3307f);
                float reach = .2f + (2.08f + 1.74f * f) * Expand(age);
                Vector3 p = origin + scale * (outward * reach + axis * (.08f + (.18f + f) * age));
                Color dust = Color.Lerp(smokeColor, Loam, .55f + .4f * f);
                batch.Puff(Shape.Smoke, p, scale * (.12f + Expand(age) * (1.02f + f * .7f)),
                    age, f, Opacity(dust, .62f * Fade(age)));
            }

            // A second, denser layer sits close to the surface and fades against depth. It
            // keeps dust from looking like a separate transparent sticker on the ground.
            for (int i = 0; i < 9; i++)
            {
                float f = Phase(i + 47);
                float age = t / (.72f + .48f * f);
                if (age >= 1f) continue;
                Vector3 outward = Radial(i * GoldenAngle + seed * 4.2f);
                Vector3 p = origin + outward * scale * (1.15f + 1.5f * Expand(age)) + axis * (.035f * scale);
                batch.Puff(Shape.Smoke, p, scale * (.2f + .42f * Expand(age)), age, f,
                    Opacity(Color.Lerp(Loam, smokeColor, .35f), .25f * Fade(age)));
            }

            // Each lobe blooms hot, rolls outward, then leaves a rising soot cap. The stagger
            // prevents the fireball from reading as a single texture animation.
            for (int i = 0; i < 12; i++)
            {
                float f = Phase(i + 8);
                float local = t - (i == 0 ? 0f : f * .15f);
                if (local < 0f) continue;
                Vector3 side = i == 0 ? Vector3.zero : Radial(i * GoldenAngle + seed * 6.28f) * (.5f + f * 1.12f);
                Vector3 rise = axis * (.5f + Phase(i * 3) * 1.2f) + side;
                float life = local / (1.9f + f * .7f);
                if (life < 1f)
                {
                    Vector3 drift = Vector3.up * (life * (1.02f + 1.5f * f)) + right * (.42f * life * life);
                    Vector3 cap = origin + scale * (axis * .16f + rise * Expand(life) + drift);
                    float alpha = Mathf.Clamp01(local * 5.1f) * Fade((life - .16f) / .84f);
                    Color ash = Color.Lerp(smokeColor, Chalk, .08f + .3f * life);
                    batch.Puff(Shape.Smoke, cap, scale * (.42f + Expand(life) * (1.2f + .82f * f)),
                        life, f, Opacity(ash, .86f * alpha));
                }
                float burn = local / (.5f + .44f * (1f - f));
                if (burn >= 1f) continue;
                Vector3 centre = origin + scale * (axis * .28f + rise * (.72f * Expand(burn)) + Vector3.up * (.54f * burn));
                float radius = (.23f + 1.32f * Expand(Mathf.Min(1f, burn * 2.15f))) * (1f - .42f * f);
                batch.Puff(Shape.Fire, centre, scale * radius, burn, f,
                    Opacity(energyColor, Fade((burn - .48f) * 2f)));
            }

            DrawCinders(t);
            float flash = Fade(t / .14f);
            batch.Puff(Shape.Flare, origin + axis * (.36f * scale), scale * (1.55f + 1.85f * shock),
                shock, seed, Opacity(Honey, flash * .78f));
            float afterglow = Fade(t / .66f) * (.94f + .06f * Mathf.Sin(t * 37f));
            LightPulse((20f * flash + 4.8f * afterglow) * scale, scale * (4.6f + 3.6f * afterglow));
        }

        private void DrawCinders(float t)
        {
            if (t >= 1.58f) return;
            for (int i = 0; i < 62; i++)
            {
                float f = Phase(i);
                bool floating = i % 4 == 0;
                float age = t / (floating ? 1.12f + .46f * f : .32f + .51f * f);
                if (age >= 1f) continue;
                Vector3 ray = Radial(i * GoldenAngle + seed * 6.28f) * (.42f + Phase(i * 5) * .68f);
                ray += axis * (.24f + Phase(i * 7) * .96f);
                Vector3 launch = ray * (floating ? 2.3f : 3.4f + f * 2.1f);
                Vector3 gravity = Vector3.up * (floating ? .82f : -2.52f);
                Vector3 head = origin + scale * (axis * .16f + launch * Expand(age) + gravity * (t * t));
                Vector3 velocity = launch * (3f * (1f - age) * (1f - age)) + gravity * (2f * t);
                Vector3 tail = head - scale * velocity * Mathf.Min(age, floating ? .017f : .052f);
                Color tint = Color.Lerp(energyColor, Honey, (1f - age) * (.55f + .44f * f));
                batch.Strip(Shape.Spark, tail, head, .002f * scale, (.014f + .023f * f) * scale,
                    age, Opacity(tint, Fade((age - .36f) / .64f)));
            }
        }
    }
}
