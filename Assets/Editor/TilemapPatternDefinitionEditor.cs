using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TilemapPatternDefinition))]
public sealed class TilemapPatternDefinitionEditor : Editor
{
    private int gridRadius = 4;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        SerializedProperty shape = serializedObject.FindProperty("shape");
        EditorGUILayout.LabelField("Pattern Area", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(shape);
        if (shape.enumValueIndex == (int)TilemapPatternDefinition.PatternShape.Custom)
        {
            DrawMask(serializedObject.FindProperty("cells"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("allowPartialArea"),
                new GUIContent("Clip at Map Edge", "Keep the valid tiles when the mask crosses the floor edge."));
        }
        else
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lineThickness"));
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Placement Near Player", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("minDistance"), new GUIContent("Min Distance (Tiles)"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("maxDistance"), new GUIContent("Max Distance (Tiles)"));

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawMask(SerializedProperty cells)
    {
        gridRadius = EditorGUILayout.IntSlider("Visible Grid Radius", gridRadius, 2, 7);
        int extent = gridRadius;
        for (int i = 0; i < cells.arraySize; i++)
        {
            Vector2Int position = cells.GetArrayElementAtIndex(i).vector2IntValue;
            extent = Mathf.Max(extent, Mathf.Abs(position.x), Mathf.Abs(position.y));
        }
        extent = Mathf.Min(extent, 7);

        int side = extent * 2 + 1;
        float size = Mathf.Clamp((EditorGUIUtility.currentViewWidth - 50f) / side - 3f, 12f, 28f);
        for (int y = extent; y >= -extent; y--)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                for (int x = -extent; x <= extent; x++)
                {
                    var position = new Vector2Int(x, y);
                    int index = IndexOf(cells, position);
                    bool origin = position == Vector2Int.zero;
                    Color previousColor = GUI.backgroundColor;
                    GUI.backgroundColor = index >= 0 ? new Color(1f, 0.36f, 0.3f) : previousColor;
                    bool clicked = GUILayout.Button(new GUIContent(origin ? "+" : "", $"({x}, {y})"),
                        GUILayout.Width(size), GUILayout.Height(size));
                    GUI.backgroundColor = previousColor;
                    if (!clicked)
                        continue;

                    if (index >= 0)
                        cells.DeleteArrayElementAtIndex(index);
                    else
                    {
                        int newIndex = cells.arraySize;
                        cells.arraySize++;
                        cells.GetArrayElementAtIndex(newIndex).vector2IntValue = position;
                    }
                }
                GUILayout.FlexibleSpace();
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("3 × 3"))
            {
                cells.arraySize = 9;
                for (int i = 0; i < 9; i++)
                    cells.GetArrayElementAtIndex(i).vector2IntValue = new Vector2Int(i % 3 - 1, i / 3 - 1);
            }

            if (GUILayout.Button("Clear"))
                cells.ClearArray();
        }
        EditorGUILayout.LabelField($"{cells.arraySize} active tiles · + marks the anchor", EditorStyles.miniLabel);
        if (cells.arraySize == 0)
            EditorGUILayout.HelpBox("Select at least one tile to use this pattern.", MessageType.Info);
    }

    private static int IndexOf(SerializedProperty cells, Vector2Int position)
    {
        for (int i = 0; i < cells.arraySize; i++)
        {
            if (cells.GetArrayElementAtIndex(i).vector2IntValue == position)
                return i;
        }
        return -1;
    }
}
