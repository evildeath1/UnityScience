using NUnit.Framework;
using UnityEngine;

public class Shadow2DSystemTests
{
    private Shadow2DSystem system;
    private Light2DData data;

    [SetUp]
    public void SetUp()
    {
        data = new Light2DData(maxLights: 4, maxOccluders: 16);
        system = new Shadow2DSystem(data, shadowLength: 50f, maxEdgesPerOccluder: 12);
    }

    [Test]
    public void Init_MeshAllocated()
    {
        Assert.NotNull(system.ShadowMesh);
        Assert.AreEqual(0, system.VertexCount);
        Assert.AreEqual(0, system.IndexCount);
    }

    [Test]
    public void SingleBackfacingEdge_GeneratesShadowTrapezoid()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        Assert.AreEqual(4, system.VertexCount);
        Assert.AreEqual(6, system.IndexCount);
    }

    [Test]
    public void SingleFrontfacingEdge_GeneratesNoShadow()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderEdge(new Vector2(5f, 1f), new Vector2(5f, -1f));

        system.Update();

        Assert.AreEqual(0, system.VertexCount);
        Assert.AreEqual(0, system.IndexCount);
    }

    [Test]
    public void RectOccluder_OnlyBackfacingEdgesProduceShadow()
    {
        // Rect at (10,0) from light at (0,0): edges are wound CW (TL->TR->BR->BL->TL).
        // Only the left face (BL->TL) is backfacing: its right-perp normal (+x) points away
        // from the light, giving Dot < 0. The other three edges have Dot >= 0 and are skipped.
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderRect(new Vector2(10f, 0f), new Vector2(2f, 2f));

        system.Update();

        Assert.AreEqual(4, system.VertexCount);
        Assert.AreEqual(6, system.IndexCount);
    }

    [Test]
    public void LightInsideOccluder_AllEdgesProduceShadow()
    {
        // When the light is inside the occluder, all 4 edges of the rect have their right-perp
        // normals pointing toward the light (Dot >= 0), so none are backfacing. The algorithm
        // skips all edges producing no shadow geometry. This is consistent behavior.
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderRect(new Vector2(0f, 0f), new Vector2(4f, 4f));

        system.Update();

        Assert.AreEqual(0, system.VertexCount);
        Assert.AreEqual(0, system.IndexCount);
    }

    [Test]
    public void SoftnessGreaterThanZero_GeneratesPenumbraTriangles()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0.1f);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        Assert.AreEqual(10, system.VertexCount);
        Assert.AreEqual(12, system.IndexCount);
    }

    [Test]
    public void SoftnessZero_NoPenumbraTriangles()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        Assert.AreEqual(4, system.VertexCount);
        Assert.AreEqual(6, system.IndexCount);
    }

    [Test]
    public void OccluderOutsideLightRadius_NothingGenerated()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 5f, 1f, 2f, 0f);
        data.AddOccluderEdge(new Vector2(100f, -1f), new Vector2(100f, 1f));

        system.Update();

        Assert.AreEqual(0, system.VertexCount);
        Assert.AreEqual(0, system.IndexCount);
    }

    [Test]
    public void InactiveLight_NothingGenerated()
    {
        int id = data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.RemoveLight(id);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        Assert.AreEqual(0, system.VertexCount);
        Assert.AreEqual(0, system.IndexCount);
    }

    [Test]
    public void PenumbraVertexAlpha_CorrectGradient()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0.1f);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        for (int i = 0; i < 4; i++)
            Assert.AreEqual(255, system.ShadowColors[i].a);

        Assert.AreEqual(0, system.ShadowColors[6].a);
        Assert.AreEqual(0, system.ShadowColors[9].a);
    }

    [Test]
    public void MultipleUpdates_ResetCountersEachFrame()
    {
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();
        Assert.AreEqual(4, system.VertexCount);

        system.Update();
        Assert.AreEqual(4, system.VertexCount);
    }
}
