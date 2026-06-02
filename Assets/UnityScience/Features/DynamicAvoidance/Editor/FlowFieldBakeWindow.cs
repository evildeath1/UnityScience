using UnityEditor;
using UnityEngine;

/// <summary>
/// 流场烘焙测试窗口。
/// 用于手动验证 FlowFieldGrid 和 FlowFieldBaker 的烘焙逻辑。
/// 提供参数控制（cells/side、cell size、目标坐标）和性能测量。
/// </summary>
public sealed class FlowFieldBakeWindow : EditorWindow
{
    [MenuItem("Tools/UnityScience/DynamicAvoidance/Flow Field Bake Tester")]
    public static void Open() => GetWindow<FlowFieldBakeWindow>("Flow Field Bake");

    private int cellsPerSide = 32;
    private float cellSize = 1f;
    private Vector2 goalWorld = new Vector2(15.5f, 15.5f);
    private FlowFieldGrid lastGrid;
    private float lastBakeMs;

    void OnGUI()
    {
        cellsPerSide = EditorGUILayout.IntField("Cells/Side", cellsPerSide);
        cellSize     = EditorGUILayout.FloatField("Cell Size",  cellSize);
        goalWorld    = EditorGUILayout.Vector2Field("Goal World", goalWorld);

        if (GUILayout.Button("Bake (empty mask)"))
        {
            var grid = new FlowFieldGrid(cellsPerSide, cellSize);
            grid.ResetForBake(new Vector2Int(0, 0), 0, 0);
            var baker = new FlowFieldBaker();
            var mask = new byte[cellsPerSide * cellsPerSide];

            var sw = System.Diagnostics.Stopwatch.StartNew();
            baker.StartBake(grid, mask, goalWorld);
            baker.ProcessBudgetMs(1000f); // 一次跑完
            sw.Stop();

            lastGrid = grid;
            lastBakeMs = (float)sw.Elapsed.TotalMilliseconds;
        }

        if (lastGrid != null)
        {
            EditorGUILayout.LabelField($"Bake: {lastBakeMs:F2} ms");
            EditorGUILayout.LabelField($"Reachable cells: {CountReachable(lastGrid)} / {cellsPerSide * cellsPerSide}");
        }
    }

    private static int CountReachable(FlowFieldGrid g)
    {
        int c = 0;
        for (int i = 0; i < g.Reachable.Length; i++) if (g.Reachable[i]) c++;
        return c;
    }
}
