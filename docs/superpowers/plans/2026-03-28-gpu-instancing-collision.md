# GPU Instancing + 空间网格碰撞系统 实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 实现一个面向 WebGL 2.0 的高性能 2D 游戏框架，支持万级精灵 GPU Instancing 渲染和基于空间网格的碰撞检测。

**Architecture:** 纯数据数组 SoA 架构，无 GameObject 实体。EntityManager 持有所有数据，各 System 按固定顺序读写数据数组。渲染通过 Graphics.DrawMeshInstanced 批量提交，碰撞通过 Uniform Grid + 碰撞层矩阵 + 时间分片实现。

**Tech Stack:** Unity 2022.3 LTS, URP 14, C#, HLSL, Unity Test Framework

---

## 文件结构

```
Assets/
├── Scripts/
│   ├── Core/
│   │   ├── EntityManager.cs          — 数据容器 + 对象池
│   │   ├── CollisionConfig.cs        — 碰撞配置 ScriptableObject
│   │   ├── RenderConfig.cs           — 渲染配置 ScriptableObject
│   │   └── EntityConfig.cs           — 实体容量配置 ScriptableObject
│   ├── Systems/
│   │   ├── MovementSystem.cs         — 位置更新系统
│   │   ├── UniformGrid.cs            — 空间网格数据结构
│   │   ├── CollisionSystem.cs        — 碰撞检测系统（宽阶段+窄阶段+事件）
│   │   └── SpriteInstanceManager.cs  — GPU Instancing 渲染系统
│   └── GameManager.cs                — 主循环入口
├── Shaders/
│   └── SpriteInstancing.shader       — Instancing 精灵着色器
└── Tests/
    └── EditMode/
        ├── EditMode.asmdef
        ├── EntityManagerTests.cs
        ├── UniformGridTests.cs
        ├── CollisionSystemTests.cs
        └── MovementSystemTests.cs
```

---

### Task 1: EntityConfig 配置

**Files:**
- Create: `Assets/Scripts/Core/EntityConfig.cs`

- [ ] **Step 1: 创建 EntityConfig ScriptableObject**

```csharp
// Assets/Scripts/Core/EntityConfig.cs
using UnityEngine;

[CreateAssetMenu(fileName = "EntityConfig", menuName = "UnityScience/EntityConfig")]
public class EntityConfig : ScriptableObject
{
    [Header("预分配容量")]
    [Tooltip("实体数组总容量，启动时一次性分配")]
    public int maxEntityCount = 20000;

    [Header("碰撞事件")]
    [Tooltip("每帧最大碰撞事件数")]
    public int maxCollisionEvents = 10000;
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Scripts/Core/EntityConfig.cs
git commit -m "feat: add EntityConfig ScriptableObject"
```

---

### Task 2: EntityManager 数据容器与对象池

**Files:**
- Create: `Assets/Scripts/Core/EntityManager.cs`
- Create: `Assets/Tests/EditMode/EditMode.asmdef`
- Create: `Assets/Tests/EditMode/EntityManagerTests.cs`

- [ ] **Step 1: 创建 EditMode 测试程序集**

```json
// Assets/Tests/EditMode/EditMode.asmdef
{
    "name": "EditModeTests",
    "rootNamespace": "",
    "references": [],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: 编写 EntityManager 失败测试**

```csharp
// Assets/Tests/EditMode/EntityManagerTests.cs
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
```

- [ ] **Step 3: 运行测试确认失败**

Run: `Unity EditMode tests`
Expected: FAIL — `EntityManager` 类不存在

- [ ] **Step 4: 实现 EntityManager**

```csharp
// Assets/Scripts/Core/EntityManager.cs
using UnityEngine;

public class EntityManager
{
    // SoA 数据数组
    public Vector2[] Positions;
    public Vector2[] Velocities;
    public float[] Rotations;
    public Vector2[] Scales;
    public byte[] ColliderTypes;    // 0=Circle, 1=AABB
    public Vector2[] ColliderSizes; // Circle: x=radius, AABB: x=halfW, y=halfH
    public byte[] LayerMasks;
    public ushort[] SpriteIds;
    public Color32[] Colors;
    public bool[] AliveFlags;
    public ushort[] Tags;

    // 对象池
    public int Capacity { get; private set; }
    public int ActiveCount { get; private set; }

    private int[] freeStack;
    private int freeTop;

    // 紧凑活跃索引
    private int[] activeIndices;
    private int activeIndicesCount;

    public EntityManager(int capacity, int maxEvents)
    {
        Capacity = capacity;
        Positions = new Vector2[capacity];
        Velocities = new Vector2[capacity];
        Rotations = new float[capacity];
        Scales = new Vector2[capacity];
        ColliderTypes = new byte[capacity];
        ColliderSizes = new Vector2[capacity];
        LayerMasks = new byte[capacity];
        SpriteIds = new ushort[capacity];
        Colors = new Color32[capacity];
        AliveFlags = new bool[capacity];
        Tags = new ushort[capacity];

        freeStack = new int[capacity];
        freeTop = capacity;
        for (int i = capacity - 1; i >= 0; i--)
        {
            freeStack[capacity - 1 - i] = i;
        }

        activeIndices = new int[capacity];
        activeIndicesCount = 0;
        ActiveCount = 0;
    }

    public int Spawn()
    {
        if (freeTop == 0) return -1;
        freeTop--;
        int idx = freeStack[freeTop];
        AliveFlags[idx] = true;
        Positions[idx] = Vector2.zero;
        Velocities[idx] = Vector2.zero;
        Rotations[idx] = 0f;
        Scales[idx] = Vector2.one;
        Colors[idx] = new Color32(255, 255, 255, 255);
        ActiveCount++;
        return idx;
    }

    public void Despawn(int index)
    {
        if (!AliveFlags[index]) return;
        AliveFlags[index] = false;
        freeStack[freeTop] = index;
        freeTop++;
        ActiveCount--;
    }

    public void RebuildActiveIndices()
    {
        activeIndicesCount = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (AliveFlags[i])
            {
                activeIndices[activeIndicesCount] = i;
                activeIndicesCount++;
            }
        }
    }

    public int[] GetActiveIndices(out int count)
    {
        count = activeIndicesCount;
        return activeIndices;
    }
}
```

- [ ] **Step 5: 运行测试确认通过**

Run: `Unity EditMode tests`
Expected: 全部 6 个测试 PASS

- [ ] **Step 6: 提交**

```bash
git add Assets/Scripts/Core/EntityManager.cs Assets/Scripts/Core/EntityConfig.cs Assets/Tests/EditMode/
git commit -m "feat: add EntityManager with SoA data arrays and object pool"
```

---

### Task 3: CollisionConfig 碰撞配置

**Files:**
- Create: `Assets/Scripts/Core/CollisionConfig.cs`

- [ ] **Step 1: 实现 CollisionConfig**

```csharp
// Assets/Scripts/Core/CollisionConfig.cs
using System;
using UnityEngine;

[CreateAssetMenu(fileName = "CollisionConfig", menuName = "UnityScience/CollisionConfig")]
public class CollisionConfig : ScriptableObject
{
    public const int MAX_LAYERS = 8;

    [Header("空间网格")]
    [Tooltip("网格单元格大小，必须 >= 2 * maxColliderRadius")]
    public float gridCellSize = 2f;

    [Tooltip("所有碰撞体的最大覆盖半径（圆形=半径，AABB=max(halfW,halfH)），用于运行时断言校验")]
    public float maxColliderRadius = 0.5f;

    [Header("碰撞层矩阵")]
    [Tooltip("8x8 碰撞层矩阵，展开为一维数组，layerMatrix[a * MAX_LAYERS + b] = true 表示层 a 和层 b 之间检测碰撞")]
    public bool[] layerMatrix = new bool[MAX_LAYERS * MAX_LAYERS];

    [Header("时间分片")]
    [Tooltip("层对检测频率，timeSliceIntervals[a * MAX_LAYERS + b] = N 表示每 N 帧检测一次，0 或 1 表示每帧")]
    public int[] timeSliceIntervals = new int[MAX_LAYERS * MAX_LAYERS];

    public bool ShouldCollide(int layerA, int layerB)
    {
        return layerMatrix[layerA * MAX_LAYERS + layerB];
    }

    public int GetTimeSlice(int layerA, int layerB)
    {
        int val = timeSliceIntervals[layerA * MAX_LAYERS + layerB];
        return val <= 1 ? 1 : val;
    }

    public bool ShouldCheckThisFrame(int layerA, int layerB, int frameCount)
    {
        if (!ShouldCollide(layerA, layerB)) return false;
        int interval = GetTimeSlice(layerA, layerB);
        return (frameCount % interval) == 0;
    }

    /// <summary>
    /// 便捷方法：设置两个层之间的碰撞关系（对称设置）
    /// </summary>
    public void SetLayerCollision(int layerA, int layerB, bool collide, int timeSlice = 1)
    {
        layerMatrix[layerA * MAX_LAYERS + layerB] = collide;
        layerMatrix[layerB * MAX_LAYERS + layerA] = collide;
        timeSliceIntervals[layerA * MAX_LAYERS + layerB] = timeSlice;
        timeSliceIntervals[layerB * MAX_LAYERS + layerA] = timeSlice;
    }
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Scripts/Core/CollisionConfig.cs
git commit -m "feat: add CollisionConfig with layer matrix and time slicing"
```

---

### Task 4: UniformGrid 空间网格

**Files:**
- Create: `Assets/Scripts/Systems/UniformGrid.cs`
- Create: `Assets/Tests/EditMode/UniformGridTests.cs`

- [ ] **Step 1: 编写 UniformGrid 失败测试**

```csharp
// Assets/Tests/EditMode/UniformGridTests.cs
using NUnit.Framework;
using UnityEngine;

public class UniformGridTests
{
    private UniformGrid grid;

    [SetUp]
    public void SetUp()
    {
        // 世界范围 -50~50, 格子大小 10, 则 10x10=100 个格子
        grid = new UniformGrid(100f, 100f, 10f, 500);
    }

    [Test]
    public void Clear_ResetsAllCells()
    {
        grid.Insert(0, new Vector2(5f, 5f));
        grid.Clear();
        int[] result = grid.Query(0f, 0f, 10f, 10f, out int count);
        Assert.AreEqual(0, count);
    }

    [Test]
    public void Insert_And_Query_FindsObject()
    {
        grid.Clear();
        grid.Insert(42, new Vector2(5f, 5f));
        int[] result = grid.Query(0f, 0f, 10f, 10f, out int count);
        Assert.AreEqual(1, count);
        Assert.AreEqual(42, result[0]);
    }

    [Test]
    public void Query_DoesNotFindObjectOutsideRange()
    {
        grid.Clear();
        grid.Insert(42, new Vector2(5f, 5f));
        int[] result = grid.Query(-50f, -50f, -40f, -40f, out int count);
        Assert.AreEqual(0, count);
    }

    [Test]
    public void GetCellEntities_ReturnsCorrectEntities()
    {
        grid.Clear();
        grid.Insert(1, new Vector2(5f, 5f));
        grid.Insert(2, new Vector2(6f, 6f));  // 同一个格子
        grid.Insert(3, new Vector2(15f, 15f)); // 不同格子

        int cellX = grid.WorldToCellX(5f);
        int cellY = grid.WorldToCellY(5f);
        int[] entities = grid.GetCellEntities(cellX, cellY, out int count);
        Assert.AreEqual(2, count);
    }

    [Test]
    public void Insert_ClampsToGridBounds()
    {
        grid.Clear();
        // 超出世界范围的对象应该被 clamp 到边界格子
        grid.Insert(99, new Vector2(999f, 999f));
        Assert.AreEqual(1, grid.TotalInserted);
    }
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `Unity EditMode tests`
Expected: FAIL — `UniformGrid` 类不存在

- [ ] **Step 3: 实现 UniformGrid**

```csharp
// Assets/Scripts/Systems/UniformGrid.cs
using UnityEngine;

public class UniformGrid
{
    private readonly float cellSize;
    private readonly int cellCountX;
    private readonly int cellCountY;
    private readonly float worldMinX;
    private readonly float worldMinY;
    private readonly float worldMaxX;
    private readonly float worldMaxY;

    // 每个格子的实体列表：cells[cellIndex] 的实体存储在 cellEntities 中
    // cellStart[cellIndex] = 该格子在 cellEntities 中的起始索引
    // cellCount[cellIndex] = 该格子当前实体数量
    private readonly int[] cellEntityCounts;
    private readonly int[][] cellEntities;
    private readonly int maxEntitiesPerCell;

    public int TotalInserted { get; private set; }

    // 查询结果缓冲区（预分配）
    private readonly int[] queryResult;

    public UniformGrid(float worldWidth, float worldHeight, float cellSize, int maxTotalEntities)
    {
        this.cellSize = cellSize;
        this.cellCountX = Mathf.CeilToInt(worldWidth / cellSize);
        this.cellCountY = Mathf.CeilToInt(worldHeight / cellSize);
        this.worldMinX = -worldWidth / 2f;
        this.worldMinY = -worldHeight / 2f;
        this.worldMaxX = worldWidth / 2f;
        this.worldMaxY = worldHeight / 2f;

        int totalCells = cellCountX * cellCountY;
        maxEntitiesPerCell = Mathf.Max(32, maxTotalEntities / totalCells * 4);

        cellEntityCounts = new int[totalCells];
        cellEntities = new int[totalCells][];
        for (int i = 0; i < totalCells; i++)
        {
            cellEntities[i] = new int[maxEntitiesPerCell];
        }

        queryResult = new int[maxTotalEntities];
        TotalInserted = 0;
    }

    public void Clear()
    {
        for (int i = 0; i < cellEntityCounts.Length; i++)
        {
            cellEntityCounts[i] = 0;
        }
        TotalInserted = 0;
    }

    public int WorldToCellX(float worldX)
    {
        int cx = (int)((worldX - worldMinX) / cellSize);
        return Mathf.Clamp(cx, 0, cellCountX - 1);
    }

    public int WorldToCellY(float worldY)
    {
        int cy = (int)((worldY - worldMinY) / cellSize);
        return Mathf.Clamp(cy, 0, cellCountY - 1);
    }

    public void Insert(int entityIndex, Vector2 position)
    {
        int cx = WorldToCellX(position.x);
        int cy = WorldToCellY(position.y);
        int cellIdx = cy * cellCountX + cx;

        int count = cellEntityCounts[cellIdx];
        if (count < maxEntitiesPerCell)
        {
            cellEntities[cellIdx][count] = entityIndex;
            cellEntityCounts[cellIdx] = count + 1;
            TotalInserted++;
        }
    }

    public int[] GetCellEntities(int cellX, int cellY, out int count)
    {
        int cellIdx = cellY * cellCountX + cellX;
        count = cellEntityCounts[cellIdx];
        return cellEntities[cellIdx];
    }

    /// <summary>
    /// 查询指定 AABB 范围内的所有实体索引
    /// </summary>
    public int[] Query(float minX, float minY, float maxX, float maxY, out int count)
    {
        int cxMin = WorldToCellX(minX);
        int cyMin = WorldToCellY(minY);
        int cxMax = WorldToCellX(maxX);
        int cyMax = WorldToCellY(maxY);

        count = 0;
        for (int cy = cyMin; cy <= cyMax; cy++)
        {
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                int cellIdx = cy * cellCountX + cx;
                int cellCount = cellEntityCounts[cellIdx];
                int[] entities = cellEntities[cellIdx];
                for (int i = 0; i < cellCount; i++)
                {
                    queryResult[count] = entities[i];
                    count++;
                }
            }
        }
        return queryResult;
    }

    public int CellCountX => cellCountX;
    public int CellCountY => cellCountY;
}
```

- [ ] **Step 4: 运行测试确认通过**

Run: `Unity EditMode tests — UniformGridTests`
Expected: 全部 5 个测试 PASS

- [ ] **Step 5: 提交**

```bash
git add Assets/Scripts/Systems/UniformGrid.cs Assets/Tests/EditMode/UniformGridTests.cs
git commit -m "feat: add UniformGrid spatial partitioning"
```

---

### Task 5: CollisionSystem 碰撞检测系统

**Files:**
- Create: `Assets/Scripts/Systems/CollisionSystem.cs`
- Create: `Assets/Tests/EditMode/CollisionSystemTests.cs`

- [ ] **Step 1: 编写 CollisionSystem 失败测试**

```csharp
// Assets/Tests/EditMode/CollisionSystemTests.cs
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
```

- [ ] **Step 2: 运行测试确认失败**

Run: `Unity EditMode tests — CollisionSystemTests`
Expected: FAIL — `CollisionSystem` 类不存在

- [ ] **Step 3: 实现 CollisionSystem**

```csharp
// Assets/Scripts/Systems/CollisionSystem.cs
using UnityEngine;

public struct CollisionEvent
{
    public int entityA;
    public int entityB;
    public byte type; // 0=Enter, 1=Stay, 2=Exit
}

public class CollisionSystem
{
    private readonly EntityManager em;
    private readonly CollisionConfig config;
    private readonly UniformGrid grid;

    // 碰撞事件输出
    private readonly CollisionEvent[] events;
    private int eventCount;

    // 碰撞对缓存（上一帧）—— 固定大小哈希表
    private readonly ulong[] pairKeys;
    private readonly bool[] pairActive;
    private readonly int pairCapacity;

    // 当前帧碰撞对
    private readonly ulong[] currentPairKeys;
    private readonly bool[] currentPairActive;

    // 溢出计数（用于诊断）
    private int pairOverflowCount;

    public CollisionSystem(EntityManager em, CollisionConfig config, float worldWidth, float worldHeight, int maxEvents = 10000)
    {
        this.em = em;
        this.config = config;
        this.grid = new UniformGrid(worldWidth, worldHeight, config.gridCellSize, em.Capacity);

        // 断言：gridCellSize 必须 >= 2 * 最大碰撞体半径，否则宽阶段会漏检
        Debug.Assert(config.gridCellSize >= 2f * config.maxColliderRadius,
            $"[CollisionSystem] gridCellSize ({config.gridCellSize}) must be >= 2x maxColliderRadius ({config.maxColliderRadius}).");

        events = new CollisionEvent[maxEvents];
        eventCount = 0;

        // 哈希表容量为实体容量的 2 倍，减少冲突
        pairCapacity = em.Capacity * 2;
        pairKeys = new ulong[pairCapacity];
        pairActive = new bool[pairCapacity];
        currentPairKeys = new ulong[pairCapacity];
        currentPairActive = new bool[pairCapacity];
    }

    public void Update(int frameCount)
    {
        eventCount = 0;
        pairOverflowCount = 0;

        // 清空当前帧碰撞对
        System.Array.Clear(currentPairActive, 0, pairCapacity);

        // 重建网格
        grid.Clear();
        for (int i = 0; i < em.Capacity; i++)
        {
            if (!em.AliveFlags[i]) continue;
            grid.Insert(i, em.Positions[i]);
        }

        // 宽阶段 + 窄阶段
        for (int cy = 0; cy < grid.CellCountY; cy++)
        {
            for (int cx = 0; cx < grid.CellCountX; cx++)
            {
                int[] cellA = grid.GetCellEntities(cx, cy, out int countA);
                if (countA == 0) continue;

                // 检查本格子内的碰撞对
                CheckCellPairs(cellA, countA, cellA, countA, true, frameCount);

                // 检查与相邻格子（只检查右、下、右下、左下，避免重复）
                if (cx + 1 < grid.CellCountX)
                {
                    int[] cellB = grid.GetCellEntities(cx + 1, cy, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
                if (cy + 1 < grid.CellCountY)
                {
                    int[] cellB = grid.GetCellEntities(cx, cy + 1, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
                if (cx + 1 < grid.CellCountX && cy + 1 < grid.CellCountY)
                {
                    int[] cellB = grid.GetCellEntities(cx + 1, cy + 1, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
                if (cx - 1 >= 0 && cy + 1 < grid.CellCountY)
                {
                    int[] cellB = grid.GetCellEntities(cx - 1, cy + 1, out int countB);
                    if (countB > 0) CheckCellPairs(cellA, countA, cellB, countB, false, frameCount);
                }
            }
        }

        // 生成 Exit 事件：上一帧存在但当前帧不存在的碰撞对
        // 注意：必须通过 key 查找而非槽位比较，因为开放地址哈希表的槽位跨帧不稳定
        // 当哈希表溢出时，currentPairActive 不完整，跳过 Exit 扫描避免误发事件
        if (pairOverflowCount == 0)
        {
            for (int i = 0; i < pairCapacity; i++)
            {
                if (!pairActive[i]) continue;
                ulong key = pairKeys[i];
                if (FindInTable(currentPairKeys, currentPairActive, key)) continue;
                // 上帧碰撞，本帧未碰撞 → Exit
                int ea = (int)(key >> 32);
                int eb = (int)(key & 0xFFFFFFFF);
                if (em.AliveFlags[ea] && em.AliveFlags[eb])
                {
                    AddEvent(ea, eb, 2); // Exit
                }
            }
        }

        if (pairOverflowCount > 0)
        {
            // 溢出时保留上一帧缓存不变，避免不完整快照导致下帧误发 Exit/Enter
            Debug.LogWarning($"[CollisionSystem] Pair hash table overflow: {pairOverflowCount} pairs dropped. Consider increasing entity capacity or reducing active collisions.");
        }
        else
        {
            // 仅在非溢出帧更新碰撞对缓存
            System.Array.Copy(currentPairKeys, pairKeys, pairCapacity);
            System.Array.Copy(currentPairActive, pairActive, pairCapacity);
        }
    }

    private void CheckCellPairs(int[] cellA, int countA, int[] cellB, int countB, bool sameCell, int frameCount)
    {
        for (int i = 0; i < countA; i++)
        {
            int ea = cellA[i];
            int startJ = sameCell ? i + 1 : 0;
            for (int j = startJ; j < countB; j++)
            {
                int eb = cellB[j];
                if (ea == eb) continue;

                int layerA = em.LayerMasks[ea];
                int layerB = em.LayerMasks[eb];

                // 碰撞层矩阵过滤
                if (!config.ShouldCheckThisFrame(layerA, layerB, frameCount)) continue;

                // 窄阶段检测
                if (!NarrowPhase(ea, eb)) continue;

                // 碰撞发生
                ulong key = MakePairKey(ea, eb);
                int slot = FindOrInsertSlot(currentPairKeys, currentPairActive, key);
                if (slot < 0)
                {
                    pairOverflowCount++;
                    continue; // 哈希表已满，跳过（不记录事件，也不影响 Exit 扫描）
                }
                currentPairActive[slot] = true;
                currentPairKeys[slot] = key;

                // 判断 Enter 或 Stay
                // 溢出帧中 pairKeys 是冻结的旧快照，Enter/Stay 分类不可靠，统一报告 Enter
                bool wasColliding = (pairOverflowCount == 0) && FindInTable(pairKeys, pairActive, key);
                AddEvent(ea, eb, wasColliding ? (byte)1 : (byte)0);
            }
        }
    }

    private bool NarrowPhase(int a, int b)
    {
        byte typeA = em.ColliderTypes[a];
        byte typeB = em.ColliderTypes[b];
        Vector2 posA = em.Positions[a];
        Vector2 posB = em.Positions[b];
        Vector2 sizeA = em.ColliderSizes[a];
        Vector2 sizeB = em.ColliderSizes[b];

        if (typeA == 0 && typeB == 0) return CircleVsCircle(posA, sizeA.x, posB, sizeB.x);
        if (typeA == 1 && typeB == 1) return AABBvsAABB(posA, sizeA, posB, sizeB);
        // Circle vs AABB
        if (typeA == 0 && typeB == 1) return CircleVsAABB(posA, sizeA.x, posB, sizeB);
        return CircleVsAABB(posB, sizeB.x, posA, sizeA);
    }

    private static bool CircleVsCircle(Vector2 posA, float rA, Vector2 posB, float rB)
    {
        float dx = posA.x - posB.x;
        float dy = posA.y - posB.y;
        float rSum = rA + rB;
        return (dx * dx + dy * dy) < (rSum * rSum);
    }

    private static bool AABBvsAABB(Vector2 posA, Vector2 halfA, Vector2 posB, Vector2 halfB)
    {
        float dx = Mathf.Abs(posA.x - posB.x);
        float dy = Mathf.Abs(posA.y - posB.y);
        return dx < (halfA.x + halfB.x) && dy < (halfA.y + halfB.y);
    }

    private static bool CircleVsAABB(Vector2 circlePos, float radius, Vector2 boxPos, Vector2 boxHalf)
    {
        float closestX = Mathf.Clamp(circlePos.x, boxPos.x - boxHalf.x, boxPos.x + boxHalf.x);
        float closestY = Mathf.Clamp(circlePos.y, boxPos.y - boxHalf.y, boxPos.y + boxHalf.y);
        float dx = circlePos.x - closestX;
        float dy = circlePos.y - closestY;
        return (dx * dx + dy * dy) < (radius * radius);
    }

    private void AddEvent(int a, int b, byte type)
    {
        if (eventCount >= events.Length) return;
        events[eventCount].entityA = a;
        events[eventCount].entityB = b;
        events[eventCount].type = type;
        eventCount++;
    }

    private static ulong MakePairKey(int a, int b)
    {
        int lo = a < b ? a : b;
        int hi = a < b ? b : a;
        return ((ulong)lo << 32) | (uint)hi;
    }

    private int FindOrInsertSlot(ulong[] keys, bool[] active, ulong key)
    {
        int slot = (int)(key % (ulong)pairCapacity);
        for (int probe = 0; probe < pairCapacity; probe++)
        {
            if (!active[slot] || keys[slot] == key) return slot;
            slot = (slot + 1) % pairCapacity;
        }
        return -1; // 哈希表已满
    }

    private bool FindInTable(ulong[] keys, bool[] active, ulong key)
    {
        int slot = (int)(key % (ulong)pairCapacity);
        for (int probe = 0; probe < pairCapacity; probe++)
        {
            if (!active[slot]) return false;
            if (keys[slot] == key) return true;
            slot = (slot + 1) % pairCapacity;
        }
        return false;
    }

    public CollisionEvent[] GetEvents(out int count)
    {
        count = eventCount;
        return events;
    }
}
```

- [ ] **Step 4: 运行测试确认通过**

Run: `Unity EditMode tests — CollisionSystemTests`
Expected: 全部 8 个测试 PASS

- [ ] **Step 5: 提交**

```bash
git add Assets/Scripts/Systems/CollisionSystem.cs Assets/Tests/EditMode/CollisionSystemTests.cs
git commit -m "feat: add CollisionSystem with uniform grid, layer matrix, time slicing"
```

---

### Task 6: MovementSystem 运动系统

**Files:**
- Create: `Assets/Scripts/Systems/MovementSystem.cs`
- Create: `Assets/Tests/EditMode/MovementSystemTests.cs`

- [ ] **Step 1: 编写 MovementSystem 失败测试**

```csharp
// Assets/Tests/EditMode/MovementSystemTests.cs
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
```

- [ ] **Step 2: 运行测试确认失败**

Run: `Unity EditMode tests — MovementSystemTests`
Expected: FAIL — `MovementSystem` 类不存在

- [ ] **Step 3: 实现 MovementSystem**

```csharp
// Assets/Scripts/Systems/MovementSystem.cs
using UnityEngine;

public class MovementSystem
{
    private readonly EntityManager em;

    public MovementSystem(EntityManager em)
    {
        this.em = em;
    }

    public void Update(float dt)
    {
        var positions = em.Positions;
        var velocities = em.Velocities;
        var alive = em.AliveFlags;
        int cap = em.Capacity;

        for (int i = 0; i < cap; i++)
        {
            if (!alive[i]) continue;
            positions[i].x += velocities[i].x * dt;
            positions[i].y += velocities[i].y * dt;
        }
    }
}
```

- [ ] **Step 4: 运行测试确认通过**

Run: `Unity EditMode tests — MovementSystemTests`
Expected: 全部 2 个测试 PASS

- [ ] **Step 5: 提交**

```bash
git add Assets/Scripts/Systems/MovementSystem.cs Assets/Tests/EditMode/MovementSystemTests.cs
git commit -m "feat: add MovementSystem"
```

---

### Task 7: RenderConfig 渲染配置

**Files:**
- Create: `Assets/Scripts/Core/RenderConfig.cs`

- [ ] **Step 1: 实现 RenderConfig**

```csharp
// Assets/Scripts/Core/RenderConfig.cs
using UnityEngine;

[CreateAssetMenu(fileName = "RenderConfig", menuName = "UnityScience/RenderConfig")]
public class RenderConfig : ScriptableObject
{
    [Header("图集")]
    [Tooltip("精灵图集纹理")]
    public Texture2D spriteAtlas;

    [Tooltip("图集中每个精灵的 UV 偏移和缩放 (x=offsetU, y=offsetV, z=scaleU, w=scaleV)")]
    public Vector4[] spriteUVs;

    [Header("Instancing")]
    [Tooltip("Instancing 使用的材质")]
    public Material instanceMaterial;

    [Tooltip("每批最大实例数（API 限制 1023）")]
    public int maxInstancesPerBatch = 1023;

    [Header("排序")]
    [Tooltip("排序层数量")]
    public int sortingLayerCount = 4;
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Scripts/Core/RenderConfig.cs
git commit -m "feat: add RenderConfig ScriptableObject"
```

---

### Task 8: SpriteInstancing Shader

**Files:**
- Create: `Assets/Shaders/SpriteInstancing.shader`

- [ ] **Step 1: 编写 Instancing Shader**

```hlsl
// Assets/Shaders/SpriteInstancing.shader
Shader "UnityScience/SpriteInstancing"
{
    Properties
    {
        _MainTex ("Sprite Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _UVOffsetScale) // xy=offset, zw=scale
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                float4 uvOS = UNITY_ACCESS_INSTANCED_PROP(Props, _UVOffsetScale);
                output.uv = input.uv * uvOS.zw + uvOS.xy;

                output.color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                return texColor * input.color;
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Shaders/SpriteInstancing.shader
git commit -m "feat: add SpriteInstancing shader for GPU instanced rendering"
```

---

### Task 9: SpriteInstanceManager 渲染系统

**Files:**
- Create: `Assets/Scripts/Systems/SpriteInstanceManager.cs`

- [ ] **Step 1: 实现 SpriteInstanceManager**

```csharp
// Assets/Scripts/Systems/SpriteInstanceManager.cs
using UnityEngine;

public class SpriteInstanceManager
{
    private readonly EntityManager em;
    private readonly RenderConfig renderConfig;

    private readonly Mesh quadMesh;
    private readonly Matrix4x4[] batchMatrices;
    private readonly Vector4[] batchUVs;
    private readonly Vector4[] batchColors;
    private readonly MaterialPropertyBlock propertyBlock;

    private static readonly int UVOffsetScaleId = Shader.PropertyToID("_UVOffsetScale");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public SpriteInstanceManager(EntityManager em, RenderConfig renderConfig)
    {
        this.em = em;
        this.renderConfig = renderConfig;

        quadMesh = CreateQuadMesh();
        int batchSize = renderConfig.maxInstancesPerBatch;
        batchMatrices = new Matrix4x4[batchSize];
        batchUVs = new Vector4[batchSize];
        batchColors = new Vector4[batchSize];
        propertyBlock = new MaterialPropertyBlock();
    }

    public void Render()
    {
        int batchCount = 0;
        int cap = em.Capacity;
        var positions = em.Positions;
        var rotations = em.Rotations;
        var scales = em.Scales;
        var spriteIds = em.SpriteIds;
        var colors = em.Colors;
        var alive = em.AliveFlags;
        var spriteUVs = renderConfig.spriteUVs;
        int maxBatch = renderConfig.maxInstancesPerBatch;

        for (int i = 0; i < cap; i++)
        {
            if (!alive[i]) continue;

            batchMatrices[batchCount] = Matrix4x4.TRS(
                new Vector3(positions[i].x, positions[i].y, 0f),
                Quaternion.Euler(0f, 0f, rotations[i]),
                new Vector3(scales[i].x, scales[i].y, 1f)
            );

            ushort sid = spriteIds[i];
            batchUVs[batchCount] = (spriteUVs != null && sid < spriteUVs.Length)
                ? spriteUVs[sid]
                : new Vector4(0f, 0f, 1f, 1f);

            Color32 c = colors[i];
            batchColors[batchCount] = new Vector4(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);

            batchCount++;

            if (batchCount >= maxBatch)
            {
                FlushBatch(batchCount);
                batchCount = 0;
            }
        }

        if (batchCount > 0)
        {
            FlushBatch(batchCount);
        }
    }

    private void FlushBatch(int count)
    {
        propertyBlock.SetVectorArray(UVOffsetScaleId, batchUVs);
        propertyBlock.SetVectorArray(ColorId, batchColors);
        Graphics.DrawMeshInstanced(
            quadMesh,
            0,
            renderConfig.instanceMaterial,
            batchMatrices,
            count,
            propertyBlock
        );
    }

    private static Mesh CreateQuadMesh()
    {
        var mesh = new Mesh();
        mesh.vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.uv = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Scripts/Systems/SpriteInstanceManager.cs
git commit -m "feat: add SpriteInstanceManager with GPU instanced rendering"
```

---

### Task 10: GameManager 主循环入口

**Files:**
- Create: `Assets/Scripts/GameManager.cs`

- [ ] **Step 1: 实现 GameManager**

```csharp
// Assets/Scripts/GameManager.cs
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("配置")]
    public EntityConfig entityConfig;
    public CollisionConfig collisionConfig;
    public RenderConfig renderConfig;

    [Header("世界设置")]
    public float worldWidth = 100f;
    public float worldHeight = 100f;

    // 系统
    private EntityManager entityManager;
    private MovementSystem movementSystem;
    private CollisionSystem collisionSystem;
    private SpriteInstanceManager spriteInstanceManager;

    private int frameCount;

    // 公开访问，供游戏逻辑层使用
    public EntityManager EntityManager => entityManager;
    public CollisionSystem CollisionSystem => collisionSystem;

    private void Awake()
    {
        entityManager = new EntityManager(entityConfig.maxEntityCount, entityConfig.maxCollisionEvents);
        movementSystem = new MovementSystem(entityManager);
        collisionSystem = new CollisionSystem(entityManager, collisionConfig, worldWidth, worldHeight, entityConfig.maxCollisionEvents);
        spriteInstanceManager = new SpriteInstanceManager(entityManager, renderConfig);
        frameCount = 0;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // 1. 运动更新
        movementSystem.Update(dt);

        // 2. 碰撞检测
        collisionSystem.Update(frameCount);

        // 3. 渲染
        spriteInstanceManager.Render();

        frameCount++;
    }
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Scripts/GameManager.cs
git commit -m "feat: add GameManager as main update loop entry point"
```

---

### Task 11: 集成验证 — Demo 场景

**Files:**
- Modify: `Assets/Scenes/SampleScene.unity`（通过 Unity Editor 操作）
- Create: `Assets/Scripts/DemoSpawner.cs`

- [ ] **Step 1: 创建 DemoSpawner 用于验证**

```csharp
// Assets/Scripts/DemoSpawner.cs
using UnityEngine;

/// <summary>
/// 演示用生成器：启动时生成大量实体，验证渲染和碰撞系统
/// 挂载到与 GameManager 同一个 GameObject 上
/// </summary>
public class DemoSpawner : MonoBehaviour
{
    public GameManager gameManager;

    [Header("生成设置")]
    public int spawnCount = 10000;
    public float spawnAreaWidth = 80f;
    public float spawnAreaHeight = 80f;
    public float minSpeed = 1f;
    public float maxSpeed = 5f;
    public float colliderRadius = 0.3f;

    [Header("碰撞层")]
    [Tooltip("0=玩家, 1=敌人, 2=玩家子弹, 3=敌人子弹")]
    public byte defaultLayer = 1;

    private bool spawned;

    private void Start()
    {
        if (gameManager == null)
            gameManager = GetComponent<GameManager>();
    }

    private void Update()
    {
        if (spawned) return;
        if (gameManager == null || gameManager.EntityManager == null) return;

        spawned = true;
        var em = gameManager.EntityManager;

        for (int i = 0; i < spawnCount; i++)
        {
            int idx = em.Spawn();
            if (idx < 0) break;

            em.Positions[idx] = new Vector2(
                Random.Range(-spawnAreaWidth / 2f, spawnAreaWidth / 2f),
                Random.Range(-spawnAreaHeight / 2f, spawnAreaHeight / 2f)
            );

            float angle = Random.Range(0f, 360f);
            float speed = Random.Range(minSpeed, maxSpeed);
            em.Velocities[idx] = new Vector2(
                Mathf.Cos(angle * Mathf.Deg2Rad) * speed,
                Mathf.Sin(angle * Mathf.Deg2Rad) * speed
            );

            em.ColliderTypes[idx] = 0; // Circle
            em.ColliderSizes[idx] = new Vector2(colliderRadius, 0f);
            em.LayerMasks[idx] = defaultLayer;
            em.Scales[idx] = Vector2.one * 0.5f;
        }

        Debug.Log($"[DemoSpawner] Spawned {em.ActiveCount} entities");
    }

    private void LateUpdate()
    {
        if (!spawned) return;

        // 简单的碰撞事件统计
        var events = gameManager.CollisionSystem.GetEvents(out int count);
        if (count > 0 && Time.frameCount % 60 == 0)
        {
            Debug.Log($"[DemoSpawner] Frame {Time.frameCount}: {count} collision events");
        }
    }
}
```

- [ ] **Step 2: 提交**

```bash
git add Assets/Scripts/DemoSpawner.cs
git commit -m "feat: add DemoSpawner for integration verification"
```

- [ ] **Step 3: 在 Unity Editor 中手动验证**

1. 打开 SampleScene
2. 创建空 GameObject 命名 `GameManager`
3. 挂载 `GameManager` 和 `DemoSpawner` 组件
4. 创建 ScriptableObject 资产：EntityConfig、CollisionConfig、RenderConfig
5. 在 RenderConfig 中指定 SpriteInstancing shader 创建的材质
6. 配置 CollisionConfig 层矩阵（层 1 vs 层 1 = true，用于 demo）
7. 运行场景，Console 应输出 `Spawned 10000 entities` 和周期性碰撞事件统计
8. 用 Profiler 观察 Draw Call 数量（应为 ~10）和碰撞系统耗时

---

### Task 12: 运行全部测试

- [ ] **Step 1: 运行全部 EditMode 测试**

Run: `Unity EditMode tests — all`
Expected: EntityManagerTests (6) + UniformGridTests (5) + CollisionSystemTests (8) + MovementSystemTests (2) = 全部 21 个测试 PASS

- [ ] **Step 2: 最终提交**

```bash
git add -A
git commit -m "test: verify all EditMode tests pass"
```
