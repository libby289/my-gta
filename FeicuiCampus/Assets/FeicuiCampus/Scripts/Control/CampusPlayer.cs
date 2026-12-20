using System;
using UnityEngine;
using UnityEngine.InputSystem;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(100)]
    public sealed class CampusPlayer : MonoBehaviour
    {
        private const float Height = 1.56f;
        private const float Radius = 0.325f;
        private const float WalkSpeed = 3.15f;
        private const float RunSpeed = 5.75f;
        private const float Gravity = 22f;
        private const float JumpSpeed = 6.65f;
        private const float DoorRange = 1.55f;
        private const float SwimOffset = 1.01f;
        private const float SwimSpeed = 2.68f;
        private const float FighterBoardRange = 1.65f; // Around the marked step on the gate side.
        private const float FighterSeatRange = 3.55f; // Also reachable from the opposite wing.
        private static readonly Vector2[] ExitOffsets =
        {
            new(-1.57f, 0.18f), new(1.57f, 0.18f), new(-1.70f, -1.15f), new(1.70f, -1.15f),
            new(0f, -2.66f), new(0f, 2.66f), new(-2.05f, 1.19f), new(2.05f, 1.19f),
            new(-2.4f, 0f), new(2.4f, 0f)
        };

        private static readonly Vector2[] SportsCarExitOffsets =
        {
            new(-1.86f, -0.62f), new(1.86f, -0.62f), new(-1.76f, -1.48f), new(1.76f, -1.48f),
            new(0f, -2.84f), new(0f, 2.90f), new(-2.52f, 0.02f), new(2.52f, 0.02f)
        };

        private readonly RaycastHit[] queryHits = new RaycastHit[32];
        private CharacterController controller;
        private CampusOrbitCamera orbit;
        private CampusFirstPersonHands hands;
        private CampusAvatar avatar;
        private CampusCombatController combat;
        private CampusCombatHealth combatHealth;
        private CampusVehicle vehicle;
        private CampusBicycle bicycle;
        private CampusFighterJet fighterJet;
        private CampusFighterJet ownedFighterJet;
        private CampusFighterHud fighterHud;
        private float retryFighterAt;
        private bool fighterAboard;
        private float swimTime, wakeDelay, swimVertical, swimPhase, gestureStart;
        private Vector3 lastBoardingPosition;
        private Quaternion lastBoardingRotation;
        private Vector3 planarVelocity;
        private float verticalSpeed;
        private float coyoteTime;
        private float jumpBuffer;
        private bool grounded;
        private bool controlsEnabled = true;
        private bool aboard;
        private bool cursorRequested;
        private float stepSpeed, landing, turnRate, steering, gestureEnd;
        private Vector3 stepDirection;
        private CampusFrogActor.Motion gesture;
        private bool skipClick;
        internal CampusFrogActor Frog => avatar?.Actor;
        public bool FirstPerson => orbit?.FirstPerson == true;

        public bool ControlsEnabled
        {
            get => controlsEnabled;
            set
            {
                if (controlsEnabled == value)
                    return;

                controlsEnabled = value;
                if (value) skipClick = true;
                if (!value)
                {
                    planarVelocity = Vector3.zero;
                    jumpBuffer = 0f;
                    if (vehicle != null)
                        vehicle.SetPedals(Vector2.zero, false);
                    if (bicycle != null) bicycle.SetInput(0, 0, true);
                    if (fighterAboard && fighterJet != null) fighterJet.SetInput(default);
                }
                UpdateCursor();
            }
        }

        public bool IsDriving => vehicle != null && vehicle.Driver == this;
        public bool IsCycling => bicycle != null && bicycle.IsRidden;
        internal CampusFighterJet Fighter => fighterJet;
        internal CampusVehicle CurrentVehicle => IsDriving ? vehicle : null;
        public bool IsFlying => fighterAboard && fighterJet != null && fighterJet.IsOccupied && fighterJet.Pilot == gameObject;
        public bool IsMounted => IsDriving || IsCycling || IsFlying;
        public bool IsSwimming { get; private set; }
        internal bool CanSwim { get; set; } = true;
        public float SpeedKph => IsDriving ? vehicle.SpeedKph : IsCycling ? bicycle.SpeedKph : IsFlying ? fighterJet.SpeedKph : 0f;
        internal float SpeedometerLimitKph => IsDriving ? vehicle.SpeedometerLimitKph :
            IsFlying ? fighterJet.MaxSpeedKph : 26f;
        public Transform TrackedTransform => IsDriving ? vehicle.transform :
            IsCycling ? bicycle.transform : IsFlying ? fighterJet.transform : transform;
        public Camera ViewCamera => orbit?.Camera;
        public CampusCombatController Combat => combat;
        public CampusCombatHealth CombatHealth => combatHealth;
        public event Action InteractPressed;
        internal event Action<float> EnteredWater;

        public string VehiclePrompt
        {
            get
            {
                if (!ControlsEnabled || orbit == null || !isActiveAndEnabled || IsSwimming) return string.Empty;
                if (IsFlying) return "E  ·  离开战斗机";
                if (IsCycling) return "E  ·  下单车";
                if (IsDriving) return vehicle.SpeedKph <= CampusVehicle.ExitSpeedKph ? "E  ·  下车" : "Space  ·  刹车，停稳后下车";
                if (FindBicycle() != null) return "E  ·  骑单车";
                if (FindFighterJet() != null) return "E  ·  驾驶战斗机";
                return FindVehicle()?.BoardPrompt ?? string.Empty;
            }
        }

        public void Configure(Camera camera)
        {
            if (camera == null)
                throw new ArgumentNullException(nameof(camera));
            if (orbit != null)
                return;

            controller = GetComponent<CharacterController>();
            controller.height = Height;
            controller.radius = Radius;
            controller.center = Vector3.up * (Height * 0.5f);
            controller.stepOffset = 0.29f;
            controller.slopeLimit = 48f;
            controller.skinWidth = 0.032f;
            controller.minMoveDistance = 0f;

            avatar = new CampusAvatar(transform);
            hands = new CampusFirstPersonHands(transform);
            combatHealth = gameObject.AddComponent<CampusCombatHealth>();
            combatHealth.Initialize(CampusCombatTeam.Player, 150f);
            combat = gameObject.AddComponent<CampusCombatController>();
            combat.Initialize();
            orbit = new CampusOrbitCamera(camera);
            orbit.Snap(transform, false, 0f);
            ConfigureFighter();
            UpdateCursor();
        }

        private void OnEnable() => UpdateCursor();

        private void OnDisable()
        {
            combat?.ReadInput(false, null, null);
            hands?.Hide();
            if (fighterAboard && (!fighterJet || !fighterJet.Seat || fighterJet.Seat.gameObject.activeInHierarchy))
                LeaveFighterJet();
            if (aboard)
                LeaveVehicle();
            if (bicycle != null) LeaveBicycle();
            ReleaseCursor();
        }

        private void OnDestroy()
        {
            hands?.Release();
            avatar?.Release();
            if (fighterHud) Destroy(fighterHud.gameObject);
            if (ownedFighterJet)
                Destroy(ownedFighterJet.gameObject);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
            {
                skipClick = true;
                UpdateCursor();
            }
            else
                ReleaseCursor();
        }

        private void UpdateCursor()
        {
            if (orbit != null && ControlsEnabled && isActiveAndEnabled && Application.isFocused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                cursorRequested = true;
            }
            else
            {
                ReleaseCursor();
            }
        }

        private void ReleaseCursor()
        {
            if (!cursorRequested)
                return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursorRequested = false;
        }

        // Batch Play Mode uses a virtual keyboard and mouse without a focused Game view.
        private static bool VirtualInput => Application.isEditor && Application.isBatchMode;
        internal Keyboard VerificationKeys { private get; set; }
        private void Update()
        {
            if (orbit == null)
                return;
            if (fighterAboard && !IsFlying)
                LeaveFighterJet();
            if (aboard && !IsDriving)
                LeaveVehicle();

            Keyboard keyboard = VerificationKeys ?? Keyboard.current;
            Mouse mouse = VerificationKeys == null ? Mouse.current : null;
            bool readInput = ControlsEnabled && (Application.isFocused || VirtualInput || VerificationKeys != null) && Time.timeScale > 0;
            if (readInput && keyboard != null && keyboard.vKey.wasPressedThisFrame) TogglePerspective();
            if (readInput && mouse != null)
            {
                if (!VirtualInput && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
                {
                    skipClick = true;
                    UpdateCursor();
                }
                if (Cursor.lockState == CursorLockMode.Locked || VirtualInput)
                    orbit.Look(mouse.delta.ReadValue());
            }

            readInput &= !combatHealth.IsDown;
            bool interacting = readInput && keyboard != null && keyboard.eKey.wasPressedThisFrame;
            if (interacting)
            {
                if (IsFlying)
                    TryLeaveFighterJet();
                else if (IsCycling)
                    LeaveBicycle();
                else if (IsDriving)
                    TryLeaveVehicle();
                else if (InteractPressed != null)
                    InteractPressed.Invoke();
                else
                    TryToggleVehicle();
            }

            if (readInput && keyboard != null && keyboard.fKey.wasPressedThisFrame)
                TryToggleVehicleDoor();

            readInput &= ControlsEnabled && isActiveAndEnabled;
            if (IsFlying)
            {
                bool aircraftInput = readInput && !interacting && !skipClick;
                combat.ReadInput(false, null, null);
                fighterJet.SetInput(ReadFighterInput(keyboard, aircraftInput));
                // Q swaps the selected round (shell <-> nuke); it is never an axis in ReadFighterInput.
                if (readInput && !interacting && keyboard != null && keyboard.qKey.wasPressedThisFrame)
                    fighterJet.CycleAmmo();
                // B or left mouse fires whatever is selected: aimed straight shell, or belly nuke.
                bool weaponPressed = aircraftInput &&
                    ((keyboard != null && keyboard.bKey.wasPressedThisFrame) ||
                     (mouse != null && mouse.leftButton.wasPressedThisFrame));
                if (weaponPressed) fighterJet.FireAt(orbit.Camera);
                skipClick = false;
                return;
            }

            bool allow = readInput && !interacting && !IsMounted && !IsSwimming && !skipClick &&
                         (Cursor.lockState == CursorLockMode.Locked || VirtualInput);
            combat.ReadInput(allow, keyboard, mouse);
            skipClick = false;
            if (allow && keyboard != null)
            {
                if (keyboard.gKey.wasPressedThisFrame) Gesture(CampusFrogActor.Motion.Wave, 2.6f);
                if (keyboard.hKey.wasPressedThisFrame) Gesture(CampusFrogActor.Motion.Laugh, 5.2f);
                if (keyboard.jKey.wasPressedThisFrame) Gesture(CampusFrogActor.Motion.Dance, 5.8f);
            }
            Vector2 move = readInput && keyboard != null ? ReadMove(keyboard) : Vector2.zero;
            if (move.sqrMagnitude > 0 || IsMounted || IsSwimming || interacting || combat.IsAiming ||
                combat.IsFiring || combat.Refilling || Time.time >= gestureEnd || combatHealth.IsDown)
                gesture = CampusFrogActor.Motion.Idle;
            bool spaceHeld = readInput && keyboard != null && keyboard.spaceKey.isPressed;
            if (IsDriving)
            {
                steering = Mathf.Lerp(steering, move.x, 1f - Mathf.Exp(-11f * Time.deltaTime));
                vehicle.SetPedals(move, spaceHeld || !readInput);
                return;
            }

            if (IsCycling)
            {
                bicycle.SetInput(move.y, move.x, spaceHeld || !readInput);
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f || !controller.enabled || !isActiveAndEnabled)
                return;

            bool run = readInput && keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            bool jump = readInput && keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
            if (IsSwimming) Swim(move, run, deltaTime);
            else Walk(move, run, jump, deltaTime);
        }

        public void TogglePerspective()
        {
            if (orbit == null || !ControlsEnabled) return;
            orbit.Cycling = IsCycling;
            orbit.SeatEye = SeatEye;
            orbit.Toggle(TrackedTransform, IsMounted, SpeedKph);
            avatar.Actor.SetVisible(!FirstPerson);
        }

        private Vector3 SeatEye => IsCycling ? bicycle.transform.InverseTransformPoint(bicycle.Seat.position) +
            new Vector3(0, .85f, .112f) :
            IsFlying ? fighterJet.Eye.localPosition :
            vehicle && vehicle.HasOpeningDoors ? new Vector3(-.424f, 1.052f, -.365f) : new Vector3(-.325f, 1.39f, .801f);

        private void Gesture(CampusFrogActor.Motion action, float duration)
        {
            gesture = action == gesture ? CampusFrogActor.Motion.Idle : action;
            gestureStart = Time.time;
            gestureEnd = gestureStart + duration;
        }

        private static CampusFighterJet.InputState ReadFighterInput(Keyboard keyboard, bool enabled)
        {
            if (!enabled || keyboard == null) return default;
            return new CampusFighterJet.InputState
            {
                // W accelerates, S brakes (and reverses on the ground), A/D steer: on the
                // ground they turn the nose like a car, in the air they turn the heading
                // with a cosmetic bank. Space pitches up/takes off, Ctrl only dives;
                // Shift boosts. Ctrl is never a brake.
                Throttle = keyboard.wKey.isPressed ? 1f : 0f,
                Pitch = (keyboard.spaceKey.isPressed ? 1f : 0f) -
                    ((keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) ? 1f : 0f),
                Steer = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                Brake = keyboard.sKey.isPressed,
                Boost = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed
            };
        }

        private static Vector2 ReadMove(Keyboard keyboard)
        {
            float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            return new Vector2(x, y);
        }

        private void Walk(Vector2 move, bool run, bool jump, float deltaTime)
        {
            Vector2 input = Vector2.ClampMagnitude(move, 1f);
            Vector3 direction = Quaternion.Euler(0f, orbit.Yaw, 0f) * new Vector3(input.x, 0f, input.y);
            Vector3 wanted = direction * (run ? RunSpeed : WalkSpeed);
            float acceleration = grounded ? (input.sqrMagnitude > 0f ? 27f : 32f) : 12f;
            planarVelocity = Vector3.MoveTowards(planarVelocity, wanted, acceleration * deltaTime);

            jumpBuffer = jump ? 0.13f : Mathf.Max(0f, jumpBuffer - deltaTime);
            coyoteTime = grounded ? 0.1f : Mathf.Max(0f, coyoteTime - deltaTime);
            if (grounded && verticalSpeed <= 0f)
                verticalSpeed = -3.2f;
            if (jumpBuffer > 0f && coyoteTime > 0f)
            {
                verticalSpeed = JumpSpeed;
                grounded = false;
                jumpBuffer = 0f;
                coyoteTime = 0f;
            }

            float yawBefore = transform.eulerAngles.y;
            if (FirstPerson || combat.IsAiming || combat.IsFiring || combat.Punch > 0f)
                transform.rotation = Quaternion.Euler(0, orbit.Yaw, 0);
            else if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction, Vector3.up), 660f * deltaTime);

            Vector3 positionBefore = transform.position;
            verticalSpeed = Mathf.Max(-30f, verticalSpeed - Gravity * deltaTime);
            CollisionFlags collision = controller.Move((planarVelocity + Vector3.up * verticalSpeed) * deltaTime);
            if ((collision & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;
            bool landed = verticalSpeed <= 0f && (collision & CollisionFlags.Below) != 0;
            float impact = landed && !grounded ? -verticalSpeed : 0f;
            grounded = landed;
            if (grounded)
                verticalSpeed = -3.2f;

            if (CanSwim && transform.position.y < CampusLayout.WaterHeight - .26f
                && CampusLayout.LakeDistance(transform.position) < -.48f)
            {
                BeginSwimming(Mathf.Max(impact, -verticalSpeed));
                return;
            }
            Vector3 planarStep = transform.position - positionBefore;
            planarStep.y = 0f;
            float yaw = transform.eulerAngles.y;
            stepSpeed = Mathf.Min(RunSpeed, planarStep.magnitude / deltaTime);
            // Measure in the facing frame of this Move, not between two LateUpdates.
            stepDirection = transform.InverseTransformDirection(planarStep.normalized);
            turnRate = Mathf.DeltaAngle(yawBefore, yaw) / deltaTime;
            landing = impact;
            if (!grounded) gesture = CampusFrogActor.Motion.Idle;
        }

        private void BeginSwimming(float fallSpeed)
        {
            IsSwimming = true;
            swimTime = swimPhase = 0f;
            swimVertical = Mathf.Min(fallSpeed * .1f, 1.2f) * -1f;
            wakeDelay = .25f;
            float strength = Mathf.Lerp(.26f, 1f, Mathf.InverseLerp(3f, 13f, fallSpeed));
            CampusWater.Splash(transform.position, transform.forward, strength);
            EnteredWater?.Invoke(strength);
        }

        private void Swim(Vector2 move, bool fast, float dt)
        {
            Vector2 input = Vector2.ClampMagnitude(move, 1f);
            Vector3 forward = Quaternion.Euler(0, orbit.Yaw, 0) * new Vector3(input.x, 0, input.y);
            planarVelocity = Vector3.MoveTowards(planarVelocity, forward * (fast ? SwimSpeed * 1.26f : SwimSpeed), dt * 7.5f);
            if (FirstPerson) transform.rotation = Quaternion.Euler(0, orbit.Yaw, 0);
            else if (forward.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(forward), dt * 520f);

            // Buoyancy settles the avatar at the surface. The collision capsule can still climb the lake bed.
            swimTime += dt;
            Vector3 before = transform.position;
            float surfaceFeet = CampusLayout.WaterHeight - SwimOffset + Mathf.Sin(swimTime * 4.5f) * .042f;
            swimVertical = Mathf.MoveTowards(swimVertical, Mathf.Clamp((surfaceFeet - before.y) * 7f, -3f, 3f), dt * 10f);
            controller.Move((planarVelocity + Vector3.up * swimVertical) * dt);
            Vector3 after = transform.position;
            if (CampusLayout.LakeDistance(after) > -.32f && after.y > CampusLayout.WaterHeight - .32f)
            {
                IsSwimming = false;
                ResetMotion();
                return;
            }

            float travelSpeed = Vector3.ProjectOnPlane(after - before, Vector3.up).magnitude / dt;
            wakeDelay -= dt;
            if (wakeDelay <= 0 && travelSpeed > .48f)
            {
                CampusWater.Stroke(after, transform.forward);
                wakeDelay = .36f;
            }
            stepSpeed = travelSpeed;
        }

        private void LateUpdate()
        {
            if (orbit == null || Time.deltaTime <= 0f) return;
            Transform target = TrackedTransform;
            bool onFoot = !IsMounted && !IsSwimming;
            if (IsDriving)
            {
                transform.SetPositionAndRotation(target.position, target.rotation);
                avatar.Seat(vehicle.HasOpeningDoors, vehicle.HasOpeningDoors ? vehicle.Handwheel : steering);
            }
            else if (IsFlying)
            {
                // Pin the hips to JetSeat, not the feet of a standing character.
                avatar.Actor.DrivePose(false, 0f);
            }
            else if (IsCycling)
            {
                transform.SetPositionAndRotation(bicycle.Seat.position, target.rotation);
                avatar.Actor.BicyclePose(bicycle);
            }
            else if (IsSwimming)
            {
                float effort = Mathf.InverseLerp(.15f, SwimSpeed, stepSpeed);
                swimPhase = Mathf.Repeat(swimPhase + Time.deltaTime * (4f + effort * 2f), Mathf.PI * 2);
                avatar.Actor.SwimPose(swimPhase, effort);
            }
            else
                avatar.Actor.PlayerPose(Time.deltaTime, stepDirection * stepSpeed, grounded, verticalSpeed, landing, turnRate,
                    Mathf.DeltaAngle(transform.eulerAngles.y, orbit.Yaw), gesture, combat, combatHealth);

            orbit.Swimming = IsSwimming;
            orbit.Cycling = IsCycling;
            orbit.SeatEye = SeatEye;
            orbit.Aiming = onFoot && combat.IsAiming;
            orbit.Follow(target, IsMounted, SpeedKph, Time.deltaTime);
            avatar.Actor.SetVisible(!FirstPerson && (IsMounted || orbit.Distance > .53f));
            bool acting = onFoot && gesture != CampusFrogActor.Motion.Idle && !combatHealth.IsDown;
            combat.Present(orbit.Camera, onFoot && !combatHealth.IsDown && !acting,
                FirstPerson ? hands : null, avatar.Actor.RightHand);
            if (!FirstPerson || combatHealth.IsDown || IsFlying)
            {
                hands.Hide();
                return;
            }
            if (IsDriving) hands.HoldWheel(target, vehicle.Handwheel, vehicle.HasOpeningDoors);
            else if (IsCycling) hands.HoldHandlebar(bicycle);
            else if (IsSwimming) hands.SwimHands(orbit.Camera.transform, swimPhase, Mathf.InverseLerp(.15f, SwimSpeed, stepSpeed));
            else if (acting) hands.GestureHands(orbit.Camera.transform, gesture, Time.time - gestureStart);
            hands.FitArms(orbit.Camera.transform, IsMounted ? target : null);
        }

        public bool TryToggleVehicle()
        {
            if (IsFlying) return TryLeaveFighterJet();
            if (IsDriving) return TryLeaveVehicle();
            if (IsCycling) { LeaveBicycle(); return true; }
            if (!ControlsEnabled || orbit == null || !isActiveAndEnabled || aboard || IsSwimming || combatHealth.IsDown)
                return false;

            CampusBicycle bike = FindBicycle();
            if (bike != null)
            {
                lastBoardingPosition = transform.position;
                lastBoardingRotation = transform.rotation;
                bike.Board();
                if (!bike.IsRidden) return false;
                bicycle = bike;
                ResetMotion();
                controller.enabled = false;
                orbit.SeatEye = SeatEye;
                return true;
            }

            CampusVehicle nearby = FindVehicle();
            if (nearby != null && nearby.TryBoard(this))
            {
                lastBoardingPosition = transform.position;
                lastBoardingRotation = transform.rotation;
                vehicle = nearby;
                aboard = true;
                ResetMotion();
                controller.enabled = false;
                orbit.SeatEye = SeatEye;
                return true;
            }

            CampusFighterJet jet = FindFighterJet();
            if (jet == null || !jet.Enter(gameObject))
                return false;

            fighterJet = jet;
            fighterAboard = true;
            ResetMotion();
            controller.enabled = false;
            combat.ReadInput(false, null, null);
            avatar.Stand();
            avatar.Root.localScale = Vector3.one * .60f; // Seated eye height ~0.55 m above the pan.
            hands.Hide();
            orbit.SeatEye = SeatEye;
            orbit.Snap(jet.transform, true, jet.SpeedKph);
            return true;
        }

        private void ConfigureFighter()
        {
            // Preserve a preplaced, unoccupied jet. Discovery is a one-time setup cost,
            // never part of VehiclePrompt, the HUD or a failed parking retry.
            CampusFighterJet[] jets = FindObjectsByType<CampusFighterJet>(FindObjectsInactive.Exclude);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < jets.Length; i++)
            {
                CampusFighterJet candidate = jets[i];
                if (!candidate || candidate.IsOccupied || candidate.Seat == null) continue;
                float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                fighterJet = candidate;
            }
            if (!fighterJet) TrySpawnFighter();
            fighterHud = CampusFighterHud.Create(this);
        }

        private void TrySpawnFighter()
        {
            // Configure runs in the same Awake as the gate, landscape and parked vehicles.
            Physics.SyncTransforms();
            if (!TryFighterStand(out Vector3 spawn, out Quaternion rotation))
            {
                // Never force a spawn on a blocked stand. VehiclePrompt is polled frequently.
                retryFighterAt = Time.unscaledTime + 5f;
                return;
            }
            Transform parent = transform.root == transform ? null : transform.root;
            ownedFighterJet = CampusFighterJet.Create(parent, spawn, rotation, displayName: "Feicui Falcon · Campus");
            fighterJet = ownedFighterJet;
            // A missing import is not a blocked stand. Never reload the FBX every HUD tick.
            if (!fighterJet) retryFighterAt = float.PositiveInfinity;
        }

        private static bool TryFighterStand(out Vector3 spawn, out Quaternion rotation)
        {
            // Gate-local +X is west, +Z is into campus. The strip behind the right jamb
            // runs west, parallel to the feeder road. Keep the whole jet past the
            // pedestrian opening (18.10..23.82), away from both lanes and the frog patrol.
            CampusGate gate = CampusSitePlan.MainNorthGate;
            Quaternion frame = Quaternion.Euler(0f, gate.Yaw, 0f);
            rotation = Quaternion.Euler(0f, gate.Yaw + 90f, 0f);
            return TryClearStand(gate.Position + frame * new Vector3(28.7f, 0f, 6.2f), rotation, out spawn) ||
                   TryClearStand(gate.Position + frame * new Vector3(30f, 0f, 5.9f), rotation, out spawn) ||
                   TryClearStand(gate.Position + frame * new Vector3(37f, 0f, 5.2f), rotation, out spawn);
        }

        private static bool TryClearStand(Vector3 candidate, Quaternion rotation, out Vector3 spawn)
        {
            spawn = default;
            if (CampusSitePlan.OnRoute(candidate, 5f, false) || CampusLayout.LakeDistance(candidate) < 8f ||
                CampusLayout.InBuildingPlot(candidate, 5f)) return false;

            // A roof, car or missing terrain isn't an apron, even if the ray hits a flat face.
            if (!Physics.Raycast(candidate + Vector3.up * 2f, Vector3.down, out var ground, 2.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.rigidbody ||
                ground.normal.y < .98f || Mathf.Abs(ground.point.y - CampusLayout.GroundHeight(candidate)) > .12f)
                return false;

            // Cover tips, nose, fins and the wing-side dismount, not just the narrow hull.
            // Sweep the same clearance over the first 28 m of straight travel in one query.
            const float run = 28f;
            Vector3 center = ground.point + rotation * new Vector3(0f, 4.08f, run * .5f);
            if (Physics.CheckBox(center, new Vector3(3.65f, 4f, 3.9f + run * .5f), rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

            spawn = ground.point + Vector3.up * .68f;
            return true;
        }

        private CampusFighterJet FindFighterJet()
        {
            if (!fighterJet)
            {
                if (Time.unscaledTime < retryFighterAt ||
                    (transform.position - CampusSitePlan.Gate).sqrMagnitude > 48f * 48f) return null;
                TrySpawnFighter();
                if (!fighterJet) return null;
            }
            if (!fighterJet.isActiveAndEnabled || fighterJet.IsOccupied || fighterJet.Seat == null) return null;

            Vector3 feet = transform.position;
            Vector3 reach = feet + Vector3.up * .78f;
            Vector3 seat = fighterJet.Seat.position;
            bool nearStep = (fighterJet.ExitPoint.position - feet).sqrMagnitude < FighterBoardRange * FighterBoardRange;
            bool nearSeat = (seat - reach).sqrMagnitude < FighterSeatRange * FighterSeatRange;
            return (nearStep || nearSeat) && Mathf.Abs(seat.y - reach.y) <= 1.7f &&
                ClearLine(reach, seat, fighterJet.transform) ? fighterJet : null;
        }

        private bool TryLeaveFighterJet()
        {
            if (!fighterAboard && !IsFlying) return false;
            if (IsFlying && !CapsuleClear(fighterJet.ExitPoint.position + Vector3.up * .04f)) return false;
            LeaveFighterJet();
            return true;
        }

        private void LeaveFighterJet()
        {
            CampusFighterJet jet = fighterJet;
            if (jet && jet.IsOccupied && jet.Pilot == gameObject)
                jet.Exit();

            fighterAboard = false;
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            RestoreOnFoot(position, rotation);
            if (orbit != null)
            {
                Physics.SyncTransforms();
                orbit.Snap(transform, false, 0f);
            }
        }

        private CampusBicycle FindBicycle()
        {
            Vector3 reach = transform.position + Vector3.up * .84f;
            float nearest = 1.65f * 1.65f;
            CampusBicycle choice = null;
            foreach (var bike in CampusBicycle.NearbyCandidates)
            {
                if (!bike || !bike.Boardable) continue;
                Vector3 seat = bike.Seat.position;
                float distance = (seat - reach).sqrMagnitude;
                if (distance >= nearest || !ClearLine(reach, seat, bike.transform)) continue;
                choice = bike;
                nearest = distance;
            }
            return choice;
        }

        private void LeaveBicycle()
        {
            CampusBicycle parked = bicycle;
            if (!parked) return;
            Vector3 position = lastBoardingPosition;
            Quaternion heading = Quaternion.Euler(0, parked.transform.eulerAngles.y, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 test = parked.transform.position + heading * new Vector3(side * .98f, 0, -.12f);
                if (!Physics.Raycast(test + Vector3.up * .92f, Vector3.down, out var ground, 1.5f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || ground.normal.y < .67f || ground.point.y < CampusLayout.WaterHeight) continue;
                Vector3 feet = ground.point + Vector3.up * .045f;
                if (!CapsuleClear(feet) || !ClearLine(parked.Seat.position, feet + Vector3.up * .8f, parked.transform)) continue;
                position = feet;
                break;
            }
            parked.Disembark();
            RestoreOnFoot(position, heading);
        }

        public bool TryToggleVehicleDoor()
        {
            if (!ControlsEnabled || orbit == null || !isActiveAndEnabled || aboard || IsMounted || IsSwimming)
                return false;

            CampusVehicle nearby = FindVehicle(openingDoorsOnly: true);
            return nearby != null && nearby.ToggleDoor(transform.position);
        }

        private CampusVehicle FindVehicle(bool openingDoorsOnly = false)
        {
            Vector3 reach = transform.position + Vector3.up * 0.85f;
            float nearest = DoorRange * DoorRange;
            CampusVehicle selected = null;
            var vehicles = CampusVehicle.NearbyCandidates;
            for (int i = 0; i < vehicles.Count; i++)
            {
                CampusVehicle candidate = vehicles[i];
                if (candidate == null || !candidate.Boardable || (openingDoorsOnly && !candidate.HasOpeningDoors))
                    continue;

                Vector3 door = candidate.NearDoor(reach);
                float distance = (door - reach).sqrMagnitude;
                if (distance >= nearest || Mathf.Abs(door.y - reach.y) > 0.8f || !ClearLine(reach, door, candidate.transform))
                    continue;

                nearest = distance;
                selected = candidate;
            }
            return selected;
        }

        private bool TryLeaveVehicle()
        {
            if (vehicle.SpeedKph > CampusVehicle.ExitSpeedKph) return false;
            LeaveVehicle();
            return true;
        }

        private void LeaveVehicle()
        {
            Vector3 position = lastBoardingPosition;
            Quaternion rotation = lastBoardingRotation;
            if (vehicle != null)
            {
                CampusVehicle parked = vehicle;
                parked.Park(this);
                rotation = Quaternion.Euler(0f, parked.transform.eulerAngles.y, 0f);
                if (TryExitPosition(parked, rotation, out position))
                {
                    parked.OpenExitDoor(position);
                }
                else
                {
                    position = lastBoardingPosition;
                    rotation = lastBoardingRotation;
                }
            }
            RestoreOnFoot(position, rotation);
        }

        private bool TryExitPosition(CampusVehicle vehicleToExit, Quaternion heading, out Vector3 position)
        {
            Transform shuttle = vehicleToExit.transform;
            Vector3 center = shuttle.position;
            Vector2[] offsets = vehicleToExit.HasOpeningDoors ? SportsCarExitOffsets : ExitOffsets;
            foreach (Vector2 offset in offsets)
            {
                Vector3 at = center + heading * new Vector3(offset.x, 0f, offset.y);
                if (!Physics.Raycast(at + Vector3.up * 1.07f, Vector3.down, out RaycastHit ground,
                        1.92f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || ground.normal.y < 0.67f || ground.collider.transform.IsChildOf(shuttle))
                    continue;

                Vector3 feet = ground.point + Vector3.up * 0.045f;
                if (!CapsuleClear(feet) || !ClearLine(center + Vector3.up * 0.91f, feet + Vector3.up * 0.91f, shuttle))
                    continue;

                position = feet;
                return true;
            }

            // A tightly parked vehicle still allows exit if its roof has standing room.
            position = center + Vector3.up * 1.76f;
            return CapsuleClear(position);
        }

        private static bool CapsuleClear(Vector3 feet)
        {
            return !Physics.CheckCapsule(feet + Vector3.up * Radius, feet + Vector3.up * (Height - Radius),
                Radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private bool ClearLine(Vector3 start, Vector3 end, Transform shuttle)
        {
            Vector3 span = end - start;
            float length = span.magnitude;
            if (length < 0.001f)
                return true;

            int count = Physics.RaycastNonAlloc(start, span / length, queryHits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = queryHits[i].collider;
                if (obstacle != null && !obstacle.transform.IsChildOf(transform) && !obstacle.transform.IsChildOf(shuttle))
                    return false;
            }
            return true;
        }

        public void Warp(Vector3 position, Quaternion rotation)
        {
            if (fighterAboard)
                LeaveFighterJet();
            if (vehicle != null)
                vehicle.Park(this);
            if (bicycle != null) bicycle.Disembark();
            RestoreOnFoot(position, rotation);
            if (orbit != null)
            {
                Physics.SyncTransforms();
                orbit.Snap(transform, false, 0f);
            }
        }

        internal void WalkThrough(Vector3 position, Quaternion frameRotation)
        {
            Quaternion facing = frameRotation * transform.rotation;
            Vector3 source = transform.position;
            controller.enabled = false;
            transform.SetPositionAndRotation(position, facing);
            planarVelocity = frameRotation * planarVelocity;
            controller.enabled = true;
            Physics.SyncTransforms();
            orbit.Transfer(source, position, frameRotation);
        }

        private void RestoreOnFoot(Vector3 position, Quaternion rotation)
        {
            if (controller != null)
                controller.enabled = false;

            transform.SetPositionAndRotation(position, rotation);
            vehicle = null;
            bicycle = null;
            IsSwimming = false;
            aboard = false;
            ResetMotion();
            if (controller != null)
                controller.enabled = true;
            avatar?.Stand();
        }

        private void ResetMotion()
        {
            planarVelocity = Vector3.zero;
            stepSpeed = landing = turnRate = steering = 0;
            gesture = CampusFrogActor.Motion.Idle;
            verticalSpeed = -3.2f;
            grounded = false;
            jumpBuffer = 0f;
            coyoteTime = 0f;
        }
    }
}
