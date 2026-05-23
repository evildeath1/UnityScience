using NUnit.Framework;
using UnityEngine;

public class FlowFieldGridTests
{
    [Test]
    public void Sample_OutsideChunk_ReturnsZero()
    {
        var grid = new FlowFieldGrid(cellsPerSide: 4, cellSize: 1f);
        grid.ChunkCoord = new Vector2Int(0, 0); // 世界 [0..4] × [0..4]

        // 所有 cell 默认 dir=zero
        var v = grid.Sample(new Vector2(-1f, -1f));
        Assert.AreEqual(Vector2.zero, v);
    }

    [Test]
    public void Sample_UniformDir_ReturnsSameDir()
    {
        var grid = new FlowFieldGrid(cellsPerSide: 4, cellSize: 1f);
        grid.ChunkCoord = new Vector2Int(0, 0);

        // 全部 cell dir = (1, 0)
        for (int i = 0; i < 16; i++)
        {
            grid.Dx[i] = 1f;
            grid.Dy[i] = 0f;
            grid.Reachable[i] = true;
        }
        grid.Ready = true;

        var v = grid.Sample(new Vector2(2.3f, 1.7f));
        Assert.That(v.x, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(v.y, Is.EqualTo(0f).Within(1e-4f));
    }

    [Test]
    public void Sample_UnreachableCell_ReturnsZero()
    {
        var grid = new FlowFieldGrid(cellsPerSide: 4, cellSize: 1f);
        grid.ChunkCoord = new Vector2Int(0, 0);
        // 所有 cell Reachable=false（默认）
        grid.Ready = true;

        var v = grid.Sample(new Vector2(2f, 2f));
        Assert.AreEqual(Vector2.zero, v);
    }
}
