using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class WaveCoverLayout : MonoBehaviour
{
    [SerializeField] private Tilemap floor;
    [SerializeField] private WaveCover template;
    [SerializeField] private Transform player;
    [SerializeField, Min(0)] private int edgeMargin = 3;
    [SerializeField, Min(0)] private int count = 6;
    private readonly List<GameObject> placed = new();

    private void OnEnable()
    {
        WaveManager.WaveStarted += Rebuild;
        WaveManager.ProgressChanged += UpdateVisibility;
    }
    private void OnDisable()
    {
        WaveManager.WaveStarted -= Rebuild;
        WaveManager.ProgressChanged -= UpdateVisibility;
    }
    private void UpdateVisibility()
    {
        foreach (GameObject cover in placed)
            cover.SetActive(WaveManager.IsBattleActive);
    }
    private void Rebuild()
    {
        foreach (GameObject cover in placed)
        {
            cover.SetActive(false);
            Destroy(cover);
        }
        placed.Clear();
        Camera cam = Camera.main;
        if (!cam || !floor || !template) return;
        var candidates = new List<Vector3Int>();
        Vector3Int pad = new Vector3Int(edgeMargin, edgeMargin, 0);
        BoundsInt bounds = floor.cellBounds;
        foreach (Vector3Int cell in bounds.allPositionsWithin)
        {
            Vector3Int low = cell - pad, high = cell + pad;
            if (!bounds.Contains(low) || !bounds.Contains(high) || !floor.HasTile(cell)) continue;
            Vector3 min = cam.WorldToViewportPoint(floor.CellToWorld(low));
            Vector3 max = cam.WorldToViewportPoint(floor.CellToWorld(high + new Vector3Int(1, 1, 0)));
            if (min.z <= 0 || min.x < 0 || min.y < 0 || max.x > 1 || max.y > 1) continue;
            Vector3 center = floor.GetCellCenterWorld(cell);
            if ((center - player.position).sqrMagnitude >= 4f) candidates.Add(cell);
        }
        while (placed.Count < count && candidates.Count > 0)
        {
            Vector3Int cell = candidates[Random.Range(0, candidates.Count)];
            candidates.RemoveAll(candidate => Mathf.Abs(cell.x - candidate.x) <= 1 && Mathf.Abs(cell.y - candidate.y) <= 1);
            Vector3 center = floor.GetCellCenterWorld(cell);
            if (Physics2D.OverlapBox(center, floor.cellSize * 0.9f, 0)) continue;
            GameObject cover = Instantiate(template.gameObject, center, Quaternion.identity, transform);
            cover.SetActive(true);
            placed.Add(cover);
        }
        Physics2D.SyncTransforms();
    }
}
