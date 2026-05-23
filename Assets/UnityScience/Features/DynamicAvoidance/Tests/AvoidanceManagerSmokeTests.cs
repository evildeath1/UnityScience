using NUnit.Framework;
using UnityEngine;

public class AvoidanceManagerSmokeTests
{
    private sealed class FixedAgentProvider : IAgentProvider
    {
        public int AgentCount => 2;
        public void PullSnapshot(AgentSnapshotWriter w)
        {
            w.Pos[0]      = new Vector2(-1f, 0f);
            w.Pos[1]      = new Vector2(1f, 0f);
            w.PrefVel[0]  = new Vector2(1f, 0f);
            w.PrefVel[1]  = new Vector2(-1f, 0f);
            w.Radius[0]   = 0.5f;
            w.Radius[1]   = 0.5f;
            w.MaxSpeed[0] = 1f;
            w.MaxSpeed[1] = 1f;
            w.GoalId[0]   = -1;
            w.GoalId[1]   = -1;
        }
        public Vector2 LastNewVel0, LastNewVel1;
        public void PushResults(AgentResultReader r)
        {
            LastNewVel0 = r.NewVel[0];
            LastNewVel1 = r.NewVel[1];
        }
    }

    private sealed class EmptyObstacleProvider : IObstacleProvider
    {
        public int CellsPerChunk => 64;
        public float CellSize    => 0.5f;
        public bool TryGetChunk(Vector2Int c, byte[] mask) { return false; }
    }

    private sealed class EmptyGoalSource : IGoalSource
    {
        public int GoalCount => 0;
        public Vector2 GetGoalPosition(int goalId) => Vector2.zero;
        public int GetGoalVersion(int goalId)      => 0;
    }

    [Test]
    public void Tick_WithProviders_DoesNotThrow()
    {
        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        cfg.maxAgents = 16;
        try
        {
            var mgr = new AvoidanceManager(cfg);
            var ap  = new FixedAgentProvider();
            mgr.SetAgentProvider(ap);
            mgr.SetObstacleProvider(new EmptyObstacleProvider());
            mgr.SetGoalSource(new EmptyGoalSource());

            mgr.Tick(dt: 1f / 60f, cameraCenter: Vector2.zero);

            var stats = mgr.GetStats();
            Assert.AreEqual(2, stats.AgentCount);
        }
        finally
        {
            Object.DestroyImmediate(cfg);
        }
    }
}
