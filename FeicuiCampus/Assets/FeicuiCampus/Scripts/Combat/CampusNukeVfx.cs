using UnityEngine;
using UnityEngine.Rendering;
using Shape = FeicuiCampus.Combat.RocketFXBatch.Shape;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// 游戏内虚构的“核爆”一次性表现：全程序化、无外部资源，播完自动清理。
    /// 火球复用 CampusDestructionVfx.CreateBlast，蘑菇云/尘环/冲击波环用 RocketFXBatch 的同一套
    /// 池化网格材质，另有半球冲击壳、瞬时强光、全屏白闪、相机短震和程序合成的低频轰鸣。
    /// 仅做游戏视觉表现，不含现实武器或爆炸物参数。
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(300)] // after CampusPlayer (100) and the HUD (150): shake is the last camera edit of the frame.
    public sealed class CampusNukeVfx : MonoBehaviour
    {
        public const float Duration = 8f;
        private const int Rate = 22050;
        private const float DomeSpan = .66f;

        private static AudioClip sharedRumble;

        private RocketFXBatch batch;
        private Transform dome;
        private Renderer domeRenderer;
        private Material domeMaterial;
        private MaterialPropertyBlock domeBlock;
        private Light flashLight;
        private Vector3 origin;
        private float startedAt;
        private float seed;
        private bool playing;
        private bool cleaned;

        public bool IsPlaying => playing;
        public Vector3 Origin => origin;
        public float Elapsed => Mathf.Max(0f, Time.time - startedAt);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => sharedRumble = null;

        public static CampusNukeVfx Play(Vector3 point)
        {
            var host = new GameObject("Campus Nuke VFX");
            host.transform.position = point;
            var fx = host.AddComponent<CampusNukeVfx>();
            fx.Begin(point);
            return fx;
        }

        private void Begin(Vector3 point)
        {
            origin = point;
            startedAt = Time.time;
            playing = true;
            seed = Mathf.Repeat(point.x * .0137f + point.z * .0219f, 1f);
            BuildBlast(point);
            BuildPlume(point);
            BuildDome(point);
            BuildLight(point);
            PlayRumble();
            CampusCombatAudio.PlayNukeCrack(point);
            // One shared camera shake owner for every explosion in the game; the nuke's is the
            // longest and strongest, attenuated over the whole campus.
            CampusCameraShake.ShakeAt(point, 1f, 700f, 3f);
            Draw(0f);
        }

        // ---------------------------------------------------------------- construction

        private static void BuildBlast(Vector3 point)
        {
            var profile = new CampusDestructionVfx.BlastProfile
            {
                scale = 8.5f,
                lifetime = 5.4f,
                fireColor = new Color(1f, .58f, .2f, 1f),
                smokeColor = new Color(.21f, .18f, .16f, .88f),
                dustColor = new Color(.55f, .46f, .37f, .62f),
                debrisColor = new Color(.26f, .23f, .2f, 1f),
                lightIntensity = 40f,
                lightRange = 40f,
                debrisAmount = 1.25f
            };
            CampusDestructionVfx.CreateBlast(point, Vector3.up, profile);
        }

        private void BuildPlume(Vector3 point)
        {
            var root = new GameObject("Nuke Plume");
            root.transform.SetParent(transform, false);
            root.transform.position = point; // RocketFXBatch vertices are relative to this pivot.
            batch = new RocketFXBatch(root);
        }

        private void BuildDome(Vector3 point)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Nuke Shock Dome";
            var collider = go.GetComponent<Collider>();
            if (collider)
            {
                collider.enabled = false;
                Destroy(collider);
            }
            go.transform.SetParent(transform, false);
            go.transform.position = point + Vector3.up * 2f;
            go.transform.localScale = Vector3.one * 8f;
            domeRenderer = go.GetComponent<Renderer>();
            if (domeRenderer)
            {
                domeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                domeRenderer.receiveShadows = false;
                domeMaterial = MakeDomeMaterial(new Color(1f, .84f, .62f, .5f));
                if (domeMaterial != null) domeRenderer.sharedMaterial = domeMaterial;
            }
            dome = go.transform;
            domeBlock = new MaterialPropertyBlock();
        }

        private void BuildLight(Vector3 point)
        {
            var go = new GameObject("Nuke Flash Light");
            go.transform.SetParent(transform, false);
            go.transform.position = point + Vector3.up * 16f;
            flashLight = go.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.shadows = LightShadows.None;
            flashLight.color = new Color(1f, .94f, .84f);
            flashLight.range = 160f;
            flashLight.intensity = 172f;
        }

        private void PlayRumble()
        {
            if (!sharedRumble) sharedRumble = SynthesizeRumble();
            if (!sharedRumble) return;
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // heard campus-wide, matching the flash
            source.loop = false;
            source.volume = .9f;
            source.priority = 0;
            source.PlayOneShot(sharedRumble, 1f);
        }

        // Low, rolling synthetic rumble: brown-noise bed, gliding sub-bass swell and a short crack.
        private static AudioClip SynthesizeRumble()
        {
            const float seconds = 5.8f;
            int samples = Mathf.RoundToInt(Rate * seconds);
            var pcm = new float[samples];
            uint state = 0x9E3779B9u;
            float brown = 0f, deep = 0f, slow = 0f, phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                float white = (state & 0xFFFFFF) / 8388607.5f - 1f; // [-1, 1)
                float t = i / (float)Rate;
                float u = i / (float)samples;
                brown = brown * .9972f + white * .03f;
                deep += .01f * (white - deep);
                slow += .0025f * (white - slow);
                float hz = 24f + 52f * Mathf.Exp(-t * .42f);
                phase += 2f * Mathf.PI * hz / Rate;
                float sub = Mathf.Sin(phase) * (.55f + .45f * Mathf.Sin(t * 5.1f + .7f));
                float crack = white * Mathf.Exp(-t * 22f);
                float rumble = brown * 1.7f + (deep - slow) * 9f;
                float swell = Mathf.Min(1f, t * 12f) * Mathf.Pow(1f - u, 1.55f);
                float body = (rumble * 1.25f + sub * .5f + crack * .95f) * swell;
                float edge = Mathf.Clamp01(Mathf.Min(i, samples - 1 - i) / (Rate * .004f));
                pcm[i] = edge * body / (1f + Mathf.Abs(body) * .45f) * 1.05f;
            }
            var clip = AudioClip.Create("Campus Nuke Rumble", samples, 1, Rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        // Runtime transparent glow material cloned from the project's own emissive URP Lit template.
        private static Material MakeDomeMaterial(Color color)
        {
            Material template = Resources.Load<Material>("FeicuiLitEmissive");
            Material material;
            if (template != null && template.shader != null) material = new Material(template);
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                    Shader.Find("Universal Render Pipeline/Unlit") ??
                    Shader.Find("Sprites/Default") ?? Shader.Find("Hidden/InternalErrorShader");
                material = shader != null ? new Material(shader) : null;
            }
            if (material == null) return null;
            material.name = "Nuke Shock Dome";
            material.hideFlags = HideFlags.DontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(1.6f, 1.05f, .62f));
            }
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        // ---------------------------------------------------------------- per-frame

        private void LateUpdate()
        {
            if (!playing) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float t = Time.time - startedAt;
            Draw(t);
            if (t >= Duration) Finish();
        }

        private void Draw(float t)
        {
            DrawPlume(t);
            DrawDome(t);
            DrawLight(t);
        }

        private static float Fade(float t) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
        private static float Expand(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }
        private static Color32 Opacity(Color c, float a)
        {
            c.a *= Mathf.Clamp01(a);
            return c;
        }
        private static float Rand(int i, int salt)
        {
            float v = Mathf.Sin((i + 1) * 12.9898f + salt * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        private void DrawPlume(float t)
        {
            if (batch == null) return;
            Vector3 ground = origin;
            Vector3 up = Vector3.up;
            batch.Begin(ground);

            // 1. Ground shock rings racing outward along the terrain plane.
            if (t < 1.3f)
            {
                float q = t / 1.3f;
                float radius = (16f + 170f * Expand(q)) * 1.12f;
                batch.Ring(ground + up * .55f, Vector3.right, Vector3.forward, radius, q,
                    Opacity(new Color(1f, .86f, .66f), .95f * Mathf.Pow(1f - q, 1.4f)));
            }
            if (t < 2.6f)
            {
                float q = t / 2.6f;
                float radius = (10f + 250f * Expand(q)) * 1.12f;
                batch.Ring(ground + up * .4f, Vector3.right, Vector3.forward, radius, q,
                    Opacity(new Color(1f, .72f, .46f), .55f * Mathf.Pow(1f - q, 1.6f)));
            }
            // Mach-stem ring: a tighter bright front trailing just behind the main shock.
            if (t > .12f && t < 1.45f)
            {
                float q = (t - .12f) / 1.33f;
                float radius = (11f + 138f * Expand(q)) * 1.12f;
                batch.Ring(ground + up * .47f, Vector3.right, Vector3.forward, radius, q,
                    Opacity(new Color(1f, .78f, .52f), .55f * Mathf.Pow(1f - q, 1.8f)));
            }
            // Wilson condensation ring: a pale horizontal ring climbing the stem as the plume rises.
            if (t > .55f && t < 3.2f)
            {
                float q = (t - .55f) / 2.65f;
                float radius = 10f + 46f * Expand(q);
                batch.Ring(ground + up * (18f + 62f * Expand(q)), Vector3.right, Vector3.forward, radius, q,
                    Opacity(new Color(.92f, .86f, .80f), .34f * Mathf.Sin(Mathf.Clamp01(q) * Mathf.PI)));
            }

            // Base surge: fast low dust racing out just outside the fireball in the first seconds.
            const int surge = 14;
            for (int i = 0; i < surge; i++)
            {
                float age = t - i * .03f;
                if (age < 0f || age >= 1.9f) continue;
                float a = age / 1.9f;
                float h = Rand(i, 41);
                float angle = (i + Rand(i, 42) * .7f) * (Mathf.PI * 2f / surge);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float reach = 8f + (52f + 30f * h) * Expand(a);
                Vector3 p = ground + dir * reach + up * (1.5f + 5f * a + 2f * h);
                float puff = 5f + 13f * Expand(a);
                Color tint = Color.Lerp(new Color(.66f, .56f, .46f), new Color(.45f, .39f, .34f), h);
                batch.Puff(Shape.Smoke, p, puff, a, Rand(i, 43), Opacity(tint, .55f * Fade(a) * Mathf.Clamp01(age * 7f)));
            }

            // 2. Ground dust ring: low puffs sprinting outward and lifting.
            const int dust = 20;
            for (int i = 0; i < dust; i++)
            {
                float age = t - i * .065f;
                if (age < 0f) continue;
                float life = 3.6f + 1.3f * Rand(i, 1);
                float a = age / life;
                if (a >= 1f) continue;
                float h = Rand(i, 2);
                float angle = (i + Rand(i, 3) * .8f) * (Mathf.PI * 2f / dust);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float reach = 14f + (92f + 62f * h) * Expand(a);
                Vector3 p = ground + dir * reach + up * (2f + 11f * a + 3f * h);
                float puff = 8f + 27f * Expand(a);
                Color tint = Color.Lerp(new Color(.52f, .47f, .42f), new Color(.33f, .29f, .26f), h);
                batch.Puff(Shape.Smoke, p, puff, a, Rand(i, 4), Opacity(tint, .68f * Fade(a) * Mathf.Clamp01(age * 6f)));
            }

            // 3. Stem: thick soot column climbing out of the fireball.
            const int stem = 32;
            for (int i = 0; i < stem; i++)
            {
                float age = t - (.04f + i * .11f);
                if (age < 0f || age >= 4.5f) continue;
                float a = age / 4.5f;
                float h = Rand(i, 11);
                float rise = 22f * age * (1f - .042f * age);
                float sway = 3.2f * Mathf.Sin(age * 1.7f + h * 6.28f);
                Vector3 p = ground + up * (3f + rise) + new Vector3(
                    Mathf.Cos(h * 6.28f) * sway + (h - .5f) * 7f,
                    0f,
                    Mathf.Sin(h * 6.28f) * sway + (Rand(i, 12) - .5f) * 7f);
                float puff = 5.5f + 2.9f * age;
                float alpha = .86f * Mathf.Clamp01(age * 8f) * Fade(Mathf.Clamp01((a - .6f) / .4f));
                Color tint = Color.Lerp(new Color(.2f, .17f, .155f), new Color(.4f, .36f, .33f), a);
                batch.Puff(Shape.Smoke, p, puff, Mathf.Clamp01(a * 1.15f), Rand(i, 13), Opacity(tint, alpha));
            }

            // 4. Cap: rolling crown spreading above the stem.
            const int cap = 15;
            for (int j = 0; j < cap; j++)
            {
                float age = t - (1.05f + j * .082f);
                if (age < 0f || age >= 5.75f) continue;
                float a = age / 5.75f;
                float h = Rand(j, 21);
                float angle = j == 0 ? 0f : (j - 1) * 2.399963f + seed * 6.28f;
                float spread = j == 0 ? 0f : 9f + 7f * h;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float reach = spread + (j == 0 ? 4f : 29f + 7f * Rand(j, 22)) * Expand(Mathf.Clamp01(a * 1.15f));
                Vector3 p = ground + up * (80f + 6f * h + 11f * Expand(a) + (j == 0 ? 8f : 0f)) + dir * reach;
                float puff = 11f + 23f * Expand(Mathf.Clamp01(a * 1.12f));
                float alpha = .92f * Mathf.Clamp01(age * 3.5f) * Fade(Mathf.Clamp01((a - .52f) / .48f));
                Color tint = Color.Lerp(new Color(.3f, .27f, .25f), new Color(.5f, .46f, .42f), Mathf.Clamp01(a * 1.3f));
                // Warm underside while the cap is still lit by the fireball below.
                tint = Color.Lerp(tint, new Color(.85f, .48f, .25f), .45f * Fade(a * 4f));
                batch.Puff(Shape.Smoke, p, puff, Mathf.Clamp01(a), Rand(j, 23), Opacity(tint, alpha));
            }

            // 5. Fireball: hot lobes swelling out of ground zero and cooling to soot.
            const int fire = 7;
            for (int k = 0; k < fire; k++)
            {
                float age = t - k * .04f;
                float life = 1.5f + .3f * Rand(k, 31);
                if (age < 0f || age >= life) continue;
                float q = age / life;
                float h = Rand(k, 32);
                float angle = k * 2.399963f + seed;
                Vector3 dir = k == 0 ? Vector3.zero : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (6f + 7f * h);
                Vector3 p = ground + up * (5f + 30f * Expand(q) + 4f * h) + dir * Expand(q);
                float puff = 10f + 32f * Expand(q);
                batch.Puff(Shape.Fire, p, puff, q, Rand(k, 33), Opacity(new Color(1f, .6f, .26f), .96f * Fade(q)));
            }

            // 6. White-hot core flare, drawn last on top of everything.
            float flare = Fade(t / .5f);
            if (flare > .01f)
                batch.Puff(Shape.Flare, ground + up * 8f, 46f + 30f * Expand(t / .5f), 0f, seed,
                    Opacity(new Color(1f, .9f, .72f), flare));
            batch.End();
        }

        private void DrawDome(float t)
        {
            if (!dome) return;
            if (t >= DomeSpan)
            {
                if (dome.gameObject.activeSelf) dome.gameObject.SetActive(false);
                return;
            }
            float q = t / DomeSpan;
            float radius = 6f + 74f * Expand(q);
            dome.localScale = Vector3.one * (radius * 2f);
            if (domeRenderer && domeMaterial != null)
            {
                var tint = new Color(1f, .84f, .62f, .62f * Mathf.Pow(1f - q, 1.7f));
                domeBlock.Clear();
                domeBlock.SetColor("_BaseColor", tint);
                domeBlock.SetColor("_Color", tint);
                Color glow = new Color(1.6f, 1.05f, .62f) * Mathf.Lerp(.6f, 2.4f, 1f - q);
                domeBlock.SetColor("_EmissionColor", glow);
                domeRenderer.SetPropertyBlock(domeBlock);
            }
        }

        private void DrawLight(float t)
        {
            if (!flashLight) return;
            float power = 150f * Mathf.Exp(-t * 7.5f) + 22f * Mathf.Exp(-t * .85f);
            bool lit = t < 7f && power > .6f;
            if (flashLight.enabled != lit) flashLight.enabled = lit;
            if (!lit) return;
            flashLight.intensity = power;
            flashLight.color = Color.Lerp(new Color(1f, .94f, .84f), new Color(1f, .56f, .26f), Mathf.Clamp01(t / 2.2f));
            flashLight.range = Mathf.Lerp(120f, 190f, Mathf.Clamp01(t / 6f));
        }

        // Full-screen white flash. IMGUI sits outside the UGUI hierarchy, so it never takes input
        // or touches the HUD canvases; the component is destroyed with the effect.
        private float FlashAlpha()
        {
            float t = Time.time - startedAt;
            if (t < 0f || t > .92f) return 0f;
            float fade = Mathf.Clamp01((t - .045f) / .875f);
            return .94f * Mathf.Pow(1f - fade, 2.4f);
        }

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            float alpha = FlashAlpha();
            if (alpha <= .004f) return;
            Color prior = GUI.color;
            GUI.color = new Color(1f, .975f, .92f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prior;
        }

        // ---------------------------------------------------------------- cleanup

        private void Finish()
        {
            if (!playing) return;
            playing = false;
            Cleanup();
            Destroy(gameObject);
        }

        private void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            if (flashLight) flashLight.enabled = false;
            if (batch != null)
            {
                batch.Dispose();
                batch = null;
            }
            if (domeMaterial) Destroy(domeMaterial);
            domeMaterial = null;
        }

        private void OnDestroy() => Cleanup();
    }
}
