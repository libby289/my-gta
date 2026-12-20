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

    public float CurrentHealth { get; private set; }
    public DamageStage CurrentStage { get; private set; } = DamageStage.Intact;
    public bool IsDestroyed => CurrentStage == DamageStage.Destroyed;

    protected readonly List<RendererState> rendererStates = new List<RendererState>();
    protected readonly List<ColliderState> colliderStates = new List<ColliderState>();
    protected bool protectedSurface;
    private MaterialPropertyBlock propertyBlock;
    private bool initialized;

    protected virtual void Awake() { InitializeState(); }
    protected virtual void OnEnable() { if (registerWithManager) CampusDestructionManager.Register(this); }
    protected virtual void OnDisable() { CampusDestructionManager.Unregister(this); }

    public void InitializeState()
    {
        if (initialized) return;
        initialized = true;
        if (string.IsNullOrWhiteSpace(objectId)) objectId = gameObject.name;
        propertyBlock = new MaterialPropertyBlock();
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
        if (protectedSurface || amount <= 0f) return;
        var previous = CurrentStage;
        CurrentHealth = Mathf.Clamp(CurrentHealth - amount, 0f, maxHealth);
        var next = StageFromHealth(CurrentHealth / Mathf.Max(1f, maxHealth));
        if (next != previous) SetStage(next, hitPoint, hitNormal);
        else UpdateDamageMaterial(1f - CurrentHealth / Mathf.Max(1f, maxHealth));

        if (hitPoint != Vector3.zero)
        {
            var anchor = damageVfxAnchor != null ? damageVfxAnchor : transform;
            var vfx = CampusDestructionVfx.CreateBlast(hitPoint, hitNormal, new CampusDestructionVfx.BlastProfile { scale = blastVfxScale }, anchor);
            if (vfx != null) vfx.transform.SetParent(null, true);
            if (blastRadius > 0f) CampusDestructionVfx.CreateSurfaceDamage(hitPoint, hitNormal, Mathf.Clamp(blastRadius * .35f, .25f, 3.5f));
        }
    }

    public virtual void ApplyBlast(Vector3 center, float radius, float damage, GameObject instigator = null)
    {
        if (protectedSurface || radius <= 0f || damage <= 0f) return;
        var closest = ClosestPoint(center);
        var distance = Vector3.Distance(center, closest);
        if (distance > radius) return;
        var falloff = 1f - Mathf.Clamp01(distance / radius);
        var normal = (closest - center).sqrMagnitude > .0001f ? (closest - center).normalized : Vector3.up;
        ApplyDamage(damage * Mathf.Lerp(.15f, 1f, falloff), closest, normal, radius, instigator);
    }

    public virtual void ResetState(bool playVfx = false)
    {
        if (!initialized) InitializeState();
        CurrentHealth = maxHealth;
        CurrentStage = DamageStage.Intact;
        foreach (var state in rendererStates) state.Restore();
        foreach (var state in colliderStates) state.Restore();
        UpdateDamageMaterial(0f);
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
            var point = state.collider.ClosestPoint(worldPoint);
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
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
        damage01 = Mathf.Clamp01(damage01);
        foreach (var state in rendererStates)
        {
            if (state.renderer == null) continue;
            state.renderer.GetPropertyBlock(propertyBlock);
            var color = Color.Lerp(state.baseColor, state.baseColor * .34f, damage01 * .72f);
            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetColor("_Color", color);
            propertyBlock.SetFloat("_DamageAmount", damage01);
            propertyBlock.SetFloat("_DamageBurn", damage01);
            if (state.renderer.sharedMaterial != null && state.renderer.sharedMaterial.HasProperty("_EmissionColor")) propertyBlock.SetColor("_EmissionColor", Color.Lerp(Color.black, new Color(.65f, .08f, .015f), Mathf.Clamp01((damage01 - .42f) * 1.8f)));
            state.renderer.SetPropertyBlock(propertyBlock);
        }
    }

    protected virtual void ApplyDestroyedState()
    {
        if (protectedSurface) return;
        foreach (var state in rendererStates) if (state.renderer != null) state.renderer.enabled = false;
        foreach (var state in colliderStates)
        {
            if (state.collider == null) continue;
            if (keepRootColliderAfterDestroyed && state.collider.transform == transform) continue;
            state.collider.enabled = false;
        }
    }

    private DamageStage StageFromHealth(float health01)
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
        public Renderer renderer;
        public bool enabled;
        public Color baseColor = Color.white;
        public RendererState(Renderer value)
        {
            renderer = value;
            enabled = value.enabled;
            if (value.sharedMaterial != null)
            {
                if (value.sharedMaterial.HasProperty("_BaseColor")) baseColor = value.sharedMaterial.GetColor("_BaseColor");
                else if (value.sharedMaterial.HasProperty("_Color")) baseColor = value.sharedMaterial.GetColor("_Color");
            }
        }
        public void Restore() { if (renderer != null) renderer.enabled = enabled; }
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
