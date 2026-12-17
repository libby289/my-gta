"""Build map_analysis.json: statistics + comparisons for map_gap_report.md.

Inputs (all in this folder unless noted):
  overpass_campus.json   current OSM extract (buildings / highways / landuse+POI, 2026-12-16)
  raw/relations.json     relation member geometries for the same snapshot
  raw/old_ids_meta.json  current version/timestamp of the 227 features in the old extract
  ../../../Site/osm_feicui_reference.geojson   old extract (2026-12-09, 227 features)
  ../../../../../FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusLayout.cs  game's 39 buildings
"""
import json
import math
import re
from collections import Counter, defaultdict
from pathlib import Path

from survey_geo import (HERE, PROJECT, OLD_GEOJSON, LAYOUT_CS, load, xyz, line_length,
                        fmt, OLD_GEOJSON)

relmap = None
d, els = load()
relmap = {e.id: e for e in els if e.type == "relation"}
boundary = relmap[20701543]

OLD = json.loads(OLD_GEOJSON.read_text(encoding="utf-8"))
OLD_FEATS = {f["properties"]["osm"]: f for f in OLD["features"]}
OLD_META = {e["type"] + "/" + str(e["id"]): e for e in
            json.loads((HERE / "raw/old_ids_meta.json").read_text(encoding="utf-8"))["elements"]}


def key(e):
    return e.type + "/" + str(e.id)


def in_campus(e):
    """True if centroid or any geometry vertex lies inside the campus boundary."""
    if e.point and boundary.contains(*e.point):
        return True
    return any(boundary.contains(*p) for line in e.lines for p in line)


def dist_to_boundary(x, y):
    """Approx distance (m) from a point to the boundary ring (0 if inside)."""
    if boundary.contains(x, y):
        return 0.0
    best = 1e18
    for _, ring in boundary.poly:
        for (x0, y0), (x1, y1) in zip(ring, ring[1:]):
            dx, dy = x1 - x0, y1 - y0
            L2 = dx * dx + dy * dy
            t = max(0.0, min(1.0, ((x - x0) * dx + (y - y0) * dy) / L2)) if L2 else 0
            best = min(best, math.hypot(x - x0 - t * dx, y - y0 - t * dy))
    return best


# ---------------------------------------------------------------- geometry utils
def convex_hull(points):
    pts = sorted(set(points))
    if len(pts) <= 2:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]


def min_area_rect(pts):
    hull = convex_hull(pts)
    if len(hull) < 3:
        return None
    best = None
    for (x0, y0), (x1, y1) in zip(hull, hull[1:] + hull[:1]):
        ang = math.atan2(y1 - y0, x1 - x0)
        c, s = math.cos(-ang), math.sin(-ang)
        us = [p[0] * c - p[1] * s for p in hull]
        vs = [p[0] * s + p[1] * c for p in hull]
        w, h = max(us) - min(us), max(vs) - min(vs)
        if best is None or w * h < best[0]:
            if w >= h:
                best = (w * h, w, h, math.degrees(ang))
            else:
                best = (w * h, h, w, math.degrees(ang) + 90)
    return {"area": best[0], "long": best[1], "short": best[2], "angle": best[3]}


def footprint(e):
    """Largest outer ring of an element in local metres."""
    outers = [r for s, r in e.poly if s > 0]
    if not outers:
        return None
    return max(outers, key=lambda r: abs(_signed_area(r)))


def _signed_area(ring):
    return 0.5 * sum(x0 * y1 - x1 * y0 for (x0, y0), (x1, y1) in zip(ring, ring[1:] + ring[:1]))


def ring_bounds(ring):
    xs = [p[0] for p in ring]; ys = [p[1] for p in ring]
    return min(xs), max(xs), min(ys), max(ys)


def pt_seg_dist(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    L2 = dx * dx + dy * dy
    t = max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / L2)) if L2 else 0
    return math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy)


def polygon_distance(ring, pt):
    """Distance from pt to polygon ring boundary (0 if inside)."""
    if _point_in_ring(ring, pt):
        return 0.0
    return min(pt_seg_dist(pt, a, b) for a, b in zip(ring, ring[1:] + ring[:1]))


def _point_in_ring(ring, p):
    x, y = p
    inside = False
    for (x0, y0), (x1, y1) in zip(ring, ring[1:] + ring[:1]):
        if (y0 > y) != (y1 > y) and x < x0 + (x1 - x0) * (y - y0) / (y1 - y0):
            inside = not inside
    return inside


def shape_distance(a, b):
    """Min distance between two polygons (0 if overlapping/both contain other's vertex)."""
    if any(_point_in_ring(b, p) for p in a) or any(_point_in_ring(a, p) for p in b):
        return 0.0
    return min(min(pt_seg_dist(p, q0, q1) for p in a for q0, q1 in zip(b, b[1:] + b[:1])),
               min(pt_seg_dist(p, q0, q1) for p in b for q0, q1 in zip(a, a[1:] + a[:1])))


def centroid_latlon(e):
    """Inverse of xyz(): centre point back to WGS84 (lon, lat)."""
    from survey_geo import ORIGIN, FACTOR
    return (ORIGIN[0] + e.point[0] / FACTOR[0], ORIGIN[1] + e.point[1] / FACTOR[1])


# ---------------------------------------------------------------- buildings
buildings = [e for e in els if "building" in e.tags or "building:part" in e.tags]
b_inside = [e for e in buildings if boundary.contains(*e.point)]
b_outside = [e for e in buildings if e not in b_inside]

b_records = []
for e in buildings:
    r = footprint(e) or []
    rect = min_area_rect(r[:-1]) if len(r) > 3 else None
    inside = e in b_inside
    rec = {
        "osm": key(e), "type": e.type, "id": e.id,
        "name": e.tags.get("name"), "name_en": e.tags.get("name:en"),
        "building": e.tags.get("building"),
        "levels": e.tags.get("building:levels"), "height": e.tags.get("height"),
        "area_m2": round(e.area, 1),
        "lat": round(centroid_latlon(e)[1], 7),
        "lon": round(centroid_latlon(e)[0], 7),
        "x": round(e.point[0], 1), "z": round(e.point[1], 1),
        "inside_campus": inside,
        "in_old_extract": key(e) in OLD_FEATS,
        "rect_m": None if not rect else {"long": round(rect["long"], 1), "short": round(rect["short"], 1),
                                          "angle": round(rect["angle"], 1)},
        "tags": e.tags,
    }
    b_records.append(rec)


# ---------------------------------------------------------------- highways
highways = [e for e in els if "highway" in e.tags]
hw_named_nodes = [e for e in highways if e.type == "node"]
hw_ways = [e for e in highways if e.type != "node" and e.lines]
hw_in = [e for e in hw_ways if in_campus(e) or any(boundary.contains(*p) for l in e.lines for p in l)]
hw_inside_only = [e for e in hw_ways if all(boundary.contains(*p) for l in e.lines for p in l)]


def hw_summary(lst):
    c = Counter(e.tags.get("highway") for e in lst)
    ln = defaultdict(float)
    for e in lst:
        ln[e.tags.get("highway")] += sum(line_length(l) for l in e.lines)
    return {k: {"count": c[k], "km": round(ln[k] / 1000, 3)} for k in sorted(c)}


# ---------------------------------------------------------------- water / sports / POIs
waters = []
for e in els:
    t = e.tags
    if t.get("natural") == "water" or t.get("water") or "waterway" in t or t.get("leisure") == "swimming_pool":
        waters.append({
            "osm": key(e), "name": t.get("name"), "natural": t.get("natural"), "water": t.get("water"),
            "waterway": t.get("waterway"), "leisure": t.get("leisure"),
            "area_m2": round(e.area, 0), "x": round(e.point[0], 1), "z": round(e.point[1], 1),
            "in_campus": in_campus(e), "in_old": key(e) in OLD_FEATS,
        })
waters.sort(key=lambda w: -w["area_m2"])

sports = []
for e in els:
    t = e.tags
    if t.get("leisure") in ("pitch", "track", "stadium", "sports_centre", "swimming_pool", "bleachers") or "sport" in t:
        sports.append({
            "osm": key(e), "name": t.get("name"), "leisure": t.get("leisure"), "sport": t.get("sport"),
            "surface": t.get("surface"), "area_m2": round(e.area, 0), "x": round(e.point[0], 1),
            "z": round(e.point[1], 1), "in_campus": in_campus(e), "in_old": key(e) in OLD_FEATS,
            "tags": {k: v for k, v in t.items() if k in ("name", "leisure", "sport", "surface", "building", "access", "lit")},
        })
sports.sort(key=lambda s: (not s["in_campus"], s["leisure"] or "", s["name"] or "", -s["area_m2"]))

pois = []
for e in els:
    t = e.tags
    if e.type == "node":
        if any(k in t for k in ("amenity", "shop", "tourism", "historic", "office", "healthcare", "railway",
                                "public_transport", "barrier", "natural", "man_made")) and "highway" not in t:
            lvl = "inside" if boundary.contains(*e.point) else None
            if lvl is None:
                dd = dist_to_boundary(*e.point)
                if dd <= 300:
                    lvl = f"near{int(round(dd, -1))}"
            if lvl:
                pois.append({"osm": key(e), "kind": "node", "x": round(e.point[0], 1), "z": round(e.point[1], 1),
                             "scope": lvl, "in_old": key(e) in OLD_FEATS,
                             "tags": {k: v for k, v in t.items() if k in (
                                 "amenity", "shop", "tourism", "leisure", "healthcare", "office", "railway",
                                 "public_transport", "barrier", "natural", "name", "brand", "cuisine", "sport",
                                 "station", "subway", "entrance", "ref", "fast_food", "takeaway", "opening_hours",
                                 "religion", "operator", "description", "toilets", "drinking_water", "fountain")}})
    elif any(k in t for k in ("amenity", "shop", "tourism", "historic", "office", "healthcare", "craft")) \
            and "building" not in t and e.poly:
        inside = in_campus(e)
        dd = 0 if inside else dist_to_boundary(*e.point)
        if inside or dd <= 300:
            pois.append({"osm": key(e), "kind": e.type, "x": round(e.point[0], 1), "z": round(e.point[1], 1),
                         "scope": "inside" if inside else f"near{int(round(dd, -1))}", "in_old": key(e) in OLD_FEATS,
                         "tags": {k: v for k, v in t.items() if k in (
                             "amenity", "shop", "tourism", "leisure", "healthcare", "office", "name", "cuisine",
                             "building", "religion", "operator", "sport")}})

# ---------------------------------------------------------------- landuse / named areas
areas = []
for e in els:
    t = e.tags
    if e.poly and "building" not in t and any(k in t for k in ("landuse", "leisure", "natural", "amenity", "tourism")):
        if t.get("leisure") in ("pitch", "track", "stadium") or t.get("natural") == "water":
            continue
        inside = in_campus(e)
        areas.append({"osm": key(e), "name": t.get("name"), "landuse": t.get("landuse"), "leisure": t.get("leisure"),
                      "natural": t.get("natural"), "amenity": t.get("amenity"), "tourism": t.get("tourism"),
                      "area_m2": round(e.area, 0), "x": round(e.point[0], 1), "z": round(e.point[1], 1),
                      "in_campus": inside, "in_old": key(e) in OLD_FEATS})
areas.sort(key=lambda a: (not a["in_campus"], -a["area_m2"]))

# ---------------------------------------------------------------- old vs new
old_kind = Counter(f["properties"].get("kind") for f in OLD["features"])
old_changed = []
for k, p in OLD_FEATS.items():
    cur = OLD_META.get(k)
    if cur and p.get("version") is not None and cur["version"] != p["version"]:
        old_changed.append({"osm": k, "kind": p.get("kind"), "old_version": p["version"],
                            "new_version": cur["version"], "timestamp": cur.get("timestamp"), "user": cur.get("user")})

old_bld_ids = {k for k, f in OLD_FEATS.items() if f["properties"].get("kind") == "building"}
new_inside_keys = {key(e) for e in b_inside}
new_bld_not_old = [r for r in b_records if r["inside_campus"] and not r["in_old_extract"]]
old_bld_missing_now = sorted(old_bld_ids - {key(e) for e in buildings})

old_geom_diff = []
bykey = {key(e): e for e in buildings}
for k in old_bld_ids:
    f = OLD_FEATS[k]
    if f["geometry"]["type"] != "Polygon":
        continue
    pts = [xyz(lon, lat) for lon, lat in f["geometry"]["coordinates"][0][:-1]]
    e = bykey.get(k)
    if not e:
        continue
    a, (cx, cy) = __import__("survey_geo").ring_metrics(pts + [pts[0]])
    dd = math.hypot(cx - e.point[0], cy - e.point[1])
    old_geom_diff.append({"osm": k, "name": f["properties"].get("name"), "centroid_shift_m": round(dd, 2),
                          "old_area": round(abs(a), 1), "new_area": round(e.area, 1)})

old_hw = {k for k, f in OLD_FEATS.items() if f["properties"].get("kind") in ("path", "bridge", "plaza")}
new_hw_keys = {key(e) for e in hw_ways}
old_hw_missing = sorted(old_hw - new_hw_keys)
old_hw_changed_geom = [x for x in old_geom_diff if x["osm"] in old_hw]  # informative only

# ---------------------------------------------------------------- layout
layout_text = LAYOUT_CS.read_text(encoding="utf-8")
LAYOUT_RE = re.compile(r'new CampusBuilding\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*([-\d.]+)f?,\s*([-\d.]+)f?,\s*([-\d.]+)f?,\s*([-\d.]+)f?,\s*([-\d.]+)f?,\s*([-\d.]+)f?,\s*CampusBuildingKind\.(\w+)\)')
layout = []
for m in LAYOUT_RE.finditer(layout_text):
    bid, name, eng, x, z, w, dep, h, yaw, kind = m.groups()
    layout.append({"id": bid, "name": name, "eng": eng, "x": float(x), "z": float(z), "w": float(w),
                   "d": float(dep), "h": float(h), "yaw": float(yaw), "kind": kind})

# explicit mapping game id -> OSM key (by name/position); None = no OSM counterpart found
MAPPING = {
    "welcome": None, "hall": None, "library": "way/324750777", "science": "way/324750786",
    "teach-a": "way/324985471", "teach-b": "way/324985470", "teach-c": "way/324985469",
    "teach-4": "way/324985468", "teach-5": "way/324985467", "teach-6": "way/324985466",
    "teach-7": "way/324985465", "teach-8": "way/324985464", "teach-9": "way/324750790",
    "teach-10": "way/324750789", "teach-11": "way/324750788", "teach-12": "way/324750787",
    "innovation": "way/330067535", "music": None, "east-cafe": "way/325194788",
    "sport": "way/324909350", "west-cafe": None, "lakeside": None, "studio": None,
    "dorm-a": "relation/4603854", "dorm-b": "relation/4603845", "dorm-c": "relation/4603856",
    "dorm-d": "relation/4603855", "dorm-e": "relation/4603858", "dorm-f": "relation/4603857",
    "dorm-g": "relation/4603860", "dorm-h": "relation/4603859", "dorm-i": "relation/4603861",
    "dorm-j": "relation/4603851", "dorm-k": "relation/4603852", "dorm-l": "relation/4603853",
    "dorm-m": "way/1545613793", "north": None, "cafe-five": "way/325194789", "training": None,
}
# candidates discovered by name for the ones left None (nearest inside-campus OSM building)
b_inside_recs = [r for r in b_records if r["inside_campus"]]
layout_cmp = []
for L in layout:
    mk = MAPPING.get(L["id"])
    rec = next((r for r in b_records if r["osm"] == mk), None) if mk else None
    nearest = sorted(b_inside_recs, key=lambda r: math.hypot(r["x"] - L["x"], r["z"] - L["z"]))[:3]
    row = dict(L)
    row["mapped_osm"] = mk
    row["mapped_name"] = rec["name"] if rec else None
    if rec:
        row["osm_x"], row["osm_z"] = rec["x"], rec["z"]
        row["dx"] = round(rec["x"] - L["x"], 1)
        row["dz"] = round(rec["z"] - L["z"], 1)
        row["dist_m"] = round(math.hypot(rec["x"] - L["x"], rec["z"] - L["z"]), 1)
        row["osm_area_m2"] = rec["area_m2"]
        row["osm_rect_m"] = rec["rect_m"]
        row["game_area_m2"] = round(L["w"] * L["d"], 0)
    row["nearest"] = [{"osm": r["osm"], "name": r["name"], "dist_m": round(math.hypot(r["x"] - L["x"], r["z"] - L["z"]), 1),
                       "x": r["x"], "z": r["z"]} for r in nearest]
    layout_cmp.append(row)

mapped_keys = {MAPPING[v] for v in MAPPING if MAPPING[v]}
unmapped_osm_inside_named = [r for r in b_inside_recs if r["osm"] not in mapped_keys]

# ---------------------------------------------------------------- assemble
out = {
    "meta": {
        "generated": "2026-12-16",
        "bbox_south_west_north_east": [31.760, 117.185, 31.783, 117.215],
        "osm_base": d["osm3s"]["timestamp_osm_base"],
        "origin_lon_lat": [117.19785, 31.77148],
        "parts": d["parts"],
        "attribution": "© OpenStreetMap contributors, ODbL 1.0",
    },
    "counts": {
        "elements_merged": len(els),
        "element_types": dict(Counter(e.type for e in els)),
        "buildings_total": len(buildings),
        "buildings_inside_campus": len(b_inside),
        "buildings_outside_campus_bbox": len(b_outside),
        "buildings_with_name_total": sum(1 for r in b_records if r["name"]),
        "buildings_with_name_inside": sum(1 for r in b_records if r["name"] and r["inside_campus"]),
        "buildings_with_levels": sum(1 for r in b_records if r["levels"]),
        "buildings_with_height": sum(1 for r in b_records if r["height"]),
        "buildings_in_old_extract": sum(1 for r in b_records if r["in_old_extract"]),
        "buildings_inside_new_vs_old": [len(b_inside), len(old_bld_ids)],
        "buildings_by_type_total": dict(Counter(r["building"] for r in b_records)),
        "buildings_by_type_inside": dict(Counter(r["building"] for r in b_inside_recs)),
        "highways_total": len(hw_ways),
        "highways_inside": len(hw_in),
        "highways_inside_by_type": hw_summary(hw_in),
        "highways_total_by_type": hw_summary(hw_ways),
        "highway_nodes": dict(Counter(e.tags.get("highway") for e in hw_named_nodes)),
    },
    "boundary": {"osm": "relation/20701543", "name": boundary.tags.get("name"),
                 "area_m2": round(boundary.area, 0), "vertices": sum(len(r) for _, r in boundary.poly)},
    "buildings_inside": [r for r in b_records if r["inside_campus"]],
    "buildings_named_outside": [dict(r, dist_m=round(dist_to_boundary(r["x"], r["z"]), 0)) for r in b_records
                                if not r["inside_campus"] and r["name"]],
    "new_buildings_vs_old": new_bld_not_old,
    "old_vs_new": {"old_kind_counts": dict(old_kind), "old_features": len(OLD_FEATS),
                   "old_feature_version_changed": old_changed,
                   "old_buildings_missing_now": old_bld_missing_now,
                   "old_building_geometry_max_shift_m": max(x["centroid_shift_m"] for x in old_geom_diff) if old_geom_diff else None,
                   "old_highway_features": len(old_hw), "old_highway_missing_now": old_hw_missing},
    "highways_named": [{"osm": key(e), "name": e.tags.get("name"), "highway": e.tags.get("highway"),
                        "bridge": e.tags.get("bridge"), "tunnel": e.tags.get("tunnel"),
                        "length_m": round(sum(line_length(l) for l in e.lines), 0),
                        "x": round(e.point[0], 1), "z": round(e.point[1], 1),
                        "in_campus": in_campus(e), "in_old": key(e) in OLD_FEATS}
                       for e in sorted(hw_ways, key=lambda e: (not in_campus(e), e.tags.get("highway") or ""))
                       if e.tags.get("name")],
    "bridge_ways": [{"osm": key(e), "name": e.tags.get("name"), "highway": e.tags.get("highway"),
                     "length_m": round(sum(line_length(l) for l in e.lines), 0),
                     "x": round(e.point[0], 1), "z": round(e.point[1], 1),
                     "in_old": key(e) in OLD_FEATS}
                    for e in hw_ways if e.tags.get("bridge")],
    "waters": waters, "sports": sports, "pois": pois, "areas": areas,
    "layout_comparison": layout_cmp,
    "layout_unmapped_named_osm": unmapped_osm_inside_named,
    "gates": [{"osm": key(e), "x": round(e.point[0], 1), "z": round(e.point[1], 1),
               "in_old": key(e) in OLD_FEATS,
               "tags": {k: v for k, v in e.tags.items() if k in ("barrier", "name", "entrance", "access")}}
              for e in els if (e.tags.get("barrier") == "gate") and (e.point and boundary.contains(*e.point) or
                                                                     any(boundary.contains(*p) for l in e.lines for p in l))],
}

(HERE / "map_analysis.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
print("wrote map_analysis.json")
print(json.dumps(out["counts"], ensure_ascii=False, indent=1)[:3000])
print("layout:", len(layout), "mapped:", sum(1 for r in layout_cmp if r["mapped_osm"]),
      "unmapped game:", [r["id"] for r in layout_cmp if not r["mapped_osm"]])
