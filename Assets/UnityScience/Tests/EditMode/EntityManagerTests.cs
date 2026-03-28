using NUnit.Framework;
using UnityEngine;

public class EntityManagerTests
{
    private EntityManager em;

    [SetUp]
    public void SetUp()
    {
        em = new EntityManager(100, 50);
    }

    [Test]
    public void Init_ArraysAllocatedToCapacity()
    {
        Assert.AreEqual(100, em.Positions.Length);
        Assert.AreEqual(100, em.Velocities.Length);
        Assert.AreEqual(100, em.Rotations.Length);
        Assert.AreEqual(100, em.Scales.Length);
        Assert.AreEqual(100, em.ColliderTypes.Length);
        Assert.AreEqual(100, em.ColliderSizes.Length);
        Assert.AreEqual(100, em.LayerMasks.Length);
        Assert.AreEqual(100, em.SpriteIds.Length);
        Assert.AreEqual(100, em.Colors.Length);
        Assert.AreEqual(100, em.AliveFlags.Length);
        Assert.AreEqual(100, em.Tags.Length);
        Assert.AreEqual(0, em.ActiveCount);
    }

    [Test]
    public void Spawn_ReturnsValidIndex_AndIncrementsCount()
    {
        int idx = em.Spawn();
        Assert.AreEqual(0, idx);
        Assert.IsTrue(em.AliveFlags[idx]);
        Assert.AreEqual(1, em.ActiveCount);
    }

    [Test]
    public void Despawn_MarksDeadAndDecrementsCount()
    {
        int idx = em.Spawn();
        em.Despawn(idx);
        Assert.IsFalse(em.AliveFlags[idx]);
        Assert.AreEqual(0, em.ActiveCount);
    }

    [Test]
    public void Spawn_ReusesRecycledIndex()
    {
        int a = em.Spawn();
        int b = em.Spawn();
        em.Despawn(a);
        int c = em.Spawn();
        Assert.AreEqual(a, c);
    }

    [Test]
    public void Spawn_ReturnsNegativeOne_WhenFull()
    {
        for (int i = 0; i < 100; i++) em.Spawn();
        Assert.AreEqual(-1, em.Spawn());
    }

    [Test]
    public void ActiveIndices_ContainsOnlyAlive()
    {
        int a = em.Spawn();
        int b = em.Spawn();
        int c = em.Spawn();
        em.Despawn(b);
        em.RebuildActiveIndices();
        int[] active = em.GetActiveIndices(out int count);
        Assert.AreEqual(2, count);
        bool foundA = false, foundC = false;
        for (int i = 0; i < count; i++)
        {
            if (active[i] == a) foundA = true;
            if (active[i] == c) foundC = true;
        }
        Assert.IsTrue(foundA);
        Assert.IsTrue(foundC);
    }
}
