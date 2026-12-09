# VELA GT detail pass

`VELA_GT_Polished.blend` contains the complete vehicle, studio, door and wheel rigs, and editable detail collection. Frames 1 and 2 show the closed car from front and rear. Frame 24 has both doors open, and `05 | Open cockpit` shows the dash and controls from the driver's side.

The work adds layered lamp collars and seals, machined exhaust lips, upholstered seat seams and buckles, a parked-state instrument cluster and infotainment panel, directional vents, physical switchgear and pedals, and door-card speakers, pockets and switches. The fixed sill trim stays with the chassis. A section of the static body loft across the interior was cleared to expose the seats and controls. Aston Martin's Vantage design release informed the separation of headlamp optics and DRLs. Porsche's 911 GT3 cockpit release informed the bucket seat treatment. [Aston Martin design reference](https://media.astonmartin.com/introducing-new-vantage-engineered-for-real-drivers/?lang=eng) · [Porsche cockpit reference](https://newsroom.porsche.com/en/press-kits/911-GT3/Cockpit-and-interior.html)

## Unity integration

The installed asset is `FeicuiCampus/Assets/FeicuiCampus/Models/VELA_GT/VELA_GT.fbx`. Blender's FBX reimport verified the 30-node hierarchy, 19 mesh names, transforms and material assignments. The FBX tree comparison verified the original nodes and material connections, the wheel, caliper, glass and `Tail_Light` mesh payloads, and the original retained faces in the four edited meshes. There are 339,276 triangles per full car. The pass added 17,365 detail triangles and removed 3,286 triangles from the interior loft.

Expected model-space Unity positions in metres, using Unity's X-right, Y-up, Z-forward axes. Each wheel roller has zero local translation under its carrier. Door fittings ride with the matching hinge, which travels 64 degrees around the car's up axis.

| Runtime node | X | Y | Z |
|---|---:|---:|---:|
| `Carrier_FL_Export` | -0.805 | 0.344 | 1.416 |
| `Carrier_FR_Export` | 0.805 | 0.344 | 1.416 |
| `Carrier_RL_Export` | -0.823 | 0.350 | -1.461 |
| `Carrier_RR_Export` | 0.823 | 0.350 | -1.461 |
| `Door_L_Export` | -0.866 | 0.695 | 0.786 |
| `Door_R_Export` | 0.866 | 0.695 | 0.786 |

Integrated Unity reimport, Play mode and packaging are part of the main rebuild task. Verify the existing prefab references, door motion, wheel spin and steering, and `Tail_Light` braking during that pass.

## Regenerate and verify in background Blender 5.3

Run from the repository root. Get the original FBX from its initial local commit so the tool can preserve the import contract. `--out` takes a staging directory. `--previews` renders the front, rear, both doors open and cockpit views.

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
$tool = 'Art/Rebuild/Transport/VELA_GT'
$model = 'FeicuiCampus/Assets/FeicuiCampus/Models/VELA_GT/VELA_GT.fbx'
$scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('vela-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $scratch | Out-Null
$archive = Join-Path $scratch 'original.zip'
git archive --format=zip --output=$archive 9bedcf21c70c4d42bcf44cf0c6744f4af63709af -- $model
if ($LASTEXITCODE -ne 0) { throw 'Original FBX archive failed' }
Expand-Archive -LiteralPath $archive -DestinationPath $scratch
$base = Join-Path $scratch $model
$staging = Join-Path $scratch 'stage'
& $blender -b --factory-startup 'Art/VELA_GT/VELA_GT_Rigged.blend' --python-exit-code 2 `
    -P "$tool/polish_vela.py" -- --baseline-fbx $base --out $staging --previews "$staging/previews"
if ($LASTEXITCODE -ne 0) { throw 'VELA GT generation failed' }
& $blender -b --factory-startup --python-exit-code 2 -P "$tool/verify_vela.py" -- $base "$staging/VELA_GT.fbx"
```
