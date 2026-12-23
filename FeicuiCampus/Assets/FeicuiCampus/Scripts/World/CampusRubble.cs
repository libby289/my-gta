using System.Collections.Generic;
using UnityEngine;

/// <summary>World-space, visual-only destruction. Destroy the supplied effects root to reset.</summary>
public static class CampusRubble
{
    /// <summary>Call per strike with the outward surface normal. Scale is clamped to 0.4–1.8.</summary>
    public static void Impact(Transform root, Vector3 hit, Vector3 normal, float scale, Color masonry,
        bool allowGlass = false)
    {
        if (!root) return;
        Vector3 outward = normal.sqrMagnitude > .0001f ? normal.normalized : Vector3.up;
        Runtime(root).Strike(hit, outward, Mathf.Clamp(scale, .4f, 1.8f), masonry, allowGlass);
    }

    /// <summary>Call once at the start of structural failure. Use the original, uncollapsed world AABB.</summary>
    public static void Collapse(Transform root, Bounds worldBounds, Vector3 hit, Color masonry)
    {
        Vector3 size = worldBounds.size;
        if (!root || size.x <= 0 || size.z <= 0 || size.y <= 0) return;
        Runtime(root).Enqueue(new Site(worldBounds, hit, masonry));
    }

    private static CampusRubbleRuntime Runtime(Transform root) =>
        root.TryGetComponent<CampusRubbleRuntime>(out var fx) ? fx : root.gameObject.AddComponent<CampusRubbleRuntime>();

    // CampusMaterials: limestone, terracotta, blue-charcoal mullions and pale jade glazing.
    internal static readonly Color Stone = new Color32(209, 198, 174, 255);
    internal static readonly Color Brick = new Color32(165, 120, 99, 255);
    internal static readonly Color Frame = new Color32(52, 70, 78, 255);
    internal static readonly Color Glass = new Color32(111, 159, 165, 255);

    // Do not consume gameplay's UnityEngine.Random stream, even when 48 sites arrive together.
    internal struct Dice
    {
        private uint state;
        internal Dice(int seed) => state = unchecked((uint)seed) | 1u;
        internal float Unit()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }
        internal float Range(float a, float b) => a + (b - a) * Unit();
    }

    internal readonly struct Site
    {
        internal readonly Vector3 origin, half, strike;
        internal readonly Color wall;
        internal readonly float peak, mass, duration;
        private readonly float reach;

        internal Site(Bounds b, Vector3 hit, Color masonry)
        {
            // Some campus foundations straddle the y=0 paving. Keep raised props at their own base.
            float floor = b.min.y < 0 && b.max.y > 0 ? 0 : b.min.y;
            origin = new Vector3(b.center.x, floor, b.center.z);
            half = b.extents;
            strike = b.ClosestPoint(hit) - origin;
            wall = masonry;
            float height = b.max.y - floor;
            float width = 2 * Mathf.Min(half.x, half.z);
            peak = Mathf.Min(1.55f, Mathf.Min(.19f * height, .24f * width));
            mass = Mathf.Clamp01(Mathf.Min(height / 11f, width / 9f));
            duration = .35f + mass * 1.15f;
            reach = new Vector2(half.x + Mathf.Abs(strike.x), half.z + Mathf.Abs(strike.z)).magnitude;
        }

        // The same wavefront drives the mineral dust and the mesh's vertex clock.
        internal float Phase(Vector3 p) => new Vector2(p.x - strike.x, p.z - strike.z).magnitude / reach;
    }

    /// <summary>One scratch buffer per root. Only immutable, merged meshes survive a collapse.</summary>
    internal sealed class Masonry
    {
        private const int MaxCells = 32;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<Vector2> timing = new List<Vector2>();
        private readonly List<int> indices = new List<int>();
        private readonly Vector3[] grid = new Vector3[(MaxCells + 1) * (MaxCells + 1)];
        private readonly Vector2[] arrival = new Vector2[(MaxCells + 1) * (MaxCells + 1)];
        private readonly Vector3[] top = new Vector3[5], bottom = new Vector3[5], lip = new Vector3[5];
        private Dice dice;

        private void Vertex(Vector3 p, Vector3 normal, Color tint, Vector2 clock)
        {
            vertices.Add(p);
            normals.Add(normal);
            colors.Add(tint);
            timing.Add(clock);
        }

        // Vector3.normalized drops the cross product of millimetre-scale chips to zero.
        private static Vector3 FaceNormal(Vector3 ab, Vector3 ac)
        {
            Vector3 n = Vector3.Cross(ab, ac);
            float area = n.magnitude;
            return area > 1e-12f ? n / area : Vector3.up;
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Color tint, Vector2 clock, Vector3? d = null)
        {
            int i = vertices.Count;
            Vector3 n = FaceNormal(b - a, c - a);
            Vertex(a, n, tint, clock); Vertex(b, n, tint, clock); Vertex(c, n, tint, clock);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            if (!d.HasValue) return;
            Vertex(d.Value, n, tint, clock);
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
        }

        private Mesh Finish(string name, float settlingLift = 0)
        {
            // Worst case: 32*32*6 bed vertices + 640 five-sided solids at <= 58 vertices each.
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, timing);
            mesh.SetTriangles(indices, 0);
            if (settlingLift > 0)
            {
                Bounds bounds = mesh.bounds;
                bounds.Encapsulate(bounds.max + Vector3.up * settlingLift);
                mesh.bounds = bounds;
                // Settled rubble may receive a near-field MeshCollider. Keep the CPU copy
                // available; UploadMeshData(true) makes runtime collision cooking fail with
                // "CollisionMeshData couldn't be created" in the Windows player.
                mesh.UploadMeshData(false);
            }
            vertices.Clear(); normals.Clear(); colors.Clear(); timing.Clear(); indices.Clear();
            return mesh; // particle source meshes must stay readable
        }

        // Clipped corners, exposed aggregate on the cut faces and a thin, brighter broken rind.
        // Both flying pieces and tilted plates can expose their underside; buried gravel cannot.
        private void Solid(int count, Color surface, Color core, Vector2 clock, bool bevel)
        {
            Vector2 edge = clock.x < 0 ? new Vector2(-1, 1) : clock;
            for (int i = 1; i < count - 1; ++i)
            {
                Face(top[0], top[i], top[i + 1], surface, clock);
                if (bevel) Face(bottom[0], bottom[i + 1], bottom[i], core, clock);
            }
            for (int i = 0; i < count; ++i)
            {
                int j = (i + 1) % count;
                Vector3 a = bevel ? lip[i] : top[i], b = bevel ? lip[j] : top[j];
                if (bevel) Face(top[i], a, b, surface * 1.12f, edge, top[j]);
                Face(a, bottom[i], bottom[j], core * dice.Range(.73f, 1.02f), edge, b);
            }
        }

        private Vector2 Corner(int i) => i switch
        {
            0 => new Vector2(-1, dice.Range(-1, -.45f)),
            1 => new Vector2(dice.Range(-1, -.58f), 1),
            2 => new Vector2(1, dice.Range(.56f, 1)),
            3 => new Vector2(1, dice.Range(-.83f, -.25f)),
            _ => new Vector2(dice.Range(-.3f, .7f), -1)
        };

        internal Mesh Fragment(int variant, bool glass)
        {
            dice = new Dice(9001 + variant * 3571);
            int count = glass ? 3 : 5;
            float height = glass ? .015f : .13f + .04f * variant;
            for (int i = 0; i < count; ++i)
            {
                Vector2 p = glass ? (i == 0 ? new Vector2(-1, -.65f) : i == 1 ?
                    new Vector2(dice.Range(-.9f, .55f), 1) : new Vector2(1, -.9f)) : Corner(i);
                Vector3 v = new Vector3(p.x * .5f, 0, p.y * (.21f + .05f * variant));
                top[i] = v * .91f + Vector3.up * height;
                lip[i] = v + Vector3.up * (height * .58f);
                bottom[i] = v * dice.Range(.74f, 1) - Vector3.up * height;
            }
            Solid(count, Color.white, Color.white * .86f, glass ? new Vector2(-1, 0) : Vector2.zero, true);
            return Finish(glass ? "Cut window shard" : "Broken spall");
        }

        private void BedFace(int a, int b, int c, Color tint)
        {
            if (grid[a].y + grid[b].y + grid[c].y == 0) return; // no coplanar corner on the paving
            int i = vertices.Count;
            Vector3 n = FaceNormal(grid[b] - grid[a], grid[c] - grid[a]);
            tint *= dice.Range(.82f, 1.04f);
            Vertex(grid[a], n, tint, arrival[a]); Vertex(grid[b], n, tint, arrival[b]); Vertex(grid[c], n, tint, arrival[c]);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        }

        internal Mesh Pile(Site site, float start)
        {
            dice = new Dice(site.origin.GetHashCode() ^ site.half.GetHashCode() ^ 85373);
            int nx = Mathf.Clamp(Mathf.CeilToInt(site.half.x * .8f), 4, MaxCells);
            int nz = Mathf.Clamp(Mathf.CeilToInt(site.half.z * .8f), 4, MaxCells);
            float offset = dice.Range(1, 500);
            Color mortar = Color.Lerp(site.wall, Stone, .62f);
            Color ash = Color.Lerp(mortar, Frame, .42f);
            // Irregular low ridges over a continuous apron. Share edge heights and arrival times
            // between adjacent triangles, so the moving front cannot tear the bed open.
            for (int z = 0; z <= nz; ++z)
            for (int x = 0; x <= nx; ++x)
            {
                float u = 2f * x / nx - 1, v = 2f * z / nz - 1;
                float noise = Mathf.Clamp01(Mathf.PerlinNoise(offset + x * .29f, offset + z * .36f));
                float edge = 1 - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                float h = site.peak * Mathf.Clamp01(edge * 2.6f) * (.36f + .58f * noise + dice.Range(-.07f, .07f));
                float px = u * (.88f - .10f * v * v) + dice.Range(-.16f, .16f) / nx;
                float pz = v * (.88f - .10f * u * u) + dice.Range(-.16f, .16f) / nz;
                int i = z * (nx + 1) + x;
                grid[i] = new Vector3(px * site.half.x, h, pz * site.half.z);
                arrival[i] = new Vector2(start + site.duration * (.04f + .56f * site.Phase(grid[i])), -1);
                if (x == 0 || z == 0) continue;
                int a = i - nx - 2, b = i - 1, c = i - nx - 1;
                BedFace(a, b, c, ash);
                BedFace(i, c, b, ash);
            }

            float area = 4 * site.half.x * site.half.z;
            int count = Mathf.Clamp(Mathf.RoundToInt(17 + 3 * Mathf.Sqrt(area) + area * .22f), 18, 640);
            // Widen the broken floor plates rather than raising peaks on the largest sites.
            float plateScale = Mathf.Clamp(.57f * Mathf.Sqrt(area / count), 1, 2.55f);
            for (int i = 0; i < count; ++i)
            {
                // Barycentric placement on the exact triangle, not a second height approximation.
                int x = (int)(dice.Unit() * nx), z = (int)(dice.Unit() * nz);
                int a = z * (nx + 1) + x, b = a + nx + 1, c = a + 1;
                if (dice.Unit() < .5f) { a = b + 1; (b, c) = (c, b); }
                float s = dice.Unit(), t = dice.Unit();
                if (s + t > 1) { s = 1 - s; t = 1 - t; }
                Vector3 ab = grid[b] - grid[a], ac = grid[c] - grid[a];
                Vector3 p = grid[a] + s * ab + t * ac;
                Block(site, start, p, FaceNormal(ab, ac), mortar, ash, plateScale);
            }
            return Finish("Settled masonry", site.peak * .35f); // maximum arc = .30 * 1.15 * peak
        }

        private void Block(in Site site, float start, Vector3 p, Vector3 n, Color mortar, Color ash, float plateScale)
        {
            float kind = dice.Unit();
            bool lintel = kind < .06f, slab = kind < .25f, gravel = kind > .72f;
            float aspect = lintel ? dice.Range(.06f, .13f) : dice.Range(.34f, .91f);
            float length = site.peak * (slab ? plateScale * dice.Range(.65f, 1.44f) :
                gravel ? dice.Range(.06f, .18f) : dice.Range(.19f, .58f));
            float angle = dice.Range(0, Mathf.PI * 2);
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            // Fit the entire rotated cross section, not just the centroid, inside a 4% setback.
            length = Mathf.Min(length, (.92f * site.half.x - Mathf.Abs(p.x)) / (Mathf.Abs(cs) + aspect * Mathf.Abs(sn)));
            length = Mathf.Min(length, (.92f * site.half.z - Mathf.Abs(p.z)) / (Mathf.Abs(sn) + aspect * Mathf.Abs(cs)));
            if (length <= .0001f) return;
            float thick = Mathf.Min(.30f * site.peak, length * (slab ? dice.Range(.06f, .16f) : dice.Range(.25f, .58f)));
            float tilt = dice.Range(-.18f, .18f);
            for (int i = 0; i < 5; ++i)
            {
                Vector2 cut = Corner(i);
                float x = cut.x * length, z = cut.y * length * aspect;
                Vector3 delta = new Vector3(cs * x - sn * z, 0, sn * x + cs * z);
                float slope = -Vector3.Dot(n, delta) / Mathf.Max(.4f, n.y);
                float mid = p.y + Mathf.Clamp(.72f * slope + x * tilt, -.22f * site.peak, .22f * site.peak);
                bottom[i] = p + delta * .91f;
                bottom[i].y = Mathf.Max(0, mid - thick);
                lip[i] = p + delta;
                lip[i].y = Mathf.Max(.42f * thick, mid + .58f * thick);
                top[i] = p + delta * (slab ? .95f : 1);
                top[i].y = Mathf.Max(thick, mid + thick * dice.Range(.87f, 1.15f));
            }
            Color surface = lintel ? Frame : slab ? mortar : Color.Lerp(site.wall, dice.Unit() < .35f ? Brick : ash, dice.Unit());
            surface *= dice.Range(.73f, 1.11f);
            float delay = .22f + .56f * site.Phase(p) + dice.Range(0, .24f);
            Vector2 clock = new Vector2(start + site.duration * delay, thick * dice.Range(.35f, 1.15f));
            Solid(5, surface, Color.Lerp(surface, ash, .43f), clock, slab);
        }
    }
}
