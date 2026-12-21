using System;
using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// A completely fictional, game-only rocket projectile. It is launched by a caller and
    /// reports radial impact data through ImpactCallback; gameplay systems decide what may be
    /// damaged. It has no real-world weapon or construction behaviour.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusRocketProjectile : MonoBehaviour
    {
        public sealed class LaunchSettings
        {
            public float Speed = 54f;
            public float Lifetime = 7f;
            public float ExplosionRadius = 6.5f;
            public float ExplosionImpulse = 850f;
            public float DirectDamage = 100f;
            public float SplashDamage = 60f;
            public float ProjectileRadius = .075f;
            public bool UseGravity;
            public bool HitTriggers;
            public LayerMask CollisionMask = Physics.AllLayers;
            public Color EnergyColor = new Color(.95f, .32f, .08f, 1f);
            public Color SmokeColor = new Color(.18f, .18f, .18f, 1f);

            public LaunchSettings Clone()
            {
                return new LaunchSettings
                {
                    Speed = Speed,
                    Lifetime = Lifetime,
                    ExplosionRadius = ExplosionRadius,
                    ExplosionImpulse = ExplosionImpulse,
                    DirectDamage = DirectDamage,
                    SplashDamage = SplashDamage,
                    ProjectileRadius = ProjectileRadius,
                    UseGravity = UseGravity,
                    HitTriggers = HitTriggers,
                    CollisionMask = CollisionMask,
                    EnergyColor = EnergyColor,
                    SmokeColor = SmokeColor
                };
            }
        }

        public readonly struct Impact
        {
            public readonly CampusRocketProjectile Rocket;
            public readonly Collider Collider;
            public readonly Rigidbody Rigidbody;
            public readonly Vector3 Point;
            public readonly Vector3 Normal;
            public readonly Vector3 ExplosionCenter;
            public readonly Vector3 Force;
            public readonly float Distance;
            public readonly float Damage;
            public readonly bool DirectHit;

            internal Impact(CampusRocketProjectile rocket, Collider collider, Rigidbody rigidbody,
                Vector3 point, Vector3 normal, Vector3 explosionCenter, Vector3 force,
                float distance, float damage, bool directHit)
            {
                Rocket = rocket;
                Collider = collider;
                Rigidbody = rigidbody;
                Point = point;
                Normal = normal;
                ExplosionCenter = explosionCenter;
                Force = force;
                Distance = distance;
                Damage = damage;
                DirectHit = directHit;
            }
        }

        public delegate void ImpactHandler(in Impact impact);

        private static readonly Stack<CampusRocketProjectile> Pool = new Stack<CampusRocketProjectile>(16);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BeginSession() => Pool.Clear();

        private static readonly RaycastHit[] CastHits = new RaycastHit[48];
        private static readonly Collider[] OverlapHits = new Collider[192];
        private static readonly HashSet<Rigidbody> VisitedRigidbodies = new HashSet<Rigidbody>(128);
        private static readonly HashSet<Collider> VisitedColliders = new HashSet<Collider>(128);
        private static readonly LaunchSettings Defaults = new LaunchSettings();

        private Transform ownerRoot;
        private SphereCollider sphere;
        private CampusRocketVfx flightVfx;
        private LaunchSettings settings;
        private Vector3 velocity;
        private Vector3 direction;
        private float expiresAt;
        private bool active;
        private bool exploded, checkOrigin;

        public ImpactHandler ImpactCallback { get; set; }
        public bool IsLaunched => active;
        public float ExplosionRadius => settings != null ? settings.ExplosionRadius : 0f;
        public Vector3 Direction => direction;
        public Transform OwnerRoot => ownerRoot;

        /// <summary>Creates or reuses a pooled projectile and launches it immediately.</summary>
        public static CampusRocketProjectile Launch(GameObject owner, Vector3 position, Vector3 forward,
            LaunchSettings launchSettings = null, ImpactHandler impactCallback = null)
        {
            CampusRocketProjectile rocket = Acquire();
            rocket.LaunchFrom(owner, position, forward, launchSettings, impactCallback);
            return rocket;
        }

        /// <summary>Public API for a controller that owns an already-created projectile.</summary>
        public void LaunchFrom(GameObject owner, Vector3 position, Vector3 forward,
            LaunchSettings launchSettings = null, ImpactHandler impactCallback = null)
        {
            if (active) flightVfx?.Release();

            settings = launchSettings ?? Defaults;
            ownerRoot = owner != null ? owner.transform : null;
            direction = forward.sqrMagnitude > .0001f ? forward.normalized : Vector3.forward;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up));
            transform.localScale = Vector3.one;
            velocity = direction * settings.Speed;
            expiresAt = Time.time + Mathf.Max(.25f, settings.Lifetime);
            exploded = false;
            active = true;
            ImpactCallback = impactCallback;

            EnsureBuilt();
            gameObject.layer = 2; // Ignore Raycast; collision is handled by the continuous sphere cast below.
            sphere.radius = Mathf.Max(.02f, settings.ProjectileRadius);
            sphere.enabled = false; // Query-only: the sweep below owns the first impact.
            gameObject.SetActive(true);
            checkOrigin = true;

            flightVfx = CampusRocketVfx.AcquireFlight(transform, settings.EnergyColor, settings.SmokeColor);
        }

        private static CampusRocketProjectile Acquire()
        {
            CampusRocketProjectile rocket;
            while (Pool.Count > 0)
            {
                rocket = Pool.Pop();
                if (!rocket) continue;
                rocket.gameObject.SetActive(true);
                return rocket;
            }

            GameObject root = new GameObject("Campus Fiction Rocket Projectile");
            rocket = root.AddComponent<CampusRocketProjectile>();
            return rocket;
        }

        private void EnsureBuilt()
        {
            if (sphere) return;
            sphere = gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            RocketFXLauncherMesh.AttachRound(gameObject);
        }

        private void OnDestroy()
        {
            if (sphere) RocketFXLauncherMesh.Detach();
        }

        private void Update()
        {
            if (!active || exploded || Time.deltaTime <= 0f) return;
            if (Time.time >= expiresAt)
            {
                Explode(transform.position, -direction, null);
                return;
            }

            float dt = Mathf.Max(Time.deltaTime, .0001f);
            Vector3 start = transform.position;
            if (checkOrigin)
            {
                checkOrigin = false;
                int overlaps = Physics.OverlapSphereNonAlloc(start, sphere.radius, OverlapHits,
                    settings.CollisionMask, settings.HitTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
                for (int i = 0; i < overlaps; i++)
                {
                    Collider c = OverlapHits[i];
                    if (!c || IsOwnedCollider(c)) continue;
                    Explode(start, -direction, c);
                    return;
                }
            }
            if (settings.UseGravity)
            {
                velocity += Physics.gravity * dt;
                direction = velocity.sqrMagnitude > .0001f ? velocity.normalized : direction;
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }

            Vector3 end = start + velocity * dt;
            if (TryFindHit(start, end, out RaycastHit hit))
            {
                transform.position = hit.point - direction * .02f;
                Explode(hit.point, hit.normal, hit.collider);
                return;
            }

            transform.position = end;
            flightVfx?.SetFlightState(transform.position, direction, dt);
        }

        private bool TryFindHit(Vector3 start, Vector3 end, out RaycastHit best)
        {
            best = default;
            Vector3 span = end - start;
            float distance = span.magnitude;
            if (distance <= .0001f) return false;

            int count = Physics.SphereCastNonAlloc(start, sphere.radius, span / distance, CastHits,
                distance, settings.CollisionMask, settings.HitTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = CastHits[i];
                if (candidate.collider == null || IsOwnedCollider(candidate.collider)) continue;
                if (candidate.distance < closest)
                {
                    closest = candidate.distance;
                    best = candidate;
                    found = true;
                }
            }
            return found;
        }

        private bool IsOwnedCollider(Collider other)
        {
            return other.transform.IsChildOf(transform) || (ownerRoot && other.transform.IsChildOf(ownerRoot));
        }

        private void Explode(Vector3 point, Vector3 normal, Collider directCollider)
        {
            if (!active || exploded) return;
            exploded = true;
            active = false;
            sphere.enabled = false;
            flightVfx?.Release();
            flightVfx = null;

            CampusRocketVfx.PlayExplosion(point, normal, Mathf.Clamp(settings.ExplosionRadius / 5f, .65f, 2.4f),
                settings.EnergyColor, settings.SmokeColor);
            CampusCombatAudio.PlayExplosion(point, settings.ExplosionRadius);
            CampusCameraShake.ShakeAt(point, .5f, 30f, .65f);
            if (point.y > CampusLayout.WaterHeight + .12f)
                CampusDestructionVfx.CreateSurfaceDamage(point, normal, Mathf.Clamp(settings.ExplosionRadius * .42f, 1.3f, 3.6f), 20f);
            CampusBlastDebris.Scatter(point, normal, Mathf.Clamp(settings.ExplosionRadius / 9f, .7f, 1.4f), 7, new Color(.52f, .48f, .42f));

            VisitedRigidbodies.Clear();
            VisitedColliders.Clear();
            var manager = CampusDestructionManager.Instance;
            if (manager) manager.ApplyProjectile(point, normal, directCollider, settings.ExplosionRadius,
                settings.DirectDamage, settings.SplashDamage, ownerRoot ? ownerRoot.gameObject : null);
            if (directCollider != null && !IsOwnedCollider(directCollider))
                ReportImpact(directCollider, point, normal, settings.DirectDamage, true);

            int count = Physics.OverlapSphereNonAlloc(point, Mathf.Max(.1f, settings.ExplosionRadius), OverlapHits,
                settings.CollisionMask, settings.HitTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = OverlapHits[i];
                if (hit == null || IsOwnedCollider(hit)) continue;
                Rigidbody hitBody = hit.attachedRigidbody;
                if (hitBody != null)
                {
                    if (!VisitedRigidbodies.Add(hitBody)) continue;
                }
                else if (!VisitedColliders.Add(hit)) continue;

                if (!hitBody && ImpactCallback == null) continue;
                Vector3 hitPoint = CampusDestructibleObject.SurfacePoint(hit, point);
                Vector3 offset = hitPoint - point;
                float distance = offset.magnitude;
                Vector3 push = distance > .001f ? offset / distance : (normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up);
                float falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(.1f, settings.ExplosionRadius));
                float damage = Mathf.Lerp(0f, settings.SplashDamage, falloff * falloff);
                if (hitBody != null && !hitBody.isKinematic)
                    hitBody.AddForceAtPosition(push * (settings.ExplosionImpulse * falloff), hitPoint, ForceMode.Impulse);
                if (hit != directCollider) ReportImpact(hit, hitPoint, push, damage, false);
            }

            ReleaseToPool();
        }

        private void ReportImpact(Collider collider, Vector3 point, Vector3 normal, float damage, bool direct)
        {
            if (ImpactCallback == null || collider == null) return;
            Rigidbody hitBody = collider.attachedRigidbody;
            Vector3 push = normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up;
            float distance = Vector3.Distance(point, transform.position);
            Impact impact = new Impact(this, collider, hitBody, point, push, transform.position,
                push * settings.ExplosionImpulse, distance, Mathf.Max(0f, damage), direct);
            ImpactCallback(in impact);
        }

        private void ReleaseToPool()
        {
            if (flightVfx != null)
            {
                flightVfx.Release();
                flightVfx = null;
            }
            ImpactCallback = null;
            ownerRoot = null;
            settings = null;
            sphere.enabled = false;
            gameObject.SetActive(false);
            Pool.Push(this);
        }
    }
}
