# Feicui Campus Nature

`Black_Swan.blend` contains the sculpted swan hull, layered folded and curled feathers, and a red bill with a band built into the bill mesh. The hull origin is the waterline. The head and neck are a separate mesh with a short pivot inspection animation on frames 1–90. `Campus_Vegetation.blend` contains two willows, two broadleaf trees, a clipped shrub and a reed clump. Toggle the alternate and LOD collections in the Outliner to inspect or edit them. Both Blend files pack their original atlases. The studio grounds and lights are for preview only.

`$env:TEMP\FeicuiRebuildRefs\bridge-hfut.jpeg` supplied the swan, olive willow boughs and draped branches. `plaza-hfut.jpg` supplied the rounded broadleaf crowns, limewashed trunk bases and clipped shrubs. [HFUT campus photography](https://news.hfut.edu.cn/info/1011/74306.htm)

The OpenStreetMap extract confirms the lake outline and island. Plant species and individual positions are visual interpretations of the photos and existing placements. The meshes and textures are original. [OpenStreetMap contributors, lake relation 1319910](https://www.openstreetmap.org/relation/1319910)

## Unity handoff

The pickup point for existing vegetation routines is `CampusRebuiltNature.TryAdd(Transform parent, CampusRebuiltNature.Kind kind, Vector3 worldPosition, float height)`. Call it from the landscaping root in Play mode after the site logic accepts a candidate point and resolves its height. Supported kinds are `Willow`, `Broadleaf`, `Shrub` and `Reed`. `height` is the desired scaled mesh height in metres. The helper returns `true` when it adds a model and `false` when the caller should use the existing model routine. Each instance shares a cached mesh per level and one foliage material. The helper adds visual objects only.

```csharp
if (CampusRebuiltNature.TryAdd(landscaping, CampusRebuiltNature.Kind.Willow, p, height))
{
    for (int i = 0; i < 108; ++i) random.NextDouble();
    return;
}
// Existing Willow() visual fallback follows.
```

`TryAdd` hashes the position for appearance variation independently of the placement RNG. For identical placement from the current seed, keep consuming the existing visual RNG draws on successful replacements. The existing `Willow`, `Tree`, `Plant` and grove branch loops consume 108, 23, 2 or 14, and 15 draws respectively per accepted point, excluding the height and candidate draws before those loops. Call the grove's `occupied.Add(point)` for every accepted tree.

`CampusSwans.cs` calls `TryBuildSwan(Transform body, Transform neck)` for the prototype. It uses the existing `(0, .25, .54)` Unity neck pivot and route, wake and pose logic. The old geometry remains the fallback if the imported assets fail to load.

## Assets and checks

| Mesh | Near triangles | Medium triangles | Far triangles |
| --- | ---: | ---: | ---: |
| Willow (each) | 6,634 | 2,642 | 706 |
| Broadleaf (each) | 5,756 | 1,434 | 466 |
| Shrub | 262 | 150 | 90 |
| Reed | 56 | 32 | 8 |
| Swan (hull plus neck) | 13,552 | 3,780 | — |

`Resources/Rebuild/Nature` contains 22 little-endian mesh buffers and two URP Lit materials with two atlases. The `FCM1` export stores Unity-space position, normal and UV in each vertex, followed by 16-bit triangle indices. This fixes metres, winding, the waterline, and the neck's local pivot without depending on a model importer's axis settings. Foliage uses two-sided alpha clipping with coverage-preserving mipmaps. The distant plant levels skip shadow casting. Instance transforms and each plant's LOD group are created at runtime. Campus-wide draw calls and frame rates need a Play-mode profile after integration.

From the project root, regenerate with Blender 5.3 and validate with Python.

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 2 --python .\Art\Rebuild\Nature\build_nature.py
py .\Art\Rebuild\Nature\verify_nature.py
```

The Blender CLI rendered `Previews/Rebuild/Nature/Black_Swan.png` and `Campus_Vegetation.png`. Both were inspected, along with `Campus_Vegetation_LODs.png`, which shows willow LOD1 and LOD2 followed by broadleaf LOD1 and LOD2. The mesh verifier checks file sizes, atlas UVs, normal lengths, indices, material bindings and swan bounds relative to the pivot. Roslyn compiled the 38 current runtime scripts against the Unity 6000.6.11f1 assembly references. In-scene material loading, LOD behavior and motion still need verification in the coordinated Unity session.

Unity implementation references used `craft-game-floors` (art direction and character motion) and `unity-cli`, with the engine [LODGroup.SetLODs](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/LODGroup.SetLODs.html) and [Mesh.SetIndices](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Mesh.SetIndices.html) references.
