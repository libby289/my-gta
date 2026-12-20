using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>建筑分阶段破坏组件。默认不移除室内/通道主体，只切换显式配置的外观变体。</summary>
public class CampusDestructibleBuilding : CampusDestructibleObject
{
    [Serializable]
    public sealed class BuildingDamagePart
    {
        public string partId;
        public Transform intact;
        public Transform damaged;
        public Transform critical;
        public Transform rubble;
        public bool preserveCollider = true;
    }

    [Header("Building Safety")]
    public bool preserveInteriorAndPassages = true;
    public bool allowStructuralCollapse;
    public BuildingDamagePart[] damageParts;
    public Transform debrisRoot;
    [Min(0f)] public float collapseDelay = .25f;
    private readonly Dictionary<Transform, bool> initialActive = new Dictionary<Transform, bool>();

    protected override void Awake()
    {
        if (preserveInteriorAndPassages) allowDestroyedVisualState = false;
        base.Awake();
        CachePartStates();
        SetPartStage(DamageStage.Intact);
        if (debrisRoot != null) debrisRoot.gameObject.SetActive(false);
    }

    protected override void OnDamageStageChanged(DamageStage previous, DamageStage next, Vector3 hitPoint, Vector3 hitNormal)
    {
        SetPartStage(next);
        if (next == DamageStage.Destroyed && allowStructuralCollapse && !preserveInteriorAndPassages && debrisRoot != null) debrisRoot.gameObject.SetActive(true);
    }

    protected override void OnResetState()
    {
        foreach (var entry in initialActive) if (entry.Key != null) entry.Key.gameObject.SetActive(entry.Value);
        if (debrisRoot != null) debrisRoot.gameObject.SetActive(false);
        SetPartStage(DamageStage.Intact);
    }

    public override void ApplyBlast(Vector3 center, float radius, float damage, GameObject instigator = null)
    {
        base.ApplyBlast(center, radius, damage, instigator);
        if (preserveInteriorAndPassages && debrisRoot != null) debrisRoot.gameObject.SetActive(false);
    }

    private void CachePartStates()
    {
        if (damageParts != null) foreach (var part in damageParts)
        {
            if (part == null) continue;
            Cache(part.intact); Cache(part.damaged); Cache(part.critical); Cache(part.rubble);
        }
        Cache(debrisRoot);
    }

    private void Cache(Transform value)
    {
        if (value != null && !initialActive.ContainsKey(value)) initialActive.Add(value, value.gameObject.activeSelf);
    }

    private void SetPartStage(DamageStage stage)
    {
        if (damageParts == null) return;
        foreach (var part in damageParts)
        {
            if (part == null) continue;
            Transform selected = part.intact;
            if (stage == DamageStage.Damaged) selected = part.damaged != null ? part.damaged : part.intact;
            if (stage == DamageStage.Critical) selected = part.critical != null ? part.critical : (part.damaged != null ? part.damaged : part.intact);
            if (stage == DamageStage.Destroyed) selected = part.rubble != null ? part.rubble : (part.critical != null ? part.critical : (part.damaged != null ? part.damaged : part.intact));
            ToggleVariants(part, selected);
        }
    }

    private static void ToggleVariants(BuildingDamagePart part, Transform selected)
    {
        var variants = new[] { part.intact, part.damaged, part.critical, part.rubble };
        foreach (var variant in variants) if (variant != null) variant.gameObject.SetActive(variant == selected);
    }
}
