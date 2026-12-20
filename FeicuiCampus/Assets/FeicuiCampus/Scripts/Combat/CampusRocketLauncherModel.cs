using UnityEngine;

namespace FeicuiCampus.Combat
{
    /// <summary>
    /// Runtime-only shoulder prop for the fictional rocket launcher. It is intentionally a
    /// stylised game object assembled from primitives, so no external model package is needed.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusRocketLauncherModel : MonoBehaviour
    {
        private Transform modelRoot;
        private Transform muzzle;
        private Renderer[] renderers;
        private Light muzzleLight;
        private ParticleSystem muzzleFlash;
        private Material bodyMaterial;
        private Material accentMaterial;
        private Material muzzleMaterial;
        private Transform currentAnchor;
        private bool hidden;
        private float fireStarted = -10f;
        private float recoilUntil = -10f;
        private bool currentAiming;

        public Transform Muzzle => muzzle;
        public bool IsHidden => hidden;
        public bool IsFiring => Time.time < recoilUntil;
        public Transform CurrentAnchor => currentAnchor;

        /// <summary>Creates the prop under an optional shoulder/hand anchor.</summary>
        public static CampusRocketLauncherModel Create(Transform parent = null, bool firstPerson = false)
        {
            GameObject root = new GameObject("Campus Fiction Rocket Launcher");
            root.hideFlags = HideFlags.DontSave;
            CampusRocketLauncherModel model = root.AddComponent<CampusRocketLauncherModel>();
            model.Build(firstPerson);
            if (parent != null) model.Pose(parent, false, 0f);
            return model;
        }

        /// <summary>
        /// Attaches and poses the launcher. The anchor can be a shoulder, chest, hand, or a
        /// first-person camera rig socket supplied by the existing controller.
        /// </summary>
        public void Pose(Transform anchor, bool aiming, float recoil = 0f)
        {
            if (anchor == null || modelRoot == null) return;
            currentAnchor = anchor;
            currentAiming = aiming;
            if (transform.parent != anchor) transform.SetParent(anchor, false);

            float kick = Mathf.Clamp01(Mathf.Max(recoil, Time.time < recoilUntil ?
                1f - (Time.time - fireStarted) / .2f : 0f));
            bool shoulderMount = !firstPersonScale;
            Vector3 carriedPosition = shoulderMount ? new Vector3(.34f, 1.12f, .14f) :
                new Vector3(.14f, -.12f, .06f);
            Vector3 aimedPosition = shoulderMount ? new Vector3(.24f, 1.17f, .40f) :
                new Vector3(.03f, -.035f, .15f);
            transform.localPosition = Vector3.Lerp(carriedPosition, aimedPosition, aiming ? 1f : 0f);
            transform.localPosition -= Vector3.forward * (.095f * kick);

            Quaternion carriedRotation = shoulderMount ? Quaternion.Euler(-4f, -7f, 5f) :
                Quaternion.Euler(-8f, -12f, 10f);
            Quaternion aimedRotation = shoulderMount ? Quaternion.Euler(-1f, 0f, 0f) :
                Quaternion.Euler(-1f, 0f, 0f);
            transform.localRotation = Quaternion.Slerp(carriedRotation, aimedRotation, aiming ? 1f : 0f) *
                Quaternion.Euler(-8f * kick, 0f, 2.5f * Mathf.Sin(Time.time * 22f) * kick);
            modelRoot.localScale = firstPersonScale ? firstPersonScaleValue : Vector3.one * 1.08f;
        }

        /// <summary>Starts the prop's recoil, muzzle flash, light pulse and heat glow.</summary>
        public void Fire()
        {
            if (hidden || modelRoot == null) return;
            fireStarted = Time.time;
            recoilUntil = Time.time + .22f;
            if (muzzleFlash != null)
            {
                muzzleFlash.Clear(true);
                muzzleFlash.Play(false);
            }
            if (muzzleLight != null)
            {
                muzzleLight.enabled = true;
                muzzleLight.intensity = 5.5f;
            }
            if (accentMaterial != null && accentMaterial.HasProperty("_BaseColor"))
                accentMaterial.SetColor("_BaseColor", new Color(1f, .22f, .04f, 1f));
        }

        /// <summary>Shows or hides every visible part while keeping the component reusable.</summary>
        public void Hide(bool value)
        {
            hidden = value;
            if (modelRoot != null) modelRoot.gameObject.SetActive(!value);
            if (muzzleLight != null) muzzleLight.enabled = !value && Time.time < recoilUntil;
        }

        /// <summary>Destroys this runtime-only prop and its generated materials.</summary>
        public void Release()
        {
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (accentMaterial != null) Destroy(accentMaterial);
            if (muzzleMaterial != null) Destroy(muzzleMaterial);
            if (gameObject != null) Destroy(gameObject);
        }

        private Vector3 firstPersonScaleValue = Vector3.one;
        private bool firstPersonScale;

        private void Build(bool firstPerson)
        {
            firstPersonScale = firstPerson;
            firstPersonScaleValue = firstPerson ? new Vector3(1.18f, 1.18f, 1.18f) : Vector3.one;
            modelRoot = new GameObject("Launcher Prop Geometry").transform;
            modelRoot.SetParent(transform, false);
            bodyMaterial = MakeLitMaterial("Launcher Graphite", new Color(.035f, .05f, .065f, 1f), .68f, .3f);
            accentMaterial = MakeLitMaterial("Launcher Energy Trim", new Color(.07f, .44f, .62f, 1f), .22f, .72f);

            AddPart(PrimitiveType.Cylinder, "Main Energy Tube", new Vector3(0f, 0f, .18f),
                new Vector3(.12f, .62f, .12f), Quaternion.Euler(90f, 0f, 0f), bodyMaterial);
            AddPart(PrimitiveType.Cylinder, "Cooling Ring", new Vector3(0f, 0f, -.13f),
                new Vector3(.16f, .035f, .16f), Quaternion.Euler(90f, 0f, 0f), accentMaterial);
            AddPart(PrimitiveType.Cube, "Shoulder Brace", new Vector3(0f, -.105f, -.28f),
                new Vector3(.2f, .16f, .3f), Quaternion.identity, bodyMaterial);
            AddPart(PrimitiveType.Cube, "Forward Sight", new Vector3(0f, .12f, .08f),
                new Vector3(.035f, .1f, .18f), Quaternion.identity, accentMaterial);
            AddPart(PrimitiveType.Cube, "Grip", new Vector3(0f, -.12f, .05f),
                new Vector3(.075f, .24f, .095f), Quaternion.Euler(-15f, 0f, 0f), bodyMaterial);
            AddPart(PrimitiveType.Cube, "Left Stabilizer", new Vector3(-.13f, 0f, -.23f),
                new Vector3(.12f, .025f, .2f), Quaternion.Euler(0f, -18f, 0f), accentMaterial);
            AddPart(PrimitiveType.Cube, "Right Stabilizer", new Vector3(.13f, 0f, -.23f),
                new Vector3(.12f, .025f, .2f), Quaternion.Euler(0f, 18f, 0f), accentMaterial);

            GameObject muzzleObject = new GameObject("Rocket Muzzle Socket");
            muzzle = muzzleObject.transform;
            muzzle.SetParent(modelRoot, false);
            muzzle.localPosition = Vector3.forward * .86f;
            muzzle.localRotation = Quaternion.identity;

            muzzleFlash = BuildMuzzleParticles(muzzle);
            muzzleLight = muzzleObject.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1f, .25f, .06f);
            muzzleLight.range = 2.8f;
            muzzleLight.shadows = LightShadows.None;
            muzzleLight.enabled = false;

            renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void Update()
        {
            if (muzzleLight == null) return;
            if (Time.time >= recoilUntil)
            {
                muzzleLight.enabled = false;
                if (accentMaterial != null && accentMaterial.HasProperty("_BaseColor"))
                    accentMaterial.SetColor("_BaseColor", new Color(.07f, .44f, .62f, 1f));
                return;
            }
            float t = Mathf.Clamp01((Time.time - fireStarted) / .22f);
            muzzleLight.intensity = Mathf.Lerp(5.5f, 0f, t);
            Pose(currentAnchor, currentAiming, 1f - t);
        }

        private Transform AddPart(PrimitiveType primitive, string name, Vector3 localPosition,
            Vector3 localScale, Quaternion localRotation, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(modelRoot, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = localRotation;
            part.transform.localScale = localScale;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return part.transform;
        }

        private ParticleSystem BuildMuzzleParticles(Transform parent)
        {
            GameObject root = new GameObject("Muzzle Flash");
            root.transform.SetParent(parent, false);
            ParticleSystem system = root.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = .09f;
            main.startSpeed = 3.2f;
            main.startSize = .11f;
            main.startColor = new Color(1f, .35f, .08f, 1f);
            main.maxParticles = 12;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = .015f;
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            muzzleMaterial = MakeLitMaterial("Launcher Flash", new Color(1f, .3f, .05f, 1f), 0f, 1f);
            renderer.material = muzzleMaterial;
            return system;
        }

        private static Material MakeLitMaterial(string name, Color color, float metallic, float smoothness)
        {
            Material template = Resources.Load<Material>("FeicuiLit");
            Material material = template != null && template.shader != null
                ? new Material(template)
                : CreateLitShaderFallback();
            if (material == null)
            {
                Debug.LogWarning("Rocket launcher material could not find a supported shader: " + name);
                return null;
            }
            material.name = name;
            material.hideFlags = HideFlags.DontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static Material CreateLitShaderFallback()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ??
                Shader.Find("Standard") ?? Shader.Find("Unlit/Color") ??
                Shader.Find("Hidden/InternalErrorShader");
            return shader != null ? new Material(shader) : null;
        }
    }
}


