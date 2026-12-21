using System;
using System.Collections.Generic;
using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    [DefaultExecutionOrder(110)]
    public sealed class CampusNpc : MonoBehaviour, ICampusVehicleImpactTarget
    {
        private const float ArrivalRadius = .16f;
        private const float ConversationSeconds = 3.1f;
        private const float NearbyHeight = 1.65f;
        private const float YieldClearance = 1.24f;
        private const float FacadeClearance = .65f;
        private static readonly List<VehicleSample> Traffic = new List<VehicleSample>(4);
        private static int _campusPeriod;
        private static CampusPlayer _player;
        private static CharacterController _playerBody;
        private static int _sensorFrame = -1;
        private static bool _hasPedestrian;
        private static Vector3 _pedestrianPosition, _pedestrianVelocity;

        private Transform _visual;
        private CampusFrogActor _frog;
        private GameObject _phone, _book;
        private CampusModel _model;
        private CharacterController _body;
        private CampusImpactReaction _impact;
        private CampusCombatHealth _combatHealth;
        private Vector3[] _route;
        private Vector3 _initial, _entry, _segmentStart;
        private Quaternion _initialRotation;
        private Role _role;
        private Routine _routine;
        private Activity _activity;
        private int _variant, _period = -1;
        private int _reached = -1, _next, _destination, _preferred, _excursions;
        private bool _travelling, _joiningRoute, _interlude, _indoors;
        private float _paceVariation, _dwellVariation, _restRemaining;
        private float _speed, _desiredSpeed;
        private float _talkRemaining, _yieldRemaining;
        private Vector3 _talkPoint, _yieldPoint;
        private int _talkPeriod = -1, _talkProgress = -1, _talkTurn;

        public string DisplayName { get; private set; }
        public string Greeting { get; private set; }
        public bool Moving => _speed > .1f;
        public CampusCombatHealth CombatHealth => _combatHealth;
        internal bool TryBlast(Vector3 contact, Vector3 heading, float force) => _impact != null && _impact.BeginBlast(contact, heading, force);
        internal CampusFrogActor FrogActor => _frog;

        /// <summary>F8 campus reset: stand a knocked-down citizen back up. Only touches an actor
        /// that is actually down or mid-impact, so conversations and schedules keep running.</summary>
        internal void ResetFromBlast()
        {
            if (!_combatHealth || (!_combatHealth.IsDown && _impact?.Active != true)) return;
            _impact?.Cancel();
            _combatHealth.ResetHealth();
            _combatHealth.InImpact = false;
        }
        internal bool CanInteract => isActiveAndEnabled && _impact?.Active != true && _combatHealth &&
            !_combatHealth.IsDown && Time.time - _combatHealth.LastHit > .96f;
        public string ActivityLabel => CurrentActivity switch
        {
            Activity.Walk => "散步",
            Activity.Jog => "慢跑热身",
            Activity.Phone => "查看手机",
            Activity.Read => "翻看书册",
            Activity.Stretch => "拉伸休息",
            Activity.Look => "驻足看风景",
            Activity.CheckList => "核对清单",
            Activity.Festival => "留意校园节",
            Activity.Talk => "正在交谈",
            Activity.Yield => "稍等让行",
            _ => "休息片刻"
        };

        public static void SetCampusPeriod(int period) => _campusPeriod = Mathf.Clamp(period, 0, 2);

        public static void SetPlayer(CampusPlayer player)
        {
            _player = player;
            _playerBody = player ? player.GetComponent<CharacterController>() : null;
            _sensorFrame = -1;
            Traffic.Clear();
        }

        public static CampusNpc Create(Transform parent, Vector3 position, Quaternion rotation,
            string displayName, string greeting, Color clothing, Vector3[] route, int variant = 0)
        {
            var body = CampusGeometry.Child(parent, displayName);
            body.transform.SetPositionAndRotation(position, rotation);
            var actor = body.AddComponent<CampusNpc>();
            actor.DisplayName = displayName;
            actor.Greeting = greeting;
            actor._role = FindRole(displayName);
            actor._route = route;
            actor._initial = position;
            actor._initialRotation = rotation;
            actor._indoors = position.y < -2f;
            if (actor.CanRoam && !actor._indoors) actor._route = WithFacadeClearance(route);
            actor._variant = variant;
            actor._paceVariation = Mathf.Lerp(.88f, 1.17f, Mathf.Repeat(variant * .618f, 1f));
            actor._dwellVariation = Mathf.Lerp(.83f, 1.24f, Mathf.Repeat(variant * .382f, 1f));
            actor.ApplyPeriod();
            actor.Build(clothing, variant);
            return actor;
        }

        public void Face(Vector3 position)
        {
            Vector3 direction = Flat(position - transform.position);
            if (direction.sqrMagnitude < .004f) return;
            transform.rotation = Quaternion.LookRotation(direction);
            BeginConversation(position);
        }

        private void BeginConversation(Vector3 position)
        {
            _talkPoint = position;
            _talkRemaining = ConversationSeconds;
        }

        public string Talk(Vector3 playerPosition, int festivalProgress)
        {
            ApplyPeriod();
            Activity activity = _yieldRemaining > 0f ? Activity.Yield : _activity;
            int progress = Mathf.Clamp(festivalProgress, 0, 4);
            bool periodChanged = _talkPeriod != _period;
            _talkTurn = !periodChanged && _talkProgress == progress ? (_talkTurn + 1) % 6 : 0;
            _talkPeriod = _period;
            _talkProgress = progress;
            BeginConversation(playerPosition);

            string moment = ActivityLine(activity, (_talkTurn & 1) == 1);
            string mission = MissionLine(progress);
            string time = TimeLine();
            if (mission != null)
            {
                if (periodChanged && _period != 0) return mission + time;
                if (_talkTurn % 3 == 1) return moment + mission;
                return mission + (_talkTurn % 3 == 2 ? time : moment);
            }

            if (_talkTurn == 0 && _period == 0 && progress == 0 && !string.IsNullOrEmpty(Greeting))
                return Greeting + moment;
            if (periodChanged && _period != 0) return time + moment + FestivalLine(progress);
            if (_talkTurn % 3 == 1) return moment + time;
            if (_talkTurn % 3 == 2) return time + FestivalLine(progress);
            return moment + FestivalLine(progress);
        }

        private Activity CurrentActivity => _yieldRemaining > 0f ? Activity.Yield
            : _talkRemaining > 0f ? Activity.Talk : _activity;
        private bool CanRoam => _route != null && _route.Length > 1
            && _role != Role.Guide && _role != Role.Host && _role != Role.Librarian;
        private Vector3 Target => _joiningRoute ? _entry : _route[_next];

        private void OnDisable()
        {
            _impact?.Cancel();
            if (_combatHealth) _combatHealth.InImpact = false;
            _speed = _desiredSpeed = _talkRemaining = _yieldRemaining = 0f;
        }

        private void OnDestroy() => _model?.Release();

        bool ICampusVehicleImpactTarget.TryVehicleImpact(Collider vehicle, Vector3 point, Vector3 heading, float closingSpeed)
        {
            if (_indoors || !isActiveAndEnabled || _impact == null || !_impact.Begin(vehicle, point, heading, closingSpeed)) return false;
            _combatHealth.InImpact = true;
            _talkRemaining = _yieldRemaining = _speed = _desiredSpeed = 0f;
            if (_phone) _phone.SetActive(false);
            if (_book) _book.SetActive(false);
            return true;
        }

        private void LateUpdate()
        {
            if (_impact == null || !_impact.Active) return;
            _impact.Tick();
            if (!_impact.Active) _combatHealth.InImpact = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!_visual || dt <= 0f || _impact?.Active == true) return;
            if (_combatHealth.ReactToTag(_player, _frog, dt))
            {
                _speed = _desiredSpeed = _talkRemaining = _yieldRemaining = 0f;
                ShowProp(_phone, false);
                ShowProp(_book, false);
                return;
            }
            ApplyPeriod();
            SampleNearbyActors();
            _talkRemaining = Mathf.Max(0f, _talkRemaining - dt);
            _yieldRemaining = Mathf.Max(0f, _yieldRemaining - dt);

            Transform root = transform;
            root.GetPositionAndRotation(out var position, out var facing);
            Vector3 toPlayer = _pedestrianPosition - position;
            bool playerNearby = _hasPedestrian && Mathf.Abs(toPlayer.y) < NearbyHeight
                && Flat(toPlayer).sqrMagnitude < 4.1f * 4.1f;
            if (_hasPedestrian && toPlayer.sqrMagnitude > 4.8f * 4.8f) _talkRemaining = 0f;
            bool talking = _talkRemaining > 0f;
            Vector3 toTarget = _travelling && !talking ? Flat(Target - position) : Vector3.zero;
            float pace = _routine.Pace * _paceVariation;
            Vector3 intent = Vector3.ClampMagnitude(toTarget, pace);
            Vector3 gaze = playerNearby ? toPlayer : Vector3.zero;
            _speed = 0f;

            bool danger = TryVehicleYield(position, intent, out Vector3 focus, out Vector3 sidestep);
            if (!danger && playerNearby)
                danger = TryPedestrianYield(position, intent, out focus, out sidestep);
            if (danger)
            {
                _yieldRemaining = .36f;
                _yieldPoint = focus;
            }

            if (_yieldRemaining > 0f)
            {
                gaze = _yieldPoint - position;
                if (CanRoam && sidestep.sqrMagnitude > .01f)
                {
                    _desiredSpeed = Mathf.MoveTowards(_desiredSpeed, 2.05f, dt * 8f);
                    Move(position, YieldStep(position, sidestep * (_desiredSpeed * dt)), dt);
                }
                else _desiredSpeed = 0f;
                Turn(gaze, dt, 270f);
            }
            else if (talking)
            {
                _desiredSpeed = 0f;
                gaze = (playerNearby ? _pedestrianPosition : _talkPoint) - position;
                Turn(gaze, dt, 480f);
            }
            else if (_travelling)
            {
                float distance = toTarget.magnitude;
                if (distance <= ArrivalRadius)
                    Arrive();
                else
                {
                    Vector3 direction = toTarget / distance;
                    float targetSpeed = Mathf.Min(pace, Mathf.Sqrt(7f * distance));
                    _desiredSpeed = Mathf.MoveTowards(_desiredSpeed, targetSpeed, dt * 4.8f);
                    Move(position, position + direction * Mathf.Min(_desiredSpeed * dt, distance), dt);
                    Turn(direction, dt, 390f);
                }
            }
            else
            {
                _desiredSpeed = 0f;
                TickRest(dt);
                if (!CanRoam && facing != _initialRotation)
                    root.rotation = Quaternion.RotateTowards(facing, _initialRotation, dt * 75f);
            }

            bool priority = talking || _yieldRemaining > 0f || Time.time - _combatHealth.LastHit < .96f;
            if (_frog.TryPopulationStep(root, new Pose(position, facing), dt, _player ? toPlayer.sqrMagnitude : 0f,
                    priority, out float elapsed, out var velocity, out float turning))
                Animate(elapsed, gaze, velocity, turning);
        }

        private void ApplyPeriod()
        {
            if (_period == _campusPeriod) return;
            _period = _campusPeriod;
            _routine = Schedules[(int)_role, _period];
            if (CanRoam)
            {
                int last = _route.Length - 1;
                _preferred = _routine.Stop switch
                {
                    Stop.Middle => last / 2,
                    Stop.CampusEvent => EventWaypoint(),
                    Stop.Start => _role == Role.Student && (_variant & 1) == 1 ? last : 0,
                    _ => _role == Role.Student && (_variant & 1) == 1 ? 0 : last
                };
                _destination = _preferred;
            }

            // Finish the active segment before committing to a destination in the new period.
            if (_travelling) _activity = _routine.Pace > 1.8f ? Activity.Jog : Activity.Walk;
            else BeginRest(CanRoam);
        }

        private static Vector3[] WithFacadeClearance(Vector3[] route)
        {
            Vector3[] adjusted = null;
            for (int i = 0; i < route.Length; ++i)
            {
                Vector3 point = route[i];
                foreach (var building in CampusLayout.Buildings)
                {
                    Quaternion wallRotation = building.Rotation;
                    Vector3 local = Quaternion.Inverse(wallRotation) * (point - building.Position);
                    float halfWidth = building.Width * .5f, halfDepth = building.Depth * .5f;
                    float sideGap = Mathf.Abs(local.x) - halfWidth;
                    float frontGap = Mathf.Abs(local.z) - halfDepth;
                    float gap = Mathf.Max(sideGap, frontGap);
                    // The Student Union route includes a point flush with its facade.
                    // Give wall-edge points room for the body and gestures while retaining the route order.
                    if (gap < -.05f || gap >= FacadeClearance) continue;
                    if (sideGap > frontGap) local.x = Mathf.Sign(local.x) * (halfWidth + FacadeClearance);
                    else local.z = Mathf.Sign(local.z) * (halfDepth + FacadeClearance);
                    adjusted ??= (Vector3[])route.Clone();
                    adjusted[i] = building.Position + wallRotation * local;
                    break;
                }
            }
            return adjusted ?? route;
        }

        private int EventWaypoint()
        {
            int closest = _route.Length - 1;
            float best = 35f * 35f;
            for (int i = 0; i < _route.Length; ++i)
            {
                float distance = Flat(_route[i] - CampusLayout.EventDesk).sqrMagnitude;
                if (distance >= best) continue;
                closest = i;
                best = distance;
            }
            return closest;
        }

        private void BeginRest(bool shortPause = false)
        {
            _activity = _routine.Primary;
            _interlude = shortPause;
            float seconds = _reached < 0 || _reached == _preferred ? _routine.Dwell : _routine.Dwell * .55f;
            _restRemaining = (shortPause ? 1.8f : seconds) * _dwellVariation;
        }

        private void TickRest(float dt)
        {
            _restRemaining -= dt;
            if (_restRemaining > 0f) return;
            if (!_interlude)
            {
                _activity = _routine.Secondary;
                _interlude = true;
                _restRemaining = 3.8f * _dwellVariation;
            }
            else if (CanRoam) StartJourney();
            else BeginRest();
        }

        private void StartJourney()
        {
            _travelling = true;
            _activity = _routine.Pace > 1.8f ? Activity.Jog : Activity.Walk;
            if (_reached < 0)
            {
                // Join the closest authored segment so a spawn between waypoints doesn't cut a corner.
                Vector3 position = transform.position;
                float best = float.PositiveInfinity;
                for (int i = 0; i < _route.Length - 1; ++i)
                {
                    Vector3 entry = ClosestOnSegment(position, _route[i], _route[i + 1]);
                    float distance = Flat(position - entry).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    _entry = entry;
                    _next = _destination <= i ? i : i + 1;
                }
                _segmentStart = _initial;
                _joiningRoute = true;
                return;
            }

            if (_destination == _reached)
                _destination = _reached == _preferred ? ExcursionWaypoint() : _preferred;
            ContinueJourney();
        }

        private int ExcursionWaypoint()
        {
            int last = _route.Length - 1;
            bool outbound = _reached != last && (_reached == 0 || ((_excursions++ + _variant) & 1) == 0);
            if (_period == 0) return outbound ? last : 0;
            return _reached + (outbound ? 1 : -1);
        }

        private void Arrive()
        {
            if (_joiningRoute)
            {
                _joiningRoute = false;
                _segmentStart = _entry;
                return;
            }
            _reached = _next;
            if (_reached == _destination)
            {
                _travelling = false;
                BeginRest();
            }
            else ContinueJourney();
        }

        private void ContinueJourney()
        {
            _segmentStart = _route[_reached];
            _next = _reached + Math.Sign(_destination - _reached);
        }

        private Vector3 YieldStep(Vector3 position, Vector3 movement)
        {
            Vector3 start = _travelling ? _segmentStart : _reached >= 0 ? _route[_reached] : _initial;
            Vector3 end = _travelling ? Target : start;
            Vector3 candidate = position + movement;
            Vector3 edge = ClosestOnSegment(candidate, start, end);
            Vector3 bounded = edge + Vector3.ClampMagnitude(Flat(candidate - edge), YieldClearance);
            return position + Vector3.ClampMagnitude(Flat(bounded - position), movement.magnitude);
        }

        private void Move(Vector3 position, Vector3 target, float dt)
        {
            if (Flat(target - position).sqrMagnitude <= .00000001f) return;
            float ground = _indoors ? _initial.y : CampusLayout.GroundHeight(target);
            if (!_indoors && ground < -.20f) return;
            target.y = _indoors ? ground : Mathf.Max(-.03f, ground) + .045f;
            _body.Move(target - position);
            float travelled = Flat(transform.position - position).magnitude;
            _speed = travelled / dt;
        }

        private void Turn(Vector3 direction, float dt, float degreesPerSecond)
        {
            direction = Flat(direction);
            if (direction.sqrMagnitude < .004f) return;
            var target = Quaternion.LookRotation(direction);
            var current = transform.rotation;
            if (current != target) transform.rotation = Quaternion.RotateTowards(current, target, dt * degreesPerSecond);
        }

        private static Vector3 Flat(Vector3 vector) => new Vector3(vector.x, 0f, vector.z);

        private static Vector3 ClosestOnSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 edge = Flat(end - start);
            float lengthSquared = edge.sqrMagnitude;
            if (lengthSquared < .0001f) return start;
            return start + edge * Mathf.Clamp01(Vector3.Dot(Flat(point - start), edge) / lengthSquared);
        }

        private static void SampleNearbyActors()
        {
            if (_sensorFrame == Time.frameCount) return;
            _sensorFrame = Time.frameCount;
            _hasPedestrian = _player && _player.isActiveAndEnabled && !_player.IsDriving;
            // Keep the distance origin current while driving, without enabling pedestrian avoidance.
            _pedestrianPosition = _hasPedestrian ? _player.transform.position : _player ? _player.TrackedTransform.position : default;
            _pedestrianVelocity = _hasPedestrian && _playerBody && _playerBody.enabled ? Flat(_playerBody.velocity) : Vector3.zero;

            var vehicles = CampusVehicle.NearbyCandidates;
            int count = 0;
            for (int i = 0; i < vehicles.Count; ++i)
            {
                var vehicle = vehicles[i];
                if (!vehicle) continue;
                // Registry slots can move on disable. Rebind only when the vehicle or body changes.
                var body = count < Traffic.Count && ReferenceEquals(Traffic[count].Vehicle, vehicle) ? Traffic[count].Body : null;
                if (!body && !vehicle.TryGetComponent(out body)) continue;
                var sample = new VehicleSample(vehicle, body);
                if (count == Traffic.Count) Traffic.Add(sample);
                else Traffic[count] = sample;
                count++;
            }
            if (count < Traffic.Count) Traffic.RemoveRange(count, Traffic.Count - count);
        }

        private static bool TryPedestrianYield(Vector3 position, Vector3 intent, out Vector3 focus, out Vector3 sidestep)
        {
            focus = _pedestrianPosition;
            sidestep = Vector3.zero;
            Vector3 offset = Flat(focus - position);
            if (intent.sqrMagnitude < .01f && _pedestrianVelocity.sqrMagnitude < .04f) return false;
            Vector3 relativeVelocity = _pedestrianVelocity - intent;
            if (!Approaches(offset, relativeVelocity, .72f, .89f)) return false;

            if (Approaches(offset, _pedestrianVelocity, .58f, .76f))
            {
                Vector3 away = -offset;
                if (_pedestrianVelocity.sqrMagnitude > .25f)
                {
                    Vector3 sideways = Vector3.Cross(Vector3.up, _pedestrianVelocity.normalized);
                    away = Vector3.Dot(away, sideways) >= 0f ? sideways : -sideways;
                }
                sidestep = away.normalized;
            }
            return true;
        }

        private static bool Approaches(Vector3 offset, Vector3 relativeVelocity, float horizon, float clearance)
        {
            float speedSquared = relativeVelocity.sqrMagnitude;
            float t = speedSquared > .0001f ? Mathf.Clamp(-Vector3.Dot(offset, relativeVelocity) / speedSquared, 0f, horizon) : 0f;
            return (offset + relativeVelocity * t).sqrMagnitude < clearance * clearance;
        }

        private bool TryVehicleYield(Vector3 position, Vector3 intent, out Vector3 focus, out Vector3 sidestep)
        {
            focus = sidestep = Vector3.zero;
            bool blocked = false;
            foreach (var vehicle in Traffic)
            {
                Vector3 offset = position - vehicle.Position;
                if (Mathf.Abs(offset.y) > NearbyHeight || offset.sqrMagnitude > 22f * 22f) continue;
                bool moving = vehicle.Velocity.sqrMagnitude > .01f;
                if (!moving && intent.sqrMagnitude < .01f) continue;
                float horizon = moving ? 1.45f : .72f;
                bool inVehiclePath = moving && vehicle.Blocks(offset, Vector3.zero, horizon);
                if (!inVehiclePath && !vehicle.Blocks(offset, intent, horizon)) continue;

                focus = vehicle.Position;
                blocked = true;
                if (!inVehiclePath) continue;

                float side = Vector3.Dot(offset - vehicle.Velocity * .48f, vehicle.Right);
                if (Mathf.Abs(side) < .06f) side = (_variant & 1) == 0 ? 1f : -1f;
                sidestep = vehicle.Right * Mathf.Sign(side);
                return true;
            }
            return blocked;
        }

        private readonly struct VehicleSample
        {
            internal readonly CampusVehicle Vehicle;
            internal readonly Rigidbody Body;
            internal readonly Vector3 Position, Velocity, Right;
            private readonly Vector3 _forward;

            internal VehicleSample(CampusVehicle vehicle, Rigidbody body)
            {
                Vehicle = vehicle;
                Body = body;
                vehicle.transform.GetPositionAndRotation(out Position, out var facing);
                Velocity = Flat(body.linearVelocity);
                Right = Flat(facing * Vector3.right).normalized;
                _forward = Vector3.Cross(Right, Vector3.up);
            }

            internal bool Blocks(Vector3 offset, Vector3 pedestrianVelocity, float horizon)
            {
                Vector3 relative = pedestrianVelocity - Velocity;
                float enter = 0f, exit = horizon;
                // Sweep against the oriented shuttle hull, padded by a pedestrian's radius.
                return IntersectsAxis(Vector3.Dot(offset, Right), Vector3.Dot(relative, Right), 1.24f, ref enter, ref exit)
                    && IntersectsAxis(Vector3.Dot(offset, _forward), Vector3.Dot(relative, _forward), 2.32f, ref enter, ref exit);
            }

            private static bool IntersectsAxis(float offset, float speed, float extent, ref float enter, ref float exit)
            {
                if (Mathf.Abs(speed) < .001f) return Mathf.Abs(offset) < extent;
                float a = (-extent - offset) / speed, b = (extent - offset) / speed;
                enter = Mathf.Max(enter, Mathf.Min(a, b));
                exit = Mathf.Min(exit, Mathf.Max(a, b));
                return enter <= exit;
            }
        }

        private enum Role { Student, Guide, Host, Librarian, Volunteer, Photographer, Athlete, Reader, EventCrew, Desk }
        internal enum Activity { Rest, Walk, Jog, Phone, Read, Stretch, Look, CheckList, Festival, Talk, Yield }
        private enum Stop { Start, Middle, End, CampusEvent }

        private readonly struct Routine
        {
            internal readonly Stop Stop;
            internal readonly Activity Primary, Secondary;
            internal readonly float Pace, Dwell;

            internal Routine(Stop stop, Activity primary, Activity secondary, float pace, float dwell)
            {
                Stop = stop;
                Primary = primary;
                Secondary = secondary;
                Pace = pace;
                Dwell = dwell;
            }
        }

        // Each row follows Role order. Columns are afternoon, blue hour, and night.
        private static readonly Routine[,] Schedules =
        {
            // Students wander farther in daylight, then settle near different ends of their routes.
            { new Routine(Stop.Middle, Activity.Phone, Activity.Read, 1.46f, 5.5f),
              new Routine(Stop.End, Activity.Look, Activity.Phone, 1.19f, 8f),
              new Routine(Stop.Start, Activity.Read, Activity.Phone, .99f, 11f) },
            { new Routine(Stop.Start, Activity.CheckList, Activity.Look, 0f, 8f),
              new Routine(Stop.Start, Activity.Look, Activity.CheckList, 0f, 9f),
              new Routine(Stop.Start, Activity.Phone, Activity.CheckList, 0f, 10f) },
            { new Routine(Stop.Start, Activity.CheckList, Activity.Festival, 0f, 9f),
              new Routine(Stop.Start, Activity.Festival, Activity.CheckList, 0f, 8f),
              new Routine(Stop.Start, Activity.Festival, Activity.Phone, 0f, 11f) },
            { new Routine(Stop.Start, Activity.Read, Activity.CheckList, 0f, 10f),
              new Routine(Stop.Start, Activity.CheckList, Activity.Read, 0f, 8f),
              new Routine(Stop.Start, Activity.Read, Activity.Rest, 0f, 13f) },
            { new Routine(Stop.End, Activity.CheckList, Activity.Look, 1.48f, 5.8f),
              new Routine(Stop.CampusEvent, Activity.Festival, Activity.CheckList, 1.25f, 9f),
              new Routine(Stop.CampusEvent, Activity.CheckList, Activity.Festival, 1.06f, 11f) },
            { new Routine(Stop.Middle, Activity.Look, Activity.Phone, 1.33f, 7f),
              new Routine(Stop.End, Activity.Look, Activity.Phone, 1.03f, 13f),
              new Routine(Stop.Start, Activity.Phone, Activity.Look, 1.15f, 9f) },
            { new Routine(Stop.End, Activity.Stretch, Activity.Rest, 2.32f, 5f),
              new Routine(Stop.Middle, Activity.Stretch, Activity.Look, 1.94f, 7f),
              new Routine(Stop.Start, Activity.Stretch, Activity.Phone, 1.15f, 10f) },
            { new Routine(Stop.Start, Activity.Read, Activity.Look, 1.11f, 12f),
              new Routine(Stop.Middle, Activity.Look, Activity.Read, 1.05f, 8f),
              new Routine(Stop.Start, Activity.Read, Activity.Rest, .94f, 14f) },
            { new Routine(Stop.Middle, Activity.CheckList, Activity.Phone, 1.43f, 6f),
              new Routine(Stop.End, Activity.Festival, Activity.CheckList, 1.24f, 10f),
              new Routine(Stop.End, Activity.Festival, Activity.Look, 1.06f, 13f) },
            { new Routine(Stop.Start, Activity.CheckList, Activity.Read, 1.02f, 10f),
              new Routine(Stop.Start, Activity.Look, Activity.CheckList, .98f, 9f),
              new Routine(Stop.Start, Activity.Read, Activity.Phone, .90f, 12f) }
        };

        private static Role FindRole(string name)
        {
            if (string.IsNullOrEmpty(name)) return Role.Student;
            if (name == "徐宁 · 志愿者") return Role.Guide;
            if (name == "许岚 · 校园节协调员") return Role.Host;
            if (name == "沈研 · 图书馆值班同学") return Role.Librarian;
            if (name.Contains("志愿者")) return Role.Volunteer;
            if (name.Contains("摄影社")) return Role.Photographer;
            if (name.Contains("体育社") || name.Contains("慢跑者")) return Role.Athlete;
            if (name.Contains("读者")) return Role.Reader;
            if (name.Contains("学生活动中心")) return Role.EventCrew;
            if (name.Contains("值班") || name.Contains("工作人员")) return Role.Desk;
            return Role.Student;
        }

        private string MissionLine(int progress) => (_role, progress) switch
        {
            (Role.Guide, 0) => "你好！校园节需要帮手，来北入口这边登记就好。",
            (Role.Guide, 1) => "先去翡翠湖图书馆，借阅台上给你留了本校园节纪念册。",
            (Role.Guide, 2) => "纪念册拿到了吧？下一站是湖畔观景台，记得留张合影。",
            (Role.Guide, 3) => "带上纪念册和合影，到东风广场旁的展台找许岚。",
            (Role.Guide, _) => "辛苦啦，展台已经开场。接下来就按你自己的步子逛吧。",
            (Role.Host, 0) => "来帮忙的话，先去北入口找徐宁登记。",
            (Role.Host, 1) => "我先把展牌摆好，你去借阅台领纪念册就行。",
            (Role.Host, 2) => "纪念册齐了，再留一张湖畔合影，我们就能布置展台。",
            (Role.Host, 3) => "这就是交付纪念册和合影的展台，两样都可以交给我。",
            (Role.Host, _) => "展台开场了！纪念册和那张湖畔合影就摆在一起。",
            (Role.Librarian, 0) => "欢迎来借阅台。要领校园节纪念册的话，徐宁在北入口等你。",
            (Role.Librarian, 1) => "纪念册在借阅台这边，我已经替你留好了。",
            (Role.Librarian, 2) => "纪念册可以带走，下一站是湖畔观景台。",
            (Role.Librarian, 3) => "去东风广场旁的展台就能交纪念册和合影，许岚守着展台。",
            (Role.Librarian, _) => "听说展台开场了，欢迎再来借阅台翻翻校园节的留言。",
            _ => null
        };

        private static string FestivalLine(int progress) => progress switch
        {
            0 => "有兴趣帮校园节的话，可以去北入口问问志愿者。",
            1 => "我听说借阅台备了校园节纪念册。",
            2 => "给校园节留影的话，湖畔观景台正对水面。",
            3 => "纪念册和合影都齐了？东风广场旁的展台等着呢。",
            _ => "听说展台开场了，路过广场时可以看看。"
        };

        private string TimeLine()
        {
            if (_indoors)
            {
                return _period switch
                {
                    0 => "下午的大厅挺敞亮，正好看看手上的东西。",
                    1 => "这会儿窗外的光慢慢沉下去了。",
                    _ => "晚上大厅里安静些，进来慢慢看就好。"
                };
            }
            return _period switch
            {
                0 => "趁下午还有阳光，适合慢慢走一段。",
                1 => "路灯刚亮起来，天上还留着一点蓝。",
                _ => "天黑以后路上清静多了，沿着有灯的路慢慢走吧。"
            };
        }

        private string ActivityLine(Activity activity, bool repeat) => activity switch
        {
            Activity.Walk => repeat ? "我等会儿还想沿着这段路走走。" : "我正沿着这条路散步。",
            Activity.Jog => repeat ? "聊完我再慢慢跑一段。" : "我刚在热身，可以停一会儿。",
            Activity.Phone => repeat ? "我刚好把手机收起来了，你说。" : "我在看校园节的消息。",
            Activity.Read => repeat ? "等聊完我再接着看这一页。" : "刚翻了几页，顺手歇一下。",
            Activity.Stretch => repeat ? "活动一下肩膀，等会儿走起来舒服些。" : "我在拉伸，缓一缓就好。",
            Activity.Look when _role == Role.Photographer => repeat ? "等光再变一变，我想看看倒影。" : "我正观察这会儿的光线，找个好看的角度。",
            Activity.Look => repeat ? "你也可以停一停，看看这附近。" : "我在这儿站一会儿，看看周围。",
            Activity.CheckList => repeat ? "清单还有几项，我聊完再接着核对。" : "我刚在核对手上的清单。",
            Activity.Festival => repeat ? "一会儿我再看看展牌上的安排。" : "我在留意校园节这边的安排。",
            Activity.Yield => repeat ? "先把路让出来，我们就在这儿聊。" : "稍等一下，让这边先过去。",
            _ => repeat ? "就在这儿聊几句吧。" : "我刚好在这儿歇会儿。"
        };

        private void Animate(float dt, Vector3 gaze, Vector3 velocity, float turning)
        {
            _frog.NpcPose(dt, velocity, turning, CurrentActivity, gaze);
            bool phone = _frog.CurrentMotion == CampusFrogActor.Motion.Phone;
            bool book = _frog.CurrentMotion == CampusFrogActor.Motion.Read;
            ShowProp(_phone, phone);
            ShowProp(_book, book);
            if (phone && _phone)
                _phone.transform.SetPositionAndRotation(_frog.RightHand.position + _visual.forward * .066f + Vector3.up * .017f,
                    _visual.rotation * Quaternion.Euler(21f, 180f, 0));
            if (book && _book)
                _book.transform.SetPositionAndRotation((_frog.LeftHand.position + _frog.RightHand.position) * .5f + _visual.forward * .048f,
                    _visual.rotation * Quaternion.Euler(33f, 180f, 0));
        }

        private static void ShowProp(GameObject prop, bool visible)
        {
            if (prop && prop.activeSelf != visible) prop.SetActive(visible);
        }

        private bool Uses(Activity activity)
        {
            for (int period = 0; period < 3; ++period)
            {
                var routine = Schedules[(int)_role, period];
                if (routine.Primary == activity || routine.Secondary == activity) return true;
            }
            return false;
        }

        private void BuildProps(CampusModel model, Material frame, Material paper)
        {
            if (Uses(Activity.Phone))
            {
                var phone = CampusModel.Pivot(_visual, "Phone", Vector3.zero);
                if (!CampusRebuiltSite.TryPlace("ResidentPhone", phone, Vector3.zero))
                {
                    var parts = model.Parts(phone);
                    parts.Box(frame, Vector3.zero, new Vector3(.080f, .145f, .021f));
                    parts.Box(paper, new Vector3(0, .005f, .012f), new Vector3(.067f, .116f, .004f));
                    parts.Bake();
                }
                _phone = phone.gameObject;
                _phone.SetActive(false);
            }
            if (Uses(Activity.Read) || Uses(Activity.CheckList))
            {
                var book = CampusModel.Pivot(_visual, "Booklet", Vector3.zero);
                if (!CampusRebuiltSite.TryPlace("ResidentBooklet", book, Vector3.zero))
                {
                    var parts = model.Parts(book);
                    parts.Box(frame, Vector3.zero, new Vector3(.196f, .173f, .025f));
                    parts.Box(paper, new Vector3(0, .004f, .017f), new Vector3(.180f, .158f, .012f));
                    parts.Box(frame, new Vector3(0, .005f, .024f), new Vector3(.008f, .143f, .004f));
                    parts.Bake();
                }
                _book = book.gameObject;
                _book.SetActive(false);
            }
        }

        private void Build(Color clothing, int variant)
        {
            _visual = CampusGeometry.Child(transform, "Milk Frog · NPC").transform;
            _model = new CampusModel();
            _frog = _visual.gameObject.AddComponent<CampusFrogActor>();
            float height = 1.42f + Mathf.Abs(variant % 5) * .035f;
            _frog.Initialize(variant, height);
            if (!_frog.IsInitialized) throw new InvalidOperationException("NPC cannot load the Milk Frog rig.");
            BuildProps(_model, _model.Surface("Cover and frame", Color.Lerp(clothing, CampusMaterials.Paint("283137"), .45f), .27f),
                _model.Surface("Paper", CampusMaterials.Paint("D5C5A7"), .29f));
            _body = gameObject.AddComponent<CharacterController>();
            _body.radius = .31f;
            _body.height = height;
            _body.center = Vector3.up * (_body.height * .5f);
            _body.skinWidth = .027f;
            _body.stepOffset = .20f;
            _body.slopeLimit = 48f;
            _body.minMoveDistance = 0f;
            _combatHealth = gameObject.AddComponent<CampusCombatHealth>();
            _combatHealth.Initialize(CampusCombatTeam.Civilian, 100f);
            if (!_indoors) _impact = CampusImpactReaction.Frog(transform, _body, _initial, height, _body.radius, _frog);
        }
    }
}
