# Light2D Shadow System Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a high-performance 2D point light + shadow system with CPU shadow geometry and GPU light accumulation, targeting WeChat/Douyin mini-games via Unity WebGL export.

**Architecture:** CPU generates shadow volume geometry per light-occluder pair (backface extrusion). All shadows batch into a single dynamic Mesh. A Light RenderTexture accumulates per-light contributions (additive light, reverse-subtract shadow), then composites onto the scene via multiply blend. Independent module with optional ECS adapter.

**Tech Stack:** Unity 2022 LTS, URP 14.0.8, HLSL shaders (no Compute/MRT), C# with SoA data layout, NUnit tests.

**Spec:** `docs/superpowers/specs/2026-04-04-light2d-shadow-design.md`

---

## File Structure

```
Assets/UnityScience/Core/
  Light2DConfig.cs              — ScriptableObject config + enums

Assets/UnityScience/Systems/
  Light2DData.cs                — SoA arrays for lights + occluders, ID management
  Shadow2DSystem.cs             — CPU shadow geometry generation
  Shadow2DAdapter.cs            — EntityManager bridge
  Light2DRenderer.cs            — RT management + rendering pipeline
  Light2DManager.cs             — Entry point MonoBehaviour + public API

Assets/UnityScience/Shaders/Light2D/
  Light2DInput.hlsl             — Shared CBUFFER + attenuation function
  Light2D.shader                — Light area (Additive blend)
  Light2DShadow.shader          — Shadow geometry (ReverseSubtract blend)
  Light2DComposite.shader       — Final composite (Multiply blend)
  Light2DBlur.shader            — Kawase blur (optional soft shadow post)

Assets/UnityScience/Tests/EditMode/
  Light2DDataTests.cs           — Data management tests
  Shadow2DSystemTests.cs        — Shadow geometry algorithm tests
  Shadow2DAdapterTests.cs       — ECS adapter tests
```

---

### Task 1: Light2DConfig — Enums and ScriptableObject

**Files:**
- Create: `Assets/UnityScience/Core/Light2DConfig.cs`

- [ ] **Step 1: Create Light2DConfig with enums and config fields**

```csharp
// Assets/UnityScience/Core/Light2DConfig.cs
using UnityEngine;

public enum ShadowShapeType : byte
{
    FromCollider = 0,
    Custom = 1
}

public enum LightRTDownscale : int
{
    Full = 1,
    Half = 2,
    Quarter = 4
}

public enum BlurQuality : int
{
    None = 0,
    Low = 1,
    Medium = 2
}

[CreateAssetMenu(fileName = "Light2DConfig", menuName = "UnityScience/Light2DConfig")]
public class Light2DConfig : ScriptableObject
{
    [Header("环境光")]
    [Tooltip("场景环境光颜色，无光照区域的基底颜色")]
    public Color ambientColor = new Color(0.1f, 0.1f, 0.15f, 1f);

    [Header("容量")]
    [Tooltip("最大光源数量")]
    public int maxLights = 32;

    [Tooltip("最大遮挡物数量（不含 ECS 实体）")]
    public int maxOccluders = 256;

    [Tooltip("每个遮挡物最大边数（圆形近似精度）")]
    public int maxEdgesPerOccluder = 12;

    [Header("阴影")]
    [Tooltip("阴影投射最大距离")]
    public float shadowLength = 50f;

    [Header("渲染")]
    [Tooltip("Light RT 降采样倍率")]
    public LightRTDownscale downscale = LightRTDownscale.Full;

    [Tooltip("软阴影模糊质量")]
    public BlurQuality blurQuality = BlurQuality.None;

    [Tooltip("Kawase blur 偏移量")]
    public float blurOffset = 1.5f;
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Core/Light2DConfig.cs
git commit -m "feat(light2d): add Light2DConfig ScriptableObject with enums"
```

---

### Task 2: Light2DData — SoA Data Management + Tests

**Files:**
- Create: `Assets/UnityScience/Systems/Light2DData.cs`
- Create: `Assets/UnityScience/Tests/EditMode/Light2DDataTests.cs`

- [ ] **Step 1: Write failing tests for Light2DData**

```csharp
// Assets/UnityScience/Tests/EditMode/Light2DDataTests.cs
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
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter Light2DDataTests`
Expected: FAIL — `Light2DData` class not found.

- [ ] **Step 3: Implement Light2DData**

```csharp
// Assets/UnityScience/Systems/Light2DData.cs
using UnityEngine;

public struct OccluderEdge
{
    public Vector2 Start;
    public Vector2 End;
}

public class Light2DData
{
    // Light SoA arrays
    public Vector2[] LightPositions;
    public Color[] LightColors;
    public float[] LightRadii;
    public float[] LightIntensities;
    public float[] LightFalloffs;
    public float[] LightSoftness;
    public bool[] LightActive;
    public int ActiveLightCount { get; private set; }

    private int[] lightFreeStack;
    private int lightFreeTop;
    private int lightCapacity;

    // Occluder data
    public OccluderEdge[] StaticEdges;
    public int StaticEdgeCount { get; private set; }

    // Occluder tracking: each occluder records its start index and edge count in StaticEdges
    private int[] occluderStartIndex;
    private int[] occluderEdgeCount;
    private bool[] occluderActive;
    private int[] occluderFreeStack;
    private int occluderFreeTop;
    private int occluderCapacity;

    public Light2DData(int maxLights, int maxOccluders)
    {
        lightCapacity = maxLights;
        LightPositions = new Vector2[maxLights];
        LightColors = new Color[maxLights];
        LightRadii = new float[maxLights];
        LightIntensities = new float[maxLights];
        LightFalloffs = new float[maxLights];
        LightSoftness = new float[maxLights];
        LightActive = new bool[maxLights];
        ActiveLightCount = 0;

        lightFreeStack = new int[maxLights];
        lightFreeTop = maxLights;
        for (int i = maxLights - 1; i >= 0; i--)
            lightFreeStack[maxLights - 1 - i] = i;

        occluderCapacity = maxOccluders;
        // Each occluder can be a single edge; rects take 4 edges but 1 occluder slot
        // StaticEdges sized for worst case: each occluder could be a rect (4 edges)
        StaticEdges = new OccluderEdge[maxOccluders * 4];
        StaticEdgeCount = 0;

        occluderStartIndex = new int[maxOccluders];
        occluderEdgeCount = new int[maxOccluders];
        occluderActive = new bool[maxOccluders];
        occluderFreeStack = new int[maxOccluders];
        occluderFreeTop = maxOccluders;
        for (int i = maxOccluders - 1; i >= 0; i--)
            occluderFreeStack[maxOccluders - 1 - i] = i;
    }

    public int AddLight(Vector2 pos, Color color, float radius, float intensity, float falloff, float softness)
    {
        if (lightFreeTop == 0) return -1;
        lightFreeTop--;
        int id = lightFreeStack[lightFreeTop];
        LightPositions[id] = pos;
        LightColors[id] = color;
        LightRadii[id] = radius;
        LightIntensities[id] = intensity;
        LightFalloffs[id] = falloff;
        LightSoftness[id] = softness;
        LightActive[id] = true;
        ActiveLightCount++;
        return id;
    }

    public void RemoveLight(int id)
    {
        if (!LightActive[id]) return;
        LightActive[id] = false;
        lightFreeStack[lightFreeTop] = id;
        lightFreeTop++;
        ActiveLightCount--;
    }

    public int AddOccluderEdge(Vector2 start, Vector2 end)
    {
        if (occluderFreeTop == 0) return -1;
        if (StaticEdgeCount >= StaticEdges.Length) return -1;

        occluderFreeTop--;
        int id = occluderFreeStack[occluderFreeTop];

        occluderStartIndex[id] = StaticEdgeCount;
        occluderEdgeCount[id] = 1;
        occluderActive[id] = true;

        StaticEdges[StaticEdgeCount] = new OccluderEdge { Start = start, End = end };
        StaticEdgeCount++;
        return id;
    }

    public int AddOccluderRect(Vector2 center, Vector2 size)
    {
        if (occluderFreeTop == 0) return -1;
        if (StaticEdgeCount + 4 > StaticEdges.Length) return -1;

        occluderFreeTop--;
        int id = occluderFreeStack[occluderFreeTop];

        float hw = size.x * 0.5f;
        float hh = size.y * 0.5f;
        Vector2 tl = center + new Vector2(-hw, hh);
        Vector2 tr = center + new Vector2(hw, hh);
        Vector2 br = center + new Vector2(hw, -hh);
        Vector2 bl = center + new Vector2(-hw, -hh);

        occluderStartIndex[id] = StaticEdgeCount;
        occluderEdgeCount[id] = 4;
        occluderActive[id] = true;

        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = tl, End = tr };
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = tr, End = br };
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = br, End = bl };
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = bl, End = tl };
        return id;
    }

    public void RemoveOccluder(int id)
    {
        if (!occluderActive[id]) return;
        occluderActive[id] = false;

        int start = occluderStartIndex[id];
        int count = occluderEdgeCount[id];
        int moveCount = StaticEdgeCount - (start + count);

        if (moveCount > 0)
        {
            System.Array.Copy(StaticEdges, start + count, StaticEdges, start, moveCount);
            // Update start indices for occluders after this one
            for (int i = 0; i < occluderCapacity; i++)
            {
                if (occluderActive[i] && occluderStartIndex[i] > start)
                    occluderStartIndex[i] -= count;
            }
        }

        StaticEdgeCount -= count;
        occluderFreeStack[occluderFreeTop] = id;
        occluderFreeTop++;
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter Light2DDataTests`
Expected: All 8 tests PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Systems/Light2DData.cs Assets/UnityScience/Tests/EditMode/Light2DDataTests.cs
git commit -m "feat(light2d): add Light2DData with SoA arrays and free stack ID management"
```

---

### Task 3: Shadow2DSystem — Core Shadow Geometry Algorithm + Tests

**Files:**
- Create: `Assets/UnityScience/Systems/Shadow2DSystem.cs`
- Create: `Assets/UnityScience/Tests/EditMode/Shadow2DSystemTests.cs`

- [ ] **Step 1: Write failing tests for Shadow2DSystem**

```csharp
// Assets/UnityScience/Tests/EditMode/Shadow2DSystemTests.cs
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
        // Light at origin, edge to the right facing away (normal points right, away from light)
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        // Edge with normal pointing right (+x): start=(5,-1), end=(5,1)
        // Perpendicular of (end-start)=(0,2) is (2,0) normalized=(1,0) → points right
        // toLight = (0,0)-(5,0) = (-5,0), dot((1,0),(-5,0)) = -5 < 0 → backfacing ✓
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        // Should produce 1 trapezoid = 4 vertices, 6 indices (2 triangles)
        Assert.AreEqual(4, system.VertexCount);
        Assert.AreEqual(6, system.IndexCount);
    }

    [Test]
    public void SingleFrontfacingEdge_GeneratesNoShadow()
    {
        // Light at origin, edge facing toward light (normal points left toward light)
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        // Edge: start=(5,1), end=(5,-1)
        // Perpendicular of (end-start)=(0,-2) is (-2,0) normalized=(-1,0) → points left
        // toLight = (0,0)-(5,0) = (-5,0), dot((-1,0),(-5,0)) = 5 > 0 → frontfacing
        data.AddOccluderEdge(new Vector2(5f, 1f), new Vector2(5f, -1f));

        system.Update();

        Assert.AreEqual(0, system.VertexCount);
        Assert.AreEqual(0, system.IndexCount);
    }

    [Test]
    public void RectOccluder_OnlyBackfacingEdgesProduceShadow()
    {
        // Light at origin, rect at (10,0) size (2,2)
        // 2 of 4 edges should be backfacing
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderRect(new Vector2(10f, 0f), new Vector2(2f, 2f));

        system.Update();

        // 2 backfacing edges → 2 trapezoids → 8 vertices, 12 indices
        Assert.AreEqual(8, system.VertexCount);
        Assert.AreEqual(12, system.IndexCount);
    }

    [Test]
    public void LightInsideOccluder_AllEdgesBackface()
    {
        // Light at center of a large rect
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0f);
        data.AddOccluderRect(new Vector2(0f, 0f), new Vector2(4f, 4f));

        system.Update();

        // All 4 edges backface → 4 trapezoids → 16 vertices, 24 indices
        Assert.AreEqual(16, system.VertexCount);
        Assert.AreEqual(24, system.IndexCount);
    }

    [Test]
    public void SoftnessGreaterThanZero_GeneratesPenumbraTriangles()
    {
        // softness > 0 → each backfacing edge also gets 2 penumbra triangles (3 verts, 3 indices each)
        data.AddLight(new Vector2(0f, 0f), Color.white, 100f, 1f, 2f, 0.1f);
        data.AddOccluderEdge(new Vector2(5f, -1f), new Vector2(5f, 1f));

        system.Update();

        // 1 trapezoid (4v, 6i) + 2 penumbra triangles (6v, 6i) = 10 vertices, 12 indices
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
        // Edge far away at x=100, well outside radius 5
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

        // Trapezoid vertices (indices 0-3) should have alpha = 255 (full shadow)
        for (int i = 0; i < 4; i++)
            Assert.AreEqual(255, system.ShadowColors[i].a);

        // Penumbra outer vertices should have alpha = 0
        // Penumbra triangle 1: verts [4,5,6] — vertex 6 is the outer
        Assert.AreEqual(0, system.ShadowColors[6].a);
        // Penumbra triangle 2: verts [7,8,9] — vertex 9 is the outer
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
        Assert.AreEqual(4, system.VertexCount); // Same, not doubled
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter Shadow2DSystemTests`
Expected: FAIL — `Shadow2DSystem` class not found.

- [ ] **Step 3: Implement Shadow2DSystem**

```csharp
// Assets/UnityScience/Systems/Shadow2DSystem.cs
using UnityEngine;

public class Shadow2DSystem
{
    private readonly Light2DData data;
    private readonly float shadowLength;

    // Pre-allocated shadow geometry buffers
    private Vector3[] vertices;
    private Color32[] colors;
    private int[] indices;

    public int VertexCount { get; private set; }
    public int IndexCount { get; private set; }
    public Mesh ShadowMesh { get; private set; }

    // Expose for testing
    public Vector3[] ShadowVertices => vertices;
    public Color32[] ShadowColors => colors;

    // Temporary edge buffer for ECS adapter merge
    private OccluderEdge[] allEdges;
    private int allEdgeCount;

    public Shadow2DSystem(Light2DData data, float shadowLength, int maxEdgesPerOccluder)
    {
        this.data = data;
        this.shadowLength = shadowLength;

        int maxLights = data.LightPositions.Length;
        int maxTotalEdges = data.StaticEdges.Length;
        // Per edge: 4 verts (trapezoid) + 6 verts (2 penumbra triangles) = 10 max
        int maxVerts = maxLights * maxTotalEdges * 10;
        // Per edge: 6 indices (trapezoid) + 6 indices (2 penumbra) = 12 max
        int maxIdx = maxLights * maxTotalEdges * 12;

        vertices = new Vector3[maxVerts];
        colors = new Color32[maxVerts];
        indices = new int[maxIdx];

        allEdges = new OccluderEdge[maxTotalEdges];

        ShadowMesh = new Mesh();
        ShadowMesh.MarkDynamic();
    }

    /// <summary>
    /// Set merged edge list from adapter. Call before Update() if using ECS.
    /// If not called, Update() uses data.StaticEdges directly.
    /// </summary>
    public void SetMergedEdges(OccluderEdge[] edges, int count)
    {
        allEdges = edges;
        allEdgeCount = count;
    }

    public void Update()
    {
        VertexCount = 0;
        IndexCount = 0;

        // If no merged edges set externally, use static edges
        if (allEdges == null || allEdgeCount == 0)
        {
            allEdges = data.StaticEdges;
            allEdgeCount = data.StaticEdgeCount;
        }

        int lightCap = data.LightPositions.Length;
        var lightPositions = data.LightPositions;
        var lightRadii = data.LightRadii;
        var lightActive = data.LightActive;
        var lightSoftness = data.LightSoftness;

        for (int li = 0; li < lightCap; li++)
        {
            if (!lightActive[li]) continue;

            Vector2 lightPos = lightPositions[li];
            float lightRadius = lightRadii[li];
            float softness = lightSoftness[li];

            for (int ei = 0; ei < allEdgeCount; ei++)
            {
                Vector2 start = allEdges[ei].Start;
                Vector2 end = allEdges[ei].End;

                // Spatial culling: check edge midpoint distance to light
                Vector2 mid = (start + end) * 0.5f;
                float edgeHalfLen = (end - start).magnitude * 0.5f;
                if ((mid - lightPos).sqrMagnitude > (lightRadius + edgeHalfLen) * (lightRadius + edgeHalfLen))
                    continue;

                // Backface test
                Vector2 edgeDir = end - start;
                Vector2 edgeNormal = new Vector2(edgeDir.y, -edgeDir.x); // perpendicular (right-hand)
                Vector2 toLight = lightPos - mid;

                if (Vector2.Dot(edgeNormal, toLight) >= 0f)
                    continue; // Frontfacing, skip

                // Extrude shadow trapezoid
                Vector2 dirA = (start - lightPos).normalized;
                Vector2 dirB = (end - lightPos).normalized;
                Vector2 farA = start + dirA * shadowLength;
                Vector2 farB = end + dirB * shadowLength;

                int vi = VertexCount;
                int ii = IndexCount;

                Color32 fullShadow = new Color32(0, 0, 0, 255);

                vertices[vi + 0] = new Vector3(start.x, start.y, 0f);
                vertices[vi + 1] = new Vector3(end.x, end.y, 0f);
                vertices[vi + 2] = new Vector3(farB.x, farB.y, 0f);
                vertices[vi + 3] = new Vector3(farA.x, farA.y, 0f);
                colors[vi + 0] = fullShadow;
                colors[vi + 1] = fullShadow;
                colors[vi + 2] = fullShadow;
                colors[vi + 3] = fullShadow;

                indices[ii + 0] = vi + 0;
                indices[ii + 1] = vi + 1;
                indices[ii + 2] = vi + 2;
                indices[ii + 3] = vi + 0;
                indices[ii + 4] = vi + 2;
                indices[ii + 5] = vi + 3;

                VertexCount += 4;
                IndexCount += 6;

                // Penumbra triangles (soft shadow)
                if (softness > 0f)
                {
                    float penAngle = softness;

                    // Penumbra triangle A (left side of shadow edge)
                    Vector2 penDirA = RotateVector(dirA, -penAngle);
                    Vector2 penFarA = start + penDirA * shadowLength;

                    Color32 noShadow = new Color32(0, 0, 0, 0);

                    vi = VertexCount;
                    ii = IndexCount;
                    vertices[vi + 0] = new Vector3(start.x, start.y, 0f);
                    vertices[vi + 1] = new Vector3(farA.x, farA.y, 0f);
                    vertices[vi + 2] = new Vector3(penFarA.x, penFarA.y, 0f);
                    colors[vi + 0] = fullShadow;
                    colors[vi + 1] = fullShadow;
                    colors[vi + 2] = noShadow;
                    indices[ii + 0] = vi + 0;
                    indices[ii + 1] = vi + 1;
                    indices[ii + 2] = vi + 2;
                    VertexCount += 3;
                    IndexCount += 3;

                    // Penumbra triangle B (right side of shadow edge)
                    Vector2 penDirB = RotateVector(dirB, penAngle);
                    Vector2 penFarB = end + penDirB * shadowLength;

                    vi = VertexCount;
                    ii = IndexCount;
                    vertices[vi + 0] = new Vector3(end.x, end.y, 0f);
                    vertices[vi + 1] = new Vector3(farB.x, farB.y, 0f);
                    vertices[vi + 2] = new Vector3(penFarB.x, penFarB.y, 0f);
                    colors[vi + 0] = fullShadow;
                    colors[vi + 1] = fullShadow;
                    colors[vi + 2] = noShadow;
                    indices[ii + 0] = vi + 0;
                    indices[ii + 1] = vi + 1;
                    indices[ii + 2] = vi + 2;
                    VertexCount += 3;
                    IndexCount += 3;
                }
            }
        }

        // Reset merged edges so next frame defaults to static edges unless set again
        allEdgeCount = 0;

        BuildMesh();
    }

    private void BuildMesh()
    {
        ShadowMesh.Clear();
        if (VertexCount == 0) return;

        ShadowMesh.SetVertices(vertices, 0, VertexCount);
        ShadowMesh.SetColors(colors, 0, VertexCount);
        ShadowMesh.SetIndices(indices, 0, IndexCount, MeshTopology.Triangles, 0);
    }

    private static Vector2 RotateVector(Vector2 v, float angleRad)
    {
        float cos = Mathf.Cos(angleRad);
        float sin = Mathf.Sin(angleRad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter Shadow2DSystemTests`
Expected: All 10 tests PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Systems/Shadow2DSystem.cs Assets/UnityScience/Tests/EditMode/Shadow2DSystemTests.cs
git commit -m "feat(light2d): add Shadow2DSystem with backface extrusion and penumbra geometry"
```

---

### Task 4: EntityManager Extensions — Shadow Caster Fields

**Files:**
- Modify: `Assets/UnityScience/Core/EntityManager.cs`

- [ ] **Step 1: Add ShadowCasterFlags and ShadowShapeTypes arrays to EntityManager**

Add after the `AnimEnabled` field declaration (line 20):

```csharp
    // Light2D shadow caster
    public bool[] ShadowCasterFlags;
    public ShadowShapeType[] ShadowShapeTypes;
```

Add to the constructor after `AnimEnabled = new bool[capacity];` (around line 50):

```csharp
        ShadowCasterFlags = new bool[capacity];
        ShadowShapeTypes = new ShadowShapeType[capacity];
```

Add to the `Spawn()` method after `AnimEnabled[idx] = false;` (around line 77):

```csharp
        ShadowCasterFlags[idx] = false;
        ShadowShapeTypes[idx] = ShadowShapeType.FromCollider;
```

- [ ] **Step 2: Run existing EntityManager tests to verify no regression**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter EntityManagerTests`
Expected: All existing tests PASS.

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Core/EntityManager.cs
git commit -m "feat(light2d): add ShadowCasterFlags and ShadowShapeTypes to EntityManager"
```

---

### Task 5: Shadow2DAdapter — ECS Bridge + Tests

**Files:**
- Create: `Assets/UnityScience/Systems/Shadow2DAdapter.cs`
- Create: `Assets/UnityScience/Tests/EditMode/Shadow2DAdapterTests.cs`

- [ ] **Step 1: Write failing tests for Shadow2DAdapter**

```csharp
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
        // Add 1 static edge
        lightData.AddOccluderEdge(Vector2.zero, Vector2.right);

        // Add 1 AABB entity (4 edges)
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
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter Shadow2DAdapterTests`
Expected: FAIL — `Shadow2DAdapter` class not found.

- [ ] **Step 3: Implement Shadow2DAdapter**

```csharp
// Assets/UnityScience/Systems/Shadow2DAdapter.cs
using UnityEngine;

public class Shadow2DAdapter
{
    private readonly EntityManager em;
    private readonly Light2DData lightData;
    private readonly int circleSegments;

    // Merged edge buffer (static + ECS)
    private OccluderEdge[] mergedEdges;
    public int MergedEdgeCount { get; private set; }

    public Shadow2DAdapter(EntityManager em, Light2DData lightData, int maxEdgesPerOccluder)
    {
        this.em = em;
        this.lightData = lightData;
        this.circleSegments = Mathf.Min(maxEdgesPerOccluder, 12);

        // Worst case: all entities are circle shadow casters + all static edges
        int maxEntityEdges = em.Capacity * maxEdgesPerOccluder;
        int maxStaticEdges = lightData.StaticEdges.Length;
        mergedEdges = new OccluderEdge[maxEntityEdges + maxStaticEdges];
    }

    /// <summary>
    /// Sync ECS entity data into merged edge list. Call once per frame before Shadow2DSystem.Update().
    /// </summary>
    public void Sync()
    {
        MergedEdgeCount = 0;

        // Copy static edges first
        int staticCount = lightData.StaticEdgeCount;
        for (int i = 0; i < staticCount; i++)
        {
            mergedEdges[MergedEdgeCount++] = lightData.StaticEdges[i];
        }

        // Convert ECS entities with ShadowCasterFlags
        int activeCount;
        int[] activeIndices = em.GetActiveIndices(out activeCount);

        for (int ai = 0; ai < activeCount; ai++)
        {
            int idx = activeIndices[ai];
            if (!em.ShadowCasterFlags[idx]) continue;
            if (em.ShadowShapeTypes[idx] != ShadowShapeType.FromCollider) continue;

            Vector2 pos = em.Positions[idx];
            byte colliderType = em.ColliderTypes[idx];
            Vector2 size = em.ColliderSizes[idx];

            if (colliderType == 0) // Circle
            {
                float radius = size.x;
                AppendCircleEdges(pos, radius);
            }
            else // AABB
            {
                float hw = size.x;
                float hh = size.y;
                AppendRectEdges(pos, hw, hh);
            }
        }
    }

    public OccluderEdge[] GetMergedEdges()
    {
        return mergedEdges;
    }

    private void AppendCircleEdges(Vector2 center, float radius)
    {
        float angleStep = Mathf.PI * 2f / circleSegments;
        Vector2 prev = center + new Vector2(Mathf.Cos(0f) * radius, Mathf.Sin(0f) * radius);

        for (int i = 1; i <= circleSegments; i++)
        {
            float angle = i * angleStep;
            Vector2 curr = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = prev, End = curr };
            prev = curr;
        }
    }

    private void AppendRectEdges(Vector2 center, float halfW, float halfH)
    {
        Vector2 tl = center + new Vector2(-halfW, halfH);
        Vector2 tr = center + new Vector2(halfW, halfH);
        Vector2 br = center + new Vector2(halfW, -halfH);
        Vector2 bl = center + new Vector2(-halfW, -halfH);

        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = tl, End = tr };
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = tr, End = br };
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = br, End = bl };
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = bl, End = tl };
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter Shadow2DAdapterTests`
Expected: All 5 tests PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Systems/Shadow2DAdapter.cs Assets/UnityScience/Tests/EditMode/Shadow2DAdapterTests.cs
git commit -m "feat(light2d): add Shadow2DAdapter for ECS entity to edge conversion"
```

---

### Task 6: Shaders — Light2D Shader Library

**Files:**
- Create: `Assets/UnityScience/Shaders/Light2D/Light2DInput.hlsl`
- Create: `Assets/UnityScience/Shaders/Light2D/Light2D.shader`
- Create: `Assets/UnityScience/Shaders/Light2D/Light2DShadow.shader`
- Create: `Assets/UnityScience/Shaders/Light2D/Light2DComposite.shader`
- Create: `Assets/UnityScience/Shaders/Light2D/Light2DBlur.shader`

- [ ] **Step 1: Create Light2DInput.hlsl**

```hlsl
// Assets/UnityScience/Shaders/Light2D/Light2DInput.hlsl
#ifndef LIGHT2D_INPUT_INCLUDED
#define LIGHT2D_INPUT_INCLUDED

CBUFFER_START(Light2DParams)
    float2 _LightPos;
    float4 _LightColor;
    float  _LightRadius;
    float  _LightFalloff;
CBUFFER_END

float Light2DAttenuation(float2 worldPos)
{
    float dist = distance(worldPos, _LightPos);
    float atten = saturate(1.0 - dist / _LightRadius);
    return pow(atten, _LightFalloff);
}

#endif
```

- [ ] **Step 2: Create Light2D.shader (light area, additive)**

```hlsl
// Assets/UnityScience/Shaders/Light2D/Light2D.shader
Shader "UnityScience/Light2D"
{
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Light2DInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldPos : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(worldPos);
                output.worldPos = worldPos.xy;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float atten = Light2DAttenuation(input.worldPos);
                return half4(_LightColor.rgb * _LightColor.a * atten, 1.0);
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 3: Create Light2DShadow.shader (shadow geometry, reverse subtract)**

```hlsl
// Assets/UnityScience/Shaders/Light2D/Light2DShadow.shader
Shader "UnityScience/Light2DShadow"
{
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        BlendOp RevSub
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Light2DInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldPos : TEXCOORD0;
                float shadowAlpha : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(worldPos);
                output.worldPos = worldPos.xy;
                output.shadowAlpha = input.color.a;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float atten = Light2DAttenuation(input.worldPos);
                float val = _LightColor.a * atten * input.shadowAlpha;
                return half4(_LightColor.rgb * val, 1.0);
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 4: Create Light2DComposite.shader (multiply blend)**

```hlsl
// Assets/UnityScience/Shaders/Light2D/Light2DComposite.shader
Shader "UnityScience/Light2DComposite"
{
    Properties
    {
        _LightRT ("Light RT", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend DstColor Zero
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_LightRT);
            SAMPLER(sampler_LightRT);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 light = SAMPLE_TEXTURE2D(_LightRT, sampler_LightRT, input.uv);
                return half4(light.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 5: Create Light2DBlur.shader (Kawase blur)**

```hlsl
// Assets/UnityScience/Shaders/Light2D/Light2DBlur.shader
Shader "UnityScience/Light2DBlur"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BlurOffset ("Blur Offset", Float) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _BlurOffset;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 offset = _BlurOffset * _MainTex_TexelSize.xy;
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2( offset.x,  offset.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(-offset.x,  offset.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2( offset.x, -offset.y));
                c += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(-offset.x, -offset.y));
                return c * 0.2;
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Shaders/Light2D/
git commit -m "feat(light2d): add Light2D shader library (light, shadow, composite, blur)"
```

---

### Task 7: Light2DRenderer — RT Management and Rendering Pipeline

**Files:**
- Create: `Assets/UnityScience/Systems/Light2DRenderer.cs`

- [ ] **Step 1: Implement Light2DRenderer**

```csharp
// Assets/UnityScience/Systems/Light2DRenderer.cs
using UnityEngine;

public class Light2DRenderer
{
    private readonly Light2DData data;
    private readonly Shadow2DSystem shadowSystem;
    private readonly Light2DConfig config;

    private RenderTexture lightRT;
    private RenderTexture blurTempRT;
    private Material lightMaterial;
    private Material shadowMaterial;
    private Material compositeMaterial;
    private Material blurMaterial;
    private Mesh quadMesh;

    private static readonly int LightPosId = Shader.PropertyToID("_LightPos");
    private static readonly int LightColorId = Shader.PropertyToID("_LightColor");
    private static readonly int LightRadiusId = Shader.PropertyToID("_LightRadius");
    private static readonly int LightFalloffId = Shader.PropertyToID("_LightFalloff");
    private static readonly int LightRTId = Shader.PropertyToID("_LightRT");
    private static readonly int BlurOffsetId = Shader.PropertyToID("_BlurOffset");

    private int cachedWidth;
    private int cachedHeight;

    public RenderTexture LightRenderTexture => lightRT;

    public Light2DRenderer(Light2DData data, Shadow2DSystem shadowSystem, Light2DConfig config,
        Material lightMat, Material shadowMat, Material compositeMat, Material blurMat)
    {
        this.data = data;
        this.shadowSystem = shadowSystem;
        this.config = config;
        this.lightMaterial = lightMat;
        this.shadowMaterial = shadowMat;
        this.compositeMaterial = compositeMat;
        this.blurMaterial = blurMat;

        quadMesh = CreateFullscreenQuad();
        EnsureRT();
    }

    public void Render(Camera camera)
    {
        EnsureRT();

        // Step 1: Clear to ambient color
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = lightRT;
        GL.Clear(true, true, config.ambientColor);

        // Step 2: For each active light, draw light + shadow
        int lightCap = data.LightPositions.Length;
        Matrix4x4 identity = Matrix4x4.identity;

        for (int li = 0; li < lightCap; li++)
        {
            if (!data.LightActive[li]) continue;

            Vector2 pos = data.LightPositions[li];
            Color color = data.LightColors[li];
            float radius = data.LightRadii[li];
            float intensity = data.LightIntensities[li];
            float falloff = data.LightFalloffs[li];

            // Set shared light params
            Color premultiplied = new Color(color.r, color.g, color.b, intensity);

            // Draw light quad
            lightMaterial.SetVector(LightPosId, new Vector4(pos.x, pos.y, 0, 0));
            lightMaterial.SetColor(LightColorId, premultiplied);
            lightMaterial.SetFloat(LightRadiusId, radius);
            lightMaterial.SetFloat(LightFalloffId, falloff);

            Matrix4x4 lightMatrix = Matrix4x4.TRS(
                new Vector3(pos.x, pos.y, 0f),
                Quaternion.identity,
                new Vector3(radius * 2f, radius * 2f, 1f)
            );
            lightMaterial.SetPass(0);
            Graphics.DrawMeshNow(quadMesh, lightMatrix);

            // Draw shadow mesh
            if (shadowSystem.VertexCount > 0)
            {
                shadowMaterial.SetVector(LightPosId, new Vector4(pos.x, pos.y, 0, 0));
                shadowMaterial.SetColor(LightColorId, premultiplied);
                shadowMaterial.SetFloat(LightRadiusId, radius);
                shadowMaterial.SetFloat(LightFalloffId, falloff);
                shadowMaterial.SetPass(0);
                Graphics.DrawMeshNow(shadowSystem.ShadowMesh, identity);
            }
        }

        // Step 3: Optional blur
        if (config.blurQuality != BlurQuality.None)
        {
            int passes = (int)config.blurQuality;
            blurMaterial.SetFloat(BlurOffsetId, config.blurOffset);

            for (int i = 0; i < passes; i++)
            {
                Graphics.Blit(lightRT, blurTempRT, blurMaterial);
                Graphics.Blit(blurTempRT, lightRT);
            }
        }

        // Step 4: Composite onto screen
        RenderTexture.active = prev;
        compositeMaterial.SetTexture(LightRTId, lightRT);

        // Set up GL for screen-space rendering
        GL.PushMatrix();
        GL.LoadOrtho();
        compositeMaterial.SetPass(0);
        // Draw fullscreen quad in normalized coords
        GL.Begin(GL.QUADS);
        GL.TexCoord2(0, 0); GL.Vertex3(0, 0, 0);
        GL.TexCoord2(1, 0); GL.Vertex3(1, 0, 0);
        GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0);
        GL.TexCoord2(0, 1); GL.Vertex3(0, 1, 0);
        GL.End();
        GL.PopMatrix();
    }

    public void Dispose()
    {
        if (lightRT != null)
        {
            lightRT.Release();
            Object.Destroy(lightRT);
        }
        if (blurTempRT != null)
        {
            blurTempRT.Release();
            Object.Destroy(blurTempRT);
        }
        if (quadMesh != null)
            Object.Destroy(quadMesh);
    }

    private void EnsureRT()
    {
        int scale = (int)config.downscale;
        int w = Screen.width / scale;
        int h = Screen.height / scale;
        if (w < 1) w = 1;
        if (h < 1) h = 1;

        if (lightRT != null && cachedWidth == w && cachedHeight == h)
            return;

        if (lightRT != null) lightRT.Release();
        if (blurTempRT != null) blurTempRT.Release();

        lightRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        lightRT.filterMode = FilterMode.Bilinear;
        blurTempRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        blurTempRT.filterMode = FilterMode.Bilinear;
        cachedWidth = w;
        cachedHeight = h;
    }

    private static Mesh CreateFullscreenQuad()
    {
        var mesh = new Mesh();
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0, 0),
            new Vector2(1, 0),
            new Vector2(1, 1),
            new Vector2(0, 1)
        };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        return mesh;
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Systems/Light2DRenderer.cs
git commit -m "feat(light2d): add Light2DRenderer with RT accumulation and composite"
```

---

### Task 8: Light2DManager — Entry Point MonoBehaviour

**Files:**
- Create: `Assets/UnityScience/Systems/Light2DManager.cs`

- [ ] **Step 1: Implement Light2DManager**

```csharp
// Assets/UnityScience/Systems/Light2DManager.cs
using UnityEngine;

public class Light2DManager : MonoBehaviour
{
    [Header("配置")]
    public Light2DConfig config;

    [Header("材质（自动查找 shader 创建，或手动指定）")]
    public Material lightMaterial;
    public Material shadowMaterial;
    public Material compositeMaterial;
    public Material blurMaterial;

    private Light2DData data;
    private Shadow2DSystem shadowSystem;
    private Shadow2DAdapter adapter;
    private Light2DRenderer renderer;

    private EntityManager attachedEM;
    private Camera mainCamera;

    public Light2DData Data => data;

    private void Awake()
    {
        data = new Light2DData(config.maxLights, config.maxOccluders);
        shadowSystem = new Shadow2DSystem(data, config.shadowLength, config.maxEdgesPerOccluder);

        EnsureMaterials();
        mainCamera = Camera.main;
        renderer = new Light2DRenderer(data, shadowSystem, config,
            lightMaterial, shadowMaterial, compositeMaterial, blurMaterial);
    }

    private void OnDestroy()
    {
        renderer?.Dispose();
    }

    // --- Light API ---

    public int AddLight(Vector2 pos, Color color, float radius, float intensity, float falloff, float softness)
    {
        return data.AddLight(pos, color, radius, intensity, falloff, softness);
    }

    public void RemoveLight(int lightId)
    {
        data.RemoveLight(lightId);
    }

    public void SetLightPosition(int lightId, Vector2 pos)
    {
        data.LightPositions[lightId] = pos;
    }

    public void SetLightColor(int lightId, Color color)
    {
        data.LightColors[lightId] = color;
    }

    public void SetLightEnabled(int lightId, bool enabled)
    {
        if (enabled && !data.LightActive[lightId])
        {
            data.LightActive[lightId] = true;
        }
        else if (!enabled && data.LightActive[lightId])
        {
            data.LightActive[lightId] = false;
        }
    }

    // --- Occluder API ---

    public int AddOccluderEdge(Vector2 start, Vector2 end)
    {
        return data.AddOccluderEdge(start, end);
    }

    public int AddOccluderRect(Vector2 center, Vector2 size)
    {
        return data.AddOccluderRect(center, size);
    }

    public void RemoveOccluder(int occluderId)
    {
        data.RemoveOccluder(occluderId);
    }

    // --- ECS Integration ---

    public void AttachToEntitySystem(EntityManager em)
    {
        attachedEM = em;
        adapter = new Shadow2DAdapter(em, data, config.maxEdgesPerOccluder);
    }

    public void DetachFromEntitySystem()
    {
        attachedEM = null;
        adapter = null;
    }

    // --- Update ---

    public void UpdateAndRender()
    {
        // Sync ECS data if attached
        if (adapter != null)
        {
            adapter.Sync();
            shadowSystem.SetMergedEdges(adapter.GetMergedEdges(), adapter.MergedEdgeCount);
        }

        // Generate shadow geometry
        shadowSystem.Update();

        // Render light RT and composite
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null)
            renderer.Render(mainCamera);
    }

    private void EnsureMaterials()
    {
        if (lightMaterial == null)
            lightMaterial = new Material(Shader.Find("UnityScience/Light2D"));
        if (shadowMaterial == null)
            shadowMaterial = new Material(Shader.Find("UnityScience/Light2DShadow"));
        if (compositeMaterial == null)
            compositeMaterial = new Material(Shader.Find("UnityScience/Light2DComposite"));
        if (blurMaterial == null)
            blurMaterial = new Material(Shader.Find("UnityScience/Light2DBlur"));
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Systems/Light2DManager.cs
git commit -m "feat(light2d): add Light2DManager entry point with public API"
```

---

### Task 9: GameManager Integration

**Files:**
- Modify: `Assets/UnityScience/GameManager.cs`

- [ ] **Step 1: Add Light2DManager integration to GameManager**

Add field after `public RenderConfig renderConfig;` (line 9):

```csharp
    [Header("光影（可选）")]
    public Light2DManager light2DManager;
```

Add to end of `Update()` method, after `spriteInstanceManager.Render();` (line 46):

```csharp
        // 4. 光影渲染（可选）
        if (light2DManager != null)
            light2DManager.UpdateAndRender();
```

Add accessor after `public CollisionSystem CollisionSystem => collisionSystem;` (line 25):

```csharp
    public Light2DManager Light2DManager => light2DManager;
```

- [ ] **Step 2: Run all existing tests to verify no regression**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testResults results.xml`
Expected: All tests PASS.

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/GameManager.cs
git commit -m "feat(light2d): integrate Light2DManager into GameManager update loop"
```

---

### Task 10: Update CLAUDE.md

**Files:**
- Modify: `CLAUDE.md`

- [ ] **Step 1: Add Light2D system documentation to CLAUDE.md**

Add a new section after the `### Key Design Decisions` section:

```markdown
### Light2D Shadow System (Assets/UnityScience/Systems/ + Shaders/Light2D/)

- **Light2DManager** — Entry point MonoBehaviour. Public API for adding/removing point lights and occluders (edges, rects). Optional ECS attachment via `AttachToEntitySystem()`.
- **Light2DData** — SoA arrays for lights and occluders with free-stack ID management.
- **Shadow2DSystem** — CPU shadow geometry generation. Backface-tests occluder edges per light, extrudes shadow trapezoids, optional penumbra triangles for soft shadows. Pre-allocated zero-GC buffers.
- **Shadow2DAdapter** — Reads EntityManager SoA arrays (ShadowCasterFlags, ColliderTypes, ColliderSizes) and converts to OccluderEdge list, merged with static edges.
- **Light2DRenderer** — Manages Light RenderTexture. Per-light: additive light quad + reverse-subtract shadow mesh. Optional Kawase blur. Final multiply composite onto scene.
- **Light2DConfig** — ScriptableObject (`UnityScience/Light2DConfig`). Ambient color, max lights/occluders, shadow length, RT downscale, blur quality.
- **Shaders** — `Light2DInput.hlsl` (shared attenuation), `Light2D.shader` (additive light), `Light2DShadow.shader` (reverse subtract shadow), `Light2DComposite.shader` (multiply composite), `Light2DBlur.shader` (Kawase blur). All WebGL compatible, no Compute/MRT.
```

Also add to the Update Pipeline section:

```markdown
Light2DManager.UpdateAndRender()  — optional, after SpriteInstanceManager.Render()
  1. Shadow2DAdapter.Sync()        — convert ECS entities to edges
  2. Shadow2DSystem.Update()       — generate shadow geometry
  3. Light2DRenderer.Render()      — light RT accumulation + composite
```

- [ ] **Step 2: Commit**

```bash
git add CLAUDE.md
git commit -m "docs: add Light2D shadow system to CLAUDE.md"
```
