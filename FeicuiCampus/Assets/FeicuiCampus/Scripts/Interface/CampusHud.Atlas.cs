using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FeicuiCampus
{
    public sealed partial class CampusHud
    {
        // Marker positions always stay in CampusHudMap units. Only their parent changes size.
        private const float ExpandedScale = 2.88f;
        private const float MaxZoom = 4f;
        private static readonly Color32 Sky = new(123, 206, 255, 255);
        private RectTransform atlas, atlasView, atlasPlan, expandedLabels, waypoint, scaleRule;
        private Text zoomReadout, scaleText, pinText, compactPinText, doorsLegend;
        private readonly List<(RectTransform rect, Text label)> atlasNames = new();
        private readonly List<Rect> reserved = new(150);
        private readonly List<(RectTransform dot, Vector2 position)> entranceDots = new(50);
        private int namesUsed;
        private float atlasZoom = 1f, desiredZoom = 1f;
        private Vector2 zoomCenter, zoomPoint, previousPointer;
        private bool dragging;
        private int lastPinDistance = -1;

        private void BuildAtlas(RectTransform root)
        {
            waypoint = Place(markerLayer, "Personal pin", Center, 0, 0, 16, 20);
            Block(waypoint, "Pole", 6, 2, 3, 17, Sky);
            Block(waypoint, "Pennant", 6, 1, 11, 8, Sky);
            waypoint.pivot = new Vector2(7.5f / 16f, .05f);
            waypoint.SetAsFirstSibling();
            waypoint.gameObject.SetActive(false);
            compactPinText = Label(mapPanel, "Pin distance", "", 14, 196, 325, 80, 18, Sky, TextAnchor.MiddleRight);

            atlas = Paint(Stretch(root, "Atlas"), new Color32(3, 13, 22, 209));
            const float width = 868, window = width - 36f, height = 702;
            var frame = Card(atlas, "Campus plan", Center, 0, 0, width, height + 154, Jade);
            Label(frame, "Title", "翡翠湖校区  /  校园地图", 24, 20, 10, 334, 38, Ivory, bold: true);
            zoomReadout = Label(frame, "Zoom", "", 18, 334, 10, 200, 38, Mist, TextAnchor.MiddleCenter);
            Label(frame, "Close", "M  或  Esc    收起地图", 18, width - 282, 10, 262, 38, Jade, TextAnchor.MiddleRight);
            atlasView = Paint(Place(frame, "Viewport", Center, 0, 21, window, height), new Color32(15, 29, 41, 255));
            atlasView.gameObject.AddComponent<RectMask2D>();
            atlasPlan = Place(atlasView, "Campus", Center, 0, 0, 1, 1);
            var image = atlasPlan.gameObject.AddComponent<RawImage>();
            image.texture = mapTexture;
            image.raycastTarget = false;
            var dots = Stretch(atlasPlan, "Doors");
            expandedLabels = Stretch(atlasPlan, "Landmarks");
            void Entrance(Vector3 world)
            {
                var dot = Paint(Place(dots, "Entrance", Center, 0, 0, 9, 9), Navy);
                Paint(Place(dot, "Point", Center, 0, 0, 5, 5), Jade);
                entranceDots.Add((dot, CampusHudMap.Project(world)));
            }
            foreach (var building in CampusLayout.Buildings) Entrance(building.Entrance);
            Entrance(CampusLibrarySide.Entrance(CampusLayout.Building("library")));
            foreach (var door in CampusCollegeDoor.All) Entrance(door.Exit);

            var compass = Paint(Top(atlasView, "Compass", window - 76, 10, 64, 32), Navy);
            Label(compass, "North", "↑ 北", 18, 0, 0, 64, 32, Ivory, TextAnchor.MiddleCenter, true);
            var ruler = Paint(Top(atlasView, "Scale", 10, height - 44, 186, 34), Navy);
            scaleRule = Block(ruler, "Length", 10, 18, 70, 2, Mist);
            Block(scaleRule, "Left", 0, -4, 2, 6, Mist);
            Paint(Place(scaleRule, "Right", TopRight, 0, 4, 2, 6), Mist);
            scaleText = Label(ruler, "Distance", "", 15, 96, 0, 80, 34, Ivory, TextAnchor.MiddleRight);

            float y = height + 66;
            Arrow(frame, TopLeft, 31, -(y + 13));
            Label(frame, "You", "当前位置", 17, 48, y, 86, 26, Mist);
            Diamond(frame, TopLeft, 160, -(y + 13));
            Label(frame, "Goal", "任务目标", 17, 174, y, 86, 26, Mist);
            Block(frame, "Entrance key", 282, y + 9, 8, 8, Jade);
            doorsLegend = Label(frame, "Doors", "放大看入口", 17, 302, y, 110, 26, Mist);
            pinText = Label(frame, "Pin", "未标记", 17, 420, y, 180, 26, Sky);
            Label(frame, "MapAttribution", "© OpenStreetMap contributors", 15, width - 268, y, 248, 26, Mist, TextAnchor.MiddleRight);
            Block(frame, "Divider", 20, y + 36, width - 40, 1, Edge);
            Label(frame, "Help", "滚轮 缩放      左键 拖动      右键 标点或取消      空格 复位      Home 定位自己", 18,
                16, y + 46, width - 32, 30, Ivory, TextAnchor.MiddleCenter);
            atlas.gameObject.SetActive(false);
        }

        public void ToggleMapScale()
        {
            MapExpanded = !MapExpanded;
            gameplay.gameObject.SetActive(!MapExpanded);
            atlas.gameObject.SetActive(MapExpanded);
            markerLayer.SetParent(MapExpanded ? atlasPlan : mapRect, false);
            markerLayer.anchorMin = markerLayer.anchorMax = Center;
            markerLayer.sizeDelta = CampusHudMap.Size;
            markerLayer.anchoredPosition = Vector2.zero;
            if (MapExpanded)
            {
                ResetAtlas();
                return;
            }

            markerLayer.localScale = Vector3.one;
            playerMarker.localScale = goalMarker.localScale = waypoint.localScale = Vector3.one;
            dragging = false;
        }

        private void ResetAtlas()
        {
            dragging = false;
            zoomCenter = Vector2.zero;
            atlasZoom = desiredZoom = 1f;
            atlasPlan.anchoredPosition = Vector2.zero;
            SetAtlasScale();
        }

        private void UpdateAtlas()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                ResetAtlas();
                return;
            }
            if (keyboard != null && keyboard.homeKey.wasPressedThisFrame)
            {
                atlasZoom = desiredZoom = Mathf.Max(atlasZoom, 2.5f);
                atlasPlan.anchoredPosition = -playerMarker.anchoredPosition * (ExpandedScale * atlasZoom);
                SetAtlasScale();
                return;
            }
            Mouse mouse = Mouse.current;
            Vector2 pointer = Vector2.zero;
            bool inside = mouse != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(atlasView, mouse.position.ReadValue(), null, out pointer)
                && atlasView.rect.Contains(pointer);
            float scroll = inside ? mouse.scroll.ReadValue().y : 0f;
            // New Input System reports wheel notches as either 120 raw units or normalized ticks.
            if (Mathf.Abs(scroll) >= 10f) scroll /= 120f;
            if (keyboard != null)
            {
                if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame) scroll += 1f;
                if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame) scroll -= 1f;
            }
            if (Mathf.Abs(scroll) > .001f)
            {
                desiredZoom = Mathf.Clamp(desiredZoom * Mathf.Pow(1.32f, scroll), 1f, MaxZoom);
                zoomCenter = inside ? pointer : Vector2.zero;
                zoomPoint = (zoomCenter - atlasPlan.anchoredPosition) / atlasZoom;
            }
            if (mouse == null || !mouse.leftButton.isPressed) dragging = false;
            else if (inside && mouse.leftButton.wasPressedThisFrame)
            {
                dragging = true;
                previousPointer = pointer;
            }

            Vector2 offset = atlasPlan.anchoredPosition;
            if (dragging)
            {
                offset += pointer - previousPointer;
                previousPointer = pointer;
            }
            if (keyboard != null)
            {
                float x = keyboard.leftArrowKey.ReadValue() - keyboard.rightArrowKey.ReadValue();
                float y = keyboard.downArrowKey.ReadValue() - keyboard.upArrowKey.ReadValue();
                offset += new Vector2(x, y).normalized * (530f * Time.unscaledDeltaTime);
            }
            if (atlasZoom != desiredZoom)
            {
                // Keep the original world point under the cursor even if edge clamping
                // prevented an exact center on one of the preceding animation frames.
                float next = Mathf.Lerp(atlasZoom, desiredZoom, 1 - Mathf.Exp(-20f * Time.unscaledDeltaTime));
                if (Mathf.Abs(next - desiredZoom) < .002f) next = desiredZoom;
                zoomPoint -= (offset - atlasPlan.anchoredPosition) / atlasZoom;
                atlasPlan.anchoredPosition = zoomCenter - zoomPoint * next;
                atlasZoom = next;
                SetAtlasScale();
            }
            else if (offset != atlasPlan.anchoredPosition)
            {
                atlasPlan.anchoredPosition = offset;
                ClampPan();
            }

            if (!inside || !mouse.rightButton.wasPressedThisFrame) return;
            float scale = ExpandedScale * atlasZoom;
            Vector2 at = (pointer - atlasPlan.anchoredPosition) / scale;
            if (Mathf.Abs(at.x) > CampusLayout.HalfWidth * CampusHudMap.Scale ||
                Mathf.Abs(at.y) > CampusLayout.HalfDepth * CampusHudMap.Scale) return;
            bool cancel = waypoint.gameObject.activeSelf &&
                (at - waypoint.anchoredPosition).magnitude * scale < 24f;
            waypoint.anchoredPosition = at;
            waypoint.gameObject.SetActive(!cancel);
            lastPinDistance = int.MinValue;
            UpdateWaypoint();
            PlaceAtlasNames(scale);
        }

        private void UpdateWaypoint()
        {
            bool marked = waypoint.gameObject.activeSelf;
            int distance = marked ? Mathf.RoundToInt(Vector2.Distance(waypoint.anchoredPosition,
                playerMarker.anchoredPosition) / CampusHudMap.Scale) : -1;
            if (distance == lastPinDistance) return;
            lastPinDistance = distance;
            pinText.text = marked ? $"标记  ·  {distance} 米" : "未标记";
            compactPinText.text = marked ? $"{distance} m" : "";
        }

        private void ClampPan()
        {
            Vector2 max = Vector2.Max((atlasPlan.sizeDelta - atlasView.sizeDelta) * .5f, Vector2.zero);
            atlasPlan.anchoredPosition = Vector2.Max(-max, Vector2.Min(max, atlasPlan.anchoredPosition));
        }

        private void SetAtlasScale()
        {
            float scale = ExpandedScale * atlasZoom;
            atlasPlan.sizeDelta = CampusHudMap.Size * scale;
            ClampPan();
            markerLayer.localScale = Vector3.one * scale;
            playerMarker.localScale = goalMarker.localScale = waypoint.localScale = Vector3.one * (1.55f / scale);
            zoomReadout.text = $"{atlasZoom:F1} ×";
            doorsLegend.text = atlasZoom >= 1.6f ? "建筑入口" : "放大看入口";
            float pixelsPerMeter = CampusHudMap.Scale * scale;
            int meters = pixelsPerMeter > 1f ? 50 : pixelsPerMeter > .55f ? 100 : 200;
            scaleRule.sizeDelta = new Vector2(meters * pixelsPerMeter, 2);
            scaleText.text = $"{meters} 米";
            foreach (var (dot, point) in entranceDots)
            {
                dot.anchoredPosition = point * scale;
                dot.gameObject.SetActive(atlasZoom >= 1.6f);
            }
            PlaceAtlasNames(scale);
        }

        private void PlaceAtlasNames(float scale)
        {
            namesUsed = 0;
            reserved.Clear();
            void Reserve(RectTransform marker, float extraTop = 0f)
            {
                Vector2 point = marker.anchoredPosition * scale;
                reserved.Add(new Rect(point.x - 19, point.y - 19, 38, 38 + extraTop));
            }
            Reserve(playerMarker);
            if (goalMarker.gameObject.activeSelf) Reserve(goalMarker);
            if (waypoint.gameObject.activeSelf) Reserve(waypoint, 15f);
            if (atlasZoom >= 1.6f)
                foreach (var (dot, _) in entranceDots)
                    reserved.Add(new Rect(dot.anchoredPosition - Vector2.one * 5, Vector2.one * 10));

            CampusBuilding library = CampusLayout.Building("library");
            if (atlasZoom >= 1.6f)
            {
                AddName("西北门", CampusLibrarySide.Entrance(library), new(-37, 32), Jade);
                AddName("东门", library.Entrance, new(25, -36), Jade);
            }
            AddName("图书馆", library.Position, new(-14, -16), Ivory);
            AddName(CampusLayout.LakeName, CampusLayout.Lake, new(0, 0), Jade);
            AddName("翡翠湖", new(-616, 0, -478), Vector2.zero, Sky);
            if (atlasZoom >= 1.6f) AddName("图书馆广场", new(-161, 0, -223), Vector2.zero, Amber, 15);
            AddName("东风广场", CampusPlaza.Center, new(0, 21), Amber);
            foreach (var gate in CampusSitePlan.Gates)
                AddName(gate.Label, gate.Position, new(0, gate.Position.z > 0 ? 26 : -24),
                    gate.Closed ? Amber : Jade, gate.Closed ? 15 : 17);
            if (atlasZoom < 1.6f)
            {
                AddName("教学区", CampusSitePlan.TeachingCourt, new(44, -2), Ivory);
                AddName("学生公寓", CampusLayout.Building("dorm-d").Position, new(-12, 0), Ivory);
                AddName("实验楼", CampusCollegeDoor.All[2].Gate, new(8, 18), Ivory);
            }
            else
            {
                AddName("白鹭桥", CampusSitePlan.World((CampusLakeLandmarks.MainWest + CampusLakeLandmarks.MainEast) * .5f), new(0, 21), Amber);
                AddName("图书馆东桥", CampusSitePlan.World((CampusLakeLandmarks.LibraryWest + CampusLakeLandmarks.LibraryEast) * .5f), new(26, -26), Amber, 15);
            }
            if (atlasZoom < 1.6f)
                AddName("工大翡翠湖校区站", CampusMetro.Exit1, new(42, -25), Sky, 16);
            else
            {
                AddName("地铁 1 口", CampusMetro.Exit1, new(43, -21), Sky, 16);
                AddName("地铁 2 口", CampusMetro.Exit2, new(-36, -20), Sky, 16);
                AddName("地铁 3 口", CampusMetro.Exit3, new(34, 21), Sky, 16);
                AddName("露天泳池", CampusAquatics.Center, new(0, -14), Sky, 16);
                AddName("喷泉", CampusGardenWater.FountainCenter, new(-26, -14), Sky, 15);
            }
            AddName("西操场", new(-476, 0, 90), new(0, 18), Ivory);
            AddName("运动场", CampusSitePlan.World(CampusSitePlan.SportFields[0]), new(0, -20), Ivory);
            foreach (var building in CampusLayout.Buildings)
            {
                if (building.Id == "library") continue;
                bool numbered = building.Kind is CampusBuildingKind.Lecture or CampusBuildingKind.Residence;
                if (atlasZoom < 1.6f && numbered) continue;
                if (atlasZoom < 1.35f && building.Id is "studio" or "lakeside" or "welcome" or "north" or "training") continue;
                string name = building.Id switch
                {
                    "west-cafe" => atlasZoom >= 2.4f ? "综合北楼 · 一、二食堂" : "一、二食堂",
                    "east-cafe" => "三至五食堂",
                    "north" => "生活服务",
                    "training" => atlasZoom >= 2.4f ? "综合南楼 · 活动中心" : "综合南楼",
                    "innovation" => "工培中心",
                    _ => building.Name
                };
                Vector3 anchor = building.Position;
                if (building.Id == "science") anchor += Vector3.right * 48f;
                if (numbered)
                {
                    int end = name.IndexOf('号');
                    if (end > 0) name = (building.Kind == CampusBuildingKind.Residence ? "公寓 " : "教学 ") + name[..end];
                    if (building.Kind == CampusBuildingKind.Residence)
                        anchor += building.Rotation * Vector3.forward * (building.CourtSpan * .5f);
                }
                AddName(name, anchor, numbered ? Vector2.zero : new(0, 8), Ivory, numbered ? 15 : 17);
            }
            foreach (var door in CampusCollegeDoor.All)
            {
                if (atlasZoom < 1.6f && door.Building.Id is not ("college-Food" or "college-Design" or "college-Fitness"))
                    continue;
                string name = door.Building.Id switch
                {
                    "college-Food" => "食品学院",
                    "college-CollegeA" => "工训 A 座",
                    "college-CollegeB" => "工训 B 座",
                    _ => door.Building.Name
                };
                AddName(name, door.Building.Position, new(0, 5), Ivory, 16);
            }
            if (atlasZoom >= 2.75f)
            {
                AddName("庭院水池", CampusGardenWater.LibraryPondCenter, new(-28, 19), Sky, 15);
                foreach (var window in CampusServices.Windows)
                {
                    var host = CampusLayout.Building(window.Host);
                    var position = CampusServices.Position(host, window.X, window.Z);
                    var offset = window.Model switch
                    {
                        "Clinic" => new Vector2(-12, -25),
                        "Books" => new Vector2(34, -10),
                        "Market" => new Vector2(29, 23),
                        _ => new Vector2(-24, 23)
                    };
                    AddName(window.Label, position, offset, Amber, 14);
                }
            }
            AddName("丹霞西路", new(370, 0, 615), new(0, 15), Mist, 15);
            AddName("翡翠路", new(583, 0, 245), new(24, -3), Mist, 15);
            AddName("环翠路", new(-620, 0, 185), new(-3, 0), Mist, 15);
            AddName("锦绣大道", new(314, 0, -579), new(35, -15), Mist, 15);
            if (atlasZoom >= 2f)
            {
                AddName("广玉兰路", new(-273, 0, 255), new(-4, 2), Mist, 14);
                AddName("香樟东路", new(273, 0, 264), new(-8, -8), Mist, 14);
                AddName("香樟西路", new(-218, 0, 168), new(-22, -2), Mist, 14);
                AddName("合欢路", new(53.9f, 0, 237.4f), new(-12, 12), Mist, 14);
            }
            for (int i = namesUsed; i < atlasNames.Count; ++i) atlasNames[i].rect.gameObject.SetActive(false);
        }

        private void AddName(string name, Vector3 location, Vector2 preferred, Color color, int size = 17)
        {
            Vector2 at = CampusHudMap.Project(location) * (ExpandedScale * atlasZoom);
            Vector2 bounds = atlasPlan.sizeDelta * .5f - Vector2.one * 3;
            Vector2 wh = new(name.Length * size + 10, size + 8);
            for (int attempt = 0; attempt < 9; ++attempt)
            {
                Vector2 center = at + (attempt switch
                {
                    0 => preferred,
                    1 => new Vector2(0, 21),
                    2 => new Vector2(0, -21),
                    3 => new Vector2(wh.x * .5f + 7, 0),
                    4 => new Vector2(-wh.x * .5f - 7, 0),
                    5 => new Vector2(-wh.x * .5f, 24),
                    6 => new Vector2(wh.x * .5f, 24),
                    7 => new Vector2(-wh.x * .5f, -24),
                    _ => new Vector2(wh.x * .5f, -24)
                });
                Rect area = new(center - wh * .5f, wh);
                if (area.xMin < -bounds.x || area.yMin < -bounds.y || area.xMax > bounds.x || area.yMax > bounds.y) continue;
                bool overlap = false;
                foreach (var other in reserved)
                    if (other.Overlaps(area)) { overlap = true; break; }
                if (overlap) continue;
                reserved.Add(new Rect(area.position - Vector2.one * 2, wh + Vector2.one * 4));
                if (namesUsed == atlasNames.Count)
                {
                    var panel = Paint(Place(expandedLabels, "Name", Center, 0, 0, wh.x, wh.y), new Color32(12, 27, 39, 202));
                    atlasNames.Add((panel, Label(panel, "Place", name, size, 0, 0, wh.x, wh.y, color, TextAnchor.MiddleCenter)));
                }
                var (rect, label) = atlasNames[namesUsed++];
                rect.gameObject.SetActive(true);
                rect.anchoredPosition = center;
                rect.sizeDelta = label.rectTransform.sizeDelta = wh;
                label.fontSize = size;
                label.text = name;
                label.color = color;
                return;
            }
        }
    }
}
