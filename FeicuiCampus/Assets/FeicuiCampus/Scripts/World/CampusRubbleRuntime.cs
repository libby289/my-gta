using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static CampusRubble;

/// <summary>One owner per effects root; no static scene references or per-piece behaviours.</summary>
[DisallowMultipleComponent, AddComponentMenu("")]
internal sealed class CampusRubbleRuntime : MonoBehaviour
{
    private const int Variants = 4;
    private const int MaxDust = 512, MaxChips = 480, MaxGlass = 288;
    private const int MaxPendingSites = 64, MaxPersistentPiles = 24, MaxPileColliders = 6;
    private readonly Masonry geometry = new Masonry();
    private readonly List<Object> owned = new List<Object>(72);
    private readonly List<Site> pending = new List<Site>(48);
    private readonly List<Plume> plumes = new List<Plume>(128);
    private readonly AudioSource[] voices = new AudioSource[8];
    private AudioClip crack, collapse, glassClip;
    private AudioSource glassVoice;
    private Material rubble, air;
    private ParticleSystem chunks, panes, dust;
    private Camera view;
    private Dice dice = new Dice(2719341);

    private struct Plume
    {
        internal Vector3 position, velocity;
        internal Color color;
        internal float due, size, life;
    }

    private T Own<T>(T asset) where T : Object
    {
        owned.Add(asset);
        return asset;
    }

    private void OnDestroy()
    {
        foreach (var voice in voices) if (voice) voice.Stop();
        if (glassVoice) glassVoice.Stop();
        foreach (var pile in piles) if (pile.mesh) Destroy(pile.mesh);
        foreach (var asset in owned) if (asset) Destroy(asset);
    }

    private GameObject Child(string label)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        return child;
    }

    private Vector3 Listener
    {
        get
        {
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            return view ? view.transform.position : Vector3.zero;
        }
    }

    // Precompute noise, chip meshes and PCM outside the impact frame. A reset only
    // discards persistent piles, not the scratch buffers or the audio/particle pools.
    internal void Prewarm()
    {
        Prepare();
        if (!chunks) chunks = Shards(false);
        if (!panes) panes = Shards(true);
        if (!crack) crack = CampusRubbleSound.RealClip(false) ?? Own(CampusRubbleSound.Synthesize(false));
        if (!collapse) collapse = CampusRubbleSound.RealClip(true) ?? Own(CampusRubbleSound.Synthesize(true));
        // Resources-backed clip: never Own it, so scene reset does not destroy the cached asset.
        if (!glassClip) glassClip = CampusRubbleSound.RealGlassClip();
    }

    private readonly List<(GameObject owner, Mesh mesh)> piles = new();
    private int pileColliderCount;
    internal void ClearSites()
    {
        enabled = false;
        pending.Clear();
        plumes.Clear();
        foreach (var voice in voices) if (voice) voice.Stop();
        if (glassVoice) glassVoice.Stop();
        foreach (var fx in new[] { chunks, panes, dust })
            if (fx) fx.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (var pile in piles)
        {
            if (pile.mesh) Destroy(pile.mesh);
            if (!pile.owner) continue;
            pile.owner.SetActive(false);
            Destroy(pile.owner);
        }
        piles.Clear();
        pileColliderCount = 0;
    }

    private void Prepare()
    {
        if (rubble) return;
        // Resources keeps these runtime-only shaders in the Windows player without a settings edit.
        var grain = Own(Grain());
        rubble = Own(new Material(Resources.Load<Shader>("CampusRubble")) { name = "Campus • fractured masonry" });
        air = Own(new Material(Resources.Load<Shader>("CampusRubbleAir")) { name = "Campus • dust and glazing" });
        rubble.SetTexture("_Grain", grain);
        air.SetTexture("_Grain", grain);
        dust = Emitter("Mineral dust", MaxDust, null, air);
    }

    // RG = billows and grit, BA = chipped cell seams and individual stone tone. All mipmapped.
    // Baking the nearest two quarry cells avoids a cellular-noise search on every shaded pixel.
    private static Texture2D Grain()
    {
        const int side = 128;
        var texture = new Texture2D(side, side, TextureFormat.RGBA32, true, true)
        {
            name = "Rubble • aggregate and silt", wrapMode = TextureWrapMode.Mirror, filterMode = FilterMode.Trilinear
        };
        var pixels = new Color32[side * side];
        var noise = new Dice(165837);
        for (int i = 0; i < pixels.Length; ++i)
        {
            float u = i % side * .051f, v = i / side * .051f;
            float f = .54f * Mathf.PerlinNoise(u, v) + .28f * Mathf.PerlinNoise(u * 2.3f, v * 2.3f)
                      + .18f * Mathf.PerlinNoise(u * 5.6f, v * 5.6f);
            float x = (i % side) / 10f, y = (i / side) / 10f;
            float near = 10, next = 10, tone = 0;
            for (int z = (int)y - 1; z <= (int)y + 1; ++z)
            for (int j = (int)x - 1; j <= (int)x + 1; ++j)
            {
                var cell = new Dice(j * 73856093 ^ z * 19349663 ^ 84667);
                float dx = x - j - cell.Range(.14f, .86f), dy = y - z - cell.Range(.14f, .86f);
                float d = dx * dx + dy * dy;
                if (d < near) { next = near; near = d; tone = cell.Unit(); }
                else if (d < next) next = d;
            }
            pixels[i] = new Color(f, noise.Unit(), Mathf.Clamp01((next - near) * 6), tone);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    private ParticleSystem Shards(bool glass)
    {
        var meshes = new Mesh[Variants];
        for (int i = 0; i < meshes.Length; ++i) meshes[i] = Own(geometry.Fragment(i, glass));
        return Emitter(glass ? "Glazing" : "Spalls", glass ? MaxGlass : MaxChips, meshes, glass ? air : rubble);
    }

    private ParticleSystem Emitter(string label, int cap, Mesh[] meshes, Material material)
    {
        bool cloud = meshes == null;
        var ps = Child(label).AddComponent<ParticleSystem>();
        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 4;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = cap;
        main.startRotation3D = !cloud;
        main.gravityModifier = cloud ? 0 : 1.22f;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = cloud ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Mesh;
        renderer.sharedMaterial = material;
        renderer.applyActiveColorSpace = false; // both shaders linearize vertex colours once
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        // Particle vertex animation is driven by Shuriken/_Time, not by a Transform.
        // Camera motion vectors therefore describe the wrong history and cause temporal
        // shimmer/ghosting in the high-quality URP path. Keep these effects out of TAA
        // motion reprojection until a dedicated previous-frame particle pass exists.
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.sortMode = material == air ? ParticleSystemSortMode.Distance : ParticleSystemSortMode.None;
        var streams = new List<ParticleSystemVertexStream>(5)
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
        };
        if (cloud) streams.Add(ParticleSystemVertexStream.StableRandomX); // UV.z, independent of the colour ramp
        renderer.SetActiveVertexStreams(streams);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        if (!cloud)
        {
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.SetMeshes(meshes);
            // Only Shuriken sees this mathematical y=0 bounce plane. No Physics colliders or messages.
            var bounce = ps.collision;
            bounce.type = ParticleSystemCollisionType.Planes;
            bounce.AddPlane(transform);
            bounce.bounce = .32f;
            bounce.dampen = .42f;
            bounce.lifetimeLoss = .10f;
            bounce.radiusScale = .52f;
            bounce.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(.68f, 1, 1, 0));
            return ps;
        }

        renderer.maxParticleSize = .72f;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(
            new Keyframe(0, .22f, 0, 2.8f), new Keyframe(.38f, .9f, .65f, .65f), new Keyframe(1, 1.28f)));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(new Color(.74f, .72f, .69f), 0), new GradientColorKey(Color.white, .57f) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.57f, .45f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = velocity.y = velocity.z = 0;
        velocity.speedModifier = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, .72f, .16f));
        var noise = ps.noise;
        noise.enabled = true;
        noise.quality = ParticleSystemNoiseQuality.Medium;
        noise.strength = .34f;
        noise.frequency = .46f;
        noise.scrollSpeed = .38f;
        return ps;
    }

    // Back off as the shared buffers fill instead of letting the first few hits consume every slot.
    private static int Burst(float requested, int used, int capacity)
    {
        int free = Mathf.Max(0, capacity - used);
        return Mathf.Min(free, Mathf.CeilToInt(requested * free / capacity));
    }

    internal void Strike(Vector3 hit, Vector3 normal, float scale, Color masonry, bool allowGlass)
    {
        if (!gameObject.activeInHierarchy) return;
        Prepare();
        if (!chunks) chunks = Shards(false);
        if (!panes) panes = Shards(true);
        float distance = Vector3.Distance(Listener, hit);
        float detail = Mathf.Lerp(1, .18f, Mathf.InverseLerp(30, 155, distance));
        Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) > .9f ? Vector3.right : Vector3.up).normalized;
        Vector3 binormal = Vector3.Cross(normal, tangent);
        int chips = Burst((9 + 19 * scale) * detail, chunks.particleCount, MaxChips);
        int glass = allowGlass ? Burst((5 + 11 * scale) * detail, panes.particleCount, MaxGlass) : 0;
        float turn = dice.Range(0, 6.28f);
        if (!chunks.isPlaying) chunks.Play(false);
        if (!panes.isPlaying) panes.Play(false);
        for (int i = 0; i < chips + glass; ++i)
        {
            bool window = i >= chips;
            turn += 2.399963f;
            Vector3 spoke = Mathf.Cos(turn) * tangent + Mathf.Sin(turn) * binormal;
            float weight = dice.Unit();
            float diameter = scale * (window ? dice.Range(.063f, .265f) : .046f + .345f * weight * weight);
            float speed = dice.Range(4.5f, 11.5f) * Mathf.Sqrt(scale) * (window ? 1.25f : 1.12f - .43f * weight);
            Color tint = window ? Color.Lerp(Glass, new Color(.82f, .94f, .96f), dice.Unit()) :
                Color.Lerp(masonry, dice.Unit() < .3f ? Brick : Stone, dice.Unit()) * dice.Range(.67f, 1.08f);
            tint.a = 1;
            var shard = new ParticleSystem.EmitParams
            {
                position = hit + normal * (.04f + .35f * diameter) + spoke * dice.Range(0, .32f) * scale,
                velocity = speed * (normal * dice.Range(.32f, .94f) + spoke * dice.Range(.24f, .96f)) + Vector3.up * (speed * .36f),
                startColor = tint, startSize = diameter, startLifetime = dice.Range(.76f, 1.73f) + .23f * scale,
                meshIndex = i % Variants,
                rotation3D = new Vector3(dice.Range(0, 360), dice.Range(0, 360), dice.Range(0, 360)),
                angularVelocity3D = new Vector3(dice.Range(-1, 1), dice.Range(-1, 1), dice.Range(-1, 1)) * (window ? 1160 : 660)
            };
            (window ? panes : chunks).Emit(shard, 1);
        }
        int puffs = Burst((5 + 6 * scale) * detail, dust.particleCount + plumes.Count, MaxDust);
        for (int i = 0; i < puffs; ++i)
        {
            Vector3 sideways = dice.Range(-1, 1) * tangent + dice.Range(-1, 1) * binormal;
            Puff(new Plume
            {
                position = hit + scale * (.10f * normal + .52f * sideways),
                velocity = scale * (normal * dice.Range(.7f, 3.2f) + sideways * 1.84f + Vector3.up * .84f),
                color = masonry, size = scale * dice.Range(1.25f, 3.65f), life = dice.Range(.77f, 1.85f)
            });
        }
        Sound(hit, scale / 1.8f, false);
        if (glass > 0) GlassSound(hit, scale, glass);
    }

    // A short recorded glass crack layered over the stone hit when this strike threw panes.
    // Kept on its own source so it can ring alongside the crack/collapse pool without stealing a voice.
    private void GlassSound(Vector3 at, float scale, int shards)
    {
        if (!glassClip) return;
        float range = 34f + 46f * scale;
        float distance = Vector3.Distance(Listener, at);
        if (distance >= range) return;
        if (!glassVoice)
        {
            glassVoice = Child("Rubble • glass break").AddComponent<AudioSource>();
            glassVoice.playOnAwake = false;
            glassVoice.spatialBlend = 1;
            glassVoice.dopplerLevel = 0;
            glassVoice.rolloffMode = AudioRolloffMode.Linear;
        }
        float weight = Mathf.Clamp01(shards / 16f);
        glassVoice.Stop();
        glassVoice.transform.position = at;
        glassVoice.clip = glassClip;
        glassVoice.minDistance = 3f;
        glassVoice.maxDistance = range;
        glassVoice.volume = (.15f + .22f * weight) * (1f - distance / range);
        glassVoice.pitch = dice.Range(.95f, 1.09f) * (1.18f - .20f * Mathf.Clamp01(scale));
        glassVoice.Play();
    }

    private void Puff(Plume puff)
    {
        if (!dust.isPlaying) dust.Play(false);
        Color tint = Color.Lerp(puff.color, Stone, dice.Range(.56f, .94f)) * dice.Range(.8f, 1.09f);
        tint.a = dice.Range(.48f, .76f);
        dust.Emit(new ParticleSystem.EmitParams
        {
            position = puff.position, velocity = puff.velocity, startLifetime = puff.life, startColor = tint,
            startSize = puff.size, rotation = dice.Range(0, 360), angularVelocity = dice.Range(-32, 32)
        }, 1);
    }

    internal void Enqueue(Site site)
    {
        // Nuke events can register hundreds of structures. Keep the nearest visual sites
        // rather than allowing an unbounded queue to allocate for the entire campus.
        if (pending.Count >= MaxPendingSites)
        {
            Vector3 eye = Listener;
            float incoming = (site.origin - eye).sqrMagnitude;
            int farthest = -1;
            float farthestDistance = incoming;
            for (int i = 0; i < pending.Count; ++i)
            {
                float distance = (pending[i].origin - eye).sqrMagnitude;
                if (distance > farthestDistance)
                {
                    farthestDistance = distance;
                    farthest = i;
                }
            }
            if (farthest < 0) return;
            pending[farthest] = site;
        }
        else pending.Add(site);
        enabled = true;
    }

    private void LateUpdate()
    {
        float now = Time.time;
        // Prioritize nearby lots. The cap bounds one-frame work, never the number of permanent heaps.
        for (int budget = 2; budget > 0 && pending.Count > 0; --budget)
        {
            Prepare();
            Vector3 eye = Listener;
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < pending.Count; ++i)
            {
                float dist = (pending[i].origin - eye).sqrMagnitude;
                if (dist < best) { best = dist; nearest = i; }
            }
            Begin(pending[nearest], now, Mathf.Sqrt(best));
            pending.RemoveAt(nearest);
        }
        for (int i = plumes.Count - 1; i >= 0; --i)
        {
            if (plumes[i].due > now) continue;
            Puff(plumes[i]);
            plumes[i] = plumes[plumes.Count - 1];
            plumes.RemoveAt(plumes.Count - 1);
        }
        if (pending.Count == 0 && plumes.Count == 0) enabled = false;
    }

    private void Begin(Site site, float start, float distance)
    {
        // The nearest sites are dequeued first. Once the persistent budget is full,
        // retain the already-visible heaps and keep later distant events as dust/audio only.
        bool keepHeap = piles.Count < MaxPersistentPiles;
        Mesh settledMesh = null;
        if (keepHeap)
        {
            var heap = Child("Rubble • settled footprint");
            heap.layer = gameObject.layer;
            heap.transform.localPosition = site.origin;
            var filter = heap.AddComponent<MeshFilter>();
            settledMesh = filter.sharedMesh = geometry.Pile(site, start);
            piles.Add((heap, settledMesh));
            var renderer = heap.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = rubble;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            // The settled heap is also vertex-animated while it settles. Camera vectors would
            // treat the whole object as a rigid transform and make the high-quality temporal
            // pass flash around the moving surface, so opt it out just like the shards.
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (distance < 110f && pileColliderCount < MaxPileColliders)
            {
                // A generated, readable mesh gives nearby rubble a real footprint without
                // paying for colliders on every distant destruction event. It is intentionally
                // capped because a nuke can enqueue many buildings at once.
                var pileCollider = heap.AddComponent<MeshCollider>();
                pileCollider.sharedMesh = settledMesh;
                pileCollider.convex = false;
                pileColliderCount++;
            }
        }
        float span = Mathf.Sqrt(4 * site.half.x * site.half.z);
        float detail = Mathf.Lerp(1, .08f, Mathf.InverseLerp(75, 320, distance));
        Sound(site.origin + .54f * new Vector3(site.strike.x, site.peak, site.strike.z), site.mass, true);
        if (distance < 90f)
        {
            int physical = Mathf.Clamp(Mathf.RoundToInt(2f + site.mass * 7f * detail), 2, 9);
            CampusBlastDebris.Scatter(site.origin + Vector3.up * Mathf.Max(.35f, site.peak * .42f), Vector3.up,
                Mathf.Clamp(.72f + site.peak * .42f, .8f, 2.15f), physical, site.wall);
        }

        int count = Burst(Mathf.Min(62, 6 + span * 1.18f) * detail, dust.particleCount + plumes.Count, MaxDust - 80);
        for (int i = 0; i < count; ++i)
        {
            float u = dice.Range(-1, 1), v = dice.Range(-1, 1);
            bool apron = i % 3 != 0;
            if (apron)
            {
                if (dice.Unit() * (site.half.x + site.half.z) < site.half.x) v = Mathf.Sign(v);
                else u = Mathf.Sign(u);
            }
            float lift = dice.Range(.4f, 1.3f);
            Vector3 p = new Vector3(u * site.half.x * .93f, site.peak * lift, v * site.half.z * .93f);
            if (i == 0) p = new Vector3(.92f * site.strike.x, site.peak, .92f * site.strike.z);
            float phase = site.Phase(p);
            float size = Mathf.Max(.16f, site.peak * dice.Range(3.2f, 6.3f));
            Vector3 drift = new Vector3(u, apron ? .5f : 1.5f, v) * (size * dice.Range(.21f, .58f));
            plumes.Add(new Plume
            {
                position = site.origin + p, velocity = drift, size = size, color = site.wall,
                due = i == 0 ? start : start + site.duration * (.57f * phase + dice.Range(.01f, .39f)),
                life = dice.Range(1.13f, 1.95f) + site.mass * dice.Range(1.15f, 2.4f)
            });
        }
    }

    private void Sound(Vector3 at, float weight, bool falling)
    {
        float range = falling ? 60 + 158 * weight : 40 + 53 * weight;
        Vector3 eye = Listener;
        float distance = Vector3.Distance(eye, at);
        if (distance >= range) return;
        float volume = falling ? .41f + .32f * weight : .21f + .17f * weight;
        float weakest = volume * (1 - distance / range);
        AudioSource source = null;
        for (int i = 0; i < voices.Length; ++i)
        {
            if (!voices[i])
            {
                source = voices[i] = Child("Rubble • 3D voice").AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1;
                source.dopplerLevel = 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                break;
            }
            var other = voices[i];
            if (!other.isPlaying) { source = other; break; }
            float loudness = other.volume * (1 - Vector3.Distance(eye, other.transform.position) / other.maxDistance);
            if (loudness < weakest) { weakest = loudness; source = other; }
        }
        if (!source) return;
        bool longTail = falling && weight > .14f;
        if (longTail && !collapse) collapse = CampusRubbleSound.RealClip(true) ?? Own(CampusRubbleSound.Synthesize(true));
        if (!longTail && !crack) crack = CampusRubbleSound.RealClip(false) ?? Own(CampusRubbleSound.Synthesize(false));
        source.Stop();
        source.transform.position = at;
        source.clip = longTail ? collapse : crack;
        source.minDistance = falling ? 6 + 9 * weight : 3;
        source.maxDistance = range;
        source.volume = volume;
        source.pitch = dice.Range(.94f, 1.06f) * (longTail ? 1.41f - .48f * weight : falling ? .72f : 1.22f - .31f * weight);
        source.Play();
    }
}
