using UnityEngine;
using Object = UnityEngine.Object;

namespace FeicuiCampus
{
    internal interface ICampusVehicleImpactTarget
    {
        bool TryVehicleImpact(Collider vehicle, Vector3 point, Vector3 heading, float closingSpeed);
    }

    // Physics proxies keep the normal character controller and Blender bind hierarchy intact.
    internal sealed class CampusImpactReaction
    {
        internal readonly struct Limb
        {
            internal readonly Transform Bone, End;
            internal readonly float Radius, Length, Lift, Mass;
            internal readonly int Parent;

            internal Limb(Transform bone, Transform end, float radius, float length, float lift, float mass, int parent)
            {
                Bone = bone;
                End = end;
                Radius = radius;
                Length = length;
                Lift = lift;
                Mass = mass;
                Parent = parent;
            }
        }

        private readonly Transform owner;
        private readonly Collider standingCollider;
        private readonly Limb[] limbs;
        private readonly Vector3[] localPositions;
        private readonly Quaternion[] localRotations;
        private readonly Pose[] fallen, standing;
        private readonly Rigidbody[] bodies;
        private readonly Collider[] colliders;
        private readonly Quaternion[] visualOffsets;
        private readonly Vector3 home;
        private readonly float height, radius;
        private Transform proxies;
        private BoxCollider[] strikingHulls;
        private Transform strikingCar;
        private Vector3 beforeImpact;
        private float age, standTime, nextImpact;
        private bool releasedCar;

        internal bool Active => proxies || standTime > 0f;

        internal static CampusImpactReaction Frog(Transform owner, Collider collider, Vector3 home, float height, float radius,
            CampusFrogActor frog) => new(owner, collider, home, height, radius,
            new Limb(frog.Hips, frog.Chest, .214f, 0, 0, 15f, -1),
            new Limb(frog.Chest, frog.Head, .222f, 0, 0, 13f, 0),
            new Limb(frog.Head, null, .209f, .34f, .164f, 8f, 1),
            new Limb(frog.LeftArm, frog.LeftElbow, .075f, 0, 0, 2.2f, 1),
            new Limb(frog.LeftElbow, frog.LeftHand, .07f, 0, 0, 1.8f, 3),
            new Limb(frog.RightArm, frog.RightElbow, .075f, 0, 0, 2.2f, 1),
            new Limb(frog.RightElbow, frog.RightHand, .07f, 0, 0, 1.8f, 5),
            new Limb(frog.LeftLeg, frog.LeftKnee, .103f, 0, 0, 4.8f, 0),
            new Limb(frog.LeftKnee, frog.LeftFoot, .082f, 0, 0, 3.2f, 7),
            new Limb(frog.RightLeg, frog.RightKnee, .103f, 0, 0, 4.8f, 0),
            new Limb(frog.RightKnee, frog.RightFoot, .082f, 0, 0, 3.2f, 9));

        private CampusImpactReaction(Transform owner, Collider standingCollider, Vector3 home,
            float height, float radius, params Limb[] limbs)
        {
            this.owner = owner;
            this.standingCollider = standingCollider;
            this.home = home;
            this.height = height;
            this.radius = radius;
            this.limbs = limbs;
            localPositions = new Vector3[limbs.Length];
            localRotations = new Quaternion[limbs.Length];
            fallen = new Pose[limbs.Length];
            standing = new Pose[limbs.Length];
            bodies = new Rigidbody[limbs.Length];
            colliders = new Collider[limbs.Length];
            visualOffsets = new Quaternion[limbs.Length];
            for (int i = 0; i < limbs.Length; i++)
            {
                localPositions[i] = limbs[i].Bone.localPosition;
                localRotations[i] = limbs[i].Bone.localRotation;
            }
        }

        internal bool Begin(Collider vehicle, Vector3 contact, Vector3 heading, float speed)
        {
            if (Active || Time.time < nextImpact || speed <= 40f / 3.6f) return false;
            age = 0f;
            releasedCar = false;
            strikingCar = vehicle.transform;
            strikingHulls = vehicle.GetComponents<BoxCollider>();
            beforeImpact = owner.position;
            standingCollider.enabled = false;
            proxies = new GameObject("Collision pose · " + owner.name).transform;
            proxies.SetParent(owner, true);

            float force = Mathf.InverseLerp(40f / 3.6f, CampusVehicle.VelaTopSpeedKph / 3.6f, speed);
            Vector3 launch = heading.normalized * Mathf.Lerp(5.2f, 17.8f, force)
                + Vector3.up * Mathf.Lerp(4.6f, 8.2f, force);
            Vector3 twist = Vector3.Cross(Vector3.up, heading) * Mathf.Lerp(2.8f, 7f, Mathf.InverseLerp(3f, 31f, speed));
            for (int i = 0; i < limbs.Length; i++)
            {
                Limb limb = limbs[i];
                Vector3 pivot = limb.Bone.position;
                Vector3 axis = limb.End ? limb.End.position - pivot : limb.Bone.up * limb.Length;
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                var segment = new GameObject(limb.Bone.name + " · physics");
                segment.transform.SetParent(proxies, true);
                segment.transform.SetPositionAndRotation(pivot, rotation);
                visualOffsets[i] = Quaternion.Inverse(rotation) * limb.Bone.rotation;

                var shape = segment.AddComponent<CapsuleCollider>();
                shape.height = Mathf.Max(limb.Radius * 2f, axis.magnitude);
                shape.radius = limb.Radius;
                shape.center = Vector3.up * (limb.End ? axis.magnitude * .49f : limb.Lift);
                colliders[i] = shape;
                var body = segment.AddComponent<Rigidbody>();
                body.mass = limb.Mass;
                body.linearDamping = .20f;
                body.angularDamping = .60f;
                body.maxDepenetrationVelocity = 4f;
                body.maxAngularVelocity = 12f;
                body.solverIterations = 12;
                body.solverVelocityIterations = 5;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                bodies[i] = body;

                for (int j = 0; j < i; j++) Physics.IgnoreCollision(shape, colliders[j]);
                foreach (BoxCollider hull in strikingHulls) Physics.IgnoreCollision(shape, hull);
                if (limb.Parent >= 0)
                {
                    var joint = segment.AddComponent<CharacterJoint>();
                    joint.connectedBody = bodies[limb.Parent];
                    joint.axis = Vector3.up;
                    joint.swingAxis = Vector3.right;
                    joint.lowTwistLimit = new SoftJointLimit { limit = -26f };
                    joint.highTwistLimit = new SoftJointLimit { limit = 26f };
                    joint.swing1Limit = new SoftJointLimit { limit = limb.End ? 43f : 30f };
                    joint.swing2Limit = new SoftJointLimit { limit = limb.End ? 41f : 30f };
                    joint.enableProjection = true;
                    joint.projectionDistance = .10f;
                    joint.projectionAngle = 24f;
                    joint.enablePreprocessing = false;
                }
                body.linearVelocity = launch + Vector3.Cross(twist, Vector3.ClampMagnitude(shape.bounds.center - contact, .65f)) * .35f;
                body.angularVelocity = twist;
            }
            return true;
        }

        internal bool BeginBlast(Vector3 contact, Vector3 heading, float force)
        {
            if (Active || Time.time < nextImpact || force <= 0f) return false;
            age = 0f;
            releasedCar = true;
            strikingCar = null;
            strikingHulls = null;
            beforeImpact = owner.position;
            standingCollider.enabled = false;
            proxies = new GameObject("Blast pose · " + owner.name).transform;
            proxies.SetParent(owner, true);

            Vector3 axis = heading.sqrMagnitude > .001f ? heading.normalized : Vector3.up;
            Vector3 launch = axis * force + Vector3.up * (force * .46f + 2.8f);
            Vector3 twist = Vector3.Cross(Vector3.up, axis) * Mathf.Lerp(3.6f, 10.5f, Mathf.InverseLerp(5f, 18f, force));
            for (int i = 0; i < limbs.Length; i++)
            {
                Limb limb = limbs[i];
                Vector3 pivot = limb.Bone.position;
                Vector3 limbAxis = limb.End ? limb.End.position - pivot : limb.Bone.up * limb.Length;
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, limbAxis.normalized);
                var segment = new GameObject(limb.Bone.name + " · blast physics");
                segment.transform.SetParent(proxies, true);
                segment.transform.SetPositionAndRotation(pivot, rotation);
                visualOffsets[i] = Quaternion.Inverse(rotation) * limb.Bone.rotation;

                var shape = segment.AddComponent<CapsuleCollider>();
                shape.height = Mathf.Max(limb.Radius * 2f, limbAxis.magnitude);
                shape.radius = limb.Radius;
                shape.center = Vector3.up * (limb.End ? limbAxis.magnitude * .49f : limb.Lift);
                colliders[i] = shape;
                var body = segment.AddComponent<Rigidbody>();
                body.mass = limb.Mass;
                body.linearDamping = .20f;
                body.angularDamping = .60f;
                body.maxDepenetrationVelocity = 4f;
                body.maxAngularVelocity = 12f;
                body.solverIterations = 12;
                body.solverVelocityIterations = 5;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                bodies[i] = body;

                for (int j = 0; j < i; j++) Physics.IgnoreCollision(shape, colliders[j]);
                if (limb.Parent >= 0)
                {
                    var joint = segment.AddComponent<CharacterJoint>();
                    joint.connectedBody = bodies[limb.Parent];
                    joint.axis = Vector3.up;
                    joint.swingAxis = Vector3.right;
                    joint.lowTwistLimit = new SoftJointLimit { limit = -26f };
                    joint.highTwistLimit = new SoftJointLimit { limit = 26f };
                    joint.swing1Limit = new SoftJointLimit { limit = limb.End ? 43f : 30f };
                    joint.swing2Limit = new SoftJointLimit { limit = limb.End ? 41f : 30f };
                    joint.enableProjection = true;
                    joint.projectionDistance = .10f;
                    joint.projectionAngle = 24f;
                    joint.enablePreprocessing = false;
                }
                body.linearVelocity = launch + Vector3.Cross(twist, Vector3.ClampMagnitude(shape.bounds.center - contact, .65f)) * .35f;
                body.angularVelocity = twist;
            }
            return true;
        }

        internal void Tick()
        {
            if (Time.deltaTime <= 0f) return;
            if (proxies)
            {
                age += Time.deltaTime;
                for (int i = 0; i < limbs.Length; i++)
                    limbs[i].Bone.SetPositionAndRotation(bodies[i].transform.position, bodies[i].transform.rotation * visualOffsets[i]);
                Vector3 pelvis = bodies[0].position;
                if (!releasedCar && age > .40f && (!strikingCar || (strikingCar.position - pelvis).sqrMagnitude > 11.6f))
                {
                    foreach (BoxCollider hull in strikingHulls)
                        if (hull)
                            foreach (Collider shape in colliders) Physics.IgnoreCollision(shape, hull, false);
                    releasedCar = true;
                }
                if (age >= 4.5f || pelvis.y < -1.8f ||
                    (age >= 1.9f && bodies[0].linearVelocity.sqrMagnitude < .46f && bodies[0].angularVelocity.sqrMagnitude < 1.9f))
                    BeginStanding(pelvis);
            }
            if (standTime <= 0f) return;
            standTime = Mathf.MoveTowards(standTime, 0f, Time.deltaTime);
            float amount = Mathf.SmoothStep(0f, 1f, 1f - standTime / .62f);
            for (int i = 0; i < limbs.Length; i++)
                limbs[i].Bone.SetPositionAndRotation(Vector3.Lerp(fallen[i].position, standing[i].position, amount),
                    Quaternion.Slerp(fallen[i].rotation, standing[i].rotation, amount));
            if (standTime <= 0f)
            {
                RestoreBones();
                standingCollider.enabled = true;
                nextImpact = Time.time + .90f;
            }
        }

        private void BeginStanding(Vector3 pelvis)
        {
            for (int i = 0; i < limbs.Length; i++)
                fallen[i] = new Pose(limbs[i].Bone.position, limbs[i].Bone.rotation);
            RemoveProxies();
            Vector3 feet;
            if (!TryStandingAt(pelvis, out feet) && !TryStandingAt(beforeImpact, out feet) && !TryStandingAt(home, out feet))
                feet = home;
            owner.position = feet;
            RestoreBones();
            for (int i = 0; i < limbs.Length; i++)
                standing[i] = new Pose(limbs[i].Bone.position, limbs[i].Bone.rotation);
            // If a fall ends off the walkable site, recover at a known path point.
            if ((feet - pelvis).sqrMagnitude > 16f)
            {
                standingCollider.enabled = true;
                nextImpact = Time.time + .9f;
                return;
            }
            standTime = .62f;
        }

        private bool TryStandingAt(Vector3 location, out Vector3 feet)
        {
            feet = default;
            if (Mathf.Abs(location.x) > CampusLayout.HalfWidth || Mathf.Abs(location.z) > CampusLayout.HalfDepth ||
                CampusLayout.LakeDistance(location) < -.2f ||
                !Physics.Raycast(location + Vector3.up * 1.8f, Vector3.down, out RaycastHit ground,
                    4.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                ground.normal.y < .68f || ground.collider.attachedRigidbody) return false;
            feet = ground.point + Vector3.up * .046f;
            return !Physics.CheckCapsule(feet + Vector3.up * (radius + .035f), feet + Vector3.up * (height - radius),
                radius * .92f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal void Cancel()
        {
            if (!Active) return;
            RemoveProxies();
            RestoreBones();
            owner.position = beforeImpact;
            standTime = 0f;
            standingCollider.enabled = true;
        }

        private void RemoveProxies()
        {
            if (!proxies) return;
            proxies.gameObject.SetActive(false);
            Object.Destroy(proxies.gameObject);
            proxies = null;
            strikingCar = null;
            strikingHulls = null;
        }

        private void RestoreBones()
        {
            for (int i = 0; i < limbs.Length; i++)
                limbs[i].Bone.SetLocalPositionAndRotation(localPositions[i], localRotations[i]);
        }
    }
}
