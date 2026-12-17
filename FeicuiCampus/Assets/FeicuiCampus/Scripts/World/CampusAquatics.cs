using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // Exterior only. The oriented bounds include the fence, sill and closed north gate.
    // OSM way 325191847, fitted to the existing walks. See Art/Rebuild/Aquatics.
    internal static class CampusAquatics
    {
        private const string Group = "东区 · 露天游泳池";
        private const string Resource = "Rebuild/Aquatics/EastPool";
        private const float HalfWidth = 13.2f, HalfLength = 22.8f;
        private const float Fence = .30f, Top = 2.08f;
        internal static readonly Vector3 Center = new(497f, 0f, 312.2f);
        private static readonly Quaternion Orientation = Quaternion.Euler(0f, .2104f, 0f);
        private static readonly Quaternion ToLocal = Quaternion.Inverse(Orientation);

        // Campus-space planting test, independent of Build order. Never edits existing vegetation.
        internal static bool Contains(Vector3 position, float margin = 0f)
        {
            Vector3 local = ToLocal * (position - Center);
            return Mathf.Abs(local.x) <= HalfWidth + margin && Mathf.Abs(local.z) <= HalfLength + margin;
        }

        internal static void Build(Transform root, CampusMaterials m)
        {
            if (!root || root.Find(Group)) return;
            var model = Resources.Load<GameObject>(Resource);
            if (!model)
            {
                Debug.LogError($"Missing pool exterior at {Resource}", root);
                return;
            }

            var site = CampusGeometry.Child(root, Group).transform;
            site.SetLocalPositionAndRotation(Center, Orientation);
            var exterior = Object.Instantiate(model, site, false);
            exterior.name = "EastPool";
            MeshRenderer Mesh(string name)
            {
                var child = exterior.transform.Find(name);
                return child ? child.GetComponent<MeshRenderer>() : null;
            }
            var detail = Mesh("AqNear");
            var water = Mesh("AqSurface");
            var gate = Mesh("AqGate");
            var deck = Mesh("AqBowl");
            var fence = Mesh("AqFence");
            var far = Mesh("AqDistant");
            if (!detail || !water || !gate || !deck || !fence || !far)
            {
                Debug.LogError($"Incomplete {Resource} hierarchy. Check FBX import settings.", exterior);
                Object.Destroy(site.gameObject);
                return;
            }

            // The asymmetric north gate also identifies imports with both horizontal axes reversed.
            if (site.InverseTransformPoint(gate.bounds.center).z < 0f)
                exterior.transform.localRotation = Quaternion.Euler(0, 180, 0) * exterior.transform.localRotation;

            water.gameObject.layer = 4; // Water is omitted from the lake reflection camera.
            water.shadowCastingMode = ShadowCastingMode.Off;
            far.shadowCastingMode = ShadowCastingMode.Off;
            var fittings = detail.gameObject.AddComponent<LODGroup>();
            fittings.SetLODs(new[] { new LOD(.24f, new Renderer[] { detail }) });
            fittings.RecalculateBounds();
            var perimeter = exterior.AddComponent<LODGroup>();
            perimeter.SetLODs(new[] {
                new LOD(.075f, new Renderer[] { deck, fence, gate }),
                new LOD(0f, new Renderer[] { far })
            });
            perimeter.RecalculateBounds();

            // Perimeter only. No lid, walkable water plane, proximity trigger or gameplay registration.
            const float bottom = -.08f;
            for (int s = -1; s <= 1; s += 2)
            {
                Wall(s * (HalfWidth - Fence * .5f), 0f, Fence, 2f * HalfLength);
                Wall(0f, s * (HalfLength - Fence * .5f), 2f * (HalfWidth - Fence), Fence);
            }
            var lintel = site.gameObject.AddComponent<BoxCollider>();
            lintel.center = new Vector3(1.62f, 2.33f, 22.64f);
            lintel.size = new Vector3(3.84f, .50f, .30f);

            void Wall(float x, float z, float width, float length)
            {
                var wall = site.gameObject.AddComponent<BoxCollider>();
                wall.center = new Vector3(x, (bottom + Top) * .5f, z);
                wall.size = new Vector3(width, Top - bottom, length);
            }
        }
    }
}
