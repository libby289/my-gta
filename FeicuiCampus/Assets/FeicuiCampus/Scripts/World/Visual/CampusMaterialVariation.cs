using UnityEngine;

namespace FeicuiCampus
{
    /// <summary>
    /// Adds restrained, deterministic per-renderer variation without duplicating materials.
    /// It keeps the authored palette intact while breaking the perfectly uniform, procedural
    /// look of large campus surfaces. Properties are written through MaterialPropertyBlock so
    /// shared materials and SRP batching remain available.
    /// </summary>
    internal static class CampusMaterialVariation
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int OcclusionStrength = Shader.PropertyToID("_OcclusionStrength");

        internal static void Apply(Transform campus)
        {
            if (!campus) return;
            var block = new MaterialPropertyBlock();
            int changed = 0;
            var renderers = campus.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled) continue;
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var material = materials[slot];
                    if (!material || !TryClassify(material, out var kind)) continue;
                    renderer.GetPropertyBlock(block, slot);

                    float seed = UnitNoise(renderer.name, renderer.transform.position, slot);
                    float colorScale = Mathf.Lerp(.965f, 1.035f, seed);
                    if (kind == SurfaceKind.Wall || kind == SurfaceKind.Paving)
                    {
                        // Low facades collect a little more dirt and moisture than upper walls.
                        float low = Mathf.InverseLerp(2.8f, .05f, renderer.bounds.min.y);
                        colorScale *= Mathf.Lerp(1f, .965f, low * .42f);
                    }
                    if (material.HasProperty(BaseColor))
                    {
                        Color color = material.GetColor(BaseColor);
                        color.r *= colorScale;
                        color.g *= colorScale;
                        color.b *= colorScale;
                        block.SetColor(BaseColor, color);
                    }

                    if (material.HasProperty(Smoothness))
                    {
                        float amount = kind == SurfaceKind.Metal ? .085f : kind == SurfaceKind.Paving ? .055f : .035f;
                        float smoothness = Mathf.Clamp01(material.GetFloat(Smoothness) + Mathf.Lerp(-amount, amount, seed));
                        block.SetFloat(Smoothness, smoothness);
                    }

                    if (material.HasProperty(OcclusionStrength) && kind != SurfaceKind.Metal)
                    {
                        block.SetFloat(OcclusionStrength, Mathf.Lerp(.92f, 1.04f, seed));
                    }

                    renderer.SetPropertyBlock(block, slot);
                    changed++;
                }
            }
            if (changed > 0) Debug.Log($"Campus material variation | slots={changed}");
        }

        private enum SurfaceKind
        {
            Wall,
            Paving,
            Metal,
            Wood
        }

        private static bool TryClassify(Material material, out SurfaceKind kind)
        {
            string name = material.name.ToLowerInvariant();
            string shader = material.shader ? material.shader.name : string.Empty;
            if (!shader.Contains("universal render pipeline/lit"))
            {
                kind = default;
                return false;
            }
            if (name.Contains("glass") || name.Contains("pane") || name.Contains("window") ||
                name.Contains("water") || name.Contains("leaf") || name.Contains("grass") ||
                name.Contains("turf") || name.Contains("emission"))
            {
                kind = default;
                return false;
            }
            if (name.Contains("metal") || name.Contains("steel") || name.Contains("alloy") ||
                name.Contains("rail") || name.Contains("fence") || name.Contains("lamp"))
            {
                kind = SurfaceKind.Metal;
                return true;
            }
            if (name.Contains("wood") || name.Contains("bark") || name.Contains("cedar") || name.Contains("walnut"))
            {
                kind = SurfaceKind.Wood;
                return true;
            }
            if (name.Contains("road") || name.Contains("asphalt") || name.Contains("paving") ||
                name.Contains("path") || name.Contains("curb") || name.Contains("setts") ||
                name.Contains("slab") || name.Contains("floor"))
            {
                kind = SurfaceKind.Paving;
                return true;
            }
            if (name.Contains("stone") || name.Contains("brick") || name.Contains("plaster") ||
                name.Contains("concrete") || name.Contains("limestone") || name.Contains("wall") ||
                name.Contains("fascia") || name.Contains("trim"))
            {
                kind = SurfaceKind.Wall;
                return true;
            }
            kind = default;
            return false;
        }

        private static float UnitNoise(string name, Vector3 position, int slot)
        {
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < name.Length; i++)
                {
                    hash ^= name[i];
                    hash *= 16777619u;
                }
                hash ^= (uint)Mathf.RoundToInt(position.x * 17f);
                hash *= 16777619u;
                hash ^= (uint)Mathf.RoundToInt(position.z * 19f);
                hash *= 16777619u;
                hash ^= (uint)(slot * 7919);
                return (hash & 0x00FFFFFFu) / 16777215f;
            }
        }
    }
}
