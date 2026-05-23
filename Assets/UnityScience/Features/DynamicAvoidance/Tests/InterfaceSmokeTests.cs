using NUnit.Framework;
using UnityEngine;

public class InterfaceSmokeTests
{
    private sealed class DummyAgentProvider : IAgentProvider
    {
        public int AgentCount => 0;
        public void PullSnapshot(AgentSnapshotWriter writer) { }
        public void PushResults(AgentResultReader reader) { }
    }

    private sealed class DummyObstacleProvider : IObstacleProvider
    {
        public int CellsPerChunk => 64;
        public float CellSize => 0.5f;
        public bool TryGetChunk(Vector2Int chunkCoord, byte[] mask) => false;
    }

    private sealed class DummyGoalSource : IGoalSource
    {
        public int GoalCount => 0;
        public Vector2 GetGoalPosition(int goalId) => Vector2.zero;
        public int GetGoalVersion(int goalId) => 0;
    }

    [Test]
    public void Interfaces_CanBeImplemented()
    {
        IAgentProvider ap = new DummyAgentProvider();
        IObstacleProvider op = new DummyObstacleProvider();
        IGoalSource gs = new DummyGoalSource();
        Assert.AreEqual(0, ap.AgentCount);
        Assert.AreEqual(64, op.CellsPerChunk);
        Assert.AreEqual(0, gs.GoalCount);
    }
}
