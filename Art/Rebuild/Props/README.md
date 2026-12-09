# Feicui Campus outdoor fixtures

`Feicui_Prop_Library.blend` contains the editable source with named component meshes, ground pivots, packed textures, and four preview scenes. `build_props.py` builds the Blender library, its Unity FBX files, and the shared URP material. The runtime folder is `FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Props/`.

## Reference decisions

- `north-gate.jpg` shows the tall silver poles and swept single cantilever used for `StreetLamp`.
- `bridge-hfut.jpeg` shows the silver pole, dark lantern frame, and warm opal globe used for `BridgeLantern`. `plaza-hfut.jpg` informs the pale stone, muted exterior colors, and scale of the furniture. The bridge and plaza photographs are from the [HFUT campus landmarks article](https://news.hfut.edu.cn/info/1011/74306.htm).
- The local `campus-osm.xml` contains basketball and other athletics tags around the campus. Hoops use the three existing game courts. © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright).
- Bin shells, rack construction, shelter panels, and road castings are modeled interpretations. Photo detail is insufficient to identify their real-world designs or dimensions.

## Unity placement

Positions and yaw are local to `parent`. All heights and dimensions below are in metres. Positive Y points up.

| Method | Approximate width × height × depth | Pivot and facing |
| --- | --- | --- |
| `TryBench(parent, p, yaw)` | 2.13 × 0.94 × 0.64 | Ground midpoint. Back faces +Z. |
| `TryLamp(parent, p, yaw)` | 0.38 × 4.55 × 1.58 | Ground at pole axis. Arm reaches +Z. `LampLightOffset` is `(0, 4.26, 1.07)` for the caller's light pool. |
| `TryBin(parent, p, yaw = 0)` | 1.02 × 1.02 × 0.46 | Ground midpoint. Both inlets face −Z. |
| `TryLantern(parent, p, yaw = 0)` | 0.42 × 2.68 × 0.42 | Mounting point at the mast's base. Suitable for the current White Egret Bridge lantern placements. |

Helpers return `false` on a missing resource so callers can use their existing geometry. `CampusDressing.Exteriors` places the wayfinding and shuttle shelters, bicycle stations, grate and utility cover tiles, and six basketball supports. Sign text stays in `CampusArchitecture.Sign` so translations and anchors can still be edited in one place. Shuttle post and bicycle rack collision use the existing boxes.

## Rebuild

From the repo root in PowerShell, with the Blender executable on `PATH` or at the path below:

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 7 --python ./Art/Rebuild/Props/build_props.py -- --render
```

`--render-only` refreshes the Blender library and previews from the existing Unity texture atlas. Blender previews use Chinese glyph outlines generated from the local font at render time. Unity signs continue to use the game's dynamic font.
