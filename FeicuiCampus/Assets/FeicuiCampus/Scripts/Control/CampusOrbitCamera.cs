using UnityEngine;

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
        private float lookIdle;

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

            Yaw = Mathf.Repeat(Yaw + Mathf.Clamp(mouseDelta.x, -180f, 180f) * 0.16f, 360f);
            pitch = Mathf.Clamp(pitch - Mathf.Clamp(mouseDelta.y, -180f, 180f) * 0.14f, -8f, 65f);
            lookIdle = 0f;
        }

        internal bool Swimming { get; set; }

        internal void Transfer(Vector3 from, Vector3 to, Quaternion rotation)
        {
            Yaw = Mathf.Repeat(Yaw + rotation.eulerAngles.y, 360f);
            smoothedAnchor = to + rotation * (smoothedAnchor - from);
            anchorVelocity = rotation * anchorVelocity;
            Camera.transform.SetPositionAndRotation(to + rotation * (Camera.transform.position - from), rotation * Camera.transform.rotation);
        }

        internal void BeginChase()
        {
            lookIdle = 0.65f;
        }

        internal void Snap(Transform target, bool driving, float speedKph)
        {
            Yaw = target.eulerAngles.y;
            pitch = driving ? ChasePitch : FootPitch;
            driveBlend = driving ? 1f : 0f;
            lookIdle = 0f;
            anchorVelocity = Vector3.zero;
            smoothedAnchor = Anchor(target);
            Place(target, speedKph, 0f, true);
        }

        internal void Follow(Transform target, bool driving, float speedKph, float deltaTime)
        {
            if (Camera == null || deltaTime <= 0f)
                return;

            driveBlend = Mathf.MoveTowards(driveBlend, driving ? 1f : 0f, 3.2f * deltaTime);
            lookIdle += deltaTime;
            if (driving && lookIdle > 1.15f)
            {
                float rate = Mathf.Lerp(1.7f, 4.3f, Mathf.InverseLerp(0f, 27f, speedKph));
                Yaw = Mathf.LerpAngle(Yaw, target.eulerAngles.y, 1f - Mathf.Exp(-rate * deltaTime));
                pitch = Mathf.Lerp(pitch, ChasePitch, 1f - Mathf.Exp(-2.2f * deltaTime));
            }

            Vector3 anchor = Anchor(target);
            if ((anchor - smoothedAnchor).sqrMagnitude > 100f)
            {
                Snap(target, driving, speedKph);
                return;
            }

            smoothedAnchor = Vector3.SmoothDamp(smoothedAnchor, anchor, ref anchorVelocity,
                Mathf.Lerp(0.105f, 0.17f, driveBlend), Mathf.Infinity, deltaTime);
            Place(target, speedKph, deltaTime, false);
        }

        private Vector3 Anchor(Transform target)
            => target.position + Vector3.up * (Swimming ? 1.52f : Mathf.Lerp(1.31f, 1.52f, driveBlend));

        private void Place(Transform target, float speedKph, float deltaTime, bool snap)
        {
            if (Camera == null)
                return;

            float speed = Mathf.InverseLerp(0f, 37f, speedKph);
            float length = Mathf.Lerp(4.05f, 6.15f + 0.45f * speed, driveBlend);
            float shoulder = Mathf.Lerp(0.59f, 0.06f, driveBlend);
            Quaternion orbit = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 anchor = Anchor(target);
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

            Camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(aim - position, Vector3.up));
            float fov = Mathf.Lerp(57f, 60f + 4f * speed, driveBlend);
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
