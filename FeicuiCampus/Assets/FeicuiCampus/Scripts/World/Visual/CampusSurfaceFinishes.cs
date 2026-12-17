using System.Collections.Generic;
using UnityEngine;

namespace FeicuiCampus
{
    // Keep SRP batching: one shared runtime copy per matched source, never a material per pane.
    internal sealed class CampusSurfaceFinishes
    {
        private readonly List<(Material copy, float smoothness)> _roads = new();
        private readonly List<(Material copy, Color dusk, Color night)> _windows = new();
        private readonly Dictionary<Material, Material> _originals = new();
        private readonly List<MeshRenderer> _bound = new();

        internal void Bind(Transform campus)
        {
            var copies = new Dictionary<Material, Material>();
            var lightMap = Resources.Load<Texture2D>("CampusWindowLight");
            if (!lightMap) Debug.LogWarning("CampusWindowLight is missing. Window emission will use the original map.");
            // The FBX uses different glass slots within one facade. Leave some bays dark.
            AddGlass("Glass",     "FFDFB6", .62f, 1.75f);
            AddGlass("GlassDark", "C0D5ED", 0f, .09f);
            AddGlass("GlassSmoke", "D5E4FF", .12f, .48f);
            AddGlass("GlassMid",  "FFEAD1", .30f, 1.08f);
            AddGlass("GlassWarm", "FFCA89", 1.52f, 2.95f);

            foreach (string name in new[] { "RoadAsphalt", "RoadGranite", "RoadSetts", "RoadWalkSlabs" })
            {
                var source = Resources.Load<Material>("Rebuild/Roads/" + name);
                var finish = Resources.Load<Texture2D>("CampusFinish_" + name);
                if (!source) continue;
                if (!finish)
                {
                    Debug.LogWarning($"No finish mask for {name}. Retaining the original smoothness.");
                    continue;
                }
                var copy = Duplicate(source);
                copy.SetTexture("_MetallicGlossMap", finish);
                _roads.Add((copy, source.GetFloat("_Smoothness")));
            }

            var slots = new List<Material>(16);
            foreach (var renderer in campus.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.GetSharedMaterials(slots);
                bool changed = false;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (!slots[i] || !copies.TryGetValue(slots[i], out var copy)) continue;
                    slots[i] = copy;
                    changed = true;
                }
                if (!changed) continue;
                renderer.SetSharedMaterials(slots);
                _bound.Add(renderer);
            }

            Material Duplicate(Material source)
            {
                var copy = new Material(source) { name = source.name + " · campus" };
                copies.Add(source, copy);
                _originals.Add(copy, source);
                return copy;
            }

            void AddGlass(string name, string tint, float dusk, float night)
            {
                var source = Resources.Load<Material>("Rebuild/Architecture/Materials/FCX_" + name);
                if (!source) return;
                var copy = Duplicate(source);
                copy.EnableKeyword("_EMISSION");
                // Only emission uses the recessed interior mask. Preserve the original sky gradient.
                if (lightMap) copy.SetTexture("_EmissionMap", lightMap);
                Color light = CampusMaterials.Paint(tint).linear;
                _windows.Add((copy, light * dusk, light * night));
            }
        }

        internal void SetPeriod(int period)
        {
            foreach (var window in _windows)
                window.copy.SetColor("_EmissionColor", period == 0 ? Color.black : period == 1 ? window.dusk : window.night);
        }

        internal void SetQuality(bool high)
        {
            foreach (var road in _roads)
            {
                // LitInput.hlsl multiplies map alpha by _Smoothness. The masks store absolute smoothness.
                if (high) road.copy.EnableKeyword("_METALLICSPECGLOSSMAP");
                else road.copy.DisableKeyword("_METALLICSPECGLOSSMAP");
                road.copy.SetFloat("_Smoothness", high ? 1f : road.smoothness);
            }
        }

        internal void Release()
        {
            // If only the lighting rig was removed, restore just the slots we still own.
            var slots = new List<Material>(16);
            foreach (var renderer in _bound)
            {
                if (!renderer) continue;
                renderer.GetSharedMaterials(slots);
                for (int i = 0; i < slots.Count; i++)
                    if (slots[i] && _originals.TryGetValue(slots[i], out var source)) slots[i] = source;
                renderer.SetSharedMaterials(slots);
            }
            foreach (var copy in _originals.Keys)
                if (copy) Object.Destroy(copy);
        }
    }
}
