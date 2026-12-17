using UnityEngine;

namespace FeicuiCampus
{
    // The college groups use surveyed polygon hulls. Keep them out of the rectangular
    // exterior generator and use the very same entrance axes as the Blender porches.
    internal readonly struct CampusCollegeDoor
    {
        internal const float Deck = .38f;
        // The entry mat is in front of a glazed curtain wall. Transfer while the
        // capsule still has room, even at a low frame rate.
        internal const float Plane = -.67f;
        internal readonly CampusBuilding Building;
        internal readonly Vector3 Gate, Exit;
        internal readonly Quaternion Rotation, Inverse;

        internal static readonly CampusCollegeDoor[] All =
        {
            new(0, "Design", "建艺馆", "DESIGN & ARTS", 26.98f, CampusBuildingKind.Arts, 0, 1),
            new(1, "Lab01", "1号实验楼", "LABORATORY 01", 20.38f, CampusBuildingKind.Science, 1, 5),
            new(2, "Lab02", "2号实验楼", "LABORATORY 02", 20.38f, CampusBuildingKind.Science, 6, 5),
            new(3, "Lab05", "5号实验楼", "LABORATORY 05", 21.73f, CampusBuildingKind.Science, 11, 1),
            new(4, "Food", "食品与生物工程学院", "FOOD SCIENCE", 25.66f, CampusBuildingKind.Science, 12, 1),
            new(5, "CollegeA", "新工训大楼 A 座", "ENGINEERING TRAINING A", 22.9f, CampusBuildingKind.Science, 13, 1),
            new(6, "CollegeB", "新工训大楼 B 座", "ENGINEERING TRAINING B", 42.5f, CampusBuildingKind.Science, 14, 1),
            new(7, "Fitness", "体测中心", "FITNESS CENTRE", 9.14f, CampusBuildingKind.Sport, 15, 1),
            new(8, "Lab03", "3号实验楼", "LABORATORY 03", 20.38f, CampusBuildingKind.Science, 16, 1),
            new(9, "Lab04", "4号实验楼", "LABORATORY 04", 20.38f, CampusBuildingKind.Science, 17, 1)
        };

        private CampusCollegeDoor(int i, string model, string name, string english, float height,
            CampusBuildingKind kind, int firstRing, int rings)
        {
            Gate = CampusSitePlan.World(CampusColleges.Entrances[i]);
            Rotation = Quaternion.LookRotation(Gate - CampusSitePlan.World(CampusColleges.Approaches[i]));
            Inverse = Quaternion.Inverse(Rotation);
            Exit = Gate + Rotation * new Vector3(0, Deck + .045f, -1.72f);
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            for (int ring = firstRing; ring < firstRing + rings; ++ring)
                foreach (Vector2 point in CampusColleges.Footprints[ring])
                    bounds.Encapsulate(Inverse * (CampusSitePlan.World(point) - Gate));
            Vector3 center = Gate + Rotation * bounds.center;
            Building = new CampusBuilding("college-" + model, name, english, center.x, center.z,
                bounds.size.x, bounds.size.z, height, Rotation.eulerAngles.y, kind);
        }

        internal Vector3 Local(Vector3 world) => Inverse * (world - Gate);
        internal static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; ++i)
                if (All[i].Building.Id == id) return i;
            return -1;
        }
    }
}
