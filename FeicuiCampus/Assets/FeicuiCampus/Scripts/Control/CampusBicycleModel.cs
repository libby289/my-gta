using UnityEngine;

namespace FeicuiCampus
{
    internal sealed class CampusBicycleModel
    {
        private const float Radius = CampusBicycle.WheelRadius;
        private const float HalfWheelbase = CampusBicycle.HalfWheelbase;
        private const float CrankLength = .151f;
        private static readonly Vector3 HeadTop = new(0f, .993f, .386f);
        private static readonly Vector3 HeadBase = new(0f, .785f, .445f);
        private static readonly Vector3 SteerAxis = (HeadTop - HeadBase).normalized;
        private static readonly Vector3 CrankCenter = new(0f, .345f, -.104f);
        private static readonly Vector3 FrontAxle = new(0f, Radius, HalfWheelbase);
        private static readonly Vector3 RearAxle = new(0f, Radius, -HalfWheelbase);

        private readonly CampusModel mesh = new();
        private readonly Material frame, rubber, alloy, ivory, brass, leather, tail;
        private readonly Transform steering, frontWheel, rearWheel, crank, leftPedal, rightPedal;

        internal Transform Seat { get; }

        internal CampusBicycleModel(Transform root, Color paint)
        {
            // Painted steel and flax trim follow the campus palette, with brass road reflectors.
            paint.a = 1f;
            frame = mesh.Surface("Painted steel", paint, .44f, .18f);
            rubber = mesh.Surface("Graphite rubber", CampusModel.Tone(0x202C30), .24f);
            alloy = mesh.Surface("Brushed alloy", CampusModel.Tone(0xBAC6C5), .50f, .38f);
            ivory = mesh.Surface("Flax enamel", CampusModel.Tone(0xE4E2CE), .43f, .12f);
            brass = mesh.Surface("Ochre brass", CampusModel.Tone(0xD3A755), .49f, .25f);
            leather = mesh.Surface("Saddle leather", CampusModel.Tone(0x714A39), .32f);
            tail = mesh.Surface("Terracotta reflector", CampusModel.Tone(0xC95239), .48f, emission: .25f);

            var saddle = new Vector3(0f, 1.033f, -.281f);
            Seat = CampusModel.Pivot(root, "Saddle rider anchor", saddle + Vector3.up * .043f);
            BuildFrame(root, saddle);

            steering = CampusModel.Pivot(root, "Steering head", HeadTop);
            BuildCockpit();

            Mesh tire = Ring("Rounded tire", Radius - .027f, .027f, .030f, 0f, 360f, 48, 12);
            Mesh rim = Ring("Alloy rim", Radius - .054f, .012f, .022f, 0f, 360f, 48, 8);
            Mesh fender = Ring("Mudguard", Radius + .017f, .004f, .034f, -64f, 124f, 22, 8);
            frontWheel = BuildWheel(steering, "Front", FrontAxle - HeadTop, tire, rim, fender);
            rearWheel = BuildWheel(root, "Rear", RearAxle, tire, rim, fender);
            Object.Destroy(tire);
            Object.Destroy(rim);
            Object.Destroy(fender);

            crank = CampusModel.Pivot(root, "Crank axle", CrankCenter);
            CampusModel.Batch crankArms = mesh.Parts(crank);
            rightPedal = BuildPedal(crankArms, 1f);
            leftPedal = BuildPedal(crankArms, -1f);
            crankArms.Bake();
        }

        private void BuildFrame(Transform root, Vector3 saddle)
        {
            CampusModel.Batch parts = mesh.Parts(CampusModel.Pivot(root, "Frame and saddle", Vector3.zero));
            var seatTube = new Vector3(0f, .881f, -.293f);
            Vector3 topJoin = Vector3.Lerp(HeadBase, HeadTop, .76f);
            Tube(parts, frame, HeadBase, HeadTop, .072f);
            Tube(parts, frame, seatTube, topJoin, .044f);
            Tube(parts, frame, CrankCenter, HeadBase + Vector3.up * .021f, .063f);
            Tube(parts, frame, CrankCenter, seatTube, .053f);
            Tube(parts, ivory, Vector3.Lerp(seatTube, topJoin, .75f), Vector3.Lerp(seatTube, topJoin, .83f), .0455f);
            Tube(parts, brass, Vector3.Lerp(seatTube, topJoin, .84f), Vector3.Lerp(seatTube, topJoin, .875f), .0455f);
            parts.Oval(ivory, HeadTop + new Vector3(0f, -.079f, .063f), new Vector3(.038f, .062f, .018f), new Vector3(-16f, 0f, 0f));

            parts.Cylinder(frame, CrankCenter, .079f, .139f, new Vector3(0f, 0f, 90f));
            Tube(parts, alloy, seatTube, saddle - Vector3.up * .024f, .030f);
            Tube(parts, rubber, seatTube, seatTube + Vector3.up * .035f, .057f);
            parts.Oval(leather, saddle - new Vector3(0f, 0f, .032f), new Vector3(.228f, .081f, .207f));
            parts.Oval(leather, saddle + new Vector3(0f, -.007f, .043f), new Vector3(.114f, .060f, .212f));
            parts.Oval(rubber, saddle + new Vector3(0f, -.033f, -.018f), new Vector3(.194f, .031f, .225f));

            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 dropout = RearAxle + Vector3.right * (.074f * sign);
                Tube(parts, frame, seatTube - Vector3.up * .054f, dropout, .030f);
                Tube(parts, frame, CrankCenter + Vector3.right * (.051f * sign), dropout, .035f);
                var rackEnd = new Vector3(.108f * sign, .777f, -.718f);
                Tube(parts, alloy, dropout, rackEnd, .021f);
                Tube(parts, frame, rackEnd, new Vector3(.108f * sign, .777f, -.393f), .027f);
                Tube(parts, frame, new Vector3(.108f * sign, .777f, -.393f), seatTube - Vector3.up * .092f, .023f);
            }
            for (int slat = 0; slat < 4; slat++)
                parts.Box(frame, new Vector3(0f, .777f, -.432f - slat * .087f), new Vector3(.216f, .022f, .029f));
            parts.Box(rubber, new Vector3(0f, .764f, -.722f), new Vector3(.103f, .064f, .036f));
            parts.Box(tail, new Vector3(0f, .764f, -.746f), new Vector3(.089f, .047f, .018f));

            Vector3 chainLine = Vector3.right * .087f;
            parts.Cylinder(alloy, RearAxle + chainLine, .105f, .017f, new Vector3(0f, 0f, 90f));
            Tube(parts, rubber, RearAxle + chainLine + Vector3.up * .049f,
                CrankCenter + chainLine + Vector3.up * .102f, .013f);
            Tube(parts, rubber, RearAxle + chainLine - Vector3.up * .049f,
                CrankCenter + chainLine - Vector3.up * .102f, .013f);
            parts.Oval(frame, CrankCenter + Vector3.right * .096f, new Vector3(.046f, .234f, .234f));
            parts.Cylinder(ivory, CrankCenter + Vector3.right * .119f, .150f, .009f, new Vector3(0f, 0f, 90f));
            parts.Bake();
        }

        private void BuildCockpit()
        {
            CampusModel.Batch parts = mesh.Parts(steering);
            var crown = new Vector3(0f, .755f, .456f);
            var stem = new Vector3(0f, 1.111f, .387f);
            var barCenter = new Vector3(0f, 1.115f, .448f);
            Tube(parts, alloy, HeadBase - HeadTop, crown - HeadTop, .055f);
            Tube(parts, alloy, Vector3.zero, stem - HeadTop, .043f);
            Tube(parts, alloy, stem - HeadTop, barCenter - HeadTop, .048f);
            Tube(parts, frame, crown - HeadTop - Vector3.right * .074f,
                crown - HeadTop + Vector3.right * .074f, .051f);

            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 forkTop = crown + Vector3.right * (.068f * sign);
                var bend = new Vector3(.064f * sign, .502f, .514f);
                Tube(parts, frame, forkTop - HeadTop, bend - HeadTop, .038f);
                Tube(parts, frame, bend - HeadTop, FrontAxle - HeadTop + Vector3.right * (.060f * sign), .03f);

                var barBend = new Vector3(.152f * sign, 1.136f, .427f);
                var gripInner = new Vector3(.209f * sign, 1.141f, .381f);
                var gripTip = new Vector3(.309f * sign, 1.139f, .342f);
                Tube(parts, alloy, barCenter - HeadTop, barBend - HeadTop, .036f);
                Tube(parts, alloy, barBend - HeadTop, gripInner - HeadTop, .033f);
                Tube(parts, rubber, gripInner - HeadTop, gripTip - HeadTop, .041f);
                parts.Oval(alloy, gripTip - HeadTop, new Vector3(.027f, .042f, .042f));
                Vector3 lever = gripInner + new Vector3(0f, -.021f, .021f);
                Tube(parts, alloy, lever - HeadTop, lever - HeadTop + new Vector3(.081f * sign, -.003f, .044f), .015f);
            }

            parts.Cylinder(rubber, new Vector3(-.121f, 1.143f, .429f) - HeadTop, .061f, .021f, Vector3.zero);
            parts.Oval(brass, new Vector3(-.121f, 1.157f, .429f) - HeadTop, new Vector3(.073f, .045f, .073f));
            parts.Oval(rubber, new Vector3(0f, .908f, .531f) - HeadTop, new Vector3(.092f, .092f, .100f));
            parts.Cylinder(ivory, new Vector3(0f, .908f, .583f) - HeadTop, .069f, .015f, new Vector3(90f, 0f, 0f));
            parts.Bake();
        }

        private Transform BuildWheel(Transform parent, string name, Vector3 axle, Mesh tire, Mesh rim, Mesh fender)
        {
            Transform wheel = CampusModel.Pivot(parent, name + " wheel axle", axle);
            CampusModel.Batch parts = mesh.Parts(wheel);
            parts.Shell(tire, rubber);
            parts.Shell(rim, alloy);
            parts.Cylinder(rubber, Vector3.zero, .098f, .104f, new Vector3(0f, 0f, 90f));
            parts.Cylinder(alloy, Vector3.zero, .056f, .148f, new Vector3(0f, 0f, 90f));
            const int Spokes = 20;
            for (int i = 0; i < Spokes; i++)
            {
                float angle = i * (2f * Mathf.PI / Spokes);
                float side = i % 2 == 0 ? -1f : 1f;
                Vector3 from = Vector3.right * (.041f * side) + Radial(angle + (i % 4 < 2 ? .80f : -.80f)) * .038f;
                Vector3 to = Vector3.right * (.011f * side) + Radial(angle) * (Radius - .058f);
                Tube(parts, alloy, from, to, .0048f);
            }
            parts.Box(brass, Radial(.30f) * .237f, new Vector3(.023f, .017f, .071f), new Vector3(17f, 0f, 0f));
            parts.Box(ivory, Radial(3.44f) * .247f, new Vector3(.016f, .015f, .046f), new Vector3(197f, 0f, 0f));
            parts.Bake();

            CampusModel.Batch mudguard = mesh.Parts(CampusModel.Pivot(parent, name + " mudguard", axle));
            mudguard.Shell(fender, ivory);
            mudguard.Bake();
            return wheel;
        }

        private Transform BuildPedal(CampusModel.Batch crankArms, float side)
        {
            var spindle = new Vector3(side * .122f, 0f, side * CrankLength);
            Tube(crankArms, alloy, Vector3.right * (side * .115f), spindle, .034f);
            Tube(crankArms, alloy, spindle, spindle + Vector3.right * (side * .119f), .019f);

            Transform pedal = CampusModel.Pivot(crank, side > 0f ? "Right pedal" : "Left pedal",
                spindle + Vector3.right * (side * .062f));
            CampusModel.Batch platform = mesh.Parts(pedal);
            platform.Box(rubber, Vector3.zero, new Vector3(.116f, .027f, .088f));
            platform.Box(brass, new Vector3(0f, 0f, .044f), new Vector3(.089f, .016f, .008f));
            platform.Box(brass, new Vector3(0f, 0f, -.044f), new Vector3(.089f, .016f, .008f));
            platform.Bake();
            return pedal;
        }

        internal void SetPose(float steerDegrees, float frontDegrees, float rearDegrees, float crankDegrees)
        {
            steering.localRotation = Quaternion.AngleAxis(steerDegrees, SteerAxis);
            frontWheel.localRotation = Quaternion.AngleAxis(frontDegrees, Vector3.right);
            rearWheel.localRotation = Quaternion.AngleAxis(rearDegrees, Vector3.right);
            crank.localRotation = Quaternion.AngleAxis(crankDegrees, Vector3.right);
            leftPedal.localRotation = rightPedal.localRotation = Quaternion.AngleAxis(-crankDegrees, Vector3.right);
        }

        internal void Release() => mesh.Release();

        private static void Tube(CampusModel.Batch parts, Material material, Vector3 from, Vector3 to, float diameter)
        {
            Vector3 span = to - from;
            parts.Cylinder(material, (from + to) * .5f, diameter, span.magnitude,
                Quaternion.FromToRotation(Vector3.up, span).eulerAngles);
        }

        private static Vector3 Radial(float radians) => new(0f, Mathf.Cos(radians), Mathf.Sin(radians));

        private static Mesh Ring(string name, float radius, float radialDepth, float halfWidth,
            float startDegrees, float sweepDegrees, int steps, int sides)
        {
            var positions = new Vector3[(steps + 1) * sides];
            var normals = new Vector3[positions.Length];
            var indices = new int[steps * sides * 6];
            int index = 0;
            for (int step = 0; step <= steps; step++)
            {
                Vector3 radial = Radial((startDegrees + sweepDegrees * step / steps) * Mathf.Deg2Rad);
                for (int side = 0; side < sides; side++)
                {
                    float profile = 2f * Mathf.PI * side / sides;
                    float cos = Mathf.Cos(profile), sin = Mathf.Sin(profile);
                    int a = step * sides + side;
                    positions[a] = radial * (radius + cos * radialDepth) + Vector3.right * (sin * halfWidth);
                    normals[a] = (radial * (cos / radialDepth) + Vector3.right * (sin / halfWidth)).normalized;
                    if (step == steps)
                        continue;

                    int b = step * sides + (side + 1) % sides;
                    indices[index++] = a;
                    indices[index++] = a + sides;
                    indices[index++] = b;
                    indices[index++] = b;
                    indices[index++] = a + sides;
                    indices[index++] = b + sides;
                }
            }

            return new Mesh { name = name, vertices = positions, normals = normals, triangles = indices };
        }
    }
}
