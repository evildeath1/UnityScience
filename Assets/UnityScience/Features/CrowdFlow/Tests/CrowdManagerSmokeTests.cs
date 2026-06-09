using NUnit.Framework;
using UnityEngine;

/// <summary>CrowdManager 端到端冒烟：单位应在若干帧内沿流场向共享目标聚拢，且始终留在世界边界内。</summary>
public class CrowdManagerSmokeTests
{
    private static CrowdFlowConfig MakeConfig()
    {
        var cfg = ScriptableObject.CreateInstance<CrowdFlowConfig>();
        cfg.maxAgents = 64;
        cfg.maxGoals = 1;
        cfg.gridWidth = 32;
        cfg.gridHeight = 32;
        cfg.cellSize = 1f;
        cfg.worldCenter = Vector2.zero;
        cfg.bakeBudgetMsPerFrame = 5f;   // 测试里给足预算，确保首帧就烘完
        return cfg;
    }

    [Test]
    public void Agents_ConvergeTowardGoal_AndStayInBounds()
    {
        var cfg = MakeConfig();
        var mgr = new CrowdManager(cfg);
        mgr.SetGoal(0, Vector2.zero);

        const int N = 20;
        for (int i = 0; i < N; i++) mgr.Spawn(new Vector2(10f, 10f), 0);
        Assert.AreEqual(N, mgr.AliveCount);

        float distBefore = AvgDistToGoal(mgr, Vector2.zero);

        for (int t = 0; t < 150; t++) mgr.Tick(1f / 30f, Vector2.zero);

        float distAfter = AvgDistToGoal(mgr, Vector2.zero);
        Assert.Less(distAfter, distBefore, "单位应整体向目标聚拢");
        Assert.Less(distAfter, 6f, "应已逼近目标附近");

        // 全部留在世界边界内
        var s = mgr.Space;
        for (int i = 0; i < mgr.Capacity; i++)
        {
            if (!mgr.IsAlive(i)) continue;
            Vector2 p = mgr.GetPosition(i);
            Assert.GreaterOrEqual(p.x, s.OriginX - 1e-3f);
            Assert.LessOrEqual(p.x, s.OriginX + s.WorldWidth + 1e-3f);
            Assert.GreaterOrEqual(p.y, s.OriginY - 1e-3f);
            Assert.LessOrEqual(p.y, s.OriginY + s.WorldHeight + 1e-3f);
        }
    }

    [Test]
    public void DynamicObstacleAndBoss_DoNotThrow()
    {
        var cfg = MakeConfig();
        var mgr = new CrowdManager(cfg);
        mgr.SetGoal(0, Vector2.zero);
        for (int i = 0; i < 30; i++) mgr.Spawn(new Vector2(-10f, -10f), 0);

        int boss = mgr.AddMovingObstacle(new Vector2(5f, 0f), 2f);
        Assert.GreaterOrEqual(boss, 0);

        for (int t = 0; t < 60; t++)
        {
            // 高频改地形 + 移动 Boss
            mgr.StampObstacleCircle(new Vector2(Mathf.Sin(t * 0.3f) * 4f, 0f), 1.5f, (t & 1) == 0);
            mgr.UpdateMovingObstacle(boss, new Vector2(Mathf.Cos(t * 0.1f) * 5f, Mathf.Sin(t * 0.1f) * 5f), 2f);
            mgr.Tick(1f / 30f, Vector2.zero);
        }

        Assert.AreEqual(30, mgr.AliveCount);
    }

    private static float AvgDistToGoal(CrowdManager mgr, Vector2 goal)
    {
        float sum = 0f; int n = 0;
        for (int i = 0; i < mgr.Capacity; i++)
        {
            if (!mgr.IsAlive(i)) continue;
            sum += Vector2.Distance(mgr.GetPosition(i), goal);
            n++;
        }
        return n > 0 ? sum / n : 0f;
    }
}
