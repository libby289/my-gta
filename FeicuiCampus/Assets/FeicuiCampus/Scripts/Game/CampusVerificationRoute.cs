using System;
using System.Collections;
using FeicuiCampus.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;

namespace FeicuiCampus
{
    // Standalone player only, explicitly opted into with both -feicui-verify and
    // -feicui-route. All input stays on an in-process Unity device. No save changes.
    [DefaultExecutionOrder(1500)]
    internal sealed class CampusVerificationRoute : MonoBehaviour
    {
        // Draw after the player, vegetation, reflections and lighting have updated.
        // Disabling the camera would suppress the instanced vegetation submissions.
        private Camera manual;
        private void LateUpdate()
        {
            if (manual) manual.Render();
        }

        internal static IEnumerator Run(CampusPlayer player, Transform outside, CampusDestructionManager damage)
        {
            var camera = player.ViewCamera;
            var route = camera.gameObject.AddComponent<CampusVerificationRoute>();
            var target = new RenderTexture(1920, 1080, 24) { name = "Feicui route · Full HD" };
            target.Create();
            camera.targetTexture = target;
            int renders = 0;
            void Rendered(ScriptableRenderContext _, Camera view)
            {
                if (view == camera && view.targetTexture == target) renders++;
            }
            RenderPipelineManager.endCameraRendering += Rendered;
            var capture = Array.IndexOf(Environment.GetCommandLineArgs(), "-feicui-shots") >= 0;
            void Save(string label)
            {
                if (!capture) return;
                var priorTarget = RenderTexture.active;
                RenderTexture.active = target;
                var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                RenderTexture.active = priorTarget;
                string path = System.IO.Path.Combine(Application.temporaryCachePath, $"route-{label}-{Guid.NewGuid():N}.jpg");
                System.IO.File.WriteAllBytes(path, frame.EncodeToJPG(96));
                UnityEngine.Object.Destroy(frame);
                Debug.Log($"Route photo {label} | {path}");
            }
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var prior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.EnableDevice(keyboard);
            player.VerificationKeys = keyboard;
            void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            bool ok = true;
            var samples = new float[2048];
            IEnumerator Sample(string label, float seconds)
            {
                double start = Time.realtimeSinceStartupAsDouble, last = start;
                int n = 0, late = 0, initial = renders;
                float peak = 0, when = 0;
                do
                {
                    yield return null;
                    double now = Time.realtimeSinceStartupAsDouble;
                    float ms = (float)((now - last) * 1000);
                    samples[n++] = ms;
                    if (ms > 33.34f) late++;
                    if (ms > peak) { peak = ms; when = (float)(now - start); }
                    last = now;
                } while (last - start < seconds && n < samples.Length);
                Array.Sort(samples, 0, n);
                int rendered = renders - initial;
                ok &= rendered == n && last - start >= seconds;
                Debug.Log($"Route {label} | frames={n} rendered={rendered} mean={(last-start)*1000/n:F2} p95={samples[(n-1)*95/100]:F2} " +
                    $"worst={peak:F2} ms at {when:F2}s late={late} speed={player.SpeedKph:F1} fp={player.FirstPerson}");
                Save(label);
            }

            try
            {
                // Hidden standalone windows may suspend automatic rendering, even with a target texture.
                yield return new WaitForSecondsRealtime(.5f);
                if (renders == 0)
                {
                    route.manual = camera;
                    for (int i = 0; i < 8; i++) yield return null;
                }
                Debug.Log($"Route camera {target.width}x{target.height} | automatic={!route.manual} active={camera.isActiveAndEnabled} renders={renders}");
                if (!camera.isActiveAndEnabled || renders == 0) yield break;
                yield return Sample("spawn", 2.5f);
                Vector3 origin = player.transform.position;
                Press(Key.W, Key.LeftShift);
                yield return Sample("run", 3);
                Press();
                float distance = Vector3.Distance(origin, player.transform.position);
                Debug.Log($"Route distance={distance:F2}");
                ok &= distance > 5;
                Transform car = outside.Find("VELA GT");
                player.Warp(car.TransformPoint(new Vector3(-1.52f, .1f, -.17f)), car.rotation);
                yield return new WaitForSecondsRealtime(.3f);
                if (!player.TryToggleVehicle() || !player.IsDriving) yield break;
                Press(Key.W);
                yield return Sample("drive", 4);
                player.TogglePerspective();
                yield return Sample("driver-view", 2);
                ok &= player.FirstPerson && player.SpeedKph > 20;
                Press();
                player.TogglePerspective();

                var building = CampusLayout.Building("welcome");
                var structure = damage.FindById(building.Id);
                Vector3 aim = building.Entrance + 4 * Vector3.up;
                Vector3 from = aim + 12 * building.Outward;
                player.Warp(new Vector3(from.x, .1f, from.z), Quaternion.LookRotation(-building.Outward));
                yield return new WaitForSecondsRealtime(.5f);
                var settings = new CampusRocketProjectile.LaunchSettings { Speed = 72, DirectDamage = 150, SplashDamage = 105 };
                for (int i = 1; i <= 3; ++i)
                {
                    CampusRocketProjectile.Launch(player.gameObject, from, -building.Outward, settings);
                    yield return Sample("impact-" + i, i == 3 ? 4 : 1.5f);
                    Debug.Log($"Route health {structure.CurrentHealth}");
                }
                ok &= structure.CurrentHealth <= 0;
                damage.ResetAll();
                ok &= structure.CurrentHealth > 0;
                var jet = player.Fighter;
                player.Warp(jet.ExitPoint.position + .08f * Vector3.up, Quaternion.LookRotation(-jet.transform.right));
                yield return new WaitForSecondsRealtime(.4f);
                if (!player.TryToggleVehicle() || !player.IsFlying) yield break;
                Press(Key.W, Key.Space);
                yield return Sample("lift", 1);
                Press(Key.W, Key.LeftShift);
                yield return Sample("boost", 1);
                var mount = jet.BombHardpoint;
                Press(Key.W, Key.LeftShift, Key.B);
                player.TogglePerspective();
                yield return Sample("cockpit", 1.5f);
                Debug.Log($"Route flight={player.IsFlying} boost={jet.Boosting} retracted={!jet.GearDown} released={mount != jet.BombHardpoint}");
                ok &= player.IsFlying && player.FirstPerson && jet.Boosting && !jet.GearDown && mount != jet.BombHardpoint;
                Debug.Log($"Route complete | passed={ok}");
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= Rendered;
                route.manual = null;
                Destroy(route);
                camera.targetTexture = null;
                target.Release();
                UnityEngine.Object.Destroy(target);
                player.VerificationKeys = null;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.backgroundBehavior = prior;
                Application.Quit();
            }
        }
    }
}
