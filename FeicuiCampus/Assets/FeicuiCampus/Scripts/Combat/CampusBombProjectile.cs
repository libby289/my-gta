using System;
using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// 纯游戏内的虚构航弹投放物。它只提供游戏中的抛物线、连续碰撞、爆炸表现和回调，
    /// 不包含现实武器制造、参数设计或现实攻击指导。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusBombProjectile : MonoBehaviour
    {
        [Serializable]
        public sealed class LaunchSettings
        {
            public float Speed = 22f;
            public float Lifetime = 12f;
            public float ExplosionRadius = 9f;
            public float ExplosionImpulse = 1200f;
            public float DirectDamage = 310f;
            public float SplashDamage = 160f;
            public float ProjectileRadius = .18f;
            public Vector3 InitialVelocity;
            public Vector3 Gravity = new Vector3(0f, -15.5f, 0f);
            public bool UseGravity = true;
            public bool HitTriggers;
            public LayerMask CollisionMask = Physics.AllLayers;
            public Color FireColor = new Color(1f, .24f, .035f, 1f);
            public Color SmokeColor = new Color(.08f, .075f, .07f, 1f);
            public Color DebrisColor = new Color(.32f, .28f, .22f, 1f);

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
                    InitialVelocity = InitialVelocity,
                    Gravity = Gravity,
                    UseGravity = UseGravity,
                    HitTriggers = HitTriggers,
                    CollisionMask = CollisionMask,
                    FireColor = FireColor,
                    SmokeColor = SmokeColor,
                    DebrisColor = DebrisColor
                };
            }
        }

        public readonly struct Impact
        {
            public readonly CampusBombProjectile Bomb;
            public readonly Collider Collider;
            public readonly Rigidbody Rigidbody;
            public readonly Vector3 Point;
            public readonly Vector3 Normal;
            public readonly Vector3 ExplosionCenter;
            public readonly Vector3 Force;
            public readonly float Distance;
            public readonly float Damage;
            public readonly bool DirectHit;

            internal Impact(CampusBombProjectile bomb, Collider collider, Rigidbody rigidbody,
                Vector3 point, Vector3 normal, Vector3 explosionCenter, Vector3 force,
                float distance, float damage, bool directHit)
            {
                Bomb = bomb;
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

        private static readonly Stack<CampusBombProjectile> Pool = new Stack<CampusBombProjectile>(12);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BeginSession() => Pool.Clear();

        private static readonly RaycastHit[] CastHits = new RaycastHit[64];
        private static readonly Collider[] OverlapHits = new Collider[256];
        private static readonly HashSet<Rigidbody> VisitedBodies = new HashSet<Rigidbody>(128);
        private static readonly HashSet<Collider> VisitedColliders = new HashSet<Collider>(128);
        private static readonly LaunchSettings Defaults = new LaunchSettings();
        private Transform ownerRoot;
        private SphereCollider collisionSphere;
        private Transform visual;
        private Material casingMaterial;
        private Material glowMaterial;
        private LaunchSettings settings;
        private Vector3 velocity;
        private Vector3 direction;
        private float expiresAt;
        private bool active;
        private bool exploded, checkOrigin;

        public ImpactHandler ImpactCallback { get; set; }
        public bool IsLaunched => active;
        public float ExplosionRadius => settings != null ? settings.ExplosionRadius : 0f;
        public Vector3 Velocity => velocity;
        public Vector3 Direction => direction;
        public Transform OwnerRoot => ownerRoot;

        public static CampusBombProjectile Launch(GameObject owner, Vector3 position, Vector3 forward,
            LaunchSettings launchSettings = null, ImpactHandler impactCallback = null)
        {
            var bomb = Acquire();
            bomb.LaunchFrom(owner, position, forward, launchSettings, impactCallback);
            return bomb;
        }

        public void LaunchFrom(GameObject owner, Vector3 position, Vector3 forward,
            LaunchSettings launchSettings = null, ImpactHandler impactCallback = null)
        {
            EnsureBuilt();
            ownerRoot = owner != null ? owner.transform : null;
            settings = (launchSettings ?? Defaults).Clone();
            settings.Speed = Mathf.Max(1f, settings.Speed);
            settings.Lifetime = Mathf.Max(.1f, settings.Lifetime);
            settings.ExplosionRadius = Mathf.Max(.1f, settings.ExplosionRadius);
            settings.ProjectileRadius = Mathf.Clamp(settings.ProjectileRadius, .025f, 1.5f);
            direction = forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward;
            velocity = direction * settings.Speed + settings.InitialVelocity;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up));
            collisionSphere.radius = settings.ProjectileRadius;
            collisionSphere.enabled = false; // Query-only: the sweep below owns the first impact.
            expiresAt = Time.time + settings.Lifetime;
            ImpactCallback = impactCallback;
            active = true;
            exploded = false;
            gameObject.SetActive(true);
            checkOrigin = true;
            UpdateVisualScale();
        }

        private static CampusBombProjectile Acquire()
        {
            CampusBombProjectile bomb;
            while (Pool.Count > 0)
            {
                bomb = Pool.Pop();
                if (!bomb) continue;
                bomb.gameObject.SetActive(true);
                return bomb;
            }
            var root = new GameObject("Campus Fiction Bomb Projectile");
            bomb = root.AddComponent<CampusBombProjectile>();
            return bomb;
        }

        private void EnsureBuilt()
        {
            if (collisionSphere != null) return;
            collisionSphere = gameObject.AddComponent<SphereCollider>();
            collisionSphere.isTrigger = true;
            collisionSphere.radius = .18f;

            visual = new GameObject("Bomb Visual").transform;
            visual.SetParent(transform, false);
            var casing = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            casing.name = "Fiction Bomb Casing";
            casing.transform.SetParent(visual, false);
            casing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            casing.transform.localScale = new Vector3(.34f, .7f, .34f);
            RemovePrimitiveCollider(casing);
            casingMaterial = MakeLit("Bomb Casing", new Color(.07f, .09f, .12f, 1f), .8f, .55f);
            casing.GetComponent<Renderer>().sharedMaterial = casingMaterial;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            nose.name = "Bomb Energy Nose";
            nose.transform.SetParent(visual, false);
            nose.transform.localPosition = Vector3.forward * .72f;
            nose.transform.localScale = new Vector3(.3f, .3f, .3f);
            RemovePrimitiveCollider(nose);
            glowMaterial = MakeEmission("Bomb Status Glow", new Color(1f, .22f, .02f, 1f), 10f);
            nose.GetComponent<Renderer>().sharedMaterial = glowMaterial;

            var fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fin.name = "Bomb Stabilizer";
            fin.transform.SetParent(visual, false);
            fin.transform.localPosition = Vector3.back * .48f;
            fin.transform.localScale = new Vector3(.7f, .04f, .3f);
            RemovePrimitiveCollider(fin);
            fin.GetComponent<Renderer>().sharedMaterial = casingMaterial;
        }

        private void Update()
        {
            if (!active || exploded || Time.deltaTime <= 0f) return;
            if (Time.time >= expiresAt)
            {
                Explode(transform.position, -direction, null);
                return;
            }

            float dt = Mathf.Max(.0001f, Time.deltaTime);
            Vector3 start = transform.position;
            if (checkOrigin)
            {
                checkOrigin = false;
                int overlaps = Physics.OverlapSphereNonAlloc(start, collisionSphere.radius, OverlapHits,
                    settings.CollisionMask, settings.HitTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
                for (int i = 0; i < overlaps; i++)
                {
                    Collider c = OverlapHits[i];
                    if (!c || IsOwnedCollider(c)) continue;
                    Explode(start, -direction, c);
                    return;
                }
            }
            if (settings.UseGravity) velocity += settings.Gravity * dt;
            direction = velocity.sqrMagnitude > .0001f ? velocity.normalized : direction;
            Vector3 end = start + velocity * dt;
            if (TryFindHit(start, end, out RaycastHit hit))
            {
                transform.position = hit.point - direction * .02f;
                Explode(hit.point, hit.normal, hit.collider);
                return;
            }
            transform.SetPositionAndRotation(end, Quaternion.LookRotation(direction, Vector3.up));
        }

        private bool TryFindHit(Vector3 start, Vector3 end, out RaycastHit best)
        {
            best = default;
            Vector3 span = end - start;
            float distance = span.magnitude;
            if (distance <= .0001f) return false;
            int count = Physics.SphereCastNonAlloc(start, collisionSphere.radius, span / distance, CastHits,
                distance, settings.CollisionMask,
                settings.HitTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = CastHits[i];
                if (hit.collider == null || IsOwnedCollider(hit.collider) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                best = hit;
                found = true;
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
            collisionSphere.enabled = false;
            CampusRocketVfx.PlayExplosion(point, normal, Mathf.Clamp(settings.ExplosionRadius / 5f, 1.45f, 2.6f),
                settings.FireColor, settings.SmokeColor);
            // Explosion audio is tied to the detonation itself, so a shell that lands on ground,
            // water or any collider is just as loud as one that hits a destructible building.
            CampusCombatAudio.PlayExplosion(point, settings.ExplosionRadius);
            CampusCameraShake.ShakeAt(point, .55f, 34f, .7f);
            // Scorch mark and bouncing spall wherever a shell lands above water level.
            if (point.y > CampusLayout.WaterHeight + .12f)
                CampusDestructionVfx.CreateSurfaceDamage(point, normal, Mathf.Clamp(settings.ExplosionRadius * .42f, 1.5f, 4.2f), 22f);
            CampusBlastDebris.Scatter(point, normal, Mathf.Clamp(settings.ExplosionRadius / 9f, .8f, 1.6f), 9, new Color(.52f, .48f, .42f));

            VisitedBodies.Clear();
            VisitedColliders.Clear();
            var manager = CampusDestructionManager.Instance;
            if (manager) manager.ApplyProjectile(point, normal, directCollider, settings.ExplosionRadius,
                settings.DirectDamage, settings.SplashDamage, ownerRoot ? ownerRoot.gameObject : null);
            if (directCollider != null && !IsOwnedCollider(directCollider))
                ReportImpact(directCollider, point, normal, settings.DirectDamage, true);

            int count = Physics.OverlapSphereNonAlloc(point, settings.ExplosionRadius, OverlapHits,
                settings.CollisionMask,
                settings.HitTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = OverlapHits[i];
                if (hit == null || IsOwnedCollider(hit)) continue;
                Rigidbody hitBody = hit.attachedRigidbody;
                if (hitBody != null)
                {
                    if (!VisitedBodies.Add(hitBody)) continue;
                }
                else if (!VisitedColliders.Add(hit)) continue;

                if (!hitBody && ImpactCallback == null) continue;
                Vector3 hitPoint = CampusDestructibleObject.SurfacePoint(hit, point);
                Vector3 offset = hitPoint - point;
                float distance = offset.magnitude;
                float falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(.01f, settings.ExplosionRadius));
                Vector3 push = distance > .001f ? offset / distance : (normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up);
                if (hitBody != null && !hitBody.isKinematic)
                    hitBody.AddForceAtPosition(push * settings.ExplosionImpulse * falloff, hitPoint, ForceMode.Impulse);
                float damage = Mathf.Lerp(0f, settings.SplashDamage, falloff * falloff);
                if (hit != directCollider) ReportImpact(hit, hitPoint, push, damage, false);
            }
            ReleaseToPool();
        }

        private void ReportImpact(Collider collider, Vector3 point, Vector3 normal, float damage, bool direct)
        {
            if (ImpactCallback == null || collider == null) return;
            Vector3 push = normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up;
            var impact = new Impact(this, collider, collider.attachedRigidbody, point, push, transform.position,
                push * settings.ExplosionImpulse, Vector3.Distance(point, transform.position), Mathf.Max(0f, damage), direct);
            ImpactCallback(in impact);
        }

        private void ReleaseToPool()
        {
            ImpactCallback = null;
            ownerRoot = null;
            settings = null;
            velocity = Vector3.zero;
            collisionSphere.enabled = false;
            gameObject.SetActive(false);
            Pool.Push(this);
        }

        private void UpdateVisualScale()
        {
            if (visual == null) return;
            float scale = Mathf.Clamp(settings.ProjectileRadius / .18f, .45f, 3f);
            visual.localScale = Vector3.one * scale;
        }

        private static Material MakeLit(string name, Color color, float metallic, float smoothness)
        {
            Material template = Resources.Load<Material>("FeicuiLit");
            var material = template != null && template.shader != null
                ? new Material(template)
                : CreateLitShaderFallback();
            if (material == null)
            {
                Debug.LogWarning("Bomb material could not find a supported shader: " + name);
                return null;
            }
            material.name = name;
            material.hideFlags = HideFlags.DontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static Material CreateLitShaderFallback()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("Standard") ?? Shader.Find("Unlit/Color") ??
                Shader.Find("Hidden/InternalErrorShader");
            return shader != null ? new Material(shader) : null;
        }

        private static Material MakeEmission(string name, Color color, float intensity)
        {
            var material = MakeLit(name, color, .1f, .72f);
            if (material == null) return null;
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * intensity);
            }
            return material;
        }

        private static void RemovePrimitiveCollider(GameObject part)
        {
            var collider = part.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
        }

        private void OnDestroy()
        {
            if (casingMaterial) Destroy(casingMaterial);
            if (glowMaterial) Destroy(glowMaterial);
        }
    }
}
