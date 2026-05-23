using System.Diagnostics;
using UnityEngine;

/// <summary>
/// DynamicAvoidance Feature 的唯一对外门面。外部宿主调 Tick 驱动整套流水线。
/// </summary>
public sealed class AvoidanceManager
{
    private readonly AvoidanceConfig   config;
    private readonly AgentData         agents;
    private readonly AgentNeighborGrid neighborGrid;
    private readonly FlowFieldCache    flowCache;
    private readonly FlowFieldBaker    baker;
    private readonly OrcaSolver        orca;
    private readonly LodPolicy         lod;
    private          AvoidanceStats    stats;
    private          int               frameCounter;

    private IAgentProvider    agentProvider;
    private IObstacleProvider obstacleProvider;
    private IGoalSource       goalSource;

    // 烘焙时复用的 mask buffer
    private readonly byte[] obstacleMaskScratch;

    // ORCA 输入复用 buffer（每 agent 多个邻居数据打包传 OrcaSolver）
    private readonly Vector2[] neighborPosScratch;
    private readonly Vector2[] neighborVelScratch;
    private readonly float[]   neighborRadiusScratch;

    private readonly Stopwatch tickSw = new Stopwatch();
    private readonly Stopwatch bakeSw = new Stopwatch();
    private readonly Stopwatch orcaSw = new Stopwatch();

    public AvoidanceManager(AvoidanceConfig config)
    {
        this.config = config;

        // 邻居网格大小取一个保守的世界范围：lodMidRadius * 2 + 一个 chunk 余量
        float worldExtent = (config.lodMidRadius + config.cellsPerChunk * config.flowFieldCellSize) * 2f;
        float cellSize    = Mathf.Max(0.5f, config.agentNeighborRadius);

        agents       = new AgentData(config.maxAgents, config.maxNeighborsNear);
        neighborGrid = new AgentNeighborGrid(worldExtent, worldExtent, cellSize, config.maxAgents);
        flowCache    = new FlowFieldCache(config.flowFieldCacheSize, config.cellsPerChunk, config.flowFieldCellSize);
        baker        = new FlowFieldBaker();
        orca         = new OrcaSolver(config.maxNeighborsNear);
        lod          = new LodPolicy(config.lodNearRadius, config.lodMidRadius);

        obstacleMaskScratch   = new byte[config.cellsPerChunk * config.cellsPerChunk];
        neighborPosScratch    = new Vector2[config.maxNeighborsNear];
        neighborVelScratch    = new Vector2[config.maxNeighborsNear];
        neighborRadiusScratch = new float[config.maxNeighborsNear];
    }

    public void SetAgentProvider(IAgentProvider p)       => agentProvider    = p;
    public void SetObstacleProvider(IObstacleProvider p) => obstacleProvider = p;
    public void SetGoalSource(IGoalSource g)             => goalSource        = g;

    public AvoidanceStats GetStats() => stats;

    public void RequestRebakeChunk(Vector2Int chunkCoord)
    {
        // 标记该 chunk 下所有 goalId 的缓存为待重烘焙。
        // 当前为占位空实现：LRU 配合 IGoalSource.GetGoalVersion 已经能在目标变更时驱逐缓存；
        // 动态障碍触发需要后续 PR 扩展 cache 的"按 chunkCoord 失效"语义。
    }

    public void InvalidateGoal(int goalId)
    {
        flowCache.InvalidateGoal(goalId);
    }

    public void Tick(float dt, Vector2 cameraCenter)
    {
        if (agentProvider == null) return;

        tickSw.Restart();
        stats = default;
        frameCounter++;

        // —— Step 1: PullSnapshot ——
        int requested = agentProvider.AgentCount;
        int count     = Mathf.Min(requested, agents.Capacity);
        agents.Count      = count;
        stats.AgentCount  = count;
        stats.OverflowAgents = Mathf.Max(0, requested - count);

        if (count > 0)
        {
            var writer = new AgentSnapshotWriter(
                agents.Pos.AsSpan(0, count),
                agents.PrefVel.AsSpan(0, count),
                agents.Radius.AsSpan(0, count),
                agents.MaxSpeed.AsSpan(0, count),
                agents.GoalId.AsSpan(0, count),
                count);
            agentProvider.PullSnapshot(writer);
        }

        // —— Step 2: LOD 分级 ——
        for (int i = 0; i < count; i++)
        {
            byte tier = lod.Classify(agents.Pos[i], cameraCenter);
            agents.LodTier[i] = tier;
            if (tier == LodPolicy.Near)     stats.NearCount++;
            else if (tier == LodPolicy.Mid) stats.MidCount++;
            else                            stats.FarCount++;
        }

        // —— Step 3: 重建邻居网格 ——
        neighborGrid.Clear();
        for (int i = 0; i < count; i++)
        {
            if (agents.LodTier[i] == LodPolicy.Far) continue;
            neighborGrid.Insert(i, agents.Pos[i]);
        }

        // Step 4-7 由 Task 14 完成

        // —— Step 8: PushResults（暂时把 PrefVel 当 NewVel） ——
        for (int i = 0; i < count; i++) agents.NewVel[i] = agents.PrefVel[i];

        if (count > 0)
        {
            var reader = new AgentResultReader(
                agents.NewVel.AsSpan(0, count),
                agents.LodTier.AsSpan(0, count),
                count);
            agentProvider.PushResults(reader);
        }

        tickSw.Stop();
        stats.TickMs = (float)tickSw.Elapsed.TotalMilliseconds;
    }
}
