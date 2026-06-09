using NUnit.Framework;
using UnityEngine;

/// <summary>CrowdGridSpace / CrowdCostField / CrowdAgents 基础数据结构的 EditMode 测试。</summary>
public class CrowdCoreTests
{
    [Test]
    public void GridSpace_WorldCellRoundTrip()
    {
        var s = new CrowdGridSpace(8, 8, 1f, Vector2.zero);
        Assert.AreEqual(-4f, s.OriginX, 1e-5f);
        Assert.AreEqual(-4f, s.OriginY, 1e-5f);

        Assert.IsTrue(s.TryWorldToCell(new Vector2(0.5f, 0.5f), out int cx, out int cy));
        Assert.AreEqual(4, cx);
        Assert.AreEqual(4, cy);

        Vector2 c = s.CellCenter(4, 4);
        Assert.AreEqual(0.5f, c.x, 1e-5f);
        Assert.AreEqual(0.5f, c.y, 1e-5f);

        // 界外返回 false 但钳制到边界
        Assert.IsFalse(s.TryWorldToCell(new Vector2(100f, 100f), out int ex, out int ey));
        Assert.AreEqual(7, ex);
        Assert.AreEqual(7, ey);
    }

    [Test]
    public void CostField_SetBlocked_BumpsVersionAndDirty()
    {
        var s = new CrowdGridSpace(8, 8, 1f, Vector2.zero);
        var cf = new CrowdCostField(s);
        int v0 = cf.Version;
        Assert.IsFalse(cf.HasDirty);

        cf.SetBlocked(3, 3, true);
        Assert.AreEqual(v0 + 1, cf.Version);
        Assert.IsTrue(cf.IsBlocked(3, 3));
        Assert.IsTrue(cf.HasDirty);
        Assert.AreEqual(3, cf.DirtyMinX);
        Assert.AreEqual(3, cf.DirtyMaxX);

        // 重复设同值不再 bump
        int v1 = cf.Version;
        cf.SetBlocked(3, 3, true);
        Assert.AreEqual(v1, cf.Version);

        cf.ClearDirty();
        Assert.IsFalse(cf.HasDirty);
    }

    [Test]
    public void CostField_StampBoxWorld_BlocksRegion()
    {
        var s = new CrowdGridSpace(16, 16, 1f, Vector2.zero);
        var cf = new CrowdCostField(s);
        // 世界 AABB [(-2,-2),(2,2)] → cell 区域
        cf.StampBoxWorld(new Vector2(-2f, -2f), new Vector2(2f, 2f), true);
        Assert.IsTrue(cf.IsBlocked(8, 8));   // 世界 (0.5,0.5) 附近
        Assert.IsFalse(cf.IsBlocked(0, 0));  // 角落不受影响
    }

    [Test]
    public void Agents_SpawnDespawn_FreeStack()
    {
        var a = new CrowdAgents(4);
        Assert.AreEqual(0, a.AliveCount);

        int i0 = a.Spawn(Vector2.zero, 0.5f, 5f, 0);
        int i1 = a.Spawn(Vector2.one, 0.5f, 5f, 0);
        Assert.AreEqual(2, a.AliveCount);
        Assert.IsTrue(a.Alive[i0] && a.Alive[i1]);

        a.Despawn(i0);
        Assert.AreEqual(1, a.AliveCount);
        Assert.IsFalse(a.Alive[i0]);

        // 池满返回 -1
        a.Spawn(Vector2.zero, 0.5f, 5f, 0);
        a.Spawn(Vector2.zero, 0.5f, 5f, 0);
        a.Spawn(Vector2.zero, 0.5f, 5f, 0);
        int overflow = a.Spawn(Vector2.zero, 0.5f, 5f, 0);
        Assert.AreEqual(-1, overflow);
        Assert.AreEqual(4, a.AliveCount);
    }
}
