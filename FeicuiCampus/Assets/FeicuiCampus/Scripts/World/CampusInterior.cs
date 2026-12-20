using UnityEngine;

namespace FeicuiCampus
{
    public sealed partial class CampusInterior
    {
        private const float StoreyHeight = 5f;
        private const float RoomWallHeight = 4.75f;
        private const float RoomDeckWidth = 23.8f;
        private const float RoomDeckDepth = 18.55f;
        private const float SideWallX = 11.87f;
        private const float SideWallHalfLength = 9.28f;

        public readonly Transform Root;
        public readonly Vector3 Arrival, Exit, Service;
        internal const float ExitPlane = -8.58f;
        public int FloorCount { get; }

        private readonly string _id;

        private CampusInterior(Transform root, int floorCount, string id)
        {
            Root = root;
            _id = id;
            FloorCount = floorCount;
            Arrival = root.position + new Vector3(0, .07f, -7.84f);
            Exit = root.position + new Vector3(0, .09f, -8.43f);
            Service = root.position + new Vector3(0, .09f, 3.65f);
        }

        private static bool Windowed(string id, int floor) =>
            !(id == "library" && floor >= 4 || id == "training" && floor == 3);

        // Only project light from an actual pane on the camera's floor, not through the slab.
        internal Vector3? WindowBank(Vector3 eye)
        {
            int floor = 1 + Mathf.Clamp(Mathf.FloorToInt(Root.InverseTransformPoint(eye).y / StoreyHeight), 0, FloorCount - 1);
            return Windowed(_id, floor) ? Root.TransformPoint(new Vector3(-11.34f, (floor - 1) * StoreyHeight + 2.71f, 0)) : null;
        }

        internal bool NeedsRecovery(Vector3 worldPosition)
        {
            // Include the two-flight stair annex and the vestibule beyond the end wall.
            const float margin = 3f;
            Vector3 local = Root.InverseTransformPoint(worldPosition);
            return local.y < -StoreyHeight || local.x < -SideWallX - margin ||
                   local.x > StairMaxX + margin || Mathf.Abs(local.z) > SideWallHalfLength + margin;
        }

        /// <summary>Returns the one-based storey nearest the position's local height.</summary>
        public int FloorAt(Vector3 worldPosition)
        {
            float localHeight = Root.InverseTransformPoint(worldPosition).y;
            return Mathf.Clamp(1 + Mathf.FloorToInt(localHeight / StoreyHeight + .5f), 1, FloorCount);
        }

        /// <summary>Returns a clear point on the stair landing, or inside a single-storey foyer.</summary>
        public Vector3 FloorLanding(int floor)
        {
            if (floor < 1 || floor > FloorCount)
                throw new System.ArgumentOutOfRangeException(nameof(floor));

            float x = FloorCount == 1 ? 9.6f : StairDividerX;
            return Root.TransformPoint(new Vector3(x, (floor - 1) * StoreyHeight + .09f, StairDoorZ));
        }

        private static int Storeys(CampusBuilding data) => data.Id switch
        {
            "library" => 5,
            "dorm-m" => 10,
            "training" or "west-cafe" => 3,
            "cafe-five" => 1, // Only the public foyer is modelled.
            _ => data.Kind switch
            {
                CampusBuildingKind.Science => 4,
                CampusBuildingKind.Library or CampusBuildingKind.Arts or CampusBuildingKind.Lecture or CampusBuildingKind.Residence => 3,
                _ => 2
            }
        };

        public static CampusInterior Build(Transform parent, CampusBuilding data, CampusMaterials m)
        {
            var root = CampusGeometry.Child(parent, "Interior · " + data.Name).transform;
            int index = System.Array.FindIndex(CampusLayout.Buildings, x => x.Id == data.Id);
            bool college = index < 0;
            if (college)
            {
                int extra = CampusCollegeDoor.IndexOf(data.Id);
                if (extra < 0) throw new System.ArgumentException("Unknown room " + data.Id, nameof(data));
                index = CampusLayout.Buildings.Length + extra;
            }
            root.localPosition = data.InteriorOrigin(index);
            int floorCount = Storeys(data);
            var b = new CampusMeshBatch(root);
            VShell(root, b, data, m, floorCount > 1);
            if (college) CollegeLobby(root, b, data, m);
            else if (IsServiceBuilding(data.Id)) ServiceFloor(root, b, data, m, 1);
            else switch (data.Kind)
            {
                case CampusBuildingKind.Library: Library(root, b, m); break;
                case CampusBuildingKind.Lecture: ClassRoom(root, b, m); break;
                case CampusBuildingKind.Dining: Commons(root, b, m); break;
                case CampusBuildingKind.Science: Laboratory(root, b, m); break;
                case CampusBuildingKind.Arts: Gallery(root, b, m); break;
                case CampusBuildingKind.Residence: Residence(root, b, m); break;
                case CampusBuildingKind.Sport: Arena(root, b, m); break;
                default: Reception(root, b, m); break;
            }
            bool tall = data.Id is "library" or "dorm-m";
            if (tall) FloorDirectory(root, b, m, data.Id == "library");
            if (floorCount > 1) StairEntry(root, b, m, 1);
            b.Flush(data.Eng + " · playable interior");
            if (floorCount > 1) BuildStairLevel(root, m, 1, floorCount);

            // Capture the ground floor before adding upper children or host-owned NPCs.
            FloorView view = null;
            if (floorCount > 1 && Application.isPlaying)
            {
                view = root.gameObject.AddComponent<FloorView>();
                view.Initialize(floorCount);
                view.Capture(root, 1);
            }
            for (int floor = 2; floor <= floorCount; ++floor)
            {
                var level = CampusGeometry.Child(root, $"Floor {floor}").transform;
                level.localPosition = Vector3.up * ((floor - 1) * StoreyHeight);
                BuildUpperFloor(level, data, m, floor);
                BuildStairLevel(level, m, floor, floorCount);
                if (view) view.Capture(level, floor);
            }
            return new CampusInterior(root, floorCount, data.Id);
        }

        // This runtime-only component owns rendering flags, never active state, physics,
        // doors or NPCs. Keep the adjacent stair flights visible when looking up/down.
        [DefaultExecutionOrder(1000)]
        private sealed class FloorView : MonoBehaviour
        {
            private Renderer[][] _renderers;
            private Light[][] _lights;
            private Camera _camera;
            private int _last = -1;
            private bool _stairs;

            internal void Initialize(int count)
            {
                _renderers = new Renderer[count][];
                _lights = new Light[count][];
            }

            internal void Capture(Transform level, int floor)
            {
                _renderers[floor - 1] = level.GetComponentsInChildren<Renderer>(true);
                _lights[floor - 1] = level.GetComponentsInChildren<Light>(true);
            }

            private void LateUpdate()
            {
                if (!_camera || !_camera.isActiveAndEnabled) _camera = Camera.main;
                if (!_camera || _lights == null) return;
                Vector3 eye = transform.InverseTransformPoint(_camera.transform.position);
                int current = Mathf.Clamp(Mathf.FloorToInt(eye.y / StoreyHeight), 0, _lights.Length - 1);
                bool stairs = eye.x > SideWallX - 1.5f && eye.z < StairBackZ;
                if (current == _last && stairs == _stairs) return;
                _last = current;
                _stairs = stairs;
                for (int i = 0; i < _lights.Length; ++i)
                {
                    bool near = Mathf.Abs(i - current) <= 1;
                    foreach (Renderer item in _renderers[i])
                        if (item) item.forceRenderingOff = !near;
                    foreach (Light item in _lights[i])
                        if (item) item.enabled = i == current || (near && stairs);
                }
            }
        }

        private static void FloorDirectory(Transform root, CampusMeshBatch b, CampusMaterials m, bool library)
        {
            // Keep all signage on the back wall. Both library doors use this same foyer.
            Vector3 p = new Vector3(0, 2.32f, 8.96f);
            b.Box(library ? m.Jade : m.Ink, p, new Vector3(9.94f, .65f, .12f));
            CampusArchitecture.Sign(root, "Upper floor directory",
                library ? "2F 阅览    3F 特藏    4F 视听阅览    5F 校史馆" : "2–9F  学生公寓       10F  公共自习室",
                p + Vector3.back * .08f, .47f, CampusMaterials.Paint("FFF0D6"), chinese: true);
        }

        private static void VShell(Transform root, CampusMeshBatch b, CampusBuilding data, CampusMaterials m, bool stairs)
        {
            bool services = IsServiceBuilding(data.Id);
            if (!services)
            {
                b.Box(m.Floorwood, new Vector3(0, -.09f, 0), new Vector3(RoomDeckWidth, .18f, RoomDeckDepth));
                for (int i = 0; i < 23; ++i)
                    b.Box(i % 4 == 0 ? m.WoodDark : m.Wood, new Vector3(-11.0f + i, .004f, 0), new Vector3(.025f, .007f, 18.1f));
            }
            CampusGeometry.Collider(root, "Walkable floor", new Vector3(0, -.102f, 0), new Vector3(RoomDeckWidth, .204f, RoomDeckDepth));
            RoomEnvelope(root, b, m, data.Kind, groundFloor: true, stairs: stairs);
            CeilingFinish(root, data.Kind, workshop: false);
            for (int row = -1; row <= 1; ++row)
                for (int col = -1; col <= 1; ++col)
                {
                    float x = col * 6.9f, z = row * 5.8f;
                    CeilingFixture(root, b, m, new Vector3(x, 4.475f, z), 2.8f, .37f);
                    if (col == 0 || row == 0)
                        PointLight(root, new Vector3(x, 3.78f, z), row == 0 ? 5.8f : 4.3f, 12.4f, "FFF0DB", spotShadow: row == 0 && col == 0);
                }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(m.DarkTrim, new Vector3(side * 1.67f, 1.21f, -9.04f), new Vector3(.79f, 2.39f, .14f));
                b.Box(m.BrightGlass, new Vector3(side * 1.67f, 1.22f, -8.955f), new Vector3(.66f, 2.18f, .055f));
            }
            SolidBox(root, b, m.Floorwood, "Entry vestibule floor", new Vector3(0, -.09f, -10.05f), new Vector3(2.40f, .18f, 2.2f));
            SolidBox(root, b, m.BrightGlass, "Entry vestibule back panel", new Vector3(0, 1.34f, -10.89f), new Vector3(2.36f, 2.73f, .06f));
            b.Box(m.Curbs, new Vector3(0, 2.48f, -9.77f), new Vector3(2.60f, .22f, 1.90f));
            b.Box(m.RoadReflector, new Vector3(0, 2.84f, -8.97f), new Vector3(1.15f, .26f, .07f));
            CampusArchitecture.Sign(root, "Interior exit sign", "出口   EXIT", new Vector3(0, 2.85f, -8.92f), .42f,
                CampusMaterials.Paint("193D4A"), 180, true);
            b.Box(m.Carpet, new Vector3(0, .013f, -7.15f), new Vector3(2.92f, .016f, 3.45f));
            if (services) return; // The service interiors have their own floor finishes and directory boards.
            // Keep the lower line visible above the teaching boards from walking height.
            float signOffset = data.Kind is CampusBuildingKind.Lecture or CampusBuildingKind.Science ? .24f : 0f;
            b.Box(m.Ink, new Vector3(0, 3.33f + signOffset, 9.065f), new Vector3(10.0f, 1.0f, .09f));
            CampusArchitecture.Sign(root, "Interior room name", data.Name,
                new Vector3(0, 3.56f + signOffset, 8.997f), .73f, CampusMaterials.Paint("FFDEAF"), chinese: true);
            CampusArchitecture.Sign(root, "Interior room tag", data.Eng, new Vector3(0, 3.065f + signOffset, 8.996f),
                .41f, CampusMaterials.Paint("ACCECA"));
        }

        private static void RoomEnvelope(Transform root, CampusMeshBatch b, CampusMaterials m, CampusBuildingKind kind,
            bool groundFloor = false, bool stairs = true, bool sideWindows = true)
        {
            const float h = RoomWallHeight;
            Material wall = kind == CampusBuildingKind.Arts
                ? m.Solid("Interior walls · exhibition alabaster", "D7D4C9", .18f)
                : m.Solid("Interior walls · warm plaster", "C8C6B8", .17f);
            // Each ceiling collider also supports the room directly above it. The stairwell has its own slabs.
            const float slabDepth = .48f;
            CampusGeometry.Collider(root, "Ceiling", new Vector3(0, StoreyHeight - slabDepth / 2, 0),
                new Vector3(23.85f, slabDepth, 18.88f));
            b.Box(wall, new Vector3(0, h + .03f, 0), new Vector3(23.9f, .41f, 18.86f));
            for (int side = -1; side <= 1; side += 2)
            {
                if (side == 1 && stairs)
                {
                    StairDoorWall(root, b, m, wall);
                }
                else
                {
                    Vector3 sideCenter = new Vector3(side * SideWallX, h / 2, 0);
                    Vector3 sideSize = new Vector3(.26f, h, SideWallHalfLength * 2);
                    b.Box(wall, sideCenter, sideSize);
                    CampusGeometry.Collider(root, "Side wall", sideCenter, sideSize);
                    b.Box(m.Ink, new Vector3(side * 11.71f, .20f, 0), new Vector3(.04f, .39f, 18.36f));
                }
                Vector3 endCenter = new Vector3(0, h / 2, side * 9.21f);
                Vector3 endSize = new Vector3(23.81f, h, .29f);
                if (side < 0 && groundFloor)
                {
                    const float aperture = 2.40f;
                    float sideWidth = (endSize.x - aperture) * .5f;
                    for (int jamb = -1; jamb <= 1; jamb += 2) EndWall(endCenter + Vector3.right * jamb * (aperture * .5f + sideWidth * .5f),
                        new Vector3(sideWidth, h, endSize.z));
                    EndWall(new Vector3(0, (h + 2.35f) * .5f, endCenter.z), new Vector3(aperture, h - 2.35f, endSize.z));
                }
                else EndWall(endCenter, endSize);

                void EndWall(Vector3 center, Vector3 size)
                {
                    b.Box(wall, center, size);
                    CampusGeometry.Collider(root, "End wall", center, size);
                }
                b.Box(m.Ink, new Vector3(0, .20f, side * 9.03f), new Vector3(23.44f, .39f, .043f));
                if (!sideWindows) continue;
                for (int i = -2; i <= 2; ++i)
                {
                    if (stairs && side == 1 && i == -2 || groundFloor && side == -1 && i == 0) continue;
                    float z = i * 2.94f;
                    b.Box(m.WoodDark, new Vector3(side * 11.64f, 2.32f, z), new Vector3(.10f, 2.05f, 2.48f));
                    b.Box(m.InteriorPane, new Vector3(side * 11.57f, 2.32f, z), new Vector3(.041f, 1.79f, 2.22f));
                    b.Box(m.Metal, new Vector3(side * 11.52f, 2.32f, z), new Vector3(.07f, 1.81f, .055f));
                    b.Box(m.Metal, new Vector3(side * 11.52f, 2.31f, z), new Vector3(.07f, .056f, 2.24f));
                }
            }
        }

        private static void Library(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int row = -1; row <= 1; ++row)
                    Bookshelf(root, b, m, new Vector3(side * 7.11f, 0, 5.8f + row * 3.6f), 90f, side * 90f);
                for (int i = 0; i < 2; ++i)
                {
                    Vector3 p = new Vector3(side * 4.0f, 0, -3.1f + i * 3.10f);
                    Table(root, b, m, p, 2.55f, 1.21f);
                    Chair(root, b, m, p + new Vector3(.68f, 0, -.87f), 0);
                    Chair(root, b, m, p + new Vector3(-.68f, 0, -.87f), 0);
                    Notebook(root, b, m, p + new Vector3(.46f, .808f, -.12f), side * 12f + i * 6f);
                    Notebook(root, b, m, p + new Vector3(-.37f, .808f, .14f), -9f, open: false);
                    DeskLamp(root, b, m, p + new Vector3(-.98f, .808f, .32f));
                }
            }
            Counter(root, b, m, new Vector3(0, 0, 5f), 5.1f, CounterStyle.Library);
            Notebook(root, b, m, new Vector3(.68f, 1.193f, 4.89f), 11);
            b.Box(m.Carpet, new Vector3(0, .010f, 1.78f), new Vector3(3.1f, .017f, 5.21f));
            Plant(root, b, m, new Vector3(-3.5f, 0, 5.8f));
            Plant(root, b, m, new Vector3(3.5f, 0, 5.8f));
        }

        private static void ClassRoom(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            WallBoard(root, b, m, new Vector3(0, 2.01f, 8.79f), 9.74f, m.Carpet);
            Counter(root, b, m, new Vector3(0, 0, 6.54f), 2.8f, CounterStyle.Teaching);
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 3; ++row)
                    for (int col = 0; col < 2; ++col)
                    {
                        Vector3 p = new Vector3(side * (2.7f + 3.2f * col), 0, -.9f + row * 2.35f);
                        Table(root, b, m, p, 2.64f, .65f, FurnitureStyle.Teaching);
                        Chair(root, b, m, p + new Vector3(-.64f, 0, -.72f), 0, FurnitureStyle.Teaching);
                        Chair(root, b, m, p + new Vector3(.64f, 0, -.72f), 0, FurnitureStyle.Teaching);
                    }
        }

        private static void Commons(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            Counter(root, b, m, new Vector3(0, 0, 5.12f), 11.9f, CounterStyle.Dining);
            for (int i = -4; i <= 4; ++i)
            {
                DiningMenu(root, b, m, new Vector3(i * 1.23f, 2.63f, 5.18f), 1.19f);
                b.Box(m.Curbs, new Vector3(i * 1.23f, 1.22f, 5.11f), new Vector3(.49f, .07f, .39f));
            }
            for (int side = -1; side <= 1; side += 2)
                for (int j = -1; j <= 1; ++j)
                {
                    Vector3 p = new Vector3(side * 5.18f, 0, j * 3.05f);
                    Table(root, b, m, p, 2.6f, 1.78f, FurnitureStyle.Dining);
                    for (int x = -1; x <= 1; x += 2)
                    {
                        Chair(root, b, m, p + new Vector3(x * .61f, 0, -1.19f), 0, FurnitureStyle.Dining);
                        Chair(root, b, m, p + new Vector3(x * .61f, 0, 1.19f), 180, FurnitureStyle.Dining);
                    }
                }
        }

        private static void Laboratory(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            WallBoard(root, b, m, new Vector3(0, 2.04f, 8.74f), 9.8f, m.White);
            for (int side = -1; side <= 1; side += 2)
                for (int i = -1; i <= 1; ++i)
                {
                    Vector3 p = new Vector3(side * 5.55f, 0, i * 3.55f);
                    Table(root, b, m, p, 4.02f, 1.6f, FurnitureStyle.Lab);
                    for (int x = -1; x <= 1; x += 2)
                    {
                        MonitorStation(root, b, m, p + new Vector3(x * 1.26f, .807f, .19f));
                        Chair(root, b, m, p + new Vector3(x * 1.26f, 0, -1.1f), 0, FurnitureStyle.Lab);
                    }
                }
        }

        private static void Gallery(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Carpet, new Vector3(0, .016f, 1.4f), new Vector3(7.64f, .028f, 13.1f));
            b.Box(m.Jade, new Vector3(0, .22f, 6.85f), new Vector3(10.5f, .44f, 3.65f));
            CampusGeometry.Collider(root, "Gallery stage", new Vector3(0, .22f, 6.85f), new Vector3(10.5f, .44f, 3.65f));
            for (int i = -2; i <= 2; i++)
                Poster(root, b, m, new Vector3(i * 1.79f, 2.0f, 8.80f), i % 2 == 0);
            for (int side = -1; side <= 1; side += 2)
                GalleryWallWash(root, side * 2.22f);
            for (int side = -1; side <= 1; side += 2)
                for (int j = -1; j <= 1; j++)
                    GalleryObject(root, b, m, new Vector3(side * 7.68f, 0, j * 4.6f), j + 1, large: false);
        }

        private static void Residence(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Carpet, new Vector3(0, .014f, 2.14f), new Vector3(7.5f, .024f, 7.86f));
            Counter(root, b, m, new Vector3(0, 0, 6.51f), 4.9f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = new Vector3(side * 4.3f, 0, 2.2f);
                if (!TryFixture(root, "JadeSettee", p, -side * 90f, new Vector3(3.72f / 3.15f, 1, 1.07f / .92f)))
                {
                    b.Box(m.Jade, p + Vector3.up * .32f, new Vector3(1.07f, .60f, 3.72f));
                    b.Box(m.Jade, p + new Vector3(side * .39f, .77f, 0), new Vector3(.33f, .57f, 3.68f));
                    for (int i = -1; i <= 1; ++i)
                        b.Box(i == 0 ? m.Awning : m.Carpet, p + new Vector3(-side * .04f, .64f, i * 1.19f), new Vector3(.84f, .18f, 1.15f));
                }
                CampusGeometry.Collider(root, "Common room bench", p + Vector3.up * .33f, new Vector3(1.07f, .66f, 3.72f));
                Table(root, b, m, p + new Vector3(side * 2.84f, 0, -4.65f), 2.4f, 1.12f, FurnitureStyle.Office);
                Plant(root, b, m, p + new Vector3(0, 0, 3.44f));
                for (int k = 0; k < 6; k++)
                {
                    var locker = new Vector3(side * 10.75f, 0, -4.9f + k * 1.01f);
                    if (!TryFixture(root, "DormLocker", locker, side * 90f))
                        b.Box(k % 2 == 0 ? m.Metal : m.Jade, locker + Vector3.up * 1.20f, new Vector3(.83f, 2.40f, .95f));
                }
            }
        }

        private static void Arena(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            b.Box(m.Sport, new Vector3(0, .010f, .25f), new Vector3(20.6f, .016f, 13.3f));
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(m.White, new Vector3(s * 9.96f, .021f, .25f), new Vector3(.063f, .006f, 12.47f));
                b.Box(m.White, new Vector3(0, .021f, .25f + s * 6.18f), new Vector3(19.92f, .006f, .063f));
                if (!TryFixture(root, "BasketballHoop", new Vector3(s * 9.85f, 0, .25f), -s * 90f))
                {
                    b.Box(m.Metal, new Vector3(s * 9.85f, 2.55f, .25f), new Vector3(.081f, 1.23f, 1.8f));
                    b.Ball(m.Amber, new Vector3(s * 8.86f, 1.96f, .25f), new Vector3(.36f, .07f, .33f), 0, 12, 4);
                }
            }
            b.Box(m.White, new Vector3(0, .021f, .25f), new Vector3(.058f, .006f, 12.4f));
            for (int i = 0; i < 36; ++i)
            {
                float a = i * Mathf.PI * 2 / 36, z = (i + 1) * Mathf.PI * 2 / 36;
                b.Beam(m.White, new Vector3(Mathf.Cos(a) * 2.12f, .024f, .25f + Mathf.Sin(a) * 2.12f),
                    new Vector3(Mathf.Cos(z) * 2.12f, .024f, .25f + Mathf.Sin(z) * 2.12f), .048f, .007f);
            }
        }

        private static void Reception(Transform root, CampusMeshBatch b, CampusMaterials m)
        {
            Counter(root, b, m, new Vector3(0, 0, 5.2f), 8.7f);
            for (int s = -1; s <= 1; s += 2)
            {
                Plant(root, b, m, new Vector3(s * 5.51f, 0, 4.6f));
                for (int i = 0; i < 4; ++i)
                    Chair(root, b, m, new Vector3(s * (5.9f + .81f * i), 0, -3.3f), 18 * s, FurnitureStyle.Office);
                Bookshelf(root, b, m, new Vector3(s * 8.45f, 0, 4.93f), 90, s * 90f);
            }
        }

        private static void Counter(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float w,
            CounterStyle style = CounterStyle.Service)
        {
            CampusGeometry.Collider(root, "Service counter", p + Vector3.up * .595f, new Vector3(w, 1.19f, 1.36f));
            string asset = style switch
            {
                CounterStyle.Library => "LibraryCounter",
                CounterStyle.Teaching => "TeachingPodium",
                CounterStyle.Dining => "CafeCounter",
                _ => "ServiceCounter"
            };
            if (TryFixture(root, asset, p, scale: new Vector3(w / 5.10f, 1, 1))) return;
            b.Box(m.Jade, p + Vector3.up * .55f, new Vector3(w, 1.10f, 1.35f));
            b.Box(m.Floorwood, p + Vector3.up * 1.15f, new Vector3(w + .22f, .092f, 1.56f));
            for (int i = 0; i < Mathf.CeilToInt(w); ++i)
                b.Box(m.WoodDark, p + new Vector3(-w * .46f + i * .93f, .53f, -.686f), new Vector3(.034f, .80f, .031f));
        }

        private static void Table(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float w, float d,
            FurnitureStyle style = FurnitureStyle.Study)
        {
            CampusGeometry.Collider(root, "Table collision", p + Vector3.up * .37f, new Vector3(w, .74f, d));
            string asset = style switch
            {
                FurnitureStyle.Teaching => "LectureTable",
                FurnitureStyle.Lab => "LabTable",
                FurnitureStyle.Dining => "CafeTable",
                FurnitureStyle.Office => "OfficeDesk",
                _ => "StudyTable"
            };
            if (TryFixture(root, asset, p, scale: new Vector3(w / 2.60f, 1, d / 1.30f))) return;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(m.Metal, p + new Vector3(x * (w / 2 - .16f), .38f, z * (d / 2 - .13f)), new Vector3(.074f, .76f, .063f));
            b.Box(m.Floorwood, p + Vector3.up * .758f, new Vector3(w, .099f, d));
        }

        private static void Chair(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw,
            FurnitureStyle style = FurnitureStyle.Study)
        {
            string asset = style switch
            {
                FurnitureStyle.Teaching => "LectureChair",
                FurnitureStyle.Lab => "LabChair",
                FurnitureStyle.Dining => "CafeChair",
                FurnitureStyle.Office => "LobbyChair",
                _ => "StudyChair"
            };
            if (TryFixture(root, asset, p, yaw)) return;
            var q = Quaternion.Euler(0, yaw, 0);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(m.Metal, p + q * new Vector3(x * .172f, .22f, z * .169f), new Vector3(.046f, .44f, .049f), yaw);
            b.Box(m.Jade, p + Vector3.up * .47f, new Vector3(.44f, .074f, .42f), yaw);
            b.Box(m.Jade, p + q * new Vector3(0, .67f, -.19f), new Vector3(.42f, .37f, .071f), yaw);
        }

        private static void Bookshelf(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p, float yaw, float? visualYaw = null)
        {
            CampusGeometry.Collider(root, "Shelf collision", p + Vector3.up * 1.29f, new Vector3(2.60f, 2.57f, .55f), yaw);
            int seed = Mathf.RoundToInt(p.x * 23 + p.z * 37);
            if (TryFixture(root, seed % 2 == 0 ? "BookshelfA" : "BookshelfB", p, visualYaw ?? yaw)) return;
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            Material[] covers = { m.BookRed, m.BookBlue, m.BookGold, m.BookGreen, m.Awning };
            b.Box(m.WoodDark, p + q * new Vector3(0, 1.28f, .19f), new Vector3(2.6f, 2.53f, .13f), yaw);
            for (int i = -1; i <= 1; i += 2)
                b.Box(m.Wood, p + q * new Vector3(i * 1.25f, 1.29f, -.012f), new Vector3(.16f, 2.57f, .55f), yaw);
            for (int tier = 0; tier <= 4; ++tier)
            {
                float y = .20f + tier * .53f;
                b.Box(m.Wood, p + q * new Vector3(0, y, -.02f), new Vector3(2.45f, .10f, .52f), yaw);
                for (int book = 0; book < 14; ++book)
                {
                    if ((tier * 19 + book * 3) % 11 == 0) continue;
                    float h = .19f + ((book * 3 + tier) % 8) * .026f;
                    b.Box(covers[(tier * 7 + book * 3) % covers.Length], p + q * new Vector3(-1.106f + book * .164f, y + h / 2 + .047f, -.03f),
                        new Vector3(.092f + .012f * (book % 4), h, .39f), yaw);
                }
            }
        }

        private static void Plant(Transform root, CampusMeshBatch b, CampusMaterials m, Vector3 p)
        {
            if (TryFixture(root, "Planter", p, Mathf.Repeat(p.x * 40f + p.z * 19f, 360f))) return;
            b.Rod(m.Orange, p, p + Vector3.up * .47f, .215f, .306f, 9);
            b.Rod(m.WoodDark, p + Vector3.up * .45f, p + Vector3.up * .48f, .27f, .27f, 9);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                var l = p + new Vector3(Mathf.Cos(a) * .35f, .81f + i * .08f, Mathf.Sin(a) * .35f);
                b.Beam(m.LeafDark, p + Vector3.up * .46f, l, .025f, .027f);
                b.Ball(i % 3 == 0 ? m.LeafLight : m.Leaf, l, new Vector3(.262f, .168f, .14f), -a * Mathf.Rad2Deg, 7, 4);
            }
        }

        private static void PointLight(Transform root, Vector3 p, float intensity, float range, string color = "FFE0B8", bool spotShadow = false)
        {
            var obj = CampusGeometry.Child(root, "Ceiling fill");
            obj.transform.localPosition = p;
            var light = obj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = CampusMaterials.Paint(color);
            light.intensity = intensity;
            light.range = range;
            if (spotShadow)
            {
                light.type = LightType.Spot;
                light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                light.innerSpotAngle = 87f;
                light.spotAngle = 125f;
                light.intensity *= 2.5f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = .61f;
                light.shadowNormalBias = .45f;
            }
            else light.shadows = LightShadows.None;
        }
    }
}
