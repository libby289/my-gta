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
        private float blend, clock, phase, gazeYaw;
        private float leftPhase;
        private Pose leftAnkle, rightAnkle;
        private Gait gait;
        private int lastGaitFrame;
        private int lastPopulationFrame = -1;
        private Pose populationStart;
        private float poseElapsed, poseCountdown, poseInterval;
        private bool clipOnlyGait;

        // Distances for the pose layer are in body heights, relative to the actor, never the map.
        private struct Plant
        {
            internal bool planted;
            internal Vector3 point, correction;
            internal float yaw;
        }

        private struct Gait
        {
            internal Vector3 direction;
            internal float pace, pivot, speed, run, lean, bank;
            internal float airTime, air, rise, fall, impact, impactTime;
            internal Plant left, right;
        }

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
            // Only the resolved transforms need to live as long as the actor.
            var bones = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            foreach (var child in visual.GetComponentsInChildren<Transform>(true))
                if (child) bones.TryAdd(child.name, child);
            Transform Find(string first, string second = null, string third = null)
            {
                if (bones.TryGetValue(first, out var bone) ||
                    (second != null && bones.TryGetValue(second, out bone)) ||
                    (third != null && bones.TryGetValue(third, out bone))) return bone;
                foreach (var pair in bones)
                    if (pair.Key.IndexOf(first, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (second != null && pair.Key.IndexOf(second, StringComparison.OrdinalIgnoreCase) >= 0) ||
                        (third != null && pair.Key.IndexOf(third, StringComparison.OrdinalIgnoreCase) >= 0)) return pair.Value;
                return null;
            }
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
                leftPhase = .5f; // Blender's R foot is half a Walk cycle behind L.
            }
            // The graph has just evaluated Idle. Preserve the imported ankle axes and toe-out.
            leftAnkle = RestAnkle(leftFoot);
            rightAnkle = RestAnkle(rightFoot);
            times[0] = durations[0] * phase;
            Sample(Motion.Idle, .01f);
        }

        private Pose RestAnkle(Transform foot) => new Pose(transform.InverseTransformPoint(foot.position) / height,
            Quaternion.Inverse(transform.rotation) * foot.rotation);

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
            weights[0] = 1f;
            blend = 1f;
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
        private void Sample(Motion desired, float dt)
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
            if (blend >= 1f) AdvanceClip((int)clipMotion, dt);
            else
            {
                float fade = desired == Motion.Walk ? .13f : desired == Motion.Jump ? .09f :
                    desired == Motion.Idle && weights[(int)Motion.Walk] > 0f ? .22f : .156f;
                blend = Mathf.MoveTowards(blend, 1f, dt / fade);
                float mix = Mathf.SmoothStep(0f, 1f, blend);
                for (int i = 0; i < ClipCount; i++)
                {
                    float weight = Mathf.Lerp(weights[i], i == (int)clipMotion ? 1f : 0f, mix);
                    mixer.SetInputWeight(i, weight);
                    if (weight > .00001f) AdvanceClip(i, dt);
                }
            }
            graph.Evaluate(0f);
        }

        private void AdvanceClip(int i, float dt)
        {
            // A fading Walk must not keep ticking when the controller is blocked or airborne.
            if (i == (int)Motion.Walk) times[i] = phase * durations[i];
            else if (i == (int)Motion.Idle) times[i] = Mathf.Repeat(times[i] + dt, durations[i]);
            else times[i] = Mathf.Min(times[i] + dt, durations[i]);
            clips[i].SetTime(times[i]);
        }

        private void Twist(Transform bone, float pitch, float yaw = 0f, float roll = 0f)
        {
            Quaternion frame = transform.rotation;
            bone.rotation = frame * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(frame) * bone.rotation;
        }

        // Analytic two-bone solve. The bend direction is in frog space and the goal in world space.
        private void Reach(Transform start, Transform hinge, Transform end, Vector3 goal, Vector3 bend)
        {
            Vector3 origin = start.position, joint = hinge.position;
            Vector3 delta = goal - origin;
            float a = Vector3.Distance(origin, joint);
            float b = Vector3.Distance(joint, end.position);
            if (a < .0005f || b < .0005f || delta.sqrMagnitude < .00001f) return;
            Vector3 axis = delta.normalized;
            float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .0002f, a + b - .0002f);
            float along = (a * a + d * d - b * b) / (2f * d);
            Vector3 pole = Vector3.ProjectOnPlane(transform.TransformDirection(bend), axis).normalized;
            if (pole.sqrMagnitude < .01f) pole = Vector3.Cross(axis, transform.right).normalized;
            Vector3 elbow = along * axis + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            start.rotation = Quaternion.FromToRotation(joint - origin, elbow) * start.rotation;
            joint = hinge.position; // Both children moved when the parent rotated.
            hinge.rotation = Quaternion.FromToRotation(end.position - joint, origin + axis * d - joint) * hinge.rotation;
        }

        private void Arm(int side, Vector3 localGoal) => HandTo(side, transform.TransformPoint(localGoal * height));
        private void HandTo(int side, Vector3 goal) =>
            Reach(side < 0 ? leftArm : rightArm, side < 0 ? leftElbow : rightElbow, side < 0 ? leftHand : rightHand,
                goal, new Vector3(side * .8f, -1f, -.3f));

        private void FootTo(int side, Vector3 goal, float influence = 1f)
        {
            Transform foot = side < 0 ? leftFoot : rightFoot;
            Quaternion level = foot.rotation;
            Transform leg = side < 0 ? leftLeg : rightLeg;
            Transform knee = side < 0 ? leftKnee : rightKnee;
            Vector3 pole = new Vector3(side * .48f, .16f, 1f);
            if (influence < 1f)
            {
                Vector3 bend = Vector3.ProjectOnPlane(knee.position - leg.position, foot.position - leg.position);
                pole = Vector3.Lerp(transform.InverseTransformDirection(bend.normalized), pole, influence);
            }
            Reach(leg, knee, foot, goal, pole);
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

        private static float Ease(float low, float high, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(low, high, value));

        private const float WalkContact = .62f; // build_milk_frog.py: +/- .126 during stance
        private const float HalfStep = .126f;
        private const float WalkStride = 2f * HalfStep / WalkContact;

        private float JumpEnvelope(float dt, bool grounded, float verticalSpeed, float impact)
        {
            if (!grounded)
            {
                gait.airTime += dt;
                gait.rise = Ease(.3f, 5.7f, verticalSpeed);
                gait.fall = Ease(.3f, 5.4f, -verticalSpeed);
                gait.impact = 0f;
            }
            else
            {
                if (gait.airTime > .055f && impact > 4.2f)
                {
                    gait.impact = Mathf.InverseLerp(4.2f, 8.2f, impact);
                    gait.impactTime = 0f;
                }
                gait.airTime = 0f;
            }
            // A positive launch responds immediately; ignore a lost ground flag on a shallow step.
            bool jumping = !grounded && (verticalSpeed > 0f || gait.airTime > .055f || gait.air > 0f);
            gait.air = Mathf.MoveTowards(gait.air, jumping ? 1f : 0f, dt / (jumping ? .09f : .075f));
            if (gait.impact <= 0f) return 0f;
            gait.impactTime += dt;
            if (gait.impactTime >= .26f) gait.impact = 0f;
            return gait.impact * Ease(0f, .065f, gait.impactTime) * (1f - Ease(.065f, .26f, gait.impactTime));
        }

        // All three callers supply post-collision velocity in the actor's current facing frame.
        private Motion TravelPose(Motion rest, float dt, Vector3 velocity, float turning, bool jog = false,
            bool grounded = true, float verticalSpeed = 0f, float impact = 0f)
        {
            // Riding, swimming, hit reactions and physics proxies bypass this layer entirely.
            if (Time.frameCount - lastGaitFrame > 1) gait = default;
            lastGaitFrame = Time.frameCount;
            float compression = JumpEnvelope(dt, grounded, verticalSpeed, impact);
            float air = Mathf.SmoothStep(0f, 1f, gait.air);
            float speed = velocity.magnitude;
            float pivot = Mathf.Clamp(turning, -540f, 540f) * Mathf.Deg2Rad * .142f * Ease(40f, 110f, Mathf.Abs(turning));
            if (rest != Motion.Idle && rest != Motion.Walk) pivot = 0f;
            float pace = Mathf.Max(speed / height, Mathf.Abs(pivot));
            bool moving = pace > (clipMotion == Motion.Walk ? .045f : .085f);
            Motion act = !grounded && air > 0f ? Motion.Jump : moving ? Motion.Walk :
                rest == Motion.Walk ? Motion.Idle : rest;

            // Increase travel per cycle as the gait opens up. Never integrate the requested speed.
            if (grounded && moving)
            {
                float follow = clipMotion != Motion.Walk && mixer.GetInputWeight((int)Motion.Walk) < .01f
                    ? 1f : 1f - Mathf.Exp(-22f * dt);
                gait.direction = Vector3.Lerp(gait.direction, velocity / (height * pace), follow);
                gait.pivot = Mathf.Lerp(gait.pivot, pivot / pace, follow);
                // Filter stride length, not the distance travelled. A hard brake must not
                // instantly widen the contact window around a foot that is still in flight.
                gait.pace = Mathf.Lerp(gait.pace, pace, follow);
            }
            float stride = WalkStride + .36f * Mathf.Max(0f, gait.pace - .34f);
            if (grounded && moving) phase = Mathf.Repeat(phase + dt * pace / stride, 1f);
            float run = jog ? .7f * Ease(.8f, 1.55f, speed / height) : Ease(2f, 3.55f, speed / height);
            gait.run = Mathf.Lerp(gait.run, run, 1f - Mathf.Exp(-12f * dt));
            float load = grounded ? Mathf.Clamp((speed - gait.speed) / (dt * 18f), -1f, 1f) : 0f;
            gait.speed = speed;
            gait.lean = Mathf.Lerp(gait.lean, load, 1f - Mathf.Exp(-13f * dt));
            gait.bank = Mathf.Lerp(gait.bank, Mathf.Clamp(turning / 410f, -1f, 1f), 1f - Mathf.Exp(-12f * dt));

            Sample(act, dt);
            if (clipOnlyGait)
            {
                // The baked walk still follows actual travel. Never carry a stale world contact back into IK.
                gait.left = gait.right = default;
                return act;
            }
            float walk = mixer.GetInputWeight((int)Motion.Walk);
            float drive = 9f * gait.run * walk + 7f * gait.lean;
            float pitch = drive * gait.direction.z + compression * 15f + air * (7f - 6f * gait.rise - 4f * gait.fall);
            float roll = -(2f + 3.5f * walk) * gait.bank - drive * gait.direction.x * .65f;
            Twist(chest, pitch, 5f * gait.bank, roll);
            Twist(head, -.68f * pitch, 3f * gait.bank, -.58f * roll);
            if (walk + air + compression <= .0001f) return act;

            float beat = Mathf.Sin((phase - .5f * WalkContact) * 2f * Mathf.PI);
            float bob = walk * (-.01f + (.011f + .029f * gait.run) * beat * beat);
            Vector3 hipOffset = transform.up * (height * (bob + air * .013f * gait.rise - compression * .066f));
            hips.position += hipOffset;
            Vector3 step = velocity * (dt / height);
            float yaw = turning * dt;
            PoseSide(-1, leftAnkle, ref gait.left, phase + leftPhase, stride, step, yaw, walk, air, compression, hipOffset);
            PoseSide(1, rightAnkle, ref gait.right, phase + leftPhase + .5f, stride, step, yaw, walk, air, compression, hipOffset);
            return act;
        }

        private void PoseSide(int side, Pose ankle, ref Plant plant, float cycle, float stride, Vector3 step,
            float yaw, float walk, float air, float compression, Vector3 hipOffset)
        {
            // Centre each support interval on the loaded hip of the baked Walk. Shorten support,
            // not the leg, at high cadence; the recovery arc fills the rest of the stride.
            float p = Mathf.Repeat(cycle + .5f - .5f * WalkContact, 1f) - .5f;
            Vector3 track = gait.direction - Vector3.forward * (side * gait.pivot);
            float reach = (HalfStep - .04f * Mathf.Abs(track.x)) / Mathf.Max(1f, track.magnitude);
            float halfContact = reach / stride;
            float swing = Mathf.InverseLerp(halfContact, .5f, Mathf.Abs(p));
            float arc = Mathf.Sin(swing * Mathf.PI * .5f);
            float along = swing > 0f ? -Mathf.Sign(p) * reach * Mathf.Cos(swing * Mathf.PI * .5f) : -p * stride;
            Vector3 target = ankle.position + track * along;
            bool planted = swing <= 0f && walk > .5f && air <= 0f;
            if (planted && plant.planted)
            {
                // Undo this frame's translation and rotation in local space; never cache a world
                // foot position across a change of parent, a doorway, or a physics reaction.
                Vector3 held = Quaternion.Euler(0f, -yaw, 0f) * plant.point - step;
                plant.correction = Vector3.ClampMagnitude(held - target, .045f);
                plant.yaw = Mathf.Clamp(plant.yaw - yaw, -22f, 22f);
            }
            else if (planted || swing >= .7f || air > 0f || walk <= .5f)
            {
                plant.correction = Vector3.zero;
                plant.yaw = 0f;
            }
            // Release by swing phase, not by multiplying the correction once per render frame.
            float hold = (1f - Ease(0f, .7f, swing)) * Ease(.5f, .85f, walk) * (1f - air);
            plant.planted = planted;
            plant.point = target + plant.correction * hold;
            target = plant.point + Vector3.up * (arc * arc * (.068f + .058f * gait.run));
            float toe = Mathf.Sign(p) * Mathf.Sin(swing * Mathf.PI) * (10f + 13f * gait.run) * track.z;

            // Push off, tuck through the apex, then extend before impact. No change to the capsule.
            float tuck = 1f - gait.rise - gait.fall;
            Vector3 jump = ankle.position + new Vector3(side * .014f * tuck,
                .043f * gait.rise + (.109f + side * .019f) * tuck, -.055f * gait.rise + side * .052f * tuck);
            Transform foot = side < 0 ? leftFoot : rightFoot;
            Vector3 goal = Vector3.Lerp(foot.position - hipOffset, transform.TransformPoint(target * height), walk);
            goal = Vector3.Lerp(goal, transform.TransformPoint(jump * height), air);
            float influence = Mathf.Clamp01(walk + air + compression * 2f);
            FootTo(side, goal, influence);
            float tip = Mathf.Lerp(toe * walk, 19f * gait.rise + 9f * tuck - 4f * gait.fall, air);
            Quaternion level = transform.rotation * Quaternion.Euler(tip, plant.yaw * hold, 0f) * ankle.rotation;
            foot.rotation = Quaternion.Slerp(foot.rotation, level, influence);

            float counter = -Mathf.Sin(2f * Mathf.PI * p) * gait.direction.z;
            Twist(side < 0 ? leftArm : rightArm,
                walk * (23f * gait.run + (6f + 25f * gait.run) * counter), 0f,
                side * (air * (54f + 24f * gait.rise + 10f * tuck) + 9f * compression));
            Twist(side < 0 ? leftElbow : rightElbow, -51f * gait.run * walk - 12f * air);
        }

        internal void PlayerPose(float dt, Vector3 velocity, bool grounded, float verticalSpeed, float impact, float turning,
            float lookAngle, Motion gesture, CampusCombatController combat, CampusCombatHealth health)
        {
            if (!initialized || dt <= 0f || React(dt, health, 0f)) return;
            Motion movement = TravelPose(gesture, dt, velocity, turning, false, grounded, verticalSpeed, impact);
            gazeYaw = Mathf.Lerp(gazeYaw, Mathf.Clamp(lookAngle * .4f, -31f, 31f), 1f - Mathf.Exp(-14f * dt));
            Twist(head, 0f, gazeYaw);
            if (movement == Motion.Dance) Dance();
            if (gesture != Motion.Idle && movement == gesture) return;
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

        // Opt-in for residents only. Driving also calls MascotPose, so never throttle that API itself.
        private float PopulationInterval(float distanceSq)
        {
            if (distanceSq <= 24f * 24f) return 0f;
            foreach (var skin in skins)
                if (skin && skin.isVisible)
                    return distanceSq <= 55f * 55f ? 1f / 30f : distanceSq <= 115f * 115f ? 1f / 15f : 1f / 8f;
            return .32f;
        }

        // Only defer presentation. Accumulate actual post-collision displacement and yaw across samples.
        internal bool TryPopulationStep(Transform root, Pose before, float dt, float distanceSq, bool priority,
            out float elapsed, out Vector3 velocity, out float turning)
        {
            int frame = Time.frameCount;
            bool interrupted = lastPopulationFrame < 0 || frame != lastPopulationFrame + 1;
            lastPopulationFrame = frame;
            if (interrupted) poseElapsed = 0f; // Hit, physics takeover, or re-enabled interior.
            if (poseElapsed == 0f) populationStart = before;
            poseElapsed += dt;
            float interval = priority ? 0f : PopulationInterval(distanceSq);
            bool promote = interval < poseInterval;
            if (interrupted || interval != poseInterval)
            {
                // Distribute work over the interval, including after a mass visibility change.
                poseCountdown = interval * Mathf.Repeat(seed * .618034f, 1f);
                poseInterval = interval;
            }
            else poseCountdown -= dt;
            if (poseCountdown > 0f && !interrupted && !promote)
            {
                lastGaitFrame = frame; // An intentional skip is not a gait interruption.
                elapsed = turning = 0f;
                velocity = default;
                return false;
            }
            if (poseCountdown <= 0f) poseCountdown = Mathf.Max(0f, poseCountdown + interval);
            clipOnlyGait = interval >= 1f / 15f;
            elapsed = poseElapsed;
            poseElapsed = 0f;
            root.GetPositionAndRotation(out var end, out var facing);
            Vector3 step = end - populationStart.position;
            step.y = 0f;
            velocity = root.InverseTransformDirection(step) / elapsed;
            turning = facing.Equals(populationStart.rotation) ? 0f :
                Mathf.DeltaAngle(populationStart.rotation.eulerAngles.y, facing.eulerAngles.y) / elapsed;
            return true;
        }

        internal void NpcPose(float dt, Vector3 velocity, float turning, CampusNpc.Activity activity, Vector3 gaze)
        {
            if (!initialized || dt <= 0f) return;
            Motion rest = activity switch
            {
                CampusNpc.Activity.Phone => Motion.Phone,
                CampusNpc.Activity.Read or CampusNpc.Activity.CheckList => Motion.Read,
                CampusNpc.Activity.Stretch => Motion.Stretch,
                CampusNpc.Activity.Talk => Motion.Talk,
                CampusNpc.Activity.Festival => seed % 2 == 0 ? Motion.Dance : Motion.Wave,
                CampusNpc.Activity.Yield => Motion.Wave,
                _ => Motion.Idle
            };
            Motion act = TravelPose(rest, dt, velocity, turning, activity == CampusNpc.Activity.Jog);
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
            }
        }

        internal void MascotPose(Motion act, float dt, Vector3 velocity, float turning) =>
            TravelPose(act, dt, velocity, turning);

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
