# Feicui Campus civil assets

`Feicui_Civil.blend` contains three editable scenes. In each scene, `EDIT` contains the component meshes and the game pivot, and `RENDER` contains the preview ground, lighting, and camera. The four original albedo textures are packed. Each Unity FBX is a single static mesh, with shared URP Lit materials and collider generation disabled.

| Unity resource under `Rebuild/Civil/` | Placement and bounds | Triangles | Material slots |
| --- | --- | ---: | ---: |
| `GardenCrossing` | Pivot at the center of the structural deck top. World placement `(-12, .045, 0)` gives X `-84…60` and Z `-6.25…6.25`. The 9.20 m roadway is centered and the 1.38 m walks are centered at Z ±5.27. The rail axes are at Z ±5.95. | 19,588 | 6 |
| `PerimeterFence6m` | Ground-level start pivot with +Z forward. The masonry plinth and the rails run from Z 0 to 6. The start pier cap extends 0.335 m behind the pivot, as in the existing boundary layout. Width across the cap is 0.68 m. | 628 | 3 |
| `LakeshoreRail3m` | Ground-level start pivot with +Z forward. Overall 3.00 m long, 0.30 m wide, and 0.880 m high. | 320 | 2 |

## Runtime handoff

```csharp
CampusRebuiltCivil.TryGardenCrossing(parent, new Vector3(-12f, .045f, 0f));
CampusRebuiltCivil.TryPerimeterFence(root, a, c);
CampusRebuiltCivil.TryLakeshoreRail(root, from, to);
```

All three calls return `true` when the mesh was placed. In `BuildGardenCrossing`, treat the body, road, paving, and rail drawing as one visual fallback and keep the deck and two railing colliders outside that branch. In `Boundary`, perform the gate-opening check first, use the fence hook in place of `Fence(b, m, a, c)`, and keep the boundary collider on its existing path. The fence and optional lakeshore module orient their local +Z from `from` to `to` and fit the horizontal length. The 6 m fence is designed with one pier at each segment start. Repeat placement gives one pier per join, and the final partial segment scales along its length, including its pier. The old `Fence` also renders small shrubs, so retain that portion separately if those periodic shrubs are desired with the rebuilt fence.

## References

- Cached `%TEMP%/FeicuiRebuildRefs/bridge-hfut.jpeg` shows the pale squared piers, stepped trim, and inset parapet panels at White Egret Bridge. `lake-class.jpg` shows pale rectangular paving on a lakeside walk. The Garden crossing retains its separate flat, drivable geometry from `CampusEnvironment`. [HFUT campus photography](https://news.hfut.edu.cn/info/1011/74306.htm)
- Reviewed the cached OSM extract and the [site map preview](../../../Previews/Rebuild/Site/openstreetmap_reference.png) for lake and campus context. The stone coursing, fence ironwork, and Garden crossing finish are interpretations because the reviewed photos do not show those assets in detail. [© OpenStreetMap contributors](https://www.openstreetmap.org/copyright)

## Regenerate

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --disable-autoexec -t 8 --python-exit-code 6 --python ./Art/Rebuild/Civil/build_civil.py -- --render
```

The generator writes the editable source, the Unity assets and their import metadata, and the three preview images in `Previews/Rebuild/Civil/`.
