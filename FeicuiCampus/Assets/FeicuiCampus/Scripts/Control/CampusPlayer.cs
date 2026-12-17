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
                }
                UpdateCursor();
            }
        }

        public bool IsDriving => vehicle != null && vehicle.Driver == this;
        public bool IsCycling => bicycle != null && bicycle.IsRidden;
        public bool IsMounted => IsDriving || IsCycling;
        public bool IsSwimming { get; private set; }
        internal bool CanSwim { get; set; } = true;
        public float SpeedKph => IsDriving ? vehicle.SpeedKph : IsCycling ? bicycle.SpeedKph : 0f;
        internal float SpeedometerLimitKph => IsDriving ? vehicle.SpeedometerLimitKph : 26f;
        public Transform TrackedTransform => IsDriving ? vehicle.transform : IsCycling ? bicycle.transform : transform;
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
                if (IsCycling) return "E  ·  下单车";
                if (IsDriving) return vehicle.SpeedKph <= CampusVehicle.ExitSpeedKph ? "E  ·  下车" : "Space  ·  刹车，停稳后下车";
                if (FindBicycle() != null) return "E  ·  骑单车";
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
            UpdateCursor();
        }

        private void OnEnable() => UpdateCursor();

        private void OnDisable()
        {
            combat?.ReadInput(false, null, null);
            hands?.Hide();
            if (aboard)
                LeaveVehicle();
            if (bicycle != null) LeaveBicycle();
            ReleaseCursor();
        }

        private void OnDestroy()
        {
            hands?.Release();
            avatar?.Release();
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
        private void Update()
        {
            if (orbit == null)
                return;
            if (aboard && !IsDriving)
                LeaveVehicle();

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool readInput = ControlsEnabled && (Application.isFocused || VirtualInput) && Time.timeScale > 0;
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
                if (IsCycling)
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
            vehicle && vehicle.HasOpeningDoors ? new Vector3(-.424f, 1.052f, -.365f) : new Vector3(-.325f, 1.39f, .801f);

        private void Gesture(CampusFrogActor.Motion action, float duration)
        {
            gesture = action == gesture ? CampusFrogActor.Motion.Idle : action;
            gestureStart = Time.time;
            gestureEnd = gestureStart + duration;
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
                avatar.Actor.PlayerPose(Time.deltaTime, stepSpeed, grounded, verticalSpeed, landing, turnRate,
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
            if (!FirstPerson || combatHealth.IsDown)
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
            if (nearby == null || !nearby.TryBoard(this))
                return false;

            lastBoardingPosition = transform.position;
            lastBoardingRotation = transform.rotation;
            vehicle = nearby;
            aboard = true;
            ResetMotion();
            controller.enabled = false;
            orbit.SeatEye = SeatEye;
            return true;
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
