using System;
using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    // Fictional player aircraft. The FBX owns the silhouette and the rig owns its sockets.
    [DisallowMultipleComponent]
    public sealed class CampusFighterJet : MonoBehaviour
    {
        [Serializable]
        public struct InputState
        {
            [Range(-1f, 1f)] public float Throttle;
            [Range(-1f, 1f)] public float Pitch;
            [Range(-1f, 1f)] public float Roll;
            [Range(-1f, 1f)] public float Yaw;
            public bool AirBrake;
            public bool Boost;
        }

        private const float MaxSpeed = 185f;
        private const float BoostSpeed = 235f;
        private const float StallSpeed = 24f;
        private const float DefaultMass = 6200f;
        internal const float BombCooldown = .62f;

        private Rigidbody body;
        private JadeJetRig rig;
        private JadeJetExhaust exhaust;
        private readonly RaycastHit[] gearHits = new RaycastHit[8];
        private bool releaseRight;
        private Vector2 deflection;
        private InputState input;
        private GameObject pilot;
        private Transform pilotOriginalParent;
        private bool pilotControllerWasEnabled;
        private bool pilotRigidbodyWasKinematic;
        private float bombReadyAt;
        private float currentSpeed;

        public static CampusFighterJet Create(Transform parent, Vector3 position, Quaternion rotation,
            Color accent = default, string displayName = "Feicui Falcon")
        {
            if (accent == default) accent = new Color32(14, 149, 175, 255);
            var host = new GameObject(string.IsNullOrWhiteSpace(displayName) ? "Feicui Falcon" : displayName.Trim());
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(position, rotation);
            var jet = host.AddComponent<CampusFighterJet>();
            if (jet.Initialize(accent)) return jet;
            host.SetActive(false);
            Destroy(host);
            return null;
        }

        public bool IsOccupied => pilot != null;
        public GameObject Pilot => pilot;
        public Transform Seat => rig?.Seat;
        public Transform Eye => rig?.Eye;
        public Transform ExitPoint => rig?.Board;
        public Transform BombHardpoint => releaseRight ? rig?.BombR : rig?.BombL;
        public bool GearDown => rig != null && rig.GearDown;
        internal float BombCooldownRemaining => Mathf.Max(0f, bombReadyAt - Time.time);
        public float SpeedMps => currentSpeed;
        public float SpeedKph => currentSpeed * 3.6f;
        public float MaxSpeedKph => Boosting ? BoostSpeed * 3.6f : MaxSpeed * 3.6f;
        public bool Boosting => input.Boost && input.Throttle > .05f;

        private bool Initialize(Color accent)
        {
            rig = new JadeJetRig();
            if (!rig.Bind(transform, accent)) return false;

            body = gameObject.AddComponent<Rigidbody>();
            body.mass = DefaultMass;
            body.useGravity = false;
            body.linearDamping = .06f;
            body.angularDamping = 1.8f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = 2.7f;
            body.centerOfMass = new Vector3(0f, -.15f, -.35f);

            exhaust = JadeJetExhaust.Attach(rig.NozzleL, rig.NozzleR);
            SetInput(default);
            return true;
        }

        public bool Enter(GameObject player)
        {
            if (player == null || IsOccupied || !Seat || !isActiveAndEnabled) return false;
            pilot = player;
            pilotOriginalParent = player.transform.parent;
            var controller = player.GetComponent<CharacterController>();
            if (controller != null)
            {
                pilotControllerWasEnabled = controller.enabled;
                controller.enabled = false;
            }
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                pilotRigidbodyWasKinematic = rb.isKinematic;
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }
            }
            player.transform.SetParent(Seat, false);
            player.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            rig.SetGear(GearDown, true);
            SetInput(default);
            return true;
        }

        public GameObject Exit()
        {
            if (pilot == null) return null;
            GameObject leaving = pilot;
            Transform target = ExitPoint ? ExitPoint : transform;
            leaving.transform.SetParent(pilotOriginalParent, true);
            leaving.transform.SetPositionAndRotation(target.position + Vector3.up * .04f,
                Quaternion.Euler(0f, target.eulerAngles.y, 0f));
            var controller = leaving.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = pilotControllerWasEnabled;
            var rb = leaving.GetComponent<Rigidbody>();
            if (rb != null && !pilotRigidbodyWasKinematic)
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            pilot = null;
            pilotOriginalParent = null;
            rig.SetGear(GearDown, false);
            SetInput(default);
            return leaving;
        }

        public void Pose(Vector3 position, Quaternion rotation, float speedMps = 0f)
        {
            body.position = position;
            body.rotation = rotation;
            currentSpeed = Mathf.Clamp(speedMps, 0f, BoostSpeed);
            body.linearVelocity = rotation * Vector3.forward * currentSpeed;
            body.angularVelocity = Vector3.zero;
            CheckGear();
        }

        public void Pose(Transform anchor, float speedMps = 0f)
        {
            if (anchor == null) return;
            Pose(anchor.position, anchor.rotation, speedMps);
        }

        public void SetInput(InputState state)
        {
            state.Throttle = Mathf.Clamp(state.Throttle, -1f, 1f);
            state.Pitch = Mathf.Clamp(state.Pitch, -1f, 1f);
            state.Roll = Mathf.Clamp(state.Roll, -1f, 1f);
            state.Yaw = Mathf.Clamp(state.Yaw, -1f, 1f);
            input = state;
            if (exhaust) exhaust.SetPower(Mathf.Clamp01(state.Throttle), Boosting, IsOccupied);
        }

        public void SetInput(float throttle, float pitch, float roll, float yaw, bool boost = false, bool airBrake = false)
        {
            SetInput(new InputState
            {
                Throttle = throttle,
                Pitch = pitch,
                Roll = roll,
                Yaw = yaw,
                Boost = boost,
                AirBrake = airBrake
            });
        }

        public CampusBombProjectile DropBomb(CampusBombProjectile.LaunchSettings settings = null,
            CampusBombProjectile.ImpactHandler callback = null)
        {
            Transform station = BombHardpoint;
            if (Time.time < bombReadyAt || !station) return null;
            releaseRight = !releaseRight;
            bombReadyAt = Time.time + BombCooldown;
            var launch = settings != null ? settings.Clone() : new CampusBombProjectile.LaunchSettings();
            launch.UseGravity = true;
            launch.InitialVelocity += body.linearVelocity;
            return CampusBombProjectile.Launch(gameObject, station.position, transform.forward, launch, callback);
        }

        public CampusBombProjectile ReleaseBomb(CampusBombProjectile.LaunchSettings settings = null,
            CampusBombProjectile.ImpactHandler callback = null) => DropBomb(settings, callback);

        private void FixedUpdate()
        {
            if (!body || (!IsOccupied && body.IsSleeping() && input.Throttle <= 0f)) return;
            CheckGear();
            float dt = Time.fixedDeltaTime;
            float limit = Boosting ? BoostSpeed : MaxSpeed;
            float throttle = Mathf.Clamp01(input.Throttle);
            float desired = throttle > .02f ? Mathf.Lerp(StallSpeed, limit, throttle) : 0f;
            currentSpeed = Mathf.MoveTowards(currentSpeed, desired, (Boosting ? 72f : 48f) * dt);
            if (input.AirBrake) currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 110f * dt);

            float air = Mathf.Clamp01(currentSpeed / MaxSpeed);
            // Ramp rotation in during the ground roll. A limited rate avoids burying the
            // long tail in the apron while accelerating with W + Space held together.
            float authority = Mathf.InverseLerp(3f, StallSpeed, currentSpeed);
            var rates = new Vector3(-input.Pitch * Mathf.Lerp(.84f, 1.18f, air),
                input.Yaw * 1.85f, -input.Roll * 1.7f) * authority;
            Vector3 localSpin = Quaternion.Inverse(body.rotation) * body.angularVelocity;
            body.AddRelativeTorque((rates - localSpin) * 10f, ForceMode.Acceleration);

            // Match the velocity vector, not just its magnitude: at cruise the old
            // scalar difference was zero even after banking or pitching away from it.
            Vector3 velocity = body.rotation * Vector3.forward * currentSpeed;
            body.AddForce((velocity - body.linearVelocity) * 8.5f, ForceMode.Acceleration);
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, limit);
        }

        private void LateUpdate()
        {
            var command = new Vector2(input.Pitch, input.Roll);
            if (deflection == command) return;
            deflection = Vector2.MoveTowards(deflection, command, Time.deltaTime * 7f);
            rig.SetElevators(deflection.x, deflection.y);
        }

        private void CheckGear()
        {
            // Separate thresholds prevent gear chatter. Ignore our own compound body,
            // and measure clearance over the actual surface rather than world Y alone.
            float range = GearDown ? 14f : 8f;
            int count = Physics.RaycastNonAlloc(body.position, Vector3.down, gearHits, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool down = false;
            for (int i = 0; i < count; ++i)
                if (gearHits[i].rigidbody != body) { down = true; break; }
            if (down != GearDown) rig.SetGear(down, IsOccupied);
        }

        private void OnDestroy() => rig?.Release();

        private void OnDisable()
        {
            // Unity forbids reparenting children while the seat hierarchy is being unloaded.
            if (pilot != null && Seat && Seat.gameObject.activeInHierarchy) Exit();
            SetInput(default);
        }
    }
}
