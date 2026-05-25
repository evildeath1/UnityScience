using System;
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

        // —— Step 4: 烘焙预算 —— 处理 LRU 队列里 Ready=false 的条目
        bakeSw.Restart();
        if (obstacleProvider != null && goalSource != null && goalSource.GoalCount > 0)
        {
            ProcessBakeBudget(config.bakeBudgetMsPerFrame);
        }
        bakeSw.Stop();
        stats.BakeMs = (float)bakeSw.Elapsed.TotalMilliseconds;

        // —— Step 5: 流场采样 —— 写 PrefVel
        if (goalSource != null && goalSource.GoalCount > 0)
        {
            float chunkSize = config.cellsPerChunk * config.flowFieldCellSize;
            for (int i = 0; i < count; i++)
            {
                int goalId = agents.GoalId[i];
                if (goalId < 0 || goalId >= goalSource.GoalCount)
                {
                    if (goalId != -1) stats.UnknownGoals++;
                    agents.PrefVel[i] = Vector2.zero;
                    continue;
                }
                Vector2 pos = agents.Pos[i];
                Vector2Int chunkCoord = new Vector2Int(
                    Mathf.FloorToInt(pos.x / chunkSize),
                    Mathf.FloorToInt(pos.y / chunkSize));
                int goalVersion = goalSource.GetGoalVersion(goalId);
                var grid = flowCache.TryGet(chunkCoord, goalId, goalVersion, frameCounter);
                if (grid == null || !grid.Ready)
                {
                    // 入队烘焙；本帧拿不到 PrefVel
                    EnqueueBake(chunkCoord, goalId, goalVersion);
                    stats.LruThrash++;
                    agents.PrefVel[i] = Vector2.zero;
                    continue;
                }
                // 真实目标点（用于 arrival 判定 + 流场退化兜底）
                Vector2 goalWorld = goalSource.GetGoalPosition(goalId);
                Vector2 toGoal = goalWorld - pos;
                float distToGoal = toGoal.magnitude;

                // 到达半径内：完全停下，仍保留位置/半径让其他 agent 把它当 obstacle 绕开
                if (distToGoal <= config.arrivalRadius)
                {
                    agents.PrefVel[i] = Vector2.zero;
                    agents.Arrived[i] = true;
                    continue;
                }
                agents.Arrived[i] = false;

                // 取流场方向；目标 cell / 边界 / 不可达让 Sample 返回 0 时回退到指向真实目标
                Vector2 dir = grid.Sample(pos);
                if (dir.sqrMagnitude < 1e-6f) dir = toGoal;
                if (dir.sqrMagnitude < 1e-6f) { agents.PrefVel[i] = Vector2.zero; continue; }

                // 接近区 [arrivalRadius, 2*arrivalRadius] 内线性减速，避免全速冲撞挤压
                float speedFactor = Mathf.Clamp01((distToGoal - config.arrivalRadius) / config.arrivalRadius);
                agents.PrefVel[i] = dir.normalized * agents.MaxSpeed[i] * speedFactor;
            }
        }

        // —— Step 6 & 7: KNN 查询 + ORCA 求解 ——
        orcaSw.Restart();
        BuildNeighborsAndSolve(dt);
        // ORCA 后的位置纠正层：仅对已重叠 agent 叠加分离速度，补救 ORCA 在 PrefVel=0 + 多邻居夹击下的 0 速兜底
        ApplySeparation();
        orcaSw.Stop();
        stats.OrcaMs = (float)orcaSw.Elapsed.TotalMilliseconds;

        // —— Step 8: PushResults ——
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

    // ----- 烘焙队列：FIFO，按 (chunkCoord, goalId, goalVersion) 三元组 -----
    private readonly System.Collections.Generic.Queue<(Vector2Int chunkCoord, int goalId, int goalVersion)> bakeQueue
        = new System.Collections.Generic.Queue<(Vector2Int, int, int)>(16);

    private void EnqueueBake(Vector2Int chunkCoord, int goalId, int goalVersion)
    {
        // 简单去重：仅当 cache 不在烘焙中再入队（cache 里若已有 Ready=false 槽则跳过）
        if (flowCache.TryGet(chunkCoord, goalId, goalVersion, frameCounter) != null) return;
        bakeQueue.Enqueue((chunkCoord, goalId, goalVersion));
    }

    private void ProcessBakeBudget(float budgetMs)
    {
        // 简化：每帧从队列取一个 chunk 烘焙；budgetMs 全部给它（baker 自己会截断）
        if (bakeQueue.Count == 0) return;
        if (baker.InProgress) { baker.ProcessBudgetMs(budgetMs); return; }

        var item = bakeQueue.Dequeue();
        var grid = flowCache.Acquire(item.chunkCoord, item.goalId, item.goalVersion, frameCounter);

        if (!obstacleProvider.TryGetChunk(item.chunkCoord, obstacleMaskScratch))
        {
            // 全可走
            for (int i = 0; i < obstacleMaskScratch.Length; i++) obstacleMaskScratch[i] = 0;
            stats.MissingObstacleChunk++;
        }

        Vector2 goalWorld = goalSource.GetGoalPosition(item.goalId);
        baker.StartBake(grid, obstacleMaskScratch, goalWorld);
        baker.ProcessBudgetMs(budgetMs);
    }

    private void BuildNeighborsAndSolve(float dt)
    {
        int count = agents.Count;
        if (count == 0) return;

        for (int i = 0; i < count; i++)
        {
            byte tier = agents.LodTier[i];
            if (tier == LodPolicy.Far)
            {
                agents.NewVel[i] = OrcaMath.ClampLength(agents.PrefVel[i], agents.MaxSpeed[i]);
                continue;
            }

            // Mid 档时间切片：不在轮次的 agent 用上次 NewVel
            if (tier == LodPolicy.Mid &&
                (i % Mathf.Max(1, config.midTimeSliceFrames)) != (frameCounter % Mathf.Max(1, config.midTimeSliceFrames)))
            {
                // 保留上次 NewVel（不变）
                continue;
            }

            int maxNeighbors = (tier == LodPolicy.Near) ? config.maxNeighborsNear : config.maxNeighborsMid;

            int[] candidates = neighborGrid.QueryCircle(agents.Pos[i], config.agentNeighborRadius, out int candCount);
            int nUsed = 0;
            for (int k = 0; k < candCount && nUsed < maxNeighbors; k++)
            {
                int j = candidates[k];
                if (j == i) continue;
                float dx = agents.Pos[j].x - agents.Pos[i].x;
                float dy = agents.Pos[j].y - agents.Pos[i].y;
                float r = config.agentNeighborRadius;
                if (dx * dx + dy * dy > r * r) continue;

                neighborPosScratch[nUsed]    = agents.Pos[j];
                neighborVelScratch[nUsed]    = agents.NewVel[j]; // 用 NewVel 保持 ORCA 互惠
                neighborRadiusScratch[nUsed] = agents.Radius[j];
                nUsed++;
            }
            stats.NeighborTotal += nUsed;

            agents.NewVel[i] = orca.Solve(
                agents.Pos[i], agents.PrefVel[i],
                agents.Radius[i], agents.MaxSpeed[i],
                neighborPosScratch, neighborVelScratch, neighborRadiusScratch, nUsed,
                config.timeHorizonAgent, dt);
        }
    }

    /// <summary>
    /// 位置纠正层：对已重叠（dist &lt; combinedRadius）的 agent 对叠加分离速度。
    /// 用于补救 ORCA 在 PrefVel=0 + 多邻居夹击场景下的零速度兜底，以及流场把多 agent 推向同一目标 cell 后的堆叠。
    /// 仅修正"已重叠"，不破坏 ORCA 的预测避让方向。
    /// </summary>
    private void ApplySeparation()
    {
        int count = agents.Count;
        float strength = config.separationStrength;
        if (strength <= 0f) return;

        for (int i = 0; i < count; i++)
        {
            if (agents.LodTier[i] == LodPolicy.Far) continue;

            int[] cands = neighborGrid.QueryCircle(agents.Pos[i], config.agentNeighborRadius, out int candCount);
            Vector2 push = Vector2.zero;
            for (int k = 0; k < candCount; k++)
            {
                int j = cands[k];
                if (j == i) continue;
                Vector2 diff = agents.Pos[i] - agents.Pos[j];
                float distSq = diff.sqrMagnitude;
                float combined = agents.Radius[i] + agents.Radius[j];
                if (distSq >= combined * combined || distSq < 1e-8f) continue;
                float dist = Mathf.Sqrt(distSq);
                push += diff / dist * (combined - dist) * strength;
            }
            if (push.sqrMagnitude > 0f)
                agents.NewVel[i] = OrcaMath.ClampLength(agents.NewVel[i] + push, agents.MaxSpeed[i]);
        }
    }
}
