using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

namespace FeicuiCampus
{
    public sealed partial class CampusHud : MonoBehaviour
    {
        private const float Margin = 28f;
        private const float ToastFade = 0.24f;
        private const float GuideWidth = 384f;
        private static readonly Color32 Navy = new(13, 24, 38, 235);
        private static readonly Color32 Edge = new(78, 104, 113, 190);
        private static readonly Color32 Ivory = new(248, 238, 219, 255);
        private static readonly Color32 Mist = new(185, 204, 203, 255);
        private static readonly Color32 Jade = new(113, 221, 175, 255);
        private static readonly Color32 Amber = new(225, 185, 124, 255);
        private static readonly Color32 KeyFill = new(39, 61, 72, 255);
        private static readonly Vector2 TopLeft = Vector2.up;
        private static readonly Vector2 TopRight = Vector2.one;
        private static readonly Vector2 Bottom = new(0.5f, 0);
        private static readonly Vector2 BottomRight = Vector2.right;
        private static readonly Vector2 Center = new(0.5f, 0.5f);
        private static readonly string[] ChineseFonts =
        {
            "Microsoft YaHei", "Microsoft YaHei UI", "微软雅黑", "PingFang SC", "Noto Sans CJK SC",
            "Noto Sans SC", "Source Han Sans SC", "DengXian", "SimHei", "SimSun", "WenQuanYi Zen Hei"
        };

        private Font font, osFont;
        private Texture2D mapTexture;
        private RectTransform mapPanel, mapRect, markerLayer, compactLabels;
        private RectTransform gameplay, playerMarker, goalMarker, hintPanel, speedPanel, hintKey;
        private RectTransform progressFill, speedFill, pauseCard, finishCard;
        private Text areaText, objectiveText, progressText, hintText, speedText, toastTitle, toastBody, finishSummary;
        private RectTransform guidePanel, compactGuide, footControls, mountedControls, swimControls;
        private Text guideContext, dismountAction, refillAction;
        private bool flying, guideCollapsed;
        private readonly (Image cap, Text glyph, Text action)[] slots = new (Image, Text, Text)[5];
        private enum Travel { Walking, Cycling, Driving, Swimming }
        private (Travel travel, bool firstPerson, int slot) lastControls = (Travel.Walking, false, -1);
        private CanvasGroup toastGroup;
        private GameObject overlay;
        private int lastCompleted = -1, lastTotal = -1, lastSpeed = -1;
        private float lastGaugeRange;
        private readonly string[] speedReadings = new string[1000];
        private Vector2 mapPosition, mapHeading;
        private Vector2? mapGoal;
        private string lastHint;
        private double toastUntil;

        public bool MapExpanded { get; private set; }

        public static CampusHud Create(Transform parent)
        {
            var root = new GameObject("CampusHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.SetActive(false);
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var hud = root.AddComponent<CampusHud>();
            hud.Build((RectTransform)root.transform);
            root.SetActive(true);
            return hud;
        }

        public void UpdateView(string area, string objective, string hint, bool driving, float speedKph,
            Vector3 position, Vector3 heading, Vector3? objectivePosition, int completed, int total, float gaugeRangeKph = 45f)
        {
            areaText.text = string.IsNullOrWhiteSpace(area) ? "翡翠湖校园" : area;
            objectiveText.text = string.IsNullOrWhiteSpace(objective) ? "自由探索" : objective;
            UpdateProgress(completed, total);
            // IsMounted includes the jet, whose instruments belong to CampusFighterHud.
            if (!flying)
            {
                UpdateHint(hint);
                UpdateSpeed(driving, speedKph, gaugeRangeKph);
            }

            // Both maps share these local coordinates, even when the marker layer is reparented.
            Vector2 point = CampusHudMap.Project(position);
            if (!point.Equals(mapPosition))
            {
                playerMarker.anchoredPosition = mapPosition = point;
                if (pinPosition.HasValue) UpdateWaypoint();
            }
            Vector2 direction = new(heading.x, heading.z);
            if (!direction.Equals(mapHeading) && direction.sqrMagnitude > .0001f)
            {
                mapHeading = direction;
                playerMarker.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);
            }
            Vector2? goal = objectivePosition.HasValue ? CampusHudMap.Project(objectivePosition.Value) : null;
            if (!Nullable.Equals(mapGoal, goal))
            {
                if (goal.HasValue) goalMarker.anchoredPosition = goal.Value;
                if (mapGoal.HasValue != goal.HasValue) goalMarker.gameObject.SetActive(goal.HasValue);
                mapGoal = goal;
            }
        }

        private void UpdateSpeed(bool driving, float speedKph, float range)
        {
            int kph = driving ? Mathf.Max(0, Mathf.RoundToInt(speedKph)) : -1;
            if (driving != (lastSpeed >= 0)) speedPanel.gameObject.SetActive(driving);
            if (driving && (kph != lastSpeed || range != lastGaugeRange))
            {
                if (kph != lastSpeed)
                    speedText.text = kph < speedReadings.Length ? (speedReadings[kph] ??= kph.ToString()) : kph.ToString();
                SetMeter(speedFill, kph / Mathf.Max(1f, range));
                lastGaugeRange = range;
            }
            lastSpeed = kph;
        }

        public void Toast(string title, string body, float seconds = 3.2f)
        {
            bool show = seconds > 0f && (!string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(body));
            if (show)
            {
                toastTitle.text = string.IsNullOrWhiteSpace(title) ? "校园动态" : title;
                toastBody.text = body ?? string.Empty;
                toastUntil = Time.unscaledTimeAsDouble + seconds;
                toastGroup.alpha = 1f;
            }
            else toastUntil = 0;
            toastGroup.gameObject.SetActive(show);
        }

        public void SetOverlay(bool paused, bool finished)
        {
            bool visible = paused || finished;
            pauseCard.gameObject.SetActive(paused && !finished);
            finishCard.gameObject.SetActive(finished);
            gameplay.gameObject.SetActive(!visible);
            overlay.SetActive(visible);
        }

        private void Update()
        {
            if (MapExpanded) UpdateAtlas();
            if (toastUntil == 0) return;

            float remaining = (float)(toastUntil - Time.unscaledTimeAsDouble);
            if (remaining <= 0f)
            {
                toastUntil = 0;
                toastGroup.gameObject.SetActive(false);
            }
            else if (remaining < ToastFade)
                toastGroup.alpha = remaining / ToastFade;
        }

        private void OnDestroy()
        {
            if (mapTexture != null)
                Destroy(mapTexture);
            if (osFont != null)
                Destroy(osFont);
        }

        private void Build(RectTransform root)
        {
            osFont = Font.CreateDynamicFontFromOSFont(ChineseFonts, 20);
            font = osFont != null ? osFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            gameplay = Stretch(root, "Gameplay");

            var objectives = Card(gameplay, "Objectives", TopLeft, Margin, -Margin, 384, 156, Jade);
            areaText = Label(objectives, "Area", "", 24, 16, 11, 352, 34, Ivory, bold: true);
            areaText.resizeTextForBestFit = true;
            areaText.resizeTextMinSize = 14;
            areaText.resizeTextMaxSize = 24;
            Block(objectives, "Divider", 16, 53, 352, 1, Edge);
            Label(objectives, "ObjectiveCaption", "当前目标", 16, 16, 59, 156, 22, Mist);
            progressText = Label(objectives, "Progress", "", 17, 234, 59, 134, 22, Amber, TextAnchor.MiddleRight);
            objectiveText = Label(objectives, "Objective", "", 20, 16, 84, 352, 56, Ivory, TextAnchor.UpperLeft);
            progressFill = Meter(objectives, 16, 144, 352, Jade);

            BuildMap(gameplay);
            BuildControls(gameplay);
            BuildFestivalHud(gameplay);
            speedPanel = Card(gameplay, "Speedometer", TopLeft, Margin, -Margin - 168, 384, 72, Jade);
            Label(speedPanel, "Caption", "车速", 17, 16, 12, 100, 36, Mist);
            speedText = Label(speedPanel, "Speed", "0", 32, 148, 6, 148, 46, Ivory, TextAnchor.MiddleRight, bold: true);
            Label(speedPanel, "Unit", "公里/时", 15, 304, 20, 64, 28, Mist, TextAnchor.MiddleRight);
            speedFill = Meter(speedPanel, 16, 58, 352, Jade);
            speedPanel.gameObject.SetActive(false);

            hintPanel = Card(gameplay, "InteractionHint", Bottom, 0, 64, 160, 56, Jade);
            hintKey = Keycap(hintPanel, "E", 12, 12, 32);
            hintText = Label(hintPanel, "Action", "", 19, 56, 4, 88, 48, Ivory);
            hintPanel.gameObject.SetActive(false);

            // Keep the bottom-left combat strip clear (its top is 114 units above the bottom).
            var toast = Card(gameplay, "Toast", Vector2.zero, Margin, 140, 384, 112, Amber);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastTitle = Label(toast, "Title", "", 19, 16, 10, 352, 28, Amber, bold: true);
            toastBody = Label(toast, "Body", "", 17, 16, 42, 352, 59, Ivory, TextAnchor.UpperLeft);
            toast.gameObject.SetActive(false);

            BuildAtlas(root);
            var shade = Stretch(root, "Overlay");
            Paint(shade, new Color32(6, 13, 23, 195));
            overlay = shade.gameObject;
            pauseCard = OverlayCard(shade, "Paused", "游览暂停", Jade);
            OverlayAction(pauseCard, "Esc", "继续游览", 103);
            OverlayAction(pauseCard, "R", "重新开始", 148);

            finishCard = OverlayCard(shade, "Finished", "校园导览完成", Amber);
            finishSummary = Label(finishCard, "Summary", "", 18, 24, 100, 376, 30, Amber, TextAnchor.MiddleCenter);
            OverlayAction(finishCard, "R", "重新游览", 148);

            SetOverlay(false, false);
            UpdateView(null, null, null, false, 0, CampusLayout.PlayerStart, Vector3.forward, null, 0, 0);
        }

        public void SetControls(CampusPlayer player)
        {
            if (player == null)
                return;

            bool inFlight = player.IsFlying;
            if (flying != inFlight)
            {
                flying = inFlight;
                RefreshGuideVisibility();
                if (flying)
                {
                    // Clear ground UI immediately, even between two UpdateView ticks.
                    UpdateSpeed(false, 0f, 1f);
                    UpdateHint(null);
                    UpdateFestivalHud(player, false);
                }
            }
            if (flying) return;

            Travel travel = player.IsCycling ? Travel.Cycling : player.IsDriving ? Travel.Driving :
                player.IsSwimming ? Travel.Swimming : Travel.Walking;
            // The combat strip animates on foot; on departure it only needs to be hidden once.
            bool walking = travel == Travel.Walking;
            if (walking || lastControls.travel == Travel.Walking) UpdateFestivalHud(player, walking);
            var combat = player.Combat;
            ShowControls(travel, player.FirstPerson, combat == null ? 0 : (int)combat.CurrentWeaponType);
        }

        private void ShowControls(Travel travel, bool firstPerson, int slot)
        {
            if (lastControls == (travel, firstPerson, slot))
                return;

            if (lastControls.travel != travel || lastControls.slot < 0)
            {
                bool mounted = travel == Travel.Cycling || travel == Travel.Driving;
                footControls.gameObject.SetActive(travel == Travel.Walking);
                mountedControls.gameObject.SetActive(mounted);
                swimControls.gameObject.SetActive(travel == Travel.Swimming);
                dismountAction.text = travel == Travel.Cycling ? "下单车" : "停稳后下车";
                var body = mounted ? mountedControls : travel == Travel.Swimming ? swimControls : footControls;
                guidePanel.sizeDelta = new Vector2(GuideWidth, 52 + body.sizeDelta.y + 92);
            }

            if (lastControls.slot != slot)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    bool selected = i == slot;
                    slots[i].cap.color = selected ? Jade : KeyFill;
                    slots[i].glyph.color = selected ? Navy : Ivory;
                    slots[i].action.color = selected ? Jade : Ivory;
                }
                refillAction.color = slot == 0 ? Mist : Ivory;
            }

            if (lastControls.travel != travel || lastControls.firstPerson != firstPerson || lastControls.slot < 0)
            {
                string mode = travel switch
                {
                    Travel.Cycling => "骑行",
                    Travel.Driving => "驾驶",
                    Travel.Swimming => "游泳",
                    _ => "步行"
                };
                guideContext.text = mode + (firstPerson ? "  ·  第一人称" : "  ·  第三人称");
            }
            lastControls = (travel, firstPerson, slot);
        }

        public void ToggleGuide()
        {
            if (flying) return;
            guideCollapsed = !guideCollapsed;
            RefreshGuideVisibility();
        }

        private void RefreshGuideVisibility()
        {
            guidePanel.gameObject.SetActive(!flying && !guideCollapsed);
            compactGuide.gameObject.SetActive(!flying && guideCollapsed);
        }

        private void BuildControls(RectTransform parent)
        {
            compactGuide = Card(parent, "Show keys", BottomRight, -Margin, Margin, 146, 46, Jade);
            Shortcut(compactGuide, 10, 10, "F1", "键鼠指南", 40, 76);
            compactGuide.gameObject.SetActive(false);
            guidePanel = Card(parent, "Controls", BottomRight, -Margin, Margin, GuideWidth, 314, Jade);
            // Keep the many mostly static keycaps out of the moving HUD's batch rebuilds.
            guidePanel.gameObject.AddComponent<Canvas>();
            Label(guidePanel, "Title", "键鼠指南", 19, 16, 8, 85, 30, Ivory, bold: true);
            Label(guidePanel, "Collapse", "F1 收起", 14, 108, 8, 74, 30, Mist);
            guideContext = Label(guidePanel, "Mode", "", 16, 184, 8, 184, 30, Jade, TextAnchor.MiddleRight);
            Block(guidePanel, "Divider", 16, 42, 352, 1, Edge);

            footControls = Top(guidePanel, "Walking", 0, 52, GuideWidth, 204);
            Shortcut(footControls, 16, 0, "WASD", "移动", 60);
            Shortcut(footControls, 136, 0, "Shift", "奔跑", 52);
            Shortcut(footControls, 256, 0, "空格", "跳跃", 44);
            Shortcut(footControls, 16, 34, "E", "互动 / 上车", actionWidth: 128);
            Shortcut(footControls, 200, 34, "F", "开关车门", actionWidth: 128);
            Shortcut(footControls, 16, 68, "G", "挥手");
            Shortcut(footControls, 136, 68, "H", "大笑");
            Shortcut(footControls, 256, 68, "J", "跳舞");
            Block(footControls, "Divider", 16, 102, 352, 1, Edge);

            slots[0] = Shortcut(footControls, 16, 110, "1", "拳头", 26, 42);
            slots[1] = Shortcut(footControls, 94, 110, "2", "泡泡枪", 26, 54);
            slots[2] = Shortcut(footControls, 188, 110, "3", "彩喷枪", 26, 54);
            slots[3] = Shortcut(footControls, 282, 110, "4", "连发枪", 26, 54);
            slots[4] = Shortcut(footControls, 16, 178, "5", "火箭炮", 26, 70);
            Shortcut(footControls, 124, 178, "F8", "复原校园", 32, 68);
            Label(footControls, "RestoreNote", "仅室外，保留校园节进度", 12, 232, 178, 136, 26, Mist);
            Shortcut(footControls, 16, 144, "左键", "攻击", 44);
            Shortcut(footControls, 136, 144, "右键", "瞄准", 44);
            refillAction = Shortcut(footControls, 256, 144, "R", "补充").action;

            mountedControls = Top(guidePanel, "Mounted", 0, 52, GuideWidth, 60);
            Shortcut(mountedControls, 16, 0, "W / S", "前进 / 后退", 56, 106);
            Shortcut(mountedControls, 200, 0, "A / D", "转向", 56);
            Shortcut(mountedControls, 16, 34, "空格", "刹车", 56);
            dismountAction = Shortcut(mountedControls, 200, 34, "E", "下车", 56, 106).action;

            swimControls = Top(guidePanel, "Swimming", 0, 52, GuideWidth, 26);
            Shortcut(swimControls, 16, 0, "WASD", "游泳", 60);
            Shortcut(swimControls, 200, 0, "Shift", "加速", 52);

            var common = Place(guidePanel, "Common", Vector2.zero, 0, 0, GuideWidth, 82);
            Block(common, "Divider", 16, 0, 352, 1, Edge);
            Shortcut(common, 16, 10, "鼠标", "环视", 44);
            Shortcut(common, 136, 10, "V", "视角");
            Shortcut(common, 256, 10, "M", "放大地图", actionWidth: 76);
            Shortcut(common, 16, 44, "B", "时间", 28, 38);
            Shortcut(common, 100, 44, "F6", "画质", 32, 38);
            Shortcut(common, 188, 44, "F11", "全屏", 39, 38);
            Shortcut(common, 279, 44, "Esc", "暂停", 42, 40);
            ShowControls(Travel.Walking, false, 0);
        }

        private (Image cap, Text glyph, Text action) Shortcut(RectTransform parent, float x, float y,
            string key, string action, float keyWidth = 30, float actionWidth = 52)
        {
            var cap = Block(parent, "Key" + key, x, y, keyWidth, 26, KeyFill);
            var glyph = Label(cap, "Glyph", key, 15, 0, 0, keyWidth, 26, Ivory, TextAnchor.MiddleCenter, bold: true);
            var label = Label(parent, "Action" + key, action, 16, x + keyWidth + 6, y, actionWidth, 26, Ivory);
            return (cap.GetComponent<Image>(), glyph, label);
        }

        private void BuildMap(RectTransform parent)
        {
            const float inset = 12f, mapTop = 42f, footerHeight = 52f;
            Vector2 size = CampusHudMap.Size;
            mapPanel = Card(parent, "Minimap", TopRight, -Margin, -Margin,
                size.x + 2f * inset, mapTop + size.y + footerHeight, Jade);
            // Inherit sorting and scaling, but isolate moving markers from the rest of gameplay.
            mapPanel.gameObject.AddComponent<Canvas>();
            Label(mapPanel, "Title", "翡翠湖 · 校园", 17, inset, 8, 116, 28, Ivory, bold: true);
            Label(mapPanel, "MapScaleAction", "M  放大", 15, size.x - 102, 8, 66, 28, Jade, TextAnchor.MiddleRight);
            Label(mapPanel, "North", "↑ 北", 15, size.x + inset - 48f, 8, 48, 28, Mist, TextAnchor.MiddleRight);

            mapRect = Top(mapPanel, "CampusMap", inset, mapTop, size.x, size.y);
            var mapImage = mapRect.gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget = false;
            mapTexture = CampusHudMap.Draw();
            mapImage.texture = mapTexture;
            mapRect.gameObject.AddComponent<RectMask2D>();
            compactLabels = Stretch(mapRect, "CompactLandmarks");
            markerLayer = Stretch(mapRect, "MarkerLayer");

            var captions = new List<Rect>(11);
            LandmarkLabel("Lake", CampusLayout.LakeName, CampusHudMap.Project(CampusLayout.Lake), new Vector2(-38f, -3f));
            void GateLabel(string id, CampusGate gate, Vector2 offset) =>
                LandmarkLabel(id, gate.Name, CampusHudMap.Project(gate.Position), offset, gate.Closed ? Amber : Jade);
            GateLabel("Gate", CampusSitePlan.MainNorthGate, new(20, 10));
            GateLabel("NorthTwo", CampusSitePlan.SecondNorthGate, new(-25, 13));
            GateLabel("Guangyulan", CampusSitePlan.NorthSideGate, new(-27, 9));
            LandmarkLabel("Canteen", "食堂", CampusHudMap.Project(CampusLayout.Building("west-cafe").Position), new Vector2(-20f, 3f));
            LandmarkLabel("Library", "图书馆", CampusHudMap.Project(CampusLayout.Building("library").Position), new Vector2(-22f, 1f));
            LandmarkLabel("Plaza", "东风广场", CampusHudMap.Project(CampusPlaza.Center), new Vector2(0, 16f));
            Vector2[] fields = CampusSitePlan.SportFields;
            LandmarkLabel("SportFields", "运动场", CampusHudMap.Project((fields[0] + fields[1]) * .5f), new Vector2(0, 17f));

            LandmarkLabel("Lecture", "教学区", CampusHudMap.Project(CampusSitePlan.TeachingCourt), new Vector2(21, -5));
            LandmarkLabel("Towers", "科教楼", CampusHudMap.Project(CampusLayout.Building("science").Position), new Vector2(21, 3));
            LandmarkLabel("Residence", "生活区", CampusHudMap.Project(CampusLayout.Building("dorm-g").Position), new Vector2(-24, 3));
            goalMarker = Diamond(markerLayer, Center, 0, 0);
            goalMarker.gameObject.SetActive(false);
            playerMarker = Arrow(markerLayer, Center, 0, 0);

            float legendY = mapTop + size.y + 6f;
            Arrow(mapPanel, TopLeft, 20, -(legendY + 12f)).localScale = Vector3.one * 0.75f;
            Label(mapPanel, "PlayerLegend", "当前位置", 15, 33, legendY, 104, 24, Mist);
            Diamond(mapPanel, TopLeft, 156, -(legendY + 12f)).localScale = Vector3.one * 0.75f;
            Label(mapPanel, "GoalLegend", "目标", 15, 169, legendY, 88, 24, Mist);
            Label(mapPanel, "MapAttribution", "© OpenStreetMap contributors", 12, inset, legendY + 22f,
                size.x, 18, Mist);

            void LandmarkLabel(string name, string text, Vector2 anchor, Vector2 preferredOffset, Color? tint = null)
            {
                const int fontSize = 14;
                const float height = 20f, margin = 4f;
                float width = text.Length * fontSize + 8f;
                foreach (Vector2 offset in new[] { preferredOffset, -preferredOffset })
                {
                    Vector2 center = anchor + offset;
                    float left = Mathf.Clamp(size.x * .5f + center.x - width * .5f, margin, size.x - width - margin);
                    var bounds = new Rect(left, size.y * .5f - center.y - height * .5f, width, height);
                    if (bounds.yMin < margin || bounds.yMax > size.y - margin || captions.Exists(other => other.Overlaps(bounds)))
                        continue;

                    captions.Add(bounds);
                    var caption = Label(compactLabels, name, text, fontSize, bounds.x, bounds.y, width, height, tint ?? Mist, TextAnchor.MiddleCenter);
                    // Static captions are already inset; only the movable markers need per-frame clipping.
                    caption.maskable = false;
                    caption.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = Navy;
                    return;
                }
            }
        }

        private void UpdateProgress(int completed, int total)
        {
            total = Mathf.Max(0, total);
            completed = Mathf.Clamp(completed, 0, total);
            if (completed == lastCompleted && total == lastTotal)
                return;

            lastCompleted = completed;
            lastTotal = total;
            bool hasGoals = total > 0;
            progressText.text = hasGoals ? $"{completed} / {total}" : string.Empty;
            finishSummary.text = hasGoals ? $"已完成 {completed} / {total} 项导览目标" : string.Empty;
            progressFill.parent.gameObject.SetActive(hasGoals);
            SetMeter(progressFill, hasGoals ? (float)completed / total : 0f);
        }

        private void UpdateHint(string hint)
        {
            if (hint == lastHint)
                return;

            lastHint = hint;
            string action = HintAction(hint, out bool keyboardAction);
            hintPanel.gameObject.SetActive(action.Length > 0);
            if (action.Length == 0)
                return;

            hintKey.gameObject.SetActive(keyboardAction);
            float textLeft = keyboardAction ? 56f : 16f;
            hintText.text = action;
            float width = Mathf.Clamp(Mathf.Ceil(hintText.preferredWidth) + textLeft + 16f, 152f, 440f);
            hintPanel.sizeDelta = new Vector2(width, 56);
            hintText.rectTransform.anchoredPosition = new Vector2(textLeft, hintText.rectTransform.anchoredPosition.y);
            hintText.rectTransform.sizeDelta = new Vector2(width - textLeft - 16f, 48f);
        }

        private static string HintAction(string hint, out bool keyboardAction)
        {
            var text = hint.AsSpan().TrimStart();
            keyboardAction = text.Length > 1 && text[0] == 'E' && text[1] == ' ';
            text = text.TrimEnd();
            if (text.IsEmpty) return string.Empty;
            if (text[0] == 'E' || text[0] == 'e')
            {
                if (text.Length == 1) return "互动";
                const string separators = "·:：—-";
                if (char.IsWhiteSpace(text[1]) || separators.IndexOf(text[1]) >= 0)
                    text = text.Slice(1).TrimStart().TrimStart(separators.AsSpan()).TrimStart();
            }
            return text.Length == hint.Length ? hint : text.ToString();
        }

        private static RectTransform Arrow(RectTransform parent, Vector2 anchor, float x, float y)
        {
            var arrow = Place(parent, "HeadingMarker", anchor, x, y, 18, 18, Center);
            var left = Paint(Place(arrow, "Left", Center, -3.5f, 0, 4, 13), Jade);
            var right = Paint(Place(arrow, "Right", Center, 3.5f, 0, 4, 13), Jade);
            left.localRotation = Quaternion.Euler(0, 0, -36f);
            right.localRotation = Quaternion.Euler(0, 0, 36f);
            return arrow;
        }

        private static RectTransform Diamond(RectTransform parent, Vector2 anchor, float x, float y)
        {
            var marker = Place(parent, "GoalMarker", anchor, x, y, 10, 10, Center);
            marker.localRotation = Quaternion.Euler(0, 0, 45f);
            Paint(marker, Amber);
            Paint(Place(marker, "Inset", Center, 0, 0, 4, 4), Navy);
            return marker;
        }

        private RectTransform OverlayCard(RectTransform parent, string name, string title, Color accent)
        {
            var card = Card(parent, name, Center, 0, 0, 424, 208, accent);
            Label(card, "Title", title, 36, 24, 20, 376, 58, Ivory, TextAnchor.MiddleCenter, bold: true);
            Block(card, "Divider", 24, 87, 376, 1, Edge);
            return card;
        }

        private void OverlayAction(RectTransform parent, string key, string action, float y)
        {
            Keycap(parent, key, 142, y, 48);
            Label(parent, "Action" + key, action, 19, 204, y, 148, 32, Ivory);
        }

        private RectTransform Keycap(RectTransform parent, string key, float x, float y, float width)
        {
            var cap = Block(parent, "Key" + key, x, y, width, 32, KeyFill);
            Block(cap, "Edge", 0, 30, width, 2, Edge);
            Label(cap, "Glyph", key, 17, 0, 0, width, 30, Ivory, TextAnchor.MiddleCenter, bold: true);
            return cap;
        }

        private Text Label(RectTransform parent, string name, string text, int size, float x, float y,
            float width, float height, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Top(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.color = color;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static RectTransform Card(RectTransform parent, string name, Vector2 anchor, float x, float y,
            float width, float height, Color accent)
        {
            var card = Paint(Place(parent, name, anchor, x, y, width, height), Navy);
            var edge = Stretch(card, "TopEdge");
            edge.anchorMin = TopLeft;
            edge.offsetMin = new Vector2(0, -1);
            Paint(edge, Edge);
            Block(card, "Accent", 0, 0, 40, 2, accent);
            return card;
        }

        private static RectTransform Meter(RectTransform parent, float x, float y, float width, Color color)
        {
            var track = Block(parent, "Track", x, y, width, 3, KeyFill);
            return Paint(Stretch(track, "Fill"), color);
        }

        private static void SetMeter(RectTransform fill, float fraction)
        {
            Vector2 end = new(Mathf.Clamp01(fraction), 1);
            if (!fill.anchorMax.Equals(end)) fill.anchorMax = end;
        }

        private static RectTransform Block(Transform parent, string name, float x, float y, float width, float height,
            Color color) => Paint(Top(parent, name, x, y, width, height), color);

        private static RectTransform Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Top(Transform parent, string name, float x, float y, float width, float height) =>
            Place(parent, name, TopLeft, x, -y, width, height);

        private static RectTransform Place(Transform parent, string name, Vector2 anchor,
            float x, float y, float width, float height, Vector2? pivot = null)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static RectTransform Stretch(Transform parent, string name)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform NewRect(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}

