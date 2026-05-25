using UnityEngine;

/// <summary>
/// 避障系统全局配置，以 ScriptableObject 形式存储。
/// 包含容量、LOD 距离、流场、ORCA 等所有可调参数。
/// </summary>
[CreateAssetMenu(fileName = "AvoidanceConfig", menuName = "UnityScience/Avoidance/Config")]
public sealed class AvoidanceConfig : ScriptableObject
{
    [Header("Agent 容量")]
    [Tooltip("同屏 agent 上限；超过会被截断")]
    public int   maxAgents          = 2048;

    [Tooltip("ORCA 邻居查询半径（米）")]
    public float agentNeighborRadius = 4f;

    [Tooltip("Near 档每 agent 最多看多少邻居")]
    public int   maxNeighborsNear    = 12;

    [Tooltip("Mid 档每 agent 最多看多少邻居")]
    public int   maxNeighborsMid     = 6;

    [Header("LOD")]
    [Tooltip("距相机 ≤ 此距离视为 Near：跑 ORCA + 完整邻居")]
    public float lodNearRadius       = 20f;

    [Tooltip("距相机 ≤ 此距离视为 Mid：稀疏 ORCA + 时间切片")]
    public float lodMidRadius        = 60f;

    [Tooltip("Mid 档时间切片帧数：每 T 帧轮一次 ORCA")]
    public int   midTimeSliceFrames  = 2;

    [Header("Flow Field")]
    [Tooltip("每 chunk 一边的 cell 数（必须与 IObstacleProvider.CellsPerChunk 一致）")]
    public int   cellsPerChunk         = 64;

    [Tooltip("每 cell 的世界尺寸（米）")]
    public float flowFieldCellSize     = 0.5f;

    [Tooltip("LRU 缓存容量（条目数 = 流场张数）")]
    public int   flowFieldCacheSize    = 8;

    [Tooltip("每帧烘焙预算（毫秒）")]
    public float bakeBudgetMsPerFrame  = 1.0f;

    [Header("ORCA")]
    [Tooltip("agent 与 agent 的预测时间窗口（秒）")]
    public float timeHorizonAgent      = 1.5f;

    [Tooltip("agent 与障碍物的预测时间窗口（秒）")]
    public float timeHorizonObstacle   = 0.5f;

    [Header("到达 / 分离")]
    [Tooltip("agent 距真实目标点小于此距离视为已到达：PrefVel=0 但仍作为邻居参与避让，让后到者环形堆积")]
    public float arrivalRadius         = 1.0f;

    [Tooltip("位置纠正层强度：重叠时叠加到 NewVel 上的分离速度大小 = (combinedRadius - dist) * strength")]
    public float separationStrength    = 5.0f;
}
