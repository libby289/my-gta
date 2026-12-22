using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    /// <summary>Retain individual plant transforms for local destruction, but submit repeated
    /// foliage as visible mesh instances rather than 3 renderers and a native LOD evaluation per plant.</summary>
    [DefaultExecutionOrder(220)]
    internal sealed class CampusSceneryBudget : MonoBehaviour
    {
        private const int Small = 26, Regular = 27;
        // Add a small hysteresis band around the two vegetation LOD thresholds. Without it,
        // tiny camera motion around a threshold can rebuild the batch with a different mesh
        // every 0.12 s, which reads as foliage flicker when TAA is enabled.
        private const float FineExitScreen = .165f, FineEnterScreen = .195f;
        private const float MediumExitScreen = .052f, MediumEnterScreen = .068f;
        private readonly Plane[] planes = new Plane[6];
        private readonly List<Plant> plants = new(4900);
        private readonly Dictionary<Mesh, Batch> batches = new();
        private Camera view;
        private struct Plant
        {
            public GameObject root;
            public Matrix4x4 matrix;
            public Vector3 center;
            public float radius, sizeSquared;
            public Batch fine, medium, far;
            public bool shrub;
            public sbyte lod;
        }
        private sealed class Batch
        {
            private readonly Mesh mesh;
            private RenderParams draw;
            // Non-uniform scale requires a second matrix per instance. Keep submissions
            // below both constant-buffer limits and Unity's platform instance cap.
            private readonly List<Matrix4x4[]> pages = new() { new Matrix4x4[250] };
            private int count;
            public Batch(Mesh m, MeshRenderer renderer)
            {
                mesh = m;
                draw = new RenderParams(renderer.sharedMaterial)
                {
                    shadowCastingMode = renderer.shadowCastingMode,
                    receiveShadows = renderer.receiveShadows,
                    lightProbeUsage = LightProbeUsage.Off,
                    motionVectorMode = MotionVectorGenerationMode.Camera,
                    layer = renderer.gameObject.layer
                };
            }
            public void Add(in Matrix4x4 matrix)
            {
                int page = count / 250;
                if (page == pages.Count) pages.Add(new Matrix4x4[250]);
                pages[page][count++ % 250] = matrix;
            }
            public void Reset() => count = 0;
            public void Draw()
            {
                for (int i = 0; i < count; i += 250)
                    Graphics.RenderMeshInstanced(draw, mesh, 0, pages[i / 250], Mathf.Min(count - i, 250));
            }
        }

        internal static void Bind(Transform exterior, Camera camera)
        {
            if (!camera || !exterior) return;
            var budget = exterior.gameObject.AddComponent<CampusSceneryBudget>();
            budget.view = camera;
            if (SystemInfo.supportsInstancing)
            {
                foreach (var group in exterior.GetComponentsInChildren<LODGroup>(true))
                {
                    if (group.transform.childCount != 3 || !group.name.EndsWith(" · rebuilt", StringComparison.Ordinal)) continue;
                    budget.TryBatch(group);
                }
            }
            // Camera-only cutoffs. Never touch a gameplay collider, terrain or a building shell.
            if (!string.IsNullOrEmpty(LayerMask.LayerToName(Small)) || !string.IsNullOrEmpty(LayerMask.LayerToName(Regular))) return;
            foreach (var renderer in exterior.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.gameObject.layer != 0 || renderer.TryGetComponent<Collider>(out _) || !renderer.enabled) continue;
                string id = renderer.name;
                if (id == "Bench" || id == "WastePair" || id == "BridgeLantern" || id == "Wayfinding" ||
                    id == "LakeshoreRail3m" || id.StartsWith("Road hardware (", StringComparison.Ordinal))
                    renderer.gameObject.layer = Small;
                else if (id == "StreetLamp" || id == "PerimeterFence6m(Clone)" || id == "Fittings" ||
                         id.EndsWith("_Fittings", StringComparison.Ordinal) || id.StartsWith("Avenue lamps ", StringComparison.Ordinal) ||
                         renderer.GetComponentInParent<CampusBicycle>() || renderer.GetComponentInParent<CampusVehicle>())
                    renderer.gameObject.layer = Regular;
            }
            SetRanges(camera, false);
        }

        internal static void SetRanges(Camera camera, bool reflected)
        {
            if (!string.IsNullOrEmpty(LayerMask.LayerToName(Small)) || !string.IsNullOrEmpty(LayerMask.LayerToName(Regular))) return;
            var ranges = camera.layerCullDistances;
            ranges[Small] = reflected ? 72f : 148f;
            ranges[Regular] = reflected ? 158f : 295f;
            camera.layerCullDistances = ranges;
        }

        private Batch Resolve(Transform node)
        {
            if (!node.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || !r.sharedMaterial || !r.sharedMaterial.enableInstancing ||
                !node.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || filter.sharedMesh.subMeshCount != 1) return null;
            if (!batches.TryGetValue(filter.sharedMesh, out var batch))
                batches.Add(filter.sharedMesh, batch = new Batch(filter.sharedMesh, r));
            return batch;
        }
        private void TryBatch(LODGroup level)
        {
            Transform root = level.transform;
            Batch a = Resolve(root.GetChild(0)), b = Resolve(root.GetChild(1)), c = Resolve(root.GetChild(2));
            if (a == null || b == null || c == null) return;
            var s = root.lossyScale;
            float size = level.size * Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            plants.Add(new Plant
            {
                root = root.gameObject, matrix = root.localToWorldMatrix, center = root.TransformPoint(level.localReferencePoint),
                radius = size * .82f, sizeSquared = size * size, fine = a, medium = b, far = c,
                shrub = root.name.StartsWith("Shrub", StringComparison.Ordinal) || root.name.StartsWith("Reed", StringComparison.Ordinal),
                lod = -1
            });
            level.enabled = false;
            for (int i = 0; i < 3; ++i) root.GetChild(i).GetComponent<MeshRenderer>().enabled = false;
        }

        private float resampleAt;
        private Vector3 sampleEye;
        private Quaternion sampleRotation;
        private float sampleFov, sampleAspect;
        internal void Invalidate() => resampleAt = 0;

        private void LateUpdate()
        {
            if (!view || !view.isActiveAndEnabled || plants.Count == 0) return;
            // Redraw every frame, but reuse visibility and LOD between small camera
            // motions. Fast travel, an abrupt cut or local damage invalidates immediately.
            Vector3 eye = view.transform.position;
            Quaternion rotation = view.transform.rotation;
            if (Time.unscaledTime >= resampleAt || (sampleEye - eye).sqrMagnitude > 1.44f ||
                Quaternion.Angle(rotation, sampleRotation) > .85f || Mathf.Abs(view.fieldOfView - sampleFov) > .55f ||
                Mathf.Abs(view.aspect - sampleAspect) > .01f)
            {
                sampleEye = eye;
                sampleRotation = rotation;
                sampleFov = view.fieldOfView;
                sampleAspect = view.aspect;
                resampleAt = Time.unscaledTime + .12f;
                Rebuild(eye);
            }
            foreach (var batch in batches.Values) batch.Draw();
        }

        private void Rebuild(Vector3 eye)
        {
            foreach (var batch in batches.Values) batch.Reset();
            GeometryUtility.CalculateFrustumPlanes(view, planes);
            float screen = 2f * Mathf.Tan(.5f * Mathf.Deg2Rad * view.fieldOfView);
            float sq = screen * screen;
            float end = CampusRuntimeVisualQuality.High ? Mathf.Min(770f, RenderSettings.fogEndDistance) : 480f;
            for (int i = 0; i < plants.Count; ++i)
            {
                Plant plant = plants[i];
                float d2 = (plant.center - eye).sqrMagnitude;
                if (d2 > end * end || (plant.shrub && d2 * sq * .009f * .009f > plant.sizeSquared)) continue;
                // Keep nearby off-screen shadow casters and the mirrored shoreline.
                if (d2 > 75f * 75f && !Visible(plant.center, plant.radius + 5f)) continue;
                if (!plant.root.activeInHierarchy) continue;

                float projected = Mathf.Max(sq * d2, .000001f);
                float screenSizeSquared = plant.sizeSquared / projected;
                int lod = plant.lod;
                if (lod < 0)
                {
                    lod = screenSizeSquared >= .18f * .18f ? 0 :
                        screenSizeSquared >= .06f * .06f ? 1 : 2;
                }
                else if (lod == 0)
                {
                    if (screenSizeSquared < FineExitScreen * FineExitScreen) lod = 1;
                }
                else if (lod == 1)
                {
                    if (screenSizeSquared > FineEnterScreen * FineEnterScreen) lod = 0;
                    else if (screenSizeSquared < MediumExitScreen * MediumExitScreen) lod = 2;
                }
                else if (screenSizeSquared > MediumEnterScreen * MediumEnterScreen)
                {
                    lod = 1;
                }

                plant.lod = (sbyte)lod;
                plants[i] = plant;
                Batch batch = lod == 0 ? plant.fine : lod == 1 ? plant.medium : plant.far;
                batch.Add(plant.matrix);
            }
        }

        private bool Visible(Vector3 center, float radius)
        {
            for (int i = 0; i < 6; i++) if (planes[i].GetDistanceToPoint(center) < -radius) return false;
            return true;
        }
    }
}
