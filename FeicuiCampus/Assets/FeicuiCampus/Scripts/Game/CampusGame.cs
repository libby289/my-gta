using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    public sealed class CampusGame : MonoBehaviour
    {
        private const string SaveKey = "FeicuiCampus.v1.FestivalProgress";
        private const int Steps = 4;
        private const float TalkRange = 2.8f;
        private const float DoorRange = 4.5f;
        private const float DoorHalfWidth = .83f;
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private CampusVelaModel velaModel;
        private CampusPlayer _player;
        private CampusHud _hud;
        private CampusLighting _lighting;
        private CampusWeatherFeedback _weather;
        private CampusReflectionProbes _probes;
        private CampusSound _sound;
        private CampusMaterials _materials;
        private Transform _outside, _interiors;
        private CampusStreetlights _streetlights;
        private CampusDestructionManager _destruction;
        private bool _verifyLaunch;
        private Transform _beacon;
        private Transform _beaconCore;
        private CampusNpc _guide, _librarian, _host;
        private CampusMilkFrog _milkFrog;
        private readonly List<CampusNpc> _people = new List<CampusNpc>();
        private readonly Dictionary<string, CampusInterior> _rooms = new Dictionary<string, CampusInterior>();
        private CampusInterior _inside;
        private CampusBuilding _activeBuilding;
        private Vector3 _returnEntrance;
        private Quaternion _returnRotation;
        private Vector3 _lastFoot, _lastDoorSample;
        private float _footDistance;
        private float _uiNext;
#if UNITY_EDITOR
        [NonSerialized] private bool _previewInitialized;
#endif
        private bool _paused, _ending;
        private int _progress;
        private int _windowWidth, _windowHeight;

        public int CompletedObjectives => _progress;
        public int BuildingCount => CampusLayout.Buildings.Length + CampusCollegeDoor.All.Length;
        public int NpcCount => _people.Count + (_milkFrog ? 1 : 0);
        public string CurrentInterior => _inside != null ? _activeBuilding.Name : string.Empty;
        public int CurrentFloor => _inside != null ? _inside.FloorAt(_player.transform.position) : 0;
        public CampusPlayer Player => _player;

        private void Awake()
        {
            // A hidden verification player has no foreground window to advance the first frame.
            _verifyLaunch = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-feicui-verify") >= 0;
            if (_verifyLaunch) Application.runInBackground = true;
            Time.timeScale = 1;
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;
            _progress = Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, Steps);
            if (!sceneCamera) sceneCamera = Camera.main;
            if (!sceneCamera)
            {
                var cameraObject = CampusGeometry.Child(transform, "Third-person camera");
                cameraObject.tag = "MainCamera";
                sceneCamera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }
            _materials = new CampusMaterials();
            _lighting = new CampusLighting(transform, sceneCamera, _materials.Water, _materials.Lamp, _materials.InteriorPane);
            _weather = CampusWeatherFeedback.Create(transform, sceneCamera, _lighting);
            _outside = CampusEnvironment.Build(transform, _materials);
            CampusLakeReflection.Create(_outside, sceneCamera, _materials.Water);
            _streetlights = _outside.GetComponent<CampusStreetlights>();
            _interiors = CampusGeometry.Child(transform, "Building interiors").transform;
            PopulateExterior();
            var destructionHost = CampusGeometry.Child(transform, "Campus destruction manager");
            _destruction = destructionHost.AddComponent<CampusDestructionManager>();
            _destruction.ScanHierarchy(_outside);
            CampusSceneryBudget.Bind(_outside, sceneCamera);
            CampusMaterialVariation.Apply(_outside);
            _probes = CampusReflectionProbes.Create(transform);
            _lighting.PeriodChanged = period => _probes?.Refresh();
            _player = CampusGeometry.Child(transform, "Player · festival volunteer").AddComponent<CampusPlayer>();
            _player.transform.SetPositionAndRotation(CampusLayout.PlayerStart, CampusLayout.StartRotation);
            _player.Configure(sceneCamera);
            _milkFrog = CampusMilkFrog.Create(_outside, _player);
            CampusNpc.SetPlayer(_player);
            CampusNpc.SetCampusPeriod(_lighting.Period);
            _player.InteractPressed += Interact;
            _sound = new CampusSound(transform);
            _player.EnteredWater += _sound.Splash;
            _hud = CampusHud.Create(transform);
            _hud.SetControls(_player);
            CreateBeacon();
            _hud.Toast("翡翠湖漫游", _progress == Steps ? "校园节已经开始 · 自由漫游" : "校园节志愿者 · 前往目标标记处", 4.6f);
            _lastFoot = _lastDoorSample = CampusLayout.PlayerStart;
#if UNITY_EDITOR
            _previewInitialized = true;
#endif
            RefreshView();
        }

        private System.Collections.IEnumerator Start()
        {
            // Signal readiness after the first player, camera and HUD updates.
            yield return null;
            // Capture all reflection probes once the assembled campus is active. IndividualFaces
            // spreads the cubes over the following frames, so this never hitches a frame.
            _probes?.Refresh();
            if (_player && _player.Frog && _player.Frog.IsInitialized && _hud && sceneCamera && _outside)
                Debug.Log($"Feicui Campus ready {Application.version} | buildings={BuildingCount} | " +
                    $"exteriorNPCs={NpcCount} | graphics={(CampusRuntimeVisualQuality.High ? "high" : "balanced")}");
            // A hidden smoke launch may skip rendering. Only the route samples rendered frames.
            if (!_verifyLaunch) yield break;
            var jet = _player.Fighter;
            Debug.Log($"Campus verification | aircraft={(jet && jet.Seat && jet.Eye && jet.BombHardpoint)} " +
                $"| damage owners={_destruction.RegisteredCount()} | display={Screen.width}x{Screen.height}");
            if (!Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-feicui-route") >= 0)
                yield return CampusVerificationRoute.Run(_player, _outside, _destruction);
        }

        private void PopulateExterior()
        {
            var group = CampusGeometry.Child(_outside, "Campus residents").transform;
            Color C(string hex) => CampusMaterials.Paint(hex);
            Vector3 P(float x, float z) => CampusSitePlan.At(x, z, .045f);
            Vector3 NorthGate(float x, float z) => CampusSitePlan.Gate + new Vector3(x, .045f, z);

            _guide = Person(group, CampusLayout.Guide, 0, "徐宁 · 志愿者", "先去湖西侧的图书馆取纪念册，湖边的观景台也给你留了个机位。", C("BC7654"), null, 3);
            _host = Person(group, CampusLayout.EventDesk + new Vector3(.9f, 0, 0), 180, "许岚 · 校园节协调员",
                "展台准备得差不多了。等纪念册和湖畔合影到齐，今晚就可以开场。", C("6E9C90"), null, 2);
            Person(group, NorthGate(-21, 10), 180, "周桐 · 新生", "进来后往西边走，白帆底下就是湖边的广场。", C("747D9A"),
                new[] { NorthGate(-21, 10), NorthGate(-21, -7), NorthGate(-20, -15), NorthGate(-16, -20) }, 4);
            Person(group, NorthGate(21, 9), 180, "林小满 · 校园摄影社", "傍晚的光刚好扫过树梢，我想再等几分钟。", C("AF805E"),
                new[] { NorthGate(21, 9), NorthGate(21, -9), NorthGate(19, -19), NorthGate(16, -30) }, 1);
            Person(group, P(83, 119), 90, "陈越 · 研究生", "东边是教学区，前面那栋是科教楼。", C("597A82"),
                new[] { P(83, 119), P(95, 119), P(110, 119), P(121, 119) }, 5);
            Person(group, P(21, 280), 270, "刘佳 · 志愿者", "校园节展台在东风广场旁边。", C("A88B67"),
                new[] { P(21, 280), P(10, 284), P(-2, 287), P(-12, 289) }, 6);
            Person(group, P(-121, 151), 105, "陆鸣 · 摄影社", "观景台朝湖，傍晚会有一段特别安静的倒光。", C("6C8071"), null, 8);
            Person(group, P(14, 560), 270, "许可 · 学生", "从二号公寓往西南走，过了生活区就能到校园展厅。", C("BE8A66"),
                new[] { P(14, 560), P(-7, 560), P(-23, 560), P(-37, 560) }, 9);
            Person(group, P(-87, -158), 2, "蒲雨 · 学生", "沿这条路往湖边走，能看到图书馆的石阶。", C("59747F"),
                new[] { P(-87, -158), P(-87, -146), P(-87, -132), P(-87, -121) }, 10);
            Person(group, P(-128, 89), 70, "温琳 · 学生", "看完湖可以去书屋坐一坐，进去的门口有灯带。", C("BA866D"), null, 11);
            Person(group, P(83, -7), 90, "余子默 · 科创社", "实验室里有我们这次展出的模型。", C("708A80"),
                new[] { P(83, -7), P(95, -7), P(117, -7), P(140, -7) }, 12);
            Person(group, P(119, 489), 78, "程思远 · 学生", "一食堂和二食堂在综合北楼，教工餐厅在三楼。", C("A97169"),
                new[] { P(119, 489), P(102, 489), P(77, 489), P(60, 489) }, 13);
            Person(group, P(-111, 125), 3, "李安 · 慢跑者", "沿着岸边走，桥那头还有一片树荫。", C("7B8DA3"),
                new[] { P(-111, 125), P(-115, 139), P(-117, 146), P(-121, 154), P(-121, 166) }, 14);
            Person(group, P(-269, -115), 162, "何笑 · 学生", "西岸的林间步道一直绕到南边。", C("A68055"),
                new[] { P(-269, -115), P(-269, -97), P(-269, -66), P(-269, -42) }, 15);
            Person(group, P(-280, 19), 10, "汪兰 · 校园志愿者", "坡上的公寓晚上会亮灯。", C("809769"),
                new[] { P(-280, 19), P(-280, 40), P(-280, 57), P(-280, 73) }, 16);
            Person(group, P(-416, 239), 20, "章珂 · 学生", "西北边是公寓，我刚买完东西回来。", C("A2706B"),
                new[] { P(-416, 239), P(-402, 239), P(-378, 239), P(-363, 239) }, 17);
            Person(group, P(-111, 449), 8, "叶青 · 学生", "公寓楼下有公共休息区。", C("658D89"),
                new[] { P(-111, 449), P(-94, 449), P(-71, 449), P(-54, 449) }, 18);
            Person(group, P(-158, 328), 10, "魏薇 · 学生", "晚上这里比主路安静，适合慢慢走。", C("9B815C"),
                new[] { P(-158, 328), P(-140, 328), P(-121, 328), P(-115, 328) }, 19);
            Person(group, P(22, 102), 180, "苏童 · 学生", "湖沿着南北展开，走一圈比想象里远。", C("9A6274"),
                new[] { P(22, 102), P(22, 85), P(20, 67), P(19, 45) }, 20);
            Person(group, P(76, 387), 90, "任溪 · 学生活动中心", "大学生活动中心在综合南楼三楼。沿着楼梯上去，找 301 报告厅就到了。", C("AA8657"),
                new[] { P(76, 387), P(85, 387), P(101, 387), P(113, 387) }, 21);
            Person(group, P(117, 493), 266, "姚晨 · 学生", "去邮政服务窗吗？生活服务大厅就在广场南边，顺路一起去吧。", C("68878F"),
                new[] { P(117, 493), P(92, 493), P(75, 493), P(49, 493) }, 22);
            Person(group, P(377, 500), 30, "许南 · 体育社", "体育馆就在广场北边。等朋友到齐，我们进去打球。", C("AF6D54"), null, 23);
            Person(group, P(325, 460), 0, "段明 · 体育社", "今天跑道不挤，我准备再跑两圈。", C("8D9D6C"),
                new[] { P(325, 460), P(325, 528), P(313, 555), P(284, 568), P(255, 555), P(243, 528), P(243, 452), P(255, 424), P(284, 408), P(312, 420), P(325, 450) }, 24);
            Person(group, P(-10, -5), 90, "孟川 · 学生", "过前面的桥，再沿直路走，就到东边的教学区了。", C("687787"),
                new[] { P(-10, -5), P(3, -5), P(19, -5), P(40, -5) }, 25);
            Person(group, P(-90, -136), 265, "顾扬 · 图书馆读者", "我借完书刚出来，现在想去湖边。", C("A78957"), null, 26);

            if (velaModel != null)
                CampusVehicle.CreateVela(_outside, NorthGate(-9.5f, 11.3f), CampusLayout.StartRotation, velaModel);
            CampusVehicle.Create(_outside, CampusLayout.ShuttleStart, CampusLayout.StartRotation, C("3A827B"), "翡翠湖校园电车");
            CampusVehicle.Create(_outside, P(80, 124), Quaternion.Euler(0, 90, 0), C("B47C56"), "校园电车 · 暖砂");
            CampusVehicle.Create(_outside, P(-275, 70), Quaternion.identity, C("638696"), "校园电车 · 湖蓝");
            CampusBicycle.Create(_outside, NorthGate(16.1f, 9.2f), CampusLayout.StartRotation, C("329B91"));
            CampusBicycle.Create(_outside, NorthGate(4.0f, -21.4f), CampusLayout.StartRotation, C("DFAC56"));
            CampusBicycle.Create(_outside, P(-32, 286), Quaternion.Euler(0, 100, 0), C("D38865"));
            CampusBicycle.Create(_outside, P(-85, -140), Quaternion.Euler(0, 5, 0), C("3E9290"));
            CampusBicycle.Create(_outside, P(45, 44), Quaternion.identity, C("E0AD59"));
            CampusBicycle.Create(_outside, P(-365, 243), Quaternion.Euler(0, 95, 0), C("5A8CBE"));
        }

        private CampusNpc Person(Transform group, Vector3 position, float yaw, string name, string greeting, Color paint, Vector3[] route, int pose)
        {
            var person = CampusNpc.Create(group, position, Quaternion.Euler(0, yaw, 0), name, greeting, paint, route, pose);
            _people.Add(person);
            return person;
        }

        private void CreateBeacon()
        {
            _beacon = CampusGeometry.Child(transform, "Objective marker").transform;
            if (!CampusRebuiltSite.TryPlace("ObjectiveRing", _beacon, Vector3.zero))
            {
                var ring = new CampusMeshBatch(_beacon);
                for (int i = 0; i < 48; ++i)
                {
                    float a = i * Mathf.PI * 2 / 48, next = (i + .76f) * Mathf.PI * 2 / 48;
                    ring.Beam(_materials.RoadReflector, new Vector3(Mathf.Cos(a) * .86f, .043f, Mathf.Sin(a) * .86f),
                        new Vector3(Mathf.Cos(next) * .86f, .043f, Mathf.Sin(next) * .86f), .069f, .02f);
                }
                ring.Flush("Interaction ring");
            }
            _beaconCore = CampusGeometry.Child(_beacon, "Floating amber marker").transform;
            if (!CampusRebuiltSite.TryPlace("ObjectiveCrystal", _beaconCore, Vector3.zero))
            {
                var gem = new CampusMeshBatch(_beaconCore);
                gem.Ball(_materials.Lamp, Vector3.zero, new Vector3(.22f, .38f, .22f), 0, 4, 2);
                gem.Flush("Amber beacon");
            }
            foreach (var renderer in _beacon.GetComponentsInChildren<MeshRenderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (!_previewInitialized) return;
#endif
            if (!_player) return;
            var keys = Keyboard.current;
            var control = Gamepad.current;
            bool escape = (keys != null && keys.escapeKey.wasPressedThisFrame) ||
                (control != null && control.startButton.wasPressedThisFrame);
            bool map = keys != null && keys.mKey.wasPressedThisFrame;
            if (keys != null && keys.f11Key.wasPressedThisFrame) ToggleFullscreen();
            if (_hud.MapExpanded)
            {
                if (escape || map) ToggleMap();
                return;
            }
            if (escape)
            {
                if (_ending) { _ending = false; SetPause(false); }
                else SetPause(!_paused);
                return;
            }
            if (_paused || _ending)
            {
                if (keys != null && keys.rKey.wasPressedThisFrame) Restart();
                return;
            }
            if (map) { ToggleMap(); return; }
            if (keys != null && keys.f1Key.wasPressedThisFrame) _hud.ToggleGuide();
            if (keys != null && keys.f6Key.wasPressedThisFrame)
            {
                CampusRuntimeVisualQuality.Toggle();
                _hud.Toast("画面设置", CampusRuntimeVisualQuality.High ? "高画质" : "均衡画质", 1.8f);
            }
            if (keys != null && keys.bKey.wasPressedThisFrame && !_player.IsFlying) CycleCampusTime();
            if (keys != null && keys.f8Key.wasPressedThisFrame && _inside == null)
            {
                _destruction.ResetAll();
                _hud.Toast("校园已复原", "建筑和设施已恢复 · 校园节进度不变", 2.5f);
            }
            Vector3 pos = _player.TrackedTransform.position;
            // Interiors have their own floor datum, well below the outdoor lake bed.
            bool outOfBounds = _inside != null ? _inside.NeedsRecovery(pos) :
                pos.y < -12f || Mathf.Abs(pos.x) > CampusLayout.HalfWidth + 2f || Mathf.Abs(pos.z) > CampusLayout.HalfDepth + 2f;
            if (outOfBounds)
            {
                if (_inside != null) Warp(_inside.Arrival, _inside.Root.rotation);
                else Warp(CampusLayout.PlayerStart, CampusLayout.StartRotation);
                _hud.Toast("已回到安全位置", "已重新站稳，可以继续游览。", 3.1f);
            }
            if (_beacon)
            {
                var target = NearbyObjective();
                _beacon.gameObject.SetActive(target.HasValue);
                if (target.HasValue)
                {
                    _beacon.position = target.Value;
                    _beaconCore.localPosition = Vector3.up * (2.35f + Mathf.Sin(Time.time * 2.5f) * .16f);
                    _beaconCore.localRotation = Quaternion.Euler(0, Time.time * 47, 0);
                }
            }
            if (Time.unscaledTime >= _uiNext)
            {
                _uiNext = Time.unscaledTime + .063f;
                RefreshView();
            }
        }

        private void ToggleFullscreen()
        {
            if (Application.isEditor) return;
            if (!Screen.fullScreen)
            {
                _windowWidth = Screen.width;
                _windowHeight = Screen.height;
                Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                return;
            }
            int w = _windowWidth > 0 ? _windowWidth : Mathf.Min(1600, Mathf.RoundToInt(Display.main.systemWidth * .85f));
            int h = _windowHeight > 0 ? _windowHeight : Mathf.Min(900, Mathf.RoundToInt(Display.main.systemHeight * .85f));
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }

        private void ToggleMap()
        {
            // Freeze the simulation while reading, including vehicle physics and NPCs.
            RefreshView();
            _hud.ToggleMapScale();
            bool reading = _hud.MapExpanded;
            Time.timeScale = reading ? 0f : 1f;
            _player.ControlsEnabled = !reading;
            if (reading) _sound.Drive(false, 0);
        }

        private void CycleCampusTime()
        {
            _lighting.Toggle();
            CampusNpc.SetCampusPeriod(_lighting.Period);
            foreach (CampusVehicle vehicle in CampusVehicle.NearbyCandidates) vehicle.SetCampusPeriod(_lighting.Period);
            string label = _lighting.Period == 0 ? "午后" : _lighting.Period == 1 ? "蓝调时刻" : "夜间";
            _hud.Toast(_lighting.TimeLabel, "校园进入" + label, 1.8f);
            RefreshView();
        }
        private void LateUpdate()
        {
#if UNITY_EDITOR
            if (!_previewInitialized) return;
#endif
            if (!_player || _paused || _ending || _hud.MapExpanded) return;
            _hud.SetControls(_player);
            Vector3 pos = _player.transform.position;
            CheckDoorways(pos);
            pos = _player.transform.position;
            if (!_player.IsMounted && !_player.IsSwimming)
            {
                Vector3 delta = pos - _lastFoot;
                delta.y = 0;
                if (delta.sqrMagnitude < .28f && Mathf.Abs(pos.y - _lastFoot.y) < .16f)
                    _footDistance += delta.magnitude;
                if (_footDistance >= 1.6f)
                {
                    _footDistance = 0;
                    _sound.Footstep();
                }
            }
            _lastFoot = pos;
            // The Vela GT has its own synthesised combustion engine; the quiet electric motor
            // cue only belongs to the campus shuttles.
            _sound.Drive(_player.IsDriving && !(_player.CurrentVehicle && _player.CurrentVehicle.IsCombustion), _player.SpeedKph);
            if (_inside == null) _streetlights.UpdateLights(_lighting.Period, _player.TrackedTransform.position);
        }

        private void Interact()
        {
#if UNITY_EDITOR
            if (!_previewInitialized) return;
#endif
            if (_paused || _ending || _hud.MapExpanded || _player.CombatHealth.IsDown || _player.IsMounted || _player.IsSwimming) return;
            Vector3 p = _player.transform.position;
            if (CanAdvance(p)) { Advance(p); return; }
            var near = ClosestPerson(p);
            if (MilkFrogIsNearest(p, near))
            {
                _milkFrog.PerformFor(p);
                _hud.Toast(CampusMilkFrog.DisplayName, "嘿嘿，来一段招牌抖腿！", 4f);
                _sound.Cue(false);
                return;
            }
            if (near != null)
            {
                _hud.Toast(near.DisplayName, near.Talk(p, _progress), 5.3f);
                _sound.Cue(false);
                return;
            }
            if (_player.TryToggleVehicle()) _sound.Cue(false);
        }

        private bool CanAdvance(Vector3 p)
        {
            switch (_progress)
            {
                case 0: return _inside == null && _guide.CanInteract && Close(p, _guide.transform.position, TalkRange);
                case 1: return _inside != null && _activeBuilding.Id == "library" && Close(p, _inside.Service, TalkRange);
                case 2: return _inside == null && Close(p, CampusLayout.PavilionView, 3.8f);
                case 3: return _inside == null && _host.CanInteract && Close(p, _host.transform.position, TalkRange + .3f);
                default: return false;
            }
        }

        private void Advance(Vector3 p)
        {
            int before = _progress++;
            PlayerPrefs.SetInt(SaveKey, _progress);
            PlayerPrefs.Save();
            switch (before)
            {
                case 0:
                    _guide.Face(p);
                    _hud.Toast("徐宁 · 志愿者", "麻烦去翡翠湖图书馆取校园节纪念册，值班同学已经准备好了。", 6.0f);
                    break;
                case 1:
                    if (_librarian) _librarian.Face(p);
                    _hud.Toast("已领取纪念册", "出馆后去湖畔观景台，给校园节留一张照片。", 5.2f);
                    break;
                case 2:
                    _sound.Shutter();
                    _hud.Toast("湖畔合影已记录", "把纪念册和照片送到东风广场旁的校园节展台。", 5.0f);
                    break;
                case 3:
                    _host.Face(p);
                    _hud.Toast("翡翠湖校园节开场", "四件事都办妥了。你的纪念册和照片已交给展台。", 6f);
                    _ending = true;
                    SetPause(true);
                    break;
            }
            _sound.Cue(true);
            RefreshView();
        }

        private void CheckDoorways(Vector3 position)
        {
            Vector3 previous = _lastDoorSample;
            _lastDoorSample = position;
            if (_player.IsMounted || _player.IsSwimming || _player.CombatHealth.IsDown || (position - previous).sqrMagnitude > 9f) return;
            if (_inside != null)
            {
                Vector3 local = _inside.Root.InverseTransformPoint(position);
                if (CrossedDoor(_inside.Root.InverseTransformPoint(previous), local, CampusInterior.ExitPlane,
                    0f, false, out float insideX)) Leave(insideX, true);
                // A jump can cross above the threshold. Finish the exit on landing in the vestibule.
                else if (local.z < CampusInterior.ExitPlane && Mathf.Abs(local.y) <= .24f && Mathf.Abs(local.x) <= DoorHalfWidth)
                    Leave(local.x, true);
                return;
            }
            foreach (var door in CampusCollegeDoor.All)
            {
                if ((door.Gate - position).sqrMagnitude > 36f || _destruction.Ruined(door.Building.Id)) continue;
                if (!CrossedDoor(door.Local(previous), door.Local(position), CampusCollegeDoor.Plane, CampusCollegeDoor.Deck,
                        true, out float offset)) continue;
                Enter(door.Building, offset, door.Exit, door.Rotation);
                return;
            }
            foreach (CampusBuilding building in CampusLayout.Buildings)
            {
                if (_destruction.Ruined(building.Id)) continue;
                if (building.Id == "library" && (CampusLibrarySide.Entrance(building) - position).sqrMagnitude < 49f &&
                    CrossedDoor(CampusLibrarySide.ToLocal(building, previous), CampusLibrarySide.ToLocal(building, position),
                        CampusLibrarySide.CrossPlane, CampusLibrarySide.Ground, true, out float sideX))
                {
                    Enter(building, sideX, CampusLibrarySide.Entrance(building), CampusLibrarySide.Rotation(building));
                    return;
                }
                if ((building.Entrance - position).sqrMagnitude > 49f) continue;
                Quaternion faceIn = building.DoorRotation;
                Quaternion local = Quaternion.Inverse(faceIn);
                Vector3 origin = building.DoorOrigin;
                if (!CrossedDoor(local * (previous - origin), local * (position - origin), .51f,
                        building.DoorFloor, true, out float outsideX)) continue;
                Enter(building, outsideX, building.Entrance, faceIn);
                return;
            }
        }

        private static bool CrossedDoor(Vector3 previous, Vector3 current, float plane, float ground, bool positiveZ, out float x)
        {
            x = 0;
            float step = current.z - previous.z;
            if (positiveZ ? step <= .0001f || previous.z >= plane || current.z < plane
                          : step >= -.0001f || previous.z <= plane || current.z > plane) return false;
            Vector3 crossing = Vector3.LerpUnclamped(previous, current, (plane - previous.z) / step);
            x = crossing.x;
            return Mathf.Abs(x) <= DoorHalfWidth && Mathf.Abs(crossing.y - ground) <= .24f;
        }

        private static Vector3 NearestEntrance(CampusBuilding building, Vector3 position)
        {
            Vector3 main = building.Entrance;
            if (building.Id != "library") return main;
            Vector3 side = CampusLibrarySide.Entrance(building);
            return (side - position).sqrMagnitude < (main - position).sqrMagnitude ? side : main;
        }

        private bool TryDoor(Vector3 position, out CampusBuilding nearest)
        {
            nearest = default;
            float shortest = DoorRange * DoorRange;
            foreach (var b in CampusLayout.Buildings)
            {
                float d = (position - NearestEntrance(b, position)).sqrMagnitude;
                if (d >= shortest || _destruction.Ruined(b.Id)) continue;
                shortest = d;
                nearest = b;
            }
            foreach (var door in CampusCollegeDoor.All)
            {
                float d = (position - door.Exit).sqrMagnitude;
                if (d >= shortest || _destruction.Ruined(door.Building.Id)) continue;
                shortest = d;
                nearest = door.Building;
            }
            return nearest.Id != null;
        }

        private bool MilkFrogIsNearest(Vector3 point, CampusNpc person) =>
            _inside == null && _milkFrog && _milkFrog.IsWithinReach(point) &&
            (!person || (_milkFrog.transform.position - point).sqrMagnitude < (person.transform.position - point).sqrMagnitude);

        private CampusNpc ClosestPerson(Vector3 p)
        {
            CampusNpc nearest = null;
            float best = TalkRange * TalkRange;
            foreach (var person in _people)
            {
                if (!person.CanInteract) continue;
                float d = (p - person.transform.position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                nearest = person;
            }
            return nearest;
        }

        private void Enter(CampusBuilding building, float doorwayX, Vector3 exit, Quaternion faceIn)
        {
            if (!_rooms.TryGetValue(building.Id, out CampusInterior room))
            {
                room = CampusInterior.Build(_interiors, building, _materials);
                _rooms.Add(building.Id, room);
                if (building.Id == "library")
                    _librarian = Person(room.Root, room.Service + new Vector3(.8f, 0, .24f), 180, "沈研 · 图书馆值班同学",
                        "纪念册已经放在柜台，欢迎翻看本次校园节的留言。", CampusMaterials.Paint("618C80"), null, 27);
                else if (CampusCollegeDoor.IndexOf(building.Id) >= 0)
                    Person(room.Root, room.Service + new Vector3(1.6f, 0, 1.5f), 180, building.Name + " · 接待同学",
                        "欢迎来参加校园节。展区在两侧，右边的楼梯通往楼上。", CampusMaterials.Paint("4B888A"), null, 64 + _rooms.Count);
                else if (building.Id != "cafe-five" && building.Kind is CampusBuildingKind.Dining or CampusBuildingKind.Reception or CampusBuildingKind.Residence)
                {
                    string welcome = building.Id switch
                    {
                        "training" => "大学生活动中心在三楼，301 报告厅在那边。",
                        "north" => "这里是生活服务大厅。门外还有邮政、教育超市和书店。",
                        "west-cafe" => "这里是一食堂，二食堂在楼上，教工餐厅在三楼。",
                        "east-cafe" => "三、四、五食堂都在这栋楼里。吃完饭可以从南边回公寓。",
                        _ => "大厅开放，可以在这里坐一会儿。"
                    };
                    Person(room.Root, room.Service + new Vector3(1.6f, 0, 1.5f), 180,
                        building.Kind == CampusBuildingKind.Residence ? "值班同学" : "服务台工作人员",
                        welcome, CampusMaterials.Paint("AC8D64"), null, 28 + _rooms.Count);
                }
                AddUpperFloorResident(room, building);
                _destruction?.ScanHierarchy(room.Root);
            }
            room.Root.gameObject.SetActive(true);
            _inside = room;
            _activeBuilding = building;
            _returnEntrance = exit;
            _returnRotation = faceIn;
            _outside.gameObject.SetActive(false);
            _player.CanSwim = false;
            _lighting.SetInterior(room);
            _weather?.SetInterior(true);
            Transfer(room.Arrival + Vector3.right * doorwayX, Quaternion.Inverse(_returnRotation));
            string guide = building.Id switch
            {
                "cafe-five" => "仅开放公共等候前厅",
                "training" => "右转上三楼 · 301 大学生活动中心",
                "west-cafe" => "一、二食堂 · 三楼教工餐厅",
                _ => room.FloorCount > 1 ? $"开放 {room.FloorCount} 层 · 进门右转可上楼" : "公共大厅"
            };
            _hud.Toast(building.Name, guide, 3.1f);
            _sound.Cue(false);
            RefreshView();
        }

        private void AddUpperFloorResident(CampusInterior room, CampusBuilding building)
        {
            if (room.FloorCount < 2) return;
            int floor = 2;
            string name, line, paint;
            switch (building.Kind)
            {
                case CampusBuildingKind.Library:
                    name = "林宛 · 阅览室管理员";
                    line = "这层可以坐下来读书。楼上的特别馆藏区也开放。";
                    paint = "608C81";
                    break;
                case CampusBuildingKind.Science:
                    name = "黄知远 · 实验室志愿者";
                    line = "楼上的项目间布置了校园节展品，欢迎沿楼梯参观。";
                    paint = "8A92A4";
                    break;
                case CampusBuildingKind.Arts:
                    name = "赵澄 · 布展同学";
                    line = "这层是展览。继续往上走，可以看看作品工作台。";
                    paint = "B87967";
                    break;
                case CampusBuildingKind.Residence:
                    floor = room.FloorCount;
                    name = "自习室值班同学";
                    line = "这层是公共自习室。今晚校园节结束后也能回来坐一坐。";
                    paint = "7B8B78";
                    break;
                default:
                    return;
            }
            Vector3 p = room.Root.position + new Vector3(.65f, room.FloorLanding(floor).y - room.Root.position.y, -3.2f);
            Person(room.Root, p, 180, name, line, CampusMaterials.Paint(paint), null, 37 + _rooms.Count);
        }
        private void Leave(float doorwayX = 0f, bool walked = false)
        {
            _inside.Root.gameObject.SetActive(false);
            _inside = null;
            _outside.gameObject.SetActive(true);
            _player.CanSwim = true;
            _lighting.SetInterior(null);
            _weather?.SetInterior(false);
            Vector3 outside = _returnEntrance + _returnRotation * new Vector3(doorwayX, .025f, 0);
            if (walked) Transfer(outside, _returnRotation);
            else Warp(outside, _returnRotation * Quaternion.Euler(0, 180, 0));
            _hud.Toast("翡翠湖校区", "返回校园", 1.5f);
            _sound.Cue(false);
            RefreshView();
        }

        private void Warp(Vector3 position, Quaternion rotation)
        {
            _player.Warp(position, rotation);
            _lastDoorSample = _lastFoot = position;
            _footDistance = 0;
        }

        private void Transfer(Vector3 position, Quaternion rotation)
        {
            _player.WalkThrough(position, rotation);
            _lastDoorSample = _lastFoot = position;
            _footDistance = 0;
        }

        private void SetPause(bool value)
        {
            _paused = value;
            Time.timeScale = value ? 0 : 1;
            _player.ControlsEnabled = !value && !_ending;
            _hud.SetOverlay(value, _ending);
            if (value) _sound.Drive(false, 0);
        }

        private void Restart()
        {
            if (_inside != null) Leave();
            _ending = false;
            SetPause(false);
            _player.CombatHealth.ResetHealth();
            _destruction?.ResetAll();
            _progress = 0;
            PlayerPrefs.SetInt(SaveKey, 0);
            PlayerPrefs.Save();
            Warp(CampusLayout.PlayerStart, CampusLayout.StartRotation);
            _hud.Toast("新的一轮校园漫游", "去北入口找志愿者徐宁。", 3.5f);
            RefreshView();
        }

        private Vector3? NearbyObjective()
        {
            if (_inside != null) return _progress == 1 && _activeBuilding.Id == "library" ? _inside.Service : null;
            if (_progress == 0) return _guide.transform.position;
            if (_progress == 1 && _destruction.Ruined("library")) return null;
            if (_progress == 1) return NearestEntrance(CampusLayout.Building("library"), _player.TrackedTransform.position);
            if (_progress == 2) return CampusLayout.PavilionView;
            if (_progress == 3) return _host.transform.position;
            return null;
        }

        private string ObjectiveText()
        {
            switch (_progress)
            {
                case 0: return "前往北入口 · 与志愿者徐宁交谈";
                case 1: if (_destruction.Ruined("library")) return "图书馆已倒塌 · 在室外按 F8 复原校园";
                    return _inside != null && _activeBuilding.Id == "library" ? "前往借阅台 · 领取纪念册" : "前往翡翠湖图书馆 · 领取纪念册";
                case 2: return "前往湖畔观景台 · 记录合影";
                case 3: return "回到东风广场旁 · 交付纪念册与合影";
                default: return "校园节已开场 · 自由漫游";
            }
        }

        private string InteractionHint(Vector3 p)
        {
            if (_player.IsMounted) return string.Empty;
            if (_player.IsSwimming) return "WASD 游泳 · 向浅岸上岸";
            if (CanAdvance(p))
            {
                switch (_progress)
                {
                    case 0: return "E  ·  与徐宁交谈";
                    case 1: return "E  ·  领取纪念册";
                    case 2: return "E  ·  拍摄湖畔合影";
                    default: return "E  ·  交付纪念册与合影";
                }
            }
            if (_inside != null && Close(p, _inside.Exit, 2.3f)) return "向前走 · 返回校园";
            if (_inside == null && TryDoor(p, out var building)) return "步行进入 · " + building.Name;
            var npc = ClosestPerson(p);
            if (MilkFrogIsNearest(p, npc))
                return _milkFrog.IsPerforming ? "奶蛙 · 正在表演" : "E  ·  奶蛙 / 看捧腹抖腿";
            if (npc != null) return $"E  ·  {npc.DisplayName}  /  {npc.ActivityLabel}";
            return _player.VehiclePrompt;
        }

        private void RefreshView()
        {
            if (!_hud || !_player) return;
            Vector3 p = _player.TrackedTransform.position;
            Vector3 map = _inside != null ? _returnEntrance : p;
            Vector3? objective = NearbyObjective();
            if (_inside != null && objective.HasValue) objective = _returnEntrance;
            Vector3 heading = _player.TrackedTransform.forward;
            if (_inside != null) heading = _returnRotation * heading;
            _hud.UpdateView(AreaName(p) + "  /  " + _lighting.TimeLabel, ObjectiveText(), InteractionHint(p), _player.IsMounted,
                _player.SpeedKph, map, heading, objective, _progress, Steps, _player.SpeedometerLimitKph);
        }

        private string AreaName(Vector3 p)
        {
            if (_inside != null) return $"{_activeBuilding.Name} · {CurrentFloor}F";
            if (CampusLakeLandmarks.Near(p, CampusLakeLandmarks.MainWest, CampusLakeLandmarks.MainEast, 0f))
                return CampusLayout.LakeName + " · 白鹭桥";
            if (CampusLakeLandmarks.Near(p, CampusLakeLandmarks.LibraryWest, CampusLakeLandmarks.LibraryEast, 0f))
                return CampusLayout.LakeName + " · 图书馆东桥";
            if (Close(p, CampusMetro.Exit1, 22f)) return "工大翡翠湖校区站 · 1 号口";
            if (Close(p, CampusMetro.Exit2, 20f)) return "工大翡翠湖校区站 · 2 号口";
            if (Close(p, CampusMetro.Exit3, 20f)) return "工大翡翠湖校区站 · 3 号口";
            if (CampusAquatics.Contains(p, 5f)) return "东区 · 露天泳池";
            if (Close(p, CampusGardenWater.LibraryPondCenter, 15f)) return "图书馆 · 庭院水池";
            if (Close(p, CampusGardenWater.FountainCenter, 20f)) return CampusLayout.LakeName + " · 南湖喷泉";
            if (CampusPlaza.Contains(p) || Close(p, CampusLayout.EventDesk, 10f)) return CampusLayout.LakeName + " · 东风广场";
            if (p.x < CampusJadeLake.Bounds.xMax + 10f && CampusJadeLake.SignedDistance(CampusSitePlan.Plan(p)) < 10f)
                return "翡翠湖 · 湖滨公园";
            if (CampusLayout.LakeDistance(p) < 10f) return CampusLayout.LakeName + " · 湖畔步道";
            // The two portals flanking the Feicui Road wall have overlapping catchments.
            float gateDistance = 42f * 42f;
            string gateLabel = null;
            foreach (var portal in CampusSitePlan.Gates)
            {
                float distance = (p - portal.Position).sqrMagnitude;
                if (distance >= gateDistance) continue;
                gateDistance = distance;
                gateLabel = portal.Label;
            }
            if (gateLabel != null) return "翡翠湖校区 · " + gateLabel;
            if (!CampusSitePlan.ContainsCampus(p)) return CampusSitePlan.RoadName(p) ?? "翡翠湖校区周边";
            if (p.x is > 155.5f and < 180.5f && p.z is > 182.5f and < 237.5f) return "翡翠科教楼 · 双塔通道";
            if (p.x is > 46f and < 138f && p.z is > 382f and < 570f) return "综合楼 · 生活服务区";
            if (p.x is > 300f and < 414f && p.z is > 29f and < 266f) return "东部实验区";
            if (p.x is > 238f and < 382f && p.z is > -263f and < -92f) return "新工训大楼";
            if (p.z > 370f && p.x > 210f) return "东北运动区";
            if (p.z > 208f && p.x < 36f) return "西北生活区";
            if (p.x < -430 && p.z > 20 && p.z < 200) return "西操场";
            if (p.x > 321 && p.z < 368) return "东部实验区";
            if (p.x > 42 && p.z is > -150 and < 130) return "东部教学区";
            if (p.z < -232) return "南部湖滨林地";
            return "翡翠湖校区";
        }

        private static bool Close(Vector3 a, Vector3 b, float distance) => (a - b).sqrMagnitude < distance * distance;

        private void OnDestroy()
        {
            if (_player)
            {
                _player.InteractPressed -= Interact;
                if (_sound != null) _player.EnteredWater -= _sound.Splash;
            }
            CampusNpc.SetPlayer(null);
            Time.timeScale = 1;
        }
    }
}
