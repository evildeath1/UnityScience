using UnityEngine;

/// <summary>
/// 避障调试渲染：可挂在任意 GameObject 上，OnDrawGizmos 画流场箭头 / agent 邻居，
/// OnGUI 画帧开销 overlay。
/// </summary>
public sealed class DebugRenderer : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("外部装配层赋值")]
    public AvoidanceManager Manager;

    [Header("Gizmo 开关")]
    public bool ShowFlowFieldArrows = true;
    public bool ShowAgentRadii      = true;
    public bool ShowNeighborLinks   = false;

    [Header("Overlay 开关")]
    public bool ShowOverlay = true;

    void OnGUI()
    {
        if (!ShowOverlay || Manager == null) return;
        var stats = Manager.GetStats();
        var rect = new Rect(10f, 10f, 320f, 220f);
        GUI.Box(rect, "");
        GUILayout.BeginArea(rect);
        GUILayout.Label($"Agents: {stats.AgentCount}  (Near {stats.NearCount} / Mid {stats.MidCount} / Far {stats.FarCount})");
        GUILayout.Label($"Overflow: {stats.OverflowAgents}");
        GUILayout.Label($"Tick: {stats.TickMs:F2} ms");
        GUILayout.Label($"  - Bake: {stats.BakeMs:F2} ms");
        GUILayout.Label($"  - ORCA: {stats.OrcaMs:F2} ms");
        GUILayout.Label($"Neighbors total: {stats.NeighborTotal}");
        GUILayout.Label($"LRU thrash: {stats.LruThrash}");
        GUILayout.Label($"Unknown goals: {stats.UnknownGoals}");
        GUILayout.Label($"ORCA fallbacks: {stats.OrcaFallbacks}");
        GUILayout.Label($"Missing obstacle chunk: {stats.MissingObstacleChunk}");
        GUILayout.EndArea();
    }

    // Gizmo 需要访问 AvoidanceManager 内部的 SoA / flow field 数据。
    // 当前 AvoidanceManager 没暴露访问器；先留空，等后续 PR 开 internal 访问器。
    void OnDrawGizmos()
    {
        if (Manager == null) return;
        // TODO(后续 PR): 暴露 AvoidanceManager 的 internal 访问器供 Gizmo 用。
    }
}
