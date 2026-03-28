using NUnit.Framework;
using UnityEngine;

public class UniformGridTests
{
    private UniformGrid grid;

    [SetUp]
    public void SetUp()
    {
        // 世界范围 -50~50, 格子大小 10, 则 10x10=100 个格子
        grid = new UniformGrid(100f, 100f, 10f, 500);
    }

    [Test]
    public void Clear_ResetsAllCells()
    {
        grid.Insert(0, new Vector2(5f, 5f));
        grid.Clear();
        int[] result = grid.Query(0f, 0f, 10f, 10f, out int count);
        Assert.AreEqual(0, count);
    }

    [Test]
    public void Insert_And_Query_FindsObject()
    {
        grid.Clear();
        grid.Insert(42, new Vector2(5f, 5f));
        int[] result = grid.Query(0f, 0f, 10f, 10f, out int count);
        Assert.AreEqual(1, count);
        Assert.AreEqual(42, result[0]);
    }

    [Test]
    public void Query_DoesNotFindObjectOutsideRange()
    {
        grid.Clear();
        grid.Insert(42, new Vector2(5f, 5f));
        int[] result = grid.Query(-50f, -50f, -40f, -40f, out int count);
        Assert.AreEqual(0, count);
    }

    [Test]
    public void GetCellEntities_ReturnsCorrectEntities()
    {
        grid.Clear();
        grid.Insert(1, new Vector2(5f, 5f));
        grid.Insert(2, new Vector2(6f, 6f));  // 同一个格子
        grid.Insert(3, new Vector2(15f, 15f)); // 不同格子

        int cellX = grid.WorldToCellX(5f);
        int cellY = grid.WorldToCellY(5f);
        int[] entities = grid.GetCellEntities(cellX, cellY, out int count);
        Assert.AreEqual(2, count);
    }

    [Test]
    public void Insert_ClampsToGridBounds()
    {
        grid.Clear();
        // 超出世界范围的对象应该被 clamp 到边界格子
        grid.Insert(99, new Vector2(999f, 999f));
        Assert.AreEqual(1, grid.TotalInserted);
    }
}
