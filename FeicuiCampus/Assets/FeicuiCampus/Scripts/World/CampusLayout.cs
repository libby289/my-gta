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
        internal float DoorFloor => Id == "library" ? CampusLayout.LibraryLandingHeight : .56f;
        public Vector3 Entrance => Position + Rotation * new Vector3(0, DoorFloor + .045f, DoorLocalZ - 1.28f);
        public Vector3 Outward => Rotation * Vector3.back;
        public Vector3 InteriorOrigin(int index) => new Vector3(-210 + index % 6 * 72, -36, -125 + index / 6 * 71);
    }

    public static class CampusLayout
    {
        public const float HalfWidth = 234 * CampusSitePlan.Scale;
        public const float HalfDepth = 230 * CampusSitePlan.Scale;
        public const float GroundRoad = 0.018f;
        public const float WaterHeight = -0.58f;
        public const float MainRoad = 0;
        internal const int LibraryStepCount = 8;
        internal const float LibraryStepRise = .15f;
        internal const float LibraryLandingHeight = LibraryStepCount * LibraryStepRise;
        internal const string LakeName = "励人湖";
        internal const float BridgeWestX = -48f * CampusSitePlan.Scale, BridgeEastX = 18.2f * CampusSitePlan.Scale, BridgeZ = 56f * CampusSitePlan.Scale;
        public static readonly Vector3 PlayerStart = CampusSitePlan.Gate + new Vector3(-2.8f, .12f, 15.5f);
        public static readonly Quaternion StartRotation = Quaternion.Euler(0, 180, 0);
        public static readonly Vector3 ShuttleStart = CampusSitePlan.At(53.1f, 168, .04f);
        public static readonly Vector3 Lake = CampusSitePlan.At(-11, 69);
        public static readonly Vector3 PavilionView = CampusSitePlan.At(-52.5f, 75.5f, .22f);
        public static readonly Vector3 EventDesk = CampusSitePlan.At(-9.8f, 135.0f, .09f);
        public static readonly Vector3 Guide = CampusSitePlan.Gate + new Vector3(-6.9f, .09f, -21.8f);

        public static readonly CampusBuilding[] Buildings =
        {
            new CampusBuilding("welcome", "游客服务中心", "VISITOR CENTRE", 33, 173, 29, 20, 9, -90, CampusBuildingKind.Reception),
            new CampusBuilding("hall", "校园展厅", "CAMPUS GALLERY", -43, 162, 46, 26, 11, 0, CampusBuildingKind.Arts),
            new CampusBuilding("library", "翡翠湖图书馆", "FEICUI LIBRARY", -62, -66, 100, 64, 20.0f, -86, CampusBuildingKind.Library),
            new CampusBuilding("science", "翡翠科教楼", "SCIENCE CENTRE", 109, 69, 108, 49, 33.0f, 0, CampusBuildingKind.Science),
            new CampusBuilding("teach-a", "1号教学楼", "TEACHING BUILDING 01", 142, -49, 59, 25, 16.8f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-b", "2号教学楼", "TEACHING BUILDING 02", 98, -49, 57, 26, 16.8f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("innovation", "工程培训中心", "ENGINEERING TRAINING", 154, 47, 44, 32, 16.8f, 0, CampusBuildingKind.Science),
            new CampusBuilding("music", "学生活动中心", "STUDENT UNION", 85, -88, 54, 31, 13.1f, 180, CampusBuildingKind.Arts),
            new CampusBuilding("east-cafe", "第四食堂", "CANTEEN 04", -101, 126, 55, 32, 12.1f, 0, CampusBuildingKind.Dining),
            new CampusBuilding("sport", "风雨操场馆", "ATHLETIC HALL", 146, 105, 52, 28, 13.4f, 0, CampusBuildingKind.Sport),
            new CampusBuilding("west-cafe", "综合服务北楼 · 第一、第二食堂", "NORTH SERVICES · CANTEENS 01–02", 13, 168, 57, 37, 12.5f, 0, CampusBuildingKind.Dining),
            new CampusBuilding("lakeside", "湖畔书屋", "LAKESIDE BOOKSHOP", -61, 38, 23, 17, 7.3f, -90, CampusBuildingKind.Library),
            new CampusBuilding("studio", "设计工作室", "DESIGN STUDIO", -119, -60, 38, 27, 12.0f, -90, CampusBuildingKind.Arts),
            new CampusBuilding("teach-c", "3号教学楼", "TEACHING BUILDING 03", 143, -32, 54, 25, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("dorm-a", "1号学生公寓", "RESIDENCE 01", -138, 117, 53, 19, 18.1f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-b", "2号学生公寓", "RESIDENCE 02", -102, 141, 51, 19, 18.1f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-c", "3号学生公寓", "RESIDENCE 03", -66, 123, 49, 20, 19.0f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-d", "4号学生公寓", "RESIDENCE 04", -109, 79, 52, 20, 19.0f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-e", "5号学生公寓", "RESIDENCE 05", -152, 84, 48, 21, 18.1f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("north", "综合服务北楼 · 教工餐厅", "FACULTY DINING", -12, 179, 41, 25, 11.3f, 0, CampusBuildingKind.Dining),
            new CampusBuilding("cafe-five", "第五食堂", "CANTEEN 05", 30, 186, 41, 22, 11.4f, 0, CampusBuildingKind.Dining),
            new CampusBuilding("teach-4", "4号教学楼", "TEACHING BUILDING 04", 100, -32, 56, 25, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-5", "5号教学楼", "TEACHING BUILDING 05", 143, -18, 56, 25, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-6", "6号教学楼", "TEACHING BUILDING 06", 98, -18, 56, 25, 17.7f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-7", "7号教学楼", "TEACHING BUILDING 07", 143, 14, 58, 24, 16.9f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-8", "8号教学楼", "TEACHING BUILDING 08", 98, 14, 60, 25, 16.9f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-9", "9号教学楼", "TEACHING BUILDING 09", 142, 25, 51, 23, 16.9f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-10", "10号教学楼", "TEACHING BUILDING 10", 98, 25, 54, 24, 16.9f, 180, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-11", "11号教学楼", "TEACHING BUILDING 11", 142, 37, 54, 24, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("teach-12", "12号教学楼", "TEACHING BUILDING 12", 98, 37, 54, 24, 17.7f, 0, CampusBuildingKind.Lecture),
            new CampusBuilding("dorm-f", "6号学生公寓", "RESIDENCE 06", -151, 97, 46, 19, 18.0f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-g", "7号学生公寓", "RESIDENCE 07", -127, 97, 42, 20, 18.0f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-h", "8号学生公寓", "RESIDENCE 08", -124, 112, 42, 19, 19.0f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-i", "9号学生公寓", "RESIDENCE 09", -101, 91, 44, 19, 18.5f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-j", "10号学生公寓", "RESIDENCE 10", -90, 104, 43, 18, 18.5f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("dorm-k", "11号学生公寓", "RESIDENCE 11", -65, 144, 41, 18, 18.5f, 0, CampusBuildingKind.Residence),
            new CampusBuilding("training", "综合服务南楼", "SOUTH SERVICES", 127, -72, 67, 31, 12.5f, 180, CampusBuildingKind.Reception)
        };

        public static CampusBuilding Building(string id) => Array.Find(Buildings, b => b.Id == id);

        // Distance to the authored shore in game metres, negative inside the water.
        public static float LakeDistance(Vector3 p) => CampusSitePlan.LakeDistance(p);

        public static float GroundHeight(Vector3 p) => CampusSitePlan.GroundHeight(LakeDistance(p));

        public static bool OnRoad(Vector3 p, float buffer = 0) => CampusSitePlan.OnRoute(p, buffer, true);

        public static bool InBuildingPlot(Vector3 p, float buffer)
        {
            foreach (var b in Buildings)
            {
                Vector3 local = Quaternion.Inverse(b.Rotation) * (p - b.Position);
                if (Mathf.Abs(local.x) < b.Width * 0.5f + buffer && local.z > -b.Depth * 0.5f - buffer - 4
                    && local.z < b.Depth * 0.5f + buffer) return true;
            }
            return false;
        }
    }
}
