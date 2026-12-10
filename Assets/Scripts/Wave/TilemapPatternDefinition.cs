using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "TilePattern", menuName = "Wave/Tile Pattern")]
public sealed class TilemapPatternDefinition : ScriptableObject
{
    public enum PatternShape { Custom, Horizontal, Vertical }

    [SerializeField] private PatternShape shape;
    [SerializeField, Range(1, 15)] private int lineThickness = 1;
    [SerializeField] private List<Vector2Int> cells = new List<Vector2Int> { Vector2Int.zero };
    [SerializeField] private bool allowPartialArea;

    [SerializeField, Range(0, 20)] private int minDistance = 1;
    [SerializeField, Range(0, 20)] private int maxDistance = 3;

    public PatternShape Shape => shape;
    public int LineThickness => lineThickness;
    public IReadOnlyList<Vector2Int> Cells => cells;
    public bool AllowPartialArea => allowPartialArea;
    public int MinDistance => Mathf.Min(minDistance, maxDistance);
    public int MaxDistance => maxDistance;
}
