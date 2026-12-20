using UnityEngine;

namespace FeicuiCampus
{
    internal static class CampusGateModels
    {
        // Each source panel is at most 6 m, shorter than the narrowest frontage.
        // Cut it at the precise jamb, then turn the perimeter back to a recessed gate.
        // Dropping whole panels here leaves walk-through gaps beside closed leaves.
        internal static void PerimeterPanel(Vector3 a, Vector3 b, System.Action<Vector3, Vector3> rail)
        {
            var north = CampusSitePlan.MainNorthGate;
            Vector3 mid = north.Position - (a + b) * .5f, half = (b - a) * .5f;
            if (mid.z - Mathf.Abs(half.z) <= 5.5f && mid.z + Mathf.Abs(half.z) >= -25f &&
                Mathf.Abs(mid.x) < north.ClearWidth * .5f + Mathf.Abs(half.x)) return;

            foreach (var site in CampusSitePlan.Frontages)
            {
                Vector3 d = (a + b) * .5f - site.Center;
                float z = Vector3.Dot(d, site.Inward);
                if (z < -site.Apron - 4 || z > 8) continue;
                float x0 = Vector3.Dot(a - site.Center, site.Right);
                float x1 = Vector3.Dot(b - site.Center, site.Right);
                if (Mathf.Max(x0, x1) < site.LeftX || Mathf.Min(x0, x1) > site.RightX) continue;
                bool inA = x0 > site.LeftX && x0 < site.RightX;
                bool inB = x1 > site.LeftX && x1 < site.RightX;
                if (inA && inB) return;
                if (!inA && !inB) continue;
                float jamb = (inA ? x1 : x0) <= site.LeftX ? site.LeftX : site.RightX;
                Vector3 cut = Vector3.Lerp(a, b, (jamb - x0) / (x1 - x0));
                if (inA) rail(cut, b); else rail(a, cut);
                Vector3 foot = site.Center + site.Right * jamb + site.Inward * site.JoinZ;
                int count = Mathf.CeilToInt(Vector3.Distance(cut, foot) / 6f);
                for (int i = 0; i < count; i++)
                    rail(Vector3.Lerp(cut, foot, (float)i / count), Vector3.Lerp(cut, foot, (i + 1f) / count));
                return;
            }
            rail(a, b);
        }

        // FBX external-material bindings are not guaranteed to survive a Windows Player
        // build when the model lives under a different Resources branch. Rebind the north
        // gate's authored Portal materials explicitly so its granite, glazing and white
        // metal do not fall back to the black importer/error material at runtime.
        private static void RepairNorthGateMaterials(GameObject instance, CampusMaterials fallback)
        {
            if (!instance) return;
            int rebound = 0;
            var liftedMaterials = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                // The gate is instantiated at runtime, so do not let an unavailable
                // light probe or a self-occluded canopy turn the entire facade black.
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                Material[] slots = renderer.sharedMaterials;
                if (slots == null || slots.Length == 0)
                {
                    renderer.sharedMaterial = fallback.White;
                    rebound++;
                    continue;
                }

                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material source = slots[i];
                    string name = source ? source.name.Replace(" (Instance)", "") : string.Empty;
                    Material replacement = !string.IsNullOrEmpty(name) && name.StartsWith("Danxia")
                        ? Resources.Load<Material>("Rebuild/Portal/" + name)
                        : null;
                    Material effective = replacement && replacement.shader ? replacement : source;
                    if (effective && effective.shader)
                    {
                        // The canopy's deep recesses are intentionally shadowed, but the
                        // Windows player has no baked GI for this runtime-instantiated FBX.
                        // Give only the darkest authored surfaces a very restrained reflected
                        // lift so they keep their real color instead of collapsing to black.
                        Material lifted = NorthGateMaterialWithReflectedFill(effective, liftedMaterials);
                        if (slots[i] != lifted)
                        {
                            slots[i] = lifted;
                            changed = true;
                            if (lifted != effective || effective != source) rebound++;
                        }
                        continue;
                    }

                    slots[i] = NorthGateFallbackMaterial(name, fallback);
                    changed = true;
                    rebound++;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
            if (rebound > 0)
                Debug.Log($"North gate materials rebound: {rebound} slot(s).");
        }

        private static Material NorthGateMaterialWithReflectedFill(Material source,
            System.Collections.Generic.Dictionary<Material, Material> cache)
        {
            if (!source || !source.shader) return source;
            string name = source.name.Replace(" (Instance)", "");
            float lift = name.IndexOf("Basalt", System.StringComparison.OrdinalIgnoreCase) >= 0 ? .24f :
                name.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0 ? .22f :
                name.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0 ? .10f :
                name.IndexOf("Transom", System.StringComparison.OrdinalIgnoreCase) >= 0 ? .08f :
                name.IndexOf("Alloy", System.StringComparison.OrdinalIgnoreCase) >= 0 ? .055f :
                name.IndexOf("Porphyry", System.StringComparison.OrdinalIgnoreCase) >= 0 ? .05f : .022f;
            if (lift <= 0f) return source;
            if (cache.TryGetValue(source, out Material cached)) return cached;

            Material copy = new Material(source)
            {
                name = name + " · North gate reflected fill",
                hideFlags = HideFlags.DontSave
            };
            if (copy.HasProperty("_EmissionColor"))
            {
                Color baseColor = copy.HasProperty("_BaseColor") ? copy.GetColor("_BaseColor") : Color.white;
                // Keep the authored palette, but prevent the unbaked canopy from reading as
                // a solid black slab in a player with no lightmap/GI data.
                Color visibleBase = name.IndexOf("Basalt", System.StringComparison.OrdinalIgnoreCase) >= 0
                    ? Color.Lerp(baseColor, new Color(.43f, .45f, .48f, 1f), .52f)
                    : name.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0
                        ? Color.Lerp(baseColor, new Color(.24f, .31f, .35f, 1f), .48f)
                        : name.IndexOf("Alloy", System.StringComparison.OrdinalIgnoreCase) >= 0
                            ? Color.Lerp(baseColor, new Color(.86f, .88f, .89f, 1f), .26f)
                            : baseColor;
                if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", visibleBase);
                copy.EnableKeyword("_EMISSION");
                copy.SetColor("_EmissionColor", visibleBase * lift);
            }
            cache.Add(source, copy);
            return copy;
        }

        // The authored north gate is a deep canopy. The campus sun can be occluded by
        // its own roof at the default afternoon angle, which made the correct materials
        // read as a near-black silhouette. These shadowless, low-intensity fill sources
        // restore the real-world reflected light without flattening the outdoor lighting.
        private static void AddNorthGateFillLights(Transform root)
        {
            void Fill(string name, Vector3 position, float range, float intensity)
            {
                var light = CampusGeometry.Child(root, name).AddComponent<Light>();
                light.transform.localPosition = position;
                light.type = LightType.Point;
                light.range = range;
                light.intensity = intensity;
                light.color = CampusMaterials.Paint("FFF1DD");
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.ForcePixel;
            }

            Fill("North gate · canopy fill", new Vector3(0f, 2.55f, -.15f), 18f, 7.5f);
            Fill("North gate · west lodge fill", new Vector3(-16f, 1.75f, .15f), 10f, 4.5f);
            Fill("North gate · east lodge fill", new Vector3(16f, 1.75f, .15f), 10f, 4.5f);
        }

        private static Material NorthGateFallbackMaterial(string name, CampusMaterials materials)
        {
            if (name.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Transom", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.BrightGlass;
            if (name.IndexOf("Turf", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Grass;
            if (name.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Asphalt;
            if (name.IndexOf("Jade", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Jade;
            if (name.IndexOf("Gilt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Ochre", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Amber;
            if (name.IndexOf("Flame", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Lacquer", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Orange;
            if (name.IndexOf("Alloy", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Metal;
            if (name.IndexOf("Basalt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.DarkTrim;
            if (name.IndexOf("Porphyry", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Ashlar", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Calacatta", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return materials.Limestone;
            return materials.White;
        }

        internal static void BuildNorthGate(Transform parent, CampusMaterials materials, CampusStreetlights lights)
        {
            var root = CampusGeometry.Child(parent, "North Gate · Blender").transform;
            root.SetLocalPositionAndRotation(CampusSitePlan.Gate, Quaternion.Euler(0, 180, 0));
            // As seen from Danxia Road, local +X is right and +Z points into campus.
            // Both road envelopes (5.2 <= |x| <= 13.8) stay entirely clear, including overhead.
            var gate = Resources.Load<GameObject>("Rebuild/Portal/DanxiaNorthGate");
            if (gate)
            {
                GameObject instance = Object.Instantiate(gate, root, false);
                RepairNorthGateMaterials(instance, materials);
                AddNorthGateFillLights(root);
                CampusGeometry.Collider(root, "Name wall footing", new Vector3(0, .095f, 0), new Vector3(7.64f, .19f, .60f));
                CampusGeometry.Collider(root, "Red granite name wall", new Vector3(0, 1.06f, 0), new Vector3(7.55f, 1.74f, .42f));
                NorthForecourtColliders(root);
                for (int side = -1; side <= 1; side += 2)
                {
                    // Recess the lights just below turf level, facing up at the raised
                    // lettering. A source above the lawn leaves a spurious pool on it.
                    var wash = CampusGeometry.Child(root, "Name wall · recessed wash").AddComponent<Light>();
                    wash.transform.SetLocalPositionAndRotation(new Vector3(side * 2.04f, .105f, -3.66f), Quaternion.Euler(-16f, 0, 0));
                    wash.type = LightType.Spot;
                    wash.range = 5.9f;
                    wash.spotAngle = 93f;
                    wash.innerSpotAngle = 56f;
                    wash.color = CampusMaterials.Paint("FFEACF");
                    wash.intensity = 2.75f;
                    wash.shadows = LightShadows.None;

                    void Box(string name, float x, float y, float z, float width, float height, float depth) =>
                        CampusGeometry.Collider(root, name, new Vector3(side * x, y, z), new Vector3(width, height, depth));

                    Box("Stone return", 4.44f, .78f, .04f, 1.38f, 1.48f, .44f);
                    Box("Porter lodge", 16, 1.5f, 0, 3.14f, 3, 3.9f);
                    Box("Lane bollard", 14.284f, .6f, -1.197f, .43f, 1.2f, .573f);
                    Box("Walkway canopy", 19.86f, 3.17f, 0, 11.28f, .48f, 4.47f);
                    Box("End jamb", 24.965f, 1.5f, 0, 1.07f, 3, 3.72f);
                    Box("Front stay", 17.807f, 1.5f, -1.667f, .24f, 3, .24f);
                    Box("Back stay", 17.807f, 1.5f, 1.667f, .24f, 3, .24f);
                    Box("Inner reader", 17.87f, .83f, 0, .446f, 1.66f, 1.85f);
                    Box("Outer reader", 24.045f, .83f, 0, .446f, 1.66f, 1.85f);
                }
            }
            else
            {
                Debug.LogWarning("Missing DanxiaNorthGate. Leaving the entrance clear.");
            }

            NorthAvenue(root, materials, lights);
            Vector3 sculpture = new(0, .032f, 28);
            var ribbon = Resources.Load<GameObject>("Rebuild/Portal/ETimes");
            if (ribbon)
            {
                Object.Instantiate(ribbon, root, false).transform.localPosition = sculpture;
                CampusGeometry.Collider(root, "e Times granite plinth", sculpture + Vector3.up * .215f, new Vector3(1.383f, .43f, .73f));
            }
            else if (CampusRebuiltSite.TryPlace("NorthGateRibbon", root, sculpture))
            {
                CampusGeometry.Collider(root, "Bronze ribbon stone plinth", sculpture + Vector3.up * .245f, new Vector3(2.33f, .49f, 1.09f));
                CampusArchitecture.Sign(root, "Bronze ribbon inscription", "e 时 代", sculpture + new Vector3(0, .27f, -.545f),
                    .265f, CampusMaterials.Paint("E8CC84"), chinese: true);
            }
        }

        // Match the apron baked by build_portal.py. These only exist if the FBX loaded.
        // Railings run ALONG the lanes, never across the two pedestrian approaches.
        private static void NorthForecourtColliders(Transform root)
        {
            void Rail(float x, float start, float end, float height) =>
                CampusGeometry.Collider(root, "North gate railing", new Vector3(x, .05f + height / 2, (start + end) / 2),
                    new Vector3(.08f, height, Mathf.Abs(end - start)));
            void Bollard(float x, float z)
            {
                var stone = CampusGeometry.Child(root, "North gate stone sphere");
                stone.transform.localPosition = new Vector3(x, .383f, z);
                stone.AddComponent<SphereCollider>().radius = .27f;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Rail(side * 4.86f, -1.05f, -13.35f, .55f);
                Rail(side * 14.45f, -2.65f, -16.65f, 1.02f);
                Bollard(side * 4.42f, -14.16f);
            }
            for (int i = -3; i <= 3; i++) Bollard(i * 1.49f, -16.4f + .12f * i * i);
            for (int i = 0; i < 3; i++)
                CampusGeometry.Collider(root, "Reflective post", new Vector3(-4.38f + i * .81f, .32f, -16.83f),
                    new Vector3(.124f, .51f, .124f));
        }

        // The generic landscape generator skips this precinct to keep the approach
        // clear. Plant along the verges, not on the promenade or in the tower gap.
        private static void NorthAvenue(Transform root, CampusMaterials m, CampusStreetlights lights)
        {
            var batch = new CampusMeshBatch(root);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = i == 0 ? 9.8f : 20.3f + i * 7.85f;
                    float x = side * (i == 0 ? 16.75f : 17.9f + .035f * z);
                    Vector3 foot = new Vector3(x, .05f, z);
                    Vector3 world = root.TransformPoint(foot);
                    if (CampusSitePlan.OnRoute(world, .55f, false) || CampusLayout.InBuildingPlot(world, 1.5f)) continue;
                    // Preserve the view of the folded stadium roof above the shorter eastern row.
                    float height = (side < 0 ? 6.25f : 9.1f) + (i * 7 % 5) * .48f;
                    if (side < 0 && i == 0) height = 5.35f;
                    if (!CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, world, height)) continue;
                    batch.Box(m.Curbs, foot, new Vector3(1.74f, .16f, 1.74f));
                    batch.Box(m.GrassShade, foot + Vector3.up * .084f, new Vector3(1.48f, .028f, 1.48f));
                    CampusGeometry.Collider(root, "North avenue trunk", foot + Vector3.up * 1.52f, new Vector3(.37f, 3.04f, .37f));
                }

                // A second, uneven canopy behind each pavement conceals the long
                // ground-floor walls, without covering the roof or the tower gap.
                for (int i = 0; i < 8; ++i)
                {
                    float z = 24.4f + i * 6.88f + Mathf.Sin(i * 2.3f + side);
                    float x = side * (26.3f + Mathf.Cos(i * 1.8f + side) * 1.32f);
                    Vector3 foot = new(x, .024f, z);
                    Vector3 world = root.TransformPoint(foot);
                    if (CampusSitePlan.OnRoute(world, 1.8f, false) || CampusLayout.InBuildingPlot(world, 3.4f)
                        || CampusSitePlan.InSportsGround(world, 1f)) continue;
                    float height = (side < 0 ? 4.95f + .056f * z : 8.8f) + .92f * Mathf.Sin(i * 2.7f);
                    if (!CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, world, height)) continue;
                    CampusGeometry.Collider(root, "North grove trunk", foot + Vector3.up * 1.46f, new Vector3(.34f, 2.92f, .34f));
                    Vector3 bush = root.TransformPoint(foot + new Vector3(-side * .86f, 0, 1.28f));
                    if (!CampusSitePlan.OnRoute(bush, 1.4f, false))
                        CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Shrub, bush, 1.08f + .18f * (i % 3));
                }

                // Curved streetlight arms on the campus side of the guard rooms.
                Vector3 basePoint = new(side * 15.17f, 0, 7.2f);
                batch.Rod(m.Curbs, basePoint, basePoint + Vector3.up * .2f, .22f, .19f);
                Vector3 last = basePoint + Vector3.up * 6.75f;
                batch.Rod(m.Metal, basePoint, last, .096f, .058f);
                for (int step = 1; step <= 7; step++)
                {
                    float angle = step * Mathf.PI / 14;
                    Vector3 next = basePoint + new Vector3(side * 1.48f * (Mathf.Cos(angle) - 1), 6.75f + 1.48f * Mathf.Sin(angle), 0);
                    batch.Rod(m.Metal, last, next, .057f, .057f);
                    last = next;
                }
                batch.Ball(m.DarkTrim, last, new Vector3(.42f, .095f, .16f));
                batch.Box(m.Lamp, last - Vector3.up * .079f, new Vector3(.51f, .033f, .205f));
                lights.Add(root.TransformPoint(last - Vector3.up * .16f));
                CampusGeometry.Collider(root, "North avenue lamp", basePoint + Vector3.up * 3.38f, new Vector3(.18f, 6.76f, .18f));
            }
            batch.Flush("Danxia · planted verges and swan-neck lamps");
        }

        [System.Serializable]
        private sealed class Fixture
        {
            public string name = "";
            public Vector3 center = Vector3.zero, size = Vector3.zero;
            public float yaw = 0;
        }

        [System.Serializable]
        private sealed class WallWash
        {
            public Vector3 origin = Vector3.zero, target = Vector3.zero;
            public float reach = 0, power = 0;
        }

        [System.Serializable]
        private sealed class GateLayout
        {
            public Fixture[] fixtures = System.Array.Empty<Fixture>();
            public Vector3[] trees = System.Array.Empty<Vector3>(); // Y holds height in metres.
            public Vector3[] lights = System.Array.Empty<Vector3>();
            public WallWash[] washes = System.Array.Empty<WallWash>();
            public int deckColumns = 0;
            public Vector3[] deck = System.Array.Empty<Vector3>();
        }

        // One continuous skin over the fan and its two bevels. The visual saw cuts and
        // the rubber speed strips must not turn into dozens of separate wheel contacts.
        private static void AddDeck(Transform root, GateLayout layout)
        {
            int stride = layout.deckColumns;
            if (stride < 2) return;
            int rows = layout.deck.Length / stride;
            var triangles = new int[(rows - 1) * (stride - 1) * 6];
            int n = 0;
            for (int row = 0; row < rows - 1; ++row)
            for (int col = 0; col < stride - 1; ++col)
            {
                int a = row * stride + col, b = a + stride;
                // Prefer the short diagonal across each end of the dropped kerb.
                bool leftHigh = layout.deck[b].y > layout.deck[b + 1].y;
                triangles[n++] = a;
                triangles[n++] = b;
                triangles[n++] = leftHigh ? a + 1 : b + 1;
                triangles[n++] = leftHigh ? b : a;
                triangles[n++] = b + 1;
                triangles[n++] = a + 1;
            }
            root.gameObject.AddComponent<MeshCollider>().sharedMesh = new Mesh
            {
                name = "Gate · apron surface", vertices = layout.deck, triangles = triangles
            };
        }

        // Understorey outside the concrete fan and behind the return fences. Never
        // populate the walk-through, even when the road graph has no pedestrian spur.
        private static void WestPlanting(Transform root)
        {
            for (int side = -1; side <= 1; side += 2)
            for (int row = 0; row < 2; ++row)
            for (int i = 0; i < 15; ++i)
            {
                float z = -17.8f + 1.46f * i + row * .62f;
                float phase = 1.71f * i + side + 4.8f * row;
                float x = side * (10.87f + row * 1.63f + .24f * Mathf.Sin(phase));
                Vector3 at = root.TransformPoint(new Vector3(x, .015f, z));
                if (CampusLayout.InBuildingPlot(at, 1f) || CampusSitePlan.OnRoute(at, .65f, true)) continue;
                float size = .79f + row * .51f + .18f * Mathf.Cos(phase);
                CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Shrub, at, size);
            }
        }

        internal static void BuildSideGates(Transform parent, CampusMaterials materials, CampusStreetlights lights)
        {
            // The canopy and mullion light strips follow the same clock as campus lamps.
            var opal = Resources.Load<Material>("Rebuild/Portal/DanxiaOpal");
            foreach (var site in CampusSitePlan.Frontages)
            {
                string path = "Rebuild/Gates/" + site.Model;
                var model = Resources.Load<GameObject>(path);
                var data = Resources.Load<TextAsset>(path + "Layout");
                if (!model || !data)
                {
                    Debug.LogError("Incomplete gate assembly: " + path);
                    continue;
                }
                var root = CampusGeometry.Child(parent, "Gate_" + site.Model).transform;
                root.SetLocalPositionAndRotation(site.Center, site.Rotation);
                var instance = Object.Instantiate(model, root, false);
                foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    int index = System.Array.IndexOf(slots, opal);
                    if (!opal || index < 0) continue;
                    slots[index] = materials.Lamp;
                    renderer.sharedMaterials = slots;
                }
                var layout = JsonUtility.FromJson<GateLayout>(data.text);
                foreach (var f in layout.fixtures)
                {
                    if (f.name == "Granite sphere")
                    {
                        var stone = CampusGeometry.Child(root, f.name);
                        stone.transform.localPosition = f.center;
                        stone.AddComponent<SphereCollider>().radius = f.size.x * .5f;
                    }
                    else CampusGeometry.Collider(root, f.name, f.center, f.size, f.yaw);
                }
                foreach (Vector3 tree in layout.trees)
                {
                    Vector3 foot = new(tree.x, .03f, tree.z);
                    var world = root.TransformPoint(foot);
                    if (CampusLayout.InBuildingPlot(world, 1.4f) || CampusSitePlan.OnRoute(world, -.25f, true)) continue;
                    if (CampusRebuiltNature.TryAdd(root, CampusRebuiltNature.Kind.Broadleaf, world, tree.y))
                        CampusGeometry.Collider(root, "Gate tree trunk", foot + Vector3.up * 1.35f, new(.32f, 2.7f, .32f));
                }
                AddDeck(root, layout);
                if (site.Model == "Huancui") WestPlanting(root);
                foreach (var bulb in layout.lights) lights.Add(root.TransformPoint(bulb));
                foreach (var bank in layout.washes)
                {
                    var wash = CampusGeometry.Child(root, "Inscription wash").AddComponent<Light>();
                    wash.transform.SetLocalPositionAndRotation(bank.origin, Quaternion.LookRotation(bank.target - bank.origin));
                    wash.type = LightType.Spot;
                    wash.range = bank.reach;
                    wash.spotAngle = 118f;
                    wash.innerSpotAngle = 69f;
                    wash.color = CampusMaterials.Paint("FFE8C7");
                    wash.intensity = bank.power;
                    wash.shadows = LightShadows.None;
                }
            }
        }
    }
}
