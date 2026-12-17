#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering.Universal;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Collections;
namespace FeicuiCampus
{
    // Copy to Scripts/ for a local Play Mode acceptance run, then remove. Never part of a build.
    [DefaultExecutionOrder(201)]
    public sealed class SurveyCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var game=FindAnyObjectByType<CampusGame>(); if(game)game.gameObject.AddComponent<SurveyCheck>(); }
        readonly List<string> results = new();
        Camera view;
        Vector3 eye,aim;
        bool framing;
        readonly string folder=Path.GetFullPath("../Previews/Survey/Unity");
        const string log="Logs/Survey/PlayMode.txt";
        void Say(string msg){results.Add(msg);File.WriteAllLines(log,results);}
        void LateUpdate(){ if(framing) view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim-eye)); }
        static bool FixedObstacle(Collider c) => !(c is CharacterController) && !c.attachedRigidbody && !c.isTrigger;
        static string Obstacles(Vector3 a, Vector3 b, float radius) => string.Join(" ",Physics.OverlapCapsule(a,b,radius).Where(FixedObstacle).Select(c=>c.name).Distinct());
        IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            var game=GetComponent<CampusGame>();view=Camera.main;
            Say($"{Application.version} {SystemInfo.graphicsDeviceName} {game.BuildingCount} walk-in buildings {game.NpcCount} NPCs");
            var first=Time.frameCount;
            for(int i=0;i<45;i++)yield return null;
            Physics.SyncTransforms();
            Say($"frames {first} -> {Time.frameCount} spawn={game.Player.transform.position} height={game.Player.transform.position.y} camera={view.transform.position}");
            var inside=game.transform.Find("Feicui Campus · exterior");
            var renderers=inside.GetComponentsInChildren<MeshRenderer>(true);
            Say($"{renderers.Length} renderers, {renderers.Count(r=>r.sharedMaterials.Any(m=>!m||m.shader.name.Contains("Error")))} invalid materials");
            foreach(var r in renderers.Where(r=>r.name.Contains("CampusTerrain")||r.name.Contains("CampusWaterline")||r.name=="Shell"&&r.bounds.size.x>100f)) Say($"{r.name} {r.bounds}");
            foreach(float x in new[]{150.7f,192.3f,162f,181f}){
                var hits=Physics.BoxCastAll(new Vector3(x,1.3f,607),new Vector3(x>155&&x<188?1.2f:.37f,.92f,.12f),Vector3.back,Quaternion.identity,38f).Where(h=>FixedObstacle(h.collider));
                Say($"gate x={x}: "+string.Join(",",hits.Select(h=>h.collider.name)));
            }
            int pass=0;
            foreach(var b in CampusLayout.Buildings){
                var p=b.Entrance;
                var blocking=Obstacles(p+Vector3.up*.42f,p+Vector3.up*1.45f,.3f);
                bool land=Physics.Raycast(p+Vector3.up*.45f,Vector3.down,out var hit,1.6f);
                if(!land||blocking!="")Say($"door problem {b.Id} {p} {blocking} land={land}");else pass++;
            }
            Say($"door checks {pass}/{CampusLayout.Buildings.Length}");
            var hulls=inside.GetComponentsInChildren<MeshCollider>(true).Where(c=>c.name.EndsWith("_Collision")).ToArray();
            Say($"college hulls {hulls.Count(c=>c.sharedMesh && c.sharedMesh.isReadable && c.bounds.size.y>1)}/{hulls.Length}");
            int clearCourts=0;
            foreach (var hall in CampusLayout.Buildings.Where(t=>t.Kind==CampusBuildingKind.Residence)) {
                var mid=hall.Position+Vector3.forward*(hall.CourtSpan*.5f)+Vector3.up*1.1f;
                var west=hall.CourtLinkX>0;
                var way=(west?Vector3.left:Vector3.right)*(hall.Width*.5f+2);
                var hits=Physics.SphereCastAll(mid,.36f,way.normalized,way.magnitude).Where(h=>FixedObstacle(h.collider));
                if(hits.Any()) Say($"courtyard obstacle {hall.Id}: "+string.Join(" ",hits.Select(h=>h.collider.name)));
                else clearCourts++;
            }
            Say($"courtyard paths {clearCourts}/13");
            void Bridge(Vector2 a,Vector2 b){int count=0;float max=-20;for(int k=0;k<=32;k++){
                Vector3 at=CampusSitePlan.World(Vector2.Lerp(a,b,k/32f));
                if(Physics.Raycast(at+Vector3.up*4,Vector3.down,out var h,4.12f)&&h.point.y>-.11f){count++;max=Mathf.Max(max,h.point.y);}}
                Say($"crossing {a} {b}: {count}/33 deck max {max}");}
            Bridge(new Vector2(-72,-4.8f),new Vector2(-12,-4.8f));foreach(var span in CampusPrecincts.Decks)Bridge(span.start,span.end);
            var issues=new HashSet<string>();int n=0,wet=0;
            foreach(var route in CampusSitePlan.Routes.Where(r=>r.Paved))for(int i=1;i<route.Points.Length;i++){
                var a=route.Points[i-1];var b=route.Points[i];int steps=Mathf.CeilToInt((a-b).magnitude/2);
                for(int k=0;k<steps;k++){
                    var p=CampusSitePlan.World(Vector2.Lerp(a,b,(float)k/steps));n++;
                    if(CampusLayout.LakeDistance(p)<2)wet++;
                    string s=Obstacles(p+Vector3.up*1.13f,p+Vector3.up*1.30f,1.04f);if(s!=""){var signature=$"{s} @ {Mathf.Round(p.x/5)*5},{Mathf.Round(p.z/5)*5}";issues.Add(signature);}
                }}
            Say($"lane checks {n} wet={wet} issues {issues.Count}: "+string.Join(" | ",issues.Take(30)));
            Say("swans: "+ string.Join(",",FindObjectsByType<Transform>().Where(t=>t.name.ToLower().Contains("black swan")).Select(t=>t.name).Take(10)));
            var cam=Camera.main;
            var target=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);target.Create();
            cam.targetTexture=target;cam.aspect=16f/9; cam.fieldOfView=52;
            var pixels=new Texture2D(1600,900,TextureFormat.RGB24,false);
            IEnumerator Shot(string name, Vector3 pos, Vector3 center, float fov=51){
                eye=pos;aim=center;framing=true;cam.fieldOfView=fov;cam.GetUniversalAdditionalCameraData().resetHistory=true;
                for(int i=0;i<16;i++)yield return null;
                cam.Render();var pre=RenderTexture.active;RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1600,900),0,0);pixels.Apply();RenderTexture.active=pre;
                File.WriteAllBytes(Path.Combine(folder,name+".jpg"),pixels.EncodeToJPG(95));Say("photo "+name);
            }
            yield return Shot("NorthGate",new Vector3(173,3.6f,612),new Vector3(171,2.35f,574),48);
            yield return Shot("Lake",new Vector3(57,77,190),new Vector3(-74,11,-79),54);
            yield return Shot("Science",new Vector3(177,19,51),new Vector3(165,24,209),47);
            yield return Shot("Library",new Vector3(9,8,-60),new Vector3(-135,18,-141),47);
            yield return Shot("Classrooms",new Vector3(174,2.8f,-10),new Vector3(204,5,-6),58);
            yield return Shot("SouthBank",new Vector3(13,3.6f,-225),new Vector3(-91,16,-117),49);
            yield return Shot("Stadium",new Vector3(352,45,376),new Vector3(306,3,498),54);
            yield return Shot("Design",new Vector3(-123,14,57),new Vector3(-219,11,74),48);
            yield return Shot("Amphitheatre",new Vector3(-30,11,179),new Vector3(-18,5,249),51);
            yield return Shot("Axis",new Vector3(174,109,-182),new Vector3(169,0,54),61);
            yield return Shot("Egret",new Vector3(-21,2.5f,35),new Vector3(-44,1,-5),46);
            yield return Shot("Plaza",new Vector3(-40,30,319),new Vector3(-15,7,240),49);
            yield return Shot("NorthApproach",new Vector3(151,2.2f,599),new Vector3(163,2.1f,579),58);
            yield return Shot("Lakeside",new Vector3(-22,2.5f,230),new Vector3(-58,8,-10),45);
            yield return Shot("Residences",new Vector3(-309,89,146),new Vector3(-155,12,379),57);
            yield return Shot("Courtyard",new Vector3(27,3.7f,525),new Vector3(-16,9,526),67);
            yield return Shot("DongfengAerial",new Vector3(-16,50,321),new Vector3(-21,2,239),49);
            framing=false;cam.targetTexture=null;target.Release();Destroy(target);Destroy(pixels);
            // Exercise the character controller and the ordinary scene's doorway logic.
            var cc=game.Player.GetComponent<CharacterController>();
            int walked=0;
            foreach(var spec in CampusLayout.Buildings){
                string name=spec.Id;
                var start=spec.Entrance+spec.Outward*7.7f; start.y=.14f;
                game.Player.Warp(start,Quaternion.LookRotation(-spec.Outward));
                yield return null;yield return null;
                float peak=0;
                for(int i=0;i<65 && game.CurrentInterior=="";i++){
                    cc.Move(-spec.Outward*.185f+Vector3.down*.06f);
                    peak=Mathf.Max(peak,game.Player.transform.position.y);yield return null;}
                string which=game.CurrentInterior;
                for(int i=0;i<18 && game.CurrentInterior!="";i++){
                    cc.Move(Vector3.back*.15f+Vector3.down*.06f);yield return null;}
                if(which==spec.Name && game.CurrentInterior.Length==0) walked++;
                Say($"walk {name} entered={which==spec.Name} returned={game.CurrentInterior.Length==0} peak={peak} end={game.Player.transform.position}");
            }
            Say($"walk round trips {walked}/{CampusLayout.Buildings.Length}");
            var car=FindObjectsByType<CampusVehicle>().First(v=>v.HasOpeningDoors);
            Vector3 before=car.transform.position;
            game.Player.Warp(before+new Vector3(1.65f,.12f,0),Quaternion.LookRotation(Vector3.left));
            yield return null;yield return null;
            bool boarded=game.Player.TryToggleVehicle() && game.Player.IsDriving;
            float maxSpeed=0;
            if(boarded){
                for(int k=0;k<410 && car.transform.position.z>552;k++){
                    car.SetPedals(Vector2.up,false);maxSpeed=Mathf.Max(maxSpeed,car.SpeedKph);yield return null;}
                for(int k=0;k<150 && car.SpeedKph>1.0f;k++) {car.SetPedals(Vector2.zero,true);yield return null;}
            }
            Say($"drive boarded={boarded} start={before} stop={car.transform.position} speed={maxSpeed:F1} exit={boarded&&game.Player.TryToggleVehicle()}");
            Say("Done");
        }
    }
}
#endif
