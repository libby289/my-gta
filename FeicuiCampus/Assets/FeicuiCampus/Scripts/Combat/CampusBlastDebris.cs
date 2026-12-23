using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pooled near-field physics debris for explosions: a small number of broken masonry spalls
/// launched on ballistic arcs with real collisions, tumbling and shrinking away after a few seconds.
/// Hard-capped so rapid fire can never flood the physics scene.
/// </summary>
public static class CampusBlastDebris
{
    private const int MaxActive = 28;
    private const int ShapeCount = 4;
    private const int MaxPooled = 28;

    private sealed class Chunk : MonoBehaviour
    {
        private Rigidbody body;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock propertyBlock;
        private float born;
        private float life;
        private Vector3 restScale;
        private bool landed;

        internal void SetupComponents()
        {
            body = GetComponent<Rigidbody>();
            meshRenderer = GetComponent<MeshRenderer>();
            propertyBlock = new MaterialPropertyBlock();
        }

        internal void Activate(Mesh mesh, Material sharedMaterial, PhysicsMaterial colliderMaterial,
            Vector3 position, Quaternion rotation, Vector3 scale, Vector3 velocity, Vector3 angularVelocity,
            float mass, float lifetime, Color tint, Transform parent)
        {
            transform.SetParent(parent, true);
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = scale;
            restScale = scale;
            life = lifetime;
            born = Time.time;
            landed = false;

            var filter = GetComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            meshRenderer.sharedMaterial = sharedMaterial;
            meshRenderer.enabled = true;
            meshRenderer.shadowCastingMode = ShadowCastingMode.On;
            meshRenderer.receiveShadows = true;
            propertyBlock.Clear();
            propertyBlock.SetColor("_BaseColor", tint);
            propertyBlock.SetColor("_Color", tint);
            meshRenderer.SetPropertyBlock(propertyBlock);

            var box = GetComponent<BoxCollider>();
            Bounds bounds = mesh.bounds;
            box.center = bounds.center;
            box.size = bounds.size * .94f;
            box.sharedMaterial = colliderMaterial;
            box.enabled = true;

            body.isKinematic = false;
            body.detectCollisions = true;
            body.mass = mass;
            body.linearDamping = .12f;
            body.angularDamping = .4f;
            body.maxAngularVelocity = 24f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = velocity;
            body.angularVelocity = angularVelocity;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float age = Time.time - born;
            if (age > life - .5f)
                transform.localScale = restScale * Mathf.Clamp01((life - age) / .5f);
            if (age >= life) ReturnToPool();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (landed || body == null || collision.relativeVelocity.sqrMagnitude < 2.25f) return;
            landed = true;
            // A masonry chip should slap, roll and settle rather than bounce like rubber.
            body.linearVelocity *= .34f;
            body.angularVelocity *= .42f;
            body.linearDamping = 1.25f;
            body.angularDamping = 1.8f;
        }

        private void ReturnToPool()
        {
            CampusBlastDebris.Recycle(this);
        }
    }

    private static readonly List<Chunk> active = new();
    private static readonly List<Chunk> idle = new();
    private static Mesh[] shapes;
    private static Material material;
    private static PhysicsMaterial colliderMaterial;
    private static Transform poolRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        active.Clear();
        idle.Clear();
        shapes = null;
        material = null;
        colliderMaterial = null;
        poolRoot = null;
    }

    private static void EnsureAssets()
    {
        if (poolRoot == null)
        {
            var root = new GameObject("Campus_BlastDebris_Pool");
            root.hideFlags = HideFlags.DontSave;
            poolRoot = root.transform;
        }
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
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null) material = new Material(shader) { name = "Campus blast debris", hideFlags = HideFlags.DontSave };
            }
        }
        if (colliderMaterial == null)
        {
            colliderMaterial = new PhysicsMaterial("Campus blast debris friction")
            {
                staticFriction = .72f,
                dynamicFriction = .64f,
                bounciness = .06f,
                frictionCombine = PhysicsMaterialCombine.Multiply,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }
    }

    private static void Prune()
    {
        for (int i = active.Count - 1; i >= 0; --i)
            if (!active[i]) active.RemoveAt(i);
        for (int i = idle.Count - 1; i >= 0; --i)
            if (!idle[i]) idle.RemoveAt(i);
    }

    private static Chunk CreateChunk()
    {
        var go = new GameObject("Blast debris");
        go.transform.SetParent(poolRoot, false);
        go.SetActive(false);
        go.AddComponent<MeshFilter>();
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.receiveShadows = true;
        go.AddComponent<BoxCollider>();
        go.AddComponent<Rigidbody>();
        var chunk = go.AddComponent<Chunk>();
        chunk.SetupComponents();
        return chunk;
    }

    private static Chunk Take()
    {
        while (idle.Count != 0)
        {
            int last = idle.Count - 1;
            Chunk chunk = idle[last];
            idle.RemoveAt(last);
            if (chunk) return chunk;
        }
        return CreateChunk();
    }

    /// <summary>Immediately removes all live physical debris, used by F8 and a new nuke so
    /// old rigidbodies cannot keep colliding with a freshly restored campus.</summary>
    public static void ClearActive()
    {
        Prune();
        while (active.Count > 0)
        {
            Chunk chunk = active[active.Count - 1];
            Recycle(chunk);
        }
    }

    /// <summary>Current number of live physical debris chunks after pruning destroyed entries.</summary>
    public static int ActiveCount
    {
        get { Prune(); return active.Count; }
    }

    private static void Recycle(Chunk chunk)
    {
        if (!chunk) return;
        active.Remove(chunk);
        var body = chunk.GetComponent<Rigidbody>();
        if (body)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        var renderer = chunk.GetComponent<MeshRenderer>();
        if (renderer) renderer.enabled = false;
        chunk.transform.SetParent(poolRoot, false);
        chunk.gameObject.SetActive(false);
        if (idle.Count < MaxPooled) idle.Add(chunk);
        else Object.Destroy(chunk.gameObject);
    }

    public static void Scatter(Vector3 point, Vector3 normal, float scale, int count, Color tint)
    {
        if (count <= 0) return;
        Prune();
        count = Mathf.Min(count, MaxActive - active.Count);
        if (count <= 0) return;
        EnsureAssets();
        if (shapes == null || material == null || colliderMaterial == null || poolRoot == null) return;

        normal = normal.sqrMagnitude > .0001f ? normal.normalized : Vector3.up;
        float size = Mathf.Clamp(scale, .8f, 2.3f);
        int seed = Mathf.FloorToInt(Time.time * 23f) + active.Count;
        for (int i = 0; i < count; ++i)
        {
            Mesh mesh = shapes[Mathf.Abs(seed + i) % shapes.Length];
            Vector3 position = point + normal * (.14f + Random.value * .22f) + Random.insideUnitSphere * (.34f * size);
            Quaternion rotation = Random.rotation;
            float s = size * Random.Range(.72f, 1.42f);
            Vector3 localScale = new Vector3(s, s * Random.Range(.8f, 1.25f), s);
            Vector3 radial = position - point;
            radial -= normal * Vector3.Dot(radial, normal);
            radial = radial.sqrMagnitude > .01f ? radial.normalized
                : new Vector3(Random.value - .5f, 0f, Random.value - .5f).normalized;
            float push = Mathf.Sqrt(size);
            Vector3 velocity = radial * Random.Range(2.6f, 6.8f) * push + normal * Random.Range(2.4f, 5.8f) * push;
            Vector3 angular = Random.insideUnitSphere * Random.Range(3f, 9f);
            float mass = 3.2f * s * s;

            Chunk chunk = Take();
            chunk.Activate(mesh, material, colliderMaterial, position, rotation, localScale, velocity, angular,
                mass, Random.Range(3.2f, 4.8f), Color.Lerp(tint, new Color(.28f, .25f, .21f), Random.Range(.08f, .3f)), poolRoot);
            active.Add(chunk);
        }
    }
}
