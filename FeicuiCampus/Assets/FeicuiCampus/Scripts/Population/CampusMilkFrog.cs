using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace FeicuiCampus
{
    [DefaultExecutionOrder(115)]
    internal sealed class CampusMilkFrog : MonoBehaviour
    {
        internal const string DisplayName = "奶蛙";
        private const string ModelPath = "Rebuild/MilkFrog/MilkFrog";
        private const float Scale = 1.55f;
        private const float WalkSpeed = .34f * Scale;
        private const float InteractionDistance = 2.45f;
        private const float BlendSeconds = .22f;
        private const int ClipCount = 4;

        private enum Motion { Idle, Walk, Wave, Laugh }

        private readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[ClipCount];
        private readonly float[] _durations = new float[ClipCount];
        private readonly float[] _times = new float[ClipCount];
        private readonly float[] _startWeights = new float[ClipCount];
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private Motion _motion;
        private CampusPlayer _player;
        private Vector3 _firstStop, _secondStop;
        private bool _towardsSecond = true;
        private bool _playerNear;
        private float _motionTime, _blendTime;
        private float _idleDuration = 3.1f;

        internal bool IsPerforming => _motion == Motion.Laugh;

        internal static CampusMilkFrog Create(Transform parent, CampusPlayer player)
        {
            var model = Resources.Load<GameObject>(ModelPath);
            var material = Resources.Load<Material>(ModelPath + "_Skin");
            var clips = new AnimationClip[ClipCount];
            foreach (var clip in Resources.LoadAll<AnimationClip>(ModelPath))
            {
                // Blender names the FBX takes using the armature and action names.
                string name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                if (Enum.TryParse(name, true, out Motion motion) && (int)motion < ClipCount && (int)motion >= 0)
                    clips[(int)motion] = clip;
            }
            if (!model || !material || Array.Exists(clips, clip => !clip || clip.length <= 0f))
            {
                Debug.LogWarning("The Milk Frog NPC is missing its model, material, or an animation clip.");
                return null;
            }

            var root = new GameObject(DisplayName);
            root.transform.SetParent(parent, false);
            Vector3 first = CampusSitePlan.Gate + new Vector3(-6.66f, .048f, 10.85f);
            Vector3 second = first + Vector3.back * 3.55f;
            root.transform.SetPositionAndRotation(first, Quaternion.Euler(0f, 37f, 0f));

            var visual = Object.Instantiate(model, root.transform, false);
            visual.name = "Milk Frog · Blender skin";
            visual.transform.localScale *= Scale;
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var renderer = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            var animator = visual.GetComponentInChildren<Animator>();
            if (!renderer || !animator)
            {
                Debug.LogWarning("The Milk Frog FBX requires an imported skin and a generic Animator.");
                Object.Destroy(root);
                return null;
            }

            renderer.sharedMaterial = material;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var actor = root.AddComponent<CampusMilkFrog>();
            actor._player = player;
            actor._firstStop = first;
            actor._secondStop = second;
            actor.Bind(animator, clips);
            return actor;
        }

        private void Bind(Animator animator, AnimationClip[] clips)
        {
            _graph = PlayableGraph.Create("Milk Frog animations");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, ClipCount);
            for (int i = 0; i < ClipCount; i++)
            {
                var playable = AnimationClipPlayable.Create(_graph, clips[i]);
                playable.SetApplyFootIK(false);
                playable.SetSpeed(0d);
                _clips[i] = playable;
                _durations[i] = clips[i].length;
                _graph.Connect(playable, 0, _mixer, i);
                _mixer.SetInputWeight(i, i == (int)Motion.Idle ? 1f : 0f);
            }
            AnimationPlayableOutput.Create(_graph, "Milk Frog", animator).SetSourcePlayable(_mixer);
            _graph.Play();
            _blendTime = BlendSeconds;
            _graph.Evaluate(0f);
        }

        internal bool IsWithinReach(Vector3 point) => isActiveAndEnabled &&
            (point - transform.position).sqrMagnitude <= InteractionDistance * InteractionDistance;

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
            if (delta <= 0f || !_graph.IsValid()) return;
            _motionTime += delta;
            float nearDistance = _playerNear ? 6f : 4.9f;
            bool near = _player && !_player.IsMounted && !_player.IsSwimming &&
                        (_player.transform.position - transform.position).sqrMagnitude <= nearDistance * nearDistance;
            if (near && !_playerNear && _motion != Motion.Laugh) Play(Motion.Wave);
            _playerNear = near;

            float walkRate = 0f;
            if (_motion is Motion.Wave or Motion.Laugh)
            {
                if (near) Face(_player.transform.position, 240f * delta);
                if (_motionTime >= _durations[(int)_motion]) Play(Motion.Idle);
            }
            else if (near)
            {
                Face(_player.transform.position, 240f * delta);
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
                    walkRate = Mathf.Clamp01(_motionTime / BlendSeconds) * Mathf.InverseLerp(46f, 12f, angle);
                    transform.position = Vector3.MoveTowards(transform.position, target, WalkSpeed * walkRate * delta);
                }
                if ((target - transform.position).sqrMagnitude < .0004f)
                {
                    _towardsSecond = !_towardsSecond;
                    _idleDuration = _towardsSecond ? 4.5f : 2.8f;
                    Play(Motion.Idle);
                }
            }
            Evaluate(delta, walkRate);
        }

        private float Face(Vector3 point, float turn)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < .0001f) return 0f;
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, turn);
            return Quaternion.Angle(transform.rotation, rotation);
        }

        private void Play(Motion motion)
        {
            if (motion == _motion) return;
            for (int i = 0; i < ClipCount; i++) _startWeights[i] = _mixer.GetInputWeight(i);
            _motion = motion;
            _motionTime = _blendTime = _times[(int)motion] = 0f;
        }

        private void Evaluate(float delta, float walkRate)
        {
            _blendTime += delta;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blendTime / BlendSeconds));
            for (int i = 0; i < ClipCount; i++)
            {
                float weight = Mathf.Lerp(_startWeights[i], i == (int)_motion ? 1f : 0f, blend);
                _mixer.SetInputWeight(i, weight);
                if (weight <= 0f) continue;
                _times[i] += delta * (i == (int)Motion.Walk ? walkRate : 1f);
                _times[i] = i <= (int)Motion.Walk ? Mathf.Repeat(_times[i], _durations[i]) : Mathf.Min(_times[i], _durations[i]);
                _clips[i].SetTime(_times[i]);
            }
            _graph.Evaluate(0f);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
