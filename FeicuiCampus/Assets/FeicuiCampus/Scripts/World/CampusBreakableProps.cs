using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bind individual exterior fixtures, never districts, playing surfaces or plantings.</summary>
public static class CampusBreakableProps
{
    public static void Bind(Transform exterior, Action<Transform, string, bool> add)
    {
        if (!exterior || add == null) return;

        var visualOnly = new List<(Bounds bounds, CampusDestructibleObject target)>();
        void Register(Transform owner, string id, bool building)
        {
            if (!owner || owner.TryGetComponent<CampusDestructibleObject>(out _)) return;
            var mesh = owner.GetComponentInChildren<MeshRenderer>(true);
            if (!mesh) return;
            add(owner, "prop:" + id, building);
            // The manager snapshots the hierarchy in Awake. Only index props which have
            // no physics representation at all, never a second hit on an existing solid.
            if (!building && owner.TryGetComponent<CampusDestructibleObject>(out var target) &&
                !owner.GetComponentInChildren<Collider>(true))
                visualOnly.Add((mesh.bounds, target));
        }

        Grounds(exterior.Find("Northeast sports grounds and campus services"), Register);
        Metro(exterior.Find("工大翡翠湖校区站 · 地面出入口"), Register);
        Street(exterior.Find("Surface furniture and road hardware"), Register);

        var waterfront = exterior.Find("励人湖 · waterfront and galleries");
        int gallery = 0;
        if (waterfront)
            foreach (Transform item in waterfront)
                // Piers and overhead volume only. Timber decks and their rails stay untouched.
                if (item.name == "教学区 · 架空连廊") Register(item, "gallery:" + ++gallery, true);

        var shore = exterior.Find("Liren Lake promenades and viewpoints");
        if (shore)
            foreach (Transform item in shore)
                if (item.name is "LakeshoreRail3m" or "Bench" or "BridgeLantern")
                    Register(item, "shore:" + item.name + ":" + item.GetSiblingIndex(), false);

        // CampusAvenues separates lamp feet by at least 7 m. A tile this small can
        // only contain a single lamp; do not register larger batches or the verge itself.
        var avenues = exterior.Find("City avenues · verges");
        if (avenues)
            foreach (Transform tile in avenues)
                if (tile.name.StartsWith("Avenue lamps ", StringComparison.Ordinal) &&
                    tile.TryGetComponent<MeshRenderer>(out var lamp))
                {
                    var size = lamp.bounds.size;
                    if (size.x * size.x + size.z * size.z < 49f)
                        Register(tile, "avenue:" + tile.GetSiblingIndex(), false);
                }

        BindSplash(exterior, visualOnly);
    }

    private static void Grounds(Transform group, Action<Transform, string, bool> add)
    {
        if (!group) return;
        int track = 0;
        for (int i = 0; i < group.childCount; ++i)
        {
            var item = group.GetChild(i);
            switch (item.name)
            {
                case "DanxiaStand":
                    // The underpass road and its ground contact belong to the terrain.
                    add(item, "danxia-stand", true);
                    break;
                case "Track400":
                    string id = "track:" + ++track;
                    add(Fixture(item, "Stand_Track400", 23), id + ":stand", true);
                    add(Fixture(item, "Board_Track400", 3), id + ":board", false);
                    break;
                case "WestPitch":
                    add(Fixture(item, "Board_WestPitch", 3), "west-pitch:board", false);
                    break;
                case "FestivalKiosk · Blender":
                    TakeNext(item, "Kiosk support", 4);
                    TakeNext(item, "Campus festival sign");
                    TakeNext(item, "Festival counter");
                    add(item, "festival-kiosk", true);
                    break;
                case "StreetLamp":
                case "Bench":
                case "WastePair":
                    add(item, "campus:" + item.name + ":" + i, false);
                    break;
            }
        }
    }

    // Athletics/build.py exports one low stand and one scoreboard per track, but
    // CampusAthletics puts ALL boxes on the field. Transfer just the matching boxes
    // to a metre-space pivot, not to the FBX's imported coordinate basis. No mesh reads.
    private static Transform Fixture(Transform site, string part, int expected)
    {
        var existing = site.Find(part);
        if (existing) return existing;
        var visual = site.Find(site.name + " · Blender/" + part);
        if (!visual || visual.childCount != 0 || !visual.TryGetComponent<MeshRenderer>(out var renderer)) return null;
        var bounds = renderer.bounds;
        bounds.Expand(.4f); // authored boxes slightly overhang the posts
        var solids = new List<BoxCollider>(expected);
        foreach (var box in site.GetComponents<BoxCollider>())
        {
            if (!box.enabled || box.isTrigger || !bounds.Contains(site.TransformPoint(box.center))) continue;
            var half = box.size * .5f;
            if (!bounds.Contains(site.TransformPoint(box.center - half)) ||
                !bounds.Contains(site.TransformPoint(box.center + half))) return null;
            solids.Add(box);
        }
        // Do not partially bind a different export, or borrow a fence / pitch collider.
        if (solids.Count != expected) return null;

        var owner = new GameObject(part).transform;
        owner.gameObject.layer = site.gameObject.layer;
        owner.SetParent(site, false);
        var at = site.InverseTransformPoint(bounds.center);
        owner.localPosition = new Vector3(at.x, 0f, at.z);
        visual.SetParent(owner, true);
        foreach (var box in solids)
        {
            box.enabled = false;
            var replacement = owner.gameObject.AddComponent<BoxCollider>();
            replacement.center = box.center - owner.localPosition;
            replacement.size = box.size;
            replacement.sharedMaterial = box.sharedMaterial;
            if (Application.isPlaying) UnityEngine.Object.Destroy(box);
        }
        return owner;
    }

    private static void Metro(Transform station, Action<Transform, string, bool> add)
    {
        if (!station) return;
        add(station.Find("南门外 · 步行往 3 号口"), "metro:sign", false);
        for (int number = 1; number <= 3; ++number)
        {
            var exit = station.Find(number + " 号口");
            if (!exit) continue;
            string id = "metro:" + number;
            var pavilion = exit.Find("MetroPavilion(Clone)");
            if (pavilion)
            {
                // Keep the existing LODGroup on the pivot; its renderers remain descendants.
                // CourtN, the walking slope, tree trunks and furnishings aren't the station.
                var lettering = exit.Find("MetroExit" + number + "(Clone)");
                if (lettering) lettering.SetParent(pavilion, true);
                for (int i = exit.childCount - 1; i >= 0; --i)
                {
                    var part = exit.GetChild(i);
                    if (part.name is "Closed shutter and enclosure" or "Canopy" or "Station fascia" or
                        "Back fascia" or "Handrail" or "Map cabinet" or "Pylon" or "Exit number")
                        part.SetParent(pavilion, true);
                }
                add(pavilion, id, true);
            }

            for (int i = 0; i < exit.childCount; ++i)
            {
                var item = exit.GetChild(i);
                switch (item.name)
                {
                    case "StreetLamp": TakeNext(item, "Walk light"); break;
                    case "Bench":
                        TakeNext(item, "Waiting bench");
                        TakeNext(item, "Bench back");
                        break;
                    case "WastePair": TakeNext(item, "Sorting bin"); break;
                    default: continue;
                }
                add(item, id + ":" + item.name + ":" + i, false);
            }
        }
    }

    private static void Street(Transform group, Action<Transform, string, bool> add)
    {
        if (!group) return;
        int sign = 0;
        for (int i = 0; i < group.childCount; ++i)
        {
            var item = group.GetChild(i);
            if (item.name == "ShuttleShelter")
            {
                TakeNext(item, "Shuttle stop post", 4);
                TakeNext(item, "Shuttle stop · south gate");
                add(item, "shuttle-shelter", false);
            }
            else if (item.name == "Wayfinding")
            {
                // CampusDressing emits both text meshes immediately after the board.
                for (int line = 0; line < 2 && i + 1 < group.childCount; ++line)
                {
                    var label = group.GetChild(i + 1);
                    if (!label.TryGetComponent<TextMesh>(out _) ||
                        (label.localPosition - item.localPosition).sqrMagnitude > 4f) break;
                    label.SetParent(item, true);
                }
                add(item, "wayfinding:" + ++sign, false);
            }
        }
    }

    // Generated furniture and its colliders are consecutive siblings, not children.
    // Stop at the first non-match; never claim another instance's identically named parts.
    private static void TakeNext(Transform owner, string name, int count = 1)
    {
        var parent = owner.parent;
        int next = owner.GetSiblingIndex() + 1;
        while (count-- > 0 && next < parent.childCount)
        {
            var part = parent.GetChild(next);
            if (part.name != name) break;
            part.SetParent(owner, true);
        }
    }

    // Decorative roadside props intentionally have no rigid bodies or blocking shapes.
    // Test their cached static bounds only on a blast, using the manager's normal falloff.
    private static void BindSplash(Transform exterior, List<(Bounds bounds, CampusDestructibleObject target)> props)
    {
        var manager = CampusDestructionManager.Instance;
        if (!manager || props.Count == 0) return;
        CampusDestructionManager.BlastApplied += Splash;
        manager.destroyCancellationToken.Register(() => CampusDestructionManager.BlastApplied -= Splash);

        void Splash(Vector3 center, float radius, float damage)
        {
            if (!exterior || !exterior.gameObject.activeInHierarchy || radius <= 0f || damage <= 0f) return;
            foreach (var (bounds, target) in props)
            {
                if (bounds.SqrDistance(center) >= radius * radius || !target || target.IsDestroyed) continue;
                var point = bounds.ClosestPoint(center);
                var offset = center - point;
                float distance = offset.magnitude;
                manager.ApplyDamage(target, damage * (1f - distance / radius), point,
                    distance > .01f ? offset / distance : Vector3.up, radius);
            }
        }
    }
}
