// Assets/UnityScience/Tests/EditMode/Shadow2DAdapterTests.cs
using NUnit.Framework;
using UnityEngine;

public class Shadow2DAdapterTests
{
    private EntityManager em;
    private Light2DData lightData;
    private Shadow2DAdapter adapter;

    [SetUp]
    public void SetUp()
    {
        em = new EntityManager(100, 50);
        lightData = new Light2DData(maxLights: 4, maxOccluders: 64);
        adapter = new Shadow2DAdapter(em, lightData, maxEdgesPerOccluder: 12);
    }

    [Test]
    public void NoShadowCasters_EmptyResult()
    {
        int id = em.Spawn();
        em.ShadowCasterFlags[id] = false;
        em.RebuildActiveIndices();

        adapter.Sync();

        Assert.AreEqual(0, adapter.MergedEdgeCount);
    }

    [Test]
    public void CircleCollider_ProducesNGonEdges()
    {
        int id = em.Spawn();
        em.Positions[id] = new Vector2(5f, 5f);
        em.ColliderTypes[id] = 0; // Circle
        em.ColliderSizes[id] = new Vector2(1f, 0f); // radius = 1
        em.ShadowCasterFlags[id] = true;
        em.ShadowShapeTypes[id] = ShadowShapeType.FromCollider;
        em.RebuildActiveIndices();

        adapter.Sync();

        // Default circle segments = 8
        Assert.AreEqual(8, adapter.MergedEdgeCount);
    }

    [Test]
    public void AABBCollider_ProducesFourEdges()
    {
        int id = em.Spawn();
        em.Positions[id] = new Vector2(3f, 3f);
        em.ColliderTypes[id] = 1; // AABB
        em.ColliderSizes[id] = new Vector2(1f, 0.5f); // halfW=1, halfH=0.5
        em.ShadowCasterFlags[id] = true;
        em.ShadowShapeTypes[id] = ShadowShapeType.FromCollider;
        em.RebuildActiveIndices();

        adapter.Sync();

        Assert.AreEqual(4, adapter.MergedEdgeCount);
    }

    [Test]
    public void MergesStaticEdgesWithECSEdges()
    {
        lightData.AddOccluderEdge(Vector2.zero, Vector2.right);

        int id = em.Spawn();
        em.Positions[id] = new Vector2(3f, 3f);
        em.ColliderTypes[id] = 1;
        em.ColliderSizes[id] = new Vector2(1f, 0.5f);
        em.ShadowCasterFlags[id] = true;
        em.ShadowShapeTypes[id] = ShadowShapeType.FromCollider;
        em.RebuildActiveIndices();

        adapter.Sync();

        // 1 static + 4 AABB = 5
        Assert.AreEqual(5, adapter.MergedEdgeCount);
    }

    [Test]
    public void DeadEntity_NotIncluded()
    {
        int id = em.Spawn();
        em.ShadowCasterFlags[id] = true;
        em.ColliderTypes[id] = 1;
        em.ColliderSizes[id] = new Vector2(1f, 1f);
        em.Despawn(id);
        em.RebuildActiveIndices();

        adapter.Sync();

        Assert.AreEqual(0, adapter.MergedEdgeCount);
    }
}
