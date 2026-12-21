using UnityEngine;
using FeicuiCampus.Combat;
using Motion = FeicuiCampus.CampusFrogActor.Motion;

namespace FeicuiCampus
{
    [DefaultExecutionOrder(115)]
    internal sealed class CampusMilkFrog : MonoBehaviour, ICampusVehicleImpactTarget
    {
        internal const string DisplayName = "奶蛙";
        private const float Scale = 1.55f;
        private const float WalkSpeed = .34f * Scale;
        private const float InteractionDistance = 2.45f;
        private const float BlendSeconds = .22f;
        private CampusFrogActor _frog;
        private CampusCombatHealth _health;
        private Motion _motion;
        private CampusPlayer _player;
        private CampusImpactReaction _impact;
        private Vector3 _firstStop, _secondStop;
        private bool _towardsSecond = true;
        private bool _playerNear;
        private float _motionTime;
        private float _idleDuration = 3.1f;

        internal bool IsPerforming => _motion == Motion.Laugh;
        internal bool TryBlast(Vector3 contact, Vector3 heading, float force) => _impact != null && _impact.BeginBlast(contact, heading, force);

        /// <summary>F8 campus reset: stand the mascot back up after a blast.</summary>
        internal void ResetFromBlast()
        {
            if (!_health || (!_health.IsDown && _impact?.Active != true)) return;
            _impact?.Cancel();
            _health.ResetHealth();
            _health.InImpact = false;
        }

        internal static CampusMilkFrog Create(Transform parent, CampusPlayer player)
        {
            var root = new GameObject(DisplayName);
            root.transform.SetParent(parent, false);
            Vector3 first = CampusSitePlan.Gate + new Vector3(-16.35f, .048f, 10.85f);
            Vector3 second = first + Vector3.back * 3.55f;
            root.transform.SetPositionAndRotation(first, Quaternion.Euler(0f, 37f, 0f));

            var actor = root.AddComponent<CampusMilkFrog>();
            actor._player = player;
            actor._firstStop = first;
            actor._secondStop = second;
            var shape = root.AddComponent<CapsuleCollider>();
            shape.center = Vector3.up * .775f;
            shape.radius = .32f;
            shape.height = 1.55f;
            actor._frog = root.AddComponent<CampusFrogActor>();
            actor._frog.Initialize(53, Scale);
            actor._health = root.AddComponent<CampusCombatHealth>();
            actor._health.Initialize(CampusCombatTeam.Civilian, 100f);
            actor._impact = CampusImpactReaction.Frog(root.transform, shape, first, shape.height, shape.radius, actor._frog);
            return actor;
        }

        internal bool IsWithinReach(Vector3 point) => isActiveAndEnabled &&
            _impact?.Active != true && !_health.IsDown && Time.time - _health.LastHit > .96f && (point - transform.position).sqrMagnitude <= InteractionDistance * InteractionDistance;

        internal void PerformFor(Vector3 point)
        {
            if (!IsWithinReach(point) || IsPerforming) return;
            _playerNear = true;
            Face(point, 32f);
            Play(Motion.Laugh);
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f || !_frog.IsInitialized || _impact?.Active == true) return;
            if (_health.ReactToTag(_player, _frog, delta))
            {
                Play(Motion.Idle);
                return;
            }
            _motionTime += delta;
            float nearDistance = _playerNear ? 6f : 4.9f;
            Transform root = transform;
            root.GetPositionAndRotation(out var before, out var facing);
            Vector3 observer = _player ? _player.TrackedTransform.position : before;
            float distanceSq = (observer - before).sqrMagnitude;
            bool near = _player && !_player.IsMounted && !_player.IsSwimming && distanceSq <= nearDistance * nearDistance;
            if (near && !_playerNear && _motion != Motion.Laugh) Play(Motion.Wave);
            _playerNear = near;

            if (_motion is Motion.Wave or Motion.Laugh)
            {
                if (near) Face(observer, 240f * delta);
                if (_motionTime >= (_motion == Motion.Wave ? 2.6f : 5.2f)) Play(Motion.Idle);
            }
            else if (near)
            {
                Face(observer, 240f * delta);
                Play(Motion.Idle);
            }
            else if (_motion == Motion.Idle && _motionTime >= _idleDuration)
            {
                Play(Motion.Walk);
            }

            if (_motion == Motion.Walk)
            {
                Vector3 target = _towardsSecond ? _secondStop : _firstStop;
                float angle = Face(target, 270f * delta);
                if (angle < 46f)
                {
                    float walkRate = Mathf.Clamp01(_motionTime / BlendSeconds) * Mathf.InverseLerp(46f, 12f, angle);
                    transform.position = Vector3.MoveTowards(transform.position, target, WalkSpeed * walkRate * delta);
                }
                if ((target - transform.position).sqrMagnitude < .0004f)
                {
                    _towardsSecond = !_towardsSecond;
                    _idleDuration = _towardsSecond ? 4.5f : 2.8f;
                    Play(Motion.Idle);
                }
            }
            bool priority = near || _motion is Motion.Wave or Motion.Laugh || Time.time - _health.LastHit < .96f;
            if (_frog.TryPopulationStep(root, new Pose(before, facing), delta, distanceSq, priority,
                    out float elapsed, out var velocity, out float turning))
                _frog.MascotPose(_motion, elapsed, velocity, turning);
        }

        private float Face(Vector3 point, float turn)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < .0001f) return 0f;
            Quaternion rotation = Quaternion.LookRotation(direction);
            Quaternion current = transform.rotation;
            if (current == rotation) return 0f;
            Quaternion next = Quaternion.RotateTowards(current, rotation, turn);
            transform.rotation = next;
            return Quaternion.Angle(next, rotation);
        }

        private void Play(Motion motion)
        {
            if (motion == _motion) return;
            _motion = motion;
            _motionTime = 0;
        }

        bool ICampusVehicleImpactTarget.TryVehicleImpact(Collider vehicle, Vector3 point, Vector3 heading, float closingSpeed)
        {
            if (_impact == null || !_impact.Begin(vehicle, point, heading, closingSpeed)) return false;
            _health.InImpact = true;
            Play(Motion.Idle);
            return true;
        }

        private void LateUpdate()
        {
            if (!_impact.Active) return;
            _impact.Tick();
            if (!_impact.Active) _health.InImpact = false;
        }

        private void OnDisable()
        {
            _impact?.Cancel();
            if (_health) _health.InImpact = false;
        }
    }
}
