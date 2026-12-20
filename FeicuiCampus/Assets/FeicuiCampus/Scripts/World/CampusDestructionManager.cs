using System;
using System.Collections.Generic;
using UnityEngine;
using FeicuiCampus;
using FeicuiCampus.Combat;

/// <summary>轻量破坏管理器。只处理显式注册对象，不扫描或修改地面/水面/道路。</summary>
public class CampusDestructionManager : MonoBehaviour
{
    public static CampusDestructionManager Instance { get; private set; }
    [Min(1)] public int maxActiveVfx = 24;
    [Min(.05f)] public float vfxCleanupInterval = .5f;
    public bool spawnBlastVfx = true;

    [Header("Safety")]
    [Min(0f)] public float duplicateBlastWindow = .08f;
    [Min(0f)] public float duplicateBlastDistance = .25f;

    private static readonly HashSet<CampusDestructibleObject> Registered = new HashSet<CampusDestructibleObject>();
    private readonly List<GameObject> activeVfx = new List<GameObject>();
    private readonly List<BlastRecord> recentBlasts = new List<BlastRecord>();
    private float cleanupTimer;
    public static event Action<Vector3, float, float> BlastApplied;

    private struct BlastRecord
    {
        public Vector3 center;
        public float radius;
        public float damage;
        public float time;
        public GameObject instigator;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }
    private void OnDestroy()
    {
        recentBlasts.Clear();
        if (Instance == this) Instance = null;
    }
    private void Update()
    {
        cleanupTimer += Time.deltaTime;
        if (cleanupTimer < vfxCleanupInterval) return;
        cleanupTimer = 0f;
        for (var i = activeVfx.Count - 1; i >= 0; i--) if (activeVfx[i] == null) activeVfx.RemoveAt(i);
        RemoveExpiredBlasts(Time.unscaledTime);
    }

    public static void Register(CampusDestructibleObject target)
    {
        if (target == null || IsProtectedHierarchy(target.transform)) return;
        ConfigureSafeTarget(target);
        RemoveDeadTargets();
        Registered.Add(target);
    }

    public static void Unregister(CampusDestructibleObject target)
    {
        if (target != null) Registered.Remove(target);
    }
    public void RegisterObject(CampusDestructibleObject target) => Register(target);
    public void UnregisterObject(CampusDestructibleObject target) => Unregister(target);

    /// <summary>
    /// Attach a lightweight damage owner to generated props and building groups. The scan is
    /// deliberately conservative: outdoor ground, roads, water and indoor floors stay intact.
    /// </summary>
    public void ScanHierarchy(Transform root)
    {
        // Room roots are gameplay interiors. Do not attach a generic destructible to their
        // combined render mesh: the floor, entry vestibule and stair/passage system must stay
        // intact even when the exterior building is hit by a blast.
        if (root == null || IsProtectedHierarchy(root)) return;
        var handled = new HashSet<Transform>();
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (var renderer in renderers)
        {
            if (renderer == null || IsProtectedHierarchy(renderer.transform)) continue;
            if (renderer.GetComponentInParent<CampusCombatHealth>() != null) continue;
            if (renderer.GetComponentInParent<CampusDestructibleObject>() is { } existing)
            {
                Register(existing);
                continue;
            }

            Transform buildingContainer = root.Find("Buildings and entrances");
            Transform host = renderer.transform;
            bool insideBuildingContainer = buildingContainer != null && renderer.transform.IsChildOf(buildingContainer);
            if (insideBuildingContainer)
            {
                while (host.parent != null && host.parent != buildingContainer) host = host.parent;
            }
            else
            {
                while (host.parent != null && host.parent != root) host = host.parent;
            }
            if (host == root || IsProtectedHierarchy(host) || !handled.Add(host)) continue;
            if (host.GetComponentInParent<CampusCombatHealth>() != null) continue;

            bool building = insideBuildingContainer && host.parent == buildingContainer;
            var target = building
                ? host.gameObject.AddComponent<CampusDestructibleBuilding>()
                : host.gameObject.AddComponent<CampusDestructibleObject>();
            target.objectId = BuildObjectId(host);
            target.maxHealth = building ? 360f : 90f;
            target.keepRootColliderAfterDestroyed = true;
            if (building)
            {
                var structure = (CampusDestructibleBuilding)target;
                structure.preserveInteriorAndPassages = true;
                structure.allowDestroyedVisualState = false;
            }
            target.InitializeState();
            Register(target);
        }
    }

    private static string BuildObjectId(Transform value)
    {
        var names = new List<string>();
        var cursor = value;
        while (cursor != null && names.Count < 6)
        {
            names.Add(cursor.name);
            cursor = cursor.parent;
        }
        names.Reverse();
        return string.Join("/", names);
    }

    private static bool IsProtectedHierarchy(Transform value)
    {
        for (var cursor = value; cursor != null; cursor = cursor.parent)
        {
            string name = cursor.name.ToLowerInvariant();
            string layer = LayerMask.LayerToName(cursor.gameObject.layer).ToLowerInvariant();
            if (layer == "ground" || layer == "terrain" || layer == "road" || layer == "water") return true;

            // Runtime interiors are generated below "Interior · <building>". The same guard
            // also covers an explicitly attached destructible component on a stair/passage.
            if (name.StartsWith("interior ·") || name.StartsWith("interior ") ||
                name.Contains("building interiors") || name.Contains("playable interior") ||
                name.Contains("through walk") || name.Contains("passage") ||
                name.Contains("通道") || name.Contains("连廊")) return true;

            if (name.Contains("ground") || name.Contains("terrain") || name.Contains("water") ||
                name.Contains("lake") || name.Contains("road") || name.Contains("asphalt") ||
                name.Contains("paving") || name.Contains("pavement") || name.Contains("walkway") ||
                name.Contains("walkable") || name.Contains("public walk") || name.Contains("campus lane") ||
                name.Contains("path") || name.Contains("shore") || name.Contains("basin") ||
                name.Contains("campus land") || name.Contains("boardwalk") || name.Contains("floor") ||
                name.Contains("地面") || name.Contains("地形") || name.Contains("路面") ||
                name.Contains("道路") || name.Contains("水面") || name.Contains("湖") ||
                name.Contains("步道") || name.Contains("广场") || name.Contains("栈桥") ||
                name.Contains("地板")) return true;
        }
        return false;
    }

    private static void ConfigureSafeTarget(CampusDestructibleObject target)
    {
        if (target == null) return;
        target.keepRootColliderAfterDestroyed = true;
        if (target is CampusDestructibleBuilding structure)
        {
            structure.preserveInteriorAndPassages = true;
            structure.allowStructuralCollapse = false;
            structure.allowDestroyedVisualState = false;
        }
    }

    public void ApplyBlast(Vector3 center, float radius, float damage, GameObject instigator = null, Vector3 normal = default)
    {
        if (radius <= 0f || damage <= 0f || IsDuplicateBlast(center, radius, damage, instigator)) return;
        RemoveDeadTargets();
        var targets = new List<CampusDestructibleObject>(Registered);
        foreach (var target in targets)
        {
            if (target == null || !target.isActiveAndEnabled || IsProtectedHierarchy(target.transform)) continue;
            ConfigureSafeTarget(target);
            target.ApplyBlast(center, radius, damage, instigator);
        }

        // NPCs are milk frogs in this game. Feed the existing reversible impact rig so a
        // close-range blast launches them with a short, physical-looking ragdoll instead of
        // simply hiding the character. The player is intentionally excluded from this pass.
        var healths = UnityEngine.Object.FindObjectsByType<CampusCombatHealth>(FindObjectsInactive.Exclude);
        foreach (var health in healths)
        {
            if (health == null || health.Team != CampusCombatTeam.Civilian || health.IsDown) continue;
            Vector3 point = health.AimPoint;
            float distance = Vector3.Distance(center, point);
            if (distance > radius) continue;
            float falloff = 1f - Mathf.Clamp01(distance / Mathf.Max(.01f, radius));
            Vector3 away = (point - center).sqrMagnitude > .001f ? (point - center).normalized : Vector3.up;
            health.TakeHit(new CampusCombatDamage(CampusCombatTeam.Player, away, damage * Mathf.Lerp(.34f, 1f, falloff)));
            float impulse = Mathf.Lerp(5.8f, 17.8f, falloff);
            var npc = health.GetComponent<CampusNpc>();
            if (npc != null) npc.TryBlast(point, away, impulse);
            else if (health.GetComponent<CampusMilkFrog>() is { } milkFrog) milkFrog.TryBlast(point, away, impulse);
        }

        if (spawnBlastVfx)
        {
            var profile = new CampusDestructionVfx.BlastProfile
            {
                scale = Mathf.Clamp(radius * .22f, .75f, 4.5f),
                lifetime = Mathf.Clamp(1.8f + radius * .08f, 1.8f, 4.2f),
                debrisAmount = Mathf.Clamp01(radius / 12f)
            };
            TrackVfx(CampusDestructionVfx.CreateBlast(center, normal.sqrMagnitude > .001f ? normal : Vector3.up, profile));
        }
        BlastApplied?.Invoke(center, radius, damage);
    }

    public void ApplyDamage(CampusDestructibleObject target, float damage, Vector3 hitPoint, Vector3 hitNormal, float blastRadius = 0f, GameObject instigator = null)
    {
        if (target == null || IsProtectedHierarchy(target.transform)) return;
        Register(target);
        if (!Registered.Contains(target)) return;
        ConfigureSafeTarget(target);
        target.ApplyDamage(damage, hitPoint, hitNormal, blastRadius, instigator);
    }

    public void ResetAll(bool playVfx = false)
    {
        recentBlasts.Clear();
        var targets = new List<CampusDestructibleObject>(Registered);
        foreach (var target in targets) if (target != null) target.ResetState(playVfx);
    }

    public int RegisteredCount() { RemoveDeadTargets(); return Registered.Count; }
    public CampusDestructibleObject FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (var target in Registered) if (target != null && string.Equals(target.objectId, id, StringComparison.OrdinalIgnoreCase)) return target;
        return null;
    }

    public void TrackVfx(GameObject vfx)
    {
        if (vfx == null) return;
        activeVfx.Add(vfx);
        while (activeVfx.Count > Mathf.Max(1, maxActiveVfx))
        {
            var oldest = activeVfx[0];
            activeVfx.RemoveAt(0);
            if (oldest != null) Destroy(oldest);
        }
    }

    private bool IsDuplicateBlast(Vector3 center, float radius, float damage, GameObject instigator)
    {
        float window = Mathf.Max(0f, duplicateBlastWindow);
        if (window <= 0f) return false;

        float now = Time.unscaledTime;
        RemoveExpiredBlasts(now);
        float distance = Mathf.Max(0f, duplicateBlastDistance);
        float radiusTolerance = Mathf.Max(.01f, radius * .001f);
        float damageTolerance = Mathf.Max(.01f, damage * .001f);
        for (int i = recentBlasts.Count - 1; i >= 0; --i)
        {
            BlastRecord previous = recentBlasts[i];
            if (previous.instigator != instigator) continue;
            if ((previous.center - center).sqrMagnitude > distance * distance) continue;
            if (Mathf.Abs(previous.radius - radius) > radiusTolerance ||
                Mathf.Abs(previous.damage - damage) > damageTolerance) continue;
            return true;
        }

        recentBlasts.Add(new BlastRecord
        {
            center = center,
            radius = radius,
            damage = damage,
            time = now,
            instigator = instigator
        });
        return false;
    }

    private void RemoveExpiredBlasts(float now)
    {
        float window = Mathf.Max(0f, duplicateBlastWindow);
        for (int i = recentBlasts.Count - 1; i >= 0; --i)
            if (window <= 0f || now - recentBlasts[i].time > window) recentBlasts.RemoveAt(i);
    }

    private static void RemoveDeadTargets() { Registered.RemoveWhere(target => target == null); }
}
