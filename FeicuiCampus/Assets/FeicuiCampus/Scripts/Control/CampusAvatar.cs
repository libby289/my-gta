using UnityEngine;

namespace FeicuiCampus
{
    internal sealed class CampusAvatar
    {
        private readonly SkinnedMeshRenderer skin;
        private readonly Material original;
        private Material cabinSkin;

        internal Transform Root { get; }
        internal CampusFrogActor Actor { get; }

        internal CampusAvatar(Transform parent)
        {
            Root = CampusModel.Pivot(parent, "Milk Frog · Player", Vector3.zero);
            Actor = Root.gameObject.AddComponent<CampusFrogActor>();
            Actor.Initialize(0, 1.55f);
            if (!Actor.IsInitialized) throw new System.InvalidOperationException("Unable to load the Milk Frog rig.");
            skin = Actor.GetComponentInChildren<SkinnedMeshRenderer>();
            original = skin.sharedMaterial;
        }

        internal void Seat(bool sport, float steering)
        {
            if (!cabinSkin)
            {
                // Soft reflected light in a shaded cabin. Match the skin map and preserve pupil contrast.
                cabinSkin = new Material(original) { name = "Driver · cabin bounce" };
                cabinSkin.SetTexture("_EmissionMap", original.GetTexture("_BaseMap"));
                cabinSkin.SetColor("_EmissionColor", new Color(.20f, .185f, .17f));
                cabinSkin.EnableKeyword("_EMISSION");
            }
            if (skin.sharedMaterial != cabinSkin) skin.sharedMaterial = cabinSkin;
            Root.localScale = Vector3.one * (sport ? .491f : .636f);
            Root.SetLocalPositionAndRotation(sport ? new Vector3(-.424f, .651f, -.302f) :
                new Vector3(-.325f, .874f, .706f), Quaternion.identity);
            Actor.DrivePose(sport, steering);
        }

        internal void Stand()
        {
            if (skin && skin.sharedMaterial != original) skin.sharedMaterial = original;
            Root.localScale = Vector3.one;
            Root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        internal void Release()
        {
            Actor.Release();
            if (cabinSkin) Object.Destroy(cabinSkin);
        }
    }
}
