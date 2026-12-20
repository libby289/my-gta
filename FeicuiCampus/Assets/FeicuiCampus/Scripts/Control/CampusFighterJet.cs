using System;
using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    // Fictional player aircraft. The FBX owns the silhouette and the rig owns its sockets.
    // Two handling modes share one Rigidbody:
    //   Grounded - taxi like a car: W throttle, S brake then reverse, A/D steer, Space+speed lifts off.
    //   Flight   - A/D turn the heading (the model only banks visually), Space/Ctrl pitch, S airbrake
    //              that can bleed any airspeed down to a stationary hover, W spools back up.
    // The body never rolls in flight, so releasing the turn leaves the aircraft level by construction.
    [DisallowMultipleComponent]
    public sealed class CampusFighterJet : MonoBehaviour
    {
        // Shell: straight aimed round from the wing hardpoints. Nuke: belly-released campus-wide round.
        public enum AmmoMode { Shell = 0, Nuke = 1 }

        [Serializable]
        public struct InputState
        {
            [Range(0f, 1f)] public float Throttle; // W
            [Range(-1f, 1f)] public float Pitch;   // +1 nose up (Space), -1 nose down (Ctrl)
            [Range(-1f, 1f)] public float Steer;   // +1 right (D), -1 left (A)
            public bool Brake;                     // S: ground brake/reverse, air airbrake
            public bool Boost;                     // Shift
        }

        private const float MaxSpeed = 185f;
        private const float BoostSpeed = 235f;
        private const float StallSpeed = 24f;
        private const float DefaultMass = 6200f;
        internal const float BombCooldown = .62f;
        internal const float NukeCooldown = 4f;
        public const float ShellSpeed = 260f;      // m/s, straight-line rounds are not ballistic
        public const float AimFallbackRange = 1500f;
        private const float MinAimDistance = 3f;   // closer aim hits fall back to the view axis
        private const float MinAimForwardDot = .08f;
        private const float BellyDrop = .65f;      // belly centre below the flight pivot
        private const float HoverLandSpeed = 1.5f; // at or below this the aircraft hovers instead of touching down

        // Ground handling (metres / seconds).
        private const float GroundMaxSpeed = 46f;
        private const float ReverseMaxSpeed = 12f;
        private const float GroundAccel = 11f;
        private const float ReverseAccel = 6f;
        private const float GroundBrake = 26f;
        private const float GroundCoast = 3.2f;
        private const float TakeoffSpeed = 32f;

        // Flight handling.
        private const float MaxTurnRate = 44f;     // deg/s at full authority
        private const float MaxPitchRate = 48f;    // deg/s at full authority
        private const float MaxPitchUp = 48f;
        private const float MaxPitchDown = 55f;
        private const float MaxBank = 30f;         // visual roll into a turn
        private const float BankSmoothTime = .28f;
        private const float PitchAutoLevel = 10f;  // deg/s back toward level when no pitch input
        private const float AirBrakeDecel = 55f;   // S bleeds speed all the way down to a hover
        private const float CruiseFloor = StallSpeed * 1.1f;
        private const float RestClearance = .67f;  // pivot height above ground with wheels down
        private const float GroundContact = .95f;
        private const float LiftoffGrace = .7f;

        private static readonly RaycastHit[] aimHits = new RaycastHit[96];
        private Rigidbody body;
        private JadeJetRig rig;
        private JadeJetExhaust exhaust;
        private CampusJetAudio engineAudio;
        private readonly RaycastHit[] gearHits = new RaycastHit[16];
        private bool releaseRight;
        private Vector2 deflection;
        private InputState input;
        private GameObject pilot;
        private Transform pilotOriginalParent;
        private bool pilotControllerWasEnabled;
        private bool pilotRigidbodyWasKinematic;
        private float bombReadyAt;
        private float nukeReadyAt;
        private AmmoMode ammoMode = AmmoMode.Shell;
        private float currentSpeed; // signed on the ground (reverse < 0), non-negative in flight
        private bool grounded = true;
        private float groundYaw;
        private float liftoffGrace;
        private float bankAngle, bankVelocity;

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
        public AmmoMode Ammo => ammoMode;
        public string AmmoDisplayName => ammoMode == AmmoMode.Nuke ? "核弹" : "炮弹";
        // Remaining cooldown of the selected round; each round keeps its own timer.
        internal float BombCooldownRemaining => Mathf.Max(0f, (ammoMode == AmmoMode.Nuke ? nukeReadyAt : bombReadyAt) - Time.time);
        internal float CurrentCooldownSeconds => ammoMode == AmmoMode.Nuke ? NukeCooldown : BombCooldown;
        internal float BombReadyRemaining => Mathf.Max(0f, bombReadyAt - Time.time);
        internal float NukeReadyRemaining => Mathf.Max(0f, nukeReadyAt - Time.time);
        public float SpeedMps => Mathf.Abs(currentSpeed);
        public float SpeedKph => Mathf.Abs(currentSpeed) * 3.6f;
        public float MaxSpeedKph => Boosting ? BoostSpeed * 3.6f : MaxSpeed * 3.6f;
        public bool Boosting => input.Boost && input.Throttle > .05f;
        public bool Grounded => grounded;
        internal float ThrottleInput => Mathf.Clamp01(input.Throttle);
        public float BankDegrees => bankAngle;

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
            engineAudio = gameObject.AddComponent<CampusJetAudio>();
            engineAudio.Bind(this);
            grounded = true;
            groundYaw = transform.eulerAngles.y;
            currentSpeed = 0f;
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
            Bank(0f);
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
            Bank(0f);
            SetInput(default);
            // A parked aircraft stays parked; never creep away after the pilot steps out.
            if (grounded && body)
            {
                currentSpeed = 0f;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            return leaving;
        }

        public void Pose(Vector3 position, Quaternion rotation, float speedMps = 0f)
        {
            body.position = position;
            body.rotation = rotation;
            currentSpeed = Mathf.Clamp(speedMps, 0f, BoostSpeed);
            body.linearVelocity = rotation * Vector3.forward * currentSpeed;
            body.angularVelocity = Vector3.zero;
            groundYaw = rotation.eulerAngles.y;
            grounded = ProbeGround(3f, out float clearance) && clearance <= GroundContact + .35f;
            liftoffGrace = 0f;
            bankAngle = 0f;
            bankVelocity = 0f;
            CheckGear();
        }

        public void Pose(Transform anchor, float speedMps = 0f)
        {
            if (anchor == null) return;
            Pose(anchor.position, anchor.rotation, speedMps);
        }

        public void SetInput(InputState state)
        {
            state.Throttle = Mathf.Clamp01(state.Throttle);
            state.Pitch = Mathf.Clamp(state.Pitch, -1f, 1f);
            state.Steer = Mathf.Clamp(state.Steer, -1f, 1f);
            input = state;
            if (exhaust) exhaust.SetPower(Mathf.Clamp01(state.Throttle), Boosting, IsOccupied);
        }

        public void SetInput(float throttle, float pitch, float steer, bool brake = false, bool boost = false)
        {
            SetInput(new InputState
            {
                Throttle = throttle,
                Pitch = pitch,
                Steer = steer,
                Brake = brake,
                Boost = boost
            });
        }

        // Switch the selected round: Shell (aimed, straight) <-> Nuke (belly release). Q in flight.
        public void CycleAmmo()
        {
            ammoMode = ammoMode == AmmoMode.Nuke ? AmmoMode.Shell : AmmoMode.Nuke;
        }

        // Crosshair point: the nearest solid thing under the centre of the view, ignoring the
        // aircraft and its pilot. Nothing in range resolves to a far point along the view axis.
        public static Vector3 ResolveAimPoint(Camera view, Transform jetRoot, Transform pilot = null)
        {
            if (!view)
                return jetRoot ? jetRoot.position + jetRoot.forward * 200f : Vector3.zero;
            Transform aim = view.transform;
            Vector3 origin = aim.position;
            Vector3 forward = aim.forward;
            if (forward.sqrMagnitude < .0001f) forward = Vector3.forward;
            int count = Physics.RaycastNonAlloc(origin, forward, aimHits, AimFallbackRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Vector3 point = origin + forward * AimFallbackRange;
            for (int i = 0; i < count; ++i)
            {
                RaycastHit hit = aimHits[i];
                Collider other = hit.collider;
                if (other == null || hit.distance >= nearest) continue;
                Transform t = other.transform;
                if (jetRoot != null && t.IsChildOf(jetRoot)) continue;
                if (pilot != null && t.IsChildOf(pilot)) continue;
                nearest = hit.distance;
                point = hit.point;
            }
            return point;
        }

        // Fire the selected round towards the given aim point (Shell) or straight down (Nuke).
        public bool Fire(Vector3 aimPoint)
        {
            if (ammoMode == AmmoMode.Nuke) return DropNuke() != null;
            Camera view = Camera.main;
            Vector3 fallback = view ? view.transform.forward : transform.forward;
            return LaunchShell(aimPoint, fallback, null, null) != null;
        }

        // Fire the selected round along the view's centre ray (the flight crosshair).
        public bool FireAt(Camera view)
        {
            if (ammoMode == AmmoMode.Nuke) return DropNuke() != null;
            if (!view) view = Camera.main;
            if (!view) return Fire(transform.position + transform.forward * 400f);
            Vector3 aimPoint = ResolveAimPoint(view, transform, pilot ? pilot.transform : null);
            return LaunchShell(aimPoint, view.transform.forward, null, null) != null;
        }

        // Aimed shell from the wing hardpoints. Kept as the shell-only entry point for old callers.
        public CampusBombProjectile DropBomb(CampusBombProjectile.LaunchSettings settings = null,
            CampusBombProjectile.ImpactHandler callback = null)
        {
            Camera view = Camera.main;
            if (view)
            {
                Vector3 aimPoint = ResolveAimPoint(view, transform, pilot ? pilot.transform : null);
                return LaunchShell(aimPoint, view.transform.forward, settings, callback);
            }
            return LaunchShell(transform.position + transform.forward * 400f, transform.forward, settings, callback);
        }

        public CampusBombProjectile ReleaseBomb(CampusBombProjectile.LaunchSettings settings = null,
            CampusBombProjectile.ImpactHandler callback = null) => DropBomb(settings, callback);

        // Belly release: the nuke leaves from under the fuselage with no forward inheritance.
        public CampusNukeProjectile DropNuke()
        {
            if (!body || Time.time < nukeReadyAt) return null;
            nukeReadyAt = Time.time + NukeCooldown;
            Vector3 belly = transform.TransformPoint(new Vector3(0f, -BellyDrop, 0f));
            CampusNukeProjectile nuke = CampusNukeProjectile.Drop(gameObject, belly);
            if (nuke) CampusCombatAudio.PlayNukeDrop(belly);
            return nuke;
        }

        private CampusBombProjectile LaunchShell(Vector3 aimPoint, Vector3 fallbackForward,
            CampusBombProjectile.LaunchSettings settings, CampusBombProjectile.ImpactHandler callback)
        {
            Transform station = BombHardpoint;
            if (Time.time < bombReadyAt || !station || !body) return null;
            Vector3 muzzle = station.position;
            Vector3 toAim = aimPoint - muzzle;
            float distance = toAim.magnitude;
            Vector3 fallback = fallbackForward.sqrMagnitude > .0001f ? fallbackForward.normalized : transform.forward;
            // A hit right next to the hardpoint (or behind the view axis) would fire backwards;
            // fall back to the view direction so the round still leaves along the crosshair.
            Vector3 direction = distance < MinAimDistance || distance <= .0001f ||
                Vector3.Dot(toAim / distance, fallback) < MinAimForwardDot
                ? fallback : toAim / distance;
            releaseRight = !releaseRight;
            bombReadyAt = Time.time + BombCooldown;
            var launch = settings != null ? settings.Clone() : new CampusBombProjectile.LaunchSettings();
            // Straight, gravity-free line from the muzzle to the crosshair point. The airframe's
            // velocity is deliberately not inherited: the aim point was taken at release time and
            // adding up to 235 m/s of airspeed would bend the round far past it.
            launch.UseGravity = false;
            launch.Speed = ShellSpeed;
            launch.InitialVelocity = Vector3.zero;
            CampusBombProjectile round = CampusBombProjectile.Launch(gameObject, muzzle, direction, launch, callback);
            if (round) CampusCombatAudio.PlayShellLaunch(muzzle);
            return round;
        }

        private void FixedUpdate()
        {
            if (!body) return;
            if (!IsOccupied && body.IsSleeping()) return;
            CheckGear();
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f) return;
            if (grounded) GroundStep(dt, IsOccupied);
            else AirStep(dt, IsOccupied);
        }

        // Ground taxi: car-like longitudinal control and yaw steering, no pitch or roll.
        private void GroundStep(float dt, bool piloted)
        {
            float throttle = piloted ? Mathf.Clamp01(input.Throttle) : 0f;
            bool brake = piloted && input.Brake;
            float steer = piloted ? Mathf.Clamp(input.Steer, -1f, 1f) : 0f;

            if (brake)
            {
                // Brake to a stop first; holding S past zero engages reverse.
                float rate = currentSpeed > 0f ? GroundBrake : ReverseAccel;
                currentSpeed = Mathf.MoveTowards(currentSpeed, piloted ? -ReverseMaxSpeed : 0f, rate * dt);
            }
            else if (throttle > .05f)
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, GroundMaxSpeed, GroundAccel * dt);
            }
            else
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, GroundCoast * dt);
            }

            float absSpeed = Mathf.Abs(currentSpeed);
            if (steer != 0f && absSpeed > .05f)
            {
                // Steering fades in as the wheels roll and tightens less at speed, like a car.
                float engaged = Mathf.Clamp01(absSpeed / 3f);
                float maxYaw = Mathf.Lerp(70f, 26f, Mathf.InverseLerp(0f, GroundMaxSpeed, absSpeed));
                float yawRate = steer * maxYaw * engaged * Mathf.Sign(currentSpeed);
                groundYaw = Mathf.Repeat(groundYaw + yawRate * dt, 360f);
            }

            Quaternion flat = Quaternion.Euler(0f, groundYaw, 0f);
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, flat, 220f * dt));
            body.linearVelocity = flat * Vector3.forward * currentSpeed;
            body.angularVelocity = Vector3.zero;
            KeepInsideCampus();

            if (piloted && input.Pitch > .1f && currentSpeed >= TakeoffSpeed)
            {
                grounded = false;
                liftoffGrace = LiftoffGrace;
            }
        }

        // Flight: heading turns on world up, pitch about the wings, never any roll torque.
        private void AirStep(float dt, bool piloted)
        {
            if (liftoffGrace > 0f) liftoffGrace -= dt;

            // Only count as touchdown when the nose is not climbing: during the first second
            // after rotation the aircraft is still near wheel height but must not stick back down.
            // A stationary hover (airbrake held to 0 m/s) never touches down by itself either:
            // it keeps its altitude until the pilot spools up or sets the aircraft down.
            if (liftoffGrace <= 0f && currentSpeed > HoverLandSpeed && transform.forward.y < .05f &&
                ProbeGround(1.6f, out float clearance) && clearance <= GroundContact + .15f)
            {
                // Touchdown: hand control back to the taxi model on the ground plane.
                grounded = true;
                Vector3 forward = transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > .0001f)
                    groundYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                else
                    groundYaw = transform.eulerAngles.y;
                currentSpeed = Mathf.Clamp(currentSpeed, -ReverseMaxSpeed, GroundMaxSpeed);
                body.angularVelocity = Vector3.zero;
                return;
            }

            float throttle = piloted ? Mathf.Clamp01(input.Throttle) : 0f;
            bool brake = piloted && input.Brake;
            float steer = piloted ? Mathf.Clamp(input.Steer, -1f, 1f) : 0f;
            float limit = Boosting ? BoostSpeed : MaxSpeed;

            // S is the airbrake: it bleeds any airspeed, boost included, all the way to 0 m/s.
            // At 0 the aircraft hovers on the spot (the velocity target below is zero and the body
            // has no gravity); releasing S keeps it there until W spools the engine back up.
            if (brake)
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, AirBrakeDecel * dt);
            else if (throttle > .05f)
                currentSpeed = Mathf.MoveTowards(currentSpeed, limit, (Boosting ? 58f : 30f) * dt);
            else if (currentSpeed > CruiseFloor)
                currentSpeed = Mathf.MoveTowards(currentSpeed, CruiseFloor, 5f * dt);

            // Heading: steer turns the nose around world up; releasing the key stops the turn.
            // Even at 0 m/s the floor of .55 authority keeps yaw and pitch fully usable.
            float authority = Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(StallSpeed * .6f, 70f, currentSpeed));
            float yawRate = steer * MaxTurnRate * authority; // deg/s

            // Pitch: Space up, Ctrl down, clamped so the aircraft cannot loop; no input eases toward level.
            float pitch = Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float pitchCommand = piloted ? Mathf.Clamp(input.Pitch, -1f, 1f) : 0f;
            float pitchRate;
            if (pitchCommand > .05f)
                pitchRate = pitch < MaxPitchUp ? pitchCommand * MaxPitchRate * authority : 0f;
            else if (pitchCommand < -.05f)
                pitchRate = pitch > -MaxPitchDown ? pitchCommand * MaxPitchRate * authority : 0f;
            else
                pitchRate = Mathf.Abs(pitch) > .25f ? -Mathf.Sign(pitch) * Mathf.Min(PitchAutoLevel, Mathf.Abs(pitch) * 3f) : 0f;

            Vector3 target = Vector3.up * (yawRate * Mathf.Deg2Rad) + transform.right * (-pitchRate * Mathf.Deg2Rad);
            body.angularVelocity = Vector3.Lerp(body.angularVelocity, target, 1f - Mathf.Exp(-8f * dt));

            Vector3 velocity = transform.forward * currentSpeed;
            body.AddForce((velocity - body.linearVelocity) * 8.5f, ForceMode.Acceleration);
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, limit);
            KeepInsideCampus();
        }

        // The campus teleporter (CampusGame out-of-bounds guard) would otherwise Warp the pilot
        // out of the jet and to the start as soon as a fast aircraft crosses the map edge.
        // Keep the airframe inside the same rectangle with a soft wall instead: heading can
        // still be turned with A/D, then the aircraft leaves the boundary under its own power.
        private void KeepInsideCampus()
        {
            const float margin = 8f;
            float limX = Mathf.Max(1f, CampusLayout.HalfWidth - margin);
            float limZ = Mathf.Max(1f, CampusLayout.HalfDepth - margin);
            Vector3 p = body.position;
            float x = Mathf.Clamp(p.x, -limX, limX);
            float z = Mathf.Clamp(p.z, -limZ, limZ);
            if (x != p.x || z != p.z) body.position = new Vector3(x, p.y, z);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            var command = new Vector2(input.Pitch, input.Steer);
            if (deflection != command)
            {
                deflection = Vector2.MoveTowards(deflection, command, dt * 7f);
                rig.SetElevators(deflection.x, deflection.y);
            }
            // Cosmetic bank into the turn; SmoothDamp brings the wings back to level on release.
            float targetBank = grounded ? 0f : -Mathf.Clamp(input.Steer, -1f, 1f) * MaxBank;
            if (dt > 0f)
            {
                bankAngle = Mathf.SmoothDamp(bankAngle, targetBank, ref bankVelocity, BankSmoothTime, 240f, dt);
                if (Mathf.Abs(bankAngle - targetBank) < .02f && Mathf.Abs(bankVelocity) < .05f)
                {
                    bankAngle = targetBank;
                    bankVelocity = 0f;
                }
            }
            rig.SetBank(bankAngle);
        }

        private void Bank(float angle)
        {
            bankAngle = angle;
            bankVelocity = 0f;
            rig?.SetBank(angle);
        }

        private void CheckGear()
        {
            // Separate thresholds prevent gear chatter. Ignore our own compound body,
            // and measure clearance over the actual surface rather than world Y alone.
            float range = GearDown ? 14f : 8f;
            bool down = ProbeGround(range, out _);
            if (down != GearDown) rig.SetGear(down, IsOccupied);
        }

        private bool ProbeGround(float range, out float clearance)
        {
            clearance = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(body.position, Vector3.down, gearHits, range,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
            {
                RaycastHit hit = gearHits[i];
                if (hit.rigidbody == body) continue;
                if (hit.distance < clearance) clearance = hit.distance;
            }
            return clearance < float.PositiveInfinity;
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
