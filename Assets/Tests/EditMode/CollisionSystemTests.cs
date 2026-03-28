using NUnit.Framework;
using UnityEngine;

public class CollisionSystemTests
{
    private EntityManager em;
    private CollisionConfig config;
    private CollisionSystem system;

    [SetUp]
    public void SetUp()
    {
        em = new EntityManager(100, 200);
        config = ScriptableObject.CreateInstance<CollisionConfig>();
        config.gridCellSize = 5f;
        // 层 0 vs 层 1 碰撞，每帧检测
        config.SetLayerCollision(0, 1, true, 1);

        system = new CollisionSystem(em, config, 100f, 100f, 200);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(config);
    }

    [Test]
    public void CircleVsCircle_Overlapping_ProducesEvent()
    {
        int a = em.Spawn();
        em.Positions[a] = new Vector2(0f, 0f);
        em.ColliderTypes[a] = 0; // Circle
        em.ColliderSizes[a] = new Vector2(1f, 0f); // radius=1
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = new Vector2(1.5f, 0f);
        em.ColliderTypes[b] = 0; // Circle
        em.ColliderSizes[b] = new Vector2(1f, 0f); // radius=1
        em.LayerMasks[b] = 1;

        system.Update(0);

        CollisionEvent[] events = system.GetEvents(out int count);
        Assert.AreEqual(1, count);
        Assert.AreEqual(0, events[0].type); // Enter
    }

    [Test]
    public void CircleVsCircle_NotOverlapping_NoEvent()
    {
        int a = em.Spawn();
        em.Positions[a] = new Vector2(0f, 0f);
        em.ColliderTypes[a] = 0;
        em.ColliderSizes[a] = new Vector2(1f, 0f);
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = new Vector2(10f, 0f);
        em.ColliderTypes[b] = 0;
        em.ColliderSizes[b] = new Vector2(1f, 0f);
        em.LayerMasks[b] = 1;

        system.Update(0);

        system.GetEvents(out int count);
        Assert.AreEqual(0, count);
    }

    [Test]
    public void AABBvsAABB_Overlapping_ProducesEvent()
    {
        int a = em.Spawn();
        em.Positions[a] = new Vector2(0f, 0f);
        em.ColliderTypes[a] = 1; // AABB
        em.ColliderSizes[a] = new Vector2(2f, 2f); // halfW=2, halfH=2
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = new Vector2(3f, 0f);
        em.ColliderTypes[b] = 1;
        em.ColliderSizes[b] = new Vector2(2f, 2f);
        em.LayerMasks[b] = 1;

        system.Update(0);

        CollisionEvent[] events = system.GetEvents(out int count);
        Assert.AreEqual(1, count);
    }

    [Test]
    public void CircleVsAABB_Overlapping_ProducesEvent()
    {
        int a = em.Spawn();
        em.Positions[a] = new Vector2(0f, 0f);
        em.ColliderTypes[a] = 0; // Circle
        em.ColliderSizes[a] = new Vector2(1f, 0f);
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = new Vector2(1.5f, 0f);
        em.ColliderTypes[b] = 1; // AABB
        em.ColliderSizes[b] = new Vector2(1f, 1f);
        em.LayerMasks[b] = 1;

        system.Update(0);

        CollisionEvent[] events = system.GetEvents(out int count);
        Assert.AreEqual(1, count);
    }

    [Test]
    public void SameLayer_NoCollision_WhenNotConfigured()
    {
        // 层 0 vs 层 0 未配置碰撞
        int a = em.Spawn();
        em.Positions[a] = Vector2.zero;
        em.ColliderTypes[a] = 0;
        em.ColliderSizes[a] = new Vector2(5f, 0f);
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = Vector2.zero;
        em.ColliderTypes[b] = 0;
        em.ColliderSizes[b] = new Vector2(5f, 0f);
        em.LayerMasks[b] = 0;

        system.Update(0);

        system.GetEvents(out int count);
        Assert.AreEqual(0, count);
    }

    [Test]
    public void TimeSlice_SkipsFrame()
    {
        config.SetLayerCollision(2, 3, true, 3); // 每 3 帧检测

        int a = em.Spawn();
        em.Positions[a] = Vector2.zero;
        em.ColliderTypes[a] = 0;
        em.ColliderSizes[a] = new Vector2(5f, 0f);
        em.LayerMasks[a] = 2;

        int b = em.Spawn();
        em.Positions[b] = Vector2.zero;
        em.ColliderTypes[b] = 0;
        em.ColliderSizes[b] = new Vector2(5f, 0f);
        em.LayerMasks[b] = 3;

        // 帧 0: 应该检测 (0 % 3 == 0)
        system.Update(0);
        system.GetEvents(out int count0);
        Assert.AreEqual(1, count0);

        // 帧 1: 应该跳过 (1 % 3 != 0)
        system.Update(1);
        system.GetEvents(out int count1);
        Assert.AreEqual(0, count1);
    }

    [Test]
    public void CollisionStay_OnSecondFrame()
    {
        int a = em.Spawn();
        em.Positions[a] = Vector2.zero;
        em.ColliderTypes[a] = 0;
        em.ColliderSizes[a] = new Vector2(5f, 0f);
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = Vector2.zero;
        em.ColliderTypes[b] = 0;
        em.ColliderSizes[b] = new Vector2(5f, 0f);
        em.LayerMasks[b] = 1;

        system.Update(0);
        CollisionEvent[] events = system.GetEvents(out int count);
        Assert.AreEqual(1, count);
        Assert.AreEqual(0, events[0].type); // Enter

        system.Update(1);
        events = system.GetEvents(out count);
        Assert.AreEqual(1, count);
        Assert.AreEqual(1, events[0].type); // Stay
    }

    [Test]
    public void CollisionExit_WhenSeparated()
    {
        int a = em.Spawn();
        em.Positions[a] = Vector2.zero;
        em.ColliderTypes[a] = 0;
        em.ColliderSizes[a] = new Vector2(1f, 0f);
        em.LayerMasks[a] = 0;

        int b = em.Spawn();
        em.Positions[b] = new Vector2(0.5f, 0f);
        em.ColliderTypes[b] = 0;
        em.ColliderSizes[b] = new Vector2(1f, 0f);
        em.LayerMasks[b] = 1;

        // 帧 0: Enter
        system.Update(0);

        // 帧 1: 分离
        em.Positions[b] = new Vector2(100f, 0f);
        system.Update(1);
        CollisionEvent[] events = system.GetEvents(out int count);
        // 应该包含一个 Exit 事件
        bool hasExit = false;
        for (int i = 0; i < count; i++)
        {
            if (events[i].type == 2) hasExit = true;
        }
        Assert.IsTrue(hasExit);
    }
}
