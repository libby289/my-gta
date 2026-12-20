using System;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace FeicuiCampus
{
    /// <summary>
    /// Runtime flight HUD for the fictional Feicui Falcon.
    ///
    /// The HUD is deliberately self-contained: it creates its own uGUI canvas and
    /// discovers a compatible fighter component by name/capability at runtime. It
    /// therefore does not add a compile-time dependency on CampusFighterJet or on
    /// a particular bomb implementation while the aircraft systems are still being
    /// integrated by the gameplay layer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusFighterHud : MonoBehaviour
    {
        private const float ReferenceWidth = 1600f;
        private const float ReferenceHeight = 900f;
        private const float ScanInterval = .45f;
        private const float PlayerScanInterval = 1.2f;
        private const float BoardingRange = 8.5f;
        private const float DefaultBombCooldown = .65f;
        private const float DefaultMaxSpeedKph = 666f;

        private static readonly Color32 Panel = new(8, 18, 30, 224);
        private static readonly Color32 PanelSoft = new(8, 18, 30, 184);
        private static readonly Color32 Edge = new(104, 151, 173, 190);
        private static readonly Color32 Cyan = new(116, 228, 255, 255);
        private static readonly Color32 Jade = new(111, 226, 184, 255);
        private static readonly Color32 Amber = new(255, 194, 112, 255);
        private static readonly Color32 Red = new(255, 112, 104, 255);
        private static readonly Color32 Ivory = new(245, 247, 244, 255);
        private static readonly Color32 Mist = new(180, 201, 211, 255);
        private static readonly Color32 KeyFill = new(34, 55, 70, 245);
        private static readonly string[] ChineseFonts =
        {
            "Microsoft YaHei", "Microsoft YaHei UI", "微软雅黑", "PingFang SC",
            "Noto Sans CJK SC", "Source Han Sans SC", "DengXian", "SimHei", "SimSun"
        };

        private static readonly BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private CanvasGroup _group;
        private Font _font;
        private Font _osFont;
        private RectTransform _root;
        private RectTransform _reticle;
        private RectTransform _statusPanel;
        private RectTransform _speedFill;
        private RectTransform _cooldownFill;
        private RectTransform _boostBadge;
        private Text _statusText;
        private Text _statusSubtext;
        private Text _speedText;
        private Text _altitudeText;
        private Text _bombText;
        private Text _cooldownText;
        private Text _flightModeText;
        private Text _airframeText;
        private Text _hintText;

        private Component _fighter;
        private Component _player;
        private float _nextScan;
        private float _nextPlayerScan;
        private float _targetAlpha;
        private float _localBombReadyAt;
        private bool _ownsFont;

        private struct FighterTelemetry
        {
            public bool Valid;
            public bool PlayerInside;
            public bool Nearby;
            public bool Occupied;
            public bool OccupiedByOther;
            public bool Boosting;
            public float SpeedKph;
            public float MaxSpeedKph;
            public float Altitude;
            public float Cooldown;
            public int BombsRemaining;
            public Transform Transform;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindExistingHud() != null)
                return;

            var host = new GameObject("Campus Fighter HUD");
            host.AddComponent<CampusFighterHud>();
        }

        private static CampusFighterHud FindExistingHud()
        {
            try
            {
                return UnityEngine.Object.FindAnyObjectByType<CampusFighterHud>(FindObjectsInactive.Include);
            }
            catch
            {
                return null;
            }
        }

        private void Awake()
        {
            BuildCanvas();
            ScanWorld(true);
            SetVisible(false, immediate: true);
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextScan)
                ScanWorld(false);

            var telemetry = ReadTelemetry();
            bool visible = telemetry.Valid && (telemetry.PlayerInside || telemetry.Nearby);
            SetVisible(visible, immediate: false);
            UpdateView(telemetry);
        }

        private void BuildCanvas()
        {
            _canvas = GetComponent<Canvas>() ?? gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = 120;
            _canvas.pixelPerfect = false;

            _scaler = GetComponent<CanvasScaler>() ?? gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = .5f;
            _scaler.referencePixelsPerUnit = 100f;

            _group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _group.ignoreParentGroups = true;

            _root = (RectTransform)transform;
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;

            _osFont = Font.CreateDynamicFontFromOSFont(ChineseFonts, 22);
            _font = _osFont != null ? _osFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _ownsFont = _osFont != null;

            BuildReticle(_root);
            BuildStatus(_root);
            BuildTelemetry(_root);
            BuildControls(_root);
        }

        private void BuildReticle(RectTransform parent)
        {
            _reticle = Place(parent, "Flight reticle", new Vector2(.5f, .5f), 0, 0, 92, 92,
                new Vector2(.5f, .5f));
            _reticle.gameObject.SetActive(false);

            // Four corner brackets keep the center readable over the campus without
            // becoming a large opaque crosshair.
            Color accent = new Color32(180, 241, 255, 235);
            Block(_reticle, "TopLeft", -46, -46, 18, 3, accent);
            Block(_reticle, "TopLeftV", -46, -46, 3, 18, accent);
            Block(_reticle, "TopRight", 28, -46, 18, 3, accent);
            Block(_reticle, "TopRightV", 43, -46, 3, 18, accent);
            Block(_reticle, "BottomLeft", -46, 43, 18, 3, accent);
            Block(_reticle, "BottomLeftV", -46, 28, 3, 18, accent);
            Block(_reticle, "BottomRight", 28, 43, 18, 3, accent);
            Block(_reticle, "BottomRightV", 43, 28, 3, 18, accent);
            Block(_reticle, "CenterDot", -2, -2, 4, 4, Jade);
        }

        private void BuildStatus(RectTransform parent)
        {
            _statusPanel = Card(parent, "Boarding status", new Vector2(.5f, 0), 0, 74, 330, 76, Jade);
            _statusText = Label(_statusPanel, "Action", "E  ·  登机", 25, 18, 8, 294, 34,
                Ivory, TextAnchor.MiddleCenter, true);
            _statusSubtext = Label(_statusPanel, "Subtext", "战斗机待命", 14, 18, 43, 294, 22,
                Mist, TextAnchor.MiddleCenter);
        }

        private void BuildTelemetry(RectTransform parent)
        {
            var panel = Card(parent, "Flight telemetry", new Vector2(1, 1), -28, -28, 366, 236, Cyan);
            _airframeText = Label(panel, "Airframe", "FEICUI FALCON  /  FLIGHT SYSTEM", 14,
                18, 10, 330, 22, Cyan, TextAnchor.MiddleLeft, true);
            _flightModeText = Label(panel, "Mode", "AIRBORNE  ·  READY", 13, 18, 35, 330, 20,
                Mist, TextAnchor.MiddleLeft);

            Metric(panel, "SPEED", "KM/H", 18, 70, out _speedText);
            Metric(panel, "ALTITUDE", "M", 190, 70, out _altitudeText);
            Metric(panel, "BOMBS", "LOAD", 18, 121, out _bombText);
            Metric(panel, "COOLDOWN", "SEC", 190, 121, out _cooldownText);

            var speedTrack = Block(panel, "SpeedTrack", 18, 183, 330, 4, KeyFill);
            _speedFill = Stretch(speedTrack, "SpeedFill");
            Paint(_speedFill, Cyan);

            var coolTrack = Block(panel, "CooldownTrack", 18, 205, 330, 3, KeyFill);
            _cooldownFill = Stretch(coolTrack, "CooldownFill");
            Paint(_cooldownFill, Jade);

            _boostBadge = Card(panel, "Boost", new Vector2(1, 0), -88, 39, 70, 24, Amber);
            Label(_boostBadge, "BoostText", "BOOST", 11, 0, 0, 70, 24, Panel,
                TextAnchor.MiddleCenter, true);
            _boostBadge.gameObject.SetActive(false);
        }

        private void BuildControls(RectTransform parent)
        {
            var panel = Card(parent, "Flight controls", new Vector2(0, 0), 28, 28, 420, 204, Jade);
            Label(panel, "Title", "飞行控制", 18, 18, 10, 160, 26, Ivory, bold: true);
            Label(panel, "Subtitle", "虚构载具 · 空中作战", 13, 194, 12, 206, 22, Mist,
                TextAnchor.MiddleRight);
            Block(panel, "Divider", 18, 43, 384, 1, Edge);

            Keycap(panel, "W / S", "俯仰 / 油门", 18, 58, 82, 26);
            Keycap(panel, "A / D", "滚转 / 转向", 222, 58, 82, 26);
            Keycap(panel, "Space", "上升", 18, 93, 82, 26);
            Keycap(panel, "Ctrl", "下降", 222, 93, 82, 26);
            Keycap(panel, "Shift", "加力", 18, 128, 82, 26);
            Keycap(panel, "B", "投放炸弹", 222, 128, 82, 26);
            Keycap(panel, "E", "登机 / 离机", 18, 163, 82, 26);
            _hintText = Label(panel, "Hint", "按 B 投放 · 仅限游戏内虚构效果", 12, 112, 163, 272, 26,
                Amber, TextAnchor.MiddleLeft);
        }

        private void Metric(RectTransform parent, string caption, string unit, float x, float y, out Text value)
        {
            Label(parent, caption, caption, 11, x, y, 94, 18, Mist, TextAnchor.MiddleLeft, true);
            value = Label(parent, caption + "Value", "0", 27, x, y + 14, 106, 28, Ivory,
                TextAnchor.MiddleLeft, true);
            Label(parent, caption + "Unit", unit, 10, x + 107, y + 20, 48, 17, Mist,
                TextAnchor.MiddleLeft, true);
        }

        private void UpdateView(FighterTelemetry telemetry)
        {
            if (!telemetry.Valid)
                return;

            bool inFlight = telemetry.PlayerInside;
            bool canBoard = telemetry.Nearby && !telemetry.Occupied;
            _statusPanel.gameObject.SetActive(inFlight || canBoard);
            _reticle.gameObject.SetActive(inFlight);

            if (inFlight)
            {
                _statusText.text = "E  ·  离机";
                _statusText.color = Ivory;
                _statusSubtext.text = telemetry.Boosting ? "加力推进 · 保持高度" : "飞行中 · 可随时投弹";
                _statusSubtext.color = telemetry.Boosting ? Amber : Mist;
                _flightModeText.text = telemetry.Boosting ? "AIRBORNE  ·  AFTERBURNER" : "AIRBORNE  ·  READY";
                _flightModeText.color = telemetry.Boosting ? Amber : Mist;
            }
            else if (canBoard)
            {
                _statusText.text = "E  ·  登机";
                _statusText.color = Jade;
                _statusSubtext.text = "靠近战斗机后按 E 登机";
                _statusSubtext.color = Mist;
                _flightModeText.text = "ON GROUND  ·  STANDBY";
                _flightModeText.color = Mist;
            }

            float maxSpeed = Mathf.Max(1f, telemetry.MaxSpeedKph);
            _speedText.text = Mathf.RoundToInt(Mathf.Max(0f, telemetry.SpeedKph))
                .ToString("000", CultureInfo.InvariantCulture);
            _altitudeText.text = Mathf.RoundToInt(Mathf.Max(0f, telemetry.Altitude))
                .ToString("000", CultureInfo.InvariantCulture);
            _bombText.text = telemetry.BombsRemaining >= 0
                ? telemetry.BombsRemaining.ToString("00", CultureInfo.InvariantCulture)
                : "∞";
            _cooldownText.text = telemetry.Cooldown > .02f
                ? telemetry.Cooldown.ToString("0.0", CultureInfo.InvariantCulture)
                : "READY";
            _speedFill.anchorMax = new Vector2(Mathf.Clamp01(telemetry.SpeedKph / maxSpeed), 1f);
            _cooldownFill.anchorMax = new Vector2(
                telemetry.Cooldown <= 0f ? 1f : Mathf.Clamp01(1f - telemetry.Cooldown / DefaultBombCooldown), 1f);
            _boostBadge.gameObject.SetActive(inFlight && telemetry.Boosting);
            _airframeText.color = inFlight ? Cyan : Mist;
            _hintText.color = telemetry.BombsRemaining == 0 ? Red : Amber;
            if (telemetry.BombsRemaining == 0)
                _hintText.text = "弹药耗尽 · 等待重新装载";
            else
                _hintText.text = "按 B 投放 · 仅限游戏内虚构效果";
        }

        private FighterTelemetry ReadTelemetry()
        {
            var result = new FighterTelemetry();
            if (!_fighter)
                return result;

            Transform fighterTransform = _fighter.transform;
            result.Transform = fighterTransform;
            result.Valid = true;

            bool occupied = ReadBool(_fighter, false, "IsOccupied", "Occupied", "IsPiloting", "IsPlayerInside",
                "PlayerInside", "HasPilot", "IsControlled");
            object pilot = ReadValue(_fighter, "Pilot", "CurrentPilot", "Occupant", "Player");
            if (!occupied && pilot != null)
                occupied = true;

            Transform playerTransform = GetPlayerTransform();
            bool playerInside = false;
            if (playerTransform != null)
            {
                playerInside = playerTransform == fighterTransform || playerTransform.IsChildOf(fighterTransform);
                if (!playerInside && IsSameObject(pilot, _player))
                    playerInside = true;
            }

            result.Occupied = occupied;
            result.PlayerInside = playerInside || (playerTransform == null && occupied);
            result.OccupiedByOther = occupied && !result.PlayerInside && playerTransform != null;

            if (playerTransform != null)
            {
                float distance = Vector3.Distance(playerTransform.position, fighterTransform.position);
                result.Nearby = distance <= BoardingRange;
            }

            result.SpeedKph = ReadFloat(_fighter, -1f, "SpeedKph", "CurrentSpeedKph", "VelocityKph");
            if (result.SpeedKph < 0f)
            {
                float mps = ReadFloat(_fighter, -1f, "SpeedMps", "CurrentSpeed", "VelocityMps");
                result.SpeedKph = mps >= 0f ? mps * 3.6f : ReadBodySpeed(_fighter) * 3.6f;
            }
            result.SpeedKph = Mathf.Max(0f, result.SpeedKph);
            result.MaxSpeedKph = ReadFloat(_fighter, DefaultMaxSpeedKph, "MaxSpeedKph", "TopSpeedKph",
                "MaximumSpeedKph");
            result.Altitude = fighterTransform.position.y;
            result.Boosting = ReadBool(_fighter, false, "Boosting", "Afterburner", "IsBoosting");
            result.Cooldown = ReadCooldown(_fighter);
            result.BombsRemaining = ReadBombCount(_fighter);
            return result;
        }

        private void ScanWorld(bool immediate)
        {
            if (!immediate && Time.unscaledTime < _nextScan)
                return;
            _nextScan = Time.unscaledTime + ScanInterval;

            if (Time.unscaledTime >= _nextPlayerScan || !_player)
            {
                _nextPlayerScan = Time.unscaledTime + PlayerScanInterval;
                _player = FindPlayer();
            }

            Component selected = null;
            int selectedScore = int.MinValue;
            Vector3 playerPosition = _player ? _player.transform.position : Vector3.zero;
            MonoBehaviour[] behaviours;
            try
            {
                behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            }
            catch
            {
                behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
            }

            foreach (MonoBehaviour candidate in behaviours)
            {
                if (!candidate || candidate == this || !IsSceneObject(candidate))
                    continue;
                int score = FighterScore(candidate);
                if (score <= 0)
                    continue;

                if (_player)
                    score -= Mathf.RoundToInt(Vector3.Distance(candidate.transform.position, playerPosition) * 2f);
                if (score > selectedScore)
                {
                    selected = candidate;
                    selectedScore = score;
                }
            }

            if (selected != _fighter)
            {
                _fighter = selected;
            }
        }

        private static Component FindPlayer()
        {
            MonoBehaviour[] behaviours;
            try
            {
                behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            }
            catch
            {
                behaviours = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
            }

            foreach (MonoBehaviour candidate in behaviours)
            {
                if (!candidate || !IsSceneObject(candidate))
                    continue;
                string typeName = candidate.GetType().Name;
                if (string.Equals(typeName, "CampusPlayer", StringComparison.Ordinal) ||
                    typeName.EndsWith("CampusPlayer", StringComparison.Ordinal))
                    return candidate;
            }
            return null;
        }

        private Transform GetPlayerTransform()
        {
            if (!_player)
                return null;

            object tracked = ReadValue(_player, "TrackedTransform", "PlayerTransform", "TargetTransform");
            if (tracked is Transform transform)
                return transform;
            if (tracked is Component component)
                return component.transform;
            return _player.transform;
        }

        private static bool IsSceneObject(Component component)
        {
            if (!component || !component.gameObject)
                return false;
            return component.gameObject.scene.IsValid() && component.gameObject.hideFlags == HideFlags.None;
        }

        private static int FighterScore(Component candidate)
        {
            string typeName = candidate.GetType().Name;
            string objectName = candidate.gameObject.name;
            int score = 0;
            if (typeName.IndexOf("FighterJet", StringComparison.OrdinalIgnoreCase) >= 0) score += 1000;
            else if (typeName.IndexOf("Fighter", StringComparison.OrdinalIgnoreCase) >= 0) score += 300;
            if (typeName.IndexOf("Jet", StringComparison.OrdinalIgnoreCase) >= 0) score += 180;
            if (objectName.IndexOf("Fighter", StringComparison.OrdinalIgnoreCase) >= 0) score += 180;
            if (objectName.IndexOf("Falcon", StringComparison.OrdinalIgnoreCase) >= 0) score += 120;
            if (objectName.IndexOf("Jet", StringComparison.OrdinalIgnoreCase) >= 0) score += 100;
            if (HasMember(candidate, "DropBomb") || HasMember(candidate, "ReleaseBomb")) score += 260;
            if (HasMember(candidate, "SpeedKph") || HasMember(candidate, "SpeedMps")) score += 120;
            if (HasMember(candidate, "SetInput")) score += 70;
            if (HasMember(candidate, "IsOccupied") || HasMember(candidate, "Pilot")) score += 80;

            // Do not mistake an ordinary vehicle or this HUD for a fighter.
            bool flightName = typeName.IndexOf("fighter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              typeName.IndexOf("jet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              objectName.IndexOf("fighter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              objectName.IndexOf("falcon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              objectName.IndexOf("jet", StringComparison.OrdinalIgnoreCase) >= 0;
            bool flightApi = HasMember(candidate, "DropBomb") || HasMember(candidate, "ReleaseBomb") ||
                             HasMember(candidate, "SetInput") &&
                             (HasMember(candidate, "SpeedKph") || HasMember(candidate, "SpeedMps"));
            return flightName || flightApi ? score : 0;
        }

        private static float ReadBodySpeed(Component component)
        {
            var body = component ? component.GetComponent<Rigidbody>() : null;
            return body != null ? body.linearVelocity.magnitude : 0f;
        }

        private static float ReadCooldown(Component component)
        {
            float remaining = ReadFloat(component, -1f, "BombCooldownRemaining", "CooldownRemaining",
                "BombCooldownLeft", "CooldownLeft");
            if (remaining >= 0f)
                return Mathf.Max(0f, remaining);

            float readyAt = ReadFloat(component, -1f, "bombReadyAt", "BombReadyAt", "NextBombTime",
                "BombReadyTime");
            if (readyAt >= 0f)
                return Mathf.Max(0f, readyAt - Time.time);

            return 0f;
        }

        private static int ReadBombCount(Component component)
        {
            int count = ReadInt(component, int.MinValue, "BombsRemaining", "RemainingBombs", "BombCount",
                "Ammo", "BombAmmo", "RemainingAmmo");
            if (count != int.MinValue)
                return Mathf.Max(0, count);

            int capacity = ReadInt(component, int.MinValue, "BombCapacity", "MaxBombs", "MaxBombCount");
            int used = ReadInt(component, int.MinValue, "BombsUsed", "UsedBombs");
            if (capacity != int.MinValue && used != int.MinValue)
                return Mathf.Max(0, capacity - used);

            // The current aircraft API is cooldown-gated and intentionally has no
            // finite ammo counter. Use infinity rather than inventing a remaining
            // count; a future BombsRemaining property will be picked up automatically.
            return -1;
        }

        private static bool IsSameObject(object value, Component target)
        {
            if (value == null || !target)
                return false;
            if (value is GameObject gameObject)
                return gameObject == target.gameObject;
            if (value is Component component)
                return component.gameObject == target.gameObject;
            return false;
        }

        private static bool HasMember(Component component, string name)
        {
            if (!component)
                return false;
            return FindMember(component.GetType(), name) != null;
        }

        private static object ReadValue(Component component, params string[] names)
        {
            if (!component)
                return null;
            foreach (string name in names)
            {
                MemberInfo member = FindMember(component.GetType(), name);
                if (member == null)
                    continue;
                try
                {
                    if (member is PropertyInfo property && property.GetIndexParameters().Length == 0)
                        return property.GetValue(component, null);
                    if (member is FieldInfo field)
                        return field.GetValue(component);
                }
                catch
                {
                    // A third-party getter should never be able to break the HUD.
                }
            }
            return null;
        }

        private static MemberInfo FindMember(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                foreach (PropertyInfo property in current.GetProperties(InstanceFlags))
                {
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                        return property;
                }
                foreach (FieldInfo field in current.GetFields(InstanceFlags))
                {
                    if (string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase))
                        return field;
                }
            }
            return null;
        }

        private static bool ReadBool(Component component, bool fallback, params string[] names)
        {
            object value = ReadValue(component, names);
            if (value is bool boolean)
                return boolean;
            if (value is IConvertible convertible)
            {
                try { return convertible.ToDouble(CultureInfo.InvariantCulture) > .5; }
                catch { }
            }
            return fallback;
        }

        private static float ReadFloat(Component component, float fallback, params string[] names)
        {
            object value = ReadValue(component, names);
            if (value is IConvertible convertible)
            {
                try { return Convert.ToSingle(convertible, CultureInfo.InvariantCulture); }
                catch { }
            }
            return fallback;
        }

        private static int ReadInt(Component component, int fallback, params string[] names)
        {
            object value = ReadValue(component, names);
            if (value is IConvertible convertible)
            {
                try { return Convert.ToInt32(convertible, CultureInfo.InvariantCulture); }
                catch { }
            }
            return fallback;
        }

        private void SetVisible(bool visible, bool immediate)
        {
            _targetAlpha = visible ? 1f : 0f;
            if (immediate)
            {
                _group.alpha = _targetAlpha;
                return;
            }
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, Time.unscaledDeltaTime * 8f);
        }

        private static Text Label(RectTransform parent, string name, string text, int size, float x, float y,
            float width, float height, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Top(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
            label.font = parent.GetComponentInParent<CampusFighterHud>()?._font;
            if (label.font == null)
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

        private static RectTransform Keycap(RectTransform parent, string key, string action,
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
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Top(Transform parent, string name, float x, float y, float width, float height)
        {
            return Place(parent, name, new Vector2(0, 1), x, -y, width, height);
        }

        private static RectTransform Place(Transform parent, string name, Vector2 anchor, float x, float y,
            float width, float height, Vector2? pivot = null)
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

        private void OnDestroy()
        {
            if (_ownsFont && _osFont != null)
                Destroy(_osFont);
        }
    }
}