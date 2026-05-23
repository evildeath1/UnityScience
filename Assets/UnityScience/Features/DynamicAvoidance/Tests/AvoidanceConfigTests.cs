using NUnit.Framework;
using UnityEngine;

public class AvoidanceConfigTests
{
    [Test]
    public void Defaults_AreSane()
    {
        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        try
        {
            Assert.AreEqual(2048, cfg.maxAgents);
            Assert.AreEqual(8, cfg.flowFieldCacheSize);
            Assert.AreEqual(64, cfg.cellsPerChunk);
            Assert.Greater(cfg.lodMidRadius, cfg.lodNearRadius);
            Assert.Greater(cfg.maxNeighborsNear, cfg.maxNeighborsMid);
        }
        finally
        {
            Object.DestroyImmediate(cfg);
        }
    }
}
