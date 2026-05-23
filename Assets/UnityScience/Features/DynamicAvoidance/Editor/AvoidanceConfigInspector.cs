using UnityEditor;
using UnityEngine;

/// <summary>
/// AvoidanceConfig 的自定义检视面板。
/// 显示派生统计信息（Chunk 尺寸、LRU 内存估算、邻居 buffer 总数）及配置验证警告。
/// </summary>
[CustomEditor(typeof(AvoidanceConfig))]
public class AvoidanceConfigInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var cfg = (AvoidanceConfig)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("派生统计", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Chunk size (m):", $"{cfg.cellsPerChunk * cfg.flowFieldCellSize:F1}");
        long flowMemBytes = (long)cfg.flowFieldCacheSize * cfg.cellsPerChunk * cfg.cellsPerChunk * 9L;
        EditorGUILayout.LabelField("流场 LRU 估算内存:", $"{flowMemBytes / 1024f:F1} KB");
        EditorGUILayout.LabelField("Near 邻居 buffer 总数:", $"{cfg.maxAgents * cfg.maxNeighborsNear}");

        if (cfg.lodMidRadius < cfg.lodNearRadius)
            EditorGUILayout.HelpBox("lodMidRadius 必须 ≥ lodNearRadius", MessageType.Error);
        if (cfg.maxNeighborsMid > cfg.maxNeighborsNear)
            EditorGUILayout.HelpBox("maxNeighborsMid 通常 ≤ maxNeighborsNear", MessageType.Warning);
    }
}
