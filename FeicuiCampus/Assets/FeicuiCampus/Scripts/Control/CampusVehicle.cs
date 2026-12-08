using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    public sealed class CampusVehicle : MonoBehaviour
    {
        internal const float WheelRadius = 0.322f;
        internal const float AxleOffset = 1.21f;
        private const float Suspension = 0.19f;
        private const float HalfTrack = 0.792f;
        private const float ForwardLimit = 11.8f;
        private const float ReverseLimit = 4.1f;
        private static readonly List<CampusVehicle> Active = new();
        private readonly Wheel[] wheels = new Wheel[4];
        private Rigidbody body;
        private CampusShuttleModel model;
        private CampusVelaModel vela;
        private const string VelaLabel = "VELA GT";
        private float throttle;
        private float steer;
        private float steeringAngle;
        private bool handbrake;
        private bool brakeLights;
        private bool substepsConfigured;

        public static CampusVehicle Create(Transform parent, Vector3 position, Quaternion rotation, Color paint, string label)
        {
            string displayName = string.IsNullOrWhiteSpace(label) ? "Feicui Loop E1" : label.Trim();
            return Create(parent, position, rotation, paint, displayName, null);
        }

        internal static CampusVehicle CreateVela(Transform parent, Vector3 position, Quaternion rotation, CampusVelaModel prefab)
        {
            return Create(parent, position, rotation, default, VelaLabel, prefab);
        }

        private static CampusVehicle Create(Transform parent, Vector3 position, Quaternion rotation, Color paint,
            string displayName, CampusVelaModel prefab)
        {
            var host = new GameObject(displayName);
            host.SetActive(false);
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(position, rotation);
            var vehicle = host.AddComponent<CampusVehicle>();
            vehicle.Initialize(paint, displayName, prefab);
            host.SetActive(true);
            return vehicle;
        }

        internal static IReadOnlyList<CampusVehicle> NearbyCandidates => Active;
        internal CampusPlayer Driver { get; private set; }
        internal string BoardPrompt { get; private set; }
        private bool Initialized => body != null && wheels[0].Contact != null;
        internal bool HasOpeningDoors => vela != null;
        internal bool Boardable => isActiveAndEnabled && Initialized && Driver == null && SpeedKph < 3f;
        internal float SpeedKph
        {
            get
            {
                if (body == null) return 0f;
                Vector3 velocity = body.linearVelocity;
                return new Vector2(velocity.x, velocity.z).magnitude * 3.6f;
            }
        }

        private void Initialize(Color paint, string label, CampusVelaModel prefab)
        {
            BoardPrompt = prefab != null ? "E  ·  驾驶 " + label + "  /  F 开关门" : "E  ·  驾驶校园电车";
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = prefab != null ? 1350f : 960f;
            body.linearDamping = 0.13f;
            body.angularDamping = 0.7f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = 4.2f;

            if (prefab != null)
            {
                vela = Instantiate(prefab, transform, false);
                AddHull(new Vector3(0f, 0.500f, 0.01f), new Vector3(1.72f, 0.52f, 4.27f));
                AddHull(new Vector3(0f, 0.985f, -0.34f), new Vector3(1.36f, 0.50f, 1.91f));
            }
            else
            {
                AddHull(new Vector3(0f, 0.641f, 0.002f), new Vector3(1.76f, 0.55f, 3.94f));
                AddHull(new Vector3(0f, 1.23f, -0.166f), new Vector3(1.43f, 0.846f, 2.20f));
                model = new CampusShuttleModel(transform, paint);
            }

            float travel = vela != null ? 0.115f : Suspension;
            for (int i = 0; i < wheels.Length; i++)
            {
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                var position = vela != null ? vela.WheelCenter(i)
                    : new Vector3(side * HalfTrack, WheelRadius, front ? AxleOffset : -AxleOffset);
                Transform visual = model?.MakeWheel(transform, position);
                Transform suspension = CampusModel.Pivot(transform, "Wheel suspension", position + Vector3.up * (travel * 0.5f));
                var contact = suspension.gameObject.AddComponent<WheelCollider>();
                contact.radius = vela != null ? position.y : WheelRadius;
                contact.mass = vela != null ? 24f : 28f;
                contact.suspensionDistance = travel;
                contact.forceAppPointDistance = vela != null ? 0.21f : 0.29f;
                contact.suspensionSpring = vela != null
                    ? new JointSpring { spring = 62000f, damper = 5400f, targetPosition = 0.53f }
                    : new JointSpring { spring = 27000f, damper = 3900f, targetPosition = 0.55f };
                contact.sidewaysFriction = TireCurve(1.42f);
                contact.forwardFriction = TireCurve(1.25f);
                contact.brakeTorque = 2100f;
                wheels[i] = new Wheel(contact, visual, front);
            }

            body.centerOfMass = vela != null ? new Vector3(0f, 0.35f, 0.015f) : new Vector3(0f, 0.48f, -0.064f);
        }

        private static WheelFrictionCurve TireCurve(float stiffness)
        {
            return new WheelFrictionCurve
            {
                extremumSlip = 0.29f,
                extremumValue = 1f,
                asymptoteSlip = 0.62f,
                asymptoteValue = 0.72f,
                stiffness = stiffness
            };
        }

        private void AddHull(Vector3 center, Vector3 size)
        {
            var shape = gameObject.AddComponent<BoxCollider>();
            shape.center = center;
            shape.size = size;
        }

        private void OnEnable()
        {
            if (Initialized)
                Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            Driver = null;
            SetPedals(Vector2.zero, false);
        }

        private void OnDestroy() => model?.Release();

        internal Vector3 NearDoor(Vector3 playerPosition)
        {
            int side = DoorSide(playerPosition);
            return transform.TransformPoint(vela != null ? new Vector3(side * 0.93f, 0.70f, -0.17f)
                : new Vector3(side * 0.94f, 0.85f, 0.22f));
        }

        private int DoorSide(Vector3 position) => transform.InverseTransformPoint(position).x < 0f ? -1 : 1;

        internal bool ToggleDoor(Vector3 reach)
        {
            if (vela == null || !Boardable) return false;
            vela.ToggleDoor(DoorSide(reach));
            return true;
        }

        internal void OpenExitDoor(Vector3 exitPosition)
        {
            Vector3 localExit = transform.InverseTransformPoint(exitPosition);
            if (vela != null && Mathf.Abs(localExit.x) > 1f && Mathf.Abs(localExit.z) < 1.8f)
                vela.OpenForAccess(DoorSide(exitPosition), false);
        }

        internal bool TryBoard(CampusPlayer player)
        {
            if (!Boardable)
                return false;

            Driver = player;
            if (vela != null)
                vela.OpenForAccess(DoorSide(player.transform.position), true);
            body.WakeUp();
            return true;
        }

        internal void Park(CampusPlayer player)
        {
            if (Driver != player)
                return;

            Driver = null;
            vela?.CloseDoors();
            SetPedals(Vector2.zero, false);
            // Exiting always parks promptly, keeping a moving chassis away from the exit spot.
            body.linearVelocity = Vector3.Project(body.linearVelocity, Vector3.up);
            body.angularVelocity = Vector3.zero;
            foreach (Wheel wheel in wheels)
            {
                wheel.Contact.motorTorque = 0f;
                wheel.Contact.brakeTorque = 2100f;
            }
        }

        internal void SetPedals(Vector2 input, bool brake)
        {
            steer = input.x;
            throttle = input.y;
            handbrake = brake;
        }

        private void FixedUpdate()
        {
            if (!Initialized) return;
            if (!substepsConfigured)
            {
                wheels[0].Contact.ConfigureVehicleSubsteps(5f, 5, 3);
                substepsConfigured = true;
            }

            float forward = Vector3.Dot(body.linearVelocity, transform.forward);
            float speed = Mathf.Abs(forward);
            float forwardLimit = vela != null ? 15f : ForwardLimit;
            float limit = throttle < 0f ? ReverseLimit : forwardLimit;
            bool parked = Driver == null || !Driver.ControlsEnabled || (vela != null && !vela.DoorsClosed);
            bool changingDirection = throttle * forward < -0.65f;
            float steerMax = Mathf.Lerp(34f, 10f, Mathf.InverseLerp(2.8f, forwardLimit, speed));
            steeringAngle = Mathf.MoveTowards(steeringAngle, parked ? 0f : steer * steerMax, 142f * Time.fixedDeltaTime);
            float motor = parked || handbrake || changingDirection
                ? 0f
                : throttle * (1f - Mathf.InverseLerp(limit * 0.78f, limit, speed));
            float brake = changingDirection ? 1350f : Mathf.Abs(throttle) < 0.01f ? 34f : 0f;
            float allowedSpeed = forward < 0f ? ReverseLimit : forwardLimit;
            brake = Mathf.Max(brake, (speed - allowedSpeed - 0.25f) * 210f);

            foreach (Wheel wheel in wheels)
            {
                WheelCollider contact = wheel.Contact;
                if (wheel.Front)
                    contact.steerAngle = steeringAngle;
                float torque = vela != null ? (wheel.Front ? 250f : 670f) : (wheel.Front ? 490f : 355f);
                contact.motorTorque = motor * torque;
                contact.brakeTorque = parked ? 2100f : handbrake ? (wheel.Front ? 720f : 2500f) : brake;
                WheelFrictionCurve lateral = contact.sidewaysFriction;
                float grip = !parked && handbrake && !wheel.Front ? 0.88f : 1.42f;
                if (lateral.stiffness != grip)
                {
                    lateral.stiffness = grip;
                    contact.sidewaysFriction = lateral;
                }
            }

            bool showBrake = !parked && (handbrake || changingDirection || brake > 210f);
            if (brakeLights != showBrake)
            {
                brakeLights = showBrake;
                model?.BrakeLights(showBrake);
                vela?.BrakeLights(showBrake);
            }
        }

        private void LateUpdate()
        {
            if (!Initialized) return;

            // Wheel poses are in physics space. Remap them onto the interpolated chassis for rendering.
            Vector3 physicsPosition = body.position;
            Quaternion toRender = transform.rotation * Quaternion.Inverse(body.rotation);
            for (int i = 0; i < wheels.Length; i++)
            {
                Wheel wheel = wheels[i];
                wheel.Contact.GetWorldPose(out Vector3 position, out Quaternion rotation);
                Vector3 visiblePosition = transform.position + toRender * (position - physicsPosition);
                Quaternion visibleRoll = toRender * rotation;
                if (vela != null)
                {
                    Quaternion visibleSteering = transform.rotation * Quaternion.Euler(0f, wheel.Contact.steerAngle, 0f);
                    vela.PoseWheel(i, visiblePosition, visibleRoll, visibleSteering);
                }
                else
                    wheel.Visual.SetPositionAndRotation(visiblePosition, visibleRoll);
            }
        }

        private readonly struct Wheel
        {
            internal readonly WheelCollider Contact;
            internal readonly Transform Visual;
            internal readonly bool Front;

            internal Wheel(WheelCollider contact, Transform visual, bool front)
            {
                Contact = contact;
                Visual = visual;
                Front = front;
            }
        }
    }
}

