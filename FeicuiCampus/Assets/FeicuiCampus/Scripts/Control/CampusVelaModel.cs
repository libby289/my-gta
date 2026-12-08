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
        private readonly Quaternion[] carrierRest = new Quaternion[4];
        private readonly Quaternion[] rollerRest = new Quaternion[4];
        private readonly float[] opening = new float[2];
        private readonly float[] holdUntil = new float[2];
        private readonly bool[] open = new bool[2];
        private MaterialPropertyBlock lightProperties;
        private Color tailGlow;

        internal bool DoorsClosed => !open[0] && !open[1] && opening[0] == 0f && opening[1] == 0f;

        private void Awake()
        {
            for (int i = 0; i < doorHinges.Length; i++)
                closed[i] = doorHinges[i].localRotation;
            Quaternion worldToModel = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < wheelCarriers.Length; i++)
            {
                carrierRest[i] = worldToModel * wheelCarriers[i].rotation;
                rollerRest[i] = worldToModel * wheelRollers[i].rotation;
            }
            if (tailLight != null)
            {
                tailGlow = tailLight.sharedMaterial.GetColor(EmissionColor);
                lightProperties = new MaterialPropertyBlock();
            }
        }

        internal Vector3 WheelCenter(int index) => transform.InverseTransformPoint(wheelCarriers[index].position);

        internal void PoseWheel(int index, Vector3 position, Quaternion roll, Quaternion steering)
        {
            wheelCarriers[index].SetPositionAndRotation(position, steering * carrierRest[index]);
            wheelRollers[index].rotation = roll * rollerRest[index];
        }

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
