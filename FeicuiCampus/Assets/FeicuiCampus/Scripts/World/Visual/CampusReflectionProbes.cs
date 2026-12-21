using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // A handful of scripted realtime reflection probes at the places the player sees glass and
    // wet paving up close: north gate forecourt, science centre, library, east-wind plaza,
    // lakeside path and the teaching court. Cubemaps are captured face-by-face (IndividualFaces)
    // so a refresh never stalls a frame, and re-rendered whenever the campus period changes.
    [DisallowMultipleComponent]
    internal sealed class CampusReflectionProbes : MonoBehaviour
    {
        private struct Spot
        {
            public string name;
            public Vector3 position;
            public Vector3 box;
            public int resolution;
            public int importance;
        }

        private ReflectionProbe[] probes;

        internal static CampusReflectionProbes Create(Transform parent)
        {
            var host = CampusGeometry.Child(parent, "Campus reflection probes");
            var rig = host.AddComponent<CampusReflectionProbes>();
            rig.Build();
            return rig;
        }

        private void Build()
        {
            CampusBuilding science = CampusLayout.Building("science");
            CampusBuilding library = CampusLayout.Building("library");
            CampusBuilding welcome = CampusLayout.Building("welcome");

            // Ground is near zero everywhere here; add the eye-ish height above it so probes sit
            // in open air with a clear view of facades instead of inside the paving.
            Vector3 GateForecourt = new Vector3(CampusSitePlan.Gate.x, 0f, CampusSitePlan.Gate.z - 20f);
            Vector3 ScienceWest = science.Entrance + science.Outward * 18f;
            Vector3 ScienceEast = science.Position + science.Rotation * new Vector3(0f, 0f, -science.Depth * .5f - 16f);
            Vector3 LibrarySouth = library.Entrance + library.Outward * 26f;
            Vector3 WelcomePlaza = welcome.Entrance + welcome.Outward * 18f;
            Vector3 EastWind = new Vector3(CampusLayout.EventDesk.x, 0f, CampusLayout.EventDesk.z + 20f);
            Vector3 Lakeside = new Vector3(24f, 0f, 104f);
            Vector3 TeachingCourt = CampusSitePlan.TeachingCourt;

            Spot[] spots =
            {
                Lift("北门广场", GateForecourt, 4.6f, new Vector3(150f, 46f, 90f), 256, 3),
                Lift("科教楼西广场", ScienceWest, 6f, new Vector3(110f, 64f, 120f), 256, 3),
                Lift("科教楼北广场", ScienceEast, 6f, new Vector3(180f, 64f, 110f), 128, 2),
                Lift("图书馆南广场", LibrarySouth, 6.5f, new Vector3(130f, 56f, 130f), 256, 2),
                Lift("游客中心广场", WelcomePlaza, 4.8f, new Vector3(120f, 42f, 120f), 128, 1),
                Lift("东风广场", EastWind, 5f, new Vector3(120f, 46f, 120f), 128, 1),
                Lift("励人湖东岸", Lakeside, 4.2f, new Vector3(150f, 44f, 160f), 256, 2),
                Lift("教学区中心", TeachingCourt, 5.6f, new Vector3(160f, 50f, 160f), 128, 1),
            };

            probes = new ReflectionProbe[spots.Length];
            for (int i = 0; i < spots.Length; ++i)
            {
                Spot spot = spots[i];
                var child = CampusGeometry.Child(transform, "Reflection probe · " + spot.name);
                child.transform.position = spot.position;
                var probe = child.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.resolution = spot.resolution;
                probe.hdr = true;
                probe.size = spot.box;
                probe.boxProjection = true;
                probe.blendDistance = Mathf.Clamp(Mathf.Min(spot.box.x, spot.box.z) * .08f, 6f, 10f);
                probe.intensity = .92f;
                probe.importance = spot.importance;
                probe.nearClipPlane = .3f;
                probe.farClipPlane = 460f;
                probe.shadowDistance = 72f;
                probe.renderDynamicObjects = true;
                probe.cullingMask = ~0;
                probe.clearFlags = ReflectionProbeClearFlags.Skybox;
                probe.enabled = true;
                probes[i] = probe;
            }
        }

        private static Spot Lift(string name, Vector3 ground, float height, Vector3 box, int resolution, int importance)
        {
            return new Spot
            {
                name = name,
                position = ground + Vector3.up * height,
                box = box,
                resolution = resolution,
                importance = importance
            };
        }

        // Re-capture every probe. IndividualFaces spreads the six faces of each cube across
        // frames, so calling this on a period change costs six frames rather than a hitch.
        internal void Refresh()
        {
            if (probes == null) return;
            for (int i = 0; i < probes.Length; ++i)
                if (probes[i] && probes[i].enabled) probes[i].RenderProbe();
        }

        private void OnDestroy()
        {
            probes = null;
        }
    }
}
