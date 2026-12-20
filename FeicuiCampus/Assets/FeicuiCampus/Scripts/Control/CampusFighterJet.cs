using System;
using UnityEngine;
using FeicuiCampus.Combat;

namespace FeicuiCampus
{
    /// <summary>
    /// 纯游戏内的虚构战斗机载具。所有外观、飞行与弹药效果均为程序化生成，
    /// 仅用于 FeicuiCampus 游戏玩法，不描述现实武器、制造或攻击方法。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampusFighterJet : MonoBehaviour
    {
        [Serializable]
        public struct InputState
        {
            [Range(-1f, 1f)] public float Throttle;
            [Range(-1f, 1f)] public float Pitch;
            [Range(-1f, 1f)] public float Roll;
            [Range(-1f, 1f)] public float Yaw;
            public bool AirBrake;
            public bool Boost;
        }

        private const float MaxSpeed = 185f;
        private const float BoostSpeed = 235f;
        private const float StallSpeed = 24f;
        private const float DefaultMass = 6200f;
        private const float BombCooldown = .62f;
        private const int MaxJetLights = 6;

        private Rigidbody body;
        private Transform visualRoot;
        private Transform seat;
        private Transform exitPoint;
        private Transform bombHardpoint;
        private Transform canopy;
        private ParticleSystem leftAfterburner;
        private ParticleSystem rightAfterburner;
        private Light[] jetLights;
        private Material bodyMaterial;
        private Material canopyMaterial;
        private Material glowMaterial;
        private InputState input;
        private GameObject pilot;
        private Transform pilotOriginalParent;
        private Vector3 pilotOriginalPosition;
        private Quaternion pilotOriginalRotation;
        private bool pilotControllerWasEnabled;
        private bool pilotRigidbodyWasKinematic;
        private float bombReadyAt;
        private float currentSpeed;
        private float trimPitch;
        private float trimRoll;

        public static CampusFighterJet Create(Transform parent, Vector3 position, Quaternion rotation,
            Color accent = default, string displayName = "Feicui Falcon")
        {
            if (accent == default) accent = new Color(.16f, .52f, .98f, 1f);
            var host = new GameObject(string.IsNullOrWhiteSpace(displayName) ? "Feicui Falcon" : displayName.Trim());
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(position, rotation);
            var jet = host.AddComponent<CampusFighterJet>();
            jet.Initialize(accent);
            return jet;
        }

        public bool IsOccupied => pilot != null;
        public GameObject Pilot => pilot;
        public Transform Seat => seat;
        public Transform ExitPoint => exitPoint;
        public Transform BombHardpoint => bombHardpoint;
        public float SpeedMps => currentSpeed;
        public float SpeedKph => currentSpeed * 3.6f;
        public float MaxSpeedKph => Boosting ? BoostSpeed * 3.6f : MaxSpeed * 3.6f;
        public bool Boosting => input.Boost && input.Throttle > .05f;

        private void Initialize(Color accent)
        {
            body = gameObject.AddComponent<Rigidbody>();
            body.mass = DefaultMass;
            body.useGravity = false;
            body.linearDamping = .06f;
            body.angularDamping = 1.8f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = 2.7f;
            body.centerOfMass = new Vector3(0f, -.15f, -.35f);

            var hull = gameObject.AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, .08f, 0f);
            hull.size = new Vector3(2.5f, 1.25f, 6.6f);

            visualRoot = new GameObject("Procedural Fighter Visual").transform;
            visualRoot.SetParent(transform, false);
            bodyMaterial = MakeLit("Fighter Ceramic Titanium", Color.Lerp(accent, Color.white, .2f), .75f, .32f);
            canopyMaterial = MakeGlass("Fighter Canopy", new Color(.06f, .16f, .27f, .78f));
            glowMaterial = MakeEmission("Afterburner Glow", new Color(1f, .24f, .035f, 1f), 18f);

            BuildFuselage();
            BuildWings(accent);
            BuildTail(accent);
            BuildCanopy();
            BuildEngineNozzles();
            BuildLandingDetails();

            seat = NewAnchor("Pilot Seat", new Vector3(0f, .72f, .18f), Quaternion.identity);
            exitPoint = NewAnchor("Pilot Exit", new Vector3(-1.45f, .2f, -.35f), Quaternion.Euler(0f, -90f, 0f));
            bombHardpoint = NewAnchor("Bomb Hardpoint", new Vector3(0f, -.42f, -.15f), Quaternion.identity);
            bombHardpoint.gameObject.SetActive(false);

            leftAfterburner = MakeAfterburner("Left Afterburner", new Vector3(-.58f, .12f, -2.92f));
            rightAfterburner = MakeAfterburner("Right Afterburner", new Vector3(.58f, .12f, -2.92f));
            jetLights = MakeNavigationLights();
            SetInput(default);
        }

        public bool Enter(GameObject player)
        {
            if (player == null || IsOccupied) return false;
            pilot = player;
            pilotOriginalParent = player.transform.parent;
            pilotOriginalPosition = player.transform.position;
            pilotOriginalRotation = player.transform.rotation;
            var controller = player.GetComponent<CharacterController>();
            if (controller != null)
            {
                pilotControllerWasEnabled = controller.enabled;
                controller.enabled = false;
            }
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                pilotRigidbodyWasKinematic = rb.isKinematic;
                rb.isKinematic = true;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            player.transform.SetParent(seat, false);
            player.transform.localPosition = Vector3.zero;
            player.transform.localRotation = Quaternion.identity;
            return true;
        }

        public GameObject Exit()
        {
            if (pilot == null) return null;
            GameObject leaving = pilot;
            Transform target = exitPoint != null ? exitPoint : transform;
            leaving.transform.SetParent(pilotOriginalParent, true);
            leaving.transform.SetPositionAndRotation(target.position, target.rotation);
            var controller = leaving.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = pilotControllerWasEnabled;
            var rb = leaving.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = pilotRigidbodyWasKinematic;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            pilot = null;
            pilotOriginalParent = null;
            SetInput(default);
            return leaving;
        }

        public void Pose(Vector3 position, Quaternion rotation, float speedMps = 0f)
        {
            body.position = position;
            body.rotation = rotation;
            currentSpeed = Mathf.Clamp(speedMps, 0f, BoostSpeed);
            body.linearVelocity = transform.forward * currentSpeed;
        }

        public void Pose(Transform anchor, float speedMps = 0f)
        {
            if (anchor == null) return;
            Pose(anchor.position, anchor.rotation, speedMps);
        }

        public void SetInput(InputState state)
        {
            state.Throttle = Mathf.Clamp(state.Throttle, -1f, 1f);
            state.Pitch = Mathf.Clamp(state.Pitch, -1f, 1f);
            state.Roll = Mathf.Clamp(state.Roll, -1f, 1f);
            state.Yaw = Mathf.Clamp(state.Yaw, -1f, 1f);
            input = state;
        }

        public void SetInput(float throttle, float pitch, float roll, float yaw, bool boost = false, bool airBrake = false)
        {
            SetInput(new InputState
            {
                Throttle = throttle,
                Pitch = pitch,
                Roll = roll,
                Yaw = yaw,
                Boost = boost,
                AirBrake = airBrake
            });
        }

        public CampusBombProjectile DropBomb(CampusBombProjectile.LaunchSettings settings = null,
            CampusBombProjectile.ImpactHandler callback = null)
        {
            if (Time.time < bombReadyAt || bombHardpoint == null) return null;
            bombReadyAt = Time.time + BombCooldown;
            var launch = settings != null ? settings.Clone() : new CampusBombProjectile.LaunchSettings();
            launch.UseGravity = true;
            launch.InitialVelocity += body.linearVelocity;
            return CampusBombProjectile.Launch(gameObject, bombHardpoint.position, transform.forward, launch, callback);
        }

        public CampusBombProjectile ReleaseBomb(CampusBombProjectile.LaunchSettings settings = null,
            CampusBombProjectile.ImpactHandler callback = null) => DropBomb(settings, callback);

        private void FixedUpdate()
        {
            if (body == null) return;
            float dt = Time.fixedDeltaTime;
            float limit = Boosting ? BoostSpeed : MaxSpeed;
            float throttle = Mathf.Clamp01(input.Throttle);
            float desired = throttle > .02f ? Mathf.Lerp(StallSpeed, limit, throttle) : 0f;
            currentSpeed = Mathf.MoveTowards(currentSpeed, desired, (Boosting ? 72f : 48f) * dt);
            if (input.AirBrake) currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, 110f * dt);

            float air = Mathf.Clamp01(currentSpeed / MaxSpeed);
            float pitchTorque = input.Pitch * Mathf.Lerp(2.8f, 12f, air);
            float rollTorque = input.Roll * Mathf.Lerp(3.4f, 15f, air);
            float yawTorque = input.Yaw * Mathf.Lerp(1.2f, 7f, air);
            body.AddRelativeTorque(new Vector3(-pitchTorque, yawTorque, -rollTorque), ForceMode.Acceleration);
            body.AddForce(transform.forward * ((currentSpeed - body.linearVelocity.magnitude) * 8.5f), ForceMode.Acceleration);
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, limit);

            trimPitch = Mathf.Lerp(trimPitch, input.Pitch, dt * 8f);
            trimRoll = Mathf.Lerp(trimRoll, input.Roll, dt * 8f);
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            float normalized = Mathf.Clamp01(currentSpeed / BoostSpeed);
            SetAfterburner(leftAfterburner, normalized, Boosting);
            SetAfterburner(rightAfterburner, normalized, Boosting);
            if (canopy != null) canopy.localRotation = Quaternion.Euler(-2f - trimPitch * 5f, 0f, 0f);
            if (jetLights != null)
            {
                for (int i = 0; i < jetLights.Length; i++)
                    if (jetLights[i] != null) jetLights[i].intensity = 3f + normalized * 7f;
            }
        }

        private void BuildFuselage()
        {
            MakePart("Fuselage Core", PrimitiveType.Capsule, new Vector3(0f, 0f, 0f), new Vector3(1.02f, 3.15f, 1.02f), Quaternion.Euler(90f, 0f, 0f), bodyMaterial);
            MakePart("Nose Cone", PrimitiveType.Sphere, new Vector3(0f, .05f, 2.9f), new Vector3(.78f, .58f, 1.55f), Quaternion.identity, bodyMaterial);
            MakePart("Spine", PrimitiveType.Cube, new Vector3(0f, .42f, -.1f), new Vector3(.68f, .28f, 3.5f), Quaternion.identity, bodyMaterial);
            MakePart("Belly Armour", PrimitiveType.Cube, new Vector3(0f, -.38f, -.25f), new Vector3(1.18f, .18f, 3.45f), Quaternion.identity, bodyMaterial);
        }

        private void BuildWings(Color accent)
        {
            var wingMat = MakeLit("Wing Edge", Color.Lerp(accent, Color.black, .35f), .9f, .24f);
            MakePart("Left Delta Wing", PrimitiveType.Cube, new Vector3(-1.12f, -.02f, .05f), new Vector3(2.55f, .13f, 2.38f), Quaternion.Euler(0f, -18f, -3f), wingMat);
            MakePart("Right Delta Wing", PrimitiveType.Cube, new Vector3(1.12f, -.02f, .05f), new Vector3(2.55f, .13f, 2.38f), Quaternion.Euler(0f, 18f, 3f), wingMat);
            MakePart("Left Wingtip", PrimitiveType.Cube, new Vector3(-2.16f, .02f, .55f), new Vector3(.12f, .22f, 1.25f), Quaternion.Euler(0f, -12f, 0f), glowMaterial);
            MakePart("Right Wingtip", PrimitiveType.Cube, new Vector3(2.16f, .02f, .55f), new Vector3(.12f, .22f, 1.25f), Quaternion.Euler(0f, 12f, 0f), glowMaterial);
        }

        private void BuildTail(Color accent)
        {
            var tailMat = MakeLit("Tail Composite", Color.Lerp(accent, Color.black, .5f), .78f, .2f);
            MakePart("Left Tail Fin", PrimitiveType.Cube, new Vector3(-.55f, .62f, -2.1f), new Vector3(.12f, 1.2f, .85f), Quaternion.Euler(0f, -18f, -15f), tailMat);
            MakePart("Right Tail Fin", PrimitiveType.Cube, new Vector3(.55f, .62f, -2.1f), new Vector3(.12f, 1.2f, .85f), Quaternion.Euler(0f, 18f, 15f), tailMat);
            MakePart("Left Canard", PrimitiveType.Cube, new Vector3(-.86f, .08f, 1.35f), new Vector3(1.08f, .08f, .42f), Quaternion.Euler(0f, -15f, -2f), tailMat);
            MakePart("Right Canard", PrimitiveType.Cube, new Vector3(.86f, .08f, 1.35f), new Vector3(1.08f, .08f, .42f), Quaternion.Euler(0f, 15f, 2f), tailMat);
        }

        private void BuildCanopy()
        {
            canopy = MakePart("Canopy", PrimitiveType.Sphere, new Vector3(0f, .68f, .48f), new Vector3(.84f, .46f, 1.5f), Quaternion.identity, canopyMaterial).transform;
            var glassGlow = MakePart("Canopy HUD", PrimitiveType.Cube, new Vector3(0f, .73f, .82f), new Vector3(.38f, .025f, .55f), Quaternion.Euler(20f, 0f, 0f), glowMaterial);
            glassGlow.transform.localScale = new Vector3(.38f, .025f, .55f);
        }

        private void BuildEngineNozzles()
        {
            var nozzleMat = MakeLit("Engine Nozzle", new Color(.08f, .1f, .13f, 1f), .95f, .16f);
            MakePart("Left Nozzle", PrimitiveType.Cylinder, new Vector3(-.58f, .08f, -2.8f), new Vector3(.46f, .22f, .46f), Quaternion.Euler(90f, 0f, 0f), nozzleMat);
            MakePart("Right Nozzle", PrimitiveType.Cylinder, new Vector3(.58f, .08f, -2.8f), new Vector3(.46f, .22f, .46f), Quaternion.Euler(90f, 0f, 0f), nozzleMat);
        }

        private void BuildLandingDetails()
        {
            var dark = MakeLit("Landing Gear", new Color(.025f, .03f, .04f, 1f), .9f, .18f);
            MakePart("Gear Door L", PrimitiveType.Cube, new Vector3(-.52f, -.49f, .15f), new Vector3(.6f, .025f, .95f), Quaternion.identity, dark);
            MakePart("Gear Door R", PrimitiveType.Cube, new Vector3(.52f, -.49f, .15f), new Vector3(.6f, .025f, .95f), Quaternion.identity, dark);
        }

        private ParticleSystem MakeAfterburner(string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = .18f;
            main.startSpeed = 12f;
            main.startSize = new ParticleSystem.MinMaxCurve(.16f, .42f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .28f, .04f, .9f), new Color(.2f, .66f, 1f, .8f));
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = .08f;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = MakeEmission(name + " Material", new Color(1f, .32f, .06f, 1f), 12f);
            return ps;
        }

        private static void SetAfterburner(ParticleSystem ps, float normalized, bool boosting)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = boosting ? Mathf.Lerp(30f, 150f, normalized) : Mathf.Lerp(2f, 25f, normalized);
            var main = ps.main;
            main.startSpeed = boosting ? Mathf.Lerp(9f, 23f, normalized) : Mathf.Lerp(4f, 10f, normalized);
        }

        private Light[] MakeNavigationLights()
        {
            int count = Mathf.Min(MaxJetLights, 4);
            var lights = new Light[count];
            lights[0] = MakePointLight("Nav Red", new Vector3(-2.18f, .08f, .55f), new Color(1f, .05f, .03f, 1f));
            lights[1] = MakePointLight("Nav Green", new Vector3(2.18f, .08f, .55f), new Color(.05f, 1f, .12f, 1f));
            lights[2] = MakePointLight("Tail White L", new Vector3(-.58f, .15f, -3f), Color.white);
            lights[3] = MakePointLight("Tail White R", new Vector3(.58f, .15f, -3f), Color.white);
            return lights;
        }

        private Light MakePointLight(string name, Vector3 localPosition, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 8f;
            light.intensity = 5f;
            light.shadows = LightShadows.None;
            return light;
        }

        private Transform NewAnchor(string name, Vector3 localPosition, Quaternion localRotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            return go.transform;
        }

        private GameObject MakePart(string name, PrimitiveType primitive, Vector3 localPosition, Vector3 localScale,
            Quaternion localRotation, Material material)
        {
            var part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            part.transform.SetParent(visualRoot, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = localRotation;
            part.transform.localScale = localScale;
            var collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = part.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return part;
        }

        private static Material MakeLit(string name, Color color, float metallic, float smoothness)
        {
            // The serialized Resources material keeps the URP shader in Windows players.
            Material template = Resources.Load<Material>("FeicuiLit");
            var material = template != null && template.shader != null
                ? new Material(template)
                : CreateLitShaderFallback();
            if (material == null)
            {
                Debug.LogWarning("Fighter jet material could not find a supported shader: " + name);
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

        private static Material MakeGlass(string name, Color color)
        {
            var material = MakeLit(name, color, .1f, .9f);
            if (material == null) return null;
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 0f);
            material.renderQueue = 3000;
            return material;
        }

        private static Material MakeEmission(string name, Color color, float intensity)
        {
            var material = MakeLit(name, color, .15f, .65f);
            if (material == null) return null;
            Color hdr = color * intensity;
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", hdr);
            }
            return material;
        }

        private void OnDisable()
        {
            if (pilot != null) Exit();
            SetInput(default);
        }
    }
}
