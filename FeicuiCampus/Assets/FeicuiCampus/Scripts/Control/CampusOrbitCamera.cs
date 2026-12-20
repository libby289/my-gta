using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FeicuiCampus
{
    internal sealed class CampusOrbitCamera
    {
        private const float FootPitch = 14f;
        private const float ChasePitch = 16f;
        private const float ProbeRadius = 0.23f;
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private Vector3 smoothedAnchor;
        private Vector3 anchorVelocity;
        private float pitch;
        private float boom;
        private float driveBlend;
        private float lookIdle, headYaw, aimBlend;
        private bool mounted;
        private bool flying;
        private bool chasingCar;
        private Vector3 lastCarAnchor;
        internal bool FirstPerson { get; private set; }
        internal bool Aiming { get; set; }
        internal Vector3 SeatEye { get; set; }

        internal CampusOrbitCamera(Camera camera)
        {
            Camera = camera;
            Camera.nearClipPlane = Mathf.Min(Camera.nearClipPlane, 0.12f);
        }

        internal Camera Camera { get; }
        internal float Yaw { get; private set; }
        internal float Distance { get; private set; }

        internal void Look(Vector2 mouseDelta)
        {
            if (mouseDelta.sqrMagnitude < 0.01f)
                return;

            float sensitivity = Mathf.Lerp(1f, .56f, aimBlend);
            float yawDelta = Mathf.Clamp(mouseDelta.x, -240f, 240f) * .16f * sensitivity;
            if (mounted && (FirstPerson || flying))
                headYaw = Mathf.Clamp(headYaw + yawDelta, -130f, 130f);
            else
                Yaw = Mathf.Repeat(Yaw + yawDelta, 360f);
            float look = pitch - Mathf.Clamp(mouseDelta.y, -240f, 240f) * .14f * sensitivity;
            pitch = FirstPerson ? Mathf.Clamp(look, mounted ? -48f : -83f, mounted ? 59f : 85f)
                : Mathf.Clamp(look, -55f, 76f);
            lookIdle = 0f;
        }

        internal bool Swimming { get; set; }
        internal bool Cycling { get; set; }
        private float RidingPitch => flying ? 0f : Cycling ? 17f : 5.5f;

        internal void Transfer(Vector3 from, Vector3 to, Quaternion rotation)
        {
            Yaw = Mathf.Repeat(Yaw + rotation.eulerAngles.y, 360f);
            smoothedAnchor = to + rotation * (smoothedAnchor - from);
            anchorVelocity = rotation * anchorVelocity;
            Camera.transform.SetPositionAndRotation(to + rotation * (Camera.transform.position - from), rotation * Camera.transform.rotation);
            Camera.GetUniversalAdditionalCameraData().resetHistory = true;
        }

        internal void Toggle(Transform target, bool riding, float speed)
        {
            FirstPerson = !FirstPerson;
            float heading = Yaw;
            float viewPitch = pitch;
            Snap(target, riding, speed);
            if (!riding)
            {
                Yaw = heading;
                pitch = FirstPerson ? Mathf.Clamp(viewPitch - 8f, -70f, 65f) : Mathf.Clamp(viewPitch + 8f, -55f, 76f);
                if (FirstPerson) PlaceEye(target, speed, true);
                else Place(target, smoothedAnchor, speed, 0f, true);
            }
        }

        private void SetMount(Transform target, bool riding)
        {
            mounted = riding;
            flying = riding && target.TryGetComponent<CampusFighterJet>(out _);
            // The player also passes riding=true for bikes and aircraft.
            chasingCar = riding && !FirstPerson && target.TryGetComponent<CampusVehicle>(out _);
            if (!chasingCar) return;
            lastCarAnchor = Anchor(target);
            anchorVelocity.x = anchorVelocity.z = 0f;
        }

        internal void Snap(Transform target, bool driving, float speedKph)
        {
            driveBlend = driving ? 1f : 0f;
            SetMount(target, driving);
            Yaw = target.eulerAngles.y;
            pitch = FirstPerson ? (driving ? RidingPitch : 3f) : driving ? ChasePitch : FootPitch;
            headYaw = aimBlend = lookIdle = 0f;
            anchorVelocity = Vector3.zero;
            smoothedAnchor = Anchor(target);
            Camera.nearClipPlane = FirstPerson ? .035f : .12f;
            if (FirstPerson) PlaceEye(target, speedKph, true);
            else if (flying) PlaceAircraft(target, speedKph, 0f, true);
            else Place(target, smoothedAnchor, speedKph, 0f, true);
            Camera.GetUniversalAdditionalCameraData().resetHistory = true;
        }

        internal void Follow(Transform target, bool driving, float speedKph, float deltaTime)
        {
            if (!Camera || deltaTime <= 0f) return;
            if (driving != mounted)
            {
                if (FirstPerson) { Snap(target, driving, speedKph); return; }
                SetMount(target, driving);
                lookIdle = .65f;
            }
            lookIdle += deltaTime;
            aimBlend = Mathf.MoveTowards(aimBlend, Aiming && !mounted ? 1f : 0f, deltaTime * 7f);
            if (FirstPerson || flying)
            {
                if (mounted && lookIdle > 1.25f && speedKph > 2f)
                {
                    float f = 1f - Mathf.Exp(-3.4f * deltaTime);
                    headYaw = Mathf.Lerp(headYaw, 0f, f);
                    pitch = Mathf.Lerp(pitch, FirstPerson ? RidingPitch : ChasePitch, f);
                }
                if (FirstPerson) PlaceEye(target, speedKph, false);
                else PlaceAircraft(target, speedKph, deltaTime, false);
                return;
            }
            driveBlend = Mathf.MoveTowards(driveBlend, driving ? 1f : 0f, 3.2f * deltaTime);
            if (driving && lookIdle > 1.15f && speedKph > 1f)
            {
                float rate = Mathf.Lerp(1.7f, 4.3f, Mathf.InverseLerp(0f, 27f, speedKph));
                Yaw = Mathf.LerpAngle(Yaw, target.eulerAngles.y, 1f - Mathf.Exp(-rate * deltaTime));
                pitch = Mathf.Lerp(pitch, ChasePitch, 1f - Mathf.Exp(-2.2f * deltaTime));
            }
            Vector3 anchor = Anchor(target);
            Vector3 travel = anchor - (chasingCar ? lastCarAnchor : smoothedAnchor);
            float snapDistance = 10f + (chasingCar ? speedKph * deltaTime / 3.6f : 0f);
            if (travel.sqrMagnitude > snapDistance * snapDistance)
            {
                Snap(target, driving, speedKph);
                return;
            }
            if (chasingCar)
            {
                // Carry the interpolated chassis motion once. Damp the boarding offset and
                // suspension, not several metres of travel that can trip the teleport guard.
                smoothedAnchor.x += travel.x;
                smoothedAnchor.z += travel.z;
                lastCarAnchor = anchor;
            }
            smoothedAnchor = Vector3.SmoothDamp(smoothedAnchor, anchor, ref anchorVelocity,
                Mathf.Lerp(.105f, .14f, driveBlend) * (1f - aimBlend * .6f), Mathf.Infinity, deltaTime);
            Place(target, anchor, speedKph, deltaTime, false);
        }

        // Follow the interpolated jet in its local frame, including pitch and roll.
        // At boost a damped world anchor can exceed the road camera's teleport guard.
        private void PlaceAircraft(Transform target, float speedKph, float deltaTime, bool snap)
        {
            float speed = Mathf.InverseLerp(0f, 720f, speedKph);
            Quaternion view = target.rotation * Quaternion.Euler(pitch, headYaw, 0f);
            Vector3 focus = target.position + target.up * .48f;
            Vector3 aft = view * Vector3.back;
            float safe = ClearDistance(target, focus, aft, 9.6f + 1.7f * speed);
            boom = snap || safe < boom ? safe : Mathf.Lerp(boom, safe, 1f - Mathf.Exp(-8f * deltaTime));
            Camera.transform.SetPositionAndRotation(focus + aft * boom, view);
            Camera.fieldOfView = 58f + 11f * speed;
            Yaw = view.eulerAngles.y;
            Distance = boom;
        }

        private void PlaceEye(Transform target, float speedKph, bool snap)
        {
            // Use the rendered chassis pose. Smoothing world space independently causes
            // the dash and camera to slip apart as a rigidbody interpolates or corners.
            Vector3 eye = mounted ? target.TransformPoint(SeatEye) :
                target.position + Vector3.up * (Swimming ? 1.38f : 1.34f);
            Quaternion rotation = mounted ? target.rotation * Quaternion.Euler(pitch, headYaw, 0)
                : Quaternion.Euler(pitch, Yaw, 0);
            if (mounted) Yaw = rotation.eulerAngles.y;
            Camera.transform.SetPositionAndRotation(eye, rotation);
            float fov = !mounted ? 73f - aimBlend * 19f : Cycling ? 78f :
                Mathf.Lerp(72f, 80f, Mathf.InverseLerp(8f, 200f, speedKph));
            Camera.fieldOfView = snap ? fov : Mathf.Lerp(Camera.fieldOfView, fov, 1f - Mathf.Exp(-13f * Time.deltaTime));
            Distance = 0f;
        }

        private Vector3 Anchor(Transform target)
            => target.position + Vector3.up * (Swimming ? 1.52f : Mathf.Lerp(1.31f, 1.52f, driveBlend));

        private void Place(Transform target, Vector3 anchor, float speedKph, float deltaTime, bool snap)
        {
            if (Camera == null)
                return;

            float speed = Mathf.InverseLerp(0f, CampusVehicle.VelaTopSpeedKph, speedKph);
            float length = Mathf.Lerp(4.05f - 2.14f * aimBlend, 6.15f + 0.45f * speed, driveBlend);
            float shoulder = Mathf.Lerp(.59f + .09f * aimBlend, .06f, driveBlend);
            Quaternion orbit = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 destination = smoothedAnchor + orbit * new Vector3(shoulder, 0f, -length);
            Vector3 arm = destination - anchor;
            float desiredDistance = arm.magnitude;
            Vector3 direction = desiredDistance > 0.001f ? arm / desiredDistance : orbit * Vector3.back;
            float safeDistance = ClearDistance(target, anchor, direction, desiredDistance);
            // Pull in immediately at a wall and ease back out when it clears.
            boom = snap || safeDistance <= boom
                ? safeDistance
                : Mathf.Lerp(boom, safeDistance, 1f - Mathf.Exp(-8f * deltaTime));

            Vector3 position = anchor + direction * boom;
            Vector3 forward = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            Vector3 aim = smoothedAnchor + Vector3.up * Mathf.Lerp(0.20f, 0.27f, driveBlend)
                + forward * Mathf.Lerp(0.24f, 0.74f + 0.28f * speed, driveBlend);
            // If the arm is very short, aim from the current anchor to avoid turning into the wall.
            if (boom < 0.85f)
                aim = anchor + forward * 0.65f;

            Quaternion directionToAnchor = Quaternion.LookRotation(aim - position, Vector3.up);
            Camera.transform.SetPositionAndRotation(position, Quaternion.Slerp(directionToAnchor, orbit, aimBlend));
            float fov = Mathf.Lerp(57f - aimBlend * 12f, 60f + 10f * speed, driveBlend);
            Camera.fieldOfView = snap ? fov : Mathf.Lerp(Camera.fieldOfView, fov, 1f - Mathf.Exp(-5f * deltaTime));
            Distance = boom;
        }

        private float ClearDistance(Transform target, Vector3 anchor, Vector3 direction, float maximum)
        {
            int count = Physics.SphereCastNonAlloc(anchor, ProbeRadius, direction, hits, maximum,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = maximum;
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = hits[i].collider;
                if (obstacle == null || obstacle.transform.IsChildOf(target))
                    continue;
                nearest = Mathf.Min(nearest, Mathf.Max(0.06f, hits[i].distance - 0.055f));
            }
            return nearest;
        }
    }
}
