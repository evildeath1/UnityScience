using UnityEngine;

/// <summary>
/// 由逻辑层实现，把外部 agent 数据 batch 写入避障系统。
/// 一次 Tick 调一次 PullSnapshot 与 PushResults，避免逐 agent 跨接口调用。
/// </summary>
public interface IAgentProvider
{
    /// <summary>本帧需要处理的 agent 数量。Tick 期间不允许变化。</summary>
    int AgentCount { get; }

    /// <summary>把外部数据写入 writer 暴露的 SoA 缓冲区。索引 0..AgentCount-1。</summary>
    void PullSnapshot(AgentSnapshotWriter writer);

    /// <summary>从 reader 读出 ORCA 求解后的速度，自行做积分/物理。</summary>
    void PushResults(AgentResultReader reader);
}
