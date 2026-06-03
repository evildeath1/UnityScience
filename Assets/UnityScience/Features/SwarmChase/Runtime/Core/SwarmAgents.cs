using UnityEngine;

/// <summary>
/// 怪物 SoA 数据池 + 空闲栈。所有数组在构造时一次性预分配，运行时零 GC 分配。
/// 通过 <see cref="Spawn"/> 取槽、<see cref="Despawn"/> 回收；遍历时跳过 Alive=false 的槽位。
/// 数据按字段并行存储（Structure of Arrays），缓存友好，与仓库 EntityFramework 同一思路。
/// </summary>
public class SwarmAgents
{
    public readonly int Capacity;

    // —— 基础运动数据 ——
    public readonly Vector2[] Positions;
    public readonly Vector2[] Velocities;
    public readonly float[] Radii;
    public readonly MonsterArchetype[] Types;
    public readonly bool[] Alive;

    // —— 逐类型瞬态状态（按类型各取所需，互不干扰）——
    public readonly ChargePhase[] ChargePhases;   // Charger：状态机阶段
    public readonly float[] ChargeTimers;         // Charger：当前阶段已经过时间
    public readonly Vector2[] LungeDirs;          // Charger：蓄力结束时锁定的猛冲方向
    public readonly sbyte[] OrbitDirs;            // Orbiter：绕行方向（+1 顺时针 / -1 逆时针）
    public readonly float[] Phases;               // Jitter：正弦摇摆相位（每怪固定，错开群体）

    /// <summary>当前存活怪物数量。</summary>
    public int AliveCount { get; private set; }

    private readonly int[] freeStack;
    private int freeTop;

    public SwarmAgents(int capacity)
    {
        Capacity = Mathf.Max(1, capacity);

        Positions = new Vector2[Capacity];
        Velocities = new Vector2[Capacity];
        Radii = new float[Capacity];
        Types = new MonsterArchetype[Capacity];
        Alive = new bool[Capacity];

        ChargePhases = new ChargePhase[Capacity];
        ChargeTimers = new float[Capacity];
        LungeDirs = new Vector2[Capacity];
        OrbitDirs = new sbyte[Capacity];
        Phases = new float[Capacity];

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

    /// <summary>取一个空闲槽生成怪物；池满返回 -1。</summary>
    public int Spawn(Vector2 pos, MonsterArchetype type, float radius)
    {
        if (freeTop <= 0) return -1;
        int i = freeStack[--freeTop];

        Positions[i] = pos;
        Velocities[i] = Vector2.zero;
        Radii[i] = radius;
        Types[i] = type;
        Alive[i] = true;

        // 瞬态状态初值（不依赖随机源，保证确定性）
        ChargePhases[i] = ChargePhase.Approach;
        ChargeTimers[i] = 0f;
        LungeDirs[i] = Vector2.zero;
        OrbitDirs[i] = (sbyte)(((i & 1) == 0) ? 1 : -1);   // 交替绕行方向
        Phases[i] = i * 1.2399963f;                        // 错开抖动相位（黄金角近似）

        AliveCount++;
        return i;
    }

    /// <summary>回收一个怪物槽位（当前演示不使用，预留给"怪物死亡"等扩展）。</summary>
    public void Despawn(int i)
    {
        if (i < 0 || i >= Capacity || !Alive[i]) return;
        Alive[i] = false;
        freeStack[freeTop++] = i;
        AliveCount--;
    }
}
