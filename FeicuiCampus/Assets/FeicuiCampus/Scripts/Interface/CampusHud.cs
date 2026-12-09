using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

namespace FeicuiCampus
{
    public sealed class CampusHud : MonoBehaviour
    {
        private const float Margin = 28f;
        private const float GaugeRangeKph = 45f;
        private const float ToastFade = 0.24f;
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
        private RectTransform gameplay, playerMarker, goalMarker, hintPanel, speedPanel, hintKey;
        private RectTransform progressFill, speedFill, pauseCard, finishCard;
        private Text areaText, objectiveText, progressText, hintText, speedText, toastTitle, toastBody, finishSummary;
        private CanvasGroup toastGroup;
        private GameObject overlay;
        private int lastCompleted = -1, lastTotal = -1, lastSpeed = -1;
        private string lastHint;
        private double toastUntil;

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
            Vector3 position, Vector3 heading, Vector3? objectivePosition, int completed, int total)
        {
            areaText.text = string.IsNullOrWhiteSpace(area) ? "翡翠湖校园" : area;
            objectiveText.text = string.IsNullOrWhiteSpace(objective) ? "自由探索" : objective;
            UpdateProgress(completed, total);
            UpdateHint(hint);

            speedPanel.gameObject.SetActive(driving);
            if (driving)
            {
                int kph = Mathf.Max(0, Mathf.RoundToInt(speedKph));
                if (kph != lastSpeed)
                {
                    lastSpeed = kph;
                    speedText.text = kph.ToString();
                    SetMeter(speedFill, kph / GaugeRangeKph);
                }
            }

            playerMarker.anchoredPosition = CampusHudMap.Project(position);
            if (heading.x * heading.x + heading.z * heading.z > 0.0001f)
                playerMarker.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg);
            goalMarker.gameObject.SetActive(objectivePosition.HasValue);
            if (objectivePosition.HasValue)
                goalMarker.anchoredPosition = CampusHudMap.Project(objectivePosition.Value);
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
            if (toastGroup == null || !toastGroup.gameObject.activeSelf)
                return;

            float remaining = (float)(toastUntil - Time.unscaledTimeAsDouble);
            if (remaining <= 0f)
                toastGroup.gameObject.SetActive(false);
            else
                toastGroup.alpha = Mathf.Clamp01(remaining / ToastFade);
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
            Block(objectives, "Divider", 16, 53, 352, 1, Edge);
            Label(objectives, "ObjectiveCaption", "当前目标", 16, 16, 59, 156, 22, Mist);
            progressText = Label(objectives, "Progress", "", 17, 234, 59, 134, 22, Amber, TextAnchor.MiddleRight);
            objectiveText = Label(objectives, "Objective", "", 20, 16, 84, 352, 56, Ivory, TextAnchor.UpperLeft);
            progressFill = Meter(objectives, 16, 144, 352, Jade);

            BuildMap(gameplay);
            speedPanel = Card(gameplay, "Speedometer", BottomRight, -Margin, Margin, 168, 110, Jade);
            Label(speedPanel, "Caption", "车速", 16, 16, 11, 136, 23, Mist);
            speedText = Label(speedPanel, "Speed", "0", 40, 16, 32, 81, 52, Ivory, TextAnchor.MiddleRight, bold: true);
            Label(speedPanel, "Unit", "公里/时", 15, 103, 51, 57, 28, Mist);
            speedFill = Meter(speedPanel, 16, 94, 136, Jade);

            hintPanel = Card(gameplay, "InteractionHint", Bottom, 0, 64, 160, 56, Jade);
            hintKey = Keycap(hintPanel, "E", 12, 12, 32);
            hintText = Label(hintPanel, "Action", "", 19, 56, 4, 88, 48, Ivory);
            hintPanel.gameObject.SetActive(false);

            var toast = Card(gameplay, "Toast", Vector2.zero, Margin, Margin, 384, 112, Amber);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            toastTitle = Label(toast, "Title", "", 19, 16, 10, 352, 28, Amber, bold: true);
            toastBody = Label(toast, "Body", "", 17, 16, 42, 352, 59, Ivory, TextAnchor.UpperLeft);
            toast.gameObject.SetActive(false);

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

        private void BuildMap(RectTransform parent)
        {
            const float inset = 12f, mapTop = 42f, footerHeight = 52f;
            Vector2 size = CampusHudMap.Size;
            var panel = Card(parent, "Minimap", TopRight, -Margin, -Margin,
                size.x + 2f * inset, mapTop + size.y + footerHeight, Jade);
            Label(panel, "Title", "校园地图", 19, inset, 8, 164, 28, Ivory, bold: true);
            Label(panel, "North", "↑ 北", 16, size.x + inset - 56f, 8, 56, 28, Mist, TextAnchor.MiddleRight);

            var map = Top(panel, "CampusMap", inset, mapTop, size.x, size.y);
            var mapImage = map.gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget = false;
            mapTexture = CampusHudMap.Draw();
            mapImage.texture = mapTexture;
            map.gameObject.AddComponent<RectMask2D>();

            var captions = new List<Rect>(4);
            LandmarkLabel("Lake", CampusLayout.LakeName, CampusHudMap.Project(CampusLayout.Lake), new Vector2(-38f, -3f));
            LandmarkLabel("Gate", "北门", CampusHudMap.Project(CampusSitePlan.Gate), new Vector2(20f, 10f));
            LandmarkLabel("Canteen", "食堂", CampusHudMap.Project(CampusLayout.Building("west-cafe").Position), new Vector2(-20f, 3f));
            LandmarkLabel("Library", "图书馆", CampusHudMap.Project(CampusLayout.Building("library").Position), new Vector2(-22f, 1f));
            LandmarkLabel("Plaza", "东风广场", CampusHudMap.Project(CampusPlaza.Center), new Vector2(0, 16f));
            Vector2[] fields = CampusSitePlan.SportFields;
            LandmarkLabel("SportFields", "运动场", CampusHudMap.Project((fields[0] + fields[1]) * .5f), new Vector2(0, 17f));

            goalMarker = Diamond(map, Center, 0, 0);
            playerMarker = Arrow(map, Center, 0, 0);

            float legendY = mapTop + size.y + 6f;
            Arrow(panel, TopLeft, 20, -(legendY + 12f)).localScale = Vector3.one * 0.75f;
            Label(panel, "PlayerLegend", "当前位置", 15, 33, legendY, 104, 24, Mist);
            Diamond(panel, TopLeft, 156, -(legendY + 12f)).localScale = Vector3.one * 0.75f;
            Label(panel, "GoalLegend", "目标", 15, 169, legendY, 88, 24, Mist);
            Label(panel, "MapAttribution", "© OpenStreetMap contributors", 12, inset, legendY + 22f,
                size.x, 18, Mist);

            void LandmarkLabel(string name, string text, Vector2 anchor, Vector2 preferredOffset)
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
                    var caption = Label(map, name, text, fontSize, bounds.x, bounds.y, width, height, Mist, TextAnchor.MiddleCenter);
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
            string action = HintAction(hint);
            hintPanel.gameObject.SetActive(action.Length > 0);
            if (action.Length == 0)
                return;

            bool keyboardAction = hint.TrimStart().StartsWith("E ", StringComparison.Ordinal);
            hintKey.gameObject.SetActive(keyboardAction);
            float textLeft = keyboardAction ? 56f : 16f;
            hintText.text = action;
            float width = Mathf.Clamp(Mathf.Ceil(hintText.preferredWidth) + textLeft + 16f, 152f, 440f);
            hintPanel.sizeDelta = new Vector2(width, 56);
            hintText.rectTransform.anchoredPosition = new Vector2(textLeft, hintText.rectTransform.anchoredPosition.y);
            hintText.rectTransform.sizeDelta = new Vector2(width - textLeft - 16f, 48f);
        }

        private static string HintAction(string hint)
        {
            if (string.IsNullOrWhiteSpace(hint))
                return string.Empty;

            hint = hint.Trim();
            if (hint == "E" || hint == "e")
                return "互动";
            if (hint.Length > 1 && (hint[0] == 'E' || hint[0] == 'e') && (char.IsWhiteSpace(hint[1]) || "·:：—-".Contains(hint[1])))
                hint = hint.Substring(1).Trim().TrimStart('·', ':', '：', '—', '-').TrimStart();
            // CampusPlayer passes the vehicle prompts through as English control-layer strings.
            if (hint == "Exit shuttle")
                return "下车";
            if (hint.StartsWith("Drive ", StringComparison.Ordinal))
                return "驾驶 " + hint.Substring(6);
            return hint;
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

        private static void SetMeter(RectTransform fill, float fraction) =>
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);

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

