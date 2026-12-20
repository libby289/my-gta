using UnityEngine;
using UnityEngine.InputSystem;

namespace FeicuiCampus.Combat
{
    // CampusPlayer reads input, samples its pose and places the camera in that order.
    // Resolve the tag only after the camera and the hand are both at this frame's positions.
    [DisallowMultipleComponent]
    public sealed class CampusCombatController : MonoBehaviour
    {
        public CampusCombatWeaponType CurrentWeaponType { get; private set; }
        public bool IsAiming { get; private set; }
        public bool IsFiring => Time.time - lastFire < .21f;
        internal int Slot => (int)CurrentWeaponType;
        internal FestivalKit Kit => FestivalKit.All[Slot];
        internal int Remaining => supplies[Slot];
        internal float Refill => refilling ? Mathf.Clamp01(1f - (filledAt - Time.time) / Kit.Refill) : 0f;
        internal bool Refilling => refilling;
        internal float Punch => Slot == 0 ? Mathf.Sin(Mathf.Clamp01((Time.time - lastFire) / .34f) * Mathf.PI) : 0f;
        internal bool LeftPunch { get; private set; }
        internal float Pulse => Mathf.Clamp01(1f - (Time.time - lastFire) * 5.5f);
        internal float HitFlash => Mathf.Clamp01(1f - (Time.time - lastTag) * 3.5f);
        internal CampusCombatHealth Tagged => Time.time - lastTag < 2.1f && tagged && tagged.isActiveAndEnabled ? tagged : null;

        private readonly int[] supplies = new int[FestivalKit.All.Length];
        private readonly Collider[] nearby = new Collider[32];
        private readonly RaycastHit[] contacts = new RaycastHit[40];
        private readonly AudioClip[] tones = new AudioClip[5];
        private CampusCombatVfx fx;
        private CampusRocketLauncherModel rocketThirdPerson, rocketFirstPerson;
        private AudioSource audioSource;
        private CampusCombatHealth tagged;
        private CampusRocketProjectile lastBlastRocket;
        private int lastBlastFrame = -1;
        private float lastFire = -10f, lastTag = -10f, filledAt, nextFire;
        private bool refilling, fireOnPose, enabledInput;

        internal void Initialize()
        {
            for (int i = 0; i < supplies.Length; i++) supplies[i] = FestivalKit.All[i].Capacity;
            fx = new CampusCombatVfx(transform);
            rocketThirdPerson = CampusRocketLauncherModel.Create(transform, false);
            rocketFirstPerson = CampusRocketLauncherModel.Create(transform, true);
            rocketThirdPerson.Hide(true);
            rocketFirstPerson.Hide(true);
            CampusRocketVfx.Prewarm(6, 8);
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0;
            audioSource.playOnAwake = false;
            for (int i = 0; i < tones.Length; i++)
            {
                float baseNote = new[] { 126f, 418f, 335f, 544f, 725f }[i];
                float sweep = i == 0 ? -240f : i == 4 ? 1860f : 1030f;
                tones[i] = CampusSound.Synthesize("Festival · " + i, .18f, (t, noise) =>
                    (Mathf.Sin(Mathf.PI * 2f * t * (baseNote + sweep * t)) * .7f + noise * .09f) *
                    Mathf.Exp(-t * 26f) * Mathf.Min(1, t * 460f));
            }
        }

        internal void ReadInput(bool allow, Keyboard keys, Mouse mouse)
        {
            enabledInput = allow;
            fireOnPose = false;
            IsAiming = allow && mouse != null && mouse.rightButton.isPressed;
            if (!allow) return;
            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) Select(0);
                else if (keys.digit2Key.wasPressedThisFrame) Select(1);
                else if (keys.digit3Key.wasPressedThisFrame) Select(2);
                else if (keys.digit4Key.wasPressedThisFrame) Select(3);
                else if (keys.digit5Key.wasPressedThisFrame) Select(4);
            }
            if (refilling && Time.time >= filledAt)
            {
                supplies[Slot] = Kit.Capacity;
                refilling = false;
                audioSource.PlayOneShot(tones[4], .16f);
            }
            if (Slot != 0 && !refilling && Remaining < Kit.Capacity &&
                ((keys != null && keys.rKey.wasPressedThisFrame) || (Remaining == 0 && Time.time >= nextFire)))
            {
                refilling = true;
                filledAt = Time.time + Kit.Refill;
            }
            if (mouse == null || refilling || Time.time < nextFire || (!mouse.leftButton.wasPressedThisFrame &&
                !((Slot == 3 || Slot == 0) && mouse.leftButton.isPressed))) return;
            if (Slot != 0 && Remaining <= 0) return;
            if (Slot == 0) LeftPunch = !LeftPunch;
            else supplies[Slot]--;
            fireOnPose = true;
            lastFire = Time.time;
            nextFire = Time.time + Kit.Interval;
        }

        internal void Select(int slot)
        {
            if (slot == Slot || slot < 0 || slot >= supplies.Length) return;
            CurrentWeaponType = (CampusCombatWeaponType)slot;
            refilling = fireOnPose = false;
            lastFire = -10f;
        }

        internal void Present(Camera camera, bool onFoot, CampusFirstPersonHands hands, Transform hand)
        {
            if (fx == null || !camera) return;
            bool firstPerson = hands != null;
            bool rocket = Slot == (int)CampusCombatWeaponType.RocketLauncher;
            if (!onFoot)
            {
                fx.Pose(0, false, transform.position, transform.rotation, 0, 0);
                rocketThirdPerson?.Hide(true);
                rocketFirstPerson?.Hide(true);
                fireOnPose = false;
                return;
            }

            Transform view = camera.transform;
            float refill = Mathf.Sin(Refill * Mathf.PI);
            Vector3 from = transform.position + Vector3.up * 1.04f;
            Vector3 aim = Slot > 0 && (firstPerson || IsAiming || IsFiring) ? Aim(camera, 0f) : view.position + view.forward * 3f;
            Vector3 grip;
            if (firstPerson)
            {
                float breath = Mathf.Sin(Time.time * 3.7f) * .003f;
                float x = IsAiming ? .095f : .147f;
                float y = (IsAiming ? -.132f : -.19f) + breath;
                float z = IsAiming ? .41f : .382f;
                grip = view.TransformPoint(new Vector3(x, y - refill * .064f, z - Pulse * .011f));
                if (rocket) hands.SetRocketGrip(view, IsAiming, Pulse);
                else hands.SetGrip(view, false, IsAiming, LeftPunch, Punch, breath, grip);
            }
            else grip = hand ? hand.position + transform.forward * .046f : transform.position + transform.forward * .2f;

            if (rocket)
            {
                fx.Pose(0, false, grip, view.rotation, 0f, 0f);
                rocketFirstPerson?.Hide(!firstPerson);
                rocketThirdPerson?.Hide(firstPerson);
                CampusRocketLauncherModel launcher = firstPerson ? rocketFirstPerson : rocketThirdPerson;
                // In third person the body root is the stable shoulder frame. The
                // procedural hand bone is intentionally free to animate and can swing the
                // launcher through the torso when the frog is turning or recovering.
                Transform anchor = firstPerson ? view : transform;
                launcher?.Pose(anchor, IsAiming || IsFiring, Pulse);
            }
            else
            {
                Vector3 axis = aim - grip;
                Quaternion direction = axis.sqrMagnitude < .001f || Vector3.Dot(axis, view.forward) < 0
                    ? view.rotation : Quaternion.LookRotation(axis);
                if (!firstPerson && !IsAiming && !IsFiring)
                    direction = transform.rotation * Quaternion.Euler(24f, 0, 0);
                fx.Pose(Slot, true, grip, direction * Quaternion.Euler(32f * refill, -18f * refill, 0), Pulse, Refill);
                rocketThirdPerson?.Hide(true);
                rocketFirstPerson?.Hide(true);
            }

            if (!fireOnPose || !enabledInput) return;
            fireOnPose = false;
            audioSource.PlayOneShot(tones[Slot], rocket ? .45f : Slot == 3 ? .16f : .31f);
            if (rocket)
            {
                CampusRocketLauncherModel launcher = firstPerson ? rocketFirstPerson : rocketThirdPerson;
                Vector3 muzzle = launcher != null && launcher.Muzzle != null ? launcher.Muzzle.position : grip + view.forward * .75f;
                Vector3 launchDirection = aim - muzzle;
                if (launchDirection.sqrMagnitude < .001f) launchDirection = view.forward;
                launcher?.Fire();
                CampusRocketProjectile.Launch(gameObject, muzzle, launchDirection.normalized,
                    new CampusRocketProjectile.LaunchSettings
                    {
                        Speed = 72f, Lifetime = 6.5f, ExplosionRadius = 7.2f, ExplosionImpulse = 920f,
                        DirectDamage = 150f, SplashDamage = 105f, ProjectileRadius = .09f,
                        UseGravity = false, EnergyColor = new Color(.98f, .22f, .035f),
                        SmokeColor = new Color(.13f, .14f, .15f, .9f)
                    }, OnRocketImpact);
                return;
            }
            if (Slot == 0) { PunchNearby(from, view); return; }
            int arc = Slot == 2 ? 2 : 0;
            for (int i = -arc; i <= arc; ++i)
            {
                Vector3 end = i == 0 ? aim : Aim(camera, i * (IsAiming ? 3.6f : 6f));
                Vector3 normal = -view.forward;
                bool taggedActor = false;
                Vector3 ray = end - from;
                if (Nearest(from, ray.normalized, Mathf.Min(Kit.Reach, ray.magnitude + .08f), out var hit))
                {
                    end = hit.point;
                    normal = hit.normal;
                    taggedActor = Tag(hit.collider.GetComponentInParent<CampusCombatHealth>(), ray);
                }
                Vector3 tip = fx.Tip;
                if (Vector3.Dot(end - tip, view.forward) > 0f) fx.Bubble(Slot, tip, end);
                fx.Pop(Slot, end, normal, taggedActor);
            }
        }

        private Vector3 Aim(Camera camera, float yaw)
        {
            Transform eye = camera.transform;
            Vector3 direction = eye.rotation * Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float reach = Kit.Reach + Vector3.Distance(eye.position, transform.position);
            return Nearest(eye.position, direction, reach, out var hit) ? hit.point : eye.position + direction * reach;
        }

        private void PunchNearby(Vector3 from, Transform eye)
        {
            Vector3 forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            int count = Physics.OverlapSphereNonAlloc(from, Kit.Reach, nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            CampusCombatHealth choice = null;
            for (int i = 0; i < count; i++)
            {
                if (!nearby[i] || nearby[i].transform.IsChildOf(transform)) continue;
                var other = nearby[i].GetComponentInParent<CampusCombatHealth>();
                if (!other || other.InImpact || other.IsDown) continue;
                Vector3 span = other.AimPoint - from;
                float alignment = Vector3.Dot(forward, span.normalized);
                float score = span.magnitude - alignment * .7f;
                if (span.magnitude > Kit.Reach || alignment < .46f || score >= best) continue;
                if (Nearest(from, span.normalized, span.magnitude, out var hit) &&
                    !hit.collider.transform.IsChildOf(other.transform)) continue;
                choice = other;
                best = score;
            }
            if (choice && Tag(choice, choice.AimPoint - from))
                fx.Pop(0, choice.AimPoint - forward * .25f, -forward, true);
        }

        private bool Nearest(Vector3 origin, Vector3 direction, float reach, out RaycastHit result)
        {
            result = default;
            int count = Physics.RaycastNonAlloc(origin, direction, contacts, reach, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float shortest = reach + .001f;
            for (int i = 0; i < count; ++i)
            {
                var candidate = contacts[i];
                if (candidate.distance >= shortest || candidate.collider.transform.IsChildOf(transform)) continue;
                shortest = candidate.distance;
                result = candidate;
            }
            return result.collider != null;
        }

        private bool Tag(CampusCombatHealth other, Vector3 direction)
        {
            if (!other || !other.TakeHit(new CampusCombatDamage(CampusCombatTeam.Player, direction, Kit.Cost))) return false;
            if (lastTag != Time.time) audioSource.PlayOneShot(tones[4], .24f);
            tagged = other;
            lastTag = Time.time;
            return true;
        }

        private void OnRocketImpact(in CampusRocketProjectile.Impact impact)
        {
            // One projectile can report several colliders from the same overlap. Apply the
            // campus blast once per rocket/frame, then let the manager fan it out to every
            // registered object and nearby milk frog.
            if (impact.Rocket == lastBlastRocket && lastBlastFrame == Time.frameCount) return;
            lastBlastRocket = impact.Rocket;
            lastBlastFrame = Time.frameCount;
            CampusDestructionManager manager = CampusDestructionManager.Instance;
            if (manager != null)
                manager.ApplyBlast(impact.ExplosionCenter, 7.2f, 180f, gameObject, impact.Normal);
        }

        private void OnDestroy()
        {
            fx?.Release();
            rocketThirdPerson?.Release();
            rocketFirstPerson?.Release();
            foreach (var tone in tones) if (tone) Destroy(tone);
        }
    }
}
