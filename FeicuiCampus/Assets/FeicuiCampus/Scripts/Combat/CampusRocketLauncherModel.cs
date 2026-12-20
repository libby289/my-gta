using UnityEngine;
using UnityEngine.Rendering;

namespace FeicuiCampus.Combat
{
    /// <summary>Fictional shoulder prop. The controller still owns the aim, shot and projectile.</summary>
    [DisallowMultipleComponent]
    public sealed class CampusRocketLauncherModel : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Exhaust = new(.98f, .22f, .035f);
        private static readonly Color Vapour = new(.13f, .14f, .15f, .9f);
        private const float KickTime = .22f;
        private const float HeatTime = .49f;

        private Transform modelRoot, muzzle, currentAnchor;
        private MeshRenderer housing;
        private MaterialPropertyBlock gauge;
        private float fireStarted = -10f;
        private bool firstPerson, currentAiming, hidden, hot, recovering, attached, released;

        public Transform Muzzle => muzzle;
        public bool IsHidden => hidden;
        public bool IsFiring => Time.time - fireStarted < KickTime;
        public Transform CurrentAnchor => currentAnchor;

        /// <summary>Creates the prop under an optional shoulder/hand anchor.</summary>
        public static CampusRocketLauncherModel Create(Transform parent = null, bool firstPerson = false)
        {
            var root = new GameObject("Campus Fiction Rocket Launcher");
            var model = root.AddComponent<CampusRocketLauncherModel>();
            model.Build(firstPerson);
            if (parent != null) model.Pose(parent, false);
            return model;
        }

        private void Build(bool viewModel)
        {
            firstPerson = viewModel;
            modelRoot = new GameObject("Launcher · jade housing").transform;
            modelRoot.SetParent(transform, false);
            modelRoot.localScale = Vector3.one * (firstPerson ? 1.18f : 1.08f);
            var filter = modelRoot.gameObject.AddComponent<MeshFilter>();
            housing = modelRoot.gameObject.AddComponent<MeshRenderer>();
            RocketFXLauncherMesh.Attach(filter, firstPerson, housing);
            attached = true;
            housing.shadowCastingMode = firstPerson ? ShadowCastingMode.Off : ShadowCastingMode.On;
            gauge = new MaterialPropertyBlock();

            muzzle = new GameObject("Rocket Muzzle Socket").transform;
            muzzle.SetParent(modelRoot, false);
            muzzle.localPosition = Vector3.forward * RocketFXLauncherMesh.Lip;
        }

        /// <summary>Use the player root for the shoulder version, or the camera for the view model.</summary>
        public void Pose(Transform anchor, bool aiming, float recoil = 0f)
        {
            if (!anchor || !modelRoot || released) return;
            currentAnchor = anchor;
            currentAiming = aiming;
            if (transform.parent != anchor) transform.SetParent(anchor, false);

            float t = Mathf.Clamp01((Time.time - fireStarted) / KickTime);
            float kick = Mathf.Max(Mathf.Clamp01(recoil), 1f - Mathf.SmoothStep(0f, 1f, t));
            Vector3 seat, tilt;
            if (firstPerson)
            {
                // Keep the top of the flared lip below the reticle, including at the narrower aim FOV.
                seat = aiming ? new(.104f, -.15f, .094f) : new(.136f, -.183f, .066f);
                tilt = aiming ? new(-.4f, -3.4f, -.5f) : new(-1.5f, -5.2f, -3.5f);
            }
            else
            {
                seat = aiming ? new(.24f, 1.17f, .4f) : new(.34f, 1.12f, .14f);
                tilt = aiming ? new(-1f, 0f, 0f) : new(-4f, -7f, 5f);
            }
            seat.z -= (firstPerson ? .034f : .086f) * kick;
            tilt.x -= (firstPerson ? .72f : 5.6f) * kick;
            tilt.z += 2.1f * kick * Mathf.Sin(t * 7.4f);
            transform.SetLocalPositionAndRotation(seat, Quaternion.Euler(tilt));
        }

        /// <summary>Kick, local gauge response and a detached world-space flash. Does not fire a projectile.</summary>
        public void Fire()
        {
            if (hidden || !muzzle || released) return;
            fireStarted = Time.time;
            hot = recovering = true;
            float rearDistance = firstPerson ? 0f : Vector3.Distance(muzzle.position,
                modelRoot.TransformPoint(Vector3.forward * RocketFXLauncherMesh.Vent));
            CampusRocketVfx.PlayLaunch(muzzle.position, muzzle.forward, Exhaust, Vapour, rearDistance);
            Heat(1f);
        }

        private void Update()
        {
            if (!hot || hidden || released) return;
            if (recovering)
            {
                Pose(currentAnchor, currentAiming);
                recovering = IsFiring;
            }
            float age = (Time.time - fireStarted) / HeatTime;
            hot = age < 1f;
            Heat(1f - Mathf.SmoothStep(0f, 1f, age));
        }

        private void Heat(float amount)
        {
            if (!housing || !housing.enabled) return;
            if (amount <= 0f)
            {
                housing.SetPropertyBlock(null, RocketFXLauncherMesh.GaugeIndex);
                return;
            }
            Color tint = Color.Lerp(RocketFXLauncherMesh.Ready, new Color(1f, .32f, .045f), amount);
            gauge.SetColor(BaseColor, tint);
            gauge.SetColor(Emission, tint.linear * (.85f + 2.65f * amount));
            housing.SetPropertyBlock(gauge, RocketFXLauncherMesh.GaugeIndex);
        }

        public void Hide(bool value)
        {
            if (hidden == value || released) return;
            hidden = value;
            if (hidden && hot)
            {
                Heat(0f);
                hot = recovering = false;
            }
            if (modelRoot) modelRoot.gameObject.SetActive(!value);
        }

        public void Release()
        {
            if (!this || released) return;
            Hide(true);
            released = true;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            // Covers both explicit Release and destruction of the owning player or camera.
            if (attached) RocketFXLauncherMesh.Detach();
            attached = false;
        }
    }
}
