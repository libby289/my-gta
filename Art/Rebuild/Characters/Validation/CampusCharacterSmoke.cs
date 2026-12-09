using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace FeicuiCampus.Editor
{
    // Copy into a disposable project's Editor folder, then run Begin in a persistent
    // batch process with graphics enabled. The smoke test never saves the scene.
    [InitializeOnLoad]
    internal static class CampusCharacterSmoke
    {
        private const string Active = "FeicuiCampus.CharacterSmoke.Active";
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static double deadline;
        private static int runtimeErrors;

        static CampusCharacterSmoke()
        {
            if (SessionState.GetBool(Active, false)) Schedule();
        }

        public static void Begin()
        {
            try
            {
                ValidateImports();
                EditorSceneManager.OpenScene(CampusProjectSetup.ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(Active, true);
                Schedule();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception e) { Finish(e); }
        }

        private static void Schedule()
        {
            deadline = EditorApplication.timeSinceStartup + 150;
            EditorApplication.update -= WaitForScene;
            EditorApplication.update += WaitForScene;
            Application.logMessageReceived -= CountErrors;
            Application.logMessageReceived += CountErrors;
        }

        private static void CountErrors(string message, string stack, LogType type)
        {
            if (stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup", StringComparison.Ordinal)) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) runtimeErrors++;
        }

        private static void WaitForScene()
        {
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Finish(new Exception("Play Mode did not start within the validation window."));
                return;
            }
            if (!EditorApplication.isPlaying || Time.frameCount < 10) return;
            EditorApplication.update -= WaitForScene;
            try
            {
                InspectLiveScene();
                Require(runtimeErrors == 0, $"Unity logged {runtimeErrors} runtime errors");
                Finish(null);
            }
            catch (Exception e) { Finish(e); }
        }

        private static void ValidateImports()
        {
            foreach (string design in new[]{ "Courier", "Studio", "Field", "Track" })
            {
                GameObject prefab = Resources.Load<GameObject>("Rebuild/Characters/" + design);
                Require(prefab, $"Resources.Load {design}");
                var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Require(skins.Length == 4, $"{design} has four mesh renderers");
                foreach (var skin in skins)
                {
                    Mesh mesh = skin.sharedMesh;
                    Require(skin.bones.Length == 14 && skin.bones.All(t => t), $"{design}/{skin.name} bone array");
                    Require(mesh.HasVertexAttribute(VertexAttribute.Color) && mesh.HasVertexAttribute(VertexAttribute.TexCoord0),
                        $"{design}/{skin.name} vertex channels");
                    Require(skin.sharedMaterials.Length == 1 && skin.sharedMaterial.shader.name == "FeicuiCampus/Rebuild/Character Surface",
                        $"{design}/{skin.name} material remap");
                }
                long hi = skins.Where(s => !s.name.EndsWith("_LOD1")).Sum(s => (long)s.sharedMesh.GetIndexCount(0) / 3);
                long lo = skins.Where(s => s.name.EndsWith("_LOD1")).Sum(s => (long)s.sharedMesh.GetIndexCount(0) / 3);
                Require(hi > lo * 4 && lo < 16500 && hi < 110000, $"{design} render budgets");
                Debug.Log($"CHARACTER_IMPORT_OK {design} near={hi} far={lo}");
            }
            var material = Resources.Load<Material>("Rebuild/Characters/CharacterSurface");
            Require(material && material.shader.isSupported && !ShaderUtil.ShaderHasError(material.shader), "character shader compiles");
        }

        private static void InspectLiveScene()
        {
            var game = Object.FindAnyObjectByType<CampusGame>();
            Require(game && game.Player, "campus scene instantiated");
            var player = game.Player;
            player.Warp(CampusLayout.PlayerStart, CampusLayout.StartRotation);
            Physics.SyncTransforms();
            var character = Body(player.transform);
            var avatars = Object.FindObjectsByType<CampusNpc>();
            string[] variants = avatars.Select(n => Body(n.transform).transform.parent.name.Split(' ')[0]).Distinct().OrderBy(s => s).ToArray();
            Require(avatars.Length >= 25 && variants.SequenceEqual(new[] { "Field", "Studio", "Track" }), "NPC coverage");
            int baggage = 0;
            int bagless = 0;
            var colors = avatars.Select(n =>
            {
                var body = Body(n.transform);
                var bag = body.transform.parent.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x => x.name=="FC_Bag");
                if (bag.enabled) baggage++; else bagless++;
                var props = new MaterialPropertyBlock();
                body.GetPropertyBlock(props);
                return props.GetColor("_OutfitTint");
            }).Distinct().ToArray();
            Require(colors.Length >= 20 && baggage > 0 && bagless > 0, "NPC outfit tint and optional bag");
            Debug.Log($"CHARACTER_CAMPUS_OK npcs={avatars.Length} paints={colors.Length} withBag={baggage} withoutBag={bagless}");

            var leg = Bone(character,"FC_Thigh.R");
            var head = Bone(character,"FC_Head");
            Vector3 headOffset = player.transform.InverseTransformPoint(head.position);
            Require(headOffset.z > .012f && headOffset.y > 1.4f && headOffset.y < 1.51f, "player faces +Z and stays metres tall");
            Require(player.transform.InverseTransformPoint(leg.position).x < -.09f, "left gameplay pivot moves left side in Unity");
            var lods = character.transform.parent.GetComponent<LODGroup>().GetLODs();
            Require(lods.Length == 2 && lods[0].renderers.Contains(character), "automatic LOD wiring");
            CompareWalkAndJump(player, character);
            TestResidentActivity(avatars);
            Capture(player, avatars);
            TestBicycle(player, character);
            TestSwimming(player, character);
        }

        private static SkinnedMeshRenderer Body(Transform parent)
        {
            var renderers = parent.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            return renderers.Single(x => x.name == "FC_Body");
        }

        private static Transform Bone(SkinnedMeshRenderer mesh, string name) => mesh.bones.Single(b => b.name == name);

        private static void CompareWalkAndJump(CampusPlayer player, SkinnedMeshRenderer skin)
        {
            Vector3 start = player.transform.position;
            var heading = player.transform.rotation;
            var left = Bone(skin,"FC_Thigh.R");
            for (int i = 0; i < 12; i++) Invoke(player,"Walk",Vector2.zero,false,false,.016f);
            Quaternion before = left.rotation;
            for (int i = 0; i < 35; i++) Invoke(player,"Walk",Vector2.up,false,false,.016f);
            Require(Vector3.Distance(player.transform.position,start) > .60f, "walking moved the player");
            Require(Quaternion.Angle(left.rotation,before) > 4f, "walking moved a skinned leg");
            ValidateCpuSkin(skin,"walk");
            float floor = player.transform.position.y;
            Invoke(player,"Walk",Vector2.zero,false,true,.016f);
            for (int i = 0; i < 12; i++) Invoke(player,"Walk",Vector2.zero,false,false,.016f);
            Require(player.transform.position.y > floor+.22f, "jump moved the capsule and skinned rig");
            ValidateCpuSkin(skin,"jump");
            player.Warp(start,heading);
            for (int i=0;i<24;i++) Invoke(player,"Walk",Vector2.zero,false,false,.016f);
            Debug.Log("CHARACTER_POSE_OK walk jump");
        }

        private static void TestResidentActivity(CampusNpc[] residents)
        {
            var activity = typeof(CampusNpc).GetField("_activity",Instance);
            var sample = residents.First(n => n.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Phone"));
            var phone = sample.GetComponentsInChildren<Transform>(true).Single(t => t.name=="Phone");
            Set(sample,"_speed",0f);
            Set(sample,"_gait",0f);
            Set(sample,"_talkRemaining",0f);
            Set(sample,"_yieldRemaining",0f);
            activity.SetValue(sample,Enum.Parse(activity.FieldType,"Phone"));
            Invoke(sample,"Animate",.25f,Vector3.zero);
            Require(phone.gameObject.activeSelf && phone.parent.name == "Right elbow", "phone visibility and hand attachment");
            ValidateCpuSkin(Body(sample.transform),"NPC phone");
            Debug.Log("CHARACTER_POSE_OK NPC arm and activity prop");
        }

        private static void TestBicycle(CampusPlayer player, SkinnedMeshRenderer skin)
        {
            var bikes = Object.FindObjectsByType<MonoBehaviour>().Where(b => b.GetType().Name=="CampusBicycle");
            bool boarded = false;
            foreach (var bike in bikes)
            {
                if (!(bool)bike.GetType().GetProperty("Boardable",Instance).GetValue(bike)) continue;
                var seat = (Transform)bike.GetType().GetProperty("Seat",Instance).GetValue(bike);
                player.Warp(seat.position - Vector3.up*.84f + bike.transform.right*.94f,bike.transform.rotation);
                Physics.SyncTransforms();
                if (player.TryToggleVehicle() && player.IsCycling)
                {
                    boarded = true;
                    break;
                }
            }
            Require(boarded,"board existing bicycle through CampusPlayer");
            Invoke(player,"LateUpdate");
            Require(player.IsCycling && player.TrackedTransform!=player.transform && player.ViewCamera, "bike and camera APIs active");
            Require(Quaternion.Angle(Bone(skin,"FC_Thigh.R").parent.localRotation,Quaternion.identity) > 18f, "bicycle seated leg pose");
            ValidateCpuSkin(skin,"bicycle");
            Require(player.TryToggleVehicle() && !player.IsCycling, "unboard existing bicycle");
            Debug.Log("CHARACTER_POSE_OK bicycle mount seated pose camera dismount");
        }

        private static void TestSwimming(CampusPlayer player, SkinnedMeshRenderer skin)
        {
            var lake = CampusLayout.Lake;
            lake.y = CampusLayout.WaterHeight-.47f;
            player.Warp(lake,Quaternion.identity);
            Physics.SyncTransforms();
            Invoke(player,"Walk",Vector2.zero,false,false,.017f);
            Require(player.IsSwimming,"lake entered actual swim state");
            for(int i=0;i<31;i++) Invoke(player,"Swim",Vector2.up,false,.016f);
            Require(Quaternion.Angle(Bone(skin,"FC_Hips").parent.localRotation,Quaternion.identity)>20f,"swim pitched torso");
            ValidateCpuSkin(skin,"swim");
            Debug.Log("CHARACTER_POSE_OK swim");
        }

        private static void ValidateCpuSkin(SkinnedMeshRenderer renderer, string pose)
        {
            var mesh = new Mesh();
            renderer.BakeMesh(mesh);
            Bounds bounds = mesh.bounds;
            Require(mesh.vertexCount > 20000 && bounds.size.magnitude is > .85f and < 2.9f, $"valid posed skin {pose}");
            Object.Destroy(mesh);
        }

        private static void Capture(CampusPlayer player, CampusNpc[] residents)
        {
            string directory = Environment.GetEnvironmentVariable("FC_CHARACTER_CAPTURE");
            if (string.IsNullOrEmpty(directory)) return;
            Directory.CreateDirectory(directory);
            var camera = new GameObject("Character validation camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 31f;
            camera.nearClipPlane = .032f;
            camera.farClipPlane = 280f;
            var request = new UniversalRenderPipeline.SingleCameraRequest();
            var target = new RenderTexture(1000,1000,24,RenderTextureFormat.ARGB32);
            request.destination = target;
            CaptureOne(player.transform,1.41f,"Unity_Courier_At_North_Gate");
            var npc = residents.Where(n => Body(n.transform).transform.parent.name.StartsWith("Studio")).OrderBy(n =>
                Vector3.Distance(n.transform.position,player.transform.position)).First();
            CaptureOne(npc.transform,1.32f,"Unity_Studio_NPC");
            Object.Destroy(camera.gameObject);
            Object.Destroy(target);

            void CaptureOne(Transform actor,float focusHeight,string name)
            {
                camera.transform.position = actor.TransformPoint(new Vector3(.29f,focusHeight+.12f,1.55f));
                camera.transform.LookAt(actor.position+Vector3.up*focusHeight);
                RenderPipeline.SubmitRenderRequest(camera,request);
                var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                image.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(Path.Combine(directory,name+".png"), image.EncodeToPNG());
                Object.Destroy(image);
            }
        }

        private static object Invoke(object instance, string method, params object[] args) =>
            instance.GetType().GetMethod(method,Instance).Invoke(instance,args);

        private static void Set(object instance,string field,object value) =>
            instance.GetType().GetField(field,Instance).SetValue(instance,value);

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("Character smoke: " + label);
        }

        private static void Finish(Exception error)
        {
            SessionState.SetBool(Active,false);
            EditorApplication.update -= WaitForScene;
            if (error==null) Debug.Log("CHARACTER_SMOKE_PASS");
            else Debug.LogException(error);
            EditorApplication.isPlaying=false;
            EditorApplication.delayCall += () => EditorApplication.Exit(error==null ? 0 : 1);
        }
    }
}
