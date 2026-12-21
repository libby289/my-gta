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
            int DownedCivilians()
            {
                int down = 0;
                foreach (var h in FindObjectsByType<CampusCombatHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (h && h.Team == CampusCombatTeam.Civilian && h.IsDown) down++;
                return down;
            }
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
                var dj = player.Fighter;
                Debug.Log($"Route {label} | frames={n} rendered={rendered} mean={(last-start)*1000/n:F2} p95={samples[(n-1)*95/100]:F2} " +
                    $"worst={peak:F2} ms at {when:F2}s late={late} speed={player.SpeedKph:F1} fp={player.FirstPerson} " +
                    $"fly={player.IsFlying} grounded={(dj ? dj.Grounded.ToString() : "null")}");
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
                var weather = player.GetComponentInParent<CampusWeatherFeedback>();
                Debug.Log($"Route weather state={(weather ? CampusWeatherFeedback.StateName(weather.State) : "unknown")} | high={CampusRuntimeVisualQuality.High}");
                if (!camera.isActiveAndEnabled || renders == 0) yield break;
                yield return Sample("spawn", 2.5f);
                Vector3 origin = player.transform.position;
                Press(Key.W, Key.LeftShift);
                yield return Sample("run", 3);
                Press();
                float distance = Vector3.Distance(origin, player.transform.position);
                Debug.Log($"Route distance={distance:F2}");
                ok &= distance > 5;
                // Visual review stops (photos only when -feicui-shots is passed): the science
                // centre's west frontage and a straight-on view of the north gate name wall.
                var sciencePlan = CampusLayout.Building("science");
                Vector3 sciFrom = sciencePlan.Position + sciencePlan.Rotation *
                    new Vector3(0f, 0f, -(sciencePlan.Depth * .5f + 64f));
                Vector3 sciLook = sciencePlan.Position - sciFrom;
                sciLook.y = 0f;
                player.Warp(new Vector3(sciFrom.x, .1f, sciFrom.z), Quaternion.LookRotation(sciLook.normalized));
                yield return Sample("science-facade", 1.8f);
                Transform wallOwner = null;
                foreach (var node in outside.GetComponentsInChildren<Transform>(true))
                    if (node.name == "Gate_North_NameWall") { wallOwner = node; break; }
                if (wallOwner)
                {
                    var wallRenderer = wallOwner.GetComponentInChildren<Renderer>();
                    if (wallRenderer)
                    {
                        Bounds wallBounds = wallRenderer.bounds;
                        Vector3 wallFrom = new Vector3(wallBounds.center.x, .1f, wallBounds.max.z + 9f);
                        player.Warp(wallFrom, Quaternion.LookRotation(Vector3.back));
                        yield return Sample("name-wall", 1.6f);
                    }
                }
                Transform car = outside.Find("VELA GT");
                player.Warp(car.TransformPoint(new Vector3(-1.52f, .1f, -.17f)), car.rotation);
                yield return new WaitForSecondsRealtime(.3f);
                if (!player.TryToggleVehicle() || !player.IsDriving) yield break;
                Press(Key.W);
                yield return Sample("drive", 4);
                var velaVoices = car.GetComponents<AudioSource>();
                float velaPeak = 0f;
                int velaPlaying = 0;
                string velaLog = "";
                foreach (var voice in velaVoices)
                {
                    if (!voice.isPlaying) continue;
                    velaPlaying++;
                    velaPeak = Mathf.Max(velaPeak, voice.volume);
                    velaLog += $"{(voice.clip ? voice.clip.name : "?")}:{voice.volume:F2}@{voice.pitch:F2} ";
                }
                Debug.Log($"Route vela-audio playing={velaPlaying}/{velaVoices.Length} peak={velaPeak:F2} " +
                    $"speed={player.SpeedKph:F0} {velaLog}");
                ok &= velaPlaying >= 2 && velaPeak > .15f;
                player.TogglePerspective();
                yield return Sample("driver-view", 2);
                ok &= player.FirstPerson && player.SpeedKph > 20;
                Press();
                player.TogglePerspective();

                var settings = new CampusRocketProjectile.LaunchSettings { Speed = 72, DirectDamage = 150, SplashDamage = 105 };
                // Fire `shots` rockets straight at the facade point of the given cell (bay along
                // the long axis x tier along Y). The facade plane is the one through the door.
                IEnumerator FireCells(CampusBuilding plan, CampusDestructibleBuilding shell, int bay, int tier, int shots, string label)
                {
                    Vector2 span = shell.BaySpan(bay);
                    float sMid = (span.x + span.y) * .5f;
                    float y = shell.CellBounds(bay, tier).center.y;
                    Vector3 edge = shell.AlongX ? Vector3.right : Vector3.forward;
                    float entranceS = shell.AlongX ? plan.Entrance.x : plan.Entrance.z;
                    Vector3 target = plan.Entrance + edge * (sMid - entranceS);
                    target.y = y;
                    Vector3 stand = target + 12f * plan.Outward;
                    player.Warp(new Vector3(stand.x, .1f, stand.z), Quaternion.LookRotation(-plan.Outward));
                    yield return new WaitForSecondsRealtime(.4f);
                    if (Physics.Raycast(stand, -plan.Outward, out RaycastHit probe, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        var probeOwner = probe.collider.GetComponentInParent<CampusDestructibleObject>();
                        Debug.Log($"Route fire-probe {label} at={stand.ToString("F1")} -> {probe.collider.name} d={probe.distance:F1} " +
                            $"y={probe.point.y:F1} owner={(probeOwner ? probeOwner.objectId : "none")}");
                    }
                    else Debug.Log($"Route fire-probe {label} at={stand.ToString("F1")} -> no collider");
                    for (int shot = 0; shot < shots; ++shot)
                    {
                        CampusRocketProjectile.Launch(player.gameObject, stand, -plan.Outward, settings);
                        // Snapshot the burst itself (fireball, shock rings, smoke shell) before the
                        // later sample records the settled dust, chunks and scorch mark.
                        if (shot == shots - 1) yield return Sample("burst-" + label, .36f);
                        else yield return new WaitForSecondsRealtime(1.0f);
                    }
                    var cellLog = new System.Text.StringBuilder();
                    for (int t2 = 0; t2 < shell.TierCount; ++t2)
                    {
                        for (int b2 = 0; b2 < shell.BayCount; ++b2)
                            cellLog.Append($"{shell.CellHealth(b2, t2):F0}/({shell.CellMaxHealth(b2, t2):F0}){(shell.IsCellCollapsed(b2, t2) ? "x" : "")} ");
                        cellLog.Append("| ");
                    }
                    Debug.Log($"Route fire-cells {label} {cellLog}");
                    yield return Sample(label, 1.2f);
                }

                // 2D grid (bays x tiers), low building: welcome is two bays at ground level.
                // Two rockets on the left bay drop only that bay; the right bay keeps standing;
                // two more on the right bay finish the building, and ResetAll restores both.
                var building = CampusLayout.Building("welcome");
                var structure = damage.FindById(building.Id) as CampusDestructibleBuilding;
                if (structure == null) { Debug.LogError("Route grid: missing welcome shell"); ok = false; }
                else
                {
                    int bays = structure.BayCount, tiers = structure.TierCount;
                    Debug.Log($"Route welcome grid bays={bays} tiers={tiers} cells={structure.CellCount} cellMax={structure.CellMaxHealth(0, 0):F0}");
                    ok &= bays >= 2 && tiers >= 1;
                    yield return FireCells(building, structure, 0, 0, 2, "welcome-left");
                    int rightBay = bays - 1;
                    bool leftDown = structure.IsCellCollapsed(0, 0) && structure.ColumnStanding(0) == 0;
                    bool rightUp = !structure.IsCellCollapsed(rightBay, 0) && structure.ColumnStanding(rightBay) == tiers;
                    Debug.Log($"Route welcome-left leftDown={leftDown} rightUp={rightUp} health={structure.CurrentHealth:F0} " +
                        $"standing={structure.StandingCellCount}/{structure.CellCount} destroyed={structure.IsDestroyed}");
                    ok &= leftDown && rightUp && !structure.IsDestroyed;
                    yield return FireCells(building, structure, rightBay, 0, 2, "welcome-right");
                    Debug.Log($"Route welcome-right destroyed={structure.IsDestroyed} health={structure.CurrentHealth:F0}");
                    ok &= structure.IsDestroyed && structure.CurrentHealth <= 0f;
                    damage.ResetAll();
                    bool welcomeRestored = !structure.IsDestroyed && !structure.IsCellCollapsed(0, 0) &&
                        !structure.IsCellCollapsed(rightBay, 0) && structure.StandingCellCount == structure.CellCount &&
                        structure.CellHealth(0, 0) >= structure.CellMaxHealth(0, 0) - .01f;
                    Debug.Log($"Route welcome reset restored={welcomeRestored} standing={structure.StandingCellCount}/{structure.CellCount} health={structure.CurrentHealth:F0}");
                    ok &= welcomeRestored;
                }

                // Tall building: 1号教学楼 is 4 bays x 2 tiers. A top-tier hit on the left bay
                // drops only that cell; the base and every other bay stay untouched. A ground-tier
                // hit on the right bay brings down both of its tiers; other bays remain. ResetAll
                // restores the whole grid.
                var tower = CampusLayout.Building("teach-a");
                var shell = damage.FindById(tower.Id) as CampusDestructibleBuilding;
                if (shell == null) { Debug.LogError("Route grid: missing teach-a shell"); ok = false; }
                else
                {
                    int bays = shell.BayCount, tiers = shell.TierCount, cells = shell.CellCount;
                    Debug.Log($"Route teach-a grid bays={bays} tiers={tiers} alongX={shell.AlongX} cells={cells} cellMax={shell.CellMaxHealth(0, 0):F0}");
                    ok &= bays >= 3 && tiers >= 2;
                    yield return FireCells(tower, shell, 0, tiers - 1, 2, "teach-top-left");
                    bool topOnly = shell.IsCellCollapsed(0, tiers - 1) && !shell.IsCellCollapsed(0, 0) &&
                        shell.ColumnStanding(0) == tiers - 1;
                    bool othersFull = true;
                    for (int b = 1; b < bays; ++b)
                    {
                        if (shell.ColumnStanding(b) != tiers) othersFull = false;
                        for (int t = 0; t < tiers; ++t) if (shell.IsCellCollapsed(b, t)) othersFull = false;
                    }
                    bool baseIntact = shell.CellHealth(0, 0) >= shell.CellMaxHealth(0, 0) - .01f;
                    Debug.Log($"Route teach-top-left topOnly={topOnly} othersFull={othersFull} baseIntact={baseIntact} " +
                        $"standing={shell.StandingCellCount}/{cells} destroyed={shell.IsDestroyed}");
                    ok &= topOnly && othersFull && baseIntact && shell.StandingCellCount == cells - 1 && !shell.IsDestroyed;

                    // A gallery pier stands in front of the far-right base bay and swallows
                    // rockets, so test a right-side bay whose facade has a clear line of fire.
                    int lastBay = Mathf.Max(1, bays - 2);
                    for (int candidate = bays - 2; candidate >= 1; --candidate)
                    {
                        Vector2 cs = shell.BaySpan(candidate);
                        float cMid = (cs.x + cs.y) * .5f;
                        Vector3 cEdge = shell.AlongX ? Vector3.right : Vector3.forward;
                        float cDoor = shell.AlongX ? tower.Entrance.x : tower.Entrance.z;
                        Vector3 cTarget = tower.Entrance + cEdge * (cMid - cDoor);
                        cTarget.y = shell.CellBounds(candidate, 0).center.y;
                        Vector3 cFrom = cTarget + 12f * tower.Outward;
                        if (Physics.Raycast(cFrom, -tower.Outward, out RaycastHit lineHit, 16f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            var lineOwner = lineHit.collider.GetComponentInParent<CampusDestructibleObject>();
                            if (lineOwner == shell) { lastBay = candidate; break; }
                        }
                    }
                    int untouchedBay = lastBay == 1 ? Mathf.Min(2, bays - 1) : 1;
                    yield return FireCells(tower, shell, lastBay, 0, 2, "teach-base-right");
                    bool rightGone = shell.ColumnStanding(lastBay) == 0 && shell.IsCellCollapsed(lastBay, 0) &&
                        shell.IsCellCollapsed(lastBay, tiers - 1);
                    bool middleStanding = shell.ColumnStanding(untouchedBay) == tiers;
                    Debug.Log($"Route teach-base-right bay={lastBay} rightGone={rightGone} untouchedBay={untouchedBay} middleStanding={middleStanding} " +
                        $"standing={shell.StandingCellCount}/{cells} destroyed={shell.IsDestroyed}");
                    ok &= rightGone && middleStanding && shell.StandingCellCount == cells - 1 - tiers && !shell.IsDestroyed;

                    yield return FireCells(tower, shell, 0, 0, 2, "teach-base-left");
                    bool leftGone = shell.ColumnStanding(0) == 0 && shell.IsCellCollapsed(0, 0);
                    Debug.Log($"Route teach-base-left leftGone={leftGone} untouchedBay={untouchedBay}:{shell.ColumnStanding(untouchedBay)}/{tiers} " +
                        $"standing={shell.StandingCellCount}/{cells} destroyed={shell.IsDestroyed}");
                    ok &= leftGone && shell.ColumnStanding(untouchedBay) == tiers && shell.StandingCellCount == cells - tiers - 2 && !shell.IsDestroyed;

                    damage.ResetAll();
                    bool allBack = !shell.IsDestroyed && shell.StandingCellCount == cells &&
                        shell.CellHealth(0, 0) >= shell.CellMaxHealth(0, 0) - .01f;
                    for (int b = 0; b < bays && allBack; ++b)
                    {
                        if (shell.ColumnStanding(b) != tiers) allBack = false;
                        for (int t = 0; t < tiers && allBack; ++t)
                            if (shell.IsCellCollapsed(b, t) || shell.CellHealth(b, t) < shell.CellMaxHealth(b, t) - .01f) allBack = false;
                    }
                    Debug.Log($"Route teach reset allBack={allBack} standing={shell.StandingCellCount}/{cells} health={shell.CurrentHealth:F0}");
                    ok &= allBack;
                }

                // North Gate complex: east lodge, west lodge and the inscription wall are
                // independent owners. Two rockets on one lodge must not drop the other
                // lodge or the name wall; F8 restores the hit lodge.
                var lodgeE = damage.FindById("Gate_North_LodgeE");
                var lodgeW = damage.FindById("Gate_North_LodgeW");
                var nameWall = damage.FindById("Gate_North_NameWall");
                if (!lodgeE || !lodgeW || !nameWall)
                {
                    Debug.LogError($"Route north gate split missing: E={lodgeE != null} W={lodgeW != null} wall={nameWall != null}");
                    ok = false;
                }
                else
                {
                    Vector3 gateAim = lodgeE.transform.TransformPoint(new Vector3(-16f, 1.6f, 0f));
                    Vector3 gateFrom = gateAim + Vector3.back * 8f;
                    player.Warp(new Vector3(gateFrom.x, .1f, gateFrom.z), Quaternion.LookRotation(Vector3.forward));
                    yield return new WaitForSecondsRealtime(.4f);
                    for (int i = 0; i < 2; ++i)
                    {
                        CampusRocketProjectile.Launch(player.gameObject, gateFrom, Vector3.forward, settings);
                        yield return new WaitForSecondsRealtime(1.2f);
                    }
                    yield return Sample("gate-lodge", 1.5f);
                    Debug.Log($"Route north-gate lodgeE destroyed={lodgeE.IsDestroyed} lodgeW={lodgeW.IsDestroyed} nameWall={nameWall.IsDestroyed} " +
                        $"health E/W/wall={lodgeE.CurrentHealth:F0}/{lodgeW.CurrentHealth:F0}/{nameWall.CurrentHealth:F0}");
                    ok &= lodgeE.IsDestroyed && !lodgeW.IsDestroyed && !nameWall.IsDestroyed &&
                        lodgeW.CurrentHealth > 0f && nameWall.CurrentHealth > 0f;
                    damage.ResetAll();
                    ok &= !lodgeE.IsDestroyed && lodgeE.CurrentHealth > 0f;
                    Debug.Log($"Route north-gate reset lodgeE={lodgeE.CurrentHealth:F0} lodgeW={lodgeW.CurrentHealth:F0} wall={nameWall.CurrentHealth:F0}");
                }

                var jet = player.Fighter;
                player.Warp(jet.ExitPoint.position + .08f * Vector3.up, Quaternion.LookRotation(-jet.transform.right));
                yield return new WaitForSecondsRealtime(.4f);
                if (!player.TryToggleVehicle() || !player.IsFlying) yield break;
                // Ground: W accelerates like a car and D steers the nose before any lift.
                Press(Key.W);
                yield return Sample("taxi", 1.0f);
                float taxiYaw = jet.transform.eulerAngles.y, taxiSpeed = jet.SpeedKph;
                Press(Key.W, Key.D);
                yield return Sample("taxi-turn", .6f);
                float taxiTurn = Mathf.DeltaAngle(taxiYaw, jet.transform.eulerAngles.y);
                Debug.Log($"Route taxi grounded={jet.Grounded} speed={taxiSpeed:F1} turned={taxiTurn:F1}");
                ok &= jet.Grounded && taxiSpeed > 5f && taxiTurn > 4f;
                // Takeoff run: accelerate past rotation speed, then W + Space lifts off.
                Press(Key.W, Key.Space);
                yield return Sample("lift", 3.0f);
                Press(Key.W, Key.LeftShift);
                yield return Sample("boost", 1.2f);
                var jetVoices = jet.GetComponents<AudioSource>();
                float jetPeak = 0f;
                int jetPlaying = 0;
                string jetLog = "";
                foreach (var voice in jetVoices)
                {
                    if (!voice.isPlaying) continue;
                    jetPlaying++;
                    jetPeak = Mathf.Max(jetPeak, voice.volume);
                    jetLog += $"{(voice.clip ? voice.clip.name : "?")}:{voice.volume:F2}@{voice.pitch:F2} ";
                }
                Debug.Log($"Route jet-audio playing={jetPlaying}/{jetVoices.Length} peak={jetPeak:F2} boost={jet.Boosting} {jetLog}");
                ok &= jetPlaying >= 4 && jetPeak > .25f && CampusCombatAudio.JetTurbine != null;
                // Air: D turns the heading and banks the model; releasing D levels the wings.
                float airYaw = jet.transform.eulerAngles.y;
                Press(Key.W, Key.D);
                yield return Sample("bank-turn", 1.0f);
                float banked = jet.BankDegrees, airTurn = Mathf.DeltaAngle(airYaw, jet.transform.eulerAngles.y);
                Press(Key.W);
                yield return Sample("level", 1.0f);
                float leveled = jet.BankDegrees;
                // Air: S is the airbrake; Ctrl is a pure dive (no braking).
                float brakeStart = jet.SpeedKph;
                Press(Key.W, Key.S);
                yield return Sample("airbrake", .8f);
                float brakeEnd = jet.SpeedKph;
                Press(Key.W, Key.LeftCtrl);
                yield return Sample("dive", .8f);
                bool diving = jet.transform.forward.y < -.08f;
                Debug.Log($"Route air grounded={jet.Grounded} turn={airTurn:F1} bank={banked:F1} level={leveled:F1} " +
                    $"brake={brakeStart:F0}->{brakeEnd:F0} dive={diving} pitchY={jet.transform.forward.y:F2}");
                ok &= !jet.Grounded && airTurn > 8f && banked < -5f && Mathf.Abs(leveled) < 3f &&
                    brakeEnd < brakeStart - 10f && diving;
                // A sustained dive can bring the jet inside the 14 m gear-deploy threshold by the
                // time the cockpit sample runs, which would flip `retracted` false even though the
                // aircraft behaved correctly. Clamp to a safe altitude before that sample, exactly
                // as the hover test already does; this only repositions, it does not alter controls.
                Vector3 flightPad = jet.transform.position;
                flightPad.y = Mathf.Max(flightPad.y, 260f);
                jet.Pose(flightPad, jet.transform.rotation, jet.SpeedMps);
                yield return Sample("flight-pad", .3f);
                var mount = jet.BombHardpoint;
                Press(Key.W, Key.LeftShift, Key.B);
                player.TogglePerspective();
                yield return Sample("cockpit", 1.5f);
                Debug.Log($"Route flight={player.IsFlying} boost={jet.Boosting} retracted={!jet.GearDown} released={mount != jet.BombHardpoint}");
                ok &= player.IsFlying && player.FirstPerson && jet.Boosting && !jet.GearDown && mount != jet.BombHardpoint;

                // Keep the hover test comfortably above ground: the preceding dive can bring the
                // aircraft close to the deck, where a 4.5 s airbrake would legitimately touch down.
                Vector3 hoverPad = jet.transform.position;
                hoverPad.y = Mathf.Max(hoverPad.y, 260f);
                jet.Pose(hoverPad, jet.transform.rotation, jet.SpeedMps);
                yield return Sample("hover-pad", .3f);
                // S airbrake bleeds all speed to a hover; 0 m/s stays airborne without touching down.
                Press(Key.S);
                yield return Sample("hover-stop", 4.5f);
                float hoverSpeed = jet.SpeedKph;
                Press();
                yield return Sample("hover-hold", .8f);
                Debug.Log($"Route hover speedAfterBrake={hoverSpeed:F1} now={jet.SpeedKph:F1} grounded={jet.Grounded} " +
                    $"flying={player.IsFlying} alt={jet.transform.position.y:F0}");
                ok &= player.IsFlying && !jet.Grounded && hoverSpeed < 8f && jet.SpeedKph < 3f;

                // Shell aims at the crosshair point instead of the aircraft's forward direction.
                Camera aimView = Camera.main ? Camera.main : player.ViewCamera;
                Vector3 muzzle = jet.BombHardpoint.position;
                Vector3 aimPoint = CampusFighterJet.ResolveAimPoint(aimView, jet.transform, player.transform);
                CampusBombProjectile shellShot = jet.DropBomb();
                Press();
                yield return null;
                var poolHost = GameObject.Find("Campus combat audio");
                int poolPlaying = 0;
                if (poolHost)
                    foreach (var voice in poolHost.GetComponents<AudioSource>()) if (voice.isPlaying) poolPlaying++;
                Debug.Log($"Route shell-audio playing={poolPlaying} launchClip={CampusCombatAudio.BombWhistle != null}");
                ok &= poolPlaying > 0;
                if (shellShot == null) { Debug.LogError("Route aim-shell: no shell launched"); ok = false; }
                else
                {
                    Vector3 wanted = (aimPoint - muzzle).normalized;
                    float dotWanted = Vector3.Dot(shellShot.Direction, wanted);
                    float dotFwd = Vector3.Dot(shellShot.Direction, jet.transform.forward);
                    Debug.Log($"Route aim-shell dotWanted={dotWanted:F4} dotFwd={dotFwd:F2} aimDist={Vector3.Distance(muzzle, aimPoint):F0} " +
                        $"dir={shellShot.Direction.ToString("F2")}");
                    ok &= dotWanted > .985f;
                }
                yield return new WaitForSecondsRealtime(.8f);

                // Q switches to the belly nuke; B releases it from under the fuselage with no
                // forward inheritance. It falls to the ground, then the blast razes every
                // registered structure; F8 restores the whole campus.
                Press(Key.Q);
                yield return null;
                yield return null;
                Debug.Log($"Route ammo afterQ={jet.Ammo} name={jet.AmmoDisplayName} cd={jet.CurrentCooldownSeconds}");
                ok &= jet.Ammo == CampusFighterJet.AmmoMode.Nuke;
                int nukeBefore = CampusNukeProjectile.ActiveCount;
                float dropAt = Time.realtimeSinceStartup;
                Press(Key.B);
                while (CampusNukeProjectile.ActiveCount == nukeBefore && Time.realtimeSinceStartup - dropAt < 1.2f) yield return null;
                int nukeAfter = CampusNukeProjectile.ActiveCount;
                Press();
                float fallStart = Time.realtimeSinceStartup;
                while (CampusNukeProjectile.ActiveCount > nukeBefore && Time.realtimeSinceStartup - fallStart < 22f) yield return null;
                float fallTime = Time.realtimeSinceStartup - fallStart;
                yield return Sample("nuke-blast", 2.5f);
                bool nuked = damage.Ruined("library") && damage.Ruined("science") && damage.Ruined("teach-a") &&
                    damage.Ruined("welcome") && damage.Ruined("Gate_North_LodgeE") && damage.Ruined("Gate_North_NameWall");
                int downedAtBlast = DownedCivilians();
                Debug.Log($"Route nuke active={nukeBefore}->{nukeAfter} fall={fallTime:F1}s nuked={nuked} " +
                    $"civiliansDown={downedAtBlast} library={damage.Ruined("library")} science={damage.Ruined("science")} teach={damage.Ruined("teach-a")}");
                ok &= nukeAfter == nukeBefore + 1 && nuked;
                damage.ResetAll();
                bool nukeRestored = !damage.Ruined("library") && !damage.Ruined("science") && !damage.Ruined("teach-a") &&
                    !damage.Ruined("welcome") && !damage.Ruined("Gate_North_LodgeE") && !damage.Ruined("Gate_North_NameWall");
                int downedAfterReset = DownedCivilians();
                Debug.Log($"Route nuke reset restored={nukeRestored} civiliansDown {downedAtBlast}->{downedAfterReset}");
                ok &= nukeRestored && downedAfterReset == 0;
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
