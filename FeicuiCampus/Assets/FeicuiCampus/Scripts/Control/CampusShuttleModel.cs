using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FeicuiCampus
{
    internal sealed class CampusShuttleModel
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private readonly GameObject wheelAsset;
        private readonly Renderer brakeLamps;
        private readonly Color runningGlow;
        private readonly MaterialPropertyBlock brakeProperties = new();

        internal CampusShuttleModel(Transform parent, Color paint)
        {
            var body = Object.Instantiate(CampusTransportAssets.Require("CampusShuttle"), parent, false);
            body.name = "Feicui Loop E1 coachwork";
            wheelAsset = CampusTransportAssets.Require("CampusShuttleWheel");

            var coachwork = CampusTransportAssets.Node(body.transform, "ShuttleAssembly/Coachwork");
            CampusTransportAssets.ApplyPaint(coachwork.GetComponent<Renderer>(), "FC_ShuttlePaint", paint);
            brakeLamps = CampusTransportAssets.Node(body.transform, "ShuttleAssembly/BrakeLamps").GetComponent<Renderer>();
            runningGlow = brakeLamps.sharedMaterial.GetColor(EmissionColor);
            BrakeLights(false);
        }

        internal Transform MakeWheel(Transform parent, Vector3 position)
        {
            // This root follows WheelCollider.GetWorldPose in CampusVehicle.LateUpdate.
            var wheel = Object.Instantiate(wheelAsset, parent, false);
            wheel.name = "Turbine wheel";
            wheel.transform.localPosition = position;
            return wheel.transform;
        }

        internal void BrakeLights(bool on)
        {
            Color glow = runningGlow * (on ? 6.2f : 1f);
            // Preserve the imported HDR values without an additional sRGB-to-linear conversion.
            brakeProperties.SetVector(EmissionColor, new Vector4(glow.r, glow.g, glow.b, 1f));
            brakeLamps.SetPropertyBlock(brakeProperties);
        }

        // The vehicle destroys its visual children. Unity owns the imported mesh and material assets.
        internal void Release() { }
    }

    internal static class CampusTransportAssets
    {
        private const string Folder = "Rebuild/Transport/";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        internal static GameObject Require(string name)
        {
            return Resources.Load<GameObject>(Folder + name)
                ?? throw new InvalidOperationException($"Missing campus transport model at Resources/{Folder}{name}.");
        }

        internal static Transform Node(Transform root, string path)
        {
            return root.Find(path)
                ?? throw new InvalidOperationException($"Missing transport node '{path}' in {root.name}.");
        }

        internal static void ApplyPaint(Renderer renderer, string paintMaterial, Color paint)
        {
            var materials = renderer.sharedMaterials;
            int index = Array.FindIndex(materials, material => material && material.name == paintMaterial);
            if (index < 0)
                throw new InvalidOperationException($"Missing paint material '{paintMaterial}' in {renderer.name}.");

            paint.a = 1f;
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColor, paint);
            renderer.SetPropertyBlock(properties, index);
        }
    }
}
