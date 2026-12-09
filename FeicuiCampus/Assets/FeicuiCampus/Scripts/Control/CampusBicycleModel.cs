using UnityEngine;
using Object = UnityEngine.Object;

namespace FeicuiCampus
{
    internal sealed class CampusBicycleModel
    {
        private static readonly Vector3 HeadTop = new(0f, .993f, .386f);
        private static readonly Vector3 HeadBase = new(0f, .785f, .445f);
        private static readonly Vector3 SteerAxis = (HeadTop - HeadBase).normalized;
        private readonly Transform steering, frontWheel, rearWheel, crank, leftPedal, rightPedal;

        internal Transform Seat { get; }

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
        }

        // The bicycle destroys its visual children. Unity owns the imported mesh and material assets.
        internal void Release() { }
    }
}
