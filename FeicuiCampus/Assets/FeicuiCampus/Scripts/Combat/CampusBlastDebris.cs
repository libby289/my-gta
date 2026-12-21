using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pooled near-field physics debris for explosions: a small number of broken masonry spalls
/// (the same chips the rubble system already uses) launched on ballistic arcs with real
/// collisions, tumbling and shrinking away after a few seconds. Hard-capped so rapid fire
/// can never flood the physics scene.
/// </summary>
public static class CampusBlastDebris
{
    private const int MaxActive = 28;
    private const int ShapeCount = 4;

    private sealed class Chunk : MonoBehaviour
    {
        public float life = 4f;
        private float born;
        private Vector3 restScale;

        private void Start()
        {
            born = Time.time;
            restScale = transform.localScale;
        }

        private void Update()
        {
            float age = Time.time - born;
            if (age > life - .45f)
                transform.localScale = restScale * Mathf.Clamp01((life - age) / .45f);
            if (age >= life) Destroy(gameObject);
        }
    }

    private static readonly List<Chunk> active = new();
    private static Mesh[] shapes;
    private static Material material;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        active.Clear();
        shapes = null;
        material = null;
    }

    private static void EnsureAssets()
    {
        if (shapes == null)
        {
            var masonry = new CampusRubble.Masonry();
            shapes = new Mesh[ShapeCount];
            for (int i = 0; i < ShapeCount; ++i)
                shapes[i] = masonry.Fragment(i, false);
        }
        if (material == null)
        {
            Material template = Resources.Load<Material>("FeicuiLit");
            if (template != null && template.shader != null)
            {
                material = new Material(template) { name = "Campus blast debris", hideFlags = HideFlags.DontSave };
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(.58f, .54f, .47f, 1f));
                if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(.58f, .54f, .47f, 1f));
                if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
            }
        }
    }

    private static void Prune()
    {
        for (int i = active.Count - 1; i >= 0; --i)
            if (!active[i]) active.RemoveAt(i);
    }

    public static void Scatter(Vector3 point, Vector3 normal, float scale, int count, Color tint)
    {
        if (count <= 0) return;
        Prune();
        count = Mathf.Min(count, MaxActive - active.Count);
        if (count <= 0) return;
        EnsureAssets();
        if (shapes == null || material == null) return;

        normal = normal.sqrMagnitude > .0001f ? normal.normalized : Vector3.up;
        float size = Mathf.Clamp(scale, .8f, 2.3f);
        for (int i = 0; i < count; ++i)
        {
            Mesh mesh = shapes[(i + active.Count) % shapes.Length];
            var go = new GameObject("Blast debris");
            go.transform.position = point + normal * (.14f + Random.value * .22f) + Random.insideUnitSphere * (.34f * size);
            go.transform.rotation = Random.rotation;
            float s = size * Random.Range(.72f, 1.42f);
            go.transform.localScale = new Vector3(s, s * Random.Range(.8f, 1.25f), s);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            var box = go.AddComponent<BoxCollider>();
            Bounds bounds = mesh.bounds;
            box.center = bounds.center;
            box.size = bounds.size * .94f;
            var body = go.AddComponent<Rigidbody>();
            body.mass = 3.2f * s * s;
            body.linearDamping = .12f;
            body.angularDamping = .4f;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            Vector3 radial = go.transform.position - point;
            radial -= normal * Vector3.Dot(radial, normal);
            radial = radial.sqrMagnitude > .01f ? radial.normalized
                : new Vector3(Random.value - .5f, 0f, Random.value - .5f).normalized;
            float push = Mathf.Sqrt(size);
            body.linearVelocity = radial * Random.Range(2.6f, 6.8f) * push + normal * Random.Range(2.4f, 5.8f) * push;
            body.angularVelocity = Random.insideUnitSphere * Random.Range(3f, 9f);
            var chunk = go.AddComponent<Chunk>();
            chunk.life = Random.Range(3.2f, 4.8f);
            active.Add(chunk);
        }
    }
}
