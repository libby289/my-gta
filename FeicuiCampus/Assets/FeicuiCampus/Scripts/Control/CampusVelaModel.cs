using UnityEngine;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    public sealed class CampusVelaModel : MonoBehaviour
    {
        [SerializeField] private Transform[] wheelCarriers;
        [SerializeField] private Transform[] wheelRollers;
        [SerializeField] private Transform[] doorHinges;
        [SerializeField] private Renderer tailLight;

        private const float DoorTravel = 64f;
        private const float DoorTime = 0.38f;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private readonly Quaternion[] closed = new Quaternion[2];
        private readonly WheelRig[] rigs = new WheelRig[4];
        private readonly float[] opening = new float[2];
        private readonly float[] holdUntil = new float[2];
        private readonly bool[] open = new bool[2];
        private MaterialPropertyBlock lightProperties;
        private Color tailGlow;
        private CampusVelaCabin cabin;
        internal float Handwheel { get; private set; }

        internal bool DoorsClosed => !open[0] && !open[1] && opening[0] == 0f && opening[1] == 0f;

        private void Awake()
        {
            for (int i = 0; i < doorHinges.Length; i++)
                closed[i] = doorHinges[i].localRotation;
            for (int i = 0; i < wheelCarriers.Length; i++)
                rigs[i] = new WheelRig(transform, wheelCarriers[i], wheelRollers[i]);
            cabin = new CampusVelaCabin(transform);
            if (tailLight != null)
            {
                tailGlow = tailLight.sharedMaterial.GetColor(EmissionColor);
                lightProperties = new MaterialPropertyBlock();
            }
        }

        // FL, FR, RL, RR. The inactive vehicle asks for the authored hubs before Awake.
        internal Vector3 WheelCenter(int index) => transform.InverseTransformPoint(wheelCarriers[index].position);

        // Blender tread diameters are .689/.701 m. The rig places each loaded hub .5 mm lower.
        internal static float WheelRadius(int index) => index < 2 ? .344f : .350f;

        internal void PoseWheel(int index, float lift, float steering, float roll) =>
            rigs[index].Pose(lift, steering, roll);

        private struct WheelRig
        {
            private readonly Transform carrier, roller;
            private readonly Vector3 hub, up, axle;
            private readonly Quaternion carrierRest, rollerRest;
            private float lastLift, lastSteering, lastRoll;

            internal WheelRig(Transform model, Transform carrier, Transform roller)
            {
                this.carrier = carrier;
                this.roller = roller;
                hub = carrier.localPosition;
                carrierRest = carrier.localRotation;
                rollerRest = roller.localRotation;
                // The imported Car node changes axes. Express each axis in its pivot's parent space.
                up = carrier.parent.InverseTransformVector(model.up);
                axle = carrier.InverseTransformDirection(model.right);
                lastLift = lastSteering = lastRoll = 0f;
            }

            internal void Pose(float lift, float steering, float roll)
            {
                // A spinning tire need not dirty the carrier and its stationary caliper.
                if (lift != lastLift || steering != lastSteering)
                {
                    carrier.SetLocalPositionAndRotation(hub + up * lift, Quaternion.AngleAxis(steering, up) * carrierRest);
                    lastLift = lift;
                    lastSteering = steering;
                }
                if (roll == lastRoll) return;
                roller.localRotation = Quaternion.AngleAxis(roll, axle) * rollerRest;
                lastRoll = roll;
            }
        }

        internal void SetCabin(float steering, float speed, bool occupied)
        {
            Handwheel = Mathf.Clamp(steering / 32f, -1, 1);
            cabin?.Pose(Handwheel, speed, occupied);
        }

        private void OnDestroy() => cabin?.Release();

        internal void ToggleDoor(int side)
        {
            int index = side < 0 ? 0 : 1;
            holdUntil[index] = 0f;
            open[index] = !open[index];
        }

        internal void OpenForAccess(int side, bool boarding)
        {
            int index = side < 0 ? 0 : 1;
            if (boarding)
            {
                open[1 - index] = false;
                holdUntil[1 - index] = 0f;
            }
            open[index] = true;
            holdUntil[index] = Time.time + (boarding ? 0.48f : 0.84f);
        }

        internal void CloseDoors()
        {
            for (int i = 0; i < open.Length; i++)
            {
                open[i] = false;
                holdUntil[i] = 0f;
            }
        }

        private void Update()
        {
            for (int i = 0; i < doorHinges.Length; i++)
            {
                if (holdUntil[i] > 0f && Time.time >= holdUntil[i])
                {
                    holdUntil[i] = 0f;
                    open[i] = false;
                }
                float next = Mathf.MoveTowards(opening[i], open[i] ? 1f : 0f, Time.deltaTime / DoorTime);
                if (next == opening[i]) continue;
                opening[i] = next;
                float angle = Mathf.SmoothStep(0f, DoorTravel, next) * (i == 0 ? 1f : -1f);
                Transform hinge = doorHinges[i];
                Vector3 up = hinge.parent.InverseTransformDirection(transform.up);
                hinge.localRotation = Quaternion.AngleAxis(angle, up) * closed[i];
            }
        }

        internal void BrakeLights(bool braking)
        {
            if (lightProperties == null) return;
            tailLight.GetPropertyBlock(lightProperties);
            lightProperties.SetColor(EmissionColor, tailGlow * (braking ? 3.3f : 1f));
            tailLight.SetPropertyBlock(lightProperties);
        }
    }
}
