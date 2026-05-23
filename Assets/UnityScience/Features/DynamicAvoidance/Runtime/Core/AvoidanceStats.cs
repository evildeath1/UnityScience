/// <summary>
/// 单帧调试与性能统计。AvoidanceManager.GetStats() 返回内部实例的拷贝快照。
/// </summary>
public struct AvoidanceStats
{
    /// <summary>当前活跃 agent 数量</summary>
    public int   AgentCount;

    /// <summary>Near LOD 档 agent 数（距相机 ≤ lodNearRadius）</summary>
    public int   NearCount;

    /// <summary>Mid LOD 档 agent 数（lodNearRadius < 距离 ≤ lodMidRadius）</summary>
    public int   MidCount;

    /// <summary>Far LOD 档 agent 数（距相机 > lodMidRadius，不参与 ORCA）</summary>
    public int   FarCount;

    /// <summary>本帧找到的邻居总数（所有 agent 邻接关系求和）</summary>
    public int   NeighborTotal;

    /// <summary>AgentCount 超 maxAgents 被截断的数量</summary>
    public int   OverflowAgents;

    /// <summary>GoalId 无效的 agent 数（无对应 IGoalSource 数据）</summary>
    public int   UnknownGoals;

    /// <summary>本帧因 LRU 容量不足拿不到流场的次数</summary>
    public int   LruThrash;

    /// <summary>LP2 失败回退 LP3 的次数</summary>
    public int   OrcaFallbacks;

    /// <summary>IObstacleProvider.TryGetChunk 返回 false 的次数</summary>
    public int   MissingObstacleChunk;

    /// <summary>整帧 Tick 耗时（毫秒）</summary>
    public float TickMs;

    /// <summary>流场烘焙耗时（毫秒）</summary>
    public float BakeMs;

    /// <summary>ORCA 求解耗时（毫秒）</summary>
    public float OrcaMs;

    /// <summary>LRU 缓存命中率 [0..1]</summary>
    public float LruHitRate;
}
