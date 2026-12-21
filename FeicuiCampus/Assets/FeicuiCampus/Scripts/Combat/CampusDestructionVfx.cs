using System.Collections;
using System.Collections.Generic;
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
        // Let the soot and ground haze outlive the bright flash. The caller's lifetime
        // remains the minimum visual duration, not a hard cut through the smoke tail.
        life.duration = Mathf.Max(1.5f, Mathf.Max(profile.lifetime, 4.4f));
        AddLight(root.transform, profile);
        AddShockwave(root.transform, profile);

        // Fireball: soft Kenney billows (white RGB + luminance alpha) tinted by a hot-to-soot
        // lifetime gradient so each puff runs white-gold -> ember orange -> dark ash.
        Color hot = Color.Lerp(profile.fireColor, Color.white, .62f);
        AddParticles(root.transform, "Fireball", hot, 54, .24f, .78f, .34f, 1.15f, .9f, 3.8f, 28,
            ParticleSystemShapeType.Sphere, 0f, false, 0f, false, "fireball", 1.35f, heat: HeatGradient(profile.fireColor), spin: 48f);
        AddParticles(root.transform, "Smoke", profile.smokeColor, 43, 1.7f, 3.8f, 1.1f, 3.0f, .22f, 1.2f, 18,
            ParticleSystemShapeType.Sphere, 0f, true, 0f, false, "smoke_puff", .08f, spin: 13f, noiseStrength: .46f, softFade: .48f);
        // A low, slow dust sheet catches the ground depth buffer instead of reading as a
        // separate flat ring. It is intentionally less opaque than the rising soot.
        AddParticles(root.transform, "Dust", profile.dustColor, 42, 1.0f, 2.8f, .75f, 2.25f, .55f, 3.2f, 36,
            ParticleSystemShapeType.Cone, 52f, false, 0f, false, "smoke_billow", .045f, spin: 10f, noiseStrength: .32f, softFade: .34f);
        AddParticles(root.transform, "GroundHaze", Color.Lerp(profile.dustColor, profile.smokeColor, .42f), 24, .55f, 1.5f, .45f, 1.35f, .18f, 1.1f, 16,
            ParticleSystemShapeType.Cone, 78f, false, 0f, false, "smoke_billow", .025f, spin: 8f, noiseStrength: .24f, softFade: .22f);
        AddParticles(root.transform, "StoneDebris", profile.debrisColor, 100, .5f, 1.6f, .025f, .13f, 2f, 7f,
            Mathf.RoundToInt(44 * Mathf.Clamp01(profile.debrisAmount)), ParticleSystemShapeType.Cone, 70f, false, -9.81f);
        AddParticles(root.transform, "GlassFragments", new Color(.5f, .86f, 1f, .95f), 60, .4f, 1.2f, .025f, .09f, 2.5f, 8f, 24,
            ParticleSystemShapeType.Cone, 78f, false, -12f, true);
        AddParticles(root.transform, "Sparks", new Color(1f, .55f, .08f, 1f), 80, .18f, .55f, .015f, .04f, 3f, 12f, 35,
            ParticleSystemShapeType.Cone, 58f, false, -16f);

        // A handful of real physics chunks that arc out of the blast, tumble and settle.
        int chunks = Mathf.RoundToInt(8f * Mathf.Clamp(profile.debrisAmount, .5f, 1.6f));
        CampusBlastDebris.Scatter(position, normal, profile.scale, chunks,
            Color.Lerp(profile.debrisColor, new Color(.62f, .58f, .5f), .55f));
        AttachMaterialCleanup(root);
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
            // Kenney scorch sprite (white RGB, luminance alpha) tinted warm soot brown.
            renderer.sharedMaterial = MakeMaterial(new Color(.13f, .085f, .055f, .88f), true, Resources.Load<Texture2D>("Vfx/scorch"), Color.black);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        var fade = go.AddComponent<SurfaceDamageFade>();
        fade.duration = Mathf.Max(.5f, duration);
        fade.target = renderer;
        AttachMaterialCleanup(go);
        return go;
    }

    private static Gradient HeatGradient(Color fire)
    {
        var g = new Gradient();
        g.SetKeys(new[]
        {
            new GradientColorKey(Color.Lerp(fire, Color.white, .78f), 0f),
            new GradientColorKey(Color.Lerp(fire, Color.white, .34f), .26f),
            new GradientColorKey(fire, .56f),
            new GradientColorKey(Color.Lerp(fire, new Color(.16f, .13f, .11f, 1f), .66f), .82f),
            new GradientColorKey(new Color(.09f, .08f, .07f), 1f),
        }, new[]
        {
            new GradientAlphaKey(1f, 0f),
            new GradientAlphaKey(1f, .3f),
            new GradientAlphaKey(.82f, .62f),
            new GradientAlphaKey(.38f, .84f),
            new GradientAlphaKey(0f, 1f),
        });
        return g;
    }

    private static Gradient AlphaFade(float hold)
    {
        var g = new Gradient();
        g.SetKeys(new[]
        {
            new GradientColorKey(Color.white, 0f),
            new GradientColorKey(Color.white, 1f),
        }, new[]
        {
            new GradientAlphaKey(0f, 0f),
            new GradientAlphaKey(1f, .08f),
            new GradientAlphaKey(.86f, hold),
            new GradientAlphaKey(0f, 1f),
        });
        return g;
    }

    private static void AddLight(Transform root, BlastProfile profile)
    {
        var go = new GameObject("FlashLight");
        go.transform.SetParent(root, false);
        go.transform.localPosition = Vector3.up * .18f;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = Color.Lerp(new Color(1f, .18f, .025f), profile.fireColor, .35f);
        light.intensity = Mathf.Clamp(profile.lightIntensity, 1f, 40f);
        light.range = Mathf.Clamp(profile.lightRange, 1f, 40f);
        // The light still illuminates the surrounding campus, but shadow-map updates for
        // every blast are too expensive during a salvo and create noisy shadow pops.
        light.shadows = LightShadows.None;
        var pulse = go.AddComponent<LightPulse>();
        pulse.target = light;
        pulse.duration = Mathf.Max(.9f, profile.lifetime * .7f);
    }

    private static void AddShockwave(Transform root, BlastProfile profile)
    {
        // Use a shallow, textured dust sheet rather than a bright expanding sphere. Its
        // soft-particle material and irregular sprite edge make the pressure front merge
        // with the ground and nearby smoke instead of reading as a HUD-like ring.
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "GroundPressureHaze";
        go.transform.SetParent(root, false);
        go.transform.localPosition = Vector3.up * .018f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
        go.transform.localScale = Vector3.one * .12f;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = MakeParticleMaterial(new Color(.7f, .34f, .16f, .18f),
                Resources.Load<Texture2D>("Vfx/smoke_billow"), new Color(.55f, .12f, .025f, .15f), .3f);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        var pulse = go.AddComponent<ShockwavePulse>();
        pulse.duration = .62f;
        pulse.maxScale = Mathf.Clamp(3.2f * profile.scale, .8f, 15f);
        pulse.target = renderer;
        pulse.baseColor = new Color(.7f, .34f, .16f, .18f);
    }

    private static void AddParticles(Transform root, string name, Color color, int maxParticles, float minLife, float maxLife, float minSize, float maxSize, float minSpeed, float maxSpeed, int burst,
        ParticleSystemShapeType shapeType, float coneAngle, bool rising, float gravity = 0f, bool stretch = false,
        string texture = null, float emission = 0f, Gradient heat = null, float spin = 0f, float noiseStrength = .2f, float softFade = .35f)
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
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emissionModule = ps.emission;
        emissionModule.rateOverTime = 0f;
        emissionModule.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, burst)) });
        var shape = ps.shape;
        shape.shapeType = shapeType;
        shape.radius = .15f;
        shape.randomDirectionAmount = shapeType == ParticleSystemShapeType.Cone ? .16f : .08f;
        if (shapeType == ParticleSystemShapeType.Cone) shape.angle = coneAngle;

        if (rising)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.12f, .12f);
            velocity.y = new ParticleSystem.MinMaxCurve(.34f, 1.26f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.12f, .12f);
        }
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = Mathf.Max(.05f, noiseStrength);
        noise.frequency = rising ? .32f : .48f;
        noise.scrollSpeed = rising ? .12f : .22f;
        noise.damping = true;
        noise.octaveCount = 1;
        noise.quality = ParticleSystemNoiseQuality.Medium;
        if (gravity != 0f)
        {
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.y = gravity;
        }
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = Mathf.Max(.4f, maxSpeed);
        limit.dampen = rising ? .12f : .2f;
        if (texture != null)
        {
            // Random facing and a gentle roll break up sprite repetition without adding
            // another particle system or per-particle material instance.
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            if (spin != 0f)
            {
                var rotation = ps.rotationOverLifetime;
                rotation.enabled = true;
                rotation.z = new ParticleSystem.MinMaxCurve(-spin * Mathf.Deg2Rad, spin * Mathf.Deg2Rad);
            }
        }
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            rising ? AnimationCurve.EaseInOut(0f, .35f, 1f, 1.25f) :
            AnimationCurve.EaseInOut(0f, .24f, 1f, .82f));
        if (heat != null)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(heat);
        }
        else if (texture != null)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(AlphaFade(rising ? .56f : .34f));
        }
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.enableGPUInstancing = true;
        renderer.sortingFudge = rising ? -.02f : .04f;
        if (texture != null)
        {
            Texture2D sprite = Resources.Load<Texture2D>("Vfx/" + texture);
            renderer.sharedMaterial = MakeParticleMaterial(Color.white, sprite,
                Color.Lerp(color, Color.white, .12f) * emission, softFade);
        }
        else
        {
            renderer.sharedMaterial = MakeParticleMaterial(color, null, color * emission, softFade);
        }
        ps.Play();
    }

    private static Material MakeParticleMaterial(Color color, Texture2D map, Color emission, float softFade)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
            Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
        var material = shader != null ? new Material(shader) : CreateShaderFallback();
        if (material == null) return null;
        material.name = "Campus_Destruction_SoftParticle";
        if (map != null)
        {
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", map);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", map);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", emission);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.One);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_SoftParticlesEnabled")) material.SetFloat("_SoftParticlesEnabled", 1f);
        if (material.HasProperty("_SoftParticlesNearFadeDistance")) material.SetFloat("_SoftParticlesNearFadeDistance", .02f);
        if (material.HasProperty("_SoftParticlesFarFadeDistance")) material.SetFloat("_SoftParticlesFarFadeDistance", Mathf.Max(.08f, softFade));
        if (material.HasProperty("_SoftParticleFadeParams"))
            material.SetVector("_SoftParticleFadeParams", new Vector4(.02f, 1f / Mathf.Max(.06f, softFade - .02f), 0f, 0f));
        if (material.HasProperty("_CameraFadingEnabled")) material.SetFloat("_CameraFadingEnabled", 1f);
        if (material.HasProperty("_CameraNearFadeDistance")) material.SetFloat("_CameraNearFadeDistance", .15f);
        if (material.HasProperty("_CameraFarFadeDistance")) material.SetFloat("_CameraFarFadeDistance", 1.25f);
        material.EnableKeyword("_SOFTPARTICLES_ON");
        material.EnableKeyword("_FADING_ON");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = 3000;
        return material;
    }

    private static Material MakeMaterial(Color color, bool transparent, Texture2D map = null, Color? emission = null)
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
        if (map != null)
        {
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", map);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", map);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        Color glow = emission ?? color;
        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", glow);
            if (glow.maxColorComponent > .001f) material.EnableKeyword("_EMISSION");
            else material.DisableKeyword("_EMISSION");
        }
        if (transparent)
        {
            // The template is an opaque URP Lit material: setting _Surface alone does not change
            // the blend state, so configure alpha blending explicitly for soft particle sprites.
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3000;
        }
        else
        {
            material.renderQueue = 2000;
        }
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

    // Every runtime material is private to its effect object; release them with the object so
    // sustained shelling never accumulates orphan materials.
    private static void AttachMaterialCleanup(GameObject host)
    {
        var renderers = host.GetComponentsInChildren<Renderer>(true);
        var owned = new List<Material>();
        foreach (var r in renderers)
        {
            var shared = r.sharedMaterial;
            if (shared && !owned.Contains(shared)) owned.Add(shared);
        }
        if (owned.Count == 0) return;
        var cleanup = host.AddComponent<RuntimeMaterialCleanup>();
        cleanup.materials = owned.ToArray();
    }

    private sealed class RuntimeMaterialCleanup : MonoBehaviour
    {
        public Material[] materials;
        private void OnDestroy()
        {
            if (materials == null) return;
            for (int i = 0; i < materials.Length; ++i)
                if (materials[i]) Destroy(materials[i]);
            materials = null;
        }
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
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration));
            // A short white-hot flash followed by a weaker orange bounce reads as local
            // illumination on the environment instead of a constant emissive orb.
            float flash = 1f - Mathf.SmoothStep(0f, .18f, t);
            float warm = 1f - Mathf.SmoothStep(.08f, 1f, t);
            if (target != null) target.intensity = initial * (.78f * flash + .22f * warm);
            if (t >= 1f && target != null) target.enabled = false;
        }
    }

    private sealed class ShockwavePulse : MonoBehaviour
    {
        public float duration;
        public float maxScale;
        public Renderer target;
        public Color baseColor = new Color(.7f, .34f, .16f, .18f);
        private float elapsed;
        private MaterialPropertyBlock block;
        private void Awake() { block = new MaterialPropertyBlock(); }
        private void Update()
        {
            elapsed += Time.deltaTime;
            var t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration));
            float expand = 1f - Mathf.Pow(1f - t, 2.4f);
            transform.localScale = new Vector3(maxScale * (1.18f + .12f * t), maxScale * (.58f + .08f * t), 1f) * Mathf.Lerp(.12f, 1f, expand);
            if (target != null)
            {
                target.GetPropertyBlock(block);
                Color color = baseColor;
                color.a *= (1f - Mathf.SmoothStep(.08f, 1f, t)) * .72f;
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
            float k = 1f - Mathf.Clamp01(elapsed / Mathf.Max(.5f, duration));
            var alpha = .88f * Mathf.Pow(k, 1.35f);
            if (target != null)
            {
                target.GetPropertyBlock(block);
                var color = new Color(.13f, .085f, .055f, alpha);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                target.SetPropertyBlock(block);
            }
            if (elapsed >= duration) Destroy(gameObject);
        }
    }
}
