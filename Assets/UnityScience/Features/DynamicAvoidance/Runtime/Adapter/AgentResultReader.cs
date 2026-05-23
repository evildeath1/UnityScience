using System;
using UnityEngine;

/// <summary>
/// 提供给 IAgentProvider.PushResults 的只读门面。逻辑层用 NewVel 自行积分位置。
/// </summary>
public readonly ref struct AgentResultReader
{
    public readonly ReadOnlySpan<Vector2> NewVel;
    public readonly ReadOnlySpan<byte>    LodTier;
    public readonly int                   Count;

    internal AgentResultReader(
        ReadOnlySpan<Vector2> newVel,
        ReadOnlySpan<byte>    lodTier,
        int                   count)
    {
        NewVel = newVel;
        LodTier = lodTier;
        Count = count;
    }
}
