using NUnit.Framework;
using UnityEngine;

public class Light2DDataTests
{
    private Light2DData data;

    [SetUp]
    public void SetUp()
    {
        data = new Light2DData(maxLights: 8, maxOccluders: 16);
    }

    [Test]
    public void Init_ArraysAllocatedToCapacity()
    {
        Assert.AreEqual(8, data.LightPositions.Length);
        Assert.AreEqual(8, data.LightColors.Length);
        Assert.AreEqual(8, data.LightRadii.Length);
        Assert.AreEqual(8, data.LightIntensities.Length);
        Assert.AreEqual(8, data.LightFalloffs.Length);
        Assert.AreEqual(8, data.LightSoftness.Length);
        Assert.AreEqual(8, data.LightActive.Length);
        Assert.AreEqual(0, data.ActiveLightCount);
    }

    [Test]
    public void AddLight_ReturnsValidId_AndIncrementsCount()
    {
        int id = data.AddLight(Vector2.zero, Color.white, 10f, 1f, 2f, 0f);
        Assert.AreEqual(0, id);
        Assert.AreEqual(1, data.ActiveLightCount);
        Assert.IsTrue(data.LightActive[id]);
        Assert.AreEqual(10f, data.LightRadii[id]);
    }

    [Test]
    public void RemoveLight_FreesSlotAndDecrementsCount()
    {
        int id = data.AddLight(Vector2.zero, Color.white, 10f, 1f, 2f, 0f);
        data.RemoveLight(id);
        Assert.AreEqual(0, data.ActiveLightCount);
        Assert.IsFalse(data.LightActive[id]);
    }

    [Test]
    public void AddLight_ReusesRecycledId()
    {
        int a = data.AddLight(Vector2.zero, Color.white, 10f, 1f, 2f, 0f);
        int b = data.AddLight(Vector2.one, Color.red, 5f, 1f, 2f, 0f);
        data.RemoveLight(a);
        int c = data.AddLight(Vector2.up, Color.blue, 8f, 1f, 2f, 0f);
        Assert.AreEqual(a, c);
    }

    [Test]
    public void AddLight_ReturnsNegativeOne_WhenFull()
    {
        for (int i = 0; i < 8; i++)
            data.AddLight(Vector2.zero, Color.white, 10f, 1f, 2f, 0f);
        int overflow = data.AddLight(Vector2.zero, Color.white, 10f, 1f, 2f, 0f);
        Assert.AreEqual(-1, overflow);
    }

    [Test]
    public void AddOccluderEdge_ReturnsValidId()
    {
        int id = data.AddOccluderEdge(Vector2.zero, Vector2.right);
        Assert.AreEqual(0, id);
        Assert.AreEqual(1, data.StaticEdgeCount);
    }

    [Test]
    public void AddOccluderRect_AddsFourEdges()
    {
        int id = data.AddOccluderRect(Vector2.zero, new Vector2(2f, 2f));
        Assert.GreaterOrEqual(id, 0);
        Assert.AreEqual(4, data.StaticEdgeCount);
    }

    [Test]
    public void RemoveOccluder_FreesEdges()
    {
        int id = data.AddOccluderEdge(Vector2.zero, Vector2.right);
        data.RemoveOccluder(id);
        Assert.AreEqual(0, data.StaticEdgeCount);
    }

    [Test]
    public void AddOccluderEdge_ReturnsNegativeOne_WhenFull()
    {
        for (int i = 0; i < 16; i++)
            data.AddOccluderEdge(Vector2.zero, Vector2.right);
        int overflow = data.AddOccluderEdge(Vector2.zero, Vector2.right);
        Assert.AreEqual(-1, overflow);
    }
}
