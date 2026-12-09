using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        private enum FurnitureStyle { Study, Teaching, Lab, Dining, Office }
        private enum CounterStyle { Service, Library, Teaching, Dining }

        // Props are visual only. The placement methods keep ownership of the original gameplay colliders.
        private static class InteriorKit
        {
            private const string Path = "Rebuild/Interiors/";
            internal static readonly Material Finishes = Resources.Load<Material>(Path + "InteriorFinishes");
            internal static readonly Material MuseumGlass = Resources.Load<Material>(Path + "InteriorMuseumGlass");
            internal static readonly Dictionary<string, Mesh> Meshes = LoadMeshes();

            private static Dictionary<string, Mesh> LoadMeshes()
            {
                var meshes = new Dictionary<string, Mesh>(System.StringComparer.Ordinal);
                var model = Resources.Load<GameObject>(Path + "CampusInteriorKit");
                if (model)
                    foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                        if (filter.sharedMesh)
                            meshes.Add(filter.name, filter.sharedMesh);
                return meshes;
            }
        }

        private static bool TryFixture(Transform root, string asset, Vector3 position, float yaw = 0, Vector3? scale = null)
            => TryFixture(root, asset, position, Quaternion.Euler(0, yaw, 0), scale ?? Vector3.one);

        private static bool TryFixture(Transform root, string asset, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            bool glass = asset == "Vitrine" || asset == "VitrineLarge";
            Material material = glass ? InteriorKit.MuseumGlass : InteriorKit.Finishes;
            if (!material || !InteriorKit.Meshes.TryGetValue(asset, out var mesh))
                return false;

            var prop = CampusGeometry.Child(root, asset);
            prop.transform.SetLocalPositionAndRotation(position, rotation);
            prop.transform.localScale = scale;
            prop.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = prop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (glass) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        private static void CeilingFixture(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float width, float depth)
        {
            if (TryFixture(root, "CeilingLight", p, scale: new Vector3(width / 3.12f, 1, depth / .329f))) return;
            b.Box(m.DarkTrim, p - Vector3.up * .015f, new Vector3(width, .12f, depth));
            b.Box(m.Lamp, p - Vector3.up * .095f, new Vector3(width * .94f, .04f, depth * .76f));
        }

        private static void MonitorStation(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            if (TryFixture(root, "MonitorStation", p)) return;
            b.Box(m.Metal, p + new Vector3(0, .08f, .10f), new Vector3(.085f, .16f, .14f));
            b.Box(m.Ink, p + new Vector3(0, .39f, .075f), new Vector3(.86f, .48f, .098f));
            b.Box(m.RoadReflector, p + new Vector3(0, .39f, .016f), new Vector3(.73f, .36f, .019f));
            b.Box(m.Metal, p + new Vector3(0, .02f, -.365f), new Vector3(.62f, .036f, .22f));
        }

        private static void GalleryObject(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, int variant, bool large)
        {
            string asset = variant switch { 0 => "GalleryVase", 1 => "GalleryBronze", _ => "GalleryModel" };
            var size = large ? new Vector3(1.50f, 1.04f, 1.42f) : new Vector3(1.22f, 1.0f, 1.22f);
            var center = p + Vector3.up * (size.y * .5f);
            CampusGeometry.Collider(root, large ? "Exhibition pedestal" : "Gallery plinth", center, size);
            if (TryFixture(root, large ? asset + "Large" : asset, p))
            {
                if (variant != 1) TryFixture(root, large ? "VitrineLarge" : "Vitrine", p);
                ExhibitSpot(root, p);
                return;
            }
            b.Box(m.Curbs, center, size);
            b.Rod(m.Metal, p + Vector3.up * size.y, p + Vector3.up * (size.y + .22f), .25f, .20f, 9);
            b.Ball(variant == 0 ? m.BrightGlass : m.BookGold, p + Vector3.up * (size.y + .53f),
                new Vector3(.27f, .37f, .27f), 0, 10, 6);
        }

        private static void ExhibitSpot(Transform root, Vector3 plinth)
            => GallerySpot(root, "Exhibit accent light", plinth + new Vector3(-.52f, 4.36f, -.61f),
                plinth + Vector3.up * 1.30f, 12f, 58f);

        private static void GalleryWallWash(Transform root, float x)
            => GallerySpot(root, "Gallery wall wash", new Vector3(x, 4.29f, 6.68f),
                new Vector3(x, 2.31f, 8.96f), 14.5f, 86f);

        private static void GallerySpot(Transform root, string name, Vector3 position, Vector3 target, float intensity, float angle)
        {
            var obj = CampusGeometry.Child(root, name);
            obj.transform.SetLocalPositionAndRotation(position, Quaternion.LookRotation(target - position));
            var spot = obj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = CampusMaterials.Paint("FFF0DD");
            spot.intensity = intensity;
            spot.range = 6.5f;
            spot.innerSpotAngle = angle * .55f;
            spot.spotAngle = angle;
            spot.shadows = LightShadows.None;
        }

        private static void Poster(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, bool landscape)
        {
            if (TryFixture(root, landscape ? "OpenPoster" : "ClosedPoster", p)) return;
            b.Box(m.WoodDark, p, new Vector3(1.53f, 1.18f, .14f));
            b.Box(landscape ? m.LeafLight : m.Amber, p + Vector3.back * .096f, new Vector3(1.36f, 1.01f, .045f));
        }

        private static void Notebook(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw, bool open = true)
        {
            if (TryFixture(root, open ? "OpenNotebook" : "BookStack", p, yaw)) return;
            b.Box(open ? m.White : m.BookGold, p + Vector3.up * .021f, new Vector3(.31f, .039f, .24f), yaw);
        }

        private static void DiningMenu(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float width)
        {
            if (TryFixture(root, "CanteenMenu", p, scale: new Vector3(width / 1.19f, 1, 1))) return;
            b.Box(m.Jade, p, new Vector3(width, .53f, .36f));
            b.Box(m.White, p + Vector3.back * .184f, new Vector3(width * .76f, .36f, .018f));
        }

        private static void Handrail(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            Vector3 forward = Vector3.Cross(delta, Vector3.up);
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.Cross(forward, delta));
            if (!TryFixture(root, "StairHandrail", (from + to) * .5f, rotation, new Vector3(delta.magnitude, 1, 1)))
                b.Beam(m.WoodDark, from, to, .085f, .075f);
        }

        private static void CeilingFinish(Transform root, CampusBuildingKind kind, bool workshop)
        {
            // These fittings are suspended above the playable space. The ceiling slab stays intact.
            if (kind == CampusBuildingKind.Arts && !workshop)
                TryFixture(root, "GalleryCeiling", new Vector3(0, 4.540f, 0));
            else if (kind is CampusBuildingKind.Library or CampusBuildingKind.Lecture or CampusBuildingKind.Science)
                foreach (int side in new[] { -1, 1 })
                    TryFixture(root, "AcousticBay", new Vector3(side * 5.56f, 4.530f, 0));
        }
    }
}
