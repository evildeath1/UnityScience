using NUnit.Framework;
using UnityEngine;

public class AgentDataTests
{
    [Test]
    public void Construct_AllocatesArrays_AtCapacity()
    {
        var data = new AgentData(capacity: 100, maxNeighborsPerAgent: 12);
        Assert.AreEqual(100, data.Capacity);
        Assert.AreEqual(100, data.Pos.Length);
        Assert.AreEqual(100, data.PrefVel.Length);
        Assert.AreEqual(100, data.NewVel.Length);
        Assert.AreEqual(100, data.Radius.Length);
        Assert.AreEqual(100, data.MaxSpeed.Length);
        Assert.AreEqual(100, data.GoalId.Length);
        Assert.AreEqual(100, data.LodTier.Length);
        Assert.AreEqual(101, data.NeighborStart.Length); // 末尾 sentinel
        Assert.AreEqual(100 * 12, data.NeighborIds.Length);
        Assert.AreEqual(0, data.Count);
        Assert.AreEqual(0, data.NeighborTotal);
    }
}
