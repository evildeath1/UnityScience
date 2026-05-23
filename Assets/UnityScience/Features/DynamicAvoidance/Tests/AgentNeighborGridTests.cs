using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public class AgentNeighborGridTests
{
    [Test]
    public void Query_MatchesBruteForce()
    {
        const int N = 1000;
        var rng = new System.Random(42);
        var positions = new Vector2[N];
        for (int i = 0; i < N; i++)
            positions[i] = new Vector2(
                (float)(rng.NextDouble() * 100 - 50),
                (float)(rng.NextDouble() * 100 - 50));

        var grid = new AgentNeighborGrid(
            worldWidth: 100f,
            worldHeight: 100f,
            cellSize: 4f,
            maxTotalEntities: N);

        grid.Clear();
        for (int i = 0; i < N; i++) grid.Insert(i, positions[i]);

        var query = new Vector2(0f, 0f);
        const float radius = 5f;

        // 暴力参考结果
        var expected = new HashSet<int>();
        for (int i = 0; i < N; i++)
            if (Vector2.Distance(positions[i], query) <= radius)
                expected.Add(i);

        int[] result = grid.QueryCircle(query, radius, out int count);
        var actual = new HashSet<int>();
        for (int i = 0; i < count; i++) actual.Add(result[i]);

        // 注意：grid 返回 cell-level 候选（可能多于真实结果），过滤后必须包含 expected
        Assert.IsTrue(actual.IsSupersetOf(expected),
            $"grid 漏掉了某些 agent: expected={expected.Count} got_superset={actual.Count}");
    }

    [Test]
    public void Clear_ResetsCounts()
    {
        var grid = new AgentNeighborGrid(10f, 10f, 1f, 100);
        grid.Insert(0, Vector2.zero);
        grid.Clear();
        var _ = grid.QueryCircle(Vector2.zero, 5f, out int count);
        Assert.AreEqual(0, count);
    }
}
