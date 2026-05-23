using NUnit.Framework;
using UnityEngine;

public class FlowFieldBakerTests
{
    private FlowFieldGrid MakeGrid() => new FlowFieldGrid(cellsPerSide: 16, cellSize: 1f);

    private byte[] MakeEmptyMask(int cellsPerSide)
    {
        return new byte[cellsPerSide * cellsPerSide]; // 全 0 = 可走
    }

    [Test]
    public void Bake_NoObstacle_CostMatchesManhattan()
    {
        var grid = MakeGrid();
        grid.ResetForBake(new Vector2Int(0, 0), goalId: 0, goalVersion: 0);

        var baker = new FlowFieldBaker();
        byte[] mask = MakeEmptyMask(16);
        // goal 在 (15, 15) cell 中心
        Vector2 goalWorld = new Vector2(15.5f, 15.5f);

        baker.StartBake(grid, mask, goalWorld);
        baker.ProcessBudgetMs(100f); // 充足预算，一次跑完

        Assert.IsTrue(grid.Ready);
        // cell (0,0) 到 (15,15) manhattan = 30
        Assert.AreEqual(30, grid.Cost[0]);
        // cell (15,15) 自身 cost == 0
        Assert.AreEqual(0, grid.Cost[15 * 16 + 15]);
        // 全部 reachable
        for (int i = 0; i < grid.Reachable.Length; i++)
            Assert.IsTrue(grid.Reachable[i], $"cell {i} should be reachable");
    }

    [Test]
    public void Bake_WallSplit_IsolatedCellsUnreachable()
    {
        var grid = MakeGrid();
        grid.ResetForBake(new Vector2Int(0, 0), goalId: 0, goalVersion: 0);

        byte[] mask = MakeEmptyMask(16);
        // 在 x=8 整列设墙，让左半与右半完全隔开
        for (int y = 0; y < 16; y++) mask[y * 16 + 8] = 1;

        var baker = new FlowFieldBaker();
        Vector2 goalWorld = new Vector2(0.5f, 0.5f); // 左半

        baker.StartBake(grid, mask, goalWorld);
        baker.ProcessBudgetMs(100f);

        Assert.IsTrue(grid.Ready);
        Assert.IsTrue(grid.Reachable[0 * 16 + 0], "goal cell reachable");
        Assert.IsFalse(grid.Reachable[0 * 16 + 8], "wall cell unreachable");
        Assert.IsFalse(grid.Reachable[0 * 16 + 15], "right half cut off");
    }

    [Test]
    public void Bake_PartialBudget_ResumesNextFrame()
    {
        var grid = MakeGrid();
        grid.ResetForBake(new Vector2Int(0, 0), goalId: 0, goalVersion: 0);

        byte[] mask = MakeEmptyMask(16);
        var baker = new FlowFieldBaker();
        baker.StartBake(grid, mask, new Vector2(0.5f, 0.5f));

        // 预算 0 ms：什么都不应该处理完
        baker.ProcessBudgetMs(0f);
        Assert.IsFalse(grid.Ready, "budget=0 不应完成");

        // 给足时间
        baker.ProcessBudgetMs(100f);
        Assert.IsTrue(grid.Ready);
    }
}
