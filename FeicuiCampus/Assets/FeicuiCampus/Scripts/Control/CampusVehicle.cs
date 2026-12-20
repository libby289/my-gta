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
        private const float ShuttleForwardLimit = 11.8f;
        private const float ReverseLimit = 4.1f;
        internal const float VelaTopSpeedKph = 200f;
        private const float VelaWheelbase = 2.88f;
        private const float VelaMaxSteer = 40f;
        private const float VelaCornerAcceleration = 16f;
        private const float VelaTireGrip = 1.68f;
        private const float VelaForwardLimit = VelaTopSpeedKph / 3.6f;
        internal const float ExitSpeedKph = 4f;
        private const float ImpactThreshold = 40f / 3.6f; // m/s, exclusive
        private static readonly List<CampusVehicle> Active = new();
        private readonly Wheel[] wheels = new Wheel[4];
        private RaycastHit[] impactHits = new RaycastHit[24];
        private readonly List<(RaycastHit Hit, ICampusVehicleImpactTarget Target)> impactCandidates = new();
        private readonly HashSet<ICampusVehicleImpactTarget> stepTargets = new();
        private BoxCollider primaryHull;
        private Light[] headlights;
        private float stepSpeed;
        private Vector3 stepDirection;
        private int campusPeriod;
        private Rigidbody body;
        private CampusShuttleModel model;
        private CampusVelaModel vela;
        private const string VelaLabel = "VELA GT";
        private float throttle;
        private float steer;
        private float steeringAngle;
        private float previousSteering;
        private float cornerLoad;
        private bool handbrake;
        private bool brakeLights;
        private bool substepsConfigured;
        private Pose stepStart;
        private bool wheelStepPending;
        private bool parkedPose;
        private CampusVehicleAudio engineAudio;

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
        private bool CanImpact => stepSpeed > ImpactThreshold;
        internal float Handwheel => vela ? vela.Handwheel : 0f;
        internal bool IsCombustion => vela != null;
        internal float ThrottleInput => throttle;
        internal bool EngineAudible => Driver != null && Driver.ControlsEnabled && (!IsCombustion || vela.DoorsClosed);
        internal bool HasOpeningDoors => vela != null;
        internal float SpeedometerLimitKph => vela != null ? VelaTopSpeedKph : ShuttleForwardLimit * 3.6f;
        internal bool Boardable => isActiveAndEnabled && Initialized && Driver == null && SpeedKph < 3f;
        internal float SpeedKph
        {
            get
            {
                if (body == null) return 0f;
                Vector3 velocity = body.linearVelocity;
                // The solver may add a fraction of a km/h after the fixed-step limit.
                // Cap the readout without writing back to physics from a render frame.
                float speed = new Vector2(velocity.x, velocity.z).magnitude * 3.6f;
                return vela != null ? Mathf.Min(speed, VelaTopSpeedKph) : speed;
            }
        }

        private void Initialize(Color paint, string label, CampusVelaModel prefab)
        {
            BoardPrompt = prefab != null ? "E  ·  驾驶 " + label + "  /  F 开关门" : "E  ·  驾驶校园电车";
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = prefab != null ? 1350f : 960f;
            body.linearDamping = prefab != null ? .016f : .13f;
            body.solverIterations = 10;
            body.solverVelocityIterations = 4;
            body.angularDamping = 0.7f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = 4.2f;

            if (prefab != null)
            {
                vela = Instantiate(prefab, transform, false);
                primaryHull = AddHull(new Vector3(0f, 0.500f, 0.01f), new Vector3(1.72f, 0.52f, 4.27f));
                headlights = new[] { CreateHeadlight(-.63f), CreateHeadlight(.63f) };
                AddHull(new Vector3(0f, 0.985f, -0.34f), new Vector3(1.36f, 0.50f, 1.91f));
            }
            else
            {
                primaryHull = AddHull(new Vector3(0f, 0.641f, 0.002f), new Vector3(1.76f, 0.55f, 3.94f));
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
                contact.radius = vela != null ? CampusVelaModel.WheelRadius(i) : WheelRadius;
                contact.mass = vela != null ? 24f : 28f;
                contact.suspensionDistance = travel;
                contact.forceAppPointDistance = vela != null ? 0.21f : 0.29f;
                contact.suspensionSpring = vela != null
                    ? new JointSpring { spring = 62000f, damper = 5400f, targetPosition = 0.53f }
                    : new JointSpring { spring = 27000f, damper = 3900f, targetPosition = 0.55f };
                contact.sidewaysFriction = TireCurve(vela != null ? VelaTireGrip : 1.42f);
                contact.forwardFriction = TireCurve(1.25f);
                contact.brakeTorque = 2100f;
                wheels[i] = new Wheel(contact, visual, front, position);
            }

            body.centerOfMass = vela != null ? new Vector3(0f, 0.35f, 0.015f) : new Vector3(0f, 0.48f, -0.064f);
            engineAudio = gameObject.AddComponent<CampusVehicleAudio>();
            engineAudio.Bind(this);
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

        private BoxCollider AddHull(Vector3 center, Vector3 size)
        {
            var shape = gameObject.AddComponent<BoxCollider>();
            shape.center = center;
            shape.size = size;
            return shape;
        }

        private Light CreateHeadlight(float offset)
        {
            var pivot = CampusModel.Pivot(transform, "VELA GT · low beam", new Vector3(offset, .64f, 2.16f));
            pivot.localRotation = Quaternion.Euler(5f, offset * 2f, 0f);
            var lamp = pivot.gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.color = CampusMaterials.Paint("FFF0DA");
            lamp.range = 82f;
            lamp.spotAngle = 53f;
            lamp.innerSpotAngle = 28f;
            lamp.intensity = 145f;
            lamp.shadows = offset < 0f ? LightShadows.Soft : LightShadows.None;
            lamp.shadowNormalBias = .4f;
            lamp.shadowBias = .17f;
            lamp.enabled = false;
            return lamp;
        }

        internal void SetCampusPeriod(int period)
        {
            campusPeriod = period;
            UpdateHeadlights();
        }

        private void UpdateHeadlights()
        {
            if (headlights == null) return;
            bool illuminate = campusPeriod > 0 && Driver != null;
            foreach (Light light in headlights) light.enabled = illuminate;
        }

        private void OnEnable()
        {
            if (Initialized)
                Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            stepSpeed = 0f;
            stepTargets.Clear();
            wheelStepPending = parkedPose = false;
            steeringAngle = cornerLoad = 0f;
            ResetWheelMotion();
            Driver = null;
            UpdateHeadlights();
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
            UpdateHeadlights();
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
            UpdateHeadlights();
            vela?.CloseDoors();
            SetPedals(Vector2.zero, false);
            // Exiting always parks promptly, keeping a moving chassis away from the exit spot.
            stepSpeed = 0f;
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

        private void SteerVela(float speed, bool parked)
        {
            // Use the full rack in tight corners and progressively limit lateral acceleration at speed.
            float maxAngle = Mathf.Min(VelaMaxSteer, Mathf.Atan2(VelaWheelbase * VelaCornerAcceleration,
                speed * speed) * Mathf.Rad2Deg);
            float target = parked ? 0f : steer * maxAngle;
            // Smooth the whole change in angle so countersteering responds as promptly as turning in.
            float rate = Mathf.Lerp(16f, 30f, Mathf.InverseLerp(17f, 32f, speed));
            steeringAngle = target == 0f
                ? Mathf.MoveTowards(steeringAngle, 0f, maxAngle * 14f * Time.fixedDeltaTime)
                : Mathf.Lerp(steeringAngle, target, 1f - Mathf.Exp(-rate * Time.fixedDeltaTime));

            // A held W+A/D should settle into the bend. Short corrections can still use full power.
            float demand = parked ? 0f : Mathf.Abs(steer);
            cornerLoad = Mathf.MoveTowards(cornerLoad, demand, 3f * Time.fixedDeltaTime);
        }

        private void FixedUpdate()
        {
            if (!Initialized) return;
            // A slow render frame can contain several simulations. Finish the preceding
            // one before changing its steering or stepping the wheel history again.
            if (wheelStepPending) CaptureWheelStep();
            bool sportsCar = vela != null;
            if (!substepsConfigured)
            {
                wheels[0].Contact.ConfigureVehicleSubsteps(sportsCar ? 12f : 5f, 5, sportsCar ? 7 : 3);
                substepsConfigured = true;
            }

            bool sleeping = body.IsSleeping();
            if (sleeping && Driver == null && steeringAngle == 0f && !brakeLights)
            {
                stepSpeed = cornerLoad = 0f;
                return;
            }

            bool parked = Driver == null || !Driver.ControlsEnabled || (sportsCar && !vela.DoorsClosed);
            float forwardLimit = sportsCar ? VelaForwardLimit : ShuttleForwardLimit;
            Vector3 velocity = body.linearVelocity;
            Vector3 planarVelocity = new(velocity.x, 0f, velocity.z);
            float speed = planarVelocity.magnitude;
            if (sportsCar)
            {
                if (speed > forwardLimit)
                {
                    planarVelocity *= forwardLimit / speed;
                    body.linearVelocity = new Vector3(planarVelocity.x, velocity.y, planarVelocity.z);
                    speed = forwardLimit;
                }
                if (speed > .2f)
                    body.AddForce(-planarVelocity * (.00039f * speed), ForceMode.Acceleration);
                if (!sleeping)
                {
                    ApplyAntiRoll(0, 1, 8200f);
                    ApplyAntiRoll(2, 3, 7200f);
                }
            }
            // Both the sweep and collision callbacks use the speedometer's planar speed before resolution.
            stepTargets.Clear();
            stepSpeed = speed;
            if (CanImpact)
            {
                stepDirection = planarVelocity / stepSpeed;
                SweepForPedestrians();
            }

            stepStart = new Pose(body.position, body.rotation);
            float forward = Vector3.Dot(planarVelocity, stepStart.forward);
            bool changingDirection = throttle * forward < -.65f;
            previousSteering = steeringAngle;
            if (sportsCar)
            {
                SteerVela(speed, parked);
            }
            else
            {
                float steerMax = Mathf.Lerp(34f, 10f, Mathf.InverseLerp(2.8f, forwardLimit, speed));
                steeringAngle = Mathf.MoveTowards(steeringAngle, parked ? 0f : steer * steerMax, 142f * Time.fixedDeltaTime);
            }

            float torqueScale = sportsCar && throttle > 0f
                ? (speed < forwardLimit ? Mathf.Lerp(1f, .60f, Mathf.InverseLerp(18f, forwardLimit, speed)) : 0f)
                : 1f - Mathf.InverseLerp((throttle < 0f ? ReverseLimit : forwardLimit) * .78f,
                    throttle < 0f ? ReverseLimit : forwardLimit, Mathf.Abs(forward));
            if (sportsCar && throttle > 0f)
                torqueScale *= 1f - .8f * Mathf.InverseLerp(.30f, 1f, cornerLoad) * Mathf.Abs(steer)
                    * Mathf.InverseLerp(4.5f, 9f, speed);
            float motor = parked || handbrake || changingDirection ? 0f : throttle * torqueScale;
            float brake = changingDirection ? (sportsCar ? 2450f : 1350f) : Mathf.Abs(throttle) < .01f ? 34f : 0f;
            float allowedSpeed = forward < 0f ? ReverseLimit : forwardLimit;
            brake = Mathf.Max(brake, (Mathf.Abs(forward) - allowedSpeed - .25f) * 210f);

            foreach (Wheel wheel in wheels)
            {
                WheelCollider contact = wheel.Contact;
                if (wheel.Front) contact.steerAngle = steeringAngle;
                float torque = sportsCar ? (wheel.Front ? 395f : 795f) : (wheel.Front ? 490f : 355f);
                contact.motorTorque = motor * torque;
                float pedalBrake = sportsCar ? (wheel.Front ? 3180f : 2220f) : (wheel.Front ? 720f : 2500f);
                if (sportsCar && handbrake && speed > 7f && contact.GetGroundHit(out WheelHit tireHit))
                    pedalBrake *= Mathf.Lerp(1f, .47f, Mathf.InverseLerp(.36f, .95f, Mathf.Abs(tireHit.forwardSlip)));
                contact.brakeTorque = parked ? 2100f : handbrake ? pedalBrake : brake;
                if (sportsCar || wheel.Front) continue;
                WheelFrictionCurve lateral = contact.sidewaysFriction;
                float grip = !parked && handbrake ? .88f : 1.42f;
                if (lateral.stiffness != grip)
                {
                    lateral.stiffness = grip;
                    contact.sidewaysFriction = lateral;
                }
            }

            wheelStepPending = true;
            bool showBrake = !parked && (handbrake || changingDirection || brake > 210f);
            if (brakeLights != showBrake)
            {
                brakeLights = showBrake;
                model?.BrakeLights(showBrake);
                vela?.BrakeLights(showBrake);
            }
        }

        private void ApplyAntiRoll(int leftIndex, int rightIndex, float stiffness)
        {
            WheelCollider left = wheels[leftIndex].Contact;
            WheelCollider right = wheels[rightIndex].Contact;
            if (!left.GetGroundHit(out WheelHit l) || !right.GetGroundHit(out WheelHit r)) return;
            float leftTravel = (-left.transform.InverseTransformPoint(l.point).y - left.radius) / left.suspensionDistance;
            float rightTravel = (-right.transform.InverseTransformPoint(r.point).y - right.radius) / right.suspensionDistance;
            Vector3 force = transform.up * (Mathf.Clamp(leftTravel - rightTravel, -1f, 1f) * stiffness);
            body.AddForceAtPosition(-force, left.transform.position);
            body.AddForceAtPosition(force, right.transform.position);
        }

        private void SweepForPedestrians()
        {
            // Sweep the full bumper along actual motion, including reverse and lateral slides.
            Vector3 center = body.position + body.rotation * primaryHull.center;
            Vector3 half = primaryHull.size * .5f;
            float distance = stepSpeed * Time.fixedDeltaTime;
            int count;
            while (true)
            {
                count = Physics.BoxCastNonAlloc(center, half, stepDirection, impactHits, body.rotation,
                    distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                if (count < impactHits.Length) break;
                // NonAlloc results are unordered. A full buffer may have omitted the nearest wall.
                System.Array.Resize(ref impactHits, impactHits.Length * 2);
            }

            float obstruction = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = impactHits[i];
                Collider other = hit.collider;
                if (!other || other.attachedRigidbody == body || hit.distance >= obstruction ||
                    Physics.GetIgnoreLayerCollision(gameObject.layer, other.gameObject.layer) ||
                    Physics.GetIgnoreCollision(primaryHull, other)) continue;

                var target = other.GetComponentInParent<ICampusVehicleImpactTarget>();
                if (target == null)
                    obstruction = hit.distance;
                else
                    impactCandidates.Add((hit, target));
            }

            if (impactCandidates.Count > 1)
                impactCandidates.Sort((a, b) => a.Hit.distance.CompareTo(b.Hit.distance));
            foreach (var (hit, target) in impactCandidates)
            {
                if (hit.distance >= obstruction) break;
                Collider other = hit.collider;
                if (!other || !other.enabled) continue;
                Vector3 point = hit.point;
                if (hit.distance == 0f)
                {
                    // Initial overlaps have no hit point. Ignore contacts we are leaving behind.
                    Vector3 offset = other.bounds.center - center;
                    if (Vector3.Dot(offset, stepDirection) <= 0f) continue;
                    point = primaryHull.ClosestPoint(other.bounds.center);
                }
                TryPedestrianImpact(target, other, point);
            }
            impactCandidates.Clear();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!CanImpact || collision.contactCount == 0) return;
            Collider other = collision.collider;
            if (other && other.GetComponentInParent<ICampusVehicleImpactTarget>() is { } target)
                TryPedestrianImpact(target, other, collision.GetContact(0).point);
        }

        private void TryPedestrianImpact(ICampusVehicleImpactTarget target, Collider other, Vector3 contact)
        {
            if (!stepTargets.Add(target)) return;
            Vector3 offset = other.bounds.center - body.worldCenterOfMass;
            Vector3 across = Vector3.Cross(Vector3.up, stepDirection);
            float side = Mathf.Clamp(Vector3.Dot(offset, across) * .55f, -.72f, .72f);
            Vector3 away = (stepDirection + across * side).normalized;
            if (!target.TryVehicleImpact(primaryHull, contact, away, stepSpeed)) return;

            // Removing the controller from the contact pair should not make the car feel weightless.
            body.AddForce(-stepDirection * Mathf.Min(stepSpeed * .043f, 1.9f), ForceMode.VelocityChange);
        }

        private void Update()
        {
            // The final simulation of this frame is now complete. With no fixed tick,
            // leave both samples intact so the chassis and wheels can keep interpolating.
            if (wheelStepPending) CaptureWheelStep();
        }

        private void CaptureWheelStep()
        {
            wheelStepPending = false;
            var end = new Pose(body.position, body.rotation);
            Vector3 delta = end.position - stepStart.position;
            float stopDistance = .035f * Time.fixedDeltaTime;
            bool stopped = delta.x * delta.x + delta.z * delta.z < stopDistance * stopDistance
                && body.angularVelocity.sqrMagnitude < .0025f;
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].StepMotion(stepStart, end, steeringAngle, stopped);
        }

        private void ResetWheelMotion()
        {
            previousSteering = steeringAngle;
            for (int i = 0; i < wheels.Length; i++) wheels[i].ResetMotion();
        }

        private void LateUpdate()
        {
            if (!Initialized || Time.deltaTime <= 0f) return;
            // Draw the final parked pose once, including the shift to P. Boarding wakes the body.
            bool atRest = Driver == null && steeringAngle == 0f && body.IsSleeping();
            if (atRest && parkedPose) return;
            parkedPose = atRest;
            if (atRest) ResetWheelMotion();
            float blend = Mathf.Clamp01((float)(Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime);
            float steering = Mathf.Lerp(previousSteering, steeringAngle, blend);
            if (vela != null)
            {
                float direction = Vector3.Dot(body.linearVelocity, body.rotation * Vector3.forward) < 0f ? -1f : 1f;
                vela.SetCabin(steering, direction * SpeedKph, Driver != null);
            }
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].RenderMotion(vela, i, steering, blend);
        }

        private struct Wheel
        {
            internal readonly WheelCollider Contact;
            internal readonly Transform Visual;
            internal readonly bool Front;
            private readonly Vector3 hub;
            private readonly float travel, radius;
            private float previousLift, lift, roll, rollStep;

            internal Wheel(WheelCollider contact, Transform visual, bool front, Vector3 center)
            {
                Contact = contact;
                Visual = visual;
                Front = front;
                hub = center;
                travel = contact.suspensionDistance * .5f;
                radius = contact.radius;
                previousLift = lift = roll = rollStep = 0f;
            }

            internal void ResetMotion()
            {
                previousLift = lift;
                roll = Mathf.Repeat(roll + rollStep, 360f);
                rollStep = 0f;
            }

            internal void StepMotion(Pose start, Pose end, float steering, bool stopped)
            {
                // Sample only the suspension axis, in physics space. X/Z stay at the authored hub.
                Contact.GetWorldPose(out Vector3 position, out _);
                float height = Vector3.Dot(position - end.position, end.up) - hub.y;
                bool grounded = Contact.isGrounded;
                float target = Mathf.Clamp(height, -travel, travel);
                // A single lost contact at a road seam must not drop the wheel through its full stroke.
                if (!grounded)
                    target = Mathf.MoveTowards(lift, -travel, 2f * travel * Time.fixedDeltaTime / .06f);
                previousLift = lift;
                if (Mathf.Abs(target - lift) > (stopped ? .002f : .0005f))
                    lift = target;

                // Preserve the signed increment: at 200 km/h the front travels over 180 degrees per tick.
                roll = Mathf.Repeat(roll + rollStep, 360f);
                if (stopped)
                {
                    rollStep = 0f;
                    return;
                }
                // Keep the shuttle's simulated spin (including a locked wheel under braking).
                if (Visual != null || !grounded)
                {
                    rollStep = Contact.rpm * 6f * Time.fixedDeltaTime;
                    return;
                }

                // Measure actual travel, including the different paths of the inner/outer
                // hubs in a turn, rather than predicting it from one velocity sample.
                Vector3 displacement = (end.position - start.position) + (end.rotation * hub - start.rotation * hub);
                Vector3 forward = Front ? Quaternion.AngleAxis(steering, Vector3.up) * Vector3.forward : Vector3.forward;
                rollStep = Vector3.Dot(displacement, end.rotation * forward) / radius * Mathf.Rad2Deg;
            }

            internal void RenderMotion(CampusVelaModel model, int index, float steering, float blend)
            {
                float height = Mathf.Lerp(previousLift, lift, blend);
                float turn = Front ? steering : 0f;
                float spin = roll + rollStep * blend;
                if (Visual != null)
                    Visual.SetLocalPositionAndRotation(hub + Vector3.up * height, Quaternion.Euler(spin, turn, 0f));
                else
                    model.PoseWheel(index, height, turn, spin);
            }
        }
    }
}

