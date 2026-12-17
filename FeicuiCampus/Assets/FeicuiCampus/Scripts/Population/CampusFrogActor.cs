using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    [DisallowMultipleComponent]
    internal sealed class CampusFrogActor : MonoBehaviour
    {
        internal enum Motion { Idle, Walk, Wave, Laugh, Phone, Read, Stretch, Talk, Dance, Swim, Bicycle, Drive, Jump, Attack, Hit, Down }
        private const string ModelPath = "Rebuild/MilkFrog/MilkFrog";
        private const string SkinPath = "Rebuild/MilkFrog/MilkFrog_Skin";
        private const int ClipCount = 4;
        private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[ClipCount];
        private readonly float[] durations = new float[ClipCount];
        private readonly float[] times = new float[ClipCount];
        private readonly float[] weights = new float[ClipCount];
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private Transform visual;
        private Animator animator;
        private Transform hips, chest, head, leftArm, leftElbow, leftHand, rightArm, rightElbow, rightHand;
        private Transform leftLeg, leftKnee, leftFoot, rightLeg, rightKnee, rightFoot;
        private Motion motion, clipMotion;
        private float blend, clock, phase, clipSpeed, gazeYaw, land;
        private int seed;
        private bool initialized, hidden;
        private SkinnedMeshRenderer[] skins;
        private float height;

        internal Transform Visual => visual;
        internal Transform Hips => hips;
        internal Transform Chest => chest;
        internal Transform Head => head;
        internal Transform LeftArm => leftArm;
        internal Transform LeftElbow => leftElbow;
        internal Transform LeftHand => leftHand;
        internal Transform RightArm => rightArm;
        internal Transform RightElbow => rightElbow;
        internal Transform RightHand => rightHand;
        internal Transform LeftLeg => leftLeg;
        internal Transform LeftKnee => leftKnee;
        internal Transform LeftFoot => leftFoot;
        internal Transform RightLeg => rightLeg;
        internal Transform RightKnee => rightKnee;
        internal Transform RightFoot => rightFoot;
        internal Motion CurrentMotion => motion;
        internal bool IsInitialized => initialized;

        internal void Initialize(int variant, float scale)
        {
            if (initialized) return;
            height = scale;
            seed = variant;
            phase = Mathf.Repeat(seed * .618034f, 1f);
            clock = phase * 6.28f;
            var prefab = Resources.Load<GameObject>(ModelPath);
            var skin = Resources.Load<Material>(SkinPath);
            if (!prefab || !skin)
            {
                Debug.LogWarning("CampusFrogActor: MilkFrog model or material is missing.", this);
                return;
            }
            visual = Instantiate(prefab, transform, false).transform;
            visual.name = "Milk Frog · skinned visual";
            visual.localScale *= Mathf.Clamp(scale, .65f, 2.1f);
            visual.localRotation = Quaternion.Euler(0f, 180f, 0f);
            animator = visual.GetComponentInChildren<Animator>(true);
            if (!animator)
            {
                Destroy(visual.gameObject);
                visual = null;
                return;
            }
            initialized = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var renderer in skins)
            {
                renderer.sharedMaterial = skin;
                renderer.updateWhenOffscreen = false;
                renderer.skinnedMotionVectors = true;
                renderer.localBounds = new Bounds(renderer.localBounds.center, Vector3.one * 3.2f);
            }
            foreach (var child in visual.GetComponentsInChildren<Transform>(true))
                if (child && !bones.ContainsKey(child.name)) bones.Add(child.name, child);
            hips = Find("Hips", "Hip");
            chest = Find("Chest", "Spine");
            head = Find("Head");
            leftArm = Find("UpperArm.L", "LeftUpperArm");
            leftElbow = Find("Forearm.L", "LeftForearm");
            leftHand = Find("Hand.L", "LeftHand");
            rightArm = Find("UpperArm.R", "RightUpperArm");
            rightElbow = Find("Forearm.R", "RightForearm");
            rightHand = Find("Hand.R", "RightHand");
            leftLeg = Find("Thigh.L", "UpperLeg.L", "LeftUpperLeg");
            leftKnee = Find("Shin.L", "Calf.L", "LeftLowerLeg");
            leftFoot = Find("Foot.L", "LeftFoot");
            rightLeg = Find("Thigh.R", "UpperLeg.R", "RightUpperLeg");
            rightKnee = Find("Shin.R", "Calf.R", "RightLowerLeg");
            rightFoot = Find("Foot.R", "RightFoot");
            BindClips();
            if (!graph.IsValid())
            {
                initialized = false;
                Destroy(visual.gameObject);
                visual = null;
                return;
            }
            // FBX axes can swap L/R. Resolve handedness in actor space once.
            if (!hips || !chest || !head || !leftArm || !leftElbow || !leftHand || !rightArm || !rightElbow ||
                !rightHand || !leftLeg || !leftKnee || !leftFoot || !rightLeg || !rightKnee || !rightFoot)
                throw new InvalidOperationException("MilkFrog.fbx is missing required deform bones.");
            if (Vector3.Dot(leftArm.position - rightArm.position, transform.right) > 0f)
            {
                (leftArm, rightArm) = (rightArm, leftArm);
                (leftElbow, rightElbow) = (rightElbow, leftElbow);
                (leftHand, rightHand) = (rightHand, leftHand);
                (leftLeg, rightLeg) = (rightLeg, leftLeg);
                (leftKnee, rightKnee) = (rightKnee, leftKnee);
                (leftFoot, rightFoot) = (rightFoot, leftFoot);
            }
            for (int i = 0; i < 2; i++) times[i] = durations[i] * phase;
            Sample(Motion.Idle, .01f);
        }

        private Transform Find(params string[] names)
        {
            foreach (var name in names)
                if (bones.TryGetValue(name, out var result)) return result;
            foreach (var pair in bones)
                foreach (var name in names)
                    if (pair.Key.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return pair.Value;
            return null;
        }

        private void BindClips()
        {
            var found = new AnimationClip[ClipCount];
            foreach (var clip in Resources.LoadAll<AnimationClip>(ModelPath))
            {
                if (!clip) continue;
                string name = clip.name;
                int split = name.LastIndexOf('|');
                if (split >= 0) name = name.Substring(split + 1);
                if (Enum.TryParse(name, true, out Motion parsed) && (int)parsed < ClipCount)
                    found[(int)parsed] = clip;
            }
            for (int i = 0; i < ClipCount; i++)
                if (!found[i]) found[i] = found[0];
            if (!found[0]) return;
            graph = PlayableGraph.Create("Feicui milk frog actions");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, ClipCount);
            for (int i = 0; i < ClipCount; i++)
            {
                clips[i] = AnimationClipPlayable.Create(graph, found[i]);
                clips[i].SetApplyFootIK(false);
                clips[i].SetSpeed(0d);
                durations[i] = Mathf.Max(.05f, found[i].length);
                graph.Connect(clips[i], 0, mixer, i);
                mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
            }
            AnimationPlayableOutput.Create(graph, "Milk Frog Animator", animator).SetSourcePlayable(mixer);
            graph.Play();
            graph.Evaluate(0f);
            blend = .2f;
        }


        internal void SetVisible(bool visible)
        {
            if (hidden == !visible || skins == null) return;
            hidden = !visible;
            foreach (var skin in skins)
                skin.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        // The clip mixer writes the entire rest-relative pose before procedural layers.
        // Never assign raw local Euler angles to a bone imported with its own bind axes.
        private void Sample(Motion desired, float dt, float speed = 1f)
        {
            motion = desired;
            Motion next = desired == Motion.Wave || desired == Motion.Laugh || desired == Motion.Walk
                ? desired : Motion.Idle;
            if (next != clipMotion)
            {
                for (int i = 0; i < ClipCount; i++) weights[i] = mixer.GetInputWeight(i);
                clipMotion = next;
                if (next == Motion.Wave || next == Motion.Laugh) times[(int)next] = 0f;
                blend = 0f;
            }
            clock += dt;
            blend = Mathf.MoveTowards(blend, 1f, dt * 6.4f);
            clipSpeed = Mathf.MoveTowards(clipSpeed, speed, dt * 9f);
            float mix = Mathf.SmoothStep(0f, 1f, blend);
            for (int i = 0; i < ClipCount; i++)
            {
                float weight = Mathf.Lerp(weights[i], i == (int)clipMotion ? 1f : 0f, mix);
                mixer.SetInputWeight(i, weight);
                if (weight <= .00001f) continue;
                times[i] += dt * (i == 1 ? clipSpeed : 1f);
                times[i] = i < 2 ? Mathf.Repeat(times[i], durations[i]) : Mathf.Min(times[i], durations[i]);
                clips[i].SetTime(times[i]);
            }
            graph.Evaluate(0f);
        }

        private void Twist(Transform bone, float pitch, float yaw = 0f, float roll = 0f)
        {
            Quaternion frame = transform.rotation;
            bone.rotation = frame * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(frame) * bone.rotation;
        }

        // Analytic two-bone solve. The bend direction is in frog space and the goal in world space.
        private void Reach(Transform start, Transform hinge, Transform end, Vector3 goal, Vector3 bend)
        {
            Vector3 delta = goal - start.position;
            float a = Vector3.Distance(start.position, hinge.position);
            float b = Vector3.Distance(hinge.position, end.position);
            if (a < .0005f || b < .0005f || delta.sqrMagnitude < .00001f) return;
            Vector3 axis = delta.normalized;
            float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .0002f, a + b - .0002f);
            float along = (a * a + d * d - b * b) / (2f * d);
            Vector3 pole = Vector3.ProjectOnPlane(transform.TransformDirection(bend), axis).normalized;
            if (pole.sqrMagnitude < .01f) pole = Vector3.Cross(axis, transform.right).normalized;
            Vector3 elbow = along * axis + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            start.rotation = Quaternion.FromToRotation(hinge.position - start.position, elbow) * start.rotation;
            hinge.rotation = Quaternion.FromToRotation(end.position - hinge.position,
                start.position + axis * d - hinge.position) * hinge.rotation;
        }

        private void Arm(int side, Vector3 localGoal) => HandTo(side, transform.TransformPoint(localGoal * height));
        private void HandTo(int side, Vector3 goal) =>
            Reach(side < 0 ? leftArm : rightArm, side < 0 ? leftElbow : rightElbow, side < 0 ? leftHand : rightHand,
                goal, new Vector3(side * .8f, -1f, -.3f));

        private void FootTo(int side, Vector3 goal)
        {
            Transform foot = side < 0 ? leftFoot : rightFoot;
            Quaternion level = foot.rotation;
            Reach(side < 0 ? leftLeg : rightLeg, side < 0 ? leftKnee : rightKnee, foot, goal,
                new Vector3(side * .48f, .16f, 1f));
            foot.rotation = level;
        }

        private void PunchPose(float amount, bool left)
        {
            if (amount <= 0f) return;
            int side = left ? -1 : 1;
            Twist(chest, 8f * amount, -side * 25f * amount);
            Twist(head, -6f * amount, side * 15f * amount);
            Transform fist = left ? leftHand : rightHand;
            HandTo(side, Vector3.Lerp(fist.position, transform.TransformPoint(
                new Vector3(side * .10f, .69f, .41f) * height), amount));
        }

        internal void PlayerPose(float dt, float speed, bool grounded, float verticalSpeed, float impact, float turning,
            float lookAngle, Motion gesture, CampusCombatController combat, CampusCombatHealth health)
        {
            if (!initialized) return;
            if (React(dt, health, 0f)) return;
            bool running = speed > 4.2f;
            Motion movement = !grounded ? Motion.Jump : speed > .15f ? Motion.Walk : gesture;
            Sample(movement, dt, Mathf.Clamp(.68f + speed * .47f, .86f, 3.25f));
            land = Mathf.MoveTowards(Mathf.Max(land, Mathf.InverseLerp(4.5f, 12f, impact)), 0f, dt * 5f);
            hips.position -= transform.up * (land * .09f);
            float bank = Mathf.Clamp(-turning * .009f, -6f, 6f);
            Twist(chest, (running ? 10f : 0f) + land * 14f, 0f, bank);
            Twist(head, running ? -7f : 0f, Mathf.Clamp(lookAngle * .4f, -31f, 31f), -bank * .5f);
            if (!grounded)
            {
                float rising = Mathf.Clamp(verticalSpeed * .12f, -1, 1);
                foreach (int side in Sides)
                {
                    Arm(side, new Vector3(side * .42f, .68f + .14f * rising, .075f));
                    FootTo(side, transform.TransformPoint(new Vector3(side * .14f, .16f + side * rising * .034f, -.047f) * height));
                }
            }
            if (movement == Motion.Dance) Dance();
            if (gesture != Motion.Idle && grounded && speed <= .15f) return;
            if (combat.Slot == 0)
            {
                if (combat.IsAiming || combat.IsFiring)
                {
                    Arm(-1, new(-.174f, .69f, .218f));
                    Arm(1, new(.174f, .69f, .218f));
                }
                PunchPose(combat.Punch, combat.LeftPunch);
                if (combat.Punch > 0f) motion = Motion.Attack;
            }
            else
            {
                bool up = combat.IsAiming || combat.IsFiring;
                float reload = Mathf.Sin(combat.Refill * Mathf.PI);
                Twist(chest, 4f, -12f);
                Twist(head, reload * 12f, 12f);
                Arm(1, new(.155f - .09f * reload, (up ? .682f : .544f) - .08f * reload,
                    .292f - combat.Pulse * .04f - .065f * reload));
                if (up || reload > 0f) Arm(-1, new(.016f, .57f + reload * .035f, .23f));
                if (combat.IsFiring) motion = Motion.Attack;
            }
        }

        internal bool React(float dt, CampusCombatHealth health, float counter)
        {
            if (health.IsDown)
            {
                Sample(Motion.Down, dt);
                float fall = Mathf.SmoothStep(0f, 1f, (Time.time - health.LastHit) / .35f);
                float rise = Mathf.SmoothStep(0f, 1f, health.RecoveryRemaining / .61f);
                float amount = fall * rise;
                float lift = Mathf.Sin((1f - rise) * Mathf.PI);
                // Let the rounded back reach the pavement. Curl forward on the way up.
                hips.position += transform.up * ((-.194f * amount - .026f * lift) * height);
                Twist(hips, -86f * amount + 11f * lift, 0, 5f * amount);
                Twist(head, 12f * amount + 16f * lift, 0, 3f * amount * Mathf.Sin(clock * 3f));
                Twist(leftLeg, -6f * amount - 16f * lift);
                Twist(rightLeg, -9f * amount - 9f * lift);
                return true;
            }
            if (counter > 0f)
            {
                Sample(Motion.Attack, dt);
                PunchPose(counter, (seed & 1) != 0);
                return true;
            }
            float age = Time.time - health.LastHit;
            if (age >= .31f) return false;
            Sample(Motion.Hit, dt);
            float hit = Mathf.Sin(age * 10.13f);
            Vector3 direction = transform.InverseTransformDirection(health.HitDirection);
            Twist(chest, direction.z * 19f * hit, 0, -direction.x * 17f * hit);
            Twist(head, -9f * hit);
            return true;
        }

        private static readonly int[] Sides = { -1, 1 };
        private void Dance()
        {
            float beat = clock * 7.5f;
            float sway = Mathf.Sin(beat);
            float bounce = Mathf.Abs(Mathf.Cos(beat));
            hips.position += transform.TransformVector(new Vector3(sway * .055f, bounce * .062f, 0));
            Twist(hips, 0, 14f * sway, -9f * sway);
            Twist(head, 6f * bounce, -12f * sway, 16f * sway);
            foreach (int side in Sides)
            {
                Arm(side, new(side * .352f, .738f + side * sway * .22f, .105f + bounce * .08f));
                FootTo(side, transform.TransformPoint(new Vector3(side * .167f,
                    .058f + Mathf.Max(0f, -side * sway) * .122f, .041f) * height));
            }
        }

        internal void NpcPose(float dt, float speed, CampusNpc.Activity activity, Vector3 gaze)
        {
            if (!initialized) return;
            Motion act = speed > .13f ? Motion.Walk : activity switch
            {
                CampusNpc.Activity.Phone => Motion.Phone,
                CampusNpc.Activity.Read or CampusNpc.Activity.CheckList => Motion.Read,
                CampusNpc.Activity.Stretch => Motion.Stretch,
                CampusNpc.Activity.Talk => Motion.Talk,
                CampusNpc.Activity.Festival => seed % 2 == 0 ? Motion.Dance : Motion.Wave,
                CampusNpc.Activity.Yield => Motion.Wave,
                _ => Motion.Idle
            };
            Sample(act, dt, Mathf.Clamp(speed * 1.27f, .68f, 2.9f));
            float look = gaze.sqrMagnitude > .001f ? Vector3.Dot(gaze.normalized, transform.right) : 0f;
            gazeYaw = Mathf.Lerp(gazeYaw, look * 33f, 1f - Mathf.Exp(-dt * 8f));
            float bob = Mathf.Sin(clock * 3.1f);
            if (act == Motion.Phone || act == Motion.Read)
            {
                Twist(head, 20f + bob * 2f, act == Motion.Phone ? 8f : 0f);
                Arm(1, new(.092f, .625f + .012f * bob, .241f));
                if (act == Motion.Read) Arm(-1, new(-.092f, .625f + .012f * bob, .241f));
            }
            else if (act == Motion.Stretch)
            {
                Twist(chest, -6f, 0f, 11f * Mathf.Sin(clock * 1.7f));
                Arm(-1, new(-.217f, .98f, .025f));
                Arm(1, new(.217f, .98f, .025f));
            }
            else if (act == Motion.Dance) Dance();
            else
            {
                Twist(head, act == Motion.Talk ? 5f * Mathf.Sin(clock * 5f) : 0, gazeYaw);
                if (act == Motion.Talk) Arm(1, new(.276f, .647f + .06f * bob, .215f));
                if (activity == CampusNpc.Activity.Jog) Twist(chest, 7f);
            }
        }

        internal void MascotPose(Motion act, float dt, float speed) => Sample(act, dt, speed);

        internal void SwimPose(float beat, float moving)
        {
            Sample(Motion.Swim, Time.deltaTime);
            hips.position += transform.up * (.166f + .036f * Mathf.Sin(beat));
            Twist(hips, 35f + moving * 19f);
            Twist(head, -34f - moving * 13f);
            foreach (int side in Sides)
            {
                Arm(side, new(side * (.277f + .114f * Mathf.Cos(beat)), .68f + .06f * Mathf.Sin(beat),
                    .23f + .267f * Mathf.Sin(beat)));
                Twist(side < 0 ? leftLeg : rightLeg, side * 24f * Mathf.Sin(beat * 2f));
            }
        }

        internal void BicyclePose(CampusBicycle bike)
        {
            Sample(Motion.Bicycle, Time.deltaTime);
            float effort = Mathf.Clamp01(bike.SpeedKph / 20f);
            float stroke = Mathf.Sin(2f * bike.PedalPhase);
            hips.position = bike.Seat.position + transform.up * (.086f + .007f * stroke * effort);
            Twist(hips, 18f + effort * 4f, 0, Mathf.Sin(bike.PedalPhase) * effort * 1.4f);
            Twist(head, -17f - effort * 4f);
            foreach (int side in Sides)
            {
                Vector3 grip = bike.Grip(side);
                HandTo(side, grip + transform.TransformDirection(new Vector3(.006f * side, .028f, -.054f)));
                var wrist = side < 0 ? leftHand : rightHand;
                Twist(wrist, 9f, -side * 12f);
                FootTo(side, bike.Pedal(side) + transform.TransformDirection(new Vector3(-side * .02f, .076f, -.034f)));
            }
        }

        internal void DrivePose(bool sport, float steering)
        {
            Sample(Motion.Drive, Time.deltaTime);
            hips.position = transform.position;
            Twist(chest, 8f, -steering * 5f, -steering * 3f);
            Twist(head, -6f, steering * 16f);
            foreach (int side in Sides)
            {
                Vector3 grip = sport ? CampusVelaCabin.Grip(side, steering) - transform.localPosition :
                    new Vector3(side * .149f, .179f, .324f);
                // The wrist is behind the rim. The palm extends an extra 0.07 m beyond the wrist.
                HandTo(side, transform.position + transform.rotation * (grip + new Vector3(0f, .006f, -.061f)));
                FootTo(side, transform.position + transform.rotation * new Vector3(side * .10f, -.138f, .235f));
            }
        }

        internal void Release()
        {
            if (graph.IsValid()) graph.Destroy();
            initialized = false;
        }
        private void OnDestroy() => Release();
    }
}
