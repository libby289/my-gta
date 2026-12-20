using System;
using UnityEngine;

namespace FeicuiCampus
{
    public enum CampusBuildingKind { Reception, Library, Lecture, Science, Dining, Residence, Arts, Sport }

    public readonly struct CampusBuilding
    {
        public readonly string Id, Name, Eng;
        public readonly Vector3 Position;
        public readonly float Width, Depth, Height, Yaw;
        public readonly CampusBuildingKind Kind;

        public CampusBuilding(string id, string name, string eng, float x, float z, float w, float d, float h, float yaw,
            CampusBuildingKind kind)
        {
            (Id, Name, Eng, Position, Width, Depth, Height, Yaw, Kind) =
                (id, name, eng, CampusSitePlan.At(x, z), w, d, h, yaw, kind);
        }

        public Quaternion Rotation => Quaternion.Euler(0, Yaw, 0);
        internal float DoorLocalZ => -Depth * .5f + (Id == "library" ? .60f : -.25f);
        internal float DoorFloor => Id switch
        {
            "library" => CampusLayout.LibraryLandingHeight,
            "science" => CampusSciencePassage.Floor,
            _ => CampusArchitecture.FacadeThresholdFloor
        };
        // Each crossing is tested relative to its actual door, not necessarily the facade axis.
        internal Quaternion DoorRotation => Id == "science" ? Rotation * CampusSciencePassage.DoorFacing : Rotation;
        internal Vector3 DoorOrigin => Position + Rotation * (Id == "science"
            ? CampusSciencePassage.Door : new Vector3(0, 0, DoorLocalZ));
        // Same dimensions as Art/Rebuild/Survey/residence.py. The south bar
        // carries the main entrance, with a passage under the recessed east link.
        internal bool HasEastCourtWing => Kind == CampusBuildingKind.Residence && Id != "dorm-m";
        internal float CourtGap => HasEastCourtWing ? 21.6f : 23f;
        internal float CourtSpan => Depth + CourtGap;
        internal float CourtLinkWidth => Id == "dorm-l" ? 12f : HasEastCourtWing ? 9.5f : 9f;
        internal float CourtLinkX => (HasEastCourtWing ? -1f : 1f) * (Width - CourtLinkWidth) * .5f;
        internal float CourtOuterX => Width * .5f - (Id == "dorm-l" ? 7.3f : 5.3f);
        internal float CourtInnerX => CourtOuterX - 11.1f;
        internal float CourtCoreX => CourtInnerX - 6.95f;
        public Vector3 Entrance => DoorOrigin + DoorRotation * new Vector3(0, DoorFloor + .045f, -1.28f);
        public Vector3 Outward => DoorRotation * Vector3.back;
        public Vector3 InteriorOrigin(int index) => new Vector3(-210 + index % 6 * 72, -36, -125 + index / 6 * 71);
    }

    public static class CampusLayout
    {
        public const float HalfWidth = 702f;
        public const float HalfDepth = 690f;
        public const float GroundRoad = 0.018f;
        public const float WaterHeight = -0.58f;
        public const float MainRoad = -135f;
        internal const int LibraryStepCount = 8;
        internal const float LibraryStepRise = .15f;
        internal const float LibraryLandingHeight = LibraryStepCount * LibraryStepRise;
        internal const string LakeName = "励人湖";
        internal const float BridgeWestX = -72f, BridgeEastX = -12f, BridgeZ = -4.8f;
        public static readonly Vector3 PlayerStart = CampusSitePlan.Gate + new Vector3(-20.8f, .12f, 15.5f);
        public static readonly Quaternion StartRotation = Quaternion.Euler(0, 180, 0);
        public static readonly Vector3 ShuttleStart = CampusSitePlan.At(151.5f, 497, .04f);
        public static readonly Vector3 Lake = CampusSitePlan.At(-43, 114);
        public static readonly Vector3 PavilionView = CampusSitePlan.At(-117, 156, .22f);
        public static readonly Vector3 EventDesk = CampusSitePlan.At(-16, 290, .09f);
        public static readonly Vector3 Guide = CampusSitePlan.Gate + new Vector3(-17.5f, .09f, -17.0f);

        public static readonly CampusBuilding[] Buildings =
        {
            new CampusBuilding("welcome", "游客服务中心", "VISITOR CENTRE", 119, 467, 27, 18, 9, -90, CampusBuildingKind.Reception),
            new CampusBuilding("hall", "校园展厅", "CAMPUS GALLERY", -227, 303, 42, 24, 11, 0, CampusBuildingKind.Arts),
            new CampusBuilding("library", "翡翠湖图书馆", "FEICUI LIBRARY", -164, -139, 128, 126, 24, -90, CampusBuildingKind.Library),
            new CampusBuilding("science", "翡翠科教楼", "SCIENCE CENTRE", 168, 210, 192, 55, 72.85f, 0, CampusBuildingKind.Science),
            new CampusBuilding("teach-a", "1号教学楼", "TEACHING BUILDING 01", 226, -121, 61, 18, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-b", "2号教学楼", "TEACHING BUILDING 02", 115, -119, 59, 18, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("innovation", "工程培训中心", "ENGINEERING TRAINING", 469.602f, 119.7292f, 154.6166f, 82.877f, 18, 90, CampusBuildingKind.Science),
            new CampusBuilding("east-cafe", "第三、第四、第五食堂", "CANTEENS 03 / 04 / 05", -313, 310, 57, 38, 12, 0, CampusBuildingKind.Dining),
            new CampusBuilding("sport", "体育馆", "SPORTS HALL", 403, 534, 110, 48, 14, 0, CampusBuildingKind.Sport),
            new CampusBuilding("west-cafe", "综合北楼 · 第一、第二食堂", "NORTH WING · CANTEENS 01 / 02", 91, 535, 81, 70, 13, 0, CampusBuildingKind.Dining),
            new CampusBuilding("lakeside", "湖畔书屋", "LAKESIDE BOOKSHOP", -144, 90, 25, 17, 8, -90, CampusBuildingKind.Library),
            new CampusBuilding("studio", "设计工作室", "DESIGN STUDIO", -187, 140, 38, 23, 12, -90, CampusBuildingKind.Arts),
            new CampusBuilding("teach-c", "3号教学楼", "TEACHING BUILDING 03", 238, -84, 81, 21, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("dorm-a", "1号学生公寓", "RESIDENCE 01", -6.2f, 364.1f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-b", "2号学生公寓", "RESIDENCE 02", -6.3f, 500.1f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-c", "3号学生公寓", "RESIDENCE 03", -79.8f, 331.1f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-d", "4号学生公寓", "RESIDENCE 04", -79.8f, 463.3f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-e", "5号学生公寓", "RESIDENCE 05", -152, 267.1f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("north", "综合楼 · 生活服务", "CAMPUS SERVICES", 74, 451, 48, 24, 12, 180, CampusBuildingKind.Reception),
            new CampusBuilding("cafe-five", "学生浴室", "STUDENT BATHHOUSE", -312, 361, 49, 22, 11, 180, CampusBuildingKind.Reception),
            new CampusBuilding("teach-4", "4号教学楼", "TEACHING BUILDING 04", 111, -84, 80, 21, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-5", "5号教学楼", "TEACHING BUILDING 05", 240, -37, 84, 20, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-6", "6号教学楼", "TEACHING BUILDING 06", 105, -37, 88, 20, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-7", "7号教学楼", "TEACHING BUILDING 07", 240, 18, 84, 21, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-8", "8号教学楼", "TEACHING BUILDING 08", 104, 20, 88, 21, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-9", "9号教学楼", "TEACHING BUILDING 09", 232, 61, 84, 15, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-10", "10号教学楼", "TEACHING BUILDING 10", 118, 61, 74, 15, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-11", "11号教学楼", "TEACHING BUILDING 11", 235, 96, 90, 21, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-12", "12号教学楼", "TEACHING BUILDING 12", 101, 96, 99, 21, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("dorm-f", "6号学生公寓", "RESIDENCE 06", -151.1f, 419.1f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-g", "7号学生公寓", "RESIDENCE 07", -223.2f, 215.6f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-h", "8号学生公寓", "RESIDENCE 08", -224.8f, 358.3f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-i", "9号学生公寓", "RESIDENCE 09", -312, 184.6f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-j", "10号学生公寓", "RESIDENCE 10", -388.4f, 266.6f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-k", "11号学生公寓", "RESIDENCE 11", -388, 155.9f, 60, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-l", "12号学生公寓", "RESIDENCE 12", -482.4f, 214.2f, 65, 20, 21, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-m", "13号学生公寓", "RESIDENCE 13", -486, 301, 69, 23, 34.5f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("training", "综合南楼 · 大学生活动中心", "SOUTH WING · STUDENT CENTRE", 93, 414, 75, 40, 14, 0, CampusBuildingKind.Reception)
        };

        public static CampusBuilding Building(string id) => Array.Find(Buildings, b => b.Id == id);

        // Distance to the authored shore in game metres, negative inside the water.
        public static float LakeDistance(Vector3 p) => CampusSitePlan.LakeDistance(p);

        public static float GroundHeight(Vector3 p) => CampusSitePlan.GroundHeight(LakeDistance(p));

        public static bool OnRoad(Vector3 p, float buffer = 0) => CampusSitePlan.OnRoute(p, buffer, true);

        public static bool InBuildingPlot(Vector3 p, float buffer)
        {
            if (CampusColleges.Contains(p, buffer) || CampusWorkshop.Contains(p, buffer)) return true;
            foreach (var b in Buildings)
            {
                if (b.Id == "innovation") continue;
                Vector3 local = Quaternion.Inverse(b.Rotation) * (p - b.Position);
                if (Mathf.Abs(local.x) < b.Width * 0.5f + buffer && local.z > -b.Depth * 0.5f - buffer - 4
                    && local.z < b.Depth * 0.5f + buffer) return true;
                if (b.Kind != CampusBuildingKind.Residence) continue;
                if (Mathf.Abs(local.x) < b.Width * .5f + buffer &&
                    Mathf.Abs(local.z - b.CourtSpan) < b.Depth * .5f + buffer) return true;
                float fromMid = Mathf.Abs(local.z - b.CourtSpan * .5f);
                if (fromMid > b.CourtGap * .5f + buffer) continue;
                if (Mathf.Abs(local.x - b.CourtLinkX) < b.CourtLinkWidth * .5f + buffer) return true;
                // Keep landscaping out of the covered walkway as well as the stair core.
                if (b.HasEastCourtWing && local.x < b.CourtOuterX + buffer &&
                    (local.x > b.CourtInnerX - buffer ||
                     (fromMid < 7.6f + buffer && local.x > b.CourtCoreX - buffer))) return true;
            }
            return false;
        }
    }
}
