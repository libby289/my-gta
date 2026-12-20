using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace FeicuiCampus
{
    // One overlay per configured player. Read the same fighter used for interaction,
    // including a replacement if the original jet is destroyed.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))]
    [RequireComponent(typeof(CanvasGroup))]
    [DefaultExecutionOrder(150)] // Project the marker after the player's camera has moved.
    public sealed class CampusFighterHud : MonoBehaviour
    {
        private enum Mode { Hidden, Approach, Flight }
        private const float MarkerRange = 32f;
        private static readonly Color32 Panel = new(8, 18, 30, 224);
        private static readonly Color32 Edge = new(104, 151, 173, 190);
        private static readonly Color32 Cyan = new(116, 228, 255, 255);
        private static readonly Color32 Jade = new(111, 226, 184, 255);
        private static readonly Color32 Amber = new(255, 194, 112, 255);
        private static readonly Color32 Ivory = new(245, 247, 244, 255);
        private static readonly Color32 Mist = new(180, 201, 211, 255);
        private static readonly Color32 KeyFill = new(34, 55, 70, 245);
        private static readonly string[] ChineseFonts =
        {
            "Microsoft YaHei", "Microsoft YaHei UI", "微软雅黑", "PingFang SC",
            "Noto Sans CJK SC", "Source Han Sans SC", "DengXian", "SimHei", "SimSun"
        };

        private CampusPlayer _player;
        private Canvas _canvas;
        private Font _font, _osFont;
        private RectTransform _root, _marker, _flight, _speedFill, _cooldownFill, _boostBadge;
        private Text _distanceText, _approachText, _speedText, _altitudeText, _cooldownText, _flightModeText, _ammoText;
        private Mode _mode;
        private int _meters = -1, _speed = -1, _altitude = -1, _tenths = -1, _cooldownAmmo = -1;
        private string _ammo = "";
        private float _nextReadout;

        internal static CampusFighterHud Create(CampusPlayer player)
        {
            // AddComponent invokes Awake immediately. Supply a UI transform and all
            // dependencies first, just like CampusHud; Unity's missing objects aren't CLR nulls.
            var host = new GameObject("Campus Fighter HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(CanvasGroup));
            var hud = host.AddComponent<CampusFighterHud>();
            hud._player = player;
            return hud;
        }

        private void Awake()
        {
            if (!TryGetComponent(out _canvas) || !TryGetComponent(out _root) ||
                !TryGetComponent(out CanvasScaler scaler) || !TryGetComponent(out CanvasGroup group))
            {
                enabled = false;
                return;
            }

            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 120;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            group.interactable = false;
            group.blocksRaycasts = false;

            _osFont = Font.CreateDynamicFontFromOSFont(ChineseFonts, 22);
            _font = _osFont ? _osFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildMarker(_root);
            _flight = Stretch(_root, "Flight");
            BuildReticle(_flight);
            BuildTelemetry(_flight);
            BuildControls(_flight);
            _canvas.enabled = false;
        }

        private void LateUpdate()
        {
            var jet = _player ? _player.Fighter : null;
            if (!jet || !jet.isActiveAndEnabled || !_player.isActiveAndEnabled || !_player.ControlsEnabled ||
                _player.CombatHealth.IsDown)
            {
                SetMode(Mode.Hidden);
                return;
            }
            if (_player.IsFlying)
            {
                SetMode(Mode.Flight);
                if (Time.unscaledTime >= _nextReadout)
                {
                    _nextReadout = Time.unscaledTime + .05f;
                    UpdateFlight(jet);
                }
                return;
            }

            if (!jet.IsOccupied && !_player.IsMounted && !_player.IsSwimming && jet.Seat && _player.ViewCamera)
            {
                Vector3 seat = jet.Seat.position;
                Vector3 player = _player.transform.position;
                float distanceSq = (seat - player).sqrMagnitude;
                if (distanceSq <= MarkerRange * MarkerRange)
                {
                    SetMode(Mode.Approach);
                    UpdateMarker(seat, player, Mathf.RoundToInt(Mathf.Sqrt(distanceSq)));
                    return;
                }
            }
            SetMode(Mode.Hidden);
        }

        private void SetMode(Mode mode)
        {
            if (_mode == mode) return;
            _mode = mode;
            _canvas.enabled = mode != Mode.Hidden;
            _marker.gameObject.SetActive(mode == Mode.Approach);
            _flight.gameObject.SetActive(mode == Mode.Flight);
            _nextReadout = 0f;
        }

        private void BuildMarker(RectTransform parent)
        {
            _marker = Card(parent, "Fighter location", new Vector2(.5f, 0), 0, 0, 192, 58, Jade);
            _distanceText = Label(_marker, "Distance", "", 19, 4, 4, 184, 27, Jade, TextAnchor.MiddleCenter, true);
            _approachText = Label(_marker, "Approach", "", 15, 4, 29, 184, 24, Ivory, TextAnchor.MiddleCenter);
            Block(_marker, "Pointer", 95, 58, 2, 14, Jade);
        }

        private void UpdateMarker(Vector3 seat, Vector3 player, int meters)
        {
            Vector3 view = _player.ViewCamera.WorldToViewportPoint(seat);
            bool behind = view.z <= 0f;
            float side = behind ? (view.x < .5f ? 1f : -1f) : view.x - .5f;
            Rect rect = _root.rect;
            // Leave the main HUD's left objectives, right minimap and bottom key guide clear.
            float x = Mathf.Clamp(side * rect.width, 520f - rect.width * .5f, rect.width * .5f - 424f);
            float y = Mathf.Clamp((behind ? .5f : view.y) * rect.height + 44f, 402f, rect.height - 86f);
            var position = new Vector2(Mathf.Round(x), Mathf.Round(y));
            if (_marker.anchoredPosition != position) _marker.anchoredPosition = position;

            if (meters != _meters)
            {
                _meters = meters;
                _distanceText.text = $"战斗机  ·  {meters} 米";
            }
            // The existing interaction bar owns the E prompt, including reach, sight and NPC priority.
            var gate = CampusSitePlan.MainNorthGate;
            bool entering = meters > 7 && player.z > gate.Position.z - 2f && seat.z < gate.Position.z &&
                seat.x < gate.Position.x - gate.ClearWidth * .5f && (seat - gate.Position).sqrMagnitude < 40f * 40f;
            string hint = entering ? "穿过北门后右转" : "靠近机翼登机";
            if (behind || Mathf.Abs(side) > .5f) hint = side > 0 ? "向右看" : "向左看";
            if (_approachText.text != hint) _approachText.text = hint;
        }

        private static void BuildReticle(RectTransform parent)
        {
            var reticle = Place(parent, "Flight reticle", new Vector2(.5f, .5f), 0, 0, 92, 92);
            Color accent = new Color32(180, 241, 255, 235);
            Block(reticle, "TopLeft", 0, 0, 18, 3, accent);
            Block(reticle, "TopLeftV", 0, 0, 3, 18, accent);
            Block(reticle, "TopRight", 74, 0, 18, 3, accent);
            Block(reticle, "TopRightV", 89, 0, 3, 18, accent);
            Block(reticle, "BottomLeft", 0, 89, 18, 3, accent);
            Block(reticle, "BottomLeftV", 0, 74, 3, 18, accent);
            Block(reticle, "BottomRight", 74, 89, 18, 3, accent);
            Block(reticle, "BottomRightV", 89, 74, 3, 18, accent);
            Block(reticle, "CenterDot", 44, 44, 4, 4, Jade);
        }

        private void BuildTelemetry(RectTransform parent)
        {
            var panel = Card(parent, "Flight telemetry", Vector2.one, -332, -28, 366, 236, Cyan);
            Label(panel, "Airframe", "FEICUI FALCON  /  FLIGHT SYSTEM", 14,
                18, 10, 330, 22, Cyan, TextAnchor.MiddleLeft, true);
            _flightModeText = Label(panel, "Mode", "FLIGHT  ·  READY", 13, 18, 35, 330, 20,
                Mist, TextAnchor.MiddleLeft);

            Metric(panel, "SPEED", "KM/H", 18, 70, out _speedText);
            Metric(panel, "ALTITUDE", "M", 190, 70, out _altitudeText);
            Metric(panel, "AMMO", "LOAD", 18, 121, out _ammoText); // Shows the selected round: 炮弹 / 核弹.
            Metric(panel, "COOLDOWN", "SEC", 190, 121, out _cooldownText);

            var speedTrack = Block(panel, "SpeedTrack", 18, 183, 330, 4, KeyFill);
            _speedFill = Stretch(speedTrack, "SpeedFill");
            Paint(_speedFill, Cyan);

            var coolTrack = Block(panel, "CooldownTrack", 18, 205, 330, 3, KeyFill);
            _cooldownFill = Stretch(coolTrack, "CooldownFill");
            Paint(_cooldownFill, Jade);

            _boostBadge = Card(panel, "Boost", Vector2.one, -16, -32, 70, 24, Amber);
            Label(_boostBadge, "BoostText", "BOOST", 11, 0, 0, 70, 24, Amber,
                TextAnchor.MiddleCenter, true);
            _boostBadge.gameObject.SetActive(false);
        }

        private void BuildControls(RectTransform parent)
        {
            var panel = Card(parent, "Flight controls", new Vector2(.5f, 0), 0, 28, 420, 239, Jade);
            Label(panel, "Title", "飞行控制", 18, 18, 10, 160, 26, Ivory, bold: true);
            Label(panel, "Takeoff", "地面 W 加速到速 + 空格起飞", 15, 182, 12, 218, 22, Jade, TextAnchor.MiddleRight);
            Block(panel, "Divider", 18, 43, 384, 1, Edge);

            Keycap(panel, "W", "油门 / 前进", 18, 58, 82, 26);
            Keycap(panel, "S", "刹车倒车 / 空中减速", 222, 58, 82, 26);
            Keycap(panel, "A / D", "地面转向 / 空中转向", 18, 93, 82, 26);
            Keycap(panel, "空格", "抬头 / 起飞", 222, 93, 82, 26);
            Keycap(panel, "Ctrl", "低头俯冲", 18, 128, 82, 26);
            Keycap(panel, "Shift", "加力", 222, 128, 82, 26);
            Keycap(panel, "B / 左键", "开火投弹", 18, 163, 82, 26);
            Keycap(panel, "Q", "切换弹药", 222, 163, 82, 26);
            Keycap(panel, "E", "离机", 18, 198, 82, 26);
            Keycap(panel, "V", "切换视角", 222, 198, 82, 26);
        }

        private void Metric(RectTransform parent, string caption, string unit, float x, float y, out Text value)
        {
            Label(parent, caption, caption, 11, x, y, 94, 18, Mist, TextAnchor.MiddleLeft, true);
            value = Label(parent, caption + "Value", "0", 27, x, y + 14, 106, 28, Ivory,
                TextAnchor.MiddleLeft, true);
            Label(parent, caption + "Unit", unit, 10, x + 107, y + 20, 48, 17, Mist,
                TextAnchor.MiddleLeft, true);
        }

        private void UpdateFlight(CampusFighterJet jet)
        {
            bool boosting = jet.Boosting;
            bool nuke = jet.Ammo == CampusFighterJet.AmmoMode.Nuke;
            bool boostChanged = _boostBadge.gameObject.activeSelf != boosting;
            if (boostChanged) _boostBadge.gameObject.SetActive(boosting);
            string mode = (jet.Grounded ? "GROUND  ·  TAXI" :
                boosting ? "FLIGHT  ·  AFTERBURNER" : "FLIGHT  ·  READY") + (nuke ? "  ·  核弹" : "");
            if (_flightModeText.text != mode)
            {
                _flightModeText.text = mode;
                _flightModeText.color = jet.Grounded ? Jade : boosting || nuke ? Amber : Mist;
                boostChanged = true; // refresh the speed bar on a mode change too
            }

            string ammo = jet.AmmoDisplayName;
            if (_ammo != ammo)
            {
                _ammo = ammo;
                _ammoText.text = ammo;
                _ammoText.color = nuke ? Amber : Ivory;
            }

            int speed = Mathf.RoundToInt(jet.SpeedKph);
            if (_speed != speed || boostChanged)
            {
                _speed = speed;
                _speedText.text = speed.ToString("000", CultureInfo.InvariantCulture);
                _speedFill.anchorMax = new Vector2(Mathf.Clamp01(jet.SpeedKph / jet.MaxSpeedKph), 1f);
            }
            int altitude = Mathf.RoundToInt(Mathf.Max(0f, jet.transform.position.y));
            if (_altitude != altitude)
            {
                _altitude = altitude;
                _altitudeText.text = altitude.ToString("000", CultureInfo.InvariantCulture);
            }

            // The cooldown readout follows the selected round (shell .62 s, nuke 4 s).
            float remaining = jet.BombCooldownRemaining;
            int ammoIndex = (int)jet.Ammo;
            int tenths = remaining > 0f ? Mathf.Max(1, Mathf.RoundToInt(remaining * 10f)) : 0;
            if (_tenths != tenths || _cooldownAmmo != ammoIndex)
            {
                _tenths = tenths;
                _cooldownAmmo = ammoIndex;
                _cooldownText.text = tenths == 0 ? "READY" : (tenths * .1f).ToString("0.0", CultureInfo.InvariantCulture);
                _cooldownFill.anchorMax = new Vector2(Mathf.Clamp01(1f - remaining / jet.CurrentCooldownSeconds), 1f);
                _cooldownFill.GetComponent<UnityEngine.UI.Image>().color = nuke ? Amber : Jade;
            }
        }

        private Text Label(RectTransform parent, string name, string text, int size, float x, float y,
            float width, float height, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Top(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
            label.font = _font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.color = color;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private static RectTransform Card(RectTransform parent, string name, Vector2 anchor, float x, float y,
            float width, float height, Color accent)
        {
            var card = Paint(Place(parent, name, anchor, x, y, width, height), Panel);
            var topEdge = Stretch(card, "TopEdge");
            topEdge.anchorMin = new Vector2(0, 1);
            topEdge.anchorMax = Vector2.one;
            topEdge.offsetMin = new Vector2(0, -2);
            topEdge.offsetMax = Vector2.zero;
            Paint(topEdge, Edge);
            Block(card, "Accent", 0, 0, 52, 2, accent);
            return card;
        }

        private RectTransform Keycap(RectTransform parent, string key, string action,
            float x, float y, float keyWidth, float height)
        {
            var cap = Block(parent, "Key " + key, x, y, keyWidth, height, KeyFill);
            Block(cap, "KeyEdge", 0, height - 2, keyWidth, 2, Cyan);
            Label(cap, "Glyph", key, 12, 0, 0, keyWidth, height, Ivory, TextAnchor.MiddleCenter, true);
            Label(parent, "Action " + key, action, 13, x + keyWidth + 8, y, 112, height, Ivory);
            return cap;
        }

        private static RectTransform Block(Transform parent, string name, float x, float y, float width, float height,
            Color color)
        {
            return Paint(Top(parent, name, x, y, width, height), color);
        }

        private static RectTransform Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Top(Transform parent, string name, float x, float y, float width, float height)
        {
            return Place(parent, name, new Vector2(0, 1), x, -y, width, height);
        }

        private static RectTransform Place(Transform parent, string name, Vector2 anchor, float x, float y,
            float width, float height)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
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

        private void OnDestroy()
        {
            if (_osFont)
                Destroy(_osFont);
        }
    }
}
