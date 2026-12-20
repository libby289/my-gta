using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// 游戏内虚构的“核弹”投掷物：从机腹自由落体（不继承飞机速度），碰到任何表面即触发
    /// 整校范围的游戏化爆破。只做游戏表现，不含任何现实武器参数或制造信息。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusNukeProjectile : MonoBehaviour
    {
        public const float LifeLimit = 30f;          // failsafe fuse, seconds
        public const float BelowWaterMargin = 5f;    // failsafe depth below CampusLayout.WaterHeight
        private const float CapsuleRadius = .34f;
        private const float CapsuleHeight = 1.7f;
        private const float ProbeDistance = 1.4f;    // capsule half height (.85) + safety margin
        private const float BlastLift = .75f;        // lift the blast centre just off the struck surface

        private readonly RaycastHit[] probeHits = new RaycastHit[16];
        private Rigidbody body;
        private CapsuleCollider capsule;
        private GameObject owner;
        private Material casingMaterial, trimMaterial, glowMaterial;
        private Transform visual;
        private AudioSource whistle;
        private float whistleLevel;
        private float expiresAt;
        private bool detonated;

        public static int ActiveCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => ActiveCount = 0;

        public bool HasDetonated => detonated;
        public GameObject Owner => owner;
        public Vector3 Position => transform.position;
        public float FuseRemaining => Mathf.Max(0f, expiresAt - Time.time);

        public static CampusNukeProjectile Drop(GameObject owner, Vector3 position)
        {
            var host = new GameObject("Campus Fiction Nuke");
            host.transform.SetPositionAndRotation(position, Quaternion.identity);
            var nuke = host.AddComponent<CampusNukeProjectile>();
            nuke.Build(owner);
            return nuke;
        }

        private void Build(GameObject source)
        {
            owner = source;
            expiresAt = Time.time + LifeLimit;
            ActiveCount++;
            BuildVisual();

            capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = CapsuleRadius;
            capsule.height = CapsuleHeight;
            capsule.center = Vector3.zero;
            capsule.isTrigger = false;

            body = gameObject.AddComponent<Rigidbody>();
            body.mass = 420f;
            body.useGravity = true;
            body.linearDamping = .04f;
            body.angularDamping = .35f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // No forward inheritance: the round leaves the belly with zero velocity so it drops
            // straight down from under the aircraft, even at full boost or in a stationary hover.
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = new Vector3(.55f, .32f, -.42f);
            IgnoreOwnerColliders();

            // Falling whistle: silent on release, then rises with fall speed until detonation.
            AudioClip clip = CampusCombatAudio.BombWhistle;
            if (clip)
            {
                whistle = gameObject.AddComponent<AudioSource>();
                whistle.playOnAwake = false;
                whistle.loop = true;
                whistle.spatialBlend = 1f;
                whistle.rolloffMode = AudioRolloffMode.Linear;
                whistle.minDistance = 4f;
                whistle.maxDistance = 420f;
                whistle.dopplerLevel = .3f;
                whistle.priority = 20;
                whistle.clip = clip;
                whistle.volume = 0f;
                whistle.pitch = .82f;
                if (isActiveAndEnabled) whistle.Play();
            }
        }

        private void Update()
        {
            if (detonated || !whistle) return;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            float fall = body ? body.linearVelocity.magnitude : 0f;
            float speed01 = Mathf.InverseLerp(4f, 85f, fall);
            whistleLevel = Mathf.MoveTowards(whistleLevel, Mathf.Clamp01(speed01 * 1.15f - .1f), dt * 2.2f);
            whistle.volume = .62f * whistleLevel;
            whistle.pitch = .82f + .55f * speed01;
        }

        private void IgnoreOwnerColliders()
        {
            if (!owner) return;
            Collider[] owned = owner.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < owned.Length; i++)
            {
                Collider other = owned[i];
                if (!other || other == capsule) continue;
                if (!other.enabled || !other.gameObject.activeInHierarchy) continue;
                if (other is CharacterController controller && !controller.enabled) continue;
                Physics.IgnoreCollision(capsule, other, true);
            }
        }

        private bool IsOwned(Collider other)
        {
            if (!other) return true;
            Transform t = other.transform;
            if (t.IsChildOf(transform)) return true;
            return owner && t.IsChildOf(owner.transform);
        }

        private void FixedUpdate()
        {
            if (detonated || !body) return;
            if (Time.time >= expiresAt)
            {
                Detonate(transform.position + Vector3.up * BlastLift);
                return;
            }
            Vector3 position = transform.position;
            if (position.y < CampusLayout.WaterHeight - BelowWaterMargin)
            {
                // Over the lake (or any pit without a collider): finish at the water line.
                Detonate(new Vector3(position.x, CampusLayout.WaterHeight + BlastLift, position.z));
                return;
            }

            // Safety net under the physics contact so a fast fall can never tunnel through ground.
            int count = Physics.RaycastNonAlloc(position, Vector3.down, probeHits, ProbeDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            RaycastHit best = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = probeHits[i];
                if (hit.collider == null || hit.rigidbody == body || IsOwned(hit.collider)) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    best = hit;
                }
            }
            if (nearest < float.PositiveInfinity)
                Detonate(best.point + best.normal * BlastLift);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (detonated || collision == null || collision.collider == null) return;
            if (IsOwned(collision.collider)) return;
            Vector3 normal = Vector3.up;
            Vector3 point = transform.position;
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.GetContact(0);
                point = contact.point;
                if (contact.normal.sqrMagnitude > .01f) normal = contact.normal;
            }
            Detonate(point + normal * BlastLift);
        }

        /// <summary>Trigger the campus-wide game blast at the given point and remove the round.</summary>
        public void Detonate(Vector3 point)
        {
            if (detonated) return;
            detonated = true;
            if (whistle)
            {
                whistle.Stop();
                whistle.enabled = false;
            }
            if (capsule) capsule.enabled = false;
            if (body)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            var manager = CampusDestructionManager.Instance;
            if (manager) manager.ApplyNuke(point, owner);
            CampusNukeVfx.Play(point);
            Destroy(gameObject);
        }

        private void BuildVisual()
        {
            visual = new GameObject("Nuke Visual").transform;
            visual.SetParent(transform, false);
            casingMaterial = MakeLit("Nuke Casing", new Color(.1f, .11f, .13f, 1f), .82f, .56f);
            trimMaterial = MakeLit("Nuke Trim", new Color(.34f, .17f, .08f, 1f), .55f, .5f);
            glowMaterial = MakeEmission("Nuke Alert Glow", new Color(1f, .16f, .05f, 1f), 9f);

            // Short, thick body; long axis is Y with the nose pointing down while it falls.
            Primitive(PrimitiveType.Capsule, "Nuke Body", visual, Vector3.zero, Quaternion.identity,
                new Vector3(.62f, .78f, .62f), casingMaterial);
            Primitive(PrimitiveType.Sphere, "Nuke Nose", visual, new Vector3(0f, -.72f, 0f), Quaternion.identity,
                new Vector3(.42f, .32f, .42f), trimMaterial);
            Primitive(PrimitiveType.Capsule, "Nuke Glow Band", visual, new Vector3(0f, .06f, 0f), Quaternion.identity,
                new Vector3(.655f, .14f, .655f), glowMaterial);
            Primitive(PrimitiveType.Sphere, "Nuke Tail Lamp", visual, new Vector3(0f, .84f, 0f), Quaternion.identity,
                new Vector3(.2f, .2f, .2f), glowMaterial);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f + 45f;
                Quaternion spin = Quaternion.Euler(0f, angle, 0f);
                Primitive(PrimitiveType.Cube, "Nuke Fin", visual, spin * new Vector3(.42f, .62f, 0f), spin,
                    new Vector3(.05f, .34f, .3f), casingMaterial);
            }

            // Small red marker light so the falling round stays readable against the sky.
            var lamp = new GameObject("Nuke Marker Light");
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(0f, .3f, 0f);
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .2f, .08f);
            light.intensity = 2.2f;
            light.range = 7f;
            light.shadows = LightShadows.None;
        }

        private static GameObject Primitive(PrimitiveType kind, string name, Transform parent, Vector3 localPosition,
            Quaternion localRotation, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            return go;
        }

        private static Material MakeLit(string name, Color color, float metallic, float smoothness)
        {
            Material template = Resources.Load<Material>("FeicuiLit");
            var material = template != null && template.shader != null
                ? new Material(template)
                : CreateLitShaderFallback();
            if (material == null)
            {
                Debug.LogWarning("Nuke material could not find a supported shader: " + name);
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

        private void OnDestroy()
        {
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            if (casingMaterial) Destroy(casingMaterial);
            if (trimMaterial) Destroy(trimMaterial);
            if (glowMaterial) Destroy(glowMaterial);
        }
    }
}
