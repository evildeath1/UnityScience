using NUnit.Framework;
using UnityEngine;

public class AvoidanceManagerPipelineTests
{
    private sealed class HeadOnProvider : IAgentProvider
    {
        public int AgentCount => 2;
        public Vector2 NewVel0, NewVel1;
        public void PullSnapshot(AgentSnapshotWriter w)
        {
            w.Pos[0]      = new Vector2(-1f, 0f);
            w.Pos[1]      = new Vector2(1f, 0f);
            w.PrefVel[0]  = new Vector2(1f, 0f);
            w.PrefVel[1]  = new Vector2(-1f, 0f);
            w.Radius[0]   = 0.4f; w.Radius[1] = 0.4f;
            w.MaxSpeed[0] = 1f;   w.MaxSpeed[1] = 1f;
            w.GoalId[0]   = -1;   w.GoalId[1] = -1;
        }
        public void PushResults(AgentResultReader r)
        {
            NewVel0 = r.NewVel[0];
            NewVel1 = r.NewVel[1];
        }
    }

    [Test]
    public void Tick_HeadOnAgents_ProducesAvoidanceVelocity()
    {
        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        cfg.maxAgents = 8;
        cfg.lodNearRadius = 100f;
        cfg.lodMidRadius = 200f;
        try
        {
            var mgr = new AvoidanceManager(cfg);
            var p = new HeadOnProvider();
            mgr.SetAgentProvider(p);
            mgr.SetGoalSource(new EmptyGoalSource());

            // 跑两帧：第 1 帧 agent 1 的 NewVel 还是 0，ORCA 只让 agent 0 减速；
            // 第 2 帧 agent 0 拿到 agent 1 第 1 帧的非零 NewVel，才会产生 y 偏移。
            mgr.Tick(1f / 60f, Vector2.zero);
            mgr.Tick(1f / 60f, Vector2.zero);

            Assert.That(Mathf.Abs(p.NewVel0.y), Is.GreaterThan(0.01f),
                $"agent 0 应有 y 偏移, 实际 {p.NewVel0}");
            Assert.That(Mathf.Abs(p.NewVel1.y), Is.GreaterThan(0.01f),
                $"agent 1 应有 y 偏移, 实际 {p.NewVel1}");
        }
        finally
        {
            Object.DestroyImmediate(cfg);
        }
    }

    private sealed class EmptyGoalSource : IGoalSource
    {
        public int GoalCount => 0;
        public Vector2 GetGoalPosition(int goalId) => Vector2.zero;
        public int GetGoalVersion(int goalId) => 0;
    }
}
