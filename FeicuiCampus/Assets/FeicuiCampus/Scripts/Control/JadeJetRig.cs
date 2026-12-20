using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FeicuiCampus
{
    // The imported model and all of its coordinate-system quirks stop here. Gameplay,
    // the seated character and the exhaust all use metre-scale, +Z-forward sockets.
    internal sealed class JadeJetRig
    {
        internal Transform Seat, Eye, Board, BombL, BombR, NozzleL, NozzleR;
        internal bool GearDown => gear.activeSelf;

        private GameObject gear;
        private Transform modelFrame;
        private SphereCollider[] wheels;
        private Light landingLight;
        private Elevator left, right;
        private readonly Dictionary<string, Material> finishes = new Dictionary<string, Material>();

        internal bool Bind(Transform jet, Color paint)
        {
            var prefab = Resources.Load<GameObject>("JadeJet/JadeJet");
            Shader shader = Resources.Load<Shader>("JadeJetPBR");
            if (!prefab || !shader)
            {
                Debug.LogError("JadeJet: missing Resources/JadeJet/JadeJet or Resources/JadeJetPBR.", jet);
                return false;
            }

            var frame = new GameObject("JadeJet · metres").transform;
            frame.SetParent(jet, false);
            modelFrame = frame;
            Transform model = Object.Instantiate(prefab, frame, false).transform;
            var nodes = model.GetComponentsInChildren<Transform>(true);
            Transform Marker(string name)
            {
                foreach (Transform node in nodes)
                    if (node.name == name) return node;
                throw new InvalidOperationException("Missing FBX marker: " + name);
            }

            try
            {
                Seat = Marker("JetSeat");
                Eye = Marker("JetEye");
                Board = Marker("JetBoard");
                BombL = Marker("JetBombL");
                BombR = Marker("JetBombR");
                NozzleL = Marker("JetNozzleL");
                NozzleR = Marker("JetNozzleR");
                Transform navL = Marker("JetNavL"), navR = Marker("JetNavR"), nose = Marker("JetNose");
                gear = Marker("GearRoot").gameObject;
                Align(frame, model, nose, navL, navR);
                left = new Elevator(Marker("ElevatorL"), jet);
                right = new Elevator(Marker("ElevatorR"), jet);

                // FBX empties may inherit 100x scale, reflected axes or a -90 degree rotation.
                // Keep their authored positions but never pass that basis on to a pilot or VFX.
                void Socket(Transform node)
                {
                    Vector3 local = jet.InverseTransformPoint(node.position);
                    node.SetParent(jet, false);
                    node.SetLocalPositionAndRotation(local, Quaternion.identity);
                    node.localScale = Vector3.one;
                }
                Socket(Seat); Socket(Eye); Socket(Board); Socket(nose);
                Socket(BombL); Socket(BombR); Socket(NozzleL); Socket(NozzleR);
                Socket(navL); Socket(navR);
                Board.localRotation = Quaternion.Euler(0f, Mathf.Sign(Board.localPosition.x) * 90f, 0f);

                BindMaterials(model, shader, paint);
                BuildColliders(jet.gameObject, nose.localPosition, navL.localPosition, navR.localPosition);
                Navigation(navL, new Color(1f, .04f, .015f));
                Navigation(navR, new Color(.02f, 1f, .22f));
                landingLight = new GameObject("Nose gear · taxi").AddComponent<Light>();
                landingLight.transform.SetParent(jet, false);
                landingLight.transform.SetLocalPositionAndRotation(new Vector3(0, -.347f, 1.92f), Quaternion.Euler(6f, 0, 0));
                landingLight.type = LightType.Spot;
                landingLight.shadows = LightShadows.None;
                landingLight.color = new Color(.8f, .94f, 1f);
                landingLight.range = 18f;
                landingLight.spotAngle = 52f;
                landingLight.intensity = 8f;
                SetGear(true, false);
                return true;
            }
            catch (InvalidOperationException e)
            {
                Debug.LogError("JadeJet: " + e.Message, jet);
                return false;
            }
        }

        private void Align(Transform frame, Transform model, Transform nose, Transform navL, Transform navR)
        {
            // FBX axis conversions are signed permutations. Snap out the slight nose droop
            // rather than pitching the aircraft or leaving the nose wheel off the apron.
            Vector3 Local(Transform node) => frame.InverseTransformPoint(node.position);
            Vector3 Axis(Vector3 v)
            {
                v.Normalize();
                return new Vector3(Mathf.Round(v.x), Mathf.Round(v.y), Mathf.Round(v.z));
            }
            Vector3 forward = Axis(Local(nose) - .5f * (Local(NozzleL) + Local(NozzleR)));
            Vector3 right = Axis(Local(navR) - Local(navL));
            Vector3 up = Vector3.Cross(forward, right);
            if (up.sqrMagnitude != 1f) throw new InvalidOperationException("Invalid nose or wing markers.");
            bool mirrored = Vector3.Dot(up, Local(Eye) - Local(Seat)) < 0f;
            Quaternion correction = Quaternion.Inverse(Quaternion.LookRotation(forward, mirrored ? -up : up));
            float scale = 3.9f / Vector3.Dot(Local(nose), forward);
            float span = (Local(navR) - Local(navL)).magnitude * scale;
            if (!float.IsFinite(span) || span < 5f || span > 5.5f)
                throw new InvalidOperationException("Check JetNose, JetNavL/R and the export origin.");
            model.SetLocalPositionAndRotation(correction * model.localPosition, correction * model.localRotation);
            frame.localScale = new Vector3(mirrored ? -scale : scale, scale, scale);
        }

        // Pivot origins are authored at the hinges. Deriving their local rotation axes
        // from up/forward also works when the importer reflected the transverse axis.
        private readonly struct Elevator
        {
            private readonly Transform surface;
            private readonly Quaternion neutral;
            private readonly Vector3 axis;

            internal Elevator(Transform node, Transform jet)
            {
                surface = node;
                neutral = node.localRotation;
                axis = Vector3.Cross(node.InverseTransformVector(jet.up), node.InverseTransformVector(jet.forward)).normalized;
            }

            internal void Deflect(float angle) => surface.localRotation = neutral * Quaternion.AngleAxis(angle, axis);
        }

        internal void SetElevators(float pitch, float roll)
        {
            left.Deflect(11f * pitch - 6f * roll);
            right.Deflect(11f * pitch + 6f * roll);
        }

        // Cosmetic roll of the model around the aircraft's forward axis. The physics body,
        // sockets and colliders stay level; the FBX frame tilts and returns on release.
        internal void SetBank(float degrees)
        {
            if (modelFrame) modelFrame.localRotation = Quaternion.AngleAxis(degrees, Vector3.forward);
        }

        private void BindMaterials(Transform model, Shader shader, Color paint)
        {
            Material Finish(string slot, Color tint, float metallic, float smoothness, float glow = 0f)
            {
                var mat = new Material(shader) { name = slot, hideFlags = HideFlags.DontSave };
                finishes.Add(slot, mat);
                mat.SetColor("_BaseColor", tint);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                if (glow > 0f) mat.SetColor("_EmissionColor", tint.linear * glow);
                return mat;
            }
            Material hull = Finish("JetPaint", paint, 1f, 1f);
            Material alloy = Finish("JetSilver", new Color32(203, 215, 221, 255), 1.33f, .94f);
            Material trim = Finish("JetDark", new Color32(30, 48, 64, 255), .88f, .88f);
            Finish("JetSeatMat", new Color32(75, 89, 97, 255), .06f, .40f);
            Finish("JetTire", new Color32(16, 25, 35, 255), .07f, .35f);
            Finish("JetAmber", new Color32(255, 155, 49, 255), .22f, .77f, 1.2f);
            Finish("JetCyan", new Color32(65, 231, 245, 255), .24f, .81f, 2.4f);
            Finish("JetRed", new Color32(255, 39, 54, 255), .22f, .81f, 3.6f);
            Finish("JetGreen", new Color32(21, 255, 157, 255), .22f, .81f, 3.6f);
            Material glass = Finish("JetGlass", new Color32(57, 107, 129, 65), .25f, .96f);

            Texture2D Map(string name)
            {
                var map = Resources.Load<Texture2D>("JadeJet/Textures/" + name);
                if (!map) throw new InvalidOperationException("Missing texture: " + name);
                return map;
            }
            // Five shared GPU textures, not a separate 4K material set per submesh.
            void Skin(string property, string name)
            {
                Texture2D map = Map(name);
                hull.SetTexture(property, map);
                alloy.SetTexture(property, map);
                trim.SetTexture(property, map);
            }
            Skin("_BaseMap", "Albedo");
            Skin("_MetallicGlossMap", "MetallicSmoothness");
            Skin("_BumpMap", "Normal");
            Skin("_OcclusionMap", "AO");
            Skin("_WearMap", "Wear");
            foreach (var metal in new[] { hull, alloy, trim })
            {
                metal.SetFloat("_Finish", 1f);
                metal.SetTextureScale("_BaseMap", Vector2.one * 3f); // 12 m UV0 atlas, 4 m repeat.
            }
            glass.SetFloat("_Finish", 2f);
            glass.SetTexture("_GlassMap", Map("Glass")); // Standalone 0..1 canopy UV.
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.renderQueue = (int)RenderQueue.Transparent;
            glass.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_Cull", (int)CullMode.Off);
            glass.SetInt("_ZWrite", 0);
            glass.SetShaderPassEnabled("ShadowCaster", false);
            glass.SetShaderPassEnabled("DepthOnly", false);
            glass.SetShaderPassEnabled("DepthNormalsOnly", false);
            glass.SetShaderPassEnabled("MotionVectors", false);

            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string name = slots[i] ? slots[i].name : "<null>";
                    if (!finishes.TryGetValue(name, out slots[i]))
                        throw new InvalidOperationException("Unexpected material " + name + " on " + renderer.name);
                }
                renderer.sharedMaterials = slots;
            }
        }

        private void BuildColliders(GameObject jet, Vector3 nose, Vector3 left, Vector3 right)
        {
            // A compound body keeps the apron beside the cockpit and the wing cutouts open.
            void Box(Vector3 center, Vector3 size)
            {
                var box = jet.AddComponent<BoxCollider>();
                box.center = center;
                box.size = size;
            }
            Box(new Vector3(0, .06f, -.94f), new Vector3(1.92f, .81f, 4.18f));
            Box(new Vector3(0, .52f, Eye.localPosition.z), new Vector3(.74f, .73f, 1.6f));
            var radome = jet.AddComponent<CapsuleCollider>();
            radome.direction = 2;
            radome.center = (nose + Vector3.forward * .86f) * .5f;
            radome.height = nose.z - .86f;
            radome.radius = .31f;
            Box((left + right) * .5f, new Vector3(right.x - left.x, .17f, 1.28f));
            Box(new Vector3(0, .045f, -3.22f), new Vector3(3.55f, .19f, 1.3f));
            for (int side = -1; side <= 1; side += 2)
                Box(new Vector3(.9f * side, .8f, -2.78f), new Vector3(.24f, 1.2f, .93f));

            SphereCollider Wheel(float x, float z, float radius)
            {
                var wheel = jet.AddComponent<SphereCollider>();
                wheel.radius = radius;
                wheel.center = new Vector3(x, radius - .67f, z);
                return wheel;
            }
            wheels = new[] { Wheel(-.962f, -.795f, .156f), Wheel(.962f, -.795f, .156f), Wheel(0, 1.892f, .11f) };
        }

        private static void Navigation(Transform tip, Color color)
        {
            Light light = tip.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.range = 2.4f;
            light.color = color;
            light.intensity = .65f;
        }

        internal void SetGear(bool down, bool piloted)
        {
            if (gear.activeSelf != down) gear.SetActive(down);
            foreach (var wheel in wheels) wheel.enabled = down;
            landingLight.enabled = down && piloted;
        }

        internal void Release()
        {
            foreach (Material mat in finishes.Values) if (mat) Object.Destroy(mat);
            finishes.Clear();
        }
    }
}
