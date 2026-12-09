using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        // +X annex. The room and both flights meet only on the level or half-level landings.
        private const float StairMinX = RoomDeckWidth / 2;
        private const float StairWidth = 5f;
        private const float StairMaxX = StairMinX + StairWidth;
        private const float LaneWidth = StairWidth / 2;
        private const float StairDividerX = StairMinX + LaneWidth;
        private const float UpLaneX = StairMinX + LaneWidth / 2;
        private const float DownLaneX = StairDividerX + LaneWidth / 2;
        private const float StairFrontZ = -8.65f;
        private const float StairDoorZ = -6.6f;
        private const float FlightFrontZ = -4.8f;
        private const float FlightBackZ = .3f;
        private const float StairBackZ = 2.65f;
        private const float DoorHalfWidth = 1.2f;
        private const float DoorHeight = 3.05f;
        private const float RailHeight = 1.03f;
        private const float RailInset = .19f;
        private const float LandingDepth = .24f;
        private const float ShaftWall = .22f;

        private static void SolidBox(Transform root, CampusMeshBatch b, Material material, string name, Vector3 center, Vector3 size)
        {
            b.Box(material, center, size);
            CampusGeometry.Collider(root, name, center, size);
        }

        private static void StairDoorWall(Transform root, CampusMeshBatch b, CampusMaterials m, Material wall)
        {
            float openingStart = StairDoorZ - DoorHalfWidth;
            float openingEnd = StairDoorZ + DoorHalfWidth;
            WallWing(-SideWallHalfLength, openingStart);
            WallWing(openingEnd, SideWallHalfLength);
            SolidBox(root, b, wall, "Stair door lintel",
                new Vector3(SideWallX, (DoorHeight + StoreyHeight) / 2, StairDoorZ),
                new Vector3(.26f, StoreyHeight - DoorHeight, DoorHalfWidth * 2));

            if (!TryStairModule(root, "StructureStairPortal", new Vector3(SideWallX, 0f, StairDoorZ), 90f))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = StairDoorZ + side * (DoorHalfWidth + .07f);
                    b.Box(m.DarkTrim, new Vector3(SideWallX, DoorHeight / 2, z), new Vector3(.39f, DoorHeight, .14f));
                    b.Box(m.RoadReflector, new Vector3(SideWallX, 1.58f, z), new Vector3(.41f, .63f, .033f));
                }
                b.Box(m.DarkTrim, new Vector3(SideWallX, DoorHeight + .06f, StairDoorZ), new Vector3(.39f, .12f, DoorHalfWidth * 2 + .28f));
                b.Box(m.DarkTrim, new Vector3(SideWallX, .012f, StairDoorZ), new Vector3(.37f, .018f, DoorHalfWidth * 2));
            }

            void WallWing(float from, float to)
            {
                float z = (from + to) / 2;
                SolidBox(root, b, wall, "Side wall", new Vector3(SideWallX, StoreyHeight / 2, z),
                    new Vector3(.26f, StoreyHeight, to - from));
                b.Box(m.Ink, new Vector3(11.71f, .20f, z), new Vector3(.04f, .39f, to - from));
            }
        }

        private static void StairEntry(Transform root, CampusMeshBatch b, CampusMaterials m, int floor)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = SideWallX + side * .157f;
                b.Box(m.Ink, new Vector3(x, 3.41f, StairDoorZ), new Vector3(.07f, .43f, 2.60f));
                string title = side < 0 ? $"STAIRS  ·  F{floor}" : floor == 1 ? "F1  ·  EXIT HALL" : $"F{floor}  ·  HALL";
                CampusArchitecture.Sign(root, "Stair doorway sign", title, new Vector3(x + side * .038f, 3.41f, StairDoorZ),
                    .64f, CampusMaterials.Paint("FFE3B3"), -side * 90f);
            }

            for (int i = 0; i < 3; ++i)
                FloorChevron(b, m.RoadReflector, new Vector3(2.8f + i * 3.65f, .029f, StairDoorZ), Vector3.right);
        }

        private static void FloorChevron(CampusMeshBatch b, Material material, Vector3 center, Vector3 forward)
        {
            Vector3 across = Vector3.Cross(Vector3.up, forward);
            Vector3 tip = center + forward * .21f;
            Vector3 tail = center - forward * .17f;
            b.Strip(material, tail + across * .20f, tip, .049f, center.y);
            b.Strip(material, tail - across * .20f, tip, .049f, center.y);
        }

        private static void BuildStairLevel(Transform floorRoot, CampusMaterials m, int floor, int floorCount)
        {
            Transform root = CampusGeometry.Child(floorRoot, $"Stairwell · F{floor}").transform;
            var b = new CampusMeshBatch(root);
            float shaftLength = StairBackZ - StairFrontZ;
            float shaftCenterZ = (StairBackZ + StairFrontZ) / 2;
            SolidBox(root, b, m.Plaster, "Stairwell outside wall", new Vector3(StairMaxX, StoreyHeight / 2, shaftCenterZ),
                new Vector3(ShaftWall, StoreyHeight, shaftLength + ShaftWall));
            foreach (float z in new[] { StairFrontZ, StairBackZ })
                SolidBox(root, b, m.Plaster, "Stairwell end wall", new Vector3(StairDividerX, StoreyHeight / 2, z),
                    new Vector3(StairWidth, StoreyHeight, ShaftWall));
            SolidBox(root, b, m.Limestone, "Stairwell dividing wall", new Vector3(StairDividerX, StoreyHeight / 2, (FlightFrontZ + FlightBackZ) / 2),
                new Vector3(ShaftWall, StoreyHeight, FlightBackZ - FlightFrontZ));

            // Only the shared landing meets the room floor. No full-width slab crosses the flights.
            StairSlab(root, b, m.Paving, "Stair floor landing", 0, StairFrontZ, FlightFrontZ, "StructureStairLevel");
            if (floor == 1)
            {
                StairSlab(root, b, m.Paving, "Stairwell foundation", 0, FlightFrontZ, StairBackZ, "StructureStairFoundation");
                CloseStairLane(root, b, m, DownLaneX, 3.1f);
            }
            else
            {
                StairLaneSign(root, b, m, DownLaneX, $"DOWN  ·  F{floor - 1}", m.RoadReflector);
            }

            if (floor < floorCount)
            {
                StairLaneSign(root, b, m, UpLaneX, $"UP  ·  F{floor + 1}", m.Lamp);
                float turnHeight = StoreyHeight / 2;
                StairFlight(root, b, m, new Vector3(UpLaneX, 0, FlightFrontZ), new Vector3(UpLaneX, turnHeight, FlightBackZ));
                StairSlab(root, b, m.Paving, "Stair turn landing", turnHeight, FlightBackZ, StairBackZ, "StructureStairTurn");
                StairFlight(root, b, m, new Vector3(DownLaneX, turnHeight, FlightBackZ), new Vector3(DownLaneX, StoreyHeight, FlightFrontZ));
                TurnLandingTrim(root, b, m, turnHeight);
            }
            else
            {
                CloseStairLane(root, b, m, UpLaneX, StoreyHeight);
                StairSlab(root, b, m.Plaster, "Stairwell roof", StoreyHeight, StairFrontZ, StairBackZ);
            }

            float lightX = StairDividerX;
            CeilingFixture(root, b, m, new Vector3(lightX, 4.485f, StairDoorZ), 1.88f, .39f);
            PointLight(root, new Vector3(lightX, 3.59f, StairDoorZ), 3.7f, 9.2f);
            b.Flush($"Stairwell geometry · F{floor}");
        }

        private static void StairSlab(Transform root, CampusMeshBatch b, Material material, string name, float height,
            float fromZ, float toZ, string module = null)
        {
            var center = new Vector3(StairDividerX, height - LandingDepth / 2, (fromZ + toZ) / 2);
            var size = new Vector3(StairWidth, LandingDepth, toZ - fromZ);
            if (module == null || !TryStairModule(root, module, center))
                b.Box(material, center, size);
            CampusGeometry.Collider(root, name, center, size);
        }

        private static void CloseStairLane(Transform root, CampusMeshBatch b, CampusMaterials m, float x, float height)
        {
            const float thickness = .26f;
            SolidBox(root, b, m.Limestone, "Closed stair bay", new Vector3(x, height / 2, FlightFrontZ + thickness / 2),
                new Vector3(LaneWidth, height, thickness));
            b.Box(m.DarkTrim, new Vector3(x, .46f, FlightFrontZ - .005f), new Vector3(LaneWidth, .21f, .025f));
        }

        private static void StairLaneSign(Transform root, CampusMeshBatch b, CampusMaterials m, float x, string text, Material accent)
        {
            const float panelZ = FlightFrontZ - .07f;
            b.Box(m.Ink, new Vector3(x, 3.19f, panelZ), new Vector3(LaneWidth, .46f, .14f));
            b.Box(accent, new Vector3(x, 2.98f, panelZ - .074f), new Vector3(LaneWidth - .23f, .055f, .022f));
            CampusArchitecture.Sign(root, "Stair direction", text, new Vector3(x, 3.22f, panelZ - .074f), .66f, CampusMaterials.Paint("FFF0D1"));
            FloorChevron(b, accent, new Vector3(x, .022f, FlightFrontZ - .84f), Vector3.forward);
        }

        private static void StairFlight(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 from, Vector3 to)
        {
            // Position the box by its top face so both ends are flush with the solid landings.
            const float slopeDepth = .24f;
            Quaternion rotation = Quaternion.LookRotation(to - from, Vector3.up);
            Vector3 center = (from + to) / 2 - rotation * (Vector3.up * (slopeDepth / 2));
            var slope = CampusGeometry.Collider(root, "Walkable stair slope", center, new Vector3(LaneWidth, slopeDepth, (to - from).magnitude));
            slope.transform.localRotation = rotation;

            float yaw = to.z < from.z ? 180f : 0f;
            if (TryStairModule(root, "StructureStairFlight", from, yaw, extendsForward: true))
                return;

            const int steps = 16;
            float riser = (to.y - from.y) / steps;
            float run = (to.z - from.z) / steps;
            float depth = Mathf.Abs(run);
            float thickness = riser + .16f;
            for (int i = 0; i < steps; ++i)
            {
                float treadHeight = from.y + (i + 1) * riser;
                float edgeZ = from.z + i * run;
                b.Box(m.Floorwood, new Vector3(from.x, treadHeight - thickness / 2, edgeZ + run / 2),
                    new Vector3(LaneWidth, thickness, depth));
                b.Box(i == 0 || i == steps - 1 ? m.RoadReflector : m.Amber,
                    new Vector3(from.x, treadHeight + .004f, edgeZ + Mathf.Sign(run) * .037f), new Vector3(LaneWidth - .23f, .014f, .062f));
            }
            b.Beam(m.DarkTrim, from - Vector3.up * .19f, to - Vector3.up * .19f, LaneWidth, .20f);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 offset = new Vector3(side * (LaneWidth / 2 - RailInset), RailHeight, 0);
                Handrail(root, b, m, from + offset, to + offset);
                for (int i = 0; i <= 4; ++i)
                {
                    Vector3 bracket = Vector3.Lerp(from, to, i / 4f) + offset + new Vector3(side * .044f, -.068f, 0);
                    if (!TryFixture(root, "StairBracket", bracket, scale: new Vector3(1.42f, 1, 1)))
                        b.Box(m.Metal, bracket, new Vector3(.15f, .084f, .085f));
                }
            }
        }

        private static void TurnLandingTrim(Transform root, CampusMeshBatch b, CampusMaterials m, float height)
        {
            if (!TryStairModule(root, "StructureStairTurnRail", new Vector3(StairDividerX, height, FlightBackZ),
                    extendsForward: true))
            {
                float y = height + RailHeight;
                Vector3 left = new Vector3(StairMinX + RailInset, y, StairBackZ - RailInset);
                Vector3 right = new Vector3(StairMaxX - RailInset, y, StairBackZ - RailInset);
                Handrail(root, b, m, new Vector3(left.x, y, FlightBackZ), left);
                Handrail(root, b, m, left, right);
                Handrail(root, b, m, right, new Vector3(right.x, y, FlightBackZ));
            }
            b.Box(m.RoadReflector, new Vector3(StairDividerX, height + .38f, StairBackZ - .128f),
                new Vector3(2.30f, .075f, .043f));
            var turn = new Vector3(StairDividerX, height + .022f, FlightBackZ + 1.13f);
            FloorChevron(b, m.Lamp, turn + Vector3.forward * .27f, Vector3.right);
            FloorChevron(b, m.RoadReflector, turn + Vector3.back * .27f, Vector3.left);
        }
    }
}
