"""Parse Overpass JSON (overpass_campus.json + raw/relations.json), compute
statistics in the project's local metric frame, compare with the old OSM
extract and CampusLayout.cs.  Writes map_analysis.json and prints summaries.

Local frame matches Art/Rebuild/Site/fit_site.py: xyz((lon, lat)).
Data (c) OpenStreetMap contributors, ODbL 1.0.
"""
import json
import math
import re
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[3]
ORIGIN = (117.19785, 31.77148)
FACTOR = (111195 * math.cos(math.radians(ORIGIN[1])), 111195)
OLD_GEOJSON = PROJECT / "Art/Rebuild/Site/osm_feicui_reference.geojson"
LAYOUT_CS = PROJECT / "FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusLayout.cs"
LAKE_OLD = "87494667"
ISLAND_OLD = "89416274"
BOUNDARY = 20701543


def xyz(lon, lat):
    return ((lon - ORIGIN[0]) * FACTOR[0], (lat - ORIGIN[1]) * FACTOR[1])


def ring_metrics(ring):
    """Signed area (m2) and centroid in local metres for a closed list of (x,y)."""
    a = cx = cy = 0.0
    for (x0, y0), (x1, y1) in zip(ring, ring[1:] + ring[:1]):
        c = x0 * y1 - x1 * y0
        a += c
        cx += (x0 + x1) * c
        cy += (y0 + y1) * c
    if abs(a) < 1e-9:
        return 0.0, (sum(p[0] for p in ring) / len(ring), sum(p[1] for p in ring) / len(ring))
    return a * 0.5, (cx / (3 * a), cy / (3 * a))


def join_ways(lines):
    """Join member coordinate lists (list of (lat, lon)) into closed rings."""
    rings, open_lines = [], []
    for line in lines:
        if len(line) >= 2 and line[0] == line[-1]:
            rings.append(list(line))
        else:
            open_lines.append(list(line))
    pending = open_lines
    while pending:
        cur = pending.pop(0)
        changed = True
        while cur[0] != cur[-1] and changed:
            changed = False
            for i, other in enumerate(pending):
                if other[0] == cur[-1]:
                    cur += other[1:]; pending.pop(i); changed = True; break
                if other[-1] == cur[-1]:
                    cur += other[::-1][1:]; pending.pop(i); changed = True; break
                if other[-1] == cur[0]:
                    cur = other[:-1] + cur; pending.pop(i); changed = True; break
                if other[0] == cur[0]:
                    cur = other[::-1][:-1] + cur; pending.pop(i); changed = True; break
        if len(cur) >= 3:
            rings.append(cur)
    return rings


def point_in_ring(ring, x, y):
    inside = False
    for (x0, y0), (x1, y1) in zip(ring, ring[1:] + ring[:1]):
        if (y0 > y) != (y1 > y) and x < x0 + (x1 - x0) * (y - y0) / (y1 - y0):
            inside = not inside
    return inside


def point_in_poly(poly, x, y):
    for sign, ring in poly:
        if point_in_ring(ring, x, y):
            return sign > 0
    return False


def centroid_of(poly):
    A = cx = cy = 0.0
    for sign, ring in poly:
        a, (px, py) = ring_metrics(ring)
        if sign > 0:
            a = abs(a)
        else:
            a = -abs(a)
        # ring_metrics gives signed centroid independent of orientation
        A += a; cx += a * px; cy += a * py
    if abs(A) < 1e-6:
        pts = [p for _, r in poly for p in r]
        return (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts), 0.0)
    return (cx / A, cy / A, A)


class Element:
    def __init__(self, e, rel_geom=None):
        self.raw = e
        self.type = e["type"]
        self.id = e["id"]
        self.tags = e.get("tags", {})
        self.poly = []       # [(sign, ring_local)]
        self.lines = []      # [ring_local] open/closed lines for linear features
        self.point = None    # (x, y)
        g = e
        if self.type == "node":
            self.point = xyz(e["lon"], e["lat"])
        elif self.type == "way":
            pts = [xyz(p["lon"], p["lat"]) for p in e.get("geometry", [])]
            self.lines = [pts]
            if self._is_polygon():
                self.poly = [(1, pts if pts[0] != pts[-1] else pts)]
            self.point = self._way_point(pts)
        elif self.type == "relation":
            r = rel_geom or e
            outers, inners = [], []
            for m in r.get("members", []):
                if m["type"] != "way" or "geometry" not in m:
                    continue
                line = [(p["lat"], p["lon"]) for p in m["geometry"]]
                (inners if m.get("role") == "inner" else outers).append(line)
            # work in local coords after joining (join on lat/lon tuples)
            for lines, sign in ((outers, 1), (inners, -1)):
                for ring in join_ways(lines):
                    self.poly.append((sign, [xyz(lon, lat) for lat, lon in ring]))
            for sign, ring in self.poly:
                if sign > 0:
                    self.lines.append(ring)
            if self.poly:
                cx, cy, A = centroid_of(self.poly)
                self.point = (cx, cy)
                self.area = A
        if not hasattr(self, "area"):
            self.area = sum(sign * abs(ring_metrics(r)[0]) for sign, r in self.poly) if self.poly else 0.0

    def _is_polygon(self):
        t = self.tags
        for k in ("building", "building:part", "landuse", "leisure", "natural", "amenity",
                  "shop", "tourism", "historic", "healthcare", "office", "craft", "military",
                  "place", "area:highway", "building:part"):
            if k in t and t.get(k) not in ("no", "tree", "tree_row", "peak", "ridge", "arete",
                                           "cliff", "scrub", "wood"):
                return True
        if t.get("barrier") in ("fence", "wall", "hedge", "retaining_wall", "city_wall"):
            return True
        if t.get("natural") in ("tree_row",):
            return False
        if t.get("area") == "yes":
            return True
        return False

    @staticmethod
    def _way_point(pts):
        if len(pts) < 3 or pts[0] != pts[-1]:
            # open line: use midpoint by length
            total = sum(math.dist(a, b) for a, b in zip(pts, pts[1:]))
            acc = 0.0
            for a, b in zip(pts, pts[1:]):
                d = math.dist(a, b)
                if acc + d >= total / 2:
                    t = (total / 2 - acc) / d if d else 0
                    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
                acc += d
            return pts[0]
        a, (cx, cy) = ring_metrics(pts)
        return (cx, cy)

    def contains(self, x, y):
        return bool(self.poly) and point_in_poly(self.poly, x, y)


def load():
    d = json.loads((HERE / "overpass_campus.json").read_text(encoding="utf-8"))
    rels = {e["id"]: e for e in json.loads((HERE / "raw/relations.json").read_text(encoding="utf-8"))["elements"]}
    els = []
    for e in d["elements"]:
        els.append(Element(e, rels.get(e["id"]) if e["type"] == "relation" else None))
    return d, els


def line_length(pts):
    return sum(math.dist(a, b) for a, b in zip(pts, pts[1:]))


def fmt(v, n=1):
    return None if v is None else round(v, n)
