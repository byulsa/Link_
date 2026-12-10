using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Shape = TilemapPatternDefinition.PatternShape;

[DisallowMultipleComponent]
public sealed class TilemapWavePatterns : MonoBehaviour
{
    private enum Phase { Waiting, Warning, Impact }

    [SerializeField] private Tilemap tilemap;
    internal Tilemap Floor => tilemap;
    [SerializeField] private TilemapPatternDefinition[] patterns;

    [Header("Activation")]
    [SerializeField, Min(1)] private int startChapter = 2;
    [SerializeField, Min(1)] private int startWave = 5;
    [SerializeField, Min(0.1f)] private float interval = 6f;
    [SerializeField, Min(0.1f)] private float warningDuration = 1.5f;
    [SerializeField, Min(0.1f)] private float impactDuration = 0.25f;
    [SerializeField, Min(0f)] private float damage = 10f;

    [Header("Warning Tiles (top-left to bottom-right)")]
    [SerializeField] private Tile[] warningTiles = new Tile[9];

    [Header("Impact Area")]
    [SerializeField, ColorUsage(true, true)] private Color impactColor = new Color(1f, 0.12f, 0.08f, 0.85f);
    [SerializeField] private bool roundImpact;
    [SerializeField, Min(1f)] private float impactEndScale = 1.08f;

    [Header("Optional Effects (one prefab instance per cell)")]
    [SerializeField] private GameObject warningCellPrefab;
    [SerializeField] private GameObject impactCellPrefab;

    private readonly List<Vector3Int> candidates = new List<Vector3Int>();
    private readonly HashSet<int> candidateLineCoordinates = new HashSet<int>();
    private readonly HashSet<Vector3Int> cells = new HashSet<Vector3Int>();
    private readonly List<GameObject> effects = new List<GameObject>();

    private const int WarningSubdivisions = 3;
    private static readonly int ImpactProgress = Shader.PropertyToID("_Progress");
    private Tilemap warningTilemap;
    private MeshRenderer impactRenderer;
    private Mesh impactMesh;
    private Material impactMaterial;
    private Player player;
    private bool running;
    private Phase phase;
    private float remainingTime;

    private void OnEnable()
    {
        WaveManager.WaveStarted += BeginWave;
        WaveManager.ProgressChanged += OnProgressChanged;
        BeginWave();
    }

    private void OnDisable()
    {
        WaveManager.WaveStarted -= BeginWave;
        WaveManager.ProgressChanged -= OnProgressChanged;
        StopPatterns();
    }

    private void OnDestroy()
    {
        if (warningTilemap != null)
            Destroy(warningTilemap.transform.parent.gameObject);
        if (impactRenderer != null)
            Destroy(impactRenderer.gameObject);
        if (impactMesh != null)
            Destroy(impactMesh);
        if (impactMaterial != null)
            Destroy(impactMaterial);
    }

    private void BeginWave()
    {
        StopPatterns();
        WaveManager manager = WaveManager.Instance;
        if (tilemap == null || manager == null || !WaveManager.IsBattleActive ||
            manager.CurrentChapterNumber < startChapter ||
            (manager.CurrentChapterNumber == startChapter && manager.CurrentWaveNumber < startWave))
            return;

        player = FindAnyObjectByType<Player>();
        running = true;
        phase = Phase.Waiting;
        remainingTime = interval;
    }

    private void OnProgressChanged()
    {
        if (!WaveManager.IsBattleActive)
            StopPatterns();
    }

    private void StopPatterns()
    {
        running = false;
        ClearEffects();
        cells.Clear();
    }

    private void Update()
    {
        if (!running)
            return;

        if (!WaveManager.IsBattleActive || tilemap == null || !tilemap.isActiveAndEnabled ||
            (player != null && player.CurrentHealth <= 0f))
        {
            StopPatterns();
            return;
        }

        remainingTime -= Time.deltaTime;
        if (phase == Phase.Impact && impactMaterial != null)
            SetImpactProgress(1f - Mathf.Clamp01(remainingTime / impactDuration));
        if (remainingTime > 0f || Time.deltaTime <= 0f)
            return;

        ClearEffects();
        switch (phase)
        {
            case Phase.Waiting:
                if (SelectCells())
                {
                    PaintWarningTiles();
                    ShowEffects(warningCellPrefab);
                    phase = Phase.Warning;
                    remainingTime = warningDuration;
                }
                else
                {
                    remainingTime = interval;
                }
                break;

            case Phase.Warning:
                ShowImpactArea();
                ShowEffects(impactCellPrefab);
                if (damage > 0f && player != null)
                {
                    Vector3Int playerCell = tilemap.WorldToCell(player.transform.position);
                    if (tilemap.HasTile(playerCell) && cells.Contains(playerCell))
                        player.TakeDamage(damage);
                }
                phase = Phase.Impact;
                remainingTime = impactDuration;
                break;

            case Phase.Impact:
                cells.Clear();
                phase = Phase.Waiting;
                remainingTime = interval;
                break;
        }
    }

    private bool SelectCells()
    {
        cells.Clear();
        if (player == null || patterns == null || patterns.Length == 0)
            return false;

        Vector3Int playerCell = tilemap.WorldToCell(player.transform.position);
        int firstPattern = Random.Range(0, patterns.Length);
        for (int i = 0; i < patterns.Length; i++)
        {
            TilemapPatternDefinition pattern = patterns[(firstPattern + i) % patterns.Length];
            if (pattern == null)
                continue;

            FindCandidates(pattern, playerCell);
            if (candidates.Count == 0)
                continue;

            Vector3Int anchor = candidates[Random.Range(0, candidates.Count)];
            CollectCells(pattern, anchor);
            return cells.Count > 0;
        }

        return false;
    }

    private void FindCandidates(TilemapPatternDefinition pattern, Vector3Int playerCell)
    {
        candidates.Clear();
        candidateLineCoordinates.Clear();
        int radius = pattern.MaxDistance;
        int minSquared = pattern.MinDistance * pattern.MinDistance;
        int maxSquared = radius * radius;
        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                int distanceSquared = x * x + y * y;
                int offset = pattern.Shape == Shape.Horizontal ? y : x;
                int placementSquared = pattern.Shape == Shape.Custom ? distanceSquared : offset * offset;
                if (placementSquared < minSquared || distanceSquared > maxSquared)
                    continue;

                Vector3Int anchor = playerCell + new Vector3Int(x, y, 0);
                if (!tilemap.HasTile(anchor))
                    continue;

                bool valid = pattern.Shape == Shape.Custom
                    ? FitsMask(pattern, anchor)
                    : candidateLineCoordinates.Add(offset);
                if (valid)
                    candidates.Add(anchor);
            }
        }
    }

    private bool FitsMask(TilemapPatternDefinition pattern, Vector3Int anchor)
    {
        bool hasTile = false;
        foreach (Vector2Int offset in pattern.Cells)
        {
            if (tilemap.HasTile(anchor + new Vector3Int(offset.x, offset.y, 0)))
                hasTile = true;
            else if (!pattern.AllowPartialArea)
                return false;
        }
        return hasTile;
    }

    private void CollectCells(TilemapPatternDefinition pattern, Vector3Int anchor)
    {
        if (pattern.Shape == Shape.Custom)
        {
            foreach (Vector2Int offset in pattern.Cells)
            {
                Vector3Int cell = anchor + new Vector3Int(offset.x, offset.y, 0);
                if (tilemap.HasTile(cell))
                    cells.Add(cell);
            }
            return;
        }

        int axis = pattern.Shape == Shape.Horizontal ? 1 : 0;
        int start = anchor[axis] - (pattern.LineThickness - 1) / 2;
        int end = start + pattern.LineThickness;
        foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
        {
            if (cell.z == anchor.z && cell[axis] >= start && cell[axis] < end && tilemap.HasTile(cell))
                cells.Add(cell);
        }
    }

    private void PaintWarningTiles()
    {
        if (warningTiles == null || warningTiles.Length != 9 || warningTiles[4] == null ||
            warningTiles[4].sprite == null)
            return;

        if (warningTilemap == null)
            warningTilemap = CreateWarningTilemap();

        Vector3 cellSize = warningTilemap.layoutGrid.cellSize;
        Vector3 spriteSize = warningTiles[4].sprite.bounds.size;
        Matrix4x4 scale = Matrix4x4.Scale(new Vector3(cellSize.x / spriteSize.x, cellSize.y / spriteSize.y, 1f));
        var tiles = new TileChangeData[cells.Count * WarningSubdivisions * WarningSubdivisions];
        int index = 0;
        foreach (Vector3Int cell in cells)
        {
            // Subdivide each gameplay cell so even a one-cell-wide line has two visible borders.
            bool left = !cells.Contains(cell + Vector3Int.left);
            bool right = !cells.Contains(cell + Vector3Int.right);
            bool top = !cells.Contains(cell + Vector3Int.up);
            bool bottom = !cells.Contains(cell + Vector3Int.down);
            for (int y = 0; y < WarningSubdivisions; y++)
            {
                int row = y == 0 && bottom ? 2 : y == WarningSubdivisions - 1 && top ? 0 : 1;
                for (int x = 0; x < WarningSubdivisions; x++)
                {
                    int column = x == 0 && left ? 0 : x == WarningSubdivisions - 1 && right ? 2 : 1;
                    var position = new Vector3Int(cell.x * WarningSubdivisions + x,
                        cell.y * WarningSubdivisions + y, cell.z);
                    Tile tile = warningTiles[row * 3 + column] ?? warningTiles[4];
                    tiles[index++] = new TileChangeData(position, tile, Color.white, scale);
                }
            }
        }
        warningTilemap.SetTiles(tiles, ignoreLockFlags: true);
    }

    private Tilemap CreateWarningTilemap()
    {
        var gridObject = new GameObject("Warning Grid", typeof(Grid));
        gridObject.transform.SetParent(tilemap.transform, false);
        Grid grid = gridObject.GetComponent<Grid>();
        Vector3 sourceSize = tilemap.layoutGrid.cellSize;
        Vector3 sourceStep = sourceSize + tilemap.layoutGrid.cellGap;
        grid.cellSize = new Vector3(sourceStep.x / WarningSubdivisions,
            sourceStep.y / WarningSubdivisions, sourceSize.z);
        gridObject.transform.localPosition = tilemap.CellToLocal(Vector3Int.zero);

        var layer = new GameObject("Warning Tilemap", typeof(Tilemap), typeof(TilemapRenderer));
        layer.transform.SetParent(gridObject.transform, false);
        TilemapRenderer renderer = layer.GetComponent<TilemapRenderer>();
        if (tilemap.TryGetComponent(out TilemapRenderer floorRenderer))
        {
            renderer.sharedMaterial = floorRenderer.sharedMaterial;
            renderer.sortingLayerID = floorRenderer.sortingLayerID;
            renderer.sortingOrder = floorRenderer.sortingOrder + 1;
        }
        return layer.GetComponent<Tilemap>();
    }

    private void ShowImpactArea()
    {
        if (impactRenderer == null)
        {
            Shader shader = Resources.Load<Shader>("ExpandingHole");
            if (shader == null)
                return;

            var area = new GameObject("Impact Area", typeof(MeshFilter), typeof(MeshRenderer));
            area.transform.SetParent(tilemap.transform, false);
            impactMesh = new Mesh { name = "Tile Pattern Impact" };
            impactMesh.MarkDynamic();
            area.GetComponent<MeshFilter>().sharedMesh = impactMesh;

            impactMaterial = new Material(shader);
            impactRenderer = area.GetComponent<MeshRenderer>();
            impactRenderer.sharedMaterial = impactMaterial;
            if (tilemap.TryGetComponent(out TilemapRenderer floorRenderer))
            {
                impactRenderer.sortingLayerID = floorRenderer.sortingLayerID;
                impactRenderer.sortingOrder = floorRenderer.sortingOrder + 2;
            }
        }

        cells.RemoveWhere(cell => !tilemap.HasTile(cell));
        if (cells.Count == 0)
        {
            impactRenderer.enabled = false;
            return;
        }

        BuildImpactMesh(tilemap, cells, impactMesh);
        impactMaterial.SetColor("_Color", impactColor);
        impactMaterial.SetFloat("_Shape", roundImpact ? 1f : 0f);
        SetImpactProgress(0f);
        impactRenderer.enabled = true;
    }

    internal static void BuildImpactMesh(Tilemap tilemap, ICollection<Vector3Int> cells, Mesh mesh)
    {
        Vector2Int min = new Vector2Int(int.MaxValue, int.MaxValue);
        Vector2Int max = new Vector2Int(int.MinValue, int.MinValue);
        foreach (Vector3Int cell in cells)
        {
            var position = new Vector2Int(cell.x, cell.y);
            min = Vector2Int.Min(min, position);
            max = Vector2Int.Max(max, position);
        }

        Vector2 size = max - min + Vector2Int.one;
        var vertices = new List<Vector3>(cells.Count * 4);
        var uvs = new List<Vector2>(cells.Count * 4);
        var triangles = new List<int>(cells.Count * 6);
        foreach (Vector3Int cell in cells)
        {
            int first = vertices.Count;
            // All occupied cells share the UV space of the complete impact area.
            for (int y = 0; y <= 1; y++)
            {
                for (int x = 0; x <= 1; x++)
                {
                    var corner = new Vector3Int(cell.x + x, cell.y + y, cell.z);
                    vertices.Add(tilemap.CellToLocal(corner));
                    uvs.Add(new Vector2((corner.x - min.x) / size.x, (corner.y - min.y) / size.y));
                }
            }
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 1);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
    }

    private void SetImpactProgress(float progress)
    {
        impactMaterial.SetFloat(ImpactProgress, progress);
        float scale = Mathf.Lerp(1f, impactEndScale, progress);
        Transform area = impactRenderer.transform;
        area.localScale = new Vector3(scale, scale, 1f);
        Vector3 center = impactMesh.bounds.center;
        area.localPosition = new Vector3(center.x * (1f - scale), center.y * (1f - scale), 0f);
    }

    private void ShowEffects(GameObject prefab)
    {
        if (prefab == null)
            return;

        foreach (Vector3Int cell in cells)
        {
            if (tilemap.HasTile(cell))
            {
                effects.Add(Instantiate(prefab, tilemap.GetCellCenterWorld(cell),
                    tilemap.transform.rotation * prefab.transform.localRotation, tilemap.transform));
            }
        }
    }

    private void ClearEffects()
    {
        if (warningTilemap != null)
            warningTilemap.ClearAllTiles();

        foreach (GameObject effect in effects)
        {
            if (effect != null)
                Destroy(effect);
        }
        effects.Clear();
    }
}
