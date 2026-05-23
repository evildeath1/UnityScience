using System;
using UnityEngine;

/// <summary>
/// 提供给 IAgentProvider.PullSnapshot 的写入门面。
/// 内部就是 AvoidanceManager 持有的 SoA 数组的 Span，零拷贝。
/// </summary>
public readonly ref struct AgentSnapshotWriter
{
    public readonly Span<Vector2> Pos;
    public readonly Span<Vector2> PrefVel;
    public readonly Span<float>   Radius;
    public readonly Span<float>   MaxSpeed;
    public readonly Span<int>     GoalId;
    public readonly int           Count;

    internal AgentSnapshotWriter(
        Span<Vector2> pos,
        Span<Vector2> prefVel,
        Span<float>   radius,
        Span<float>   maxSpeed,
        Span<int>     goalId,
        int           count)
    {
        Pos = pos;
        PrefVel = prefVel;
        Radius = radius;
        MaxSpeed = maxSpeed;
        GoalId = goalId;
        Count = count;
    }
}
