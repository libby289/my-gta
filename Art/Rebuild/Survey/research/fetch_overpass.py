"""Fetch current OpenStreetMap data for the HFUT Feicui Lake campus area via Overpass API.

Usage:  python fetch_overpass.py            # fetch all parts, build overpass_campus.json
        python fetch_overpass.py <part>     # fetch one part only

Data (c) OpenStreetMap contributors, ODbL 1.0.  Run on 2026-12-16.
"""
import json
import subprocess
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
RAW = HERE / "raw"
RAW.mkdir(exist_ok=True)

# south, west, north, east  (slightly wider than the campus proper, covers
# Danxia Rd / Feicui Rd / Jinxiu Ave fringe as requested)
BBOX = "31.760,117.185,31.783,117.215"

MIRRORS = [
    "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
    "https://overpass-api.de/api/interpreter",
    "https://overpass.kumi.systems/api/interpreter",
    "https://overpass.private.coffee/api/interpreter",
]
UA = "FeicuiCampusResearch/1.0 (HFUT Feicui Lake campus reconstruction survey)"

BASE = f'[out:json][timeout:180]'

GROUPS = {
    # buildings only (fast, small)
    "buildings": (
        f'[out:json][timeout:180];('
        f'nwr["building"]({BBOX});'
        f'nwr["building:part"]({BBOX});'
        f');out tags geom;'
    ),
    # road / path network and associated linear features
    "highways": (
        f'[out:json][timeout:180];('
        f'nwr["highway"]({BBOX});'
        f'nwr["area:highway"]({BBOX});'
        f'nwr["junction"]({BBOX});'
        f'nwr["railway"]({BBOX});'
        f');out tags geom;'
    ),
    # land use, water, vegetation, leisure, POIs
    "landuse_poi": (
        f'[out:json][timeout:180];('
        f'nwr["landuse"]({BBOX});'
        f'nwr["natural"]({BBOX});'
        f'nwr["leisure"]({BBOX});'
        f'nwr["waterway"]({BBOX});'
        f'nwr["amenity"]({BBOX});'
        f'nwr["sport"]({BBOX});'
        f'nwr["tourism"]({BBOX});'
        f'nwr["historic"]({BBOX});'
        f'nwr["shop"]({BBOX});'
        f'nwr["healthcare"]({BBOX});'
        f'nwr["office"]({BBOX});'
        f'nwr["craft"]({BBOX});'
        f'nwr["man_made"]({BBOX});'
        f'nwr["barrier"]({BBOX});'
        f'nwr["power"]({BBOX});'
        f'nwr["public_transport"]({BBOX});'
        f'nwr["entrance"]({BBOX});'
        f'nwr["emergency"]({BBOX});'
        f'nwr["military"]({BBOX});'
        f'nwr["place"]({BBOX});'
        f');out tags geom;'
    ),
}


def fetch(name, query):
    out = RAW / f"{name}.json"
    if out.exists() and out.stat().st_size > 500:
        try:
            d = json.loads(out.read_text(encoding="utf-8"))
            if "elements" in d and len(d["elements"]) > 0:
                print(f"[{name}] cached {out.name}: {len(d['elements'])} elements")
                return out
        except Exception:
            pass
    for attempt in range(1, 7):
        for mirror in MIRRORS:
            tmp = RAW / f"{name}.part"
            cmd = [
                "curl", "-sS", "-m", "300", "-A", UA,
                "-H", "Accept: application/json",
                "-o", str(tmp), "-w", "%{http_code} %{size_download} %{time_total}",
                "--data-urlencode", "data=" + query, mirror,
            ]
            t0 = time.time()
            try:
                r = subprocess.run(cmd, capture_output=True, text=True, timeout=320)
                w = r.stdout.strip()
            except subprocess.TimeoutExpired:
                w = "timeout"
            stamp = time.strftime("%H:%M:%S")
            print(f"{stamp} [{name}] attempt {attempt} {mirror.split('/')[2]}: {w}", flush=True)
            if r.returncode == 0 and tmp.exists() and tmp.stat().st_size > 200:
                try:
                    d = json.loads(tmp.read_text(encoding="utf-8"))
                    if "elements" in d and len(d["elements"]) > 0:
                        tmp.replace(out)
                        print(f"  ok: {len(d['elements'])} elements, osm_base={d.get('osm3s', {}).get('timestamp_osm_base')}", flush=True)
                        return out
                except Exception as e:
                    txt = tmp.read_text(encoding="utf-8", errors="replace")[:200].replace("\n", " ")
                    print(f"  invalid JSON ({e}): {txt}", flush=True)
            time.sleep(3)
    raise SystemExit(f"failed to fetch {name}")


def main():
    which = sys.argv[1:] or list(GROUPS)
    for name in which:
        fetch(name, GROUPS[name])
    if all((RAW / f"{n}.json").exists() for n in GROUPS):
        elements, seen = [], set()
        meta = {}
        for n in GROUPS:
            d = json.loads((RAW / f"{n}.json").read_text(encoding="utf-8"))
            meta[n] = {"osm_base": d.get("osm3s", {}).get("timestamp_osm_base"), "elements": len(d["elements"])}
            for e in d["elements"]:
                key = (e["type"], e["id"])
                if key in seen:
                    continue
                seen.add(key)
                elements.append(e)
        merged = {
            "version": 0.6,
            "generator": "Overpass API (merged by fetch_overpass.py)",
            "osm3s": {
                "timestamp_osm_base": max(str(v["osm_base"]) for v in meta.values()),
                "copyright": "The data included in this document is from www.openstreetmap.org. The data is made available under ODbL.",
            },
            "bbox": [float(x) for x in BBOX.split(",")],
            "parts": meta,
            "elements": elements,
        }
        (HERE / "overpass_campus.json").write_text(
            json.dumps(merged, ensure_ascii=False, separators=(",", ":")), encoding="utf-8"
        )
        print("merged", len(elements), "elements ->", HERE / "overpass_campus.json")


if __name__ == "__main__":
    main()
