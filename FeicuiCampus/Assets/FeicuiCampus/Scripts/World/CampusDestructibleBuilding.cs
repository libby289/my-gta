using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reuse the actual exterior meshes, UVs and material slots, including non-readable
/// imported FBXs. The shell is split into a 2D grid: bays (columns along the long world axis)
/// x tiers (storeys). Every cell owns its durability; a hit only damages the cell it lands on,
/// a broken cell takes every standing tier above it in that same bay down, and the other bays
/// keep standing behind a clipped, freshly broken edge. Only the loss of the last standing cell
/// retires the renderers and colliders like before. A single-cell building (one bay, one tier)
/// keeps the original one-piece behaviour exactly.</summary>
public sealed class CampusDestructibleBuilding : CampusDestructibleObject
{
    private const float BayTarget = 16f;  // target long-axis width per bay before the 8-bay cap
    private const float TierSpan = 12f;  // target height per tier before the 4-tier cap
    private const float Jag = .6f;       // world-space amplitude of the jagged break line
    // Each cell of a multi-cell building takes 60% of the building's nominal durability scaled
    // by its facade area relative to a 16 m x 12 m tile (clamped so it always needs at least
    // two 150-damage rockets). A one-cell building keeps its original maxHealth unchanged.
    private const float SectionDurability = .6f;
    private const float CellHealthMin = 150f, CellHealthMax = 420f;
    private const int MaxBays = 8, MaxTiers = 4;

    private static readonly int Slice = Shader.PropertyToID("_Slice");
    private static readonly int Cut = Shader.PropertyToID("_Cut");
    private static readonly int Envelope = Shader.PropertyToID("_Envelope");
    private static readonly int Wave = Shader.PropertyToID("_Wave");
    private static readonly int Axis = Shader.PropertyToID("_Axis");
    private static readonly int Grid = Shader.PropertyToID("_Grid");
    private static readonly int DeadA = Shader.PropertyToID("_DeadA");
    private static readonly int DeadB = Shader.PropertyToID("_DeadB");
    private static readonly int Span = Shader.PropertyToID("_Span");
    private static readonly int[] Scar =
    {
        Shader.PropertyToID("_StrikeA"), Shader.PropertyToID("_StrikeB"), Shader.PropertyToID("_StrikeC"),
        Shader.PropertyToID("_StrikeD"), Shader.PropertyToID("_StrikeE"), Shader.PropertyToID("_StrikeF")
    };

    private readonly Dictionary<Material, Material> finishes = new();
    private readonly Dictionary<MeshRenderer, Material[]> original = new();
    private readonly Vector4[] strikes = new Vector4[6];
    private readonly List<FallingBatch> fallingBatches = new();
    private readonly List<GameObject> replacements = new();
    private readonly List<Light> cutLights = new();
    private Bounds[] baseColliderBounds;
    private bool[] baseColliderUsed;
    private int cursor;
    private Bounds bounds;
    private bool hasBounds;
    private MaterialPropertyBlock cutBlock, chunkBlock;

    private sealed class FallingBatch
    {
        internal readonly List<GameObject> parts = new();
        internal Coroutine cleanup;
    }

    // World-aligned cell grid. The long axis is X or Z (every building is yaw 0/90/180/270);
    // the short axis is never split. Cell index c = tier * bayCount + bay.
    private bool alongX;
    private float longLow, longExtent;   // world s range along the long axis
    private float minY, height;
    private int bayCount, tierCount, cellCount;
    private float bayWidth, tierHeight;
    private float[] cellMaxHealth, cellHealth;
    private bool[] cellCollapsed;
    private int[] columnStanding;        // per bay: number of lowest tiers still standing (0..tierCount)
    private bool rubbleProfileReady;
    private Color rubbleColor = default;
    private readonly List<MeshRenderer> glazingRenderers = new();
    private bool releaseWhenSettled;

    // ------------------------------------------------------------------ legacy (tier-level) view
    // The old one-dimensional API is kept as a projection onto vertical tiers: "section i" is
    // tier i aggregated over every bay. For a one-bay building it is exactly the old behaviour.
    public int SectionCount { get { InitializeState(); EnsureSections(); return tierCount; } }
    /// <summary>Tiers that still have at least one standing cell somewhere (= best column).</summary>
    public int StandingSections
    {
        get
        {
            InitializeState(); EnsureSections();
            int best = 0;
            for (int b = 0; b < bayCount; b++) if (columnStanding[b] > best) best = columnStanding[b];
            return best;
        }
    }
    public float RemainingFraction => Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
    /// <summary>Remaining HP of tier `index`, summed over every bay (legacy tier projection).</summary>
    public float SectionHealth(int index)
    {
        if (cellHealth == null || index < 0 || index >= tierCount) return 0f;
        float sum = 0f;
        for (int b = 0; b < bayCount; b++) sum += cellHealth[index * bayCount + b];
        return sum;
    }
    /// <summary>Full HP of tier `index`, summed over every bay (legacy tier projection).</summary>
    public float SectionMaxHealth(int index)
    {
        if (cellMaxHealth == null || index < 0 || index >= tierCount) return 0f;
        float sum = 0f;
        for (int b = 0; b < bayCount; b++) sum += cellMaxHealth[index * bayCount + b];
        return sum;
    }
    /// <summary>True once every bay has lost tier `index` (tier-level projection).</summary>
    public bool IsSectionCollapsed(int index)
    {
        if (columnStanding == null || index < 0 || index >= tierCount) return false;
        for (int b = 0; b < bayCount; b++) if (columnStanding[b] > index) return false;
        return true;
    }
    public float SectionBottom(int index) => cellHealth != null && index >= 0 && index < tierCount ? TierBottom(index) : bounds.min.y;
    public float SectionTop(int index) => cellHealth != null && index >= 0 && index < tierCount ? TierTop(index) : bounds.max.y;
    /// <summary>Lowest world height at which a bay has been partially cut; NaN while no bay is
    /// partially cut (intact or fully collapsed columns do not count).</summary>
    public float CutHeight
    {
        get
        {
            if (columnStanding == null || tierCount <= 0) return float.NaN;
            float lowest = float.PositiveInfinity;
            for (int b = 0; b < bayCount; b++)
            {
                int s = columnStanding[b];
                if (s > 0 && s < tierCount) lowest = Mathf.Min(lowest, TierBottom(s));
            }
            return lowest < float.PositiveInfinity ? lowest : float.NaN;
        }
    }

    // ------------------------------------------------------------------ 2D grid read-only view
    public bool AlongX { get { InitializeState(); EnsureSections(); return alongX; } }
    public int BayCount { get { InitializeState(); EnsureSections(); return bayCount; } }
    public int TierCount { get { InitializeState(); EnsureSections(); return tierCount; } }
    public int CellCount { get { InitializeState(); EnsureSections(); return cellCount; } }
    public float BayWidth { get { InitializeState(); EnsureSections(); return bayWidth; } }
    public float TierHeight { get { InitializeState(); EnsureSections(); return tierHeight; } }
    /// <summary>Number of cells that are still standing (not collapsed).</summary>
    public int StandingCellCount
    {
        get
        {
            InitializeState(); EnsureSections();
            int n = 0;
            for (int c = 0; c < cellCount; c++) if (!cellCollapsed[c] && cellHealth[c] > 0f) n++;
            return n;
        }
    }
    public float CellHealth(int bay, int tier) => ValidCell(bay, tier) ? cellHealth[tier * bayCount + bay] : 0f;
    public float CellMaxHealth(int bay, int tier) => ValidCell(bay, tier) ? cellMaxHealth[tier * bayCount + bay] : 0f;
    public bool IsCellCollapsed(int bay, int tier) => ValidCell(bay, tier) && cellCollapsed[tier * bayCount + bay];
    /// <summary>How many lowest tiers of `bay` are still standing (0..TierCount).</summary>
    public int ColumnStanding(int bay) => columnStanding != null && bay >= 0 && bay < bayCount ? columnStanding[bay] : 0;
    /// <summary>World-space long-axis (X or Z) range of bay `bay`.</summary>
    public Vector2 BaySpan(int bay)
    {
        InitializeState(); EnsureSections();
        return bay >= 0 && bay < bayCount ? new Vector2(BayLow(bay), BayHigh(bay)) : Vector2.zero;
    }
    /// <summary>World-space AABB of cell (bay, tier): bay strip x tier height x full short extent.</summary>
    public Bounds CellBounds(int bay, int tier)
    {
        InitializeState(); EnsureSections();
        if (!ValidCell(bay, tier)) return new Bounds(transform.position, Vector3.zero);
        float s0 = BayLow(bay), s1 = BayHigh(bay), y0 = TierBottom(tier), y1 = TierTop(tier);
        return alongX
            ? new Bounds(new Vector3((s0 + s1) * .5f, (y0 + y1) * .5f, bounds.center.z), new Vector3(s1 - s0, y1 - y0, bounds.size.z))
            : new Bounds(new Vector3(bounds.center.x, (y0 + y1) * .5f, (s0 + s1) * .5f), new Vector3(bounds.size.x, y1 - y0, s1 - s0));
    }

    // Not pristine = damaged cell, collapsed cell, or a stage/health already below full.
    public override bool IsPristine
    {
        get
        {
            InitializeState(); EnsureSections();
            if (CurrentStage != DamageStage.Intact || CurrentHealth < maxHealth) return false;
            for (int c = 0; c < cellCount; c++)
                if (cellCollapsed[c] || cellHealth[c] < cellMaxHealth[c] - .001f) return false;
            return true;
        }
    }

    // A local breach, not a global wash over every window, letter and unrelated wall.
    protected override void UpdateDamageMaterial(float fraction) { }

    // ------------------------------------------------------------------ grid geometry helpers
    private float TierBottom(int tier) => minY + tierHeight * tier;
    private float TierTop(int tier) => tier == tierCount - 1 ? bounds.max.y : minY + tierHeight * (tier + 1);
    private float BayLow(int bay) => longLow + bayWidth * bay;
    private float BayHigh(int bay) => bay == bayCount - 1 ? longLow + longExtent : longLow + bayWidth * (bay + 1);
    private bool ValidCell(int bay, int tier) => cellHealth != null && bay >= 0 && bay < bayCount && tier >= 0 && tier < tierCount;

    private int BayIndexAt(Vector3 point)
    {
        float s = alongX ? point.x : point.z;
        return Mathf.Clamp(Mathf.FloorToInt((s - longLow) / bayWidth), 0, bayCount - 1);
    }

    private int TierIndexAt(float y) => Mathf.Clamp(Mathf.FloorToInt((y - minY) / tierHeight), 0, tierCount - 1);

    private bool HasStandingCell()
    {
        for (int b = 0; b < bayCount; b++) if (columnStanding[b] > 0) return true;
        return false;
    }

    private void ComputeBounds()
    {
        if (hasBounds) return;
        bool started = false;
        foreach (var state in rendererStates)
        {
            if (!state.enabled || state.renderer is not MeshRenderer r || !r || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
            if (!started) { bounds = r.bounds; started = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!started)
            foreach (var state in rendererStates)
            {
                var r = state.renderer;
                if (!r) continue;
                if (!started) { bounds = r.bounds; started = true; }
                else bounds.Encapsulate(r.bounds);
            }
        if (!started)
            foreach (var state in colliderStates)
            {
                var c = state.collider;
                if (!c) continue;
                if (!started) { bounds = c.bounds; started = true; }
                else bounds.Encapsulate(c.bounds);
            }
        if (!started) bounds = new Bounds(transform.position + Vector3.up, Vector3.one);
        hasBounds = true;
    }

    private void EnsureSections()
    {
        if (tierCount > 0) return;
        ComputeBounds();
        minY = bounds.min.y;
        height = Mathf.Max(1f, bounds.size.y);
        alongX = bounds.size.x >= bounds.size.z;
        longLow = alongX ? bounds.min.x : bounds.min.z;
        longExtent = Mathf.Max(.01f, alongX ? bounds.size.x : bounds.size.z);
        tierCount = Mathf.Clamp(Mathf.CeilToInt(height / TierSpan), 1, MaxTiers);
        bayCount = Mathf.Clamp(Mathf.CeilToInt(longExtent / BayTarget), 1, MaxBays);
        tierHeight = height / tierCount;
        bayWidth = longExtent / bayCount;
        cellCount = bayCount * tierCount;
        cellMaxHealth = new float[cellCount];
        cellHealth = new float[cellCount];
        cellCollapsed = new bool[cellCount];
        columnStanding = new int[bayCount];
        // A single cell keeps the authored durability; every cell of a grid scales with its
        // facade area (bayWidth x tierHeight) relative to the 16 m x 12 m reference tile.
        float perCell = cellCount <= 1
            ? maxHealth
            : Mathf.Clamp(maxHealth * SectionDurability * Mathf.Sqrt(bayWidth * tierHeight / (BayTarget * TierSpan)), CellHealthMin, CellHealthMax);
        for (int b = 0; b < bayCount; b++)
        {
            columnStanding[b] = tierCount;
            for (int t = 0; t < tierCount; t++)
            {
                int c = t * bayCount + b;
                cellMaxHealth[c] = perCell;
                cellHealth[c] = perCell;
                cellCollapsed[c] = false;
            }
        }
        RefreshHealth();
    }

    private void RefreshHealth()
    {
        // Sum of every standing cell's remaining HP. For a grid this may exceed maxHealth; the
        // HUD fraction (RemainingFraction) clamps it and IsDestroyed only tracks standing cells.
        float sum = 0f;
        if (cellHealth != null)
            for (int c = 0; c < cellCount; c++) sum += cellHealth[c];
        CurrentHealth = Mathf.Max(0f, sum);
    }

    private void ResetSections()
    {
        bayCount = tierCount = cellCount = 0;
        cellMaxHealth = cellHealth = null;
        cellCollapsed = null;
        columnStanding = null;
        alongX = false;
        longLow = longExtent = minY = height = bayWidth = tierHeight = 0f;
    }

    private void BindShell()
    {
        ComputeBounds();
        var shader = Resources.Load<Shader>("CampusFracture");
        if (!shader || !shader.isSupported) return;
        foreach (var state in rendererStates)
        {
            if (!state.enabled || state.renderer is not MeshRenderer r || !r || !r.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
            var source = r.sharedMaterials;
            var damaged = (Material[])source.Clone();
            bool modified = false;
            for (int i = 0; i < source.Length; i++)
            {
                var m = source[i];
                if (!m || !m.HasProperty("_BaseColor")) continue;
                if (!finishes.TryGetValue(m, out var copy))
                {
                    copy = new Material(shader) { name = "Fracture · " + m.name, hideFlags = HideFlags.DontSave };
                    copy.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                    if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"))
                    {
                        copy.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                        copy.SetTextureScale("_BaseMap", m.GetTextureScale("_BaseMap"));
                        copy.SetTextureOffset("_BaseMap", m.GetTextureOffset("_BaseMap"));
                    }
                    if (m.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", m.GetFloat("_Smoothness"));
                    if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION"))
                    {
                        copy.SetColor("_EmissionColor", m.GetColor("_EmissionColor"));
                        if (m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap"))
                            copy.SetTexture("_EmissionMap", m.GetTexture("_EmissionMap"));
                    }
                    finishes.Add(m, copy);
                }
                modified = true;
                damaged[i] = copy;
            }
            if (!modified) continue;
            original.Add(r, source);
            r.sharedMaterials = damaged;
        }
    }

    /// <summary>Every hit routes to the cell under hitPoint (bay along the long axis x tier along
    /// Y). Splash likewise reaches the cell of the surface point it lands on; other bays and the
    /// other cells of the same tier keep their HP.</summary>
    public override void ApplyDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, float blastRadius = 0f, GameObject instigator = null)
    {
        InitializeState();
        if (protectedSurface || IsDestroyed || amount <= 0f) return;
        EnsureSections();
        int bay = BayIndexAt(hitPoint);
        int tier = TierIndexAt(hitPoint.y);
        int cell = tier * bayCount + bay;
        // A cell that already fell is gone: nothing stands there to damage.
        if (cellCollapsed[cell]) return;
        float before = cellHealth[cell];
        if (before <= 0f) return;
        float applied = Mathf.Min(before, amount);
        cellHealth[cell] = before - applied;
        bool broke = cellHealth[cell] <= 0f;
        int previousStanding = columnStanding[bay];
        if (broke)
        {
            // Only this bay loses its support: this tier and every tier above it in the same
            // column come down. The other bays keep standing untouched.
            for (int t = tier; t < tierCount; t++)
            {
                int c = t * bayCount + bay;
                cellCollapsed[c] = true;
                cellHealth[c] = 0f;
            }
            columnStanding[bay] = Mathf.Min(previousStanding, tier);
        }
        RefreshHealth();
        if (original.Count == 0) BindShell();
        RecordStrike(hitPoint, amount);
        var previous = CurrentStage;
        bool anyStanding = HasStandingCell();
        // SetStage reaches ApplyDestroyedState only when the last standing cell is gone.
        var next = anyStanding ? StageFromHealth(CurrentHealth / Mathf.Max(1f, maxHealth)) : DamageStage.Destroyed;
        if (anyStanding && next == DamageStage.Destroyed) next = DamageStage.Critical;
        if (next != previous) SetStage(next, hitPoint, hitNormal);
        var manager = CampusDestructionManager.Instance;
        if (manager && amount > 12f)
            CampusRubble.Impact(manager.Effects, hitPoint, hitNormal, Mathf.Clamp(amount / 110f, .4f, 1.8f),
                RubbleWallColor(), IsLikelyGlazingHit(hitPoint));
        if (broke) CollapseFrom(bay, tier, hitPoint, previousStanding);
    }

    /// <summary>Whole-building demolition (nuclear blast): every cell falls regardless of HP and
    /// the whole shell collapses at once through the usual destroyed state and falling chunks.
    /// ResetState / ResetAll restores it completely afterwards.</summary>
    public void DemolishAll(Vector3 hitPoint)
    {
        InitializeState();
        if (protectedSurface || IsDestroyed) return;
        EnsureSections();
        for (int c = 0; c < cellCount; c++) { cellCollapsed[c] = true; cellHealth[c] = 0f; }
        for (int b = 0; b < bayCount; b++) columnStanding[b] = 0;
        RefreshHealth();
        if (original.Count == 0) BindShell();
        // A nuclear strike supersedes any local fall still in flight; the whole building is now
        // one destruction event and its old chunks must not overlap the global demolition.
        releaseWhenSettled = true;
        ClearFallingChunks();
        // Jump straight to the destroyed stage: ApplyDestroyedState retires the shell.
        SetStage(DamageStage.Destroyed, hitPoint, Vector3.up);
        ClearReplacementColliders();
        // A gate keeps its root collider; an earlier partial cut may have shortened it.
        if (keepRootColliderAfterDestroyed)
            foreach (var state in colliderStates)
            {
                var col = state.collider;
                if (col && col.transform == transform && state.enabled) col.enabled = true;
            }
        var manager = CampusDestructionManager.Instance;
        if (manager)
        {
            float baseY = bounds.min.y < 0f ? 0f : bounds.min.y;
            float chunkHeight = Mathf.Max(1f, bounds.size.y);
            var site = new Bounds(new Vector3(bounds.center.x, baseY + chunkHeight * .5f, bounds.center.z),
                new Vector3(bounds.size.x, chunkHeight, bounds.size.z));
            CampusRubble.Collapse(manager.Effects, site, hitPoint, RubbleWallColor());
        }
        var view = Camera.main;
        if (original.Count == 0 || !view || bounds.SqrDistance(view.transform.position) > 650f * 650f)
        {
            ReleaseShell();
            return;
        }
        // Whole footprint x whole height with legacy whole-width slices: the complete shell falls.
        var batch = BeginChunks(longLow, longExtent, minY, bounds.max.y, bounds.max.y + 4f, false, hitPoint, out float wait);
        StartFallingBatch(batch, wait);
    }

    private void EnsureRubbleProfile()
    {
        if (rubbleProfileReady) return;
        rubbleProfileReady = true;
        rubbleColor = CampusRubble.Stone;
        float bestBrightness = .12f;
        foreach (var state in rendererStates)
        {
            if (state.renderer is not MeshRenderer renderer || !renderer) continue;
            string rendererName = renderer.name.ToLowerInvariant();
            bool rendererGlazing = rendererName.Contains("glass") || rendererName.Contains("window") ||
                rendererName.Contains("glazing") || rendererName.Contains("窗") || rendererName.Contains("玻璃");
            foreach (var material in renderer.sharedMaterials)
            {
                if (!material) continue;
                string name = material.name.ToLowerInvariant();
                bool glazing = rendererGlazing || name.Contains("glass") || name.Contains("window") || name.Contains("glazing");
                if (glazing && !glazingRenderers.Contains(renderer)) glazingRenderers.Add(renderer);
                if (glazing || !material.HasProperty("_BaseColor")) continue;
                if (name.Contains("metal") || name.Contains("frame") || name.Contains("roof") || name.Contains("zinc")) continue;
                Color color = material.GetColor("_BaseColor");
                if (color.maxColorComponent <= bestBrightness) continue;
                bestBrightness = color.maxColorComponent;
                color.a = 1f;
                rubbleColor = Color.Lerp(color, CampusRubble.Stone, .28f);
            }
        }
    }

    private Color RubbleWallColor()
    {
        EnsureRubbleProfile();
        return rubbleColor;
    }

    private bool IsLikelyGlazingHit(Vector3 point)
    {
        EnsureRubbleProfile();
        float nearest = float.PositiveInfinity;
        foreach (var renderer in glazingRenderers)
            if (renderer) nearest = Mathf.Min(nearest, Vector3.Distance(point, renderer.bounds.ClosestPoint(point)));
        return nearest <= 2.2f;
    }

    private void RecordStrike(Vector3 point, float damage)
    {
        float radius = Mathf.Clamp(Mathf.Sqrt(damage) * .176f, .42f, 3.6f);
        int slot = -1;
        for (int i = 0; i < strikes.Length; ++i)
            if (strikes[i].w > 0 && ((Vector3)strikes[i] - point).sqrMagnitude < radius * radius)
            {
                slot = i;
                radius = Mathf.Min(5.7f, strikes[i].w + radius * .58f);
                break;
            }
        if (slot < 0) slot = cursor++ % strikes.Length;
        strikes[slot] = new Vector4(point.x, point.y, point.z, radius);
        foreach (var copy in finishes.Values)
        {
            copy.SetVector(Scar[slot], strikes[slot]);
            copy.SetFloat("_StrikeTime", Time.time);
        }
    }

    // Brings down the vertical strip of bay `bay` that just lost its support: tiers
    // [tier .. previousStanding) = world [cutY, stripTop).
    private void CollapseFrom(int bay, int tier, Vector3 point, int previousStanding)
    {
        float cutY = TierBottom(tier);
        bool wasIntact = previousStanding >= tierCount;
        // Geometry above this bay's earlier break line is already gone; the falling strip and
        // the shader's upper limit never cover it a second time.
        float stripTop = wasIntact ? bounds.max.y : TierBottom(previousStanding);
        float upperY = wasIntact ? bounds.max.y + 4f : TierBottom(previousStanding);
        bool anyStanding = HasStandingCell();
        if (anyStanding)
        {
            RebuildColliders();
            ApplyCutState();
            DisableCutLights();
        }
        else
        {
            ClearReplacementColliders();
            // A gate keeps its root collider after full destruction; an earlier partial cut
            // may have shortened it, so make sure it is whole again for the final state.
            if (keepRootColliderAfterDestroyed)
                foreach (var state in colliderStates)
                {
                    var col = state.collider;
                    if (col && col.transform == transform && state.enabled) col.enabled = true;
                }
        }

        var manager = CampusDestructionManager.Instance;
        if (manager)
        {
            // Dust and the settled heap only occupy the fallen strip, grounded at grade even
            // when just an upper tier came down.
            float baseY = bounds.min.y < 0f ? 0f : bounds.min.y;
            float chunkHeight = Mathf.Max(1f, stripTop - cutY);
            float lowS = BayLow(bay), highS = BayHigh(bay);
            float width = Mathf.Max(.05f, highS - lowS), cS = (lowS + highS) * .5f;
            var site = alongX
                ? new Bounds(new Vector3(cS, baseY + chunkHeight * .5f, bounds.center.z), new Vector3(width, chunkHeight, bounds.size.z))
                : new Bounds(new Vector3(bounds.center.x, baseY + chunkHeight * .5f, cS), new Vector3(bounds.size.x, chunkHeight, width));
            CampusRubble.Collapse(manager.Effects, site, point, RubbleWallColor());
            if (anyStanding) EmitCutDust(manager.Effects, bay, cutY, point);
        }

        if (!anyStanding) releaseWhenSettled = true;
        var view = Camera.main;
        if (original.Count == 0 || !view || bounds.SqrDistance(view.transform.position) > 650f * 650f)
        {
            if (releaseWhenSettled && fallingBatches.Count == 0) ReleaseShell();
            return;
        }
        bool bayStrip = cellCount > 1;
        float bayLow = BayLow(bay);
        var batch = BeginChunks(bayLow, BayHigh(bay) - bayLow, cutY, stripTop, upperY, bayStrip, point, out float wait);
        StartFallingBatch(batch, wait);
    }

    private void StartFallingBatch(FallingBatch batch, float wait)
    {
        if (batch == null || batch.parts.Count == 0)
        {
            if (releaseWhenSettled && fallingBatches.Count == 0) ReleaseShell();
            return;
        }
        batch.cleanup = StartCoroutine(FallWait(batch, wait));
    }

    private IEnumerator FallWait(FallingBatch batch, float wait)
    {
        yield return new WaitForSeconds(wait);
        if (!fallingBatches.Remove(batch)) yield break;
        DestroyBatch(batch);
        // A final collapse can overlap a previous bay's animation. Retire the shell only after
        // every visible falling batch has landed, otherwise the older batch would disappear.
        if (releaseWhenSettled && fallingBatches.Count == 0) ReleaseShell();
    }

    // Dust and chips along the fresh break line across the fallen bay strip only.
    private void EmitCutDust(Transform effects, int bay, float cutY, Vector3 hit)
    {
        float lowS = BayLow(bay), highS = BayHigh(bay), cS = (lowS + highS) * .5f;
        float hx = alongX ? (highS - lowS) * .3f : bounds.extents.x * .52f;
        float hz = alongX ? bounds.extents.z * .52f : (highS - lowS) * .3f;
        Vector3 c = alongX ? new Vector3(cS, cutY + .06f, bounds.center.z) : new Vector3(bounds.center.x, cutY + .06f, cS);
        CampusRubble.Impact(effects, new Vector3(hit.x, cutY + .06f, hit.z), Vector3.up, 1.35f, RubbleWallColor());
        CampusRubble.Impact(effects, c + new Vector3(-hx, 0f, -hz), Vector3.up, 1.05f, RubbleWallColor());
        CampusRubble.Impact(effects, c + new Vector3(hx, 0f, -hz), Vector3.up, 1.05f, RubbleWallColor());
        CampusRubble.Impact(effects, c + new Vector3(-hx, 0f, hz), Vector3.up, 1.05f, RubbleWallColor());
        CampusRubble.Impact(effects, c + new Vector3(hx, 0f, hz), Vector3.up, 1.05f, RubbleWallColor());
    }

    // Standing renderers keep their fracture materials. The 2D cut is driven by the collapsed
    // cell bitmap: dead cells are clipped in the shader and their standing neighbours show an
    // exposed slab band. _Cut/_Slice stay off so the legacy global cut never applies here.
    private void ApplyCutState()
    {
        cutBlock ??= new MaterialPropertyBlock();
        cutBlock.Clear();
        uint mask = 0;
        // Cells <= MaxBays * MaxTiers = 32, so every bit fits in _DeadA (bytes 0..3); _DeadB is
        // written as zero for a defined value in the property block.
        for (int c = 0; c < cellCount; c++) if (cellCollapsed[c]) mask |= 1u << c;
        cutBlock.SetVector(DeadA, new Vector4(mask & 255u, (mask >> 8) & 255u, (mask >> 16) & 255u, (mask >> 24) & 255u));
        cutBlock.SetVector(DeadB, Vector4.zero);
        cutBlock.SetVector(Grid, new Vector4(tierCount, bayCount, minY, tierHeight));
        Vector3 axis = alongX ? Vector3.right : Vector3.forward;
        cutBlock.SetVector(Axis, new Vector4(axis.x, axis.y, axis.z, 0f));
        // Standing layout: _Envelope = (longLowS, longExtent, boundsMinY, height); bayWidth is
        // longExtent / bayCount.
        cutBlock.SetVector(Envelope, new Vector4(longLow, longExtent, minY, height));
        cutBlock.SetVector(Cut, Vector4.zero);
        cutBlock.SetVector(Slice, Vector4.zero);
        cutBlock.SetVector(Span, Vector4.zero);
        foreach (var state in rendererStates)
        {
            var r = state.renderer;
            if (!r) continue;
            if (r is MeshRenderer mr && original.ContainsKey(mr)) r.SetPropertyBlock(cutBlock);
            // Renderers lying wholly inside already-collapsed cells are not drawn at all.
            if (IsRegionCollapsed(r.bounds)) r.enabled = false;
        }
    }

    // True when the whole of `b` lies inside collapsed cells (so it can be switched off).
    private bool IsRegionCollapsed(Bounds b)
    {
        float sMin = alongX ? b.min.x : b.min.z, sMax = alongX ? b.max.x : b.max.z;
        bool overlaps = false;
        for (int bay = 0; bay < bayCount; bay++)
        {
            if (sMax <= BayLow(bay) + .01f || sMin >= BayHigh(bay) - .01f) continue;
            overlaps = true;
            int s = columnStanding[bay];
            if (s >= tierCount) return false;
            if (b.min.y < TierBottom(s) - .01f) return false;
        }
        return overlaps;
    }

    // Any collider that reaches into a collapsed cell is retired and replaced by one world-aligned
    // box per standing cell it overlaps. Colliders that stay wholly inside standing cells are
    // left untouched (still enabled and original).
    private void RebuildColliders()
    {
        if (baseColliderBounds == null)
        {
            // Cache the untouched world bounds once: later cuts must recompute from the
            // original colliders, not from earlier replacements.
            baseColliderBounds = new Bounds[colliderStates.Count];
            baseColliderUsed = new bool[colliderStates.Count];
            for (int i = 0; i < colliderStates.Count; i++)
            {
                var state = colliderStates[i];
                if (state.collider && state.enabled)
                {
                    baseColliderBounds[i] = state.collider.bounds;
                    baseColliderUsed[i] = true;
                }
            }
        }
        ClearReplacementColliders();
        for (int i = 0; i < colliderStates.Count; i++)
        {
            if (!baseColliderUsed[i]) continue;
            var col = colliderStates[i].collider;
            if (!col) continue;
            var b = baseColliderBounds[i];
            if (!IntersectsCollapsed(b))
            {
                col.enabled = true;
                continue;
            }
            col.enabled = false;
            AddStandingColliders(col, b);
        }
        // Make the new support layout visible to same-frame raycasts and NPC/vehicle queries.
        Physics.SyncTransforms();
    }

    private bool IntersectsCollapsed(Bounds b)
    {
        float sMin = alongX ? b.min.x : b.min.z, sMax = alongX ? b.max.x : b.max.z;
        for (int bay = 0; bay < bayCount; bay++)
        {
            int s = columnStanding[bay];
            if (s >= tierCount) continue;                                // this column has no loss
            if (sMax <= BayLow(bay) + .02f || sMin >= BayHigh(bay) - .02f) continue;
            if (b.max.y > TierBottom(s) + .02f) return true;             // reaches into collapsed tiers
        }
        return false;
    }

    private void AddStandingColliders(Collider source, Bounds b)
    {
        float sMin = alongX ? b.min.x : b.min.z, sMax = alongX ? b.max.x : b.max.z;
        for (int bay = 0; bay < bayCount; bay++)
        {
            int standing = columnStanding[bay];
            if (standing <= 0) continue;
            float s0 = Mathf.Max(sMin, BayLow(bay)), s1 = Mathf.Min(sMax, BayHigh(bay));
            if (s1 - s0 <= .02f) continue;
            for (int t = 0; t < standing; t++)
            {
                float y0 = Mathf.Max(b.min.y, TierBottom(t)), y1 = Mathf.Min(b.max.y, TierTop(t));
                if (y1 - y0 <= .02f) continue;
                Vector3 center = alongX
                    ? new Vector3((s0 + s1) * .5f, (y0 + y1) * .5f, b.center.z)
                    : new Vector3(b.center.x, (y0 + y1) * .5f, (s0 + s1) * .5f);
                Vector3 size = alongX
                    ? new Vector3(s1 - s0, y1 - y0, b.size.z)
                    : new Vector3(b.size.x, y1 - y0, s1 - s0);
                SpawnCellCollider(source, center, size);
            }
        }
    }

    private void SpawnCellCollider(Collider source, Vector3 center, Vector3 size)
    {
        var go = new GameObject("Cell collider");
        go.layer = source.gameObject.layer;
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(center, Quaternion.identity);
        Vector3 ls = transform.lossyScale;
        go.transform.localScale = new Vector3(
            1f / Mathf.Max(1e-4f, Mathf.Abs(ls.x)),
            1f / Mathf.Max(1e-4f, Mathf.Abs(ls.y)),
            1f / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
        var clip = go.AddComponent<BoxCollider>();
        clip.size = new Vector3(Mathf.Max(.02f, size.x), Mathf.Max(.02f, size.y), Mathf.Max(.02f, size.z));
        clip.isTrigger = source.isTrigger;
        clip.sharedMaterial = source.sharedMaterial;
        clip.contactOffset = source.contactOffset;
        replacements.Add(go);
    }

    private void ClearReplacementColliders()
    {
        foreach (var go in replacements) if (go) { go.SetActive(false); Destroy(go); }
        replacements.Clear();
    }

    // Lights that sit in a collapsed part of their own bay go dark with it.
    private void DisableCutLights()
    {
        foreach (var l in GetComponentsInChildren<Light>(true))
        {
            if (!l.enabled) continue;
            int bay = BayIndexAt(l.transform.position);
            int s = columnStanding[bay];
            if (s >= tierCount) continue;
            if (l.transform.position.y >= TierBottom(s)) { l.enabled = false; cutLights.Add(l); }
        }
    }

    private void RestoreCutLights()
    {
        foreach (var l in cutLights) if (l) l.enabled = true;
        cutLights.Clear();
    }

    // Falling chunks of the long-axis strip [lowS, lowS + width]. bayStrip = true: the strip is
    // one bay of a grid (trimmed to its bay width via _Span, sliced across the bay, only renderers
    // overlapping the strip are copied). bayStrip = false: the whole building shell (one-cell
    // collapse or whole-building demolition), legacy whole-width slices and no _Span clip.
    private FallingBatch BeginChunks(float lowS, float width, float cutY, float stripTop, float upperY, bool bayStrip, Vector3 point, out float wait)
    {
        // The fallen strip keeps the original material slots and world-space cut; each copy is
        // sliced, dropped to the ground (mode 2) and, for a grid bay, trimmed to the strip edges.
        float stripWidth = Mathf.Max(.05f, width);
        float highS = lowS + stripWidth;
        float stripHeight = Mathf.Max(.05f, stripTop - cutY);
        float fallHeight = Mathf.Max(1f, stripTop);
        // One-cell / whole-building falls keep the original slice count; grid bays slice the bay.
        int sliceCount = bayStrip
            ? Mathf.Clamp(Mathf.CeilToInt(stripWidth / 6f), 2, 3)
            : Mathf.Clamp(Mathf.CeilToInt(stripWidth / 17f), 3, 6);
        float delay = Mathf.Clamp(fallHeight * .017f, .42f, .86f);
        float duration = .93f + Mathf.Clamp01(fallHeight / 55f) * .62f;
        wait = duration + delay + .18f;
        float sPoint = alongX ? point.x : point.z;
        // Chunk layout: _Envelope = (stripLowS, stripWidth, cutY, stripHeight) so _Slice splits the
        // strip width and the fall drops from the break to below grade. _Span = the bay strip;
        // zero when the strip already is the whole building (legacy behaviour).
        var envelope = new Vector4(lowS, stripWidth, cutY, stripHeight);
        var batch = new FallingBatch();
        var wave = new Vector4(Time.time, duration, delay, Mathf.Clamp01((sPoint - lowS) / stripWidth));
        var cut = new Vector4(cutY, 2f, Mathf.Max(0f, bounds.min.y), Jag);
        var span = bayStrip ? new Vector4(lowS, highS, 0f, 0f) : Vector4.zero;
        var grid = new Vector4(tierCount, bayCount, minY, tierHeight);
        Vector3 axis = alongX ? Vector3.right : Vector3.forward;
        chunkBlock ??= new MaterialPropertyBlock();
        foreach (var pair in original)
        {
            var source = pair.Key;
            if (!source || !source.gameObject.activeInHierarchy || !source.TryGetComponent<MeshFilter>(out var mf)) continue;
            var aabb = source.bounds;
            if (aabb.max.y <= cutY + .01f) continue;
            float sMin = alongX ? aabb.min.x : aabb.min.z, sMax = alongX ? aabb.max.x : aabb.max.z;
            if (bayStrip && (sMax < lowS - .02f || sMin > highS + .02f)) continue;
            var materials = source.sharedMaterials;
            var localBounds = source.localBounds;
            // Expand culling for falling roofs and ornaments; keep the original mesh untouched.
            localBounds.Expand(2f * stripHeight / Mathf.Max(.001f, source.transform.lossyScale.magnitude * .577f));
            for (int i = 0; i < sliceCount; i++)
            {
                float left = lowS + stripWidth * i / sliceCount;
                float right = lowS + stripWidth * (i + 1) / sliceCount;
                if (sMax < left - 2f || sMin > right + 2f) continue;
                var section = new GameObject("Section " + i);
                section.layer = source.gameObject.layer;
                section.transform.SetParent(source.transform, false);
                section.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var renderer = section.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.localBounds = localBounds;
                renderer.shadowCastingMode = source.shadowCastingMode;
                // Vertex motion is generated inside CampusFracture, so Unity cannot reconstruct
                // a correct previous-frame position here. Keep the existing stable TAA policy until
                // a dedicated MotionVectors pass is added rather than inventing camera-only motion.
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                renderer.receiveShadows = source.receiveShadows;
                chunkBlock.Clear();
                chunkBlock.SetVector(Slice, new Vector4(i, sliceCount, (i % 2 == 0 ? 1 : -1), (i * 13 % 7) * .015f));
                chunkBlock.SetVector(Cut, cut);
                chunkBlock.SetVector(Envelope, envelope);
                chunkBlock.SetVector(Wave, wave);
                chunkBlock.SetVector(Axis, new Vector4(axis.x, axis.y, axis.z, upperY));
                chunkBlock.SetVector(Span, span);
                chunkBlock.SetVector(Grid, grid);
                chunkBlock.SetVector(DeadA, Vector4.zero);
                chunkBlock.SetVector(DeadB, Vector4.zero);
                renderer.SetPropertyBlock(chunkBlock);
                batch.parts.Add(section);
            }
        }
        if (batch.parts.Count > 0) fallingBatches.Add(batch);
        return batch;
    }

    private static void DestroyBatch(FallingBatch batch)
    {
        if (batch == null) return;
        foreach (var part in batch.parts)
            if (part) { part.SetActive(false); Destroy(part); }
        batch.parts.Clear();
    }

    private void ClearFallingChunks()
    {
        foreach (var batch in fallingBatches)
        {
            if (batch.cleanup != null) StopCoroutine(batch.cleanup);
            DestroyBatch(batch);
        }
        fallingBatches.Clear();
    }

    private void ReleaseShell()
    {
        ClearFallingChunks();
        releaseWhenSettled = false;
        foreach (var entry in original) if (entry.Key) entry.Key.sharedMaterials = entry.Value;
        original.Clear();
        foreach (var material in finishes.Values) if (material) Destroy(material);
        finishes.Clear();
        System.Array.Clear(strikes, 0, strikes.Length);
        cursor = 0;
        // Clears the collapsed-cell bitmap, cut, span and every other fracture override too.
        foreach (var state in rendererStates) if (state.renderer) state.renderer.SetPropertyBlock(null);
        ClearReplacementColliders();
    }

    protected override void ApplyDestroyedState()
    {
        // Let the base record every light as lit before retiring the building.
        RestoreCutLights();
        base.ApplyDestroyedState();
    }

    protected override void OnResetState()
    {
        RestoreCutLights();
        ReleaseShell();
        ResetSections();
    }

    protected override void OnDisable()
    {
        // Deactivation can stop coroutines without reaching FallWait's cleanup.
        if (IsDestroyed) ReleaseShell();
        else ClearFallingChunks();
        base.OnDisable();
    }

    private void OnDestroy() => ReleaseShell();
}
