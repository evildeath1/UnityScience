using NUnit.Framework;
using UnityEngine;

public class FlowFieldCacheTests
{
    [Test]
    public void Lru_EvictsLeastRecentlyUsed()
    {
        var cache = new FlowFieldCache(capacity: 3, cellsPerSide: 4, cellSize: 1f);

        var a = cache.Acquire(new Vector2Int(0, 0), goalId: 0, goalVersion: 0, frame: 1);
        var b = cache.Acquire(new Vector2Int(1, 0), goalId: 0, goalVersion: 0, frame: 2);
        var c = cache.Acquire(new Vector2Int(2, 0), goalId: 0, goalVersion: 0, frame: 3);

        Assert.AreEqual(3, cache.Count);

        // 触摸 A，让 B 变成 LRU
        var aTouched = cache.TryGet(new Vector2Int(0, 0), 0, 0, frame: 4);
        Assert.IsNotNull(aTouched);

        // 取一个新的应该淘汰 B
        var d = cache.Acquire(new Vector2Int(3, 0), goalId: 0, goalVersion: 0, frame: 5);

        Assert.AreEqual(3, cache.Count);
        Assert.IsNotNull(cache.TryGet(new Vector2Int(0, 0), 0, 0, 6), "A 应仍在");
        Assert.IsNull(cache.TryGet(new Vector2Int(1, 0), 0, 0, 6), "B 应被淘汰");
        Assert.IsNotNull(cache.TryGet(new Vector2Int(2, 0), 0, 0, 6), "C 应仍在");
        Assert.IsNotNull(cache.TryGet(new Vector2Int(3, 0), 0, 0, 6), "D 应仍在");
    }

    [Test]
    public void InvalidateGoal_RemovesAllEntriesForGoal()
    {
        var cache = new FlowFieldCache(capacity: 4, cellsPerSide: 4, cellSize: 1f);
        cache.Acquire(new Vector2Int(0, 0), goalId: 0, goalVersion: 0, frame: 1);
        cache.Acquire(new Vector2Int(1, 0), goalId: 0, goalVersion: 0, frame: 2);
        cache.Acquire(new Vector2Int(0, 0), goalId: 1, goalVersion: 0, frame: 3);

        cache.InvalidateGoal(0);

        Assert.IsNull(cache.TryGet(new Vector2Int(0, 0), 0, 0, 4));
        Assert.IsNull(cache.TryGet(new Vector2Int(1, 0), 0, 0, 4));
        Assert.IsNotNull(cache.TryGet(new Vector2Int(0, 0), 1, 0, 4));
    }
}
