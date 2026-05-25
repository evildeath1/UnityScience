using UnityEngine;

/// <summary>
/// 避障系统内部的 SoA 数据池。所有数组容量固定，运行时不扩容。
/// </summary>
internal sealed class AgentData
{
    public readonly int Capacity;
    public int Count;

    // ---- 主数据（由 IAgentProvider 每帧填充） ----
    public readonly Vector2[] Pos;
    public readonly Vector2[] PrefVel;
    public readonly Vector2[] NewVel;
    public readonly float[]   Radius;
    public readonly float[]   MaxSpeed;
    public readonly int[]     GoalId;
    public readonly byte[]    LodTier;
    public readonly bool[]    Arrived;

    // ---- 邻居查询结果（每帧重算） ----
    // NeighborStart[i] = 第 i 个 agent 在 NeighborIds 中的起始偏移
    // NeighborStart[Capacity] = 末尾 sentinel，方便 NeighborStart[i+1] 访问
    public readonly int[]     NeighborStart;
    public readonly int[]     NeighborIds;
    public int                NeighborTotal;

    public AgentData(int capacity, int maxNeighborsPerAgent)
    {
        Capacity = capacity;
        Count = 0;
        Pos = new Vector2[capacity];
        PrefVel = new Vector2[capacity];
        NewVel = new Vector2[capacity];
        Radius = new float[capacity];
        MaxSpeed = new float[capacity];
        GoalId = new int[capacity];
        LodTier = new byte[capacity];
        Arrived = new bool[capacity];
        NeighborStart = new int[capacity + 1];
        NeighborIds = new int[capacity * maxNeighborsPerAgent];
        NeighborTotal = 0;
    }
}
