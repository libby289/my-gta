using UnityEngine;

namespace FeicuiCampus
{
    internal sealed class CampusAvatar
    {
        private const float HipHeight = 0.88f;
        private readonly CampusModel model = new();
        private readonly Transform hips;
        private readonly Transform chest;
        private readonly Transform head;
        private readonly Transform pack;
        private readonly Limb[] arms = new Limb[2];
        private readonly Limb[] legs = new Limb[2];
        private float phase;
        private float time;
        private float stride;
        private float flight;
        private float landing;
        private float bank;
        private float headTurn;

        internal CampusAvatar(Transform parent)
        {
            Root = CampusModel.Pivot(parent, "Campus courier", Vector3.zero);
            hips = CampusModel.Pivot(Root, "Hips", Vector3.up * HipHeight);
            chest = CampusModel.Pivot(hips, "Jacket", Vector3.up * 0.095f);
            head = CampusModel.Pivot(chest, "Head", new Vector3(0f, 0.475f, 0.018f));
            pack = CampusModel.Pivot(chest, "Commuter pack", new Vector3(0f, 0.28f, -0.12f));

            for (int i = 0; i < arms.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform upper = CampusModel.Pivot(chest, "Shoulder", new Vector3(side * .215f, .358f, 0));
                Transform lower = CampusModel.Pivot(upper, "Elbow", Vector3.down * .239f);
                arms[i] = new Limb(upper, lower);
                Transform thigh = CampusModel.Pivot(hips, "Hip", new Vector3(side * .112f, 0, 0));
                Transform knee = CampusModel.Pivot(thigh, "Knee", Vector3.down * .407f);
                Transform foot = CampusModel.Pivot(knee, "Ankle", Vector3.down * .383f);
                legs[i] = new Limb(thigh, knee, foot);
            }

            if (!CampusCharacterVisual.TryAttach(Root, "Courier", CampusModel.Tone(0x3C8277), true,
                    hips, chest, head, pack, arms[0].Upper, arms[1].Upper, arms[0].Lower, arms[1].Lower,
                    legs[0].Upper, legs[1].Upper, legs[0].Lower, legs[1].Lower, legs[0].End, legs[1].End))
                BuildLegacy();
        }

        private void BuildLegacy()
        {
            // Windbreaker teal and slate form the silhouette, with amber safety trim and warm canvas.
            Material teal = model.Surface("Deep jade nylon", CampusModel.Tone(0x23716F));
            Material shoulder = model.Surface("Sea-glass panels", CampusModel.Tone(0x4B9690));
            Material dark = model.Surface("Cool charcoal", CampusModel.Tone(0x243743));
            Material fabric = model.Surface("Slate twill", CampusModel.Tone(0x344957));
            Material amber = model.Surface("Ochre canvas", CampusModel.Tone(0xD99749));
            Material cream = model.Surface("Parchment trim", CampusModel.Tone(0xF1DEB3));
            Material skin = model.Surface("Warm umber", CampusModel.Tone(0xAE7457));
            Material hair = model.Surface("Midnight hair", CampusModel.Tone(0x252B32));

            CampusModel.Batch waist = model.Parts(hips);
            waist.Oval(fabric, new Vector3(0f, 0.012f, 0f), new Vector3(0.402f, 0.225f, 0.27f));
            waist.Bake();

            CampusModel.Batch jacket = model.Parts(chest);
            jacket.Shell(model.Loft("Tailored windbreaker",
                new CampusModel.Section(-0.077f, 0.168f, -0.123f, 0.121f, 0.063f),
                new CampusModel.Section(0.035f, 0.19f, -0.14f, 0.138f, 0.064f),
                new CampusModel.Section(0.32f, 0.228f, -0.14f, 0.157f, 0.086f),
                new CampusModel.Section(0.415f, 0.193f, -0.116f, 0.125f, 0.076f),
                new CampusModel.Section(0.438f, 0.119f, -0.094f, 0.09f, 0.044f)), teal);
            jacket.Oval(dark, new Vector3(0f, 0.432f, 0.006f), new Vector3(0.245f, 0.108f, 0.227f));
            jacket.Oval(skin, new Vector3(0f, 0.458f, 0.024f), new Vector3(0.124f, 0.102f, 0.119f));
            jacket.Box(cream, new Vector3(0.001f, 0.184f, 0.148f), new Vector3(0.012f, 0.32f, 0.012f),
                new Vector3(4f, 0f, 0f));
            jacket.Box(amber, new Vector3(0.012f, 0.319f, 0.161f), new Vector3(0.024f, 0.033f, 0.019f),
                new Vector3(0f, 0f, -12f));
            for (int side = -1; side <= 1; side += 2)
            {
                jacket.Box(dark, new Vector3(side * 0.129f, 0.297f, 0.146f), new Vector3(0.039f, 0.234f, 0.035f),
                    new Vector3(4f, side * 16f, side * -9f));
                jacket.Box(cream, new Vector3(side * 0.141f, 0.223f, 0.168f), new Vector3(0.044f, 0.02f, 0.011f));
                jacket.Box(shoulder, new Vector3(side * 0.106f, 0.071f, 0.136f), new Vector3(0.087f, 0.026f, 0.017f),
                    new Vector3(0f, side * 16f, side * 22f));
            }
            jacket.Bake();

            CampusModel.Batch bag = model.Parts(pack);
            bag.Oval(dark, new Vector3(0f, -0.05f, -0.103f), new Vector3(0.364f, 0.422f, 0.237f));
            bag.Shell(model.Loft("Beveled pack shell",
                new CampusModel.Section(-0.232f, 0.114f, -0.205f, -0.061f, 0.04f),
                new CampusModel.Section(-0.186f, 0.165f, -0.242f, -0.054f, 0.045f),
                new CampusModel.Section(0.104f, 0.169f, -0.239f, -0.048f, 0.043f),
                new CampusModel.Section(0.146f, 0.126f, -0.205f, -0.058f, 0.038f)), amber);
            bag.Box(dark, new Vector3(0f, -0.044f, -0.249f), new Vector3(0.244f, 0.016f, 0.017f));
            bag.Box(cream, new Vector3(0.022f, -0.146f, -0.246f), new Vector3(0.119f, 0.029f, 0.021f));
            bag.Box(cream, new Vector3(-0.053f, -0.146f, -0.246f), new Vector3(0.019f, 0.029f, 0.021f));
            bag.Oval(dark, new Vector3(0f, 0.157f, -0.091f), new Vector3(0.099f, 0.04f, 0.045f));
            bag.Oval(shoulder, new Vector3(-0.168f, -0.127f, -0.091f), new Vector3(0.09f, 0.199f, 0.097f),
                new Vector3(2f, 0f, -12f));
            bag.Bake();

            CampusModel.Batch face = model.Parts(head);
            face.Oval(skin, new Vector3(0f, 0.128f, 0.011f), new Vector3(0.247f, 0.287f, 0.223f));
            face.Oval(hair, new Vector3(0f, 0.19f, -0.029f), new Vector3(0.251f, 0.206f, 0.242f));
            face.Oval(hair, new Vector3(-0.041f, 0.23f, 0.052f), new Vector3(0.198f, 0.1f, 0.168f),
                new Vector3(-6f, -20f, -19f));
            face.Oval(skin, new Vector3(0f, 0.111f, 0.117f), new Vector3(0.041f, 0.042f, 0.039f));
            for (int side = -1; side <= 1; side += 2)
            {
                face.Oval(skin, new Vector3(side * 0.119f, 0.119f, -0.001f), new Vector3(0.041f, 0.071f, 0.038f));
                face.Oval(hair, new Vector3(side * 0.05f, 0.141f, 0.113f), new Vector3(0.025f, 0.021f, 0.014f));
                face.Box(hair, new Vector3(side * 0.05f, 0.164f, 0.114f), new Vector3(0.033f, 0.007f, 0.009f),
                    new Vector3(0f, side * 15f, side * 8f));
            }
            face.Bake();

            for (int i = 0; i < arms.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform upper = arms[i].Upper;
                Transform lower = arms[i].Lower;
                CampusModel.Batch sleeve = model.Parts(upper);
                sleeve.Oval(teal, new Vector3(0f, -0.108f, 0f), new Vector3(0.157f, 0.307f, 0.171f));
                sleeve.Oval(shoulder, new Vector3(side * 0.017f, -0.038f, 0.002f), new Vector3(0.157f, 0.158f, 0.18f));
                sleeve.Bake();
                CampusModel.Batch glove = model.Parts(lower);
                glove.Oval(teal, new Vector3(0f, -0.087f, 0.002f), new Vector3(0.121f, 0.238f, 0.13f));
                glove.Oval(dark, new Vector3(0f, -0.178f, 0.005f), new Vector3(0.113f, 0.072f, 0.121f));
                glove.Oval(skin, new Vector3(0f, -0.232f, 0.014f), new Vector3(0.096f, 0.142f, 0.093f),
                    new Vector3(15f, 0f, side * 4f));
                glove.Bake();

                Transform thigh = legs[i].Upper;
                Transform shin = legs[i].Lower;
                Transform shoe = legs[i].End;
                CampusModel.Batch pants = model.Parts(thigh);
                pants.Oval(fabric, new Vector3(0f, -0.179f, 0f), new Vector3(0.199f, 0.473f, 0.231f));
                pants.Bake();
                CampusModel.Batch leg = model.Parts(shin);
                leg.Oval(fabric, new Vector3(0f, -0.148f, 0.003f), new Vector3(0.159f, 0.424f, 0.177f));
                leg.Oval(dark, new Vector3(0f, -0.333f, 0.002f), new Vector3(0.144f, 0.101f, 0.153f));
                leg.Bake();
                CampusModel.Batch sneaker = model.Parts(shoe);
                sneaker.Oval(dark, new Vector3(0f, -0.058f, 0.054f), new Vector3(0.174f, 0.063f, 0.301f));
                sneaker.Oval(cream, new Vector3(0f, -0.04f, 0.061f), new Vector3(0.168f, 0.062f, 0.287f));
                sneaker.Oval(shoulder, new Vector3(0f, 0.002f, 0.053f), new Vector3(0.155f, 0.115f, 0.258f));
                sneaker.Box(cream, new Vector3(0f, 0.056f, 0.07f), new Vector3(0.077f, 0.011f, 0.05f),
                    new Vector3(9f, 0f, 0f));
                sneaker.Bake();
            }
        }

        internal Transform Root { get; }

        internal void Animate(float deltaTime, float speed, bool grounded, float verticalSpeed, float impact,
            float turning, float viewAngle)
        {
            hips.localRotation = Quaternion.identity;
            time += deltaTime;
            float blend = 1f - Mathf.Exp(-12f * deltaTime);
            float run = Mathf.InverseLerp(3f, 5.7f, speed);
            stride = Mathf.Lerp(stride, Mathf.InverseLerp(0.12f, 2.55f, speed), blend);
            flight = Mathf.Lerp(flight, grounded ? 0f : 1f, blend);
            landing = Mathf.Max(landing - deltaTime * 4.8f, Mathf.InverseLerp(3f, 12f, impact));
            bank = Mathf.Lerp(bank, Mathf.Clamp(-turning * 0.026f, -7f, 7f) * stride, blend);
            headTurn = Mathf.Lerp(headTurn, Mathf.Clamp(viewAngle, -38f, 38f) * (1f - stride * 0.79f), blend);
            if (grounded)
                phase = Mathf.Repeat(phase + speed * deltaTime * Mathf.PI * 2f / Mathf.Lerp(1.45f, 2.35f, run), Mathf.PI * 2f);

            float gait = stride * (1f - flight);
            float breath = Mathf.Sin(time * 2.7f);
            float bob = (-0.024f + (0.5f - 0.5f * Mathf.Cos(2f * phase)) * Mathf.Lerp(0.048f, 0.072f, run)) * gait;
            hips.localPosition = Vector3.up * (HipHeight + bob + breath * 0.009f * (1f - gait) - landing * 0.071f);
            chest.localRotation = Quaternion.Euler(2f + 7f * run * gait + 8f * landing,
                Mathf.Sin(phase) * 5f * gait, bank + Mathf.Sin(phase) * 3f * gait);
            head.localRotation = Quaternion.Euler(-2f - flight * Mathf.Clamp(verticalSpeed, -5f, 5f), headTurn, -bank * 0.48f);
            pack.localRotation = Quaternion.Euler(2f + Mathf.Sin(phase * 2f - 0.5f) * 4f * gait,
                0f, Mathf.Sin(phase - 0.4f) * 5f * gait - bank * 0.39f);

            for (int i = 0; i < arms.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float limbPhase = phase + (i == 0 ? 0f : Mathf.PI);
                float swing = Mathf.Sin(limbPhase);
                float knee = Mathf.Max(0f, -Mathf.Cos(limbPhase));
                float thighAngle = (swing * Mathf.Lerp(25f, 41f, run) - 3f) * gait
                    - (i == 0 ? 31f : 14f) * flight - 16f * landing;
                float kneeAngle = 4f + knee * Mathf.Lerp(30f, 55f, run) * gait + 31f * flight + 26f * landing;
                legs[i].Upper.localRotation = Quaternion.Euler(thighAngle, side * 4f, side * 1.5f);
                legs[i].Lower.localRotation = Quaternion.Euler(kneeAngle, 0f, 0f);
                legs[i].End.localRotation = Quaternion.Euler(-(thighAngle + kneeAngle) * 0.73f, 0f, 0f);
                arms[i].Upper.localRotation = Quaternion.Euler(-swing * Mathf.Lerp(21f, 38f, run) * gait - 32f * flight,
                    0f, side * (11f + 8f * flight));
                arms[i].Lower.localRotation = Quaternion.Euler(-11f - 36f * run * gait - 16f * flight, 0f, 0f);
            }
        }

        internal void SwimPose(float seconds, float moving)
        {
            float stroke = seconds * Mathf.Lerp(4.4f, 7.1f, moving);
            hips.localPosition = Vector3.up * (HipHeight + .08f);
            hips.localRotation = Quaternion.Euler(Mathf.Lerp(23f, 70f, moving), 0, Mathf.Sin(stroke) * (4f + moving * 8f));
            chest.localRotation = Quaternion.Euler(-5f, 0, 0);
            head.localRotation = Quaternion.Euler(-27f * moving, Mathf.Sin(stroke) * 14f * moving, 0);
            pack.localRotation = Quaternion.identity;
            for (int i = 0; i < arms.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                float cycle = stroke + i * Mathf.PI;
                arms[i].Upper.localRotation = Quaternion.Euler(-50f + Mathf.Sin(cycle) * (16f + 104f * moving),
                    side * 12f, side * Mathf.Lerp(38f, 14f, moving));
                arms[i].Lower.localRotation = Quaternion.Euler(-24f - (1f + Mathf.Cos(cycle)) * 28f, 0, 0);
                legs[i].Upper.localRotation = Quaternion.Euler(Mathf.Sin(cycle * 2f + i) * (14f + 8f * moving), 0, side * 8f);
                legs[i].Lower.localRotation = Quaternion.Euler(17f + Mathf.Cos(cycle * 2f + i) * 12f, 0, 0);
                legs[i].End.localRotation = Quaternion.Euler(19f, 0, 0);
            }
        }

        internal void BicyclePose(float pedals, float speedBlend)
        {
            hips.localPosition = new Vector3(0, .055f, .074f);
            hips.localRotation = Quaternion.identity;
            chest.localRotation = Quaternion.Euler(29f - 4f * speedBlend, 0, 0);
            head.localRotation = Quaternion.Euler(-22f, 0, 0);
            pack.localRotation = Quaternion.Euler(-4f, 0, 0);
            for (int i = 0; i < arms.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                float cycle = pedals + (i == 0 ? Mathf.PI : 0f);
                float lift = Mathf.Sin(cycle);
                arms[i].Upper.localRotation = Quaternion.Euler(-76f, 0, side * 10f);
                arms[i].Lower.localRotation = Quaternion.Euler(-24f, 0, 0);
                legs[i].Upper.localRotation = Quaternion.Euler(-44f - Mathf.Cos(cycle) * 16f + lift * 12f, 0, side * 9f);
                legs[i].Lower.localRotation = Quaternion.Euler(43f - lift * 29f, 0, 0);
                legs[i].End.localRotation = Quaternion.Euler(-7f + lift * 9f, 0, 0);
            }
        }

        internal void Release() => model.Release();

        private readonly struct Limb
        {
            internal readonly Transform Upper;
            internal readonly Transform Lower;
            internal readonly Transform End;

            internal Limb(Transform upper, Transform lower, Transform end = null)
            {
                Upper = upper;
                Lower = lower;
                End = end;
            }
        }
    }
}
