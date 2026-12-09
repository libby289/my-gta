using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusRebuiltCivil
    {
        private const string ResourceRoot = "Rebuild/Civil/";
        private const float PerimeterLength = 6f;
        private const float LakeshoreLength = 3f;

        private static GameObject gardenCrossing;
        private static GameObject perimeterFence;
        private static GameObject lakeshoreRail;

        // The caller owns all gameplay colliders and gate openings.
        internal static bool TryGardenCrossing(Transform parent, Vector3 deckTopCenter) =>
            TryPlace(ref gardenCrossing, "GardenCrossing", parent, deckTopCenter, Quaternion.identity, 1f);

        internal static bool TryPerimeterFence(Transform parent, Vector3 from, Vector3 to) =>
            TrySegment(ref perimeterFence, "PerimeterFence6m", parent, from, to, PerimeterLength);

        internal static bool TryLakeshoreRail(Transform parent, Vector3 from, Vector3 to) =>
            TrySegment(ref lakeshoreRail, "LakeshoreRail3m", parent, from, to, LakeshoreLength);

        private static bool TrySegment(ref GameObject source, string model, Transform parent,
            Vector3 from, Vector3 to, float modelLength)
        {
            Vector3 delta = to - from;
            delta.y = 0f;
            float length = delta.magnitude;
            if (length < .01f) return false;
            Quaternion yaw = Quaternion.LookRotation(delta);
            return TryPlace(ref source, model, parent, from, yaw, length / modelLength);
        }

        private static bool TryPlace(ref GameObject source, string model, Transform parent,
            Vector3 origin, Quaternion rotation, float lengthScale)
        {
            if (!source) source = Resources.Load<GameObject>(ResourceRoot + model);
            if (!source) return false;

            var placement = new GameObject(source.name);
            placement.transform.SetParent(parent, false);
            placement.transform.SetPositionAndRotation(origin, rotation);
            placement.transform.localScale = new Vector3(1f, 1f, lengthScale);
            // Preserve the imported model's axis conversion while scaling along its placement axis.
            Object.Instantiate(source, placement.transform, false);
            return true;
        }
    }
}
