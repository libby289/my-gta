using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reuse the actual exterior meshes, UVs and material slots, including non-readable
/// imported FBXs. Only a damaged shell needs fracture materials, only a falling one needs cuts.</summary>
public sealed class CampusDestructibleBuilding : CampusDestructibleObject
{
    private static readonly int Slice = Shader.PropertyToID("_Slice");
    private static readonly int[] Scar = { Shader.PropertyToID("_StrikeA"), Shader.PropertyToID("_StrikeB"), Shader.PropertyToID("_StrikeC") };
    private readonly Dictionary<Material, Material> finishes = new();
    private readonly Dictionary<MeshRenderer, Material[]> original = new();
    private readonly Vector4[] strikes = new Vector4[3];
    private int cursor;
    private Bounds bounds;
    private Coroutine collapse;

    // A local breach, not a global wash over every window, letter and unrelated wall.
    protected override void UpdateDamageMaterial(float fraction) { }

    private void BindShell()
    {
        var shader = Resources.Load<Shader>("CampusFracture");
        bool started = false;
        foreach (var state in rendererStates)
        {
            if (!state.enabled || state.renderer is not MeshRenderer r || !r || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
            if (!started) { bounds = r.bounds; started = true; }
            else bounds.Encapsulate(r.bounds);
            if (!shader || !shader.isSupported) continue;
            var source = r.sharedMaterials;
            var damaged = (Material[])source.Clone();
            bool modified = false;
            for (int i = 0; i < source.Length; i++)
            {
                var m = source[i];
                if (!m || !m.HasProperty("_BaseColor")) continue;
                if (!finishes.TryGetValue(m, out var copy))
                {
                    copy = new Material(shader) { name = "Fracture · " + m.name, hideFlags = HideFlags.DontSave };
                    copy.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                    if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"))
                    {
                        copy.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                        copy.SetTextureScale("_BaseMap", m.GetTextureScale("_BaseMap"));
                        copy.SetTextureOffset("_BaseMap", m.GetTextureOffset("_BaseMap"));
                    }
                    if (m.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", m.GetFloat("_Smoothness"));
                    if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION"))
                    {
                        copy.SetColor("_EmissionColor", m.GetColor("_EmissionColor"));
                        if (m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap"))
                            copy.SetTexture("_EmissionMap", m.GetTexture("_EmissionMap"));
                    }
                    finishes.Add(m, copy);
                }
                modified = true;
                damaged[i] = copy;
            }
            if (!modified) continue;
            original.Add(r, source);
            r.sharedMaterials = damaged;
        }
    }

    protected override void OnStrike(Vector3 point, Vector3 normal, float damage)
    {
        if (original.Count == 0) BindShell();
        float radius = Mathf.Clamp(Mathf.Sqrt(damage) * .176f, .42f, 3.6f);
        int slot = -1;
        for (int i = 0; i < strikes.Length; ++i)
            if (strikes[i].w > 0 && ((Vector3)strikes[i] - point).sqrMagnitude < radius * radius)
            {
                slot = i;
                radius = Mathf.Min(5.7f, strikes[i].w + radius * .58f);
                break;
            }
        if (slot < 0) slot = cursor++ % strikes.Length;
        strikes[slot] = new Vector4(point.x, point.y, point.z, radius);
        foreach (var copy in finishes.Values)
        {
            copy.SetVector(Scar[slot], strikes[slot]);
            copy.SetFloat("_StrikeTime", Time.time);
        }
        if (!IsDestroyed) return;
        var manager = CampusDestructionManager.Instance;
        if (manager) CampusRubble.Collapse(manager.Effects, bounds, point, CampusRubble.Stone);
        var view = Camera.main;
        if (original.Count == 0 || !view || bounds.SqrDistance(view.transform.position) > 650f * 650f)
        {
            ReleaseShell();
            return;
        }
        collapse = StartCoroutine(Fall(point));
    }

    private IEnumerator Fall(Vector3 point)
    {
        // The original colliders and renderers have been retired by ApplyDestroyedState.
        // Section masks meet at identical world coordinates until the impact wave arrives.
        bool alongX = bounds.size.x >= bounds.size.z;
        float extent = Mathf.Max(1f, alongX ? bounds.size.x : bounds.size.z);
        float low = alongX ? bounds.min.x : bounds.min.z;
        float height = Mathf.Max(1f, bounds.size.y);
        int count = Mathf.Clamp(Mathf.CeilToInt(extent / 17f), 3, 6);
        float delay = Mathf.Clamp(height * .017f, .42f, .86f);
        float duration = .93f + Mathf.Clamp01(height / 55f) * .62f;
        foreach (var copy in finishes.Values)
        {
            copy.SetVector("_Envelope", new Vector4(low, extent, Mathf.Max(0f, bounds.min.y), height));
            copy.SetVector("_Wave", new Vector4(Time.time, duration, delay, Mathf.Clamp01(((alongX ? point.x : point.z) - low) / extent)));
            copy.SetVector("_Axis", alongX ? Vector3.right : Vector3.forward);
        }
        var block = new MaterialPropertyBlock();
        foreach (var pair in original)
        {
            var source = pair.Key;
            if (!source || !source.gameObject.activeInHierarchy || !source.TryGetComponent<MeshFilter>(out var mf)) continue;
            var aabb = source.bounds;
            var materials = source.sharedMaterials;
            var localBounds = source.localBounds;
            // Expand culling for falling roofs and ornaments; keep the original mesh untouched.
            localBounds.Expand(2f * height / Mathf.Max(.001f, source.transform.lossyScale.magnitude * .577f));
            for (int i = 0; i < count; i++)
            {
                float left = low + extent * i / count;
                float right = low + extent * (i + 1) / count;
                if ((alongX ? aabb.max.x : aabb.max.z) < left - 2f || (alongX ? aabb.min.x : aabb.min.z) > right + 2f) continue;
                var section = new GameObject("Section " + i);
                section.transform.SetParent(source.transform, false);
                section.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var renderer = section.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.localBounds = localBounds;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                block.SetVector(Slice, new Vector4(i, count, (i % 2 == 0 ? 1 : -1), (i * 13 % 7) * .015f));
                renderer.SetPropertyBlock(block);
                sections.Add(section);
            }
        }
        yield return new WaitForSeconds(duration + delay + .18f);
        collapse = null;
        ReleaseShell();
    }

    private readonly List<GameObject> sections = new();
    private void ReleaseShell()
    {
        if (collapse != null) StopCoroutine(collapse);
        collapse = null;
        foreach (var part in sections) if (part) { part.SetActive(false); Destroy(part); }
        sections.Clear();
        foreach (var entry in original) if (entry.Key) entry.Key.sharedMaterials = entry.Value;
        original.Clear();
        foreach (var material in finishes.Values) if (material) Destroy(material);
        finishes.Clear();
        System.Array.Clear(strikes, 0, strikes.Length);
        cursor = 0;
    }

    protected override void OnResetState() => ReleaseShell();
    protected override void OnDisable()
    {
        if (IsDestroyed) ReleaseShell();
        base.OnDisable();
    }
    private void OnDestroy() => ReleaseShell();
}
