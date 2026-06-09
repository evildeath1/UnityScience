using UnityEngine;

/// <summary>
/// 单位 SoA 数据池 + 空闲栈。所有数组构造期一次性预分配，运行时零 GC 分配。
/// 通过 <see cref="Spawn"/> 取槽、<see cref="Despawn"/> 回收；遍历时跳过 Alive=false 的槽位。
/// 数据按字段并行存储（Structure of Arrays），缓存友好，与仓库 SwarmChase/EntityFramework 同一思路。
/// CrowdManager 持有它并暴露访问器，宿主游戏逻辑（伤害/命中/生死）直接按下标读写 —— 全 CPU、无 GPU 回读。
/// </summary>
public sealed class CrowdAgents
{
    public readonly int Capacity;

    // —— 基础运动数据 ——
    public readonly Vector2[] Positions;
    public readonly Vector2[] Velocities;
    public readonly float[]   Radii;
    public readonly float[]   MaxSpeeds;
    public readonly int[]     GoalIds;     // 该单位追逐的目标 id；-1 = 静止无目标
    public readonly bool[]    Alive;

    // —— 每帧瞬态（由 CrowdManager 填充）——
    public readonly byte[]    LodTier;     // 0=Near 1=Mid 2=Far
    public readonly bool[]    Arrived;     // 已到达目标半径内
    public readonly Vector2[] Desired;     // 本帧期望速度（流场 + 避障合成）

    public int AliveCount { get; private set; }

    private readonly int[] freeStack;
    private int freeTop;

    public CrowdAgents(int capacity)
    {
        Capacity = Mathf.Max(1, capacity);

        Positions  = new Vector2[Capacity];
        Velocities = new Vector2[Capacity];
        Radii      = new float[Capacity];
        MaxSpeeds  = new float[Capacity];
        GoalIds    = new int[Capacity];
        Alive      = new bool[Capacity];

        LodTier = new byte[Capacity];
        Arrived = new bool[Capacity];
        Desired = new Vector2[Capacity];

        freeStack = new int[Capacity];
        Clear();
    }

    /// <summary>全部回收，空闲栈重置为 0..Capacity-1（保证 Spawn 顺序从小到大、便于渲染池对齐）。</summary>
    public void Clear()
    {
        for (int i = 0; i < Capacity; i++)
        {
            Alive[i] = false;
            Velocities[i] = Vector2.zero;
            freeStack[i] = Capacity - 1 - i; // 使栈顶（freeStack[Capacity-1]）为 0
        }
        freeTop = Capacity;
        AliveCount = 0;
    }

    /// <summary>取一个空闲槽生成单位；池满返回 -1。</summary>
    public int Spawn(Vector2 pos, float radius, float maxSpeed, int goalId)
    {
        if (freeTop <= 0) return -1;
        int i = freeStack[--freeTop];

        Positions[i]  = pos;
        Velocities[i] = Vector2.zero;
        Radii[i]      = radius;
        MaxSpeeds[i]  = maxSpeed;
        GoalIds[i]    = goalId;
        Alive[i]      = true;

        LodTier[i] = CrowdLodPolicy.Far;
        Arrived[i] = false;
        Desired[i] = Vector2.zero;

        AliveCount++;
        return i;
    }

    /// <summary>回收一个单位槽位（用于"单位死亡"）。</summary>
    public void Despawn(int i)
    {
        if (i < 0 || i >= Capacity || !Alive[i]) return;
        Alive[i] = false;
        freeStack[freeTop++] = i;
        AliveCount--;
    }
}
