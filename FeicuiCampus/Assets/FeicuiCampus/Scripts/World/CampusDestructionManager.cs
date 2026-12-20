using System;
using System.Collections.Generic;
using UnityEngine;
using FeicuiCampus;
using FeicuiCampus.Combat;

/// <summary>One authoritative hit per object. Ground and roads are never damage owners.</summary>
public class CampusDestructionManager : MonoBehaviour
{
    public static CampusDestructionManager Instance { get; private set; }
    public static event Action<Vector3, float, float> BlastApplied;
    public bool spawnBlastVfx = true;
    private static readonly HashSet<CampusDestructibleObject> Registered = new();
    private readonly Dictionary<string, CampusDestructibleObject> byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<CampusDestructibleObject, Vector3> nearby = new(40);
    private readonly HashSet<CampusCombatHealth> civilians = new();
    private Collider[] overlaps = new Collider[128];
    private Transform exterior, rubble;
    private readonly Dictionary<Vector2Int, List<Transform>> planting = new();
    private readonly List<Transform> felled = new();
    private const float Cell = 16f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        Registered.Clear();
        Instance = null;
        BlastApplied = null;
    }

    private void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }
    private void OnDestroy()
    {
        if (Instance != this) return;
        if (rubble) Destroy(rubble.gameObject);
        Instance = null;
    }

    internal Transform Effects
    {
        get
        {
            if (!rubble)
            {
                rubble = new GameObject("Exterior · fracture debris").transform;
                rubble.SetParent(exterior ? exterior : transform, true);
            }
            return rubble;
        }
    }

    public static void Register(CampusDestructibleObject target)
    {
        if (target && !target.IsProtected) Registered.Add(target);
    }
    public static void Unregister(CampusDestructibleObject target) => Registered.Remove(target);
    public void RegisterObject(CampusDestructibleObject target) => Register(target);
    public void UnregisterObject(CampusDestructibleObject target) => Unregister(target);
    public int RegisteredCount() => Registered.Count;
    public CampusDestructibleObject FindById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (byId.TryGetValue(id, out var found) && found) return found;
        foreach (var t in Registered)
            if (t && string.Equals(t.objectId, id, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }
    public bool Ruined(string id) => byId.TryGetValue(id, out var t) && t && t.IsDestroyed;

    public void ScanHierarchy(Transform root)
    {
        // Interiors contain floors, stairs and walls in the same render batch. Never make
        // an interior (or a mixed terrain/roads/water district) a single damage owner.
        if (!root || root == exterior) return;
        var buildings = root.Find("Buildings and entrances");
        if (!buildings) return;
        exterior = root;
        var kiosks = root.Find("Service windows");
        foreach (var b in CampusLayout.Buildings)
        {
            var owner = buildings.Find(b.Name);
            if (!owner) { Debug.LogError("Missing campus structure: " + b.Id); continue; }
            if (kiosks)
                foreach (var window in CampusServices.Windows)
                    if (window.Host == b.Id && kiosks.Find(window.Model) is { } display) display.SetParent(owner, true);
            Add(owner, b.Id, true);
        }
        var colleges = root.GetComponentInChildren<CampusColleges>(true);
        if (colleges)
            foreach (var door in CampusCollegeDoor.All)
            {
                string id = door.Building.Id;
                var shell = colleges.transform.Find(id.Substring("college-".Length));
                if (shell) Add(shell, id, true);
                else Debug.LogError("Missing campus structure: " + id);
            }
        foreach (Transform group in root)
        {
            string key = group.name;
            bool gate = key == "North Gate · Blender" || key.StartsWith("Gate_", StringComparison.Ordinal);
            if (gate || key.StartsWith("Campus woodland,", StringComparison.Ordinal) || key == "City avenues · verges")
                IndexPlanting(group);
            if (gate) Add(group, key, true);
        }
        CampusBreakableProps.Bind(exterior, Add);
        Effects.gameObject.AddComponent<CampusRubbleRuntime>().Prewarm();
    }

    private void Add(Transform owner, string id, bool building)
    {
        if (!owner || owner == exterior || owner.GetComponentInParent<CampusDestructibleObject>()) return;
        CampusDestructibleObject target = building ? owner.gameObject.AddComponent<CampusDestructibleBuilding>()
            : owner.gameObject.AddComponent<CampusDestructibleObject>();
        bool gate = id == "North Gate · Blender" || id.StartsWith("Gate_", StringComparison.Ordinal);
        target.Configure(id, building ? gate ? 280f : 420f : 85f, gate);
        if (target.IsProtected) return;
        byId[id] = target;
    }

    // Spatially index decorative trees instead of adding thousands of colliders and scripts.
    private static Vector2Int Tile(Vector3 p) => new(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
    private void IndexPlanting(Transform group)
    {
        foreach (Transform plant in group)
        {
            if (!plant.TryGetComponent<LODGroup>(out _) || !plant.name.EndsWith(" · rebuilt", StringComparison.Ordinal)) continue;
            var key = Tile(plant.position);
            if (!planting.TryGetValue(key, out var patch)) planting.Add(key, patch = new List<Transform>(8));
            patch.Add(plant);
        }
    }
    private void HitPlanting(Vector3 center, float radius)
    {
        float reach = Mathf.Min(32f, radius * .72f);
        if (center.y > reach + 10f) return;
        exterior.GetComponent<CampusSceneryBudget>()?.Invalidate();
        var low = Tile(center - reach * Vector3.one);
        var high = Tile(center + reach * Vector3.one);
        for (int x = low.x; x <= high.x; x++)
        for (int z = low.y; z <= high.y; z++)
        {
            if (!planting.TryGetValue(new Vector2Int(x, z), out var patch)) continue;
            foreach (var plant in patch)
            {
                if (!plant || !plant.gameObject.activeInHierarchy) continue;
                var d = center - plant.position;
                d.y = Mathf.Max(0f, d.y - (plant.name.StartsWith("Shrub", StringComparison.Ordinal) ? .65f : 6f));
                if (d.sqrMagnitude > reach * reach) continue;
                felled.Add(plant);
                plant.gameObject.SetActive(false);
            }
        }
    }

    public void ApplyBlast(Vector3 center, float radius, float damage, GameObject instigator = null, Vector3 normal = default)
    {
        if (radius <= 0f || damage <= 0f) return;
        if (spawnBlastVfx) CampusRocketVfx.PlayExplosion(center, normal, Mathf.Clamp(radius / 5f, .5f, 2.5f),
            new Color(1, .29f, .05f), new Color(.15f, .14f, .14f));
        ApplyProjectile(center, normal, null, radius, 0f, damage, instigator);
    }

    public void ApplyProjectile(Vector3 center, Vector3 normal, Collider direct, float radius,
        float directDamage, float splash, GameObject instigator)
    {
        var primary = direct ? direct.GetComponentInParent<CampusDestructibleObject>() : null;
        nearby.Clear();
        civilians.Clear();
        if (radius > 0f && splash > 0f)
        {
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(center, radius, overlaps, Physics.AllLayers,
                       QueryTriggerInteraction.Collide)) == overlaps.Length)
                Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var c = overlaps[i];
                overlaps[i] = null;
                if (!c || (instigator && c.transform.IsChildOf(instigator.transform))) continue;
                var target = c.GetComponentInParent<CampusDestructibleObject>();
                if (!target)
                {
                    var health = c.GetComponentInParent<CampusCombatHealth>();
                    if (health && health.Team == CampusCombatTeam.Civilian) civilians.Add(health);
                    continue;
                }
                if (target == primary || target.IsDestroyed || !Registered.Contains(target) || c.isTrigger) continue;
                var p = CampusDestructibleObject.SurfacePoint(c, center);
                if (!nearby.TryGetValue(target, out var prior) || (p - center).sqrMagnitude < (prior - center).sqrMagnitude)
                    nearby[target] = p;
            }
        }
        if (primary && Registered.Contains(primary))
            primary.ApplyDamage(Mathf.Max(directDamage, splash), center, normal, radius, instigator);
        foreach (var pair in nearby)
        {
            var offset = center - pair.Value;
            float f = 1f - offset.magnitude / radius;
            if (f > 0f) pair.Key.ApplyDamage(splash * f, pair.Value, offset.sqrMagnitude > .0001f ? offset.normalized : normal, radius, instigator);
        }
        foreach (var health in civilians)
        {
            if (!health || health.IsDown) continue;
            Vector3 point = health.AimPoint;
            var offset = point - center;
            float falloff = 1f - offset.magnitude / radius;
            if (falloff <= 0) continue;
            Vector3 away = offset.sqrMagnitude > .001f ? offset.normalized : Vector3.up;
            health.TakeHit(new CampusCombatDamage(CampusCombatTeam.Player, away, splash * Mathf.Lerp(.34f, 1f, falloff)));
            float impulse = Mathf.Lerp(5.8f, 17.8f, falloff);
            var npc = health.GetComponent<CampusNpc>();
            if (npc) npc.TryBlast(point, away, impulse);
            else if (health.GetComponent<CampusMilkFrog>() is { } milkFrog) milkFrog.TryBlast(point, away, impulse);
        }
        if (exterior && exterior.gameObject.activeInHierarchy && splash > 0 && radius > 0) HitPlanting(center, radius);
        BlastApplied?.Invoke(center, radius, splash);
    }

    public void ApplyDamage(CampusDestructibleObject target, float damage, Vector3 hitPoint, Vector3 hitNormal,
        float blastRadius = 0f, GameObject instigator = null)
    {
        if (target && Registered.Contains(target)) target.ApplyDamage(damage, hitPoint, hitNormal, blastRadius, instigator);
    }

    public void ResetAll(bool playVfx = false)
    {
        if (rubble && rubble.TryGetComponent<CampusRubbleRuntime>(out var fx)) fx.ClearSites();
        foreach (var plant in felled) if (plant) plant.gameObject.SetActive(true);
        felled.Clear();
        if (exterior) exterior.GetComponent<CampusSceneryBudget>()?.Invalidate();
        // An exterior temporarily hidden during an interior visit is absent from Registered.
        var targets = new HashSet<CampusDestructibleObject>(Registered);
        targets.UnionWith(byId.Values);
        foreach (var t in targets) if (t && t.CurrentHealth < t.maxHealth) t.ResetState(playVfx);
    }
}
