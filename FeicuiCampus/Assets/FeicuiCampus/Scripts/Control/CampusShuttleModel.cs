using UnityEngine;

namespace FeicuiCampus
{
    internal sealed class CampusShuttleModel
    {
        private readonly CampusModel model = new();
        private readonly Material brake;
        private readonly Material tire;
        private readonly Material alloy;
        private readonly Material trim;
        private readonly Material amber;

        internal CampusShuttleModel(Transform parent, Color paint)
        {
            Transform body = CampusModel.Pivot(parent, "Feicui Loop E1 coachwork", Vector3.zero);
            Material enamel = model.Surface("Body enamel", paint, 0.61f, 0.25f);
            Material ceramic = model.Surface("Ivory composite", CampusModel.Tone(0xE3DBBD), 0.52f, 0.18f);
            Material glass = model.Surface("Deep teal glazing", CampusModel.Tone(0x234550), 0.88f, 0.38f);
            Material glassTint = model.Surface("Glazing inlay", CampusModel.Tone(0x386370), 0.82f, 0.44f);
            trim = model.Surface("Blue-charcoal cladding", CampusModel.Tone(0x202F37), 0.35f, 0.14f);
            tire = model.Surface("Tire rubber", CampusModel.Tone(0x1C262C), 0.24f);
            alloy = model.Surface("Satin alloy", CampusModel.Tone(0x87A4A6), 0.64f, 0.45f);
            amber = model.Surface("Amber markings", CampusModel.Tone(0xE7AA57), 0.49f);
            Material headlight = model.Surface("Warm-white LED", CampusModel.Tone(0xFFE2A4), 0.58f, 0f, 2.3f);
            Material signature = model.Surface("Aqua running light", CampusModel.Tone(0x80DECE), 0.5f, 0f, 1.3f);
            brake = model.Surface("Red tail lamps", CampusModel.Tone(0xD95242), 0.54f, 0f, 0.5f);

            CampusModel.Batch shell = model.Parts(body);
            shell.Shell(model.Loft("Battery tray and bumpers",
                new CampusModel.Section(0.27f, 0.66f, -1.79f, 1.79f, 0.18f),
                new CampusModel.Section(0.39f, 0.825f, -2.025f, 2.038f, 0.23f),
                new CampusModel.Section(0.53f, 0.90f, -2.065f, 2.07f, 0.24f),
                new CampusModel.Section(0.66f, 0.91f, -2.007f, 2.02f, 0.22f)), trim);
            shell.Shell(model.Loft("Sculpted lower body",
                new CampusModel.Section(0.47f, 0.78f, -1.97f, 1.96f, 0.205f),
                new CampusModel.Section(0.64f, 0.913f, -2.045f, 2.05f, 0.22f),
                new CampusModel.Section(0.83f, 0.927f, -2.01f, 1.985f, 0.215f),
                new CampusModel.Section(0.99f, 0.863f, -1.82f, 1.65f, 0.19f),
                new CampusModel.Section(1.025f, 0.806f, -1.72f, 1.43f, 0.17f)), enamel);
            shell.Shell(model.Loft("Wraparound canopy",
                new CampusModel.Section(0.97f, 0.829f, -1.75f, 1.47f, 0.173f),
                new CampusModel.Section(1.12f, 0.81f, -1.68f, 1.30f, 0.161f),
                new CampusModel.Section(1.49f, 0.735f, -1.42f, 0.91f, 0.13f),
                new CampusModel.Section(1.58f, 0.70f, -1.31f, 0.80f, 0.13f)), glass);
            shell.Shell(model.Loft("Floating composite roof",
                new CampusModel.Section(1.50f, 0.742f, -1.442f, 0.915f, 0.14f),
                new CampusModel.Section(1.59f, 0.754f, -1.4f, 0.91f, 0.16f),
                new CampusModel.Section(1.67f, 0.672f, -1.32f, 0.79f, 0.18f),
                new CampusModel.Section(1.695f, 0.58f, -1.22f, 0.71f, 0.16f)), ceramic);
            shell.Shell(model.Loft("Inset roof glazing",
                new CampusModel.Section(1.688f, 0.458f, -0.94f, 0.53f, 0.10f),
                new CampusModel.Section(1.705f, 0.433f, -0.918f, 0.51f, 0.088f)), glassTint);

            shell.Box(trim, new Vector3(0f, 0.689f, 2.044f), new Vector3(1.332f, 0.158f, 0.068f),
                new Vector3(-10f, 0f, 0f));
            shell.Box(alloy, new Vector3(0f, 0.451f, 2.058f), new Vector3(0.946f, 0.043f, 0.06f));
            shell.Box(signature, new Vector3(0f, 0.667f, 2.079f), new Vector3(0.39f, 0.018f, 0.015f));
            shell.Box(ceramic, new Vector3(0f, 0.484f, -2.065f), new Vector3(0.53f, 0.113f, 0.025f));
            shell.Box(trim, new Vector3(0f, 0.562f, -2.08f), new Vector3(0.647f, 0.027f, 0.025f));
            shell.Box(trim, new Vector3(0f, 1.598f, -1.419f), new Vector3(0.68f, 0.036f, 0.04f));
            shell.Box(signature, new Vector3(0f, 0.93f, -1.917f), new Vector3(0.24f, 0.024f, 0.031f),
                new Vector3(51f, 0f, 0f));

            for (int side = -1; side <= 1; side += 2)
            {
                shell.Box(headlight, new Vector3(side * 0.491f, 0.741f, 2.075f), new Vector3(0.34f, 0.041f, 0.024f),
                    new Vector3(-10f, 0f, side * 2f));
                shell.Box(signature, new Vector3(side * 0.739f, 0.745f, 1.994f), new Vector3(0.166f, 0.033f, 0.021f),
                    new Vector3(0f, side * 47f, 0f));
                shell.Box(brake, new Vector3(side * 0.497f, 0.721f, -2.063f), new Vector3(0.318f, 0.053f, 0.024f),
                    new Vector3(10f, 0f, 0f));
                shell.Box(brake, new Vector3(side * 0.735f, 0.728f, -1.987f), new Vector3(0.202f, 0.039f, 0.026f),
                    new Vector3(0f, -side * 46f, 0f));
                shell.Box(trim, new Vector3(side * 0.89f, 0.527f, 0f), new Vector3(0.074f, 0.127f, 1.76f));
                shell.Box(amber, new Vector3(side * 0.923f, 0.573f, 0.071f), new Vector3(0.022f, 0.031f, 1.571f));
                shell.Box(ceramic, new Vector3(side * 0.922f, 0.787f, -0.116f), new Vector3(0.015f, 0.052f, 1.29f),
                    new Vector3(0f, 0f, side * 8f));
                shell.Box(ceramic, new Vector3(side * 0.924f, 0.823f, -0.79f), new Vector3(0.021f, 0.111f, 0.073f),
                    new Vector3(26f, 0f, side * 9f));
                shell.Box(trim, new Vector3(side * 0.912f, 0.894f, 0.255f), new Vector3(0.023f, 0.031f, 0.13f),
                    new Vector3(0f, 0f, side * 20f));
                shell.Box(trim, new Vector3(side * 0.799f, 1.238f, -0.311f), new Vector3(0.036f, 0.552f, 0.079f),
                    new Vector3(9f, 0f, side * 11f));
                shell.Box(glassTint, new Vector3(side * 0.781f, 1.348f, 0.076f), new Vector3(0.02f, 0.109f, 0.522f),
                    new Vector3(-9f, 0f, side * 11f));
                shell.Box(trim, new Vector3(side * 0.907f, 1.12f, 0.91f), new Vector3(0.189f, 0.079f, 0.138f),
                    new Vector3(0f, -side * 12f, -side * 9f));
                shell.Box(ceramic, new Vector3(side * 0.974f, 1.133f, 0.913f), new Vector3(0.108f, 0.078f, 0.159f),
                    new Vector3(0f, -side * 13f, -side * 9f));
                shell.Box(glassTint, new Vector3(side * 0.974f, 1.133f, 0.832f), new Vector3(0.089f, 0.055f, 0.017f),
                    new Vector3(0f, -side * 13f, -side * 9f));

                for (int axle = -1; axle <= 1; axle += 2)
                {
                    for (int piece = -2; piece <= 2; piece++)
                    {
                        float angle = piece * 29f;
                        float radians = angle * Mathf.Deg2Rad;
                        Vector3 position = new Vector3(side * 0.911f,
                            CampusVehicle.WheelRadius + Mathf.Cos(radians) * 0.367f,
                            axle * CampusVehicle.AxleOffset + Mathf.Sin(radians) * 0.367f);
                        shell.Box(trim, position, new Vector3(0.052f, 0.045f, 0.195f), new Vector3(angle, 0f, 0f));
                    }
                }
            }

            // A small original leaf-and-circuit badge, plus the curbside charging cover.
            shell.Box(ceramic, new Vector3(0.013f, 0.982f, 1.699f), new Vector3(0.163f, 0.016f, 0.073f),
                new Vector3(-23f, -28f, 0f));
            shell.Box(amber, new Vector3(-0.053f, 0.982f, 1.702f), new Vector3(0.041f, 0.019f, 0.063f),
                new Vector3(-23f, 32f, 0f));
            shell.Box(trim, new Vector3(0.92f, 0.734f, -1.645f), new Vector3(0.021f, 0.122f, 0.208f));
            shell.Box(signature, new Vector3(0.933f, 0.736f, -1.645f), new Vector3(0.016f, 0.02f, 0.086f));
            shell.Bake();
        }

        internal Transform MakeWheel(Transform parent, Vector3 position)
        {
            Transform wheel = CampusModel.Pivot(parent, "Turbine wheel", position);
            float side = Mathf.Sign(position.x);
            CampusModel.Batch parts = model.Parts(wheel);
            Vector3 axle = new Vector3(0f, 0f, 90f);
            parts.Cylinder(tire, Vector3.zero, CampusVehicle.WheelRadius * 1.96f, 0.243f, axle);
            parts.Cylinder(tire, Vector3.zero, CampusVehicle.WheelRadius * 2f, 0.175f, axle);
            parts.Cylinder(trim, Vector3.right * (side * 0.122f), 0.439f, 0.022f, axle);
            parts.Cylinder(alloy, Vector3.right * (side * 0.136f), 0.366f, 0.017f, axle);
            parts.Cylinder(trim, Vector3.right * (side * 0.147f), 0.295f, 0.015f, axle);
            parts.Cylinder(amber, Vector3.right * (side * 0.161f), 0.084f, 0.019f, axle);
            for (int spoke = 0; spoke < 6; spoke++)
            {
                float angle = spoke * 60f;
                Vector3 offset = Quaternion.Euler(angle, 0f, 0f) * (Vector3.up * 0.095f);
                parts.Box(alloy, Vector3.right * (side * 0.159f) + offset,
                    new Vector3(0.022f, 0.112f, 0.034f), new Vector3(angle + side * 20f, 0f, 0f));
            }
            parts.Bake();
            return wheel;
        }

        internal void BrakeLights(bool on)
        {
            if (brake.HasProperty("_EmissionColor"))
                brake.SetColor("_EmissionColor", brake.color * (on ? 3.1f : 0.5f));
        }

        internal void Release() => model.Release();
    }
}
