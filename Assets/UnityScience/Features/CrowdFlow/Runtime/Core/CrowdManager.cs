using UnityEngine;

/// <summary>
/// CrowdFlow 唯一对外门面：持有单位池 + 整图代价场 + 每目标流场 + 均匀网格，按固定管线驱动
/// 约 2000 单位共享少数目标的寻路避障，支持高频动态地形与移动障碍。纯 C# 逻辑（不挂 MonoBehaviour），
/// 由外部宿主每帧调 <see cref="Tick"/>。运行时零 GC 分配，全 CPU、无 GPU 回读（WebGL 友好）。
///
/// 每帧管线：脏标记重烘(预算切片) → LOD 分级 → 重建网格 → 流场采样+分离+积分 → 软体推开 → 沿墙滑动 → 边界钳制。
/// </summary>
public sealed class CrowdManager
{
    private readonly CrowdFlowConfig cfg;
    private readonly CrowdGridSpace space;
    private readonly CrowdAgents agents;
    private readonly CrowdCostField costField;
    private readonly CrowdGrid neighborGrid;
    private readonly CrowdLodPolicy lod;
    private readonly CrowdFlowFieldBaker baker;
    private readonly CrowdClearanceField clearance;
    private readonly CrowdMovingObstacle[] movingObstacles;

    private readonly CrowdFlowField[] fields;   // 按 goalId 索引，长度 = maxGoals
    private readonly Vector2[] goalPositions;
    private readonly bool[] goalActive;
    private int nextGoalCursor;                  // 烘焙轮转游标

    private readonly Vector2[] prevPos;          // 沿墙滑动用：本帧移动前的位置快照

    private float maxAgentRadius;
    private CrowdStats stats;

    private readonly System.Diagnostics.Stopwatch tickSw  = new System.Diagnostics.Stopwatch();
    private readonly System.Diagnostics.Stopwatch bakeSw  = new System.Diagnostics.Stopwatch();
    private readonly System.Diagnostics.Stopwatch avoidSw = new System.Diagnostics.Stopwatch();

    public CrowdManager(CrowdFlowConfig config)
    {
        cfg = config;
        space = config.BuildGridSpace();
        agents = new CrowdAgents(config.maxAgents);
        costField = new CrowdCostField(space);
        lod = new CrowdLodPolicy(config.lodNearRadius, config.lodMidRadius);
        baker = new CrowdFlowFieldBaker(space.CellCount);
        clearance = new CrowdClearanceField(space);
        movingObstacles = new CrowdMovingObstacle[Mathf.Max(1, config.maxMovingObstacles)];

        int goals = Mathf.Max(1, config.maxGoals);
        fields = new CrowdFlowField[goals];
        for (int g = 0; g < goals; g++) fields[g] = new CrowdFlowField(space, g);
        goalPositions = new Vector2[goals];
        goalActive = new bool[goals];

        prevPos = new Vector2[agents.Capacity];
        maxAgentRadius = config.defaultAgentRadius;

        // 邻居网格：cell 取分离半径与"两单位半径和"的较大者，保证 3×3 邻域覆盖所有交互
        float cell = Mathf.Max(config.separationRadius, config.defaultAgentRadius * 2f);
        neighborGrid = new CrowdGrid(space.OriginX, space.OriginY, space.WorldWidth, space.WorldHeight,
            cell, agents.Capacity);
    }

    // ---------- 对外访问器 ----------
    public CrowdAgents Agents => agents;
    public CrowdGridSpace Space => space;
    public int Capacity => agents.Capacity;
    public int AliveCount => agents.AliveCount;
    public CrowdStats GetStats() => stats;

    public bool IsAlive(int i) => agents.Alive[i];
    public Vector2 GetPosition(int i) => agents.Positions[i];
    public void SetPosition(int i, Vector2 p) { if (agents.Alive[i]) agents.Positions[i] = p; }

    /// <summary>生成单位（半径/速度 ≤0 时用配置默认值）。返回槽位索引；池满返回 -1。</summary>
    public int Spawn(Vector2 pos, int goalId = 0, float radius = -1f, float maxSpeed = -1f)
    {
        float r = radius > 0f ? radius : cfg.defaultAgentRadius;
        float s = maxSpeed > 0f ? maxSpeed : cfg.defaultMaxSpeed;
        int idx = agents.Spawn(pos, r, s, goalId);
        if (idx >= 0 && r > maxAgentRadius) maxAgentRadius = r;
        return idx;
    }

    public void Despawn(int i) => agents.Despawn(i);
    public void Clear() => agents.Clear();

    // ---------- 目标 ----------
    /// <summary>设置/更新一个共享目标的世界坐标（同时激活该目标）。目标移动会触发其流场重烘。</summary>
    public void SetGoal(int goalId, Vector2 worldPos)
    {
        if (goalId < 0 || goalId >= fields.Length) return;
        goalPositions[goalId] = worldPos;
        goalActive[goalId] = true;
    }

    public void DeactivateGoal(int goalId)
    {
        if (goalId >= 0 && goalId < fields.Length) goalActive[goalId] = false;
    }

    // ---------- 障碍（CPU 权威，可运行时高频修改）----------
    public CrowdCostField CostField => costField;
    public void LoadObstacles(ICrowdObstacleSource source) => costField.LoadFrom(source);
    public void SetBlockedCell(int cx, int cy, bool blocked) => costField.SetBlocked(cx, cy, blocked);
    public void StampObstacleBox(Vector2 worldMin, Vector2 worldMax, bool blocked) => costField.StampBoxWorld(worldMin, worldMax, blocked);
    public void StampObstacleCircle(Vector2 center, float radius, bool blocked) => costField.StampCircleWorld(center, radius, blocked);

    // ---------- 移动障碍（Boss/载具，不进流场）----------
    /// <summary>注册一个移动障碍，返回句柄；数组满返回 -1。</summary>
    public int AddMovingObstacle(Vector2 center, float radius)
    {
        for (int i = 0; i < movingObstacles.Length; i++)
        {
            if (!movingObstacles[i].Active)
            {
                movingObstacles[i] = new CrowdMovingObstacle { Active = true, Center = center, Radius = radius };
                return i;
            }
        }
        return -1;
    }

    /// <summary>更新移动障碍的位置/半径（句柄无效则忽略）。</summary>
    public void UpdateMovingObstacle(int handle, Vector2 center, float radius)
    {
        if (handle < 0 || handle >= movingObstacles.Length || !movingObstacles[handle].Active) return;
        movingObstacles[handle].Center = center;
        movingObstacles[handle].Radius = radius;
    }

    public void RemoveMovingObstacle(int handle)
    {
        if (handle >= 0 && handle < movingObstacles.Length) movingObstacles[handle].Active = false;
    }

    // ---------- 调试/可视化访问器 ----------
    /// <summary>取某目标的流场（可能为 null / 未 Ready）。</summary>
    internal CrowdFlowField GetField(int goalId)
        => (goalId >= 0 && goalId < fields.Length) ? fields[goalId] : null;

    internal CrowdClearanceField Clearance => clearance;

    // ---------- 每帧驱动 ----------
    public void Tick(float dt, Vector2 cameraCenter)
    {
        if (cfg == null || dt <= 0f) return;

        tickSw.Restart();
        stats = default;
        stats.AgentCount = agents.AliveCount;

        MarkDirtyFields();

        bakeSw.Restart();
        ProcessBaking();
        UpdateClearance();
        bakeSw.Stop();
        stats.BakeMs = (float)bakeSw.Elapsed.TotalMilliseconds;

        ClassifyLod(cameraCenter);
        RebuildNeighborGrid();

        avoidSw.Restart();
        ComputeDesiredAndIntegrate(dt);
        ResolveSoftBody();
        ResolveMovingObstacles();
        WallCollide();
        ClampToWorld();
        avoidSw.Stop();
        stats.AvoidMs = (float)avoidSw.Elapsed.TotalMilliseconds;

        tickSw.Stop();
        stats.TickMs = (float)tickSw.Elapsed.TotalMilliseconds;
    }

    // ----- Step A: 脏标记 -----
    private void MarkDirtyFields()
    {
        float thr2 = cfg.goalMoveRebakeThreshold * cfg.goalMoveRebakeThreshold;
        for (int g = 0; g < fields.Length; g++)
        {
            if (!goalActive[g]) continue;
            var f = fields[g];
            if (costField.Version != f.BakedCostVersion) f.Dirty = true;
            if ((goalPositions[g] - f.BakedGoalPos).sqrMagnitude > thr2) f.Dirty = true;
            if (f.Dirty) stats.FieldsDirty++;
        }
    }

    // ----- Step B: 烘焙预算 -----
    private void ProcessBaking()
    {
        float budget = cfg.bakeBudgetMsPerFrame;

        if (baker.InProgress)
        {
            baker.ProcessBudgetMs(budget);
            if (!baker.InProgress) stats.FieldBakedThisFrame++;
            return;
        }

        int g = PickDirtyGoal();
        if (g < 0) return;

        var f = fields[g];
        f.BakedCostVersion = costField.Version;
        f.BakedGoalPos = goalPositions[g];
        baker.StartBake(f, costField, goalPositions[g]);
        if (baker.InProgress)
        {
            baker.ProcessBudgetMs(budget);
            if (!baker.InProgress) stats.FieldBakedThisFrame++;
        }
        else
        {
            stats.FieldBakedThisFrame++;   // 立即完成（目标在墙里）
        }
    }

    private int PickDirtyGoal()
    {
        int n = fields.Length;
        for (int k = 0; k < n; k++)
        {
            int g = (nextGoalCursor + k) % n;
            if (goalActive[g] && fields[g].Dirty)
            {
                nextGoalCursor = (g + 1) % n;
                return g;
            }
        }
        return -1;
    }

    // ----- Step B2: 近墙距离场重算（CostField 变化时整图重算，零 readback）-----
    private void UpdateClearance()
    {
        if (!cfg.enableWallRepulsion) return;
        if (clearance.BuiltVersion != costField.Version)
            clearance.Rebuild(costField);
    }

    // ----- 移动障碍：主动绕行排斥力（在 radius+margin 内）-----
    private Vector2 MovingObstacleRepel(Vector2 pos)
    {
        Vector2 force = Vector2.zero;
        float strength = cfg.movingObstacleAvoidStrength;
        if (strength <= 0f) return force;

        for (int k = 0; k < movingObstacles.Length; k++)
        {
            ref CrowdMovingObstacle ob = ref movingObstacles[k];
            if (!ob.Active) continue;
            float range = ob.Radius + cfg.movingObstacleAvoidMargin;
            Vector2 d = pos - ob.Center;
            float dd = d.magnitude;
            if (dd >= range) continue;
            Vector2 n = dd > 1e-4f ? d / dd : new Vector2(1f, 0f);
            force += n * (strength * (1f - dd / range));
        }
        return force;
    }

    // ----- Step F2: 移动障碍单向推开（硬约束，附近单位被推出障碍圆）-----
    private void ResolveMovingObstacles()
    {
        for (int k = 0; k < movingObstacles.Length; k++)
        {
            ref CrowdMovingObstacle ob = ref movingObstacles[k];
            if (!ob.Active) continue;
            CrowdSoftBody.ResolveMovingObstacle(agents, neighborGrid, ob.Center, ob.Radius);
        }
    }

    // ----- Step C: LOD -----
    private void ClassifyLod(Vector2 cameraCenter)
    {
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;
            byte tier = lod.Classify(agents.Positions[i], cameraCenter);
            agents.LodTier[i] = tier;
            if (tier == CrowdLodPolicy.Near) stats.NearCount++;
            else if (tier == CrowdLodPolicy.Mid) stats.MidCount++;
            else stats.FarCount++;
        }
    }

    // ----- Step D: 重建网格（Near/Mid）-----
    private void RebuildNeighborGrid()
    {
        neighborGrid.Clear();
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
            if (agents.Alive[i] && agents.LodTier[i] != CrowdLodPolicy.Far)
                neighborGrid.Insert(i, agents.Positions[i]);
    }

    // ----- Step E: 流场采样 + 分离 + 积分 -----
    private void ComputeDesiredAndIntegrate(float dt)
    {
        float accel = cfg.steeringAccel;
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;
            prevPos[i] = agents.Positions[i];

            Vector2 pos = agents.Positions[i];
            Vector2 desired = FlowDesired(i, pos);

            if (agents.LodTier[i] != CrowdLodPolicy.Far)
            {
                desired += CrowdSteering.Separation(agents, i, pos, cfg, neighborGrid);
                if (cfg.enableWallRepulsion)
                    desired += clearance.SampleRepel(pos, cfg.wallRepelDistance, cfg.wallRepelStrength);
                desired += MovingObstacleRepel(pos);
            }

            desired = ClampLength(desired, agents.MaxSpeeds[i]);
            agents.Desired[i] = desired;

            Vector2 v = Vector2.MoveTowards(agents.Velocities[i], desired, accel * dt);
            agents.Velocities[i] = v;
            agents.Positions[i] = pos + v * dt;
        }
    }

    /// <summary>由流场得单位 i 的期望速度：含到达减速 + 孤岛回退到直接 seek。</summary>
    private Vector2 FlowDesired(int i, Vector2 pos)
    {
        int goalId = agents.GoalIds[i];
        if (goalId < 0 || goalId >= fields.Length || !goalActive[goalId])
        {
            if (goalId != -1) stats.UnknownGoals++;
            agents.Arrived[i] = false;
            return Vector2.zero;
        }

        Vector2 goalPos = goalPositions[goalId];
        Vector2 toGoal = goalPos - pos;
        float dist = toGoal.magnitude;

        if (dist <= cfg.arrivalRadius)
        {
            agents.Arrived[i] = true;
            return Vector2.zero;   // 停下但仍作为障碍让后到者环形堆积
        }
        agents.Arrived[i] = false;

        Vector2 dir = fields[goalId].Sample(pos);
        if (dir.sqrMagnitude < 1e-6f)
        {
            // 孤岛 / 流场未就绪 / 不可达：回退到直接指向目标
            dir = toGoal;
            stats.IslandFallbacks++;
        }
        if (dir.sqrMagnitude < 1e-6f) return Vector2.zero;
        dir.Normalize();

        // 接近区 [arrivalRadius, 2*arrivalRadius] 内线性减速，避免全速冲撞堆挤
        float speedFactor = Mathf.Clamp01((dist - cfg.arrivalRadius) / Mathf.Max(0.001f, cfg.arrivalRadius));
        return dir * agents.MaxSpeeds[i] * speedFactor;
    }

    // ----- Step F: 软体重叠推开（Near/Mid，Far 不入网格自动跳过）-----
    private void ResolveSoftBody()
    {
        int iterations = Mathf.Max(1, cfg.softPushIterations);
        for (int it = 0; it < iterations; it++)
        {
            RebuildNeighborGrid();   // 位置已变，重建网格反映新位置
            CrowdSoftBody.ResolvePairs(agents, neighborGrid, maxAgentRadius);
        }
    }

    // ----- Step G: 沿墙滑动（轴分离）-----
    private void WallCollide()
    {
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;
            Vector2 p = agents.Positions[i];
            if (!IsWorldBlocked(p)) continue;

            Vector2 pv = prevPos[i];
            Vector2 sx = new Vector2(p.x, pv.y);
            if (!IsWorldBlocked(sx)) { agents.Positions[i] = sx; continue; }
            Vector2 sy = new Vector2(pv.x, p.y);
            if (!IsWorldBlocked(sy)) { agents.Positions[i] = sy; continue; }
            agents.Positions[i] = pv;   // 全部受阻则退回上一帧位置
        }
    }

    private bool IsWorldBlocked(Vector2 world)
    {
        if (!space.TryWorldToCell(world, out int cx, out int cy)) return false; // 界外交给边界钳制
        return costField.Blocked[space.Index(cx, cy)] != 0;
    }

    // ----- Step H: 边界钳制 -----
    private void ClampToWorld()
    {
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;
            agents.Positions[i] = space.ClampToWorld(agents.Positions[i]);
        }
    }

    private static Vector2 ClampLength(Vector2 v, float max)
    {
        float sq = v.sqrMagnitude;
        if (sq > max * max && sq > 1e-12f) v *= max / Mathf.Sqrt(sq);
        return v;
    }
}
