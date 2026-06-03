using UnityEngine;

/// <summary>
/// SwarmChase 门面：持有怪物池 + 空间网格，按固定管线驱动整群怪物追击玩家并互相避障。
///
/// 每帧 <see cref="Tick"/> 管线：重建网格 → 逐怪转向(seek+分离)→ 速度平滑+积分 → 软体挤推 → 限制在场地内。
/// 纯 C# 逻辑（不挂 MonoBehaviour），由 <see cref="SwarmChaseHost"/> 驱动；运行时零 GC 分配。
/// </summary>
public class SwarmManager
{
    private readonly SwarmChaseConfig cfg;
    private readonly SwarmAgents agents;
    private readonly SwarmGrid grid;

    private float elapsed;

    /// <summary>追击目标（玩家）世界坐标，由宿主每帧设置。</summary>
    public Vector2 TargetPosition { get; set; }

    /// <summary>本帧软体挤推累积出的"玩家应被推开"的位移；宿主可选择施加到玩家 transform。</summary>
    public Vector2 PlayerPushDelta { get; private set; }

    public int Capacity => agents.Capacity;
    public int AliveCount => agents.AliveCount;

    public SwarmManager(SwarmChaseConfig config)
    {
        cfg = config;
        agents = new SwarmAgents(cfg.maxMonsters);
        // 网格格子取分离半径与"两怪半径和"的较大者，保证 3×3 邻域即可覆盖所有交互
        float cell = Mathf.Max(cfg.separationRadius, cfg.MaxRadius * 2f);
        grid = new SwarmGrid(cfg.arenaSize.x, cfg.arenaSize.y, cell, cfg.maxMonsters);
    }

    /// <summary>生成一只怪物（半径按类型取自配置），返回槽位索引；池满返回 -1。</summary>
    public int Spawn(Vector2 pos, MonsterArchetype type) => agents.Spawn(pos, type, cfg.RadiusFor(type));

    public void Clear() => agents.Clear();

    // —— 渲染访问器（让宿主/渲染器不必直接持有 SwarmAgents）——
    public bool IsAlive(int i) => agents.Alive[i];
    public Vector2 GetPosition(int i) => agents.Positions[i];
    public MonsterArchetype GetArchetype(int i) => agents.Types[i];
    public float GetRadius(int i) => agents.Radii[i];

    public void Tick(float dt)
    {
        if (cfg == null || dt <= 0f) return;
        elapsed += dt;

        // 固定管线：重建网格 → 逐怪转向+积分 → 软体挤推 → 限制在场地内
        RebuildGrid();
        IntegrateMotion(dt);
        PlayerPushDelta = ResolveSoftBody();
        ClampToArena();
    }

    /// <summary>逐怪：期望速度（seek+分离）→ 平滑逼近 → 积分位置。</summary>
    private void IntegrateMotion(float dt)
    {
        float accel = cfg.steeringAccel;
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;
            Vector2 desired = SwarmSteering.ComputeDesired(agents, i, TargetPosition, elapsed, dt, cfg, grid);
            Vector2 v = Vector2.MoveTowards(agents.Velocities[i], desired, accel * dt);
            agents.Velocities[i] = v;
            agents.Positions[i] += v * dt;
        }
    }

    /// <summary>软体挤推（位置已变，每次迭代重建网格以反映新位置）；返回玩家应被推开的累计位移。</summary>
    private Vector2 ResolveSoftBody()
    {
        Vector2 push = Vector2.zero;
        int iterations = Mathf.Max(1, cfg.softPushIterations);
        for (int it = 0; it < iterations; it++)
        {
            RebuildGrid();
            push += SoftBodyResolver.Resolve(agents, grid, cfg, TargetPosition);
        }
        return push;
    }

    private void RebuildGrid()
    {
        grid.Clear();
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
            if (agents.Alive[i]) grid.Insert(i, agents.Positions[i]);
    }

    private void ClampToArena()
    {
        float hx = cfg.arenaSize.x * 0.5f;
        float hy = cfg.arenaSize.y * 0.5f;
        int cap = agents.Capacity;
        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;
            float r = agents.Radii[i];
            Vector2 p = agents.Positions[i];
            p.x = Mathf.Clamp(p.x, -hx + r, hx - r);
            p.y = Mathf.Clamp(p.y, -hy + r, hy - r);
            agents.Positions[i] = p;
        }
    }
}
