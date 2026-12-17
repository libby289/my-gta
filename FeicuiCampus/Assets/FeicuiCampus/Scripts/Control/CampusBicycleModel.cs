using UnityEngine;
using Object = UnityEngine.Object;

namespace FeicuiCampus
{
    internal sealed class CampusBicycleModel
    {
        private const float ChainringTeeth = 39f;
        internal const float DriveRatio = ChainringTeeth / 15f;
        private const float BarToFork = .4f;
        private static readonly Vector3 HeadTop = new(0f, .993f, .386f);
        private static readonly Vector3 HeadBase = new(0f, .785f, .445f);
        private static readonly Vector3 SteerAxis = (HeadTop - HeadBase).normalized;
        private readonly Transform steering, frontWheel, rearWheel, crank, leftPedal, rightPedal;
        private readonly Transform handlebar, leftGrip, rightGrip, freewheel;
        private readonly ChainRun upper, lower;
        private float previousCrank, sprocketDegrees;

        internal Transform Seat { get; }
        internal bool HasRaisedControls => handlebar != null;
        internal Vector3 Pedal(int side) => (side < 0 ? leftPedal : rightPedal).position;
        internal Vector3 Grip(int side) => (side < 0 ? leftGrip : rightGrip).position;

        internal CampusBicycleModel(Transform root, Color paint)
        {
            var visual = Object.Instantiate(CampusTransportAssets.Require("CampusBicycle"), root, false);
            visual.name = "Feicui C2 bicycle visual";
            var assembly = CampusTransportAssets.Node(visual.transform, "BicycleAssembly");
            Seat = CampusTransportAssets.Node(assembly, "SeatAnchor");
            steering = CampusTransportAssets.Node(assembly, "SteeringHead");
            frontWheel = CampusTransportAssets.Node(steering, "FrontWheel");
            rearWheel = CampusTransportAssets.Node(assembly, "RearWheel");
            crank = CampusTransportAssets.Node(assembly, "Crank");
            leftPedal = CampusTransportAssets.Node(crank, "LeftPedal");
            rightPedal = CampusTransportAssets.Node(crank, "RightPedal");
            // The classic build retains its direct steering and single-piece rear wheel.
            handlebar = steering.Find("Handlebar");
            Transform controls = HasRaisedControls ? handlebar : steering;
            leftGrip = CampusTransportAssets.Node(controls, "LeftGrip");
            rightGrip = CampusTransportAssets.Node(controls, "RightGrip");
            if (HasRaisedControls)
            {
                freewheel = CampusTransportAssets.Node(assembly, "Freewheel");
                upper = new ChainRun(assembly, "ChainUpper");
                lower = new ChainRun(assembly, "ChainReturn");
            }

            var frame = CampusTransportAssets.Node(assembly, "Frame").GetComponent<Renderer>();
            CampusTransportAssets.ApplyPaint(frame, "FC_BicyclePaint", paint);
            CampusTransportAssets.ApplyPaint(steering.GetComponent<Renderer>(), "FC_BicyclePaint", paint);
        }

        internal void SetPose(float steerDegrees, float frontDegrees, float rearDegrees, float crankDegrees)
        {
            steering.localRotation = Quaternion.AngleAxis(steerDegrees, SteerAxis);
            frontWheel.localRotation = Quaternion.AngleAxis(frontDegrees, Vector3.right);
            rearWheel.localRotation = Quaternion.AngleAxis(rearDegrees, Vector3.right);
            crank.localRotation = Quaternion.AngleAxis(crankDegrees, Vector3.right);
            leftPedal.localRotation = rightPedal.localRotation = Quaternion.AngleAxis(-crankDegrees, Vector3.right);
            if (!HasRaisedControls) return;

            // Handlebar is a child of the fork. Cancel the excess angle at the geared stem.
            handlebar.localRotation = Quaternion.AngleAxis((BarToFork - 1f) * steerDegrees, SteerAxis);
            // Only the wheel turns when coasting. Unwrap the input before applying the 39:15 ratio.
            float advance = Mathf.DeltaAngle(previousCrank, crankDegrees);
            previousCrank = crankDegrees;
            sprocketDegrees = Mathf.Repeat(sprocketDegrees + advance * DriveRatio, 360f);
            freewheel.localRotation = Quaternion.AngleAxis(sprocketDegrees, Vector3.right);
            float link = Mathf.Repeat(crankDegrees * ChainringTeeth / 360f, 1f);
            upper.SetPhase(link);
            lower.SetPhase(link);
        }

        private readonly struct ChainRun
        {
            private readonly Transform run;
            private readonly Vector3 rest, pitch;

            internal ChainRun(Transform assembly, string name)
            {
                run = CampusTransportAssets.Node(assembly, name);
                rest = run.localPosition;
                pitch = CampusTransportAssets.Node(run, name + "Pitch").localPosition;
            }

            internal void SetPhase(float phase) => run.localPosition = rest + pitch * phase;
        }

        // The bicycle destroys its visual children. Unity owns the imported mesh and material assets.
        internal void Release() { }
    }
}
