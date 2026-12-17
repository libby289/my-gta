using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    internal sealed class CampusBicycle : MonoBehaviour
    {
        internal const float WheelRadius = .355f;
        internal const float HalfWheelbase = .59f;
        private const float Wheelbase = 2f * HalfWheelbase;
        private const float ForwardLimit = 7f; // m/s
        private const float ReverseLimit = 1.45f;
        private const float Acceleration = 3.4f;
        private const float CoastDeceleration = 1.3f;
        private const float BrakeDeceleration = 9.5f;
        private const float MaxSteerAtRest = 37f;
        private const float MaxSteerAtSpeed = 14f;
        private const float SteeringRate = 220f; // degrees/s
        private const float MaxSweepStep = .075f;
        private const float StopMargin = .018f;
        private const float GroundLift = .03f; // The road ribbons sit slightly above the terrain collider.
        private const float SpawnReach = .65f;
        private const float GroundProbeHeadroom = .25f;
        private const float MaxRise = .11f;
        private const float MaxDrop = .20f;
        private const float MaxPitch = 22f;
        private const float MinFloorNormalY = .9272f; // cos(22 degrees)
        private const int QueryLayers = Physics.DefaultRaycastLayers;
        private const QueryTriggerInteraction QueryTriggers = QueryTriggerInteraction.Ignore;

        private static readonly List<CampusBicycle> Active = new();
        internal static IReadOnlyList<CampusBicycle> NearbyCandidates { get; } = Active.AsReadOnly();

        private readonly BoxCollider[] hull = new BoxCollider[2];
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private readonly Collider[] overlaps = new Collider[24];
        private Rigidbody body;
        private CampusBicycleModel model;
        private bool placed;
        private float throttle, steering, speed;
        private bool brake;
        private AnimationPose previousAnimation, animation;

        internal bool IsRidden { get; private set; }
        internal bool Boardable => isActiveAndEnabled && placed && !IsRidden;
        internal Transform Seat => model.Seat;
        // World-space IK contacts after Update: -1 left, +1 right. Pedal is the level platform's spindle.
        internal Vector3 Pedal(int side) => model.Pedal(side);
        internal Vector3 Grip(int side) => model.Grip(side);
        internal float SpeedKph => Mathf.Abs(speed) * 3.6f;
        // [0, 2π). The right pedal is forward at zero, then moves down as phase increases.
        internal float PedalPhase => BlendPhase(previousAnimation.Crank, animation.Crank, FrameBlend) * Mathf.Deg2Rad;

        internal static CampusBicycle Create(Transform parent, Vector3 position, Quaternion rotation, Color color)
        {
            var host = new GameObject("Feicui campus bicycle");
            host.SetActive(false);
            host.transform.SetPositionAndRotation(position, rotation);
            host.transform.SetParent(parent, true); // Preserve metre-scale geometry under a scaled campus root.
            var bike = host.AddComponent<CampusBicycle>();
            bike.Initialize(color);
            host.SetActive(true);
            return bike;
        }

        private void Initialize(Color color)
        {
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            model = new CampusBicycleModel(transform, color);
            // Keep the original ground clearance. Only the raised cockpit needs a taller upper envelope.
            hull[0] = AddHull(new Vector3(0f, .449f, 0f), new Vector3(.55f, .60f, 1.96f));
            hull[1] = model.HasRaisedControls
                ? AddHull(new Vector3(0f, 1.013f, .006f), new Vector3(.72f, .676f, 1.55f))
                : AddHull(new Vector3(0f, .955f, .006f), new Vector3(.70f, .56f, 1.55f));
        }

        private BoxCollider AddHull(Vector3 center, Vector3 size)
        {
            var collider = gameObject.AddComponent<BoxCollider>();
            collider.center = center;
            collider.size = size;
            return collider;
        }

        private void OnEnable()
        {
            if (body != null)
                Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            placed = false;
            Disembark();
        }

        private void OnDestroy() => model?.Release();

        internal void Board()
        {
            if (Boardable)
                IsRidden = true;
        }

        internal void Disembark()
        {
            IsRidden = false;
            throttle = steering = speed = 0f;
            brake = false;
        }

        internal void SetInput(float throttle, float steering, bool brake)
        {
            if (!IsRidden)
                return;

            this.throttle = NormalizeAxis(throttle);
            this.steering = NormalizeAxis(steering);
            this.brake = brake;
        }

        private static float NormalizeAxis(float value) => float.IsNaN(value) || Mathf.Abs(value) < .035f
            ? 0f : Mathf.Clamp(value, -1f, 1f);

        private void FixedUpdate()
        {
            if (body == null)
                return;

            previousAnimation = animation;
            if (!placed)
            {
                // The campus builds its static colliders at runtime, so settle once they are queryable.
                float yaw = body.rotation.eulerAngles.y;
                if (TrySurfacePose(body.position, yaw, 0f, SpawnReach, SpawnReach, out RidePose initial)
                    && HullClear(initial))
                {
                    body.position = initial.Position;
                    body.rotation = initial.Rotation;
                    placed = true;
                }
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (IsRidden)
                UpdateSpeed(dt);

            float maxSteer = Mathf.Lerp(MaxSteerAtRest, MaxSteerAtSpeed, Mathf.Abs(speed) / ForwardLimit);
            animation.Steering = Mathf.MoveTowards(animation.Steering, steering * maxSteer, SteeringRate * dt);
            if (speed == 0f)
                return;

            Quaternion rotation = body.rotation;
            Vector3 angles = rotation.eulerAngles;
            var current = new RidePose(body.position, angles.y, Mathf.DeltaAngle(0f, angles.x));
            float travel = speed * dt;
            int steps = Mathf.CeilToInt(Mathf.Abs(travel) / MaxSweepStep);
            float stride = travel / steps;
            float steerRadians = animation.Steering * Mathf.Deg2Rad;
            float yawDelta = stride * Mathf.Tan(steerRadians) / Wheelbase * Mathf.Rad2Deg;
            int moved = 0;
            for (; moved < steps; moved++)
            {
                // Integrate around the rear wheel. The frame follows the rear contact through the turn.
                float yaw = current.Yaw + yawDelta;
                Vector3 oldForward = Forward(current.Yaw);
                Vector3 newForward = Forward(yaw);
                Vector3 next = current.Position + Forward(current.Yaw + yawDelta * .5f) * stride
                    + (newForward - oldForward) * HalfWheelbase;

                if (!TrySurfacePose(next, yaw, current.Pitch, MaxRise, MaxDrop, out RidePose candidate)
                    || !CanMove(current, candidate))
                {
                    speed = 0f;
                    break;
                }

                float rearRollDelta = stride / (WheelRadius * Mathf.Cos(candidate.Pitch * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
                animation.RearWheel = Mathf.Repeat(animation.RearWheel + rearRollDelta, 360f);
                animation.FrontWheel = Mathf.Repeat(animation.FrontWheel + rearRollDelta / Mathf.Cos(steerRadians), 360f);
                if (!brake && throttle * stride > 0f)
                    animation.Crank = Mathf.Repeat(animation.Crank + rearRollDelta / CampusBicycleModel.DriveRatio, 360f);
                current = candidate;
            }

            if (moved > 0)
                body.Move(current.Position, current.Rotation);
        }

        private void UpdateSpeed(float dt)
        {
            if (brake || speed * throttle < 0f)
            {
                speed = Mathf.MoveTowards(speed, 0f, BrakeDeceleration * dt);
                return;
            }

            float target = throttle * (throttle >= 0f ? ForwardLimit : ReverseLimit);
            float rate = Mathf.Abs(target) > Mathf.Abs(speed) ? Acceleration : CoastDeceleration;
            speed = Mathf.MoveTowards(speed, target, rate * dt);
        }

        private bool TrySurfacePose(Vector3 at, float yaw, float oldPitch, float rise, float drop, out RidePose pose)
        {
            pose = default;
            Vector3 center = at - Vector3.up * GroundLift;
            Vector3 axle = Forward(yaw) * HalfWheelbase;
            axle.y = -Mathf.Tan(oldPitch * Mathf.Deg2Rad) * HalfWheelbase;
            if (!TryGround(center + axle, rise, drop, out float front)
                || !TryGround(center - axle, rise, drop, out float rear))
                return false;

            float pitch = -Mathf.Atan2(front - rear, Wheelbase) * Mathf.Rad2Deg;
            if (Mathf.Abs(pitch) > MaxPitch)
                return false;

            // Also require support between the wheels so the bike cannot bridge a drop or a gap.
            center.y = (front + rear) * .5f;
            if (!TryGround(center, MaxRise, MaxDrop, out _))
                return false;

            at.y = center.y + GroundLift;
            pose = new RidePose(at, yaw, pitch);
            return true;
        }

        private bool TryGround(Vector3 at, float rise, float drop, out float height)
        {
            height = float.NegativeInfinity;
            // Start above small steps so a tall riser cannot hide its top and expose the lower ground.
            float probeRise = rise + GroundProbeHeadroom;
            int count = Physics.RaycastNonAlloc(at + Vector3.up * probeRise, Vector3.down, hits, probeRise + drop,
                QueryLayers, QueryTriggers);
            if (count == hits.Length)
                return false;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                Collider surface = hit.collider;
                if (surface != null && surface.attachedRigidbody == null && !(surface is CharacterController)
                    && !surface.transform.IsChildOf(transform) && hit.normal.y >= MinFloorNormalY)
                    height = Mathf.Max(height, hit.point.y);
            }

            if (float.IsNegativeInfinity(height) || height > at.y + rise)
                return false;

            // LakeDistance describes the shore in plan. A real deck above the water is still dry.
            return height > CampusLayout.WaterHeight + .02f || CampusLayout.LakeDistance(at) >= 0f;
        }

        private bool CanMove(RidePose from, RidePose to)
        {
            Quaternion fromRotation = from.Rotation;
            Quaternion toRotation = to.Rotation;
            foreach (BoxCollider shape in hull)
            {
                Vector3 center = from.Position + fromRotation * shape.center;
                Vector3 target = to.Position + toRotation * shape.center;
                Vector3 halfSize = shape.size * .5f;
                Vector3 move = target - center;
                float distance = move.magnitude;
                if (distance > .0001f)
                {
                    int count = Physics.BoxCastNonAlloc(center, halfSize, move / distance, hits,
                        fromRotation, distance + StopMargin, QueryLayers, QueryTriggers);
                    if (count == hits.Length)
                        return false;
                    for (int i = 0; i < count; i++)
                        if (IsObstacle(hits[i].collider))
                            return false;
                }

                // A translational cast cannot include the change in hull rotation.
                if (!BoxClear(target, halfSize, toRotation))
                    return false;
            }
            return true;
        }

        private bool HullClear(RidePose pose)
        {
            Quaternion rotation = pose.Rotation;
            foreach (BoxCollider shape in hull)
                if (!BoxClear(pose.Position + rotation * shape.center, shape.size * .5f, rotation))
                    return false;
            return true;
        }

        private bool BoxClear(Vector3 center, Vector3 halfSize, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(center, halfSize, overlaps, rotation, QueryLayers, QueryTriggers);
            if (count == overlaps.Length)
                return false;
            for (int i = 0; i < count; i++)
                if (IsObstacle(overlaps[i]))
                    return false;
            return true;
        }

        private bool IsObstacle(Collider other) => other != null && other.attachedRigidbody != body
            && !other.transform.IsChildOf(transform);

        private void Update()
        {
            if (model == null)
                return;

            float blend = FrameBlend;
            model.SetPose(Mathf.Lerp(previousAnimation.Steering, animation.Steering, blend),
                BlendPhase(previousAnimation.FrontWheel, animation.FrontWheel, blend),
                BlendPhase(previousAnimation.RearWheel, animation.RearWheel, blend),
                BlendPhase(previousAnimation.Crank, animation.Crank, blend));
        }

        private static float FrameBlend => Mathf.Clamp01((float)(Time.timeAsDouble - Time.fixedTimeAsDouble)
            / Time.fixedDeltaTime);
        private static float BlendPhase(float from, float to, float blend) =>
            Mathf.Repeat(Mathf.LerpAngle(from, to, blend), 360f);
        private static Vector3 Forward(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        private readonly struct RidePose
        {
            internal readonly Vector3 Position;
            internal readonly float Yaw, Pitch;
            internal Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0f);

            internal RidePose(Vector3 position, float yaw, float pitch) => (Position, Yaw, Pitch) = (position, yaw, pitch);
        }

        private struct AnimationPose
        {
            internal float Steering, FrontWheel, RearWheel, Crank;
        }
    }
}
