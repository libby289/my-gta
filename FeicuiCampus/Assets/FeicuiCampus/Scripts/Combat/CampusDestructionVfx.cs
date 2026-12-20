using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>纯游戏化破坏表现；只生成视觉效果，不实现现实武器或爆炸物。</summary>
public static class CampusDestructionVfx
{
    public sealed class BlastProfile
    {
        public float scale = 1f;
        public float lifetime = 2.8f;
        public Color fireColor = new Color(1f, .24f, .035f, 1f);
        public Color smokeColor = new Color(.16f, .14f, .12f, .82f);
        public Color dustColor = new Color(.42f, .36f, .29f, .58f);
        public Color debrisColor = new Color(.22f, .2f, .18f, 1f);
        public float lightIntensity = 18f;
        public float lightRange = 14f;
        public float debrisAmount = 1f;
    }

    public static GameObject CreateBlast(Vector3 position, Vector3 normal, BlastProfile profile = null, Transform parent = null)
    {
        profile ??= new BlastProfile();
        normal = normal.sqrMagnitude > .0001f ? normal.normalized : Vector3.up;
        var root = new GameObject("Campus_DestructionBlast_VFX");
        if (parent != null) root.transform.SetParent(parent, true);
        root.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, normal));
        root.transform.localScale = Vector3.one * Mathf.Clamp(profile.scale, .1f, 10f);
        var life = root.AddComponent<BlastLifetime>();
        life.duration = Mathf.Max(.5f, profile.lifetime);
        AddLight(root.transform, profile);
        AddShockwave(root.transform, profile);
        AddParticles(root.transform, "Fireball", profile.fireColor, 54, .18f, .62f, .18f, .76f, 1.4f, 5.5f, 28, ParticleSystemShapeType.Sphere, 0f, false);
        AddParticles(root.transform, "Smoke", profile.smokeColor, 43, 1.3f, 3.2f, .45f, 1.15f, .25f, 1.35f, 18, ParticleSystemShapeType.Sphere, 0f, true);
        AddParticles(root.transform, "Dust", profile.dustColor, 42, .8f, 2.2f, .12f, .52f, 1f, 4.5f, 42, ParticleSystemShapeType.Cone, 46f, false);
        AddParticles(root.transform, "StoneDebris", profile.debrisColor, 100, .5f, 1.6f, .025f, .13f, 2f, 7f, Mathf.RoundToInt(44 * Mathf.Clamp01(profile.debrisAmount)), ParticleSystemShapeType.Cone, 70f, false, -9.81f);
        AddParticles(root.transform, "GlassFragments", new Color(.5f, .86f, 1f, .95f), 60, .4f, 1.2f, .025f, .09f, 2.5f, 8f, 24, ParticleSystemShapeType.Cone, 78f, false, -12f, true);
        AddParticles(root.transform, "Sparks", new Color(1f, .55f, .08f, 1f), 80, .18f, .55f, .015f, .04f, 3f, 12f, 35, ParticleSystemShapeType.Cone, 58f, false, -16f);
        return root;
    }

    public static GameObject CreateSurfaceDamage(Vector3 position, Vector3 normal, float size = 1.25f, float duration = 18f, Transform parent = null)
    {
        normal = normal.sqrMagnitude > .0001f ? normal.normalized : Vector3.up;
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Campus_Destruction_SurfaceDamage";
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(position + normal * .012f, Quaternion.FromToRotation(Vector3.forward, normal));
        go.transform.localScale = Vector3.one * Mathf.Max(.05f, size);
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = MakeMaterial(new Color(.025f, .012f, .008f, .72f), true);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        var fade = go.AddComponent<SurfaceDamageFade>();
        fade.duration = Mathf.Max(.5f, duration);
        fade.target = renderer;
        return go;
    }

    private static void AddLight(Transform root, BlastProfile profile)
    {
        var go = new GameObject("FlashLight");
        go.transform.SetParent(root, false);
        go.transform.localPosition = Vector3.up * .18f;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, .32f, .06f);
        light.intensity = Mathf.Clamp(profile.lightIntensity, 1f, 40f);
        light.range = Mathf.Clamp(profile.lightRange, 1f, 40f);
        light.shadows = LightShadows.Soft;
        var pulse = go.AddComponent<LightPulse>();
        pulse.target = light;
        pulse.duration = Mathf.Max(.6f, profile.lifetime * .55f);
    }

    private static void AddShockwave(Transform root, BlastProfile profile)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Shockwave";
        go.transform.SetParent(root, false);
        go.transform.localScale = Vector3.one * .14f;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = MakeMaterial(new Color(1f, .34f, .08f, .22f), true);
        var pulse = go.AddComponent<ShockwavePulse>();
        pulse.duration = .45f;
        pulse.maxScale = Mathf.Clamp(4f * profile.scale, 1f, 18f);
        pulse.target = renderer;
    }

    private static void AddParticles(Transform root, string name, Color color, int maxParticles, float minLife, float maxLife, float minSize, float maxSize, float minSpeed, float maxSpeed, int burst, ParticleSystemShapeType shapeType, float coneAngle, bool rising, float gravity = 0f, bool stretch = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = color;
        main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.maxParticles = maxParticles;
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, burst)) });
        var shape = ps.shape;
        shape.shapeType = shapeType;
        shape.radius = .15f;
        if (shapeType == ParticleSystemShapeType.Cone) shape.angle = coneAngle;
        if (rising)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.y = new ParticleSystem.MinMaxCurve(.45f, 1.45f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .65f;
            noise.frequency = .38f;
        }
        if (gravity != 0f)
        {
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.y = gravity;
        }
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .35f, 1f, rising ? 1.25f : 0f));
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.material = MakeMaterial(color, true);
        ps.Play();
    }

    private static Material MakeMaterial(Color color, bool transparent)
    {
        Material template = Resources.Load<Material>(transparent ? "FeicuiLitEmissive" : "FeicuiLit");
        var material = template != null && template.shader != null
            ? new Material(template)
            : CreateShaderFallback();
        if (material == null)
        {
            Debug.LogWarning("Campus destruction VFX could not find a supported shader.");
            return null;
        }
        material.name = "Campus_Runtime_DestructionMaterial";
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color);
        if (transparent && material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        material.renderQueue = transparent ? 3000 : 2000;
        return material;
    }

    private static Material CreateShaderFallback()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
            Shader.Find("Universal Render Pipeline/Unlit") ??
            Shader.Find("Particles/Standard Unlit") ??
            Shader.Find("Sprites/Default") ??
            Shader.Find("Hidden/InternalErrorShader");
        return shader != null ? new Material(shader) : null;
    }

    private sealed class BlastLifetime : MonoBehaviour
    {
        public float duration;
        private IEnumerator Start()
        {
            yield return new WaitForSeconds(duration);
            Destroy(gameObject);
        }
    }

    private sealed class LightPulse : MonoBehaviour
    {
        public Light target;
        public float duration;
        private float elapsed;
        private float initial;
        private void Start() { if (target != null) initial = target.intensity; }
        private void Update()
        {
            elapsed += Time.deltaTime;
            if (target != null) target.intensity = initial * (1f - Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration)));
        }
    }

    private sealed class ShockwavePulse : MonoBehaviour
    {
        public float duration;
        public float maxScale;
        public Renderer target;
        private float elapsed;
        private MaterialPropertyBlock block;
        private void Awake() { block = new MaterialPropertyBlock(); }
        private void Update()
        {
            elapsed += Time.deltaTime;
            var t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration));
            transform.localScale = Vector3.one * Mathf.Lerp(.14f, maxScale, 1f - Mathf.Pow(1f - t, 3f));
            if (target != null)
            {
                target.GetPropertyBlock(block);
                var color = new Color(1f, .3f, .06f, (1f - t) * .22f);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                target.SetPropertyBlock(block);
            }
            if (t >= 1f) Destroy(gameObject);
        }
    }

    private sealed class SurfaceDamageFade : MonoBehaviour
    {
        public float duration;
        public Renderer target;
        private float elapsed;
        private MaterialPropertyBlock block;
        private void Awake() { block = new MaterialPropertyBlock(); }
        private void Update()
        {
            elapsed += Time.deltaTime;
            var alpha = .72f * (1f - Mathf.Clamp01(elapsed / Mathf.Max(.5f, duration)));
            if (target != null)
            {
                target.GetPropertyBlock(block);
                var color = new Color(.025f, .012f, .008f, alpha);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                target.SetPropertyBlock(block);
            }
            if (elapsed >= duration) Destroy(gameObject);
        }
    }
}
