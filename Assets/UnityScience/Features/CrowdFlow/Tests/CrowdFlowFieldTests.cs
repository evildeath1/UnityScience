using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 流场烘焙器（8 邻接 Dijkstra）与近墙距离场（8SSEDT）的 EditMode 正确性测试。
/// 验证：积分代价（直 10 / 对角 14）、方向场、绕墙、不可达、断点续算、距离场排斥方向。
/// </summary>
public class CrowdFlowFieldTests
{
    private static CrowdGridSpace Grid8() => new CrowdGridSpace(8, 8, 1f, Vector2.zero);

    [Test]
    public void Baker_OpenGrid_CostsAndDirections()
    {
        var s = Grid8();
        var cost = new CrowdCostField(s);
        var field = new CrowdFlowField(s, 0);
        var baker = new CrowdFlowFieldBaker(s.CellCount);

        baker.StartBake(field, cost, s.CellCenter(4, 4));
        baker.ProcessBudgetMs(1000f);

        Assert.IsTrue(field.Ready);
        Assert.IsFalse(baker.InProgress);

        int gi = s.Index(4, 4);
        Assert.AreEqual(0, field.Cost[gi]);
        Assert.IsTrue(field.Reachable[gi]);

        Assert.AreEqual(10, field.Cost[s.Index(5, 4)], "直邻代价应为 10");
        Assert.AreEqual(14, field.Cost[s.Index(5, 5)], "对角代价应为 14（√2×10）");

        // (5,4) 方向应指向目标 (4,4)，即 -x
        Assert.Less(field.Dx[s.Index(5, 4)], -0.5f);
        Assert.AreEqual(0f, field.Dy[s.Index(5, 4)], 1e-4f);
    }

    [Test]
    public void Baker_FullWall_RightSideUnreachable_GapRestoresReach()
    {
        var s = Grid8();
        var cost = new CrowdCostField(s);
        for (int cy = 0; cy < 8; cy++) cost.SetBlocked(2, cy, true);   // cx=2 整列墙

        var field = new CrowdFlowField(s, 0);
        var baker = new CrowdFlowFieldBaker(s.CellCount);
        Vector2 goalLeft = s.CellCenter(0, 4);

        baker.StartBake(field, cost, goalLeft);
        baker.ProcessBudgetMs(1000f);
        Assert.IsTrue(field.Reachable[s.Index(0, 4)], "目标侧应可达");
        Assert.IsFalse(field.Reachable[s.Index(5, 4)], "整列墙后右侧应不可达");

        // 开一个缺口 → 右侧恢复可达
        cost.SetBlocked(2, 4, false);
        baker.StartBake(field, cost, goalLeft);
        baker.ProcessBudgetMs(1000f);
        Assert.IsTrue(field.Reachable[s.Index(5, 4)], "开缺口后右侧应可达");
    }

    [Test]
    public void Baker_BudgetSlicing_ResumesAcrossCalls()
    {
        var s = new CrowdGridSpace(32, 32, 1f, Vector2.zero);
        var cost = new CrowdCostField(s);
        var field = new CrowdFlowField(s, 0);
        var baker = new CrowdFlowFieldBaker(s.CellCount);

        baker.StartBake(field, cost, s.CellCenter(16, 16));
        // 用 0 预算多次推进：每次至少出队一批（首次检查在第 0 次出队前，elapsed≈0<budget? 0>=0 → 立即返回）
        // 故用极小但非零预算确保推进，循环直到完成
        int guard = 100000;
        while (baker.InProgress && guard-- > 0)
            baker.ProcessBudgetMs(0.01f);

        Assert.IsTrue(field.Ready);
        Assert.IsFalse(baker.InProgress);
        Assert.IsTrue(field.Reachable[s.Index(0, 0)], "整图开阔应全可达");
        Assert.IsTrue(field.Reachable[s.Index(31, 31)]);
    }

    [Test]
    public void Clearance_DistanceAndRepelDirection()
    {
        var s = Grid8();
        var cost = new CrowdCostField(s);
        cost.SetBlocked(4, 4, true);

        var clr = new CrowdClearanceField(s);
        clr.Rebuild(cost);

        int i54 = s.Index(5, 4);
        Assert.AreEqual(-1f, clr.WallDX[i54], 1e-4f, "(5,4) 最近墙在 -x 方向 1 格");
        Assert.AreEqual(0f, clr.WallDY[i54], 1e-4f);

        Vector2 repel = clr.SampleRepel(s.CellCenter(5, 4), 2f, 1f);
        Assert.Greater(repel.x, 0f, "应被推离 -x 的墙（即 +x）");
        Assert.AreEqual(0f, repel.y, 1e-4f);

        // 远离墙处无排斥
        Vector2 far = clr.SampleRepel(s.CellCenter(0, 0), 2f, 1f);
        Assert.AreEqual(0f, far.sqrMagnitude, 1e-4f);
    }
}
