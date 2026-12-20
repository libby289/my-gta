using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>可受损游戏物件基类。保存初始渲染/碰撞状态，并提供 ApplyBlast、ApplyDamage、ResetState。</summary>
public class CampusDestructibleObject : MonoBehaviour
{
    public enum DamageStage { Intact, Scuffed, Damaged, Critical, Destroyed }
    [Serializable] public sealed class DamageStageEvent : UnityEvent<CampusDestructibleObject, DamageStage> { }

    [Header("Identity")]
    public string objectId;
    public bool registerWithManager = true;

    [Header("Damage")]
    [Min(1f)] public float maxHealth = 100f;
    [Range(0f, 1f)] public float scuffedHealth = .75f;
    [Range(0f, 1f)] public float damagedHealth = .5f;
    [Range(0f, 1f)] public float criticalHealth = .2f;
    public bool allowDestroyedVisualState = true;
    public bool keepRootColliderAfterDestroyed = true;

    [Header("Ground / Water / Road Protection")]
    [Tooltip("地面、水面、道路不应作为可破坏对象；勾选后保留全部碰撞和渲染。")]
    public bool preserveGroundWaterRoadCollision;
    public bool protectByName = true;

    [Header("Visuals")]
    public Renderer[] targetRenderers;
    public Collider[] targetColliders;
    public Transform damageVfxAnchor;
    [Min(.1f)] public float blastVfxScale = 1f;
    public DamageStageEvent onDamageStageChanged = new DamageStageEvent();

    public float CurrentHealth { get; protected set; }
    public DamageStage CurrentStage { get; protected set; } = DamageStage.Intact;
    public bool IsDestroyed => CurrentStage == DamageStage.Destroyed;
    /// <summary>Untouched since the last reset. Split buildings override this because their
    /// summed cell health can stay at or above maxHealth after a local collapse.</summary>
    public virtual bool IsPristine => CurrentStage == DamageStage.Intact && CurrentHealth >= maxHealth;

    protected readonly List<RendererState> rendererStates = new List<RendererState>();
    protected readonly List<ColliderState> colliderStates = new List<ColliderState>();
    protected bool protectedSurface;
    internal bool IsProtected => protectedSurface;
    private Light[] lights;
    private bool[] lit;

    internal void Configure(string id, float health, bool retainDeck)
    {
        objectId = id;
        maxHealth = CurrentHealth = health;
        keepRootColliderAfterDestroyed = retainDeck;
        // A gate's decorative landscaping is not part of its structural footprint.
        if (retainDeck) rendererStates.RemoveAll(s => s.renderer && s.renderer.transform.parent &&
            s.renderer.transform.parent.name.EndsWith(" · rebuilt", StringComparison.Ordinal));
    }
    private MaterialPropertyBlock propertyBlock;
    private List<Material> sharedMaterials;
    private bool initialized;

    protected virtual void Awake() { InitializeState(); }
    protected virtual void OnEnable() { if (registerWithManager) CampusDestructionManager.Register(this); }
    protected virtual void OnDisable() { CampusDestructionManager.Unregister(this); }

    public void InitializeState()
    {
        if (initialized) return;
        initialized = true;
        if (string.IsNullOrWhiteSpace(objectId)) objectId = gameObject.name;
        protectedSurface = preserveGroundWaterRoadCollision || IsProtectedName(gameObject.name);
        if (targetRenderers == null || targetRenderers.Length == 0) targetRenderers = GetComponentsInChildren<Renderer>(true);
        if (targetColliders == null || targetColliders.Length == 0) targetColliders = GetComponentsInChildren<Collider>(true);
        foreach (var value in targetRenderers) if (value != null) rendererStates.Add(new RendererState(value));
        foreach (var value in targetColliders) if (value != null) colliderStates.Add(new ColliderState(value));
        ResetState(false);
    }

    public virtual void ApplyDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, float blastRadius = 0f, GameObject instigator = null)
    {
        if (!initialized) InitializeState();
        if (protectedSurface || IsDestroyed || amount <= 0f) return;
        var previous = CurrentStage;
        CurrentHealth = Mathf.Clamp(CurrentHealth - amount, 0f, maxHealth);
        var next = StageFromHealth(CurrentHealth / Mathf.Max(1f, maxHealth));
        if (next != previous) SetStage(next, hitPoint, hitNormal);
        else UpdateDamageMaterial(1f - CurrentHealth / Mathf.Max(1f, maxHealth));

        var manager = CampusDestructionManager.Instance;
        if (manager && amount > 12f)
            CampusRubble.Impact(manager.Effects, hitPoint, hitNormal, Mathf.Clamp(amount / 110f, .4f, 1.8f), CampusRubble.Stone);
        OnStrike(hitPoint, hitNormal, amount);
    }

    protected virtual void OnStrike(Vector3 point, Vector3 normal, float damage) { }

    // No ClosestPoint support for non-convex mesh colliders. The caller has already
    // established overlap with the triangle mesh, so use its bounds as a fallback.
    internal static Vector3 SurfacePoint(Collider c, Vector3 point) =>
        c is MeshCollider { convex: false } || c is TerrainCollider || c is WheelCollider
            ? c.bounds.ClosestPoint(point) : c.ClosestPoint(point);

    public virtual void ApplyBlast(Vector3 center, float radius, float damage, GameObject instigator = null)
    {
        if (protectedSurface || radius <= 0f || damage <= 0f) return;
        var closest = ClosestPoint(center);
        var distance = Vector3.Distance(center, closest);
        if (distance > radius) return;
        var falloff = 1f - Mathf.Clamp01(distance / radius);
        var normal = (closest - center).sqrMagnitude > .0001f ? (center - closest).normalized : Vector3.up;
        ApplyDamage(damage * Mathf.Lerp(.15f, 1f, falloff), closest, normal, radius, instigator);
    }

    public virtual void ResetState(bool playVfx = false)
    {
        if (!initialized) InitializeState();
        CurrentHealth = maxHealth;
        CurrentStage = DamageStage.Intact;
        foreach (var state in rendererStates) state.Restore();
        foreach (var state in colliderStates) state.Restore();
        if (lights != null)
            for (int i = 0; i < lights.Length; i++) if (lights[i]) lights[i].enabled = lit[i];
        lights = null;
        lit = null;
        OnResetState();
        if (playVfx) CampusDestructionVfx.CreateBlast(transform.position, Vector3.up, new CampusDestructionVfx.BlastProfile { scale = .55f, lifetime = .8f });
    }

    public Vector3 ClosestPoint(Vector3 worldPoint)
    {
        var best = transform.position;
        var bestDistance = float.PositiveInfinity;
        foreach (var state in colliderStates)
        {
            if (state.collider == null || !state.collider.enabled) continue;
            var point = SurfacePoint(state.collider, worldPoint);
            var distance = (point - worldPoint).sqrMagnitude;
            if (distance < bestDistance) { best = point; bestDistance = distance; }
        }
        return bestDistance < float.PositiveInfinity ? best : transform.position;
    }

    protected virtual void OnDamageStageChanged(DamageStage previous, DamageStage next, Vector3 hitPoint, Vector3 hitNormal) { }
    protected virtual void OnResetState() { }

    protected void SetStage(DamageStage next, Vector3 hitPoint, Vector3 hitNormal)
    {
        var previous = CurrentStage;
        CurrentStage = next;
        UpdateDamageMaterial(1f - CurrentHealth / Mathf.Max(1f, maxHealth));
        if (next == DamageStage.Destroyed && allowDestroyedVisualState) ApplyDestroyedState();
        OnDamageStageChanged(previous, next, hitPoint, hitNormal);
        onDamageStageChanged?.Invoke(this, next);
    }

    protected virtual void UpdateDamageMaterial(float damage01)
    {
        // Intact meshes must use their authored materials, including emissive details.
        if (damage01 <= 0f) return;
        propertyBlock ??= new MaterialPropertyBlock();
        sharedMaterials ??= new List<Material>();
        damage01 = Mathf.Clamp01(damage01);
        float fade = Mathf.Lerp(1f, .34f, damage01 * .72f);
        var tint = new Color(fade, fade, fade, 1f);
        float burn = Mathf.Clamp01((damage01 - .42f) * 1.8f);
        foreach (var state in rendererStates)
            state.TintSlots(sharedMaterials, propertyBlock, tint, burn, damage01);
        sharedMaterials.Clear();
    }

    protected virtual void ApplyDestroyedState()
    {
        if (protectedSurface) return;
        lights = GetComponentsInChildren<Light>(true);
        lit = new bool[lights.Length];
        for (int i = 0; i < lights.Length; i++) { lit[i] = lights[i].enabled; lights[i].enabled = false; }
        foreach (var state in rendererStates) if (state.renderer != null) state.renderer.enabled = false;
        foreach (var state in colliderStates)
        {
            if (state.collider == null) continue;
            if (keepRootColliderAfterDestroyed && state.collider.transform == transform) continue;
            state.collider.enabled = false;
        }
    }

    protected DamageStage StageFromHealth(float health01)
    {
        if (health01 <= 0f) return DamageStage.Destroyed;
        if (health01 <= criticalHealth) return DamageStage.Critical;
        if (health01 <= damagedHealth) return DamageStage.Damaged;
        if (health01 <= scuffedHealth) return DamageStage.Scuffed;
        return DamageStage.Intact;
    }

    private bool IsProtectedName(string value)
    {
        if (!protectByName || string.IsNullOrWhiteSpace(value)) return false;
        var n = value.ToLowerInvariant();
        return n.Contains("ground") || n.Contains("water") || n.Contains("road") || n.Contains("terrain") || n.Contains("地面") || n.Contains("道路") || n.Contains("水面");
    }

    [Serializable] protected sealed class RendererState
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly int DamageAmount = Shader.PropertyToID("_DamageAmount");
        private static readonly int DamageBurn = Shader.PropertyToID("_DamageBurn");
        public Renderer renderer;
        public bool enabled;
        private MaterialPropertyBlock[] originalSlots;

        public RendererState(Renderer value)
        {
            renderer = value;
            enabled = value.enabled;
        }

        public void TintSlots(List<Material> materials, MaterialPropertyBlock block, Color tint, float burn, float damage)
        {
            if (renderer == null) return;
            renderer.GetSharedMaterials(materials);
            int saved = originalSlots?.Length ?? 0;
            if (materials.Count > saved) Array.Resize(ref originalSlots, materials.Count);
            for (int i = 0; i < materials.Count; i++)
            {
                // An indexed block masks the renderer-wide block. Preserve the active
                // source for each slot, never the first material or a previous hit's tint.
                renderer.GetPropertyBlock(block, i);
                if (i >= saved && !block.isEmpty)
                {
                    originalSlots[i] = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(originalSlots[i], i);
                }
                var material = materials[i];
                if (material == null) continue;
                if (originalSlots[i] == null) renderer.GetPropertyBlock(block);
                var source = originalSlots[i] ?? block;
                int albedo = material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                if (material.HasProperty(albedo))
                {
                    var color = source.HasColor(albedo) ? source.GetColor(albedo) : material.GetColor(albedo);
                    block.SetColor(albedo, color * tint);
                }
                if (burn > 0f && material.HasProperty(Emission))
                {
                    var light = source.HasColor(Emission) ? source.GetColor(Emission) : material.GetColor(Emission);
                    block.SetColor(Emission, Color.Lerp(light, new Color(.65f, .08f, .015f), burn));
                }
                block.SetFloat(DamageAmount, damage);
                block.SetFloat(DamageBurn, damage);
                renderer.SetPropertyBlock(block, i);
            }
        }

        public void Restore()
        {
            if (renderer == null) return;
            renderer.enabled = enabled;
            if (originalSlots == null) return;
            int count = Mathf.Min(originalSlots.Length, renderer.sharedMaterials.Length);
            for (int i = 0; i < count; i++) renderer.SetPropertyBlock(originalSlots[i], i);
            originalSlots = null;
        }
    }

    [Serializable] protected sealed class ColliderState
    {
        public Collider collider;
        public bool enabled;
        public bool isTrigger;
        public ColliderState(Collider value) { collider = value; enabled = value.enabled; isTrigger = value.isTrigger; }
        public void Restore()
        {
            if (collider == null) return;
            collider.enabled = enabled;
            collider.isTrigger = isTrigger;
        }
    }
}
