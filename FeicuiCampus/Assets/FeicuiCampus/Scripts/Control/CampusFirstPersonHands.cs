using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // The world rig still casts shadows. These close-range hands follow the view or
    // the actual control sockets without putting the camera inside the frog's face.
    internal sealed class CampusFirstPersonHands
    {
        private readonly CampusModel model = new();
        private readonly Transform left, right, leftArm, rightArm;
        private readonly Mesh sleeve;

        internal CampusFirstPersonHands(Transform parent)
        {
            var honey = model.Surface("Honey yellow · frog paws", CampusMaterials.Paint("F8C43F"), .38f);
            var pads = model.Surface("Ochre · toes", CampusMaterials.Paint("BA782E"), .32f);
            sleeve = MakeForearm();
            (left, leftArm) = Paw(-1);
            (right, rightArm) = Paw(1);

            (Transform, Transform) Paw(int side)
            {
                var pivot = CampusModel.Pivot(parent, side < 0 ? "Left paw" : "Right paw", Vector3.zero);
                var parts = model.Parts(pivot);
                parts.Oval(honey, new(0, 0, -.005f), new(.112f, .095f, .112f));
                for (int i = -1; i <= 1; i++)
                {
                    float d = i == 0 ? 0 : -.007f;
                    parts.Oval(honey, new(i * .031f, .005f, .026f + d), new(.043f, .081f, .071f), new(-16, i * 7, 0));
                    parts.Oval(pads, new(i * .031f, -.017f, .043f + d), new(.036f, .039f, .037f));
                }
                parts.Oval(honey, new(-side * .045f, .009f, .01f), new(.045f, .058f, .077f), new(-25, 0, 0));
                parts.Bake();
                var arm = CampusModel.Pivot(pivot, "Forearm", Vector3.zero);
                arm.gameObject.AddComponent<MeshFilter>().sharedMesh = sleeve;
                arm.gameObject.AddComponent<MeshRenderer>().sharedMaterial = honey;
                foreach (var r in pivot.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = ShadowCastingMode.Off;
                pivot.gameObject.SetActive(false);
                return (pivot, arm);
            }
        }

        private static Mesh MakeForearm()
        {
            const int sides = 24;
            float[] radii = { .031f, .035f, .039f, .044f, .047f, .049f, .051f };
            Vector3[] vertices = new Vector3[sides * radii.Length];
            var triangles = new int[(radii.Length - 1) * sides * 6];
            int t = 0;
            for (int ring = 0; ring < radii.Length; ++ring)
            for (int i = 0; i < sides; ++i)
            {
                float angle = i * 2f * Mathf.PI / sides;
                int a = ring * sides + i;
                vertices[a] = new Vector3(Mathf.Cos(angle) * radii[ring], Mathf.Sin(angle) * radii[ring],
                    (float)ring / (radii.Length - 1));
                if (ring + 1 == radii.Length) continue;
                int b = ring * sides + (i + 1) % sides;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = b + sides;
                triangles[t++] = a; triangles[t++] = b + sides; triangles[t++] = a + sides;
            }
            var mesh = new Mesh { name = "Tapered forearm", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        internal void Release()
        {
            if (sleeve) Object.Destroy(sleeve);
            model.Release();
        }

        internal void Hide() => Show(false, false);

        private void Show(bool showLeft, bool showRight)
        {
            if (left.gameObject.activeSelf != showLeft) left.gameObject.SetActive(showLeft);
            if (right.gameObject.activeSelf != showRight) right.gameObject.SetActive(showRight);
        }

        internal void FitArms(Transform view, Transform mount)
        {
            Fit(leftArm, -1);
            Fit(rightArm, 1);
            void Fit(Transform arm, int side)
            {
                if (!arm.gameObject.activeInHierarchy) return;
                Vector3 elbow = mount
                    ? view.position + mount.rotation * new Vector3(side * .21f, -.28f, -.22f)
                    : view.TransformPoint(new Vector3(side * .205f, -.32f, -.045f));
                Vector3 delta = elbow - arm.position;
                if (delta.sqrMagnitude < .0001f) return;
                arm.rotation = Quaternion.LookRotation(delta, view.up);
                arm.localScale = new Vector3(1, 1, delta.magnitude);
            }
        }

        internal void SetGrip(Transform view, bool fists, bool aiming, bool punchLeft, float punch, float breath, Vector3 grip)
        {
            Show(fists, true);
            right.SetPositionAndRotation(fists ? PunchPosition(1, !punchLeft) :
                grip + view.rotation * new Vector3(.008f, -.04f, -.013f), view.rotation);
            if (fists) left.SetPositionAndRotation(PunchPosition(-1, punchLeft), view.rotation);
            Vector3 PunchPosition(int side, bool striking) =>
                view.TransformPoint(new Vector3(side * .167f, (aiming ? -.132f : -.185f) + breath, .33f) +
                    (striking ? new Vector3(-side * .102f, .116f, .31f) * punch : Vector3.zero));
        }

        internal void SetRocketGrip(Transform view, bool aiming, float recoil)
        {
            Show(true, true);
            float y = aiming ? -.14f : -.19f;
            float z = aiming ? .37f : .34f;
            float kick = Mathf.Clamp01(recoil);
            Vector3 leftPoint = view.TransformPoint(new Vector3(-.205f, y + .018f * kick, z - .018f * kick));
            Vector3 rightPoint = view.TransformPoint(new Vector3(.205f, y - .014f * kick, z + .008f));
            left.SetPositionAndRotation(leftPoint, view.rotation * Quaternion.Euler(-12f, -18f, -20f));
            right.SetPositionAndRotation(rightPoint, view.rotation * Quaternion.Euler(-12f, 18f, 20f));
        }

        internal void SwimHands(Transform view, float phase, float effort)
        {
            // Follow the water plane instead of pitching the swimmer's arms into the sky.
            Quaternion forward = Quaternion.Euler(0f, view.eulerAngles.y, 0f);
            Vector3 origin = new(view.position.x, CampusLayout.WaterHeight, view.position.z);
            float reach = Mathf.Sin(phase);
            float width = .295f + (.09f + effort * .041f) * Mathf.Cos(phase);
            float height = -.018f + .063f * reach;
            float distance = .408f + (.104f + effort * .086f) * reach;
            Swim(left, -1);
            Swim(right, 1);

            void Swim(Transform paw, int side)
            {
                if (!paw.gameObject.activeSelf) paw.gameObject.SetActive(true);
                paw.SetPositionAndRotation(origin + forward * new Vector3(width * side, height, distance),
                    forward * Quaternion.Euler(-8f * reach, side * (20f - 32f * reach), 68f * side));
            }
        }

        internal void GestureHands(Transform view, CampusFrogActor.Motion gesture, float elapsed)
        {
            bool waving = gesture == CampusFrogActor.Motion.Wave;
            Show(!waving, true);
            if (waving)
            {
                float sway = Mathf.Sin(elapsed * 8.75f);
                float up = Mathf.SmoothStep(0, 1, elapsed * 4f);
                right.SetPositionAndRotation(view.TransformPoint(new Vector3(.19f + .057f * sway,
                    Mathf.Lerp(-.192f, .044f, up) - .021f * sway * sway, .365f)),
                    view.rotation * Quaternion.Euler(-50f * up, 12f, -sway * 25f));
                return;
            }

            bool dance = gesture == CampusFrogActor.Motion.Dance;
            float beat = Mathf.Sin(elapsed * (dance ? 7.5f : 14.5f));
            Pose(left, -1);
            Pose(right, 1);
            void Pose(Transform paw, int side)
            {
                Vector3 point = dance
                    ? new Vector3(.228f * side + .05f * beat, -.074f + side * beat * .13f, .392f)
                    : new Vector3(.088f * side, -.176f + beat * .019f, .306f);
                paw.SetPositionAndRotation(view.TransformPoint(point), view.rotation *
                    Quaternion.Euler(dance ? -24f * (1f + side * beat) : 10f, -side * 18f, side * 20f));
            }
        }

        internal void HoldHandlebar(CampusBicycle bike)
        {
            Show(true, true);
            Vector3 a = bike.Grip(-1), b = bike.Grip(1);
            Quaternion pose = Quaternion.LookRotation(Vector3.Cross(b - a, bike.transform.up), bike.transform.up);
            Vector3 offset = pose * new Vector3(0, .018f, -.025f);
            left.SetPositionAndRotation(a + offset, pose);
            right.SetPositionAndRotation(b + offset, pose);
        }

        internal void HoldWheel(Transform vehicle, float steer, bool sport)
        {
            Show(true, true);
            Grip(left, -1);
            Grip(right, 1);

            void Grip(Transform paw, int side)
            {
                Vector3 grip = sport ? CampusVelaCabin.Grip(side, steer) : new Vector3(-.324f + .145f * side, 1.058f, 1.04f);
                paw.SetPositionAndRotation(vehicle.TransformPoint(grip + new Vector3(.009f * side, 0f, -.029f)),
                    vehicle.rotation * Quaternion.Euler(-12f, -side * 16f, side * 22f));
            }
        }
    }
}
