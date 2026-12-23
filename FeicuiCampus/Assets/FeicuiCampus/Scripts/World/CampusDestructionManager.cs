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
            if (!gate) continue;
            if (key == "North Gate · Blender")
            {
                // The north gate is a complex: its inscription wall and two porter lodges are
                // separate damage owners built by CampusGateModels. The group itself is only
                // registered as a fallback for an older single-mesh FBX without those parts.
                bool parts = false;
                foreach (Transform part in group)
                {
                    if (!part.name.StartsWith("Gate_", StringComparison.Ordinal)) continue;
                    Add(part, part.name, true);
                    parts = true;
                }
                if (!parts) Add(group, key, true);
            }
            else Add(group, key, true);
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

    /// <summary>Nuclear strike: one full pass over every registered owner. Multi-cell buildings
    /// fall whole through CampusDestructibleBuilding.DemolishAll, every other destructible is
    /// broken outright, every indexed plant is felled and every civilian combat actor is knocked
    /// down. BlastApplied is raised once with a campus-wide radius for the visual-only prop
    /// splash. ResetAll / F8 restores everything through the usual reset path.</summary>
    public void ApplyNuke(Vector3 center, GameObject instigator = null)
    {
        // A new global demolition supersedes near-field rigidbody debris from an earlier
        // local collapse; otherwise old chunks can strike the rebuilt destruction layout
        // while this pass is still registering every target.
        CampusBlastDebris.ClearActive();
        int broken = 0, felledCount = 0, downed = 0;
        foreach (var target in Registered)
        {
            if (!target || target.IsProtected || target.IsDestroyed) continue;
            if (target is CampusDestructibleBuilding building)
                building.DemolishAll(center);
            else
                target.ApplyDamage(1e9f, target.ClosestPoint(center), Vector3.up, 0f, instigator);
            broken++;
        }
        // Every planting tile, not only the ones inside a blast radius.
        if (exterior)
        {
            exterior.GetComponent<CampusSceneryBudget>()?.Invalidate();
            foreach (var patch in planting.Values)
                foreach (var plant in patch)
                {
                    if (!plant || !plant.gameObject.activeInHierarchy) continue;
                    felled.Add(plant);
                    plant.gameObject.SetActive(false);
                    felledCount++;
                }
        }
        // Civilians only: the player's own health is never touched.
        foreach (var health in FindObjectsByType<CampusCombatHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!health || health.Team != CampusCombatTeam.Civilian || health.IsDown) continue;
            Vector3 point = health.AimPoint;
            Vector3 away = point - center;
            away.y = 0f;
            away = away.sqrMagnitude > .01f ? (away.normalized + Vector3.up * .35f).normalized : Vector3.up;
            if (!health.TakeHit(new CampusCombatDamage(CampusCombatTeam.Player, away, 1e9f))) continue;
            downed++;
            var npc = health.GetComponent<CampusNpc>();
            if (npc) npc.TryBlast(point, away, 17.8f);
            else if (health.GetComponent<CampusMilkFrog>() is { } milkFrog) milkFrog.TryBlast(point, away, 17.8f);
        }
        // Decorative props without colliders listen here; a campus-wide radius catches all of them.
        float reach = Mathf.Sqrt(CampusLayout.HalfWidth * CampusLayout.HalfWidth + CampusLayout.HalfDepth * CampusLayout.HalfDepth) * 2f;
        BlastApplied?.Invoke(center, reach, 1e7f);
        Debug.Log($"Nuclear blast at {center}: {broken} structures demolished, {felledCount} plants felled, {downed} civilians down");
    }

    public void ResetAll(bool playVfx = false)
    {
        // Reset all physical debris before restoring colliders and renderers. This keeps
        // F8 deterministic even when a chunk is still airborne or rolling.
        CampusBlastDebris.ClearActive();
        if (rubble && rubble.TryGetComponent<CampusRubbleRuntime>(out var fx)) fx.ClearSites();
        foreach (var plant in felled) if (plant) plant.gameObject.SetActive(true);
        felled.Clear();
        if (exterior) exterior.GetComponent<CampusSceneryBudget>()?.Invalidate();
        // Civilians downed by the nuke must stand back up too: the health component heals on its
        // own after a few seconds, but the F8 reset is expected to restore the whole scene at once.
        // ResetFromBlast is a no-op for civilians that are still standing and unhurt.
        foreach (var npc in FindObjectsByType<CampusNpc>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            npc.ResetFromBlast();
        foreach (var mascot in FindObjectsByType<CampusMilkFrog>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            mascot.ResetFromBlast();
        // An exterior temporarily hidden during an interior visit is absent from Registered.
        var targets = new HashSet<CampusDestructibleObject>(Registered);
        targets.UnionWith(byId.Values);
        foreach (var t in targets) if (t && !t.IsPristine) t.ResetState(playVfx);
    }
}
