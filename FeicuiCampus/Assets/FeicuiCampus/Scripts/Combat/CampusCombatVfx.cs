using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus.Combat
{
    /// <summary>One owner per player. Pose places the grip. World particles keep their own clocks.</summary>
    internal sealed class CampusCombatVfx
    {
        private const string ShaderResource = "CampusFestivalBubbles";
        private static readonly int ToyState = Shader.PropertyToID("_ToyState");

        private readonly Transform root;
        private readonly Transform grip;
        private readonly MeshFilter shell;
        private readonly MeshFilter wand;
        private readonly CampusBubbleToys toys;
        private readonly Material plastic;
        private readonly ParticleSystem film;
        private readonly ParticleSystem stars;
        private readonly ParticleSystem ripples;
        private readonly Material[] materials = new Material[4];

        private int selected;
        private float bounce;
        private float turn;
        private float scatter;
        private double lastPose;
        private Vector3 fallbackTip;
        private bool released;

        // The lip is centred on local +Z even on the three-petal orange wand.
        internal Vector3 Tip
        {
            get
            {
                if (released) return Vector3.zero;
                if (grip == null) return fallbackTip;
                return selected == 0 ? grip.position :
                    wand.transform.TransformPoint(Vector3.forward * CampusBubbleToys.LipDepth);
            }
        }

        internal CampusCombatVfx(Transform parent)
        {
            Shader shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("Milk frog toys need Resources/CampusFestivalBubbles.shader (URP).");
                return;
            }

            root = Child("Milk frog festival", parent);
            grip = Child("Toy grip", root);
            grip.gameObject.SetActive(false);

            plastic = MakeMaterial(shader, 0, "Milk enamel");
            shell = Part("Fruit frog");
            wand = Part("Bubble garland");
            toys = new CampusBubbleToys();

            // Shape IDs match the three billboard branches in CampusFestivalBubbles.
            film = Pool("Soap film", MakeMaterial(shader, 1, "Soap film"), 256,
                new AnimationCurve(new Keyframe(0, .67f), new Keyframe(.18f, 1.06f),
                    new Keyframe(.82f, 1f), new Keyframe(1f, 0f)));
            stars = Pool("Sugar stars", MakeMaterial(shader, 2, "Sugar stars"), 256,
                new AnimationCurve(new Keyframe(0, .46f), new Keyframe(.14f, 1.1f),
                    new Keyframe(.52f, .8f), new Keyframe(1f, 0f)));
            ripples = Pool("Soda ripples", MakeMaterial(shader, 3, "Soda ripples"), 48,
                AnimationCurve.EaseInOut(0f, .16f, 1f, 1f));
        }

        private static Transform Child(string name, Transform parent)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private Material MakeMaterial(Shader shader, int shape, string name)
        {
            var material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave };
            materials[shape] = material;
            material.SetFloat("_Shape", shape);
            if (shape != 0)
            {
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.SetInt("_Cull", (int)CullMode.Off);
            }
            return material;
        }

        private static void Surface(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private MeshFilter Part(string name)
        {
            GameObject part = Child(name, grip).gameObject;
            MeshFilter mesh = part.AddComponent<MeshFilter>();
            Surface(part.AddComponent<MeshRenderer>(), plastic);
            return mesh;
        }

        private ParticleSystem Pool(string name, Material material, int capacity, AnimationCurve size)
        {
            // Siblings of the grip: hiding or swapping a toy must not hide a previous pop.
            var system = Child(name, root).gameObject.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = .6f;
            main.useUnscaledTime = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = capacity;
            main.startSpeed = 0f;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var scale = system.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, size);

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            Surface(renderer, material);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.applyActiveColorSpace = false; // Both mesh and particle tints are sRGB bytes.
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent
            });
            return system;
        }

        internal void Pose(int slot, bool visible, Vector3 position, Quaternion rotation, float pulse, float refill)
        {
            if (released) return;
            if (slot < 1 || slot > 3) slot = 0;
            if (root == null)
            {
                // Keep callers in world space even if the visual resource was unavailable.
                fallbackTip = slot == 0 ? position : position + rotation *
                    (CampusBubbleToys.Centre(slot) + Vector3.forward * CampusBubbleToys.LipDepth);
                return;
            }
            grip.SetPositionAndRotation(position, rotation);
            bool show = visible && slot != 0;
            if (grip.gameObject.activeSelf != show) grip.gameObject.SetActive(show);

            // A second pose in one frame consumes no extra time. A skipped pose catches up.
            double now = Time.timeAsDouble;
            float dt = (float)System.Math.Max(0d, now - lastPose);
            lastPose = now;
            if (selected != slot)
            {
                selected = slot;
                turn = bounce = dt = 0f;
                if (slot != 0)
                {
                    shell.sharedMesh = toys.Shell(slot);
                    wand.sharedMesh = toys.Wand(slot);
                }
            }
            if (slot == 0) return;

            refill = Mathf.Clamp01(refill);
            bounce = Mathf.Max(Mathf.Clamp01(pulse), Mathf.MoveTowards(bounce, 0f, dt * 6.5f));
            turn = Mathf.Repeat(turn + dt * (24f + bounce * 370f + refill * 190f), 360f);
            float phase = (float)(now % (Mathf.PI * 2f)) * 3f;
            float breath = Mathf.Sin(phase);
            float blink = Mathf.Clamp01(1f - Mathf.Abs((float)(now % 3.7) - 3.55f) * 11f);
            plastic.SetVector(ToyState, new Vector4(bounce, refill, phase, blink));

            Transform lip = wand.transform;
            lip.localPosition = CampusBubbleToys.Centre(slot) + Vector3.forward * (.007f * bounce);
            float open = 1f + .12f * bounce + .018f * breath;
            lip.localScale = new Vector3(open + (slot == 2 ? .1f * refill : 0f), open, 1f);
            lip.localRotation = Quaternion.AngleAxis(slot == 3 ? turn : breath * (3f + refill * 6f),
                Vector3.forward);
        }

        private static void Emit(ParticleSystem system, Vector3 point, Vector3 velocity,
            Color32 tint, float diameter, float life, float angle = 0f, float spin = 0f)
        {
            // Leave particles from a previous burst alive while this system drains.
            if (system.isStopped) system.Play(false);
            var particle = new ParticleSystem.EmitParams
            {
                position = point, velocity = velocity, startColor = tint, startSize = diameter,
                startLifetime = life, rotation = angle, angularVelocity = spin
            };
            system.Emit(particle, 1);
        }

        internal void Bubble(int slot, Vector3 from, Vector3 to)
        {
            if (released || root == null || slot < 1 || slot > 3) return;
            Vector3 path = to - from;
            float distance = path.magnitude;
            if (distance < .001f) return;
            Vector3 axis = path / distance;
            Vector3 across = Vector3.Cross(Vector3.up, axis);
            if (across.sqrMagnitude < .0001f) across = Vector3.right;
            across.Normalize();

            Color32 fruit = CampusBubbleToys.Fizz(slot);
            float diameter = slot == 1 ? .165f : slot == 2 ? .107f : .092f;
            float life = Mathf.Clamp(distance / 44f, .095f, .27f);
            Vector3 velocity = path / life;
            Emit(film, from, velocity, fruit, diameter, life);
            if (slot == 2)
            {
                // Only the centre follows the supplied path. The petal foam stays near the toy.
                float reach = Mathf.Min(distance, 1.2f);
                for (int side = -1; side <= 1; side += 2)
                    Emit(film, from, (axis + across * (.29f * side)) * (reach / .22f),
                        CampusBubbleToys.Honey, .068f, .22f);
            }
            else if (slot == 3)
            {
                Emit(film, from, velocity * .75f, CampusBubbleToys.Mint, .055f, life);
                Emit(film, from, velocity * .52f, fruit, .036f, life);
            }
            else
            {
                Emit(stars, from, Vector3.up * .45f + across * .32f, CampusBubbleToys.Honey,
                    .064f, .31f, 12f, 110f);
            }
        }

        internal void Pop(int slot, Vector3 position, Vector3 normal, bool tagged)
        {
            if (released || root == null) return;
            if (slot < 0 || slot > 3) slot = 0;
            Vector3 n = normal.sqrMagnitude > .0001f ? normal.normalized : Vector3.up;
            Vector3 x = Vector3.Cross(n, Mathf.Abs(n.y) < .95f ? Vector3.up : Vector3.right).normalized;
            Vector3 y = Vector3.Cross(n, x);
            Vector3 centre = position + n * .026f;
            Color32 fruit = CampusBubbleToys.Fizz(slot);
            Color32 gold = CampusBubbleToys.Honey;
            float radius = tagged ? .68f : .44f;
            Emit(ripples, centre, n * .08f, fruit, radius, .31f);
            if (tagged)
            {
                Emit(ripples, centre, n * .13f, gold, radius * .73f, .41f, 24f);
                Emit(stars, centre + n * .025f, n * .24f + Vector3.up * .28f,
                    gold, .26f, .44f, -14f, 85f);
            }

            // Rotate each rosette without disturbing the game's UnityEngine.Random sequence.
            scatter = Mathf.Repeat(scatter + 2.4f, Mathf.PI * 2f);
            int count = tagged ? 10 : 7;
            for (int i = 0; i < count; i++)
            {
                float a = scatter + i * (2f * Mathf.PI / count);
                Vector3 radial = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                float speed = .5f + .13f * (i % 4);
                Vector3 drift = radial * speed + n * (.24f + .08f * (i % 3)) + Vector3.up * .2f;
                bool pearl = slot != 0 && (i & 1) != 0;
                Color32 tint = i % 3 == 0 ? gold : fruit;
                Emit(pearl ? film : stars, centre, drift, tint,
                    (pearl ? .053f : .089f) * (tagged ? 1.22f : 1f),
                    .31f + (i % 5) * .052f, a * Mathf.Rad2Deg, pearl ? 0f : 150f - i * 35f);
            }
        }

        internal void Release()
        {
            if (released) return;
            released = true;
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            toys?.Release();
            foreach (Material material in materials)
                if (material != null) Object.Destroy(material);
        }
    }
}
