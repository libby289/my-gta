using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(100)]
    public sealed class CampusPlayer : MonoBehaviour
    {
        private const float Height = 1.80f;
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
        private CampusAvatar avatar;
        private CampusVehicle vehicle;
        private CampusBicycle bicycle;
        private float swimTime, wakeDelay, swimVertical;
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

        public bool ControlsEnabled
        {
            get => controlsEnabled;
            set
            {
                if (controlsEnabled == value)
                    return;

                controlsEnabled = value;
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
        public Transform TrackedTransform => IsDriving ? vehicle.transform : IsCycling ? bicycle.transform : transform;
        public Camera ViewCamera => orbit?.Camera;
        public event Action InteractPressed;
        internal event Action<float> EnteredWater;

        public string VehiclePrompt
        {
            get
            {
                if (!ControlsEnabled || orbit == null || !isActiveAndEnabled || IsSwimming) return string.Empty;
                if (IsCycling) return "E  ·  下单车";
                if (IsDriving) return "E  ·  下车";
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
            orbit = new CampusOrbitCamera(camera);
            orbit.Snap(transform, false, 0f);
            UpdateCursor();
        }

        private void OnEnable() => UpdateCursor();

        private void OnDisable()
        {
            if (aboard)
                LeaveVehicle();
            if (bicycle != null) LeaveBicycle();
            ReleaseCursor();
        }

        private void OnDestroy() => avatar?.Release();

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
                UpdateCursor();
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

        private void Update()
        {
            if (orbit == null)
                return;
            if (aboard && !IsDriving)
                LeaveVehicle();

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool readInput = ControlsEnabled && Application.isFocused;
            if (readInput && mouse != null)
            {
                if (Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
                    UpdateCursor();
                if (Cursor.lockState == CursorLockMode.Locked)
                    orbit.Look(mouse.delta.ReadValue());
            }

            if (readInput && keyboard != null && keyboard.eKey.wasPressedThisFrame)
            {
                if (IsCycling)
                    LeaveBicycle();
                else if (IsDriving)
                    LeaveVehicle();
                else if (InteractPressed != null)
                    InteractPressed.Invoke();
                else
                    TryToggleVehicle();
            }

            if (readInput && keyboard != null && keyboard.fKey.wasPressedThisFrame)
                TryToggleVehicleDoor();

            readInput = ControlsEnabled && Application.isFocused && isActiveAndEnabled;
            Vector2 move = readInput && keyboard != null ? ReadMove(keyboard) : Vector2.zero;
            bool spaceHeld = readInput && keyboard != null && keyboard.spaceKey.isPressed;
            if (IsDriving)
            {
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
            if (direction.sqrMagnitude > 0.001f)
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
            avatar.Animate(deltaTime, Mathf.Min(RunSpeed, planarStep.magnitude / deltaTime), grounded,
                verticalSpeed, impact, Mathf.DeltaAngle(yawBefore, yaw) / deltaTime, Mathf.DeltaAngle(yaw, orbit.Yaw));
        }

        private void BeginSwimming(float fallSpeed)
        {
            IsSwimming = true;
            swimTime = 0;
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
            if (forward.sqrMagnitude > .01f)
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
            avatar.SwimPose(swimTime, Mathf.InverseLerp(.15f, SwimSpeed, travelSpeed));
        }

        private void LateUpdate()
        {
            if (orbit == null)
                return;

            Transform target = TrackedTransform;
            bool driving = IsDriving;
            if (driving)
                transform.SetPositionAndRotation(target.position, Quaternion.Euler(0f, target.eulerAngles.y, 0f));

            if (IsCycling)
            {
                Quaternion heading = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
                transform.SetPositionAndRotation(bicycle.Seat.position, heading);
                avatar.BicyclePose(bicycle.PedalPhase, Mathf.Clamp01(bicycle.SpeedKph / 20f));
            }
            orbit.Swimming = IsSwimming;
            orbit.Follow(target, IsMounted, SpeedKph, Time.deltaTime);
            bool visible = !aboard && orbit.Distance > 0.53f;
            if (avatar.Root.gameObject.activeSelf != visible)
                avatar.Root.gameObject.SetActive(visible);
        }

        public bool TryToggleVehicle()
        {
            if (IsDriving)
            {
                LeaveVehicle();
                return true;
            }
            if (IsCycling) { LeaveBicycle(); return true; }
            if (!ControlsEnabled || orbit == null || !isActiveAndEnabled || aboard || IsSwimming)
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
                orbit.BeginChase();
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
            avatar.Root.gameObject.SetActive(false);
            orbit.BeginChase();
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
            if (avatar != null)
            {
                avatar.Root.localPosition = Vector3.zero;
                avatar.Root.localRotation = Quaternion.identity;
                avatar.Root.gameObject.SetActive(true);
            }
        }

        private void ResetMotion()
        {
            planarVelocity = Vector3.zero;
            verticalSpeed = -3.2f;
            grounded = false;
            jumpBuffer = 0f;
            coyoteTime = 0f;
        }
    }
}
