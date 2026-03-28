using NUnit.Framework;
using UnityEngine;

public class MovementSystemTests
{
    private EntityManager em;
    private MovementSystem system;

    [SetUp]
    public void SetUp()
    {
        em = new EntityManager(100, 50);
        system = new MovementSystem(em);
    }

    [Test]
    public void Update_MovesEntityByVelocity()
    {
        int idx = em.Spawn();
        em.Positions[idx] = new Vector2(0f, 0f);
        em.Velocities[idx] = new Vector2(10f, 5f);

        system.Update(0.1f); // dt = 0.1s

        Assert.AreEqual(1f, em.Positions[idx].x, 0.001f);
        Assert.AreEqual(0.5f, em.Positions[idx].y, 0.001f);
    }

    [Test]
    public void Update_SkipsDeadEntities()
    {
        int a = em.Spawn();
        em.Positions[a] = Vector2.zero;
        em.Velocities[a] = new Vector2(10f, 0f);

        int b = em.Spawn();
        em.Despawn(b); // 死亡
        em.Velocities[b] = new Vector2(10f, 0f);

        system.Update(1f);

        Assert.AreEqual(10f, em.Positions[a].x, 0.001f);
        Assert.AreEqual(0f, em.Positions[b].x, 0.001f); // 未移动
    }
}
