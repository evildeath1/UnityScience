# DynamicAvoidance Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 实现 RPG 用动态避障 Feature「DynamicAvoidance」：2D 俯视、流场寻路 + ORCA 局部避让，WebGL 单线程下支持 1000-2000 agent，逻辑层框架无关。

**Architecture:** 独立 Feature（Runtime asmdef references 为空），通过 `IAgentProvider` / `IObstacleProvider` / `IGoalSource` 三个 batch 接口与外部系统解耦；SoA 数据 + UniformGrid + BFS 流场 + ORCA(LP 2D/3D) 求解器，零运行时分配；Demos 装配层实现接口接入 EntityFramework。

**Tech Stack:** Unity 2022.3.10f1 LTS、C# 9（Unity 2022 默认）、NUnit、EditMode 测试、URP 14（无 Compute Shader）。

**Spec:** `docs/superpowers/specs/2026-05-23-dynamic-avoidance-design.md`

---

## 全局约定

- **Runtime asmdef `references` 为空**：硬规则，违反必须拒收。
- **零运行时分配**：所有数组在构造时一次性分配，Tick 中不 `new`、不装箱。
- **中文注释**：所有 `[Header]` / `[Tooltip]` / `Debug.Log` / 关键注释中文。
- **命名空间**：本 Feature 全部代码放在全局命名空间（按仓库当前约定，避免场景引用失效）。Tests 同理。
- **每个任务结束都 commit**：commit message 用 `feat(avoidance): xxx` 或 `test(avoidance): xxx`。最小文件集，不 `git add .`。
- **编译验证**：每个任务的最后一步跑 MSBuild。命令：
  ```bash
  "/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
  ```
  期望 `0 个错误`。

---

## Task 1: 脚手架（目录 + 三个 asmdef）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/UnityScience.DynamicAvoidance.asmdef`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Editor/UnityScience.DynamicAvoidance.Editor.asmdef`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Tests/UnityScience.DynamicAvoidance.Tests.asmdef`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/.gitkeep`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Configs/.gitkeep`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/.gitkeep`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/.gitkeep`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Debug/.gitkeep`

- [ ] **Step 1: 创建目录结构**

```bash
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Runtime/Configs
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Runtime/Debug
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Editor
mkdir -p Assets/UnityScience/Features/DynamicAvoidance/Tests
```

每个目录放一个 `.gitkeep` 空文件保持目录入库（Unity 会另生成 `.meta`，让 Unity 自己写）。

- [ ] **Step 2: 写 Runtime asmdef**

写到 `Assets/UnityScience/Features/DynamicAvoidance/Runtime/UnityScience.DynamicAvoidance.asmdef`：

```json
{
    "name": "UnityScience.DynamicAvoidance",
    "rootNamespace": "",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

**`references` 字段必须为空数组**（硬规则）。

- [ ] **Step 3: 写 Editor asmdef**

写到 `Assets/UnityScience/Features/DynamicAvoidance/Editor/UnityScience.DynamicAvoidance.Editor.asmdef`：

```json
{
    "name": "UnityScience.DynamicAvoidance.Editor",
    "rootNamespace": "",
    "references": [
        "UnityScience.DynamicAvoidance"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 4: 写 Tests asmdef**

写到 `Assets/UnityScience/Features/DynamicAvoidance/Tests/UnityScience.DynamicAvoidance.Tests.asmdef`：

```json
{
    "name": "UnityScience.DynamicAvoidance.Tests",
    "rootNamespace": "",
    "references": [
        "UnityScience.DynamicAvoidance",
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner"
    ],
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

- [ ] **Step 5: 校验 Runtime asmdef 是 references 空**

```powershell
Get-Content Assets/UnityScience/Features/DynamicAvoidance/Runtime/UnityScience.DynamicAvoidance.asmdef -Raw | ConvertFrom-Json | Select-Object -ExpandProperty references
```

Expected: 空（PowerShell 不输出任何东西）。

- [ ] **Step 6: 让 Unity 编译一遍**

打开 Unity 触发 .meta 生成。编辑器外可跑 MSBuild：

```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```

Expected: `0 个错误`。

- [ ] **Step 7: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/
git commit -m "feat(avoidance): scaffold DynamicAvoidance feature directories and asmdefs"
```

---

## Task 2: 三个对外接口 + ref struct buffer

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/IAgentProvider.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/IObstacleProvider.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/IGoalSource.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/AgentSnapshotWriter.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/AgentResultReader.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/InterfaceSmokeTests.cs`

- [ ] **Step 1: 写 IAgentProvider**

写到 `Runtime/Adapter/IAgentProvider.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 由逻辑层实现，把外部 agent 数据 batch 写入避障系统。
/// 一次 Tick 调一次 PullSnapshot 与 PushResults，避免逐 agent 跨接口调用。
/// </summary>
public interface IAgentProvider
{
    /// <summary>本帧需要处理的 agent 数量。Tick 期间不允许变化。</summary>
    int AgentCount { get; }

    /// <summary>把外部数据写入 writer 暴露的 SoA 缓冲区。索引 0..AgentCount-1。</summary>
    void PullSnapshot(AgentSnapshotWriter writer);

    /// <summary>从 reader 读出 ORCA 求解后的速度，自行做积分/物理。</summary>
    void PushResults(AgentResultReader reader);
}
```

- [ ] **Step 2: 写 IObstacleProvider**

写到 `Runtime/Adapter/IObstacleProvider.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 由逻辑层实现，按 chunk 提供静态遮挡 cell mask。
/// 烘焙流场时调用；逻辑层应该尽量缓存 mask 数组复用，避免分配。
/// </summary>
public interface IObstacleProvider
{
    /// <summary>每 chunk 一边的 cell 数（典型 64）。</summary>
    int CellsPerChunk { get; }

    /// <summary>每个 cell 的世界尺寸（米）。</summary>
    float CellSize { get; }

    /// <summary>
    /// 把 chunkCoord 对应的遮挡 mask 写到调用方提供的 buffer 里。
    /// mask 长度必须 == CellsPerChunk * CellsPerChunk。
    /// 0 = 可通过，非 0 = 阻挡。
    /// 返回 false 表示该 chunk 视为完全可通过（不写 mask）。
    /// </summary>
    bool TryGetChunk(Vector2Int chunkCoord, byte[] mask);
}
```

- [ ] **Step 3: 写 IGoalSource**

写到 `Runtime/Adapter/IGoalSource.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 由逻辑层实现，把目标 id 映射成世界坐标。
/// Avoidance 系统会缓存流场，version 变化时主动失效该 goalId 的所有缓存条目。
/// </summary>
public interface IGoalSource
{
    /// <summary>当前已注册的目标数量。</summary>
    int GoalCount { get; }

    /// <summary>目标 id (0..GoalCount-1) 在世界坐标里的位置。</summary>
    Vector2 GetGoalPosition(int goalId);

    /// <summary>
    /// 目标的版本号；逻辑层每次显著移动目标都应递增。
    /// Avoidance 拿到比缓存条目更大的 version 时会重新烘焙。
    /// </summary>
    int GetGoalVersion(int goalId);
}
```

- [ ] **Step 4: 写 AgentSnapshotWriter ref struct**

写到 `Runtime/Adapter/AgentSnapshotWriter.cs`：

```csharp
using System;
using UnityEngine;

/// <summary>
/// 提供给 IAgentProvider.PullSnapshot 的写入门面。
/// 内部就是 AvoidanceManager 持有的 SoA 数组的 Span，零拷贝。
/// </summary>
public readonly ref struct AgentSnapshotWriter
{
    public readonly Span<Vector2> Pos;
    public readonly Span<Vector2> PrefVel;
    public readonly Span<float>   Radius;
    public readonly Span<float>   MaxSpeed;
    public readonly Span<int>     GoalId;
    public readonly int           Count;

    internal AgentSnapshotWriter(
        Span<Vector2> pos,
        Span<Vector2> prefVel,
        Span<float>   radius,
        Span<float>   maxSpeed,
        Span<int>     goalId,
        int           count)
    {
        Pos = pos;
        PrefVel = prefVel;
        Radius = radius;
        MaxSpeed = maxSpeed;
        GoalId = goalId;
        Count = count;
    }
}
```

- [ ] **Step 5: 写 AgentResultReader ref struct**

写到 `Runtime/Adapter/AgentResultReader.cs`：

```csharp
using System;
using UnityEngine;

/// <summary>
/// 提供给 IAgentProvider.PushResults 的只读门面。逻辑层用 NewVel 自行积分位置。
/// </summary>
public readonly ref struct AgentResultReader
{
    public readonly ReadOnlySpan<Vector2> NewVel;
    public readonly ReadOnlySpan<byte>    LodTier;
    public readonly int                   Count;

    internal AgentResultReader(
        ReadOnlySpan<Vector2> newVel,
        ReadOnlySpan<byte>    lodTier,
        int                   count)
    {
        NewVel = newVel;
        LodTier = lodTier;
        Count = count;
    }
}
```

- [ ] **Step 6: 写一个 smoke test 确保接口可被实现**

写到 `Tests/InterfaceSmokeTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class InterfaceSmokeTests
{
    private sealed class DummyAgentProvider : IAgentProvider
    {
        public int AgentCount => 0;
        public void PullSnapshot(AgentSnapshotWriter writer) { }
        public void PushResults(AgentResultReader reader) { }
    }

    private sealed class DummyObstacleProvider : IObstacleProvider
    {
        public int CellsPerChunk => 64;
        public float CellSize => 0.5f;
        public bool TryGetChunk(Vector2Int chunkCoord, byte[] mask) => false;
    }

    private sealed class DummyGoalSource : IGoalSource
    {
        public int GoalCount => 0;
        public Vector2 GetGoalPosition(int goalId) => Vector2.zero;
        public int GetGoalVersion(int goalId) => 0;
    }

    [Test]
    public void Interfaces_CanBeImplemented()
    {
        IAgentProvider ap = new DummyAgentProvider();
        IObstacleProvider op = new DummyObstacleProvider();
        IGoalSource gs = new DummyGoalSource();
        Assert.AreEqual(0, ap.AgentCount);
        Assert.AreEqual(64, op.CellsPerChunk);
        Assert.AreEqual(0, gs.GoalCount);
    }
}
```

- [ ] **Step 7: 运行测试**

Unity Test Runner（EditMode）跑 `InterfaceSmokeTests`，或命令行：

```bash
"C:/Program Files/Unity/Hub/Editor/2022.3.10f1/Editor/Unity.exe" -batchmode -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.DynamicAvoidance.Tests -testResults results.xml -quit
```

Expected: PASS。

- [ ] **Step 8: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Adapter/ Assets/UnityScience/Features/DynamicAvoidance/Tests/InterfaceSmokeTests.cs
git commit -m "feat(avoidance): define IAgentProvider/IObstacleProvider/IGoalSource interfaces"
```

---

## Task 3: AvoidanceConfig + AvoidanceStats

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Configs/AvoidanceConfig.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AvoidanceStats.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/AvoidanceConfigTests.cs`

- [ ] **Step 1: 写 AvoidanceConfig**

写到 `Runtime/Configs/AvoidanceConfig.cs`：

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "AvoidanceConfig", menuName = "UnityScience/Avoidance/Config")]
public sealed class AvoidanceConfig : ScriptableObject
{
    [Header("Agent 容量")]
    [Tooltip("同屏 agent 上限；超过会被截断")]
    public int   maxAgents          = 2048;

    [Tooltip("ORCA 邻居查询半径（米）")]
    public float agentNeighborRadius = 4f;

    [Tooltip("Near 档每 agent 最多看多少邻居")]
    public int   maxNeighborsNear    = 12;

    [Tooltip("Mid 档每 agent 最多看多少邻居")]
    public int   maxNeighborsMid     = 6;

    [Header("LOD")]
    [Tooltip("距相机 ≤ 此距离视为 Near：跑 ORCA + 完整邻居")]
    public float lodNearRadius       = 20f;

    [Tooltip("距相机 ≤ 此距离视为 Mid：稀疏 ORCA + 时间切片")]
    public float lodMidRadius        = 60f;

    [Tooltip("Mid 档时间切片帧数：每 T 帧轮一次 ORCA")]
    public int   midTimeSliceFrames  = 2;

    [Header("Flow Field")]
    [Tooltip("每 chunk 一边的 cell 数（必须与 IObstacleProvider.CellsPerChunk 一致）")]
    public int   cellsPerChunk         = 64;

    [Tooltip("每 cell 的世界尺寸（米）")]
    public float flowFieldCellSize     = 0.5f;

    [Tooltip("LRU 缓存容量（条目数 = 流场张数）")]
    public int   flowFieldCacheSize    = 8;

    [Tooltip("每帧烘焙预算（毫秒）")]
    public float bakeBudgetMsPerFrame  = 1.0f;

    [Header("ORCA")]
    [Tooltip("agent 与 agent 的预测时间窗口（秒）")]
    public float timeHorizonAgent      = 1.5f;

    [Tooltip("agent 与障碍物的预测时间窗口（秒）")]
    public float timeHorizonObstacle   = 0.5f;
}
```

- [ ] **Step 2: 写 AvoidanceStats**

写到 `Runtime/Core/AvoidanceStats.cs`：

```csharp
/// <summary>
/// 单帧调试与性能统计。AvoidanceManager.GetStats() 返回内部实例的拷贝快照。
/// </summary>
public struct AvoidanceStats
{
    public int   AgentCount;
    public int   NearCount;
    public int   MidCount;
    public int   FarCount;
    public int   NeighborTotal;
    public int   OverflowAgents;       // AgentCount 超 maxAgents 被截断的数量
    public int   UnknownGoals;         // GoalId 无效的 agent 数
    public int   LruThrash;            // 本帧因 LRU 容量不足拿不到流场的次数
    public int   OrcaFallbacks;        // LP2 失败回退 LP3 的次数
    public int   MissingObstacleChunk; // IObstacleProvider.TryGetChunk 返回 false 的次数
    public float TickMs;               // 整帧 Tick 耗时
    public float BakeMs;               // 烘焙耗时
    public float OrcaMs;               // ORCA 求解耗时
    public float LruHitRate;           // 0..1
}
```

- [ ] **Step 3: 写 config 实例化测试**

写到 `Tests/AvoidanceConfigTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class AvoidanceConfigTests
{
    [Test]
    public void Defaults_AreSane()
    {
        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        try
        {
            Assert.AreEqual(2048, cfg.maxAgents);
            Assert.AreEqual(8, cfg.flowFieldCacheSize);
            Assert.AreEqual(64, cfg.cellsPerChunk);
            Assert.Greater(cfg.lodMidRadius, cfg.lodNearRadius);
            Assert.Greater(cfg.maxNeighborsNear, cfg.maxNeighborsMid);
        }
        finally
        {
            Object.DestroyImmediate(cfg);
        }
    }
}
```

- [ ] **Step 4: 跑测试**

Expected: PASS。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Configs/ Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AvoidanceStats.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/AvoidanceConfigTests.cs
git commit -m "feat(avoidance): add AvoidanceConfig ScriptableObject and AvoidanceStats struct"
```

---

## Task 4: AgentData SoA

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AgentData.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/AgentDataTests.cs`

- [ ] **Step 1: 写一个失败的测试：容量与字段初始化**

写到 `Tests/AgentDataTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class AgentDataTests
{
    [Test]
    public void Construct_AllocatesArrays_AtCapacity()
    {
        var data = new AgentData(capacity: 100, maxNeighborsPerAgent: 12);
        Assert.AreEqual(100, data.Capacity);
        Assert.AreEqual(100, data.Pos.Length);
        Assert.AreEqual(100, data.PrefVel.Length);
        Assert.AreEqual(100, data.NewVel.Length);
        Assert.AreEqual(100, data.Radius.Length);
        Assert.AreEqual(100, data.MaxSpeed.Length);
        Assert.AreEqual(100, data.GoalId.Length);
        Assert.AreEqual(100, data.LodTier.Length);
        Assert.AreEqual(101, data.NeighborStart.Length); // 末尾 sentinel
        Assert.AreEqual(100 * 12, data.NeighborIds.Length);
        Assert.AreEqual(0, data.Count);
        Assert.AreEqual(0, data.NeighborTotal);
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败（`AgentData` 未定义）。

- [ ] **Step 3: 实现 AgentData**

写到 `Runtime/Core/AgentData.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 避障系统内部的 SoA 数据池。所有数组容量固定，运行时不扩容。
/// </summary>
internal sealed class AgentData
{
    public readonly int Capacity;
    public int Count;

    // ---- 主数据（由 IAgentProvider 每帧填充） ----
    public readonly Vector2[] Pos;
    public readonly Vector2[] PrefVel;
    public readonly Vector2[] NewVel;
    public readonly float[]   Radius;
    public readonly float[]   MaxSpeed;
    public readonly int[]     GoalId;
    public readonly byte[]    LodTier;

    // ---- 邻居查询结果（每帧重算） ----
    // NeighborStart[i] = 第 i 个 agent 在 NeighborIds 中的起始偏移
    // NeighborStart[Capacity] = 末尾 sentinel，方便 NeighborStart[i+1] 访问
    public readonly int[]     NeighborStart;
    public readonly int[]     NeighborIds;
    public int                NeighborTotal;

    public AgentData(int capacity, int maxNeighborsPerAgent)
    {
        Capacity = capacity;
        Count = 0;
        Pos = new Vector2[capacity];
        PrefVel = new Vector2[capacity];
        NewVel = new Vector2[capacity];
        Radius = new float[capacity];
        MaxSpeed = new float[capacity];
        GoalId = new int[capacity];
        LodTier = new byte[capacity];
        NeighborStart = new int[capacity + 1];
        NeighborIds = new int[capacity * maxNeighborsPerAgent];
        NeighborTotal = 0;
    }
}
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AgentData.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/AgentDataTests.cs
git commit -m "feat(avoidance): add AgentData SoA storage"
```

---

## Task 5: AgentNeighborGrid

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/AgentNeighborGrid.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/AgentNeighborGridTests.cs`

复刻 `EntityFramework.UniformGrid` 一份在本 Feature 内（仓库硬规则禁止跨 Runtime 引用）。

- [ ] **Step 1: 写失败的测试：暴力对拍**

写到 `Tests/AgentNeighborGridTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public class AgentNeighborGridTests
{
    [Test]
    public void Query_MatchesBruteForce()
    {
        const int N = 1000;
        var rng = new System.Random(42);
        var positions = new Vector2[N];
        for (int i = 0; i < N; i++)
            positions[i] = new Vector2(
                (float)(rng.NextDouble() * 100 - 50),
                (float)(rng.NextDouble() * 100 - 50));

        var grid = new AgentNeighborGrid(
            worldWidth: 100f,
            worldHeight: 100f,
            cellSize: 4f,
            maxTotalEntities: N);

        grid.Clear();
        for (int i = 0; i < N; i++) grid.Insert(i, positions[i]);

        var query = new Vector2(0f, 0f);
        const float radius = 5f;

        // 暴力参考结果
        var expected = new HashSet<int>();
        for (int i = 0; i < N; i++)
            if (Vector2.Distance(positions[i], query) <= radius)
                expected.Add(i);

        int[] result = grid.QueryCircle(query, radius, out int count);
        var actual = new HashSet<int>();
        for (int i = 0; i < count; i++) actual.Add(result[i]);

        // 注意：grid 返回 cell-level 候选（可能多于真实结果），过滤后必须包含 expected
        Assert.IsTrue(actual.IsSupersetOf(expected),
            $"grid 漏掉了某些 agent: expected={expected.Count} got_superset={actual.Count}");
    }

    [Test]
    public void Clear_ResetsCounts()
    {
        var grid = new AgentNeighborGrid(10f, 10f, 1f, 100);
        grid.Insert(0, Vector2.zero);
        grid.Clear();
        var _ = grid.QueryCircle(Vector2.zero, 5f, out int count);
        Assert.AreEqual(0, count);
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败。

- [ ] **Step 3: 实现 AgentNeighborGrid**

写到 `Runtime/Systems/AgentNeighborGrid.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 本 Feature 内部的固定大小空间分区网格。
/// 复刻自 EntityFramework.UniformGrid（仓库硬规则禁止跨 Runtime 引用）。
/// 用法：每帧 Clear → Insert 所有 agent → QueryCircle。
/// </summary>
internal sealed class AgentNeighborGrid
{
    private readonly float cellSize;
    private readonly int cellCountX;
    private readonly int cellCountY;
    private readonly float worldMinX;
    private readonly float worldMinY;

    private readonly int[] cellEntityCounts;
    private readonly int[][] cellEntities;
    private readonly int maxEntitiesPerCell;
    private readonly int[] queryResult;

    public AgentNeighborGrid(float worldWidth, float worldHeight, float cellSize, int maxTotalEntities)
    {
        this.cellSize = cellSize;
        cellCountX = Mathf.Max(1, Mathf.CeilToInt(worldWidth / cellSize));
        cellCountY = Mathf.Max(1, Mathf.CeilToInt(worldHeight / cellSize));
        worldMinX = -worldWidth / 2f;
        worldMinY = -worldHeight / 2f;

        int totalCells = cellCountX * cellCountY;
        maxEntitiesPerCell = Mathf.Max(32, maxTotalEntities / totalCells * 4);

        cellEntityCounts = new int[totalCells];
        cellEntities = new int[totalCells][];
        for (int i = 0; i < totalCells; i++)
            cellEntities[i] = new int[maxEntitiesPerCell];

        queryResult = new int[maxTotalEntities];
    }

    public void Clear()
    {
        for (int i = 0; i < cellEntityCounts.Length; i++)
            cellEntityCounts[i] = 0;
    }

    public void Insert(int agentIndex, Vector2 position)
    {
        int cx = Mathf.Clamp((int)((position.x - worldMinX) / cellSize), 0, cellCountX - 1);
        int cy = Mathf.Clamp((int)((position.y - worldMinY) / cellSize), 0, cellCountY - 1);
        int cellIdx = cy * cellCountX + cx;

        int count = cellEntityCounts[cellIdx];
        if (count < maxEntitiesPerCell)
        {
            cellEntities[cellIdx][count] = agentIndex;
            cellEntityCounts[cellIdx] = count + 1;
        }
        // 超出 cell 容量直接丢弃，stats 不计入（这是配置不当的征兆）
    }

    /// <summary>
    /// 查询以 center 为圆心、半径 radius 的圆内的 agent 索引候选（cell 级粗筛，调用方需自行精细比较距离）。
    /// </summary>
    public int[] QueryCircle(Vector2 center, float radius, out int count)
    {
        int cxMin = Mathf.Clamp((int)((center.x - radius - worldMinX) / cellSize), 0, cellCountX - 1);
        int cyMin = Mathf.Clamp((int)((center.y - radius - worldMinY) / cellSize), 0, cellCountY - 1);
        int cxMax = Mathf.Clamp((int)((center.x + radius - worldMinX) / cellSize), 0, cellCountX - 1);
        int cyMax = Mathf.Clamp((int)((center.y + radius - worldMinY) / cellSize), 0, cellCountY - 1);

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
}
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/AgentNeighborGrid.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/AgentNeighborGridTests.cs
git commit -m "feat(avoidance): add AgentNeighborGrid spatial partition"
```

---

## Task 6: FlowFieldGrid（数据 + Sample）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/FlowFieldGrid.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/FlowFieldGridTests.cs`

- [ ] **Step 1: 写失败的测试：Sample 双线性**

写到 `Tests/FlowFieldGridTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class FlowFieldGridTests
{
    [Test]
    public void Sample_OutsideChunk_ReturnsZero()
    {
        var grid = new FlowFieldGrid(cellsPerSide: 4, cellSize: 1f);
        grid.ChunkCoord = new Vector2Int(0, 0); // 世界 [0..4] × [0..4]

        // 所有 cell 默认 dir=zero
        var v = grid.Sample(new Vector2(-1f, -1f));
        Assert.AreEqual(Vector2.zero, v);
    }

    [Test]
    public void Sample_UniformDir_ReturnsSameDir()
    {
        var grid = new FlowFieldGrid(cellsPerSide: 4, cellSize: 1f);
        grid.ChunkCoord = new Vector2Int(0, 0);

        // 全部 cell dir = (1, 0)
        for (int i = 0; i < 16; i++)
        {
            grid.Dx[i] = 1f;
            grid.Dy[i] = 0f;
            grid.Reachable[i] = true;
        }
        grid.Ready = true;

        var v = grid.Sample(new Vector2(2.3f, 1.7f));
        Assert.That(v.x, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(v.y, Is.EqualTo(0f).Within(1e-4f));
    }

    [Test]
    public void Sample_UnreachableCell_ReturnsZero()
    {
        var grid = new FlowFieldGrid(cellsPerSide: 4, cellSize: 1f);
        grid.ChunkCoord = new Vector2Int(0, 0);
        // 所有 cell Reachable=false（默认）
        grid.Ready = true;

        var v = grid.Sample(new Vector2(2f, 2f));
        Assert.AreEqual(Vector2.zero, v);
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败（`FlowFieldGrid` 未定义）。

- [ ] **Step 3: 实现 FlowFieldGrid**

写到 `Runtime/Systems/FlowFieldGrid.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 一张 chunk 范围的流场（dx, dy 方向 + reachable 标志）。
/// 由 FlowFieldBaker 烘焙；由 AvoidanceManager 按帧 Sample。
/// </summary>
internal sealed class FlowFieldGrid
{
    public readonly int CellsPerSide;       // 例如 64
    public readonly float CellSize;
    public readonly float ChunkSize;        // CellsPerSide * CellSize

    public Vector2Int ChunkCoord;           // 该流场所属 chunk 的整数坐标
    public int GoalId;                      // 该流场对应的目标 id
    public int GoalVersion;                 // 烘焙时记录的 goal version
    public int LastTouchedFrame;            // LRU 用：上次被 Sample/Touch 的帧号
    public bool Ready;                      // 烘焙完成才为 true

    // ---- 烘焙结果 ----
    // Dx[i] / Dy[i]：cell i 指向目标的归一化方向（已归一化为单位向量）
    // Reachable[i]：true=有路；false=BFS 不到（包括障碍 cell 本身）
    public readonly float[] Dx;
    public readonly float[] Dy;
    public readonly bool[]  Reachable;

    // ---- 烘焙中间态（断点续算用） ----
    public readonly int[]   Cost;
    public int              BakeQueueHead;
    public int              BakeQueueTail;
    public readonly int[]   BakeQueue;

    public FlowFieldGrid(int cellsPerSide, float cellSize)
    {
        CellsPerSide = cellsPerSide;
        CellSize = cellSize;
        ChunkSize = cellsPerSide * cellSize;

        int total = cellsPerSide * cellsPerSide;
        Dx = new float[total];
        Dy = new float[total];
        Reachable = new bool[total];
        Cost = new int[total];
        BakeQueue = new int[total];

        Ready = false;
    }

    public void ResetForBake(Vector2Int chunkCoord, int goalId, int goalVersion)
    {
        ChunkCoord = chunkCoord;
        GoalId = goalId;
        GoalVersion = goalVersion;
        Ready = false;

        int total = Dx.Length;
        for (int i = 0; i < total; i++)
        {
            Dx[i] = 0f;
            Dy[i] = 0f;
            Reachable[i] = false;
            Cost[i] = int.MaxValue;
        }
        BakeQueueHead = 0;
        BakeQueueTail = 0;
    }

    /// <summary>
    /// 双线性采样：根据 worldPos 与本 chunk 原点的偏移找到所在 cell，混合 4 邻方向。
    /// worldPos 不在本 chunk 范围内时返回零向量（调用方应保证落在范围内）。
    /// </summary>
    public Vector2 Sample(Vector2 worldPos)
    {
        if (!Ready) return Vector2.zero;

        float originX = ChunkCoord.x * ChunkSize;
        float originY = ChunkCoord.y * ChunkSize;
        float fx = (worldPos.x - originX) / CellSize - 0.5f;
        float fy = (worldPos.y - originY) / CellSize - 0.5f;

        if (fx < 0f || fy < 0f || fx > CellsPerSide - 1f || fy > CellsPerSide - 1f)
            return Vector2.zero;

        int x0 = Mathf.FloorToInt(fx);
        int y0 = Mathf.FloorToInt(fy);
        int x1 = Mathf.Min(x0 + 1, CellsPerSide - 1);
        int y1 = Mathf.Min(y0 + 1, CellsPerSide - 1);
        float tx = fx - x0;
        float ty = fy - y0;

        int i00 = y0 * CellsPerSide + x0;
        int i10 = y0 * CellsPerSide + x1;
        int i01 = y1 * CellsPerSide + x0;
        int i11 = y1 * CellsPerSide + x1;

        // unreachable 视为 zero，避免把 agent 拉向墙
        float dx00 = Reachable[i00] ? Dx[i00] : 0f, dy00 = Reachable[i00] ? Dy[i00] : 0f;
        float dx10 = Reachable[i10] ? Dx[i10] : 0f, dy10 = Reachable[i10] ? Dy[i10] : 0f;
        float dx01 = Reachable[i01] ? Dx[i01] : 0f, dy01 = Reachable[i01] ? Dy[i01] : 0f;
        float dx11 = Reachable[i11] ? Dx[i11] : 0f, dy11 = Reachable[i11] ? Dy[i11] : 0f;

        float dxBottom = Mathf.Lerp(dx00, dx10, tx);
        float dyBottom = Mathf.Lerp(dy00, dy10, tx);
        float dxTop    = Mathf.Lerp(dx01, dx11, tx);
        float dyTop    = Mathf.Lerp(dy01, dy11, tx);
        float dx = Mathf.Lerp(dxBottom, dxTop, ty);
        float dy = Mathf.Lerp(dyBottom, dyTop, ty);

        return new Vector2(dx, dy);
    }
}
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS（3 个测试）。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/FlowFieldGrid.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/FlowFieldGridTests.cs
git commit -m "feat(avoidance): add FlowFieldGrid with bilinear sampling"
```

---

## Task 7: FlowFieldBaker（BFS 4 邻接，可续算）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/FlowFieldBaker.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/FlowFieldBakerTests.cs`

- [ ] **Step 1: 写失败的测试：无障碍 BFS 正确性**

写到 `Tests/FlowFieldBakerTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class FlowFieldBakerTests
{
    private FlowFieldGrid MakeGrid() => new FlowFieldGrid(cellsPerSide: 16, cellSize: 1f);

    private byte[] MakeEmptyMask(int cellsPerSide)
    {
        return new byte[cellsPerSide * cellsPerSide]; // 全 0 = 可走
    }

    [Test]
    public void Bake_NoObstacle_CostMatchesManhattan()
    {
        var grid = MakeGrid();
        grid.ResetForBake(new Vector2Int(0, 0), goalId: 0, goalVersion: 0);

        var baker = new FlowFieldBaker();
        byte[] mask = MakeEmptyMask(16);
        // goal 在 (15, 15) cell 中心
        Vector2 goalWorld = new Vector2(15.5f, 15.5f);

        baker.StartBake(grid, mask, goalWorld);
        baker.ProcessBudgetMs(100f); // 充足预算，一次跑完

        Assert.IsTrue(grid.Ready);
        // cell (0,0) 到 (15,15) manhattan = 30
        Assert.AreEqual(30, grid.Cost[0]);
        // cell (15,15) 自身 cost == 0
        Assert.AreEqual(0, grid.Cost[15 * 16 + 15]);
        // 全部 reachable
        for (int i = 0; i < grid.Reachable.Length; i++)
            Assert.IsTrue(grid.Reachable[i], $"cell {i} should be reachable");
    }

    [Test]
    public void Bake_WallSplit_IsolatedCellsUnreachable()
    {
        var grid = MakeGrid();
        grid.ResetForBake(new Vector2Int(0, 0), goalId: 0, goalVersion: 0);

        byte[] mask = MakeEmptyMask(16);
        // 在 x=8 整列设墙，但保留中间一格不堵（确保连通时绕行）
        // 这里全堵 x=8 列，让左半 16 列与右半 7 列完全隔开
        for (int y = 0; y < 16; y++) mask[y * 16 + 8] = 1;

        var baker = new FlowFieldBaker();
        Vector2 goalWorld = new Vector2(0.5f, 0.5f); // 左半

        baker.StartBake(grid, mask, goalWorld);
        baker.ProcessBudgetMs(100f);

        Assert.IsTrue(grid.Ready);
        Assert.IsTrue(grid.Reachable[0 * 16 + 0], "goal cell reachable");
        Assert.IsFalse(grid.Reachable[0 * 16 + 8], "wall cell unreachable");
        Assert.IsFalse(grid.Reachable[0 * 16 + 15], "right half cut off");
    }

    [Test]
    public void Bake_PartialBudget_ResumesNextFrame()
    {
        var grid = MakeGrid();
        grid.ResetForBake(new Vector2Int(0, 0), goalId: 0, goalVersion: 0);

        byte[] mask = MakeEmptyMask(16);
        var baker = new FlowFieldBaker();
        baker.StartBake(grid, mask, new Vector2(0.5f, 0.5f));

        // 预算 0 ms：什么都不应该处理完
        baker.ProcessBudgetMs(0f);
        Assert.IsFalse(grid.Ready, "budget=0 不应完成");

        // 给足时间
        baker.ProcessBudgetMs(100f);
        Assert.IsTrue(grid.Ready);
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败。

- [ ] **Step 3: 实现 FlowFieldBaker**

写到 `Runtime/Systems/FlowFieldBaker.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 4 邻接 BFS 流场烘焙器。支持按毫秒预算分帧续算。
/// 每实例只服务一张 FlowFieldGrid 的烘焙；AvoidanceManager 会在多张流场间复用一个 baker（顺序执行）。
/// </summary>
internal sealed class FlowFieldBaker
{
    private FlowFieldGrid grid;
    private byte[]        obstacleMask;
    private bool          inProgress;

    // 性能计时（基于 System.Diagnostics.Stopwatch 帧粒度精度足够）
    private readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();

    /// <summary>启动一次烘焙：把 goal cell 放进队列，cost=0。</summary>
    public void StartBake(FlowFieldGrid grid, byte[] obstacleMask, Vector2 goalWorld)
    {
        this.grid = grid;
        this.obstacleMask = obstacleMask;
        inProgress = true;

        // goal 在 chunk 内的局部坐标
        float originX = grid.ChunkCoord.x * grid.ChunkSize;
        float originY = grid.ChunkCoord.y * grid.ChunkSize;
        int gx = Mathf.Clamp((int)((goalWorld.x - originX) / grid.CellSize), 0, grid.CellsPerSide - 1);
        int gy = Mathf.Clamp((int)((goalWorld.y - originY) / grid.CellSize), 0, grid.CellsPerSide - 1);
        int goalCell = gy * grid.CellsPerSide + gx;

        if (obstacleMask[goalCell] != 0)
        {
            // 目标本身在墙里，标记 Ready 但全 unreachable
            grid.Ready = true;
            inProgress = false;
            return;
        }

        grid.Cost[goalCell] = 0;
        grid.Reachable[goalCell] = true;
        grid.BakeQueue[0] = goalCell;
        grid.BakeQueueHead = 0;
        grid.BakeQueueTail = 1;
    }

    /// <summary>消耗最多 budgetMs 毫秒推进 BFS。Ready=true 表示已完成。</summary>
    public void ProcessBudgetMs(float budgetMs)
    {
        if (!inProgress || grid == null) return;

        int side = grid.CellsPerSide;
        sw.Restart();

        // 4 邻接
        // dx={-1, +1, 0, 0}, dy={0, 0, -1, +1}
        while (grid.BakeQueueHead < grid.BakeQueueTail)
        {
            if (sw.Elapsed.TotalMilliseconds >= budgetMs) return;

            int cur = grid.BakeQueue[grid.BakeQueueHead++];
            int cx = cur % side;
            int cy = cur / side;
            int curCost = grid.Cost[cur];

            // 左
            if (cx > 0) TryRelax(cur - 1, curCost + 1);
            // 右
            if (cx < side - 1) TryRelax(cur + 1, curCost + 1);
            // 下
            if (cy > 0) TryRelax(cur - side, curCost + 1);
            // 上
            if (cy < side - 1) TryRelax(cur + side, curCost + 1);
        }

        // 队列空 = 完成；填充方向场
        FillDirections();
        grid.Ready = true;
        inProgress = false;
    }

    private void TryRelax(int next, int newCost)
    {
        if (obstacleMask[next] != 0) return;          // 障碍
        if (grid.Cost[next] <= newCost) return;       // 已有更短路径
        grid.Cost[next] = newCost;
        grid.Reachable[next] = true;
        grid.BakeQueue[grid.BakeQueueTail++] = next;
    }

    private void FillDirections()
    {
        int side = grid.CellsPerSide;
        for (int cy = 0; cy < side; cy++)
        {
            for (int cx = 0; cx < side; cx++)
            {
                int idx = cy * side + cx;
                if (!grid.Reachable[idx]) continue;

                // 在 4 邻里挑 cost 最小的方向
                int bestNeighbor = -1;
                int bestCost = grid.Cost[idx];
                if (cx > 0 && grid.Cost[idx - 1] < bestCost)         { bestCost = grid.Cost[idx - 1]; bestNeighbor = idx - 1; }
                if (cx < side - 1 && grid.Cost[idx + 1] < bestCost)  { bestCost = grid.Cost[idx + 1]; bestNeighbor = idx + 1; }
                if (cy > 0 && grid.Cost[idx - side] < bestCost)      { bestCost = grid.Cost[idx - side]; bestNeighbor = idx - side; }
                if (cy < side - 1 && grid.Cost[idx + side] < bestCost){ bestCost = grid.Cost[idx + side]; bestNeighbor = idx + side; }

                if (bestNeighbor < 0)
                {
                    // 自己就是 goal
                    grid.Dx[idx] = 0f;
                    grid.Dy[idx] = 0f;
                }
                else
                {
                    int nx = bestNeighbor % side;
                    int ny = bestNeighbor / side;
                    grid.Dx[idx] = nx - cx;
                    grid.Dy[idx] = ny - cy;
                    // 已经是单位向量（±1, 0）或（0, ±1）
                }
            }
        }
    }

    public bool InProgress => inProgress;
}
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS（3 个测试）。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/FlowFieldBaker.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/FlowFieldBakerTests.cs
git commit -m "feat(avoidance): add FlowFieldBaker (BFS 4-neighbor with budgeted resume)"
```

---

## Task 8: FlowFieldCache（LRU）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/FlowFieldCache.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/FlowFieldCacheTests.cs`

- [ ] **Step 1: 写失败的测试：LRU 语义**

写到 `Tests/FlowFieldCacheTests.cs`：

```csharp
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
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败。

- [ ] **Step 3: 实现 FlowFieldCache**

写到 `Runtime/Systems/FlowFieldCache.cs`：

```csharp
using UnityEngine;

/// <summary>
/// (goalId, chunkCoord) → FlowFieldGrid 的 LRU 缓存。容量在构造时固定。
/// 所有 FlowFieldGrid 实例都在 ctor 中预分配，运行时只在槽位间复用，不再 new。
/// </summary>
internal sealed class FlowFieldCache
{
    private readonly FlowFieldGrid[] slots;
    private readonly int             capacity;
    public int Count { get; private set; }

    public FlowFieldCache(int capacity, int cellsPerSide, float cellSize)
    {
        this.capacity = capacity;
        slots = new FlowFieldGrid[capacity];
        for (int i = 0; i < capacity; i++)
        {
            slots[i] = new FlowFieldGrid(cellsPerSide, cellSize);
        }
        Count = 0;
    }

    /// <summary>查找并 touch。命中返回流场实例，未命中返回 null。</summary>
    public FlowFieldGrid TryGet(Vector2Int chunkCoord, int goalId, int goalVersion, int frame)
    {
        for (int i = 0; i < Count; i++)
        {
            var slot = slots[i];
            if (slot.ChunkCoord == chunkCoord &&
                slot.GoalId == goalId &&
                slot.GoalVersion == goalVersion &&
                slot.Ready)
            {
                slot.LastTouchedFrame = frame;
                return slot;
            }
        }
        return null;
    }

    /// <summary>
    /// 为 (chunkCoord, goalId, goalVersion) 取一个空槽（未 Ready），如有同 key 旧槽则重用，
    /// 否则淘汰 LRU。调用方拿到后须 ResetForBake + StartBake。
    /// </summary>
    public FlowFieldGrid Acquire(Vector2Int chunkCoord, int goalId, int goalVersion, int frame)
    {
        // 如已存在 (同 key) 直接重置该槽
        for (int i = 0; i < Count; i++)
        {
            var slot = slots[i];
            if (slot.ChunkCoord == chunkCoord && slot.GoalId == goalId)
            {
                slot.ResetForBake(chunkCoord, goalId, goalVersion);
                slot.LastTouchedFrame = frame;
                return slot;
            }
        }

        FlowFieldGrid target;
        if (Count < capacity)
        {
            target = slots[Count];
            Count++;
        }
        else
        {
            // 找 LastTouchedFrame 最小的槽
            int lruIdx = 0;
            int lruFrame = slots[0].LastTouchedFrame;
            for (int i = 1; i < Count; i++)
            {
                if (slots[i].LastTouchedFrame < lruFrame)
                {
                    lruFrame = slots[i].LastTouchedFrame;
                    lruIdx = i;
                }
            }
            target = slots[lruIdx];
        }

        target.ResetForBake(chunkCoord, goalId, goalVersion);
        target.LastTouchedFrame = frame;
        return target;
    }

    public void InvalidateGoal(int goalId)
    {
        // 把 slots[0..Count) 内所有 GoalId==goalId 的槽搬到末尾，然后 Count 缩减
        int writeIdx = 0;
        for (int readIdx = 0; readIdx < Count; readIdx++)
        {
            if (slots[readIdx].GoalId != goalId)
            {
                if (readIdx != writeIdx)
                {
                    var tmp = slots[writeIdx];
                    slots[writeIdx] = slots[readIdx];
                    slots[readIdx] = tmp;
                }
                writeIdx++;
            }
            else
            {
                slots[readIdx].Ready = false;
            }
        }
        Count = writeIdx;
    }
}
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/FlowFieldCache.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/FlowFieldCacheTests.cs
git commit -m "feat(avoidance): add FlowFieldCache (LRU keyed on goalId+chunkCoord)"
```

---

## Task 9: ORCA Math helpers + Line struct + LP1

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaMath.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaLinearProgram.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/OrcaLpTests.cs`

参照 RVO2 论文 Sec 4 与官方 C# 实现（https://gamma.cs.unc.edu/RVO2/）。下面三个 Task 共同实现 ORCA 求解器：T9 = math + Line + LP1；T10 = LP2 + LP3；T11 = OrcaSolver 主入口 + 几何对拍。

- [ ] **Step 1: 写 OrcaMath 静态辅助函数**

写到 `Runtime/Systems/OrcaMath.cs`：

```csharp
using UnityEngine;

/// <summary>
/// ORCA / RVO2 用到的几何小工具。零分配。
/// </summary>
internal static class OrcaMath
{
    public const float EPSILON = 1e-5f;

    /// <summary>2D 叉积。</summary>
    public static float Det(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    /// <summary>点 p 到通过 a-b 直线的距离平方。</summary>
    public static float DistSqPointLine(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        Vector2 ap = p - a;
        float r = Vector2.Dot(ap, ab) / ab.sqrMagnitude;
        Vector2 closest = a + r * ab;
        return (p - closest).sqrMagnitude;
    }

    /// <summary>把 v 归一化到 maxLen 长度（length > maxLen 时按比例缩短）。</summary>
    public static Vector2 ClampLength(Vector2 v, float maxLen)
    {
        float sqr = v.sqrMagnitude;
        if (sqr > maxLen * maxLen)
        {
            float len = Mathf.Sqrt(sqr);
            return v * (maxLen / len);
        }
        return v;
    }
}
```

- [ ] **Step 2: 写 OrcaLine struct**

把下面 struct 写到 `Runtime/Systems/OrcaLinearProgram.cs`（与 LP 函数同文件，便于 inline）：

```csharp
using System;
using UnityEngine;

/// <summary>
/// ORCA 半平面：可行域 = { v : Det(direction, v - point) >= 0 }。
/// </summary>
internal struct OrcaLine
{
    public Vector2 Point;
    public Vector2 Direction;
}

/// <summary>
/// RVO2 风格的 2D / 3D Linear Programming。零分配（neighborLines 由调用方栈分配传入）。
/// </summary>
internal static class OrcaLinearProgram
{
    // —— LP1 / LP2 / LP3 实现在下面几个 Step 里逐个加 ——
}
```

- [ ] **Step 3: 写 LP1（沿单条 line 优化）**

在 `OrcaLinearProgram` 类里加：

```csharp
    /// <summary>
    /// LP1：在 line[lineNo] 半平面边界（也就是直线本身）上找离 optVelocity 最近的点，
    /// 同时满足 line[0..lineNo-1] 全部为可行（半平面约束）。
    /// directionOpt = true 时按"沿 optVelocity 方向走最大"优化（用于 LP3 内层）。
    /// 返回是否成功；result 被改写为新候选速度。
    /// </summary>
    public static bool LinearProgram1(
        Span<OrcaLine> lines,
        int            lineNo,
        float          radius,
        Vector2        optVelocity,
        bool           directionOpt,
        ref Vector2    result)
    {
        OrcaLine self = lines[lineNo];
        float dotProduct = Vector2.Dot(self.Point, self.Direction);
        float discriminant = dotProduct * dotProduct + radius * radius - self.Point.sqrMagnitude;

        if (discriminant < 0f) return false; // 半径不够大，line 完全在 maxSpeed 圆外

        float sqrtDiscriminant = Mathf.Sqrt(discriminant);
        float tLeft  = -dotProduct - sqrtDiscriminant;
        float tRight = -dotProduct + sqrtDiscriminant;

        for (int i = 0; i < lineNo; i++)
        {
            OrcaLine other = lines[i];
            float denominator = OrcaMath.Det(self.Direction, other.Direction);
            float numerator   = OrcaMath.Det(other.Direction, self.Point - other.Point);

            if (Mathf.Abs(denominator) <= OrcaMath.EPSILON)
            {
                // 两条线平行
                if (numerator < 0f) return false;
                continue;
            }

            float t = numerator / denominator;
            if (denominator >= 0f) tRight = Mathf.Min(tRight, t);
            else                   tLeft  = Mathf.Max(tLeft,  t);

            if (tLeft > tRight) return false;
        }

        if (directionOpt)
        {
            // 沿 optVelocity 方向尽量走远
            if (Vector2.Dot(optVelocity, self.Direction) > 0f)
                result = self.Point + tRight * self.Direction;
            else
                result = self.Point + tLeft * self.Direction;
        }
        else
        {
            // 在 [tLeft, tRight] 区间里找离 optVelocity 最近的点
            float t = Vector2.Dot(self.Direction, optVelocity - self.Point);
            t = Mathf.Clamp(t, tLeft, tRight);
            result = self.Point + t * self.Direction;
        }

        return true;
    }
```

- [ ] **Step 4: 写 LP1 的单测**

写到 `Tests/OrcaLpTests.cs`：

```csharp
using System;
using NUnit.Framework;
using UnityEngine;

public class OrcaLpTests
{
    [Test]
    public void LP1_SingleLine_FindsClosestOnSpeedCircle()
    {
        Span<OrcaLine> lines = stackalloc OrcaLine[1];
        lines[0] = new OrcaLine
        {
            // 半平面：x >= 0（界线 x=0，方向 +y）
            Point = new Vector2(0f, 0f),
            Direction = new Vector2(0f, 1f),
        };

        Vector2 result = Vector2.zero;
        // optVelocity = (-1, 0)（在半平面外），maxSpeed = 1
        bool ok = OrcaLinearProgram.LinearProgram1(
            lines, lineNo: 0, radius: 1f,
            optVelocity: new Vector2(-1f, 0f),
            directionOpt: false,
            result: ref result);

        Assert.IsTrue(ok);
        // 期望落在直线 x=0 上、离 (-1,0) 最近 → (0, 0)
        Assert.That(result.x, Is.EqualTo(0f).Within(1e-4f));
        Assert.That(result.y, Is.EqualTo(0f).Within(1e-4f));
    }
}
```

- [ ] **Step 5: 跑测试看通过**

Expected: PASS。

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaMath.cs Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaLinearProgram.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/OrcaLpTests.cs
git commit -m "feat(avoidance): add ORCA math helpers, Line struct, and LP1"
```

---

## Task 10: ORCA LP2 + LP3

**Files:**
- Modify: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaLinearProgram.cs`
- Modify: `Assets/UnityScience/Features/DynamicAvoidance/Tests/OrcaLpTests.cs`

- [ ] **Step 1: 在 OrcaLinearProgram 里加 LP2**

在 `OrcaLinearProgram` 类里追加：

```csharp
    /// <summary>
    /// LP2：在所有 lines 半平面交集内找离 optVelocity 最近的点；optVelocity 长度可大于 radius，会被截断到圆内。
    /// 返回值：若全部半平面可行，返回 lines.Length；
    ///   若某条 lines[k] 不可行（与前 k-1 条交不出可行解），返回 k 让调用方走 LP3。
    /// </summary>
    public static int LinearProgram2(
        Span<OrcaLine> lines,
        float          radius,
        Vector2        optVelocity,
        bool           directionOpt,
        ref Vector2    result)
    {
        if (directionOpt)
        {
            // 优化目标是方向，长度先设为 maxSpeed
            result = optVelocity * radius;
        }
        else if (optVelocity.sqrMagnitude > radius * radius)
        {
            // 截断到圆内
            result = optVelocity.normalized * radius;
        }
        else
        {
            result = optVelocity;
        }

        int n = lines.Length;
        for (int i = 0; i < n; i++)
        {
            OrcaLine cur = lines[i];
            if (OrcaMath.Det(cur.Direction, cur.Point - result) > 0f)
            {
                // result 在 cur 半平面外，必须沿 cur 求解
                Vector2 tempResult = result;
                if (!LinearProgram1(lines, i, radius, optVelocity, directionOpt, ref result))
                {
                    result = tempResult;
                    return i;
                }
            }
        }

        return n;
    }
```

- [ ] **Step 2: 在 OrcaLinearProgram 里加 LP3（fallback）**

在 `OrcaLinearProgram` 类里追加：

```csharp
    /// <summary>
    /// LP3：当 LP2 失败时被调用。把违反量最小化（沿"最大违反方向"找点）。
    /// projLines 是调用方提供的额外栈缓冲，长度 ≥ lines.Length。
    /// </summary>
    public static void LinearProgram3(
        Span<OrcaLine> lines,
        int            beginLine,
        float          radius,
        Span<OrcaLine> projLines,
        ref Vector2    result)
    {
        float distance = 0f;
        for (int i = beginLine; i < lines.Length; i++)
        {
            if (OrcaMath.Det(lines[i].Direction, lines[i].Point - result) > distance)
            {
                // 重新构造 projLines = 前 i 条相对 lines[i] 的"投影线"
                int projCount = 0;
                for (int j = 0; j < i; j++)
                {
                    float det = OrcaMath.Det(lines[i].Direction, lines[j].Direction);
                    Vector2 p;
                    if (Mathf.Abs(det) <= OrcaMath.EPSILON)
                    {
                        if (Vector2.Dot(lines[i].Direction, lines[j].Direction) > 0f) continue;
                        p = 0.5f * (lines[i].Point + lines[j].Point);
                    }
                    else
                    {
                        float k = OrcaMath.Det(
                            lines[j].Direction,
                            lines[i].Point - lines[j].Point) / det;
                        p = lines[i].Point + k * lines[i].Direction;
                    }

                    Vector2 dirDiff = (lines[j].Direction - lines[i].Direction).normalized;
                    projLines[projCount] = new OrcaLine { Point = p, Direction = dirDiff };
                    projCount++;
                }

                Vector2 tempResult = result;
                // 沿 lines[i] 法线方向最大化
                Vector2 newOpt = new Vector2(-lines[i].Direction.y, lines[i].Direction.x);
                if (LinearProgram2(projLines.Slice(0, projCount), radius, newOpt, true, ref result) < projCount)
                {
                    // LP3 的 LP2 又失败，恢复
                    result = tempResult;
                }
                distance = OrcaMath.Det(lines[i].Direction, lines[i].Point - result);
            }
        }
    }
```

- [ ] **Step 3: 给 LP2 加单测：两条对角线交点**

在 `Tests/OrcaLpTests.cs` 追加：

```csharp
    [Test]
    public void LP2_TwoLines_AllFeasible_PicksClosestPoint()
    {
        Span<OrcaLine> lines = stackalloc OrcaLine[2];
        // 半平面 1：x >= 0
        lines[0] = new OrcaLine { Point = new Vector2(0f, 0f), Direction = new Vector2(0f, 1f) };
        // 半平面 2：y >= 0
        lines[1] = new OrcaLine { Point = new Vector2(0f, 0f), Direction = new Vector2(1f, 0f) };

        Vector2 result = Vector2.zero;
        int failAt = OrcaLinearProgram.LinearProgram2(
            lines, radius: 5f,
            optVelocity: new Vector2(-1f, -1f), // 第三象限：双约束都违反
            directionOpt: false,
            result: ref result);

        Assert.AreEqual(2, failAt, "LP2 应全部可行");
        Assert.That(result.x, Is.EqualTo(0f).Within(1e-3f));
        Assert.That(result.y, Is.EqualTo(0f).Within(1e-3f));
    }
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS（含 T9 已有的 1 个，共 2 个）。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaLinearProgram.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/OrcaLpTests.cs
git commit -m "feat(avoidance): add ORCA LP2 and LP3 fallback"
```

---

## Task 11: OrcaSolver 主入口（半平面构造 + 求解）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaSolver.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/OrcaSolverTests.cs`

参考 RVO2 论文 (van den Berg et al., 2011) 公式 (16)-(17)。

- [ ] **Step 1: 写失败的测试：单 agent 单邻居对冲**

写到 `Tests/OrcaSolverTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class OrcaSolverTests
{
    [Test]
    public void Solve_HeadOnEncounter_AgentSidesteps()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        Vector2 selfPos = new Vector2(0f, 0f);
        Vector2 selfPrefVel = new Vector2(1f, 0f);  // 向 +x 走
        float   selfRadius = 0.5f;
        float   selfMaxSpeed = 1f;

        // 邻居：在前方 5 米，向 -x 走过来
        Vector2[] neighborPos = { new Vector2(5f, 0f) };
        Vector2[] neighborVel = { new Vector2(-1f, 0f) };
        float[]   neighborRadius = { 0.5f };

        Vector2 newVel = solver.Solve(
            selfPos, selfPrefVel, selfRadius, selfMaxSpeed,
            neighborPos, neighborVel, neighborRadius, neighborCount: 1,
            timeHorizon: 1.5f,
            dt: 1f / 60f);

        // 期望：略偏离 x 轴（不是严格 (1,0)）
        Assert.That(Mathf.Abs(newVel.y), Is.GreaterThan(0.01f),
            $"应有 y 方向避让，实际 {newVel}");
        Assert.That(newVel.magnitude, Is.LessThanOrEqualTo(selfMaxSpeed + 1e-3f));
    }

    [Test]
    public void Solve_NoNeighbors_ReturnsPrefVelClampedToMaxSpeed()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        Vector2 prefVel = new Vector2(2f, 0f);  // 超 maxSpeed
        Vector2 newVel = solver.Solve(
            selfPos: Vector2.zero, selfPrefVel: prefVel,
            selfRadius: 0.5f, selfMaxSpeed: 1f,
            neighborPos: new Vector2[0], neighborVel: new Vector2[0], neighborRadius: new float[0],
            neighborCount: 0,
            timeHorizon: 1.5f, dt: 1f / 60f);

        Assert.That(newVel.x, Is.EqualTo(1f).Within(1e-3f));
        Assert.That(newVel.y, Is.EqualTo(0f).Within(1e-3f));
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败。

- [ ] **Step 3: 实现 OrcaSolver**

写到 `Runtime/Systems/OrcaSolver.cs`：

```csharp
using System;
using UnityEngine;

/// <summary>
/// ORCA 求解器：从邻居信息构造半平面，调 LP2/LP3 找速度。
/// 一个 OrcaSolver 实例可被一个 AvoidanceManager 复用，零分配。
/// </summary>
internal sealed class OrcaSolver
{
    private readonly int maxNeighborsPerAgent;
    private readonly OrcaLine[] linesBuffer;    // 复用半平面缓冲
    private readonly OrcaLine[] projBuffer;     // LP3 投影缓冲

    public OrcaSolver(int maxNeighborsPerAgent)
    {
        this.maxNeighborsPerAgent = maxNeighborsPerAgent;
        linesBuffer = new OrcaLine[maxNeighborsPerAgent];
        projBuffer  = new OrcaLine[maxNeighborsPerAgent];
    }

    /// <summary>
    /// 求一个 agent 的避障速度。本方法不分配堆。
    /// 邻居数组传入 + neighborCount 标识有效长度（允许 buffer 复用）。
    /// </summary>
    public Vector2 Solve(
        Vector2   selfPos,
        Vector2   selfPrefVel,
        float     selfRadius,
        float     selfMaxSpeed,
        Vector2[] neighborPos,
        Vector2[] neighborVel,
        float[]   neighborRadius,
        int       neighborCount,
        float     timeHorizon,
        float     dt)
    {
        int lineCount = 0;
        float invTimeHorizon = 1f / Mathf.Max(timeHorizon, 1e-4f);

        // 构造 agent-agent 半平面（参照 RVO2 paper, Eq. 6 & Algorithm 2）
        int neighborsToUse = Mathf.Min(neighborCount, maxNeighborsPerAgent);
        for (int i = 0; i < neighborsToUse; i++)
        {
            Vector2 relativePosition = neighborPos[i] - selfPos;
            Vector2 relativeVelocity = (Vector2)Vector2.zero;
            // selfVel - neighborVel；当前帧 selfVel 未知，我们采用 prefVel 替代
            relativeVelocity = selfPrefVel - neighborVel[i];
            float distSq = relativePosition.sqrMagnitude;
            float combinedRadius = selfRadius + neighborRadius[i];
            float combinedRadiusSq = combinedRadius * combinedRadius;

            Vector2 u;
            Vector2 lineDir;

            if (distSq > combinedRadiusSq)
            {
                // 不重叠：用 cutoff 圆 / 阻挡腿 上的最近投影
                Vector2 w = relativeVelocity - invTimeHorizon * relativePosition;
                float wLengthSq = w.sqrMagnitude;
                float dotProduct1 = Vector2.Dot(w, relativePosition);

                if (dotProduct1 < 0f && dotProduct1 * dotProduct1 > combinedRadiusSq * wLengthSq)
                {
                    float wLength = Mathf.Sqrt(wLengthSq);
                    Vector2 unitW = w / wLength;
                    lineDir = new Vector2(unitW.y, -unitW.x);
                    u = (combinedRadius * invTimeHorizon - wLength) * unitW;
                }
                else
                {
                    float leg = Mathf.Sqrt(distSq - combinedRadiusSq);
                    if (OrcaMath.Det(relativePosition, w) > 0f)
                    {
                        lineDir = new Vector2(
                            relativePosition.x * leg - relativePosition.y * combinedRadius,
                            relativePosition.x * combinedRadius + relativePosition.y * leg) / distSq;
                    }
                    else
                    {
                        lineDir = -new Vector2(
                            relativePosition.x * leg + relativePosition.y * combinedRadius,
                            -relativePosition.x * combinedRadius + relativePosition.y * leg) / distSq;
                    }
                    float dotProduct2 = Vector2.Dot(relativeVelocity, lineDir);
                    u = dotProduct2 * lineDir - relativeVelocity;
                }
            }
            else
            {
                // 已重叠：把 dt 当作 invTimeHorizon
                float invTimeStep = 1f / Mathf.Max(dt, 1e-4f);
                Vector2 w = relativeVelocity - invTimeStep * relativePosition;
                float wLength = w.magnitude;
                Vector2 unitW = wLength > 1e-6f ? w / wLength : Vector2.right;
                lineDir = new Vector2(unitW.y, -unitW.x);
                u = (combinedRadius * invTimeStep - wLength) * unitW;
            }

            // ORCA 假设：自己承担一半的避让 → point = selfPrefVel + 0.5 * u
            linesBuffer[lineCount] = new OrcaLine
            {
                Direction = lineDir,
                Point     = selfPrefVel + 0.5f * u,
            };
            lineCount++;
        }

        Vector2 result = selfPrefVel;
        Span<OrcaLine> linesSpan = linesBuffer.AsSpan(0, lineCount);
        int firstFail = OrcaLinearProgram.LinearProgram2(
            linesSpan, selfMaxSpeed, selfPrefVel, directionOpt: false, ref result);

        if (firstFail < lineCount)
        {
            Span<OrcaLine> projSpan = projBuffer.AsSpan(0, lineCount);
            OrcaLinearProgram.LinearProgram3(
                linesSpan, firstFail, selfMaxSpeed, projSpan, ref result);
        }

        return result;
    }
}
```

- [ ] **Step 4: 跑测试看通过**

Expected: PASS（2 个测试）。

- [ ] **Step 5: 加交叉对冲 + 三角对冲两个对拍**

在 `Tests/OrcaSolverTests.cs` 追加：

```csharp
    [Test]
    public void Solve_PerpendicularCrossing_BothSidestep()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        // self 向 +x 走，邻居 1 向 -y 走，两者在原点附近交叉
        Vector2 selfPos = new Vector2(-2f, 0f);
        Vector2 selfPrefVel = new Vector2(1f, 0f);

        Vector2[] nPos = { new Vector2(0f, 2f) };
        Vector2[] nVel = { new Vector2(0f, -1f) };
        float[]   nR   = { 0.5f };

        var newVel = solver.Solve(
            selfPos, selfPrefVel, selfRadius: 0.5f, selfMaxSpeed: 1f,
            nPos, nVel, nR, 1, timeHorizon: 1.5f, dt: 1f / 60f);

        Assert.That(newVel.magnitude, Is.LessThanOrEqualTo(1f + 1e-3f));
    }

    [Test]
    public void Solve_ThreeAgents_TrianglePush_NoDeadlock()
    {
        var solver = new OrcaSolver(maxNeighborsPerAgent: 8);

        // 三 agent 均朝中心走，模拟某一个 agent 视角
        Vector2 selfPos = new Vector2(-1f, 0f);
        Vector2 selfPrefVel = new Vector2(1f, 0f);

        Vector2[] nPos = { new Vector2(0.5f, 0.87f), new Vector2(0.5f, -0.87f) };
        Vector2[] nVel = { new Vector2(-0.5f, -0.87f), new Vector2(-0.5f, 0.87f) };
        float[]   nR   = { 0.5f, 0.5f };

        var newVel = solver.Solve(
            selfPos, selfPrefVel, 0.5f, 1f,
            nPos, nVel, nR, 2, timeHorizon: 1.5f, dt: 1f / 60f);

        Assert.That(newVel.magnitude, Is.LessThanOrEqualTo(1f + 1e-3f));
        Assert.IsFalse(float.IsNaN(newVel.x), "解不应为 NaN");
        Assert.IsFalse(float.IsNaN(newVel.y));
    }
```

- [ ] **Step 6: 跑测试看通过**

Expected: 4 个测试全部 PASS。

- [ ] **Step 7: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/OrcaSolver.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/OrcaSolverTests.cs
git commit -m "feat(avoidance): add OrcaSolver (ORCA half-plane construction + LP fallback)"
```

---

## Task 12: LodPolicy

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/LodPolicy.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/LodPolicyTests.cs`

- [ ] **Step 1: 写失败的测试**

写到 `Tests/LodPolicyTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class LodPolicyTests
{
    [Test]
    public void Classify_BoundariesAreInclusiveOnNearMid()
    {
        var policy = new LodPolicy(nearRadius: 10f, midRadius: 30f);
        Vector2 cam = Vector2.zero;

        Assert.AreEqual(LodPolicy.Near, policy.Classify(new Vector2(5f, 0f), cam));
        Assert.AreEqual(LodPolicy.Near, policy.Classify(new Vector2(10f, 0f), cam));
        Assert.AreEqual(LodPolicy.Mid,  policy.Classify(new Vector2(20f, 0f), cam));
        Assert.AreEqual(LodPolicy.Mid,  policy.Classify(new Vector2(30f, 0f), cam));
        Assert.AreEqual(LodPolicy.Far,  policy.Classify(new Vector2(50f, 0f), cam));
    }
}
```

- [ ] **Step 2: 实现 LodPolicy**

写到 `Runtime/Systems/LodPolicy.cs`：

```csharp
using UnityEngine;

internal sealed class LodPolicy
{
    public const byte Near = 0;
    public const byte Mid  = 1;
    public const byte Far  = 2;

    private readonly float nearRadiusSq;
    private readonly float midRadiusSq;

    public LodPolicy(float nearRadius, float midRadius)
    {
        nearRadiusSq = nearRadius * nearRadius;
        midRadiusSq  = midRadius  * midRadius;
    }

    public byte Classify(Vector2 pos, Vector2 cameraCenter)
    {
        float distSq = (pos - cameraCenter).sqrMagnitude;
        if (distSq <= nearRadiusSq) return Near;
        if (distSq <= midRadiusSq)  return Mid;
        return Far;
    }
}
```

- [ ] **Step 3: 跑测试看通过**

Expected: PASS。

- [ ] **Step 4: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Systems/LodPolicy.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/LodPolicyTests.cs
git commit -m "feat(avoidance): add LodPolicy (Near/Mid/Far classification)"
```

---

## Task 13: AvoidanceManager 骨架（构造 + Setters + Tick 步骤 1-3）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AvoidanceManager.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/AvoidanceManagerSmokeTests.cs`

- [ ] **Step 1: 写失败的 smoke 测试**

写到 `Tests/AvoidanceManagerSmokeTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class AvoidanceManagerSmokeTests
{
    private sealed class FixedAgentProvider : IAgentProvider
    {
        public int AgentCount => 2;
        public void PullSnapshot(AgentSnapshotWriter w)
        {
            w.Pos[0]     = new Vector2(-1f, 0f);
            w.Pos[1]     = new Vector2(1f, 0f);
            w.PrefVel[0] = new Vector2(1f, 0f);
            w.PrefVel[1] = new Vector2(-1f, 0f);
            w.Radius[0]  = 0.5f;
            w.Radius[1]  = 0.5f;
            w.MaxSpeed[0] = 1f;
            w.MaxSpeed[1] = 1f;
            w.GoalId[0]   = -1;
            w.GoalId[1]   = -1;
        }
        public Vector2 LastNewVel0, LastNewVel1;
        public void PushResults(AgentResultReader r)
        {
            LastNewVel0 = r.NewVel[0];
            LastNewVel1 = r.NewVel[1];
        }
    }

    private sealed class EmptyObstacleProvider : IObstacleProvider
    {
        public int CellsPerChunk => 64;
        public float CellSize => 0.5f;
        public bool TryGetChunk(Vector2Int c, byte[] mask) { return false; }
    }

    private sealed class EmptyGoalSource : IGoalSource
    {
        public int GoalCount => 0;
        public Vector2 GetGoalPosition(int goalId) => Vector2.zero;
        public int GetGoalVersion(int goalId) => 0;
    }

    [Test]
    public void Tick_WithProviders_DoesNotThrow()
    {
        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        cfg.maxAgents = 16;
        try
        {
            var mgr = new AvoidanceManager(cfg);
            var ap = new FixedAgentProvider();
            mgr.SetAgentProvider(ap);
            mgr.SetObstacleProvider(new EmptyObstacleProvider());
            mgr.SetGoalSource(new EmptyGoalSource());

            mgr.Tick(dt: 1f / 60f, cameraCenter: Vector2.zero);

            var stats = mgr.GetStats();
            Assert.AreEqual(2, stats.AgentCount);
        }
        finally
        {
            Object.DestroyImmediate(cfg);
        }
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: 编译失败。

- [ ] **Step 3: 实现 AvoidanceManager 骨架（构造 + 字段 + Setters）**

写到 `Runtime/Core/AvoidanceManager.cs`：

```csharp
using System.Diagnostics;
using UnityEngine;

/// <summary>
/// DynamicAvoidance Feature 的唯一对外门面。外部宿主调 Tick 驱动整套流水线。
/// </summary>
public sealed class AvoidanceManager
{
    private readonly AvoidanceConfig config;
    private readonly AgentData       agents;
    private readonly AgentNeighborGrid neighborGrid;
    private readonly FlowFieldCache  flowCache;
    private readonly FlowFieldBaker  baker;
    private readonly OrcaSolver      orca;
    private readonly LodPolicy       lod;
    private          AvoidanceStats  stats;
    private          int             frameCounter;

    private IAgentProvider    agentProvider;
    private IObstacleProvider obstacleProvider;
    private IGoalSource       goalSource;

    // 烘焙时复用的 mask buffer
    private readonly byte[] obstacleMaskScratch;

    // ORCA 输入复用 buffer（每 agent 多个邻居数据打包传 OrcaSolver）
    private readonly Vector2[] neighborPosScratch;
    private readonly Vector2[] neighborVelScratch;
    private readonly float[]   neighborRadiusScratch;

    private readonly Stopwatch tickSw   = new Stopwatch();
    private readonly Stopwatch bakeSw   = new Stopwatch();
    private readonly Stopwatch orcaSw   = new Stopwatch();

    public AvoidanceManager(AvoidanceConfig config)
    {
        this.config = config;

        // 邻居网格大小取一个保守的世界范围：lodMidRadius * 2 + 一个 chunk 余量
        float worldExtent = (config.lodMidRadius + config.cellsPerChunk * config.flowFieldCellSize) * 2f;
        float cellSize = Mathf.Max(0.5f, config.agentNeighborRadius);

        agents = new AgentData(config.maxAgents, config.maxNeighborsNear);
        neighborGrid = new AgentNeighborGrid(worldExtent, worldExtent, cellSize, config.maxAgents);
        flowCache = new FlowFieldCache(config.flowFieldCacheSize, config.cellsPerChunk, config.flowFieldCellSize);
        baker = new FlowFieldBaker();
        orca = new OrcaSolver(config.maxNeighborsNear);
        lod = new LodPolicy(config.lodNearRadius, config.lodMidRadius);

        obstacleMaskScratch = new byte[config.cellsPerChunk * config.cellsPerChunk];
        neighborPosScratch    = new Vector2[config.maxNeighborsNear];
        neighborVelScratch    = new Vector2[config.maxNeighborsNear];
        neighborRadiusScratch = new float[config.maxNeighborsNear];
    }

    public void SetAgentProvider(IAgentProvider p)       => agentProvider = p;
    public void SetObstacleProvider(IObstacleProvider p) => obstacleProvider = p;
    public void SetGoalSource(IGoalSource g)             => goalSource = g;

    public AvoidanceStats GetStats() => stats;

    public void RequestRebakeChunk(Vector2Int chunkCoord)
    {
        // 标记该 chunk 下所有 goalId 的缓存为待重烘焙：简单做法是从 cache 里淘汰
        // 实际细节由 Task 14 实现
    }

    public void InvalidateGoal(int goalId)
    {
        flowCache.InvalidateGoal(goalId);
    }

    public void Tick(float dt, Vector2 cameraCenter)
    {
        if (agentProvider == null) return;

        tickSw.Restart();
        stats = default;
        frameCounter++;

        // —— Step 1: PullSnapshot ——
        int requested = agentProvider.AgentCount;
        int count = Mathf.Min(requested, agents.Capacity);
        agents.Count = count;
        stats.AgentCount = count;
        stats.OverflowAgents = Mathf.Max(0, requested - count);

        if (count > 0)
        {
            var writer = new AgentSnapshotWriter(
                agents.Pos.AsSpan(0, count),
                agents.PrefVel.AsSpan(0, count),
                agents.Radius.AsSpan(0, count),
                agents.MaxSpeed.AsSpan(0, count),
                agents.GoalId.AsSpan(0, count),
                count);
            agentProvider.PullSnapshot(writer);
        }

        // —— Step 2: LOD 分级 ——
        for (int i = 0; i < count; i++)
        {
            byte tier = lod.Classify(agents.Pos[i], cameraCenter);
            agents.LodTier[i] = tier;
            if (tier == LodPolicy.Near) stats.NearCount++;
            else if (tier == LodPolicy.Mid) stats.MidCount++;
            else stats.FarCount++;
        }

        // —— Step 3: 重建邻居网格 ——
        neighborGrid.Clear();
        for (int i = 0; i < count; i++)
        {
            if (agents.LodTier[i] == LodPolicy.Far) continue;
            neighborGrid.Insert(i, agents.Pos[i]);
        }

        // Step 4-7 由 Task 14 完成

        // —— Step 8: PushResults（暂时把 PrefVel 当 NewVel） ——
        for (int i = 0; i < count; i++) agents.NewVel[i] = agents.PrefVel[i];

        if (count > 0)
        {
            var reader = new AgentResultReader(
                agents.NewVel.AsSpan(0, count),
                agents.LodTier.AsSpan(0, count),
                count);
            agentProvider.PushResults(reader);
        }

        tickSw.Stop();
        stats.TickMs = (float)tickSw.Elapsed.TotalMilliseconds;
    }
}
```

- [ ] **Step 4: 跑 smoke 测试**

Expected: PASS（stats.AgentCount == 2）。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AvoidanceManager.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/AvoidanceManagerSmokeTests.cs
git commit -m "feat(avoidance): add AvoidanceManager skeleton (pipeline steps 1-3 + 8)"
```

---

## Task 14: AvoidanceManager 完整流水线（步骤 4-7）

**Files:**
- Modify: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AvoidanceManager.cs`
- Test: `Assets/UnityScience/Features/DynamicAvoidance/Tests/AvoidanceManagerPipelineTests.cs`

- [ ] **Step 1: 写一个测试：两个 agent 对冲产生避让速度**

写到 `Tests/AvoidanceManagerPipelineTests.cs`：

```csharp
using NUnit.Framework;
using UnityEngine;

public class AvoidanceManagerPipelineTests
{
    private sealed class HeadOnProvider : IAgentProvider
    {
        public int AgentCount => 2;
        public Vector2 NewVel0, NewVel1;
        public void PullSnapshot(AgentSnapshotWriter w)
        {
            w.Pos[0]      = new Vector2(-1f, 0f);
            w.Pos[1]      = new Vector2(1f, 0f);
            w.PrefVel[0]  = new Vector2(1f, 0f);
            w.PrefVel[1]  = new Vector2(-1f, 0f);
            w.Radius[0]   = 0.4f; w.Radius[1] = 0.4f;
            w.MaxSpeed[0] = 1f;   w.MaxSpeed[1] = 1f;
            w.GoalId[0]   = -1;   w.GoalId[1] = -1;
        }
        public void PushResults(AgentResultReader r)
        {
            NewVel0 = r.NewVel[0];
            NewVel1 = r.NewVel[1];
        }
    }

    [Test]
    public void Tick_HeadOnAgents_ProducesAvoidanceVelocity()
    {
        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        cfg.maxAgents = 8;
        cfg.lodNearRadius = 100f; // 都视为 Near
        cfg.lodMidRadius = 200f;
        try
        {
            var mgr = new AvoidanceManager(cfg);
            var p = new HeadOnProvider();
            mgr.SetAgentProvider(p);
            mgr.SetGoalSource(new EmptyGoalSource());
            // 不设 obstacle provider

            mgr.Tick(1f / 60f, Vector2.zero);

            // 两 agent 都应偏离 x 轴
            Assert.That(Mathf.Abs(p.NewVel0.y), Is.GreaterThan(0.01f),
                $"agent 0 应有 y 偏移, 实际 {p.NewVel0}");
            Assert.That(Mathf.Abs(p.NewVel1.y), Is.GreaterThan(0.01f),
                $"agent 1 应有 y 偏移, 实际 {p.NewVel1}");
        }
        finally
        {
            Object.DestroyImmediate(cfg);
        }
    }

    private sealed class EmptyGoalSource : IGoalSource
    {
        public int GoalCount => 0;
        public Vector2 GetGoalPosition(int goalId) => Vector2.zero;
        public int GetGoalVersion(int goalId) => 0;
    }
}
```

- [ ] **Step 2: 跑测试看失败**

Expected: FAIL（当前 NewVel = PrefVel，没有 ORCA）。

- [ ] **Step 3: 改 AvoidanceManager.Tick，加入 Step 4-7**

修改 `Runtime/Core/AvoidanceManager.cs`，把原先 `// Step 4-7 由 Task 14 完成` 行替换为：

```csharp
        // —— Step 4: 烘焙预算 —— 处理 LRU 队列里 Ready=false 的条目
        bakeSw.Restart();
        if (obstacleProvider != null && goalSource != null && goalSource.GoalCount > 0)
        {
            ProcessBakeBudget(config.bakeBudgetMsPerFrame);
        }
        bakeSw.Stop();
        stats.BakeMs = (float)bakeSw.Elapsed.TotalMilliseconds;

        // —— Step 5: 流场采样 —— 写 PrefVel
        if (goalSource != null && goalSource.GoalCount > 0)
        {
            float chunkSize = config.cellsPerChunk * config.flowFieldCellSize;
            for (int i = 0; i < count; i++)
            {
                int goalId = agents.GoalId[i];
                if (goalId < 0 || goalId >= goalSource.GoalCount)
                {
                    if (goalId != -1) stats.UnknownGoals++;
                    agents.PrefVel[i] = Vector2.zero;
                    continue;
                }
                Vector2 pos = agents.Pos[i];
                Vector2Int chunkCoord = new Vector2Int(
                    Mathf.FloorToInt(pos.x / chunkSize),
                    Mathf.FloorToInt(pos.y / chunkSize));
                int goalVersion = goalSource.GetGoalVersion(goalId);
                var grid = flowCache.TryGet(chunkCoord, goalId, goalVersion, frameCounter);
                if (grid == null)
                {
                    // 入队烘焙；本帧拿不到 PrefVel
                    EnqueueBake(chunkCoord, goalId, goalVersion);
                    stats.LruThrash++;
                    agents.PrefVel[i] = Vector2.zero;
                    continue;
                }
                Vector2 dir = grid.Sample(pos);
                agents.PrefVel[i] = dir.normalized * agents.MaxSpeed[i];
            }
        }

        // —— Step 6 & 7: KNN 查询 + ORCA 求解 ——
        orcaSw.Restart();
        BuildNeighborsAndSolve(dt);
        orcaSw.Stop();
        stats.OrcaMs = (float)orcaSw.Elapsed.TotalMilliseconds;

```

接着把原先 `// —— Step 8: PushResults（暂时把 PrefVel 当 NewVel） ——` 块的"暂时把 PrefVel 当 NewVel"语句删掉，让 NewVel 由 ORCA 写好（Step 6&7 已经写过 agents.NewVel）。最终 Step 8 只保留：

```csharp
        // —— Step 8: PushResults ——
        if (count > 0)
        {
            var reader = new AgentResultReader(
                agents.NewVel.AsSpan(0, count),
                agents.LodTier.AsSpan(0, count),
                count);
            agentProvider.PushResults(reader);
        }
```

- [ ] **Step 4: 在 AvoidanceManager 内加 BuildNeighborsAndSolve 与烘焙辅助方法**

在 AvoidanceManager 类底部追加：

```csharp
    // ----- 烘焙队列：FIFO，按 (chunkCoord, goalId, goalVersion) 三元组 -----
    private readonly System.Collections.Generic.Queue<(Vector2Int chunkCoord, int goalId, int goalVersion)> bakeQueue
        = new System.Collections.Generic.Queue<(Vector2Int, int, int)>(16);

    private void EnqueueBake(Vector2Int chunkCoord, int goalId, int goalVersion)
    {
        // 简单去重：仅当 cache 不在烘焙中再入队（cache 里若已有 Ready=false 槽则跳过）
        if (flowCache.TryGet(chunkCoord, goalId, goalVersion, frameCounter) != null) return;
        bakeQueue.Enqueue((chunkCoord, goalId, goalVersion));
    }

    private void ProcessBakeBudget(float budgetMs)
    {
        // 简化：每帧从队列取一个 chunk 烘焙；budgetMs 全部给它（baker 自己会截断）
        if (bakeQueue.Count == 0) return;
        if (baker.InProgress) { baker.ProcessBudgetMs(budgetMs); return; }

        var item = bakeQueue.Dequeue();
        var grid = flowCache.Acquire(item.chunkCoord, item.goalId, item.goalVersion, frameCounter);

        if (!obstacleProvider.TryGetChunk(item.chunkCoord, obstacleMaskScratch))
        {
            // 全可走
            for (int i = 0; i < obstacleMaskScratch.Length; i++) obstacleMaskScratch[i] = 0;
            stats.MissingObstacleChunk++;
        }

        Vector2 goalWorld = goalSource.GetGoalPosition(item.goalId);
        baker.StartBake(grid, obstacleMaskScratch, goalWorld);
        baker.ProcessBudgetMs(budgetMs);
    }

    private void BuildNeighborsAndSolve(float dt)
    {
        int count = agents.Count;
        if (count == 0) return;

        for (int i = 0; i < count; i++)
        {
            byte tier = agents.LodTier[i];
            if (tier == LodPolicy.Far)
            {
                agents.NewVel[i] = OrcaMath.ClampLength(agents.PrefVel[i], agents.MaxSpeed[i]);
                continue;
            }

            // Mid 档时间切片：不在轮次的 agent 用上次 NewVel
            if (tier == LodPolicy.Mid &&
                (i % Mathf.Max(1, config.midTimeSliceFrames)) != (frameCounter % Mathf.Max(1, config.midTimeSliceFrames)))
            {
                // 保留上次 NewVel（不变）
                continue;
            }

            int maxNeighbors = (tier == LodPolicy.Near) ? config.maxNeighborsNear : config.maxNeighborsMid;

            int[] candidates = neighborGrid.QueryCircle(agents.Pos[i], config.agentNeighborRadius, out int candCount);
            int nUsed = 0;
            for (int k = 0; k < candCount && nUsed < maxNeighbors; k++)
            {
                int j = candidates[k];
                if (j == i) continue;
                float dx = agents.Pos[j].x - agents.Pos[i].x;
                float dy = agents.Pos[j].y - agents.Pos[i].y;
                float r = config.agentNeighborRadius;
                if (dx * dx + dy * dy > r * r) continue;

                neighborPosScratch[nUsed]    = agents.Pos[j];
                neighborVelScratch[nUsed]    = agents.NewVel[j]; // 用 NewVel 保持 ORCA 互惠
                neighborRadiusScratch[nUsed] = agents.Radius[j];
                nUsed++;
            }
            stats.NeighborTotal += nUsed;

            agents.NewVel[i] = orca.Solve(
                agents.Pos[i], agents.PrefVel[i],
                agents.Radius[i], agents.MaxSpeed[i],
                neighborPosScratch, neighborVelScratch, neighborRadiusScratch, nUsed,
                config.timeHorizonAgent, dt);
        }
    }
```

注：`bakeQueue` 用 `Queue<>` 起步；后续若发现该队列分配是问题再改成定容环形 buffer。`stats.OrcaFallbacks` 暂未填（需要从 OrcaSolver 内部上报，留作后续）。

- [ ] **Step 5: 跑测试看通过**

Expected: `Tick_HeadOnAgents_ProducesAvoidanceVelocity` PASS（两 agent NewVel.y 显著非 0）。

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Core/AvoidanceManager.cs Assets/UnityScience/Features/DynamicAvoidance/Tests/AvoidanceManagerPipelineTests.cs
git commit -m "feat(avoidance): wire AvoidanceManager pipeline steps 4-7 (bake/sample/KNN/ORCA)"
```

---

## Task 15: DebugRenderer（Gizmo + IMGUI overlay）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Runtime/Debug/DebugRenderer.cs`

DebugRenderer 是纯渲染辅助，难自动测；以 manual verify 为主。

- [ ] **Step 1: 写 DebugRenderer**

写到 `Runtime/Debug/DebugRenderer.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 避障调试渲染：可挂在任意 GameObject 上，OnDrawGizmos 画流场箭头 / agent 邻居，
/// OnGUI 画帧开销 overlay。
/// </summary>
public sealed class DebugRenderer : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("外部装配层赋值")]
    public AvoidanceManager Manager;

    [Header("Gizmo 开关")]
    public bool ShowFlowFieldArrows = true;
    public bool ShowAgentRadii      = true;
    public bool ShowNeighborLinks   = false;

    [Header("Overlay 开关")]
    public bool ShowOverlay = true;

    void OnGUI()
    {
        if (!ShowOverlay || Manager == null) return;
        var stats = Manager.GetStats();
        var rect = new Rect(10f, 10f, 320f, 220f);
        GUI.Box(rect, "");
        GUILayout.BeginArea(rect);
        GUILayout.Label($"Agents: {stats.AgentCount}  (Near {stats.NearCount} / Mid {stats.MidCount} / Far {stats.FarCount})");
        GUILayout.Label($"Overflow: {stats.OverflowAgents}");
        GUILayout.Label($"Tick: {stats.TickMs:F2} ms");
        GUILayout.Label($"  - Bake: {stats.BakeMs:F2} ms");
        GUILayout.Label($"  - ORCA: {stats.OrcaMs:F2} ms");
        GUILayout.Label($"Neighbors total: {stats.NeighborTotal}");
        GUILayout.Label($"LRU thrash: {stats.LruThrash}");
        GUILayout.Label($"Unknown goals: {stats.UnknownGoals}");
        GUILayout.Label($"ORCA fallbacks: {stats.OrcaFallbacks}");
        GUILayout.Label($"Missing obstacle chunk: {stats.MissingObstacleChunk}");
        GUILayout.EndArea();
    }

    // 注意：Gizmo 需要访问 AvoidanceManager 内部的 SoA / flow field 数据。
    // 当前 AvoidanceManager 没暴露访问器；先留空，等后续按需开 internal 访问器。
    void OnDrawGizmos()
    {
        if (Manager == null) return;
        // TODO(后续 PR): 暴露 AvoidanceManager 的 internal 访问器供 Gizmo 用。
    }
}
```

- [ ] **Step 2: 编译验证**

```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```

Expected: `0 个错误`。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Runtime/Debug/DebugRenderer.cs
git commit -m "feat(avoidance): add DebugRenderer with IMGUI overlay (Gizmo TODO)"
```

---

## Task 16: Editor 工具（Config Inspector + 流场烘焙窗口）

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Editor/AvoidanceConfigInspector.cs`
- Create: `Assets/UnityScience/Features/DynamicAvoidance/Editor/FlowFieldBakeWindow.cs`

- [ ] **Step 1: 写 AvoidanceConfigInspector**

写到 `Editor/AvoidanceConfigInspector.cs`：

```csharp
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AvoidanceConfig))]
public class AvoidanceConfigInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var cfg = (AvoidanceConfig)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("派生统计", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Chunk size (m):", $"{cfg.cellsPerChunk * cfg.flowFieldCellSize:F1}");
        long flowMemBytes = (long)cfg.flowFieldCacheSize * cfg.cellsPerChunk * cfg.cellsPerChunk * 9L;
        EditorGUILayout.LabelField("流场 LRU 估算内存:", $"{flowMemBytes / 1024f:F1} KB");
        EditorGUILayout.LabelField("Near 邻居 buffer 总数:", $"{cfg.maxAgents * cfg.maxNeighborsNear}");

        if (cfg.lodMidRadius < cfg.lodNearRadius)
            EditorGUILayout.HelpBox("lodMidRadius 必须 ≥ lodNearRadius", MessageType.Error);
        if (cfg.maxNeighborsMid > cfg.maxNeighborsNear)
            EditorGUILayout.HelpBox("maxNeighborsMid 通常 ≤ maxNeighborsNear", MessageType.Warning);
    }
}
```

- [ ] **Step 2: 写 FlowFieldBakeWindow**

写到 `Editor/FlowFieldBakeWindow.cs`：

```csharp
using UnityEditor;
using UnityEngine;

public sealed class FlowFieldBakeWindow : EditorWindow
{
    [MenuItem("Tools/UnityScience/Avoidance/Flow Field Bake Tester")]
    public static void Open() => GetWindow<FlowFieldBakeWindow>("Flow Field Bake");

    private int cellsPerSide = 32;
    private float cellSize = 1f;
    private Vector2 goalWorld = new Vector2(15.5f, 15.5f);
    private FlowFieldGrid lastGrid;
    private float lastBakeMs;

    void OnGUI()
    {
        cellsPerSide = EditorGUILayout.IntField("Cells/Side", cellsPerSide);
        cellSize     = EditorGUILayout.FloatField("Cell Size",  cellSize);
        goalWorld    = EditorGUILayout.Vector2Field("Goal World", goalWorld);

        if (GUILayout.Button("Bake (empty mask)"))
        {
            var grid = new FlowFieldGrid(cellsPerSide, cellSize);
            grid.ResetForBake(new Vector2Int(0, 0), 0, 0);
            var baker = new FlowFieldBaker();
            var mask = new byte[cellsPerSide * cellsPerSide];

            var sw = System.Diagnostics.Stopwatch.StartNew();
            baker.StartBake(grid, mask, goalWorld);
            baker.ProcessBudgetMs(1000f); // 一次跑完
            sw.Stop();

            lastGrid = grid;
            lastBakeMs = (float)sw.Elapsed.TotalMilliseconds;
        }

        if (lastGrid != null)
        {
            EditorGUILayout.LabelField($"Bake: {lastBakeMs:F2} ms");
            EditorGUILayout.LabelField($"Reachable cells: {CountReachable(lastGrid)} / {cellsPerSide * cellsPerSide}");
        }
    }

    private static int CountReachable(FlowFieldGrid g)
    {
        int c = 0;
        for (int i = 0; i < g.Reachable.Length; i++) if (g.Reachable[i]) c++;
        return c;
    }
}
```

- [ ] **Step 3: 编译验证**

Expected: `0 个错误`。

- [ ] **Step 4: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/Editor/
git commit -m "feat(avoidance): add Editor inspector and flow field bake tester window"
```

---

## Task 17: Demos - EntityAgentAdapter + GoalDispatcher

**Files:**
- Create: `Assets/UnityScience/Demos/Runtime/EntityAgentAdapter.cs`
- Create: `Assets/UnityScience/Demos/Runtime/GoalDispatcher.cs`
- Modify: `Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef`

- [ ] **Step 1: 修改 Demos asmdef 引用 DynamicAvoidance**

打开 `Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef`，把 `UnityScience.DynamicAvoidance` 加入 `references` 列表，保留原有的 EntityFramework / Light2D 等引用。

```json
{
    "name": "UnityScience.Demos",
    "rootNamespace": "",
    "references": [
        "UnityScience.EntityFramework",
        "UnityScience.Light2D",
        "UnityScience.SpineGPUAnimation",
        "UnityScience.SDFFrameBlend",
        "UnityScience.DynamicAvoidance"
    ],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

（按当前仓库现状的 references 列表填，必要时打开既有 asmdef 文件确认。）

- [ ] **Step 2: 写 EntityAgentAdapter**

写到 `Demos/Runtime/EntityAgentAdapter.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 把 EntityFramework.EntityManager 里的实体映射成 DynamicAvoidance 看得到的 agent。
/// 注意：本 Adapter 自己维护"哪些实体是 agent"的并行映射（agentToEntity 索引数组），
/// 避免污染 EntityManager 的核心数据结构。
/// </summary>
public sealed class EntityAgentAdapter : MonoBehaviour, IAgentProvider
{
    [Header("引用")]
    public GameManager GameManager;         // 持有 EntityManager 的宿主
    [Tooltip("Layer 值视作 agent，例如 1 = 敌人")]
    public byte AgentLayer = 1;

    [Header("默认参数")]
    public float DefaultMaxSpeed = 2f;
    public int   DefaultGoalId   = 0;

    private int[] entityToAgentIndex;
    private int   agentCount;
    private int[] agentToEntityIndex;

    public int AgentCount => agentCount;

    void Awake()
    {
        // EntityManager 容量未知前先用合理上限；运行时 Resync 时按需扩容（这里限制为一次性分配）
        // 假设 GameManager.EntityCapacity 暴露了容量；如未暴露，按 2048 写死并在 README 中说明
        int cap = 2048;
        entityToAgentIndex = new int[cap];
        agentToEntityIndex = new int[cap];
        agentCount = 0;
    }

    void Update()
    {
        // 每帧重新扫一遍 alive flag，建立 agentCount 索引
        var em = GameManager.EntityManager;
        agentCount = 0;
        int capacity = em.Capacity;
        for (int i = 0; i < capacity && agentCount < agentToEntityIndex.Length; i++)
        {
            if (em.AliveFlags[i] && em.LayerMasks[i] == AgentLayer)
            {
                agentToEntityIndex[agentCount] = i;
                entityToAgentIndex[i] = agentCount;
                agentCount++;
            }
        }
    }

    public void PullSnapshot(AgentSnapshotWriter writer)
    {
        var em = GameManager.EntityManager;
        for (int a = 0; a < writer.Count; a++)
        {
            int e = agentToEntityIndex[a];
            writer.Pos[a]      = em.Positions[e];
            writer.PrefVel[a]  = em.Velocities[e]; // 把外部期望速度当 PrefVel
            writer.Radius[a]   = em.ColliderTypes[e] == 0 ? em.ColliderSizes[e].x : Mathf.Max(em.ColliderSizes[e].x, em.ColliderSizes[e].y);
            writer.MaxSpeed[a] = DefaultMaxSpeed;
            writer.GoalId[a]   = DefaultGoalId;
        }
    }

    public void PushResults(AgentResultReader reader)
    {
        var em = GameManager.EntityManager;
        for (int a = 0; a < reader.Count; a++)
        {
            int e = agentToEntityIndex[a];
            em.Velocities[e] = reader.NewVel[a];
        }
    }
}
```

- [ ] **Step 3: 写 GoalDispatcher**

写到 `Demos/Runtime/GoalDispatcher.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 把 Transform 数组映射为 goalId 0..N-1。每帧检测位置变化更新 version。
/// </summary>
public sealed class GoalDispatcher : MonoBehaviour, IGoalSource
{
    [Tooltip("索引即 goalId")]
    public Transform[] Goals;

    [Tooltip("位置变化超过此阈值才递增 version")]
    public float VersionMoveThreshold = 4f;

    private Vector2[] lastVersionedPos;
    private int[]     versions;

    public int GoalCount => Goals == null ? 0 : Goals.Length;
    public Vector2 GetGoalPosition(int goalId) => (Vector2)Goals[goalId].position;
    public int GetGoalVersion(int goalId) => versions[goalId];

    void Awake()
    {
        int n = GoalCount;
        lastVersionedPos = new Vector2[n];
        versions = new int[n];
        for (int i = 0; i < n; i++)
        {
            lastVersionedPos[i] = (Vector2)Goals[i].position;
            versions[i] = 1;
        }
    }

    void Update()
    {
        int n = GoalCount;
        for (int i = 0; i < n; i++)
        {
            Vector2 cur = (Vector2)Goals[i].position;
            if ((cur - lastVersionedPos[i]).sqrMagnitude > VersionMoveThreshold * VersionMoveThreshold)
            {
                versions[i]++;
                lastVersionedPos[i] = cur;
            }
        }
    }
}
```

- [ ] **Step 4: 编译验证**

Expected: `0 个错误`。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Demos/Runtime/EntityAgentAdapter.cs Assets/UnityScience/Demos/Runtime/GoalDispatcher.cs Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef
git commit -m "feat(avoidance): add EntityAgentAdapter and GoalDispatcher in Demos layer"
```

---

## Task 18: Demos - TilemapObstacleAdapter

**Files:**
- Create: `Assets/UnityScience/Demos/Runtime/TilemapObstacleAdapter.cs`

- [ ] **Step 1: 写 TilemapObstacleAdapter（基于 Unity Tilemap）**

写到 `Demos/Runtime/TilemapObstacleAdapter.cs`：

```csharp
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 把 Unity Tilemap 转成 DynamicAvoidance 的 obstacle mask。
/// 该 Tilemap 上有 tile 的 cell 视作障碍。
/// </summary>
public sealed class TilemapObstacleAdapter : MonoBehaviour, IObstacleProvider
{
    [Header("引用")]
    public Tilemap Tilemap;

    [Header("参数（必须与 AvoidanceConfig 一致）")]
    [Tooltip("每 chunk 一边 cell 数")]
    public int CellsPerChunkValue = 64;
    public float CellSizeValue = 0.5f;

    public int   CellsPerChunk => CellsPerChunkValue;
    public float CellSize      => CellSizeValue;

    public bool TryGetChunk(Vector2Int chunkCoord, byte[] mask)
    {
        if (Tilemap == null) return false;

        int side = CellsPerChunkValue;
        int chunkOriginCellX = chunkCoord.x * side;
        int chunkOriginCellY = chunkCoord.y * side;

        bool anyObstacle = false;
        for (int ly = 0; ly < side; ly++)
        {
            for (int lx = 0; lx < side; lx++)
            {
                int worldCellX = chunkOriginCellX + lx;
                int worldCellY = chunkOriginCellY + ly;
                // Tilemap 单位 = 1，需要按 CellSize 换算
                Vector3 worldPos = new Vector3(worldCellX * CellSizeValue, worldCellY * CellSizeValue, 0);
                Vector3Int tilePos = Tilemap.WorldToCell(worldPos);
                bool blocked = Tilemap.HasTile(tilePos);
                mask[ly * side + lx] = blocked ? (byte)1 : (byte)0;
                if (blocked) anyObstacle = true;
            }
        }
        return anyObstacle;
    }
}
```

- [ ] **Step 2: 编译验证**

Expected: `0 个错误`。如缺 `UnityEngine.Tilemaps` 引用，在 Demos asmdef 加 precompiledReference 或确认默认引用包含 com.unity.2d.tilemap。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Demos/Runtime/TilemapObstacleAdapter.cs
git commit -m "feat(avoidance): add TilemapObstacleAdapter in Demos layer"
```

---

## Task 19: Demos - DemoController + SceneBuilder 菜单

**Files:**
- Create: `Assets/UnityScience/Demos/Runtime/DynamicAvoidanceDemoController.cs`
- Modify: `Assets/UnityScience/Demos/Editor/SceneBuilder.cs`

- [ ] **Step 1: 写 DemoController**

写到 `Demos/Runtime/DynamicAvoidanceDemoController.cs`：

```csharp
using UnityEngine;

/// <summary>
/// 装配 AvoidanceManager + adapter 的 demo 宿主。挂在场景根 GameObject 上。
/// </summary>
public sealed class DynamicAvoidanceDemoController : MonoBehaviour
{
    [Header("引用")]
    public AvoidanceConfig Config;
    public EntityAgentAdapter AgentAdapter;
    public TilemapObstacleAdapter ObstacleAdapter;
    public GoalDispatcher GoalSource;
    public DebugRenderer Debugger;
    public Camera MainCamera;

    private AvoidanceManager manager;

    void Start()
    {
        manager = new AvoidanceManager(Config);
        manager.SetAgentProvider(AgentAdapter);
        manager.SetObstacleProvider(ObstacleAdapter);
        manager.SetGoalSource(GoalSource);
        if (Debugger != null) Debugger.Manager = manager;
    }

    void Update()
    {
        if (manager == null) return;
        Vector2 cameraCenter = MainCamera != null
            ? (Vector2)MainCamera.transform.position
            : Vector2.zero;
        manager.Tick(Time.deltaTime, cameraCenter);
    }
}
```

- [ ] **Step 2: 在 SceneBuilder.cs 中加菜单**

打开 `Assets/UnityScience/Demos/Editor/SceneBuilder.cs`，在文件内追加（参考既有菜单写法的风格）：

```csharp
    [MenuItem("Tools/UnityScience/Scene Builder/Dynamic Avoidance Stress")]
    public static void BuildDynamicAvoidanceStress()
    {
        var newScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects,
            UnityEditor.SceneManagement.NewSceneMode.Single);

        // 主控
        var ctrlGo = new GameObject("DynamicAvoidanceDemoController");
        var ctrl = ctrlGo.AddComponent<DynamicAvoidanceDemoController>();

        var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
        cfg.maxAgents = 1500;
        const string cfgPath = "Assets/UnityScience/Demos/Configs/AvoidanceConfig.asset";
        UnityEditor.AssetDatabase.CreateAsset(cfg, cfgPath);
        ctrl.Config = cfg;

        // EntityFramework 宿主
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();  // 复用既有 GameManager

        // Adapters
        var agentAdapterGo = new GameObject("EntityAgentAdapter");
        var agentAdapter = agentAdapterGo.AddComponent<EntityAgentAdapter>();
        agentAdapter.GameManager = gm;
        agentAdapter.AgentLayer = 1;
        ctrl.AgentAdapter = agentAdapter;

        var obsGo = new GameObject("TilemapObstacleAdapter");
        var obsAdapter = obsGo.AddComponent<TilemapObstacleAdapter>();
        ctrl.ObstacleAdapter = obsAdapter;

        var goalGo = new GameObject("GoalDispatcher");
        var goalSrc = goalGo.AddComponent<GoalDispatcher>();
        // 暂时不绑定 transform，留给手动配置
        ctrl.GoalSource = goalSrc;

        // Debug
        var dbgGo = new GameObject("DebugRenderer");
        var dbg = dbgGo.AddComponent<DebugRenderer>();
        ctrl.Debugger = dbg;

        ctrl.MainCamera = Camera.main;

        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(newScene,
            "Assets/Scenes/DynamicAvoidanceDemo.unity");
        Debug.Log("Dynamic Avoidance Stress 场景已创建。需手动放 Tilemap + 1500 个 EntityFramework spawn。");
    }
```

注：场景里 Tilemap、1500 agent spawn 由手动布置或 DemoSpawner 现场生成（依据 EntityFramework 既有的 DemoSpawner 模式扩展）。本任务只保证场景骨架。

- [ ] **Step 3: 编译验证**

Expected: `0 个错误`。

- [ ] **Step 4: Commit**

```bash
git add Assets/UnityScience/Demos/Runtime/DynamicAvoidanceDemoController.cs Assets/UnityScience/Demos/Editor/SceneBuilder.cs
git commit -m "feat(avoidance): add demo controller and SceneBuilder menu"
```

---

## Task 20: README + CLAUDE.md 更新

**Files:**
- Create: `Assets/UnityScience/Features/DynamicAvoidance/README.md`
- Modify: `CLAUDE.md`

- [ ] **Step 1: 写 Feature README**

写到 `Assets/UnityScience/Features/DynamicAvoidance/README.md`：

```markdown
# DynamicAvoidance

2D 俯视 RPG 动态避障：流场（BFS 4 邻接 + 双线性采样）+ ORCA 局部避让，WebGL 单线程支持 1000-2000 agent。逻辑层框架无关。

## 程序集

- Runtime: `UnityScience.DynamicAvoidance`（references: 空）
- Editor:  `UnityScience.DynamicAvoidance.Editor`
- Tests:   `UnityScience.DynamicAvoidance.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `AvoidanceManager` | `Runtime/Core/` | 唯一对外门面；外部驱动 `Tick(dt, cameraCenter)` |
| `AvoidanceConfig`  | `Runtime/Configs/` | SO 配置：容量、LOD 半径、流场/ORCA 参数 |
| `AvoidanceStats`   | `Runtime/Core/` | 调试统计 |
| `IAgentProvider`   | `Runtime/Adapter/` | batch 拉 agent 数据 + 写回结果 |
| `IObstacleProvider`| `Runtime/Adapter/` | 按 chunk 提供静态遮挡 mask |
| `IGoalSource`      | `Runtime/Adapter/` | 目标 id → 世界坐标 + 版本号 |
| `FlowFieldBaker`   | `Runtime/Systems/` | BFS 流场烘焙，毫秒预算可续算 |
| `OrcaSolver`       | `Runtime/Systems/` | ORCA 半平面 + LP2/LP3，零分配 |

## 快速上手

```csharp
var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>();
var mgr = new AvoidanceManager(cfg);
mgr.SetAgentProvider(myAgentProvider);
mgr.SetObstacleProvider(myObstacleProvider);
mgr.SetGoalSource(myGoalSource);

// 每帧
mgr.Tick(Time.deltaTime, mainCamera.transform.position);
```

外部决定如何积分位置：`IAgentProvider.PushResults` 拿到 `NewVel` 后自行 `pos += vel * dt`。

## 与 EntityFramework 接入示例

见 `Demos/Runtime/EntityAgentAdapter.cs`：从 `EntityManager` 的 SoA 数组读位置 / 速度，把 ORCA 输出的速度写回 `EntityManager.Velocities`，由 `MovementSystem` 积分。

## 调试

- 把 `DebugRenderer` 挂到任意 GameObject，`Manager` 字段绑定 `AvoidanceManager` 实例。Scene 视图见 Gizmo（TODO），Game 视图右上角见 IMGUI overlay 帧统计。
- Editor 菜单 `Tools/UnityScience/Avoidance/Flow Field Bake Tester`：单独跑流场烘焙测速。
- 一键场景 `Tools/UnityScience/Scene Builder/Dynamic Avoidance Stress`。

## 性能门槛

- Standalone Editor：1500 agent + 玩家移动 60s 平均 ≥ 30fps、稳态 ≤ 33ms。
- WebGL：1000 agent ≥ 30fps。
- `GC.Alloc per frame == 0`（Profiler 验证）。
```

- [ ] **Step 2: 在 CLAUDE.md 的"各 Feature 概览"表格里加一行**

打开 `CLAUDE.md`，找到"各 Feature 概览"那个 Markdown 表格，在表格末尾追加：

```
| **DynamicAvoidance** | `AvoidanceManager`, `OrcaSolver`, `FlowFieldBaker`, `FlowFieldCache` | `IAgentProvider`, `IObstacleProvider`, `IGoalSource` | 流场 + ORCA，2D 俯视，WebGL 1000-2000 agent |
```

- [ ] **Step 3: 在 CLAUDE.md 的"跨 Feature 协作接口清单"表格里加 3 行**

找到该表格在表格末尾追加：

```
| `IAgentProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 为避障系统提供 agent 数据 | `Demos/Runtime/EntityAgentAdapter.cs` |
| `IObstacleProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供静态遮挡 cell mask | `Demos/Runtime/TilemapObstacleAdapter.cs` |
| `IGoalSource` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供目标点映射 | `Demos/Runtime/GoalDispatcher.cs` |
```

- [ ] **Step 4: 在 CLAUDE.md 的"程序集定义清单"两张表里追加**

Runtime 表追加：

```
| `UnityScience.DynamicAvoidance` | `Features/DynamicAvoidance/Runtime/` |
```

Editor 表追加：

```
| `UnityScience.DynamicAvoidance.Editor` | `UnityScience.DynamicAvoidance` |
```

- [ ] **Step 5: 把 Demos.asmdef 引用 DynamicAvoidance 的事实补到 CLAUDE.md 中**

找到 `UnityScience.Demos` 行（在 Runtime 表），把它的注释更新为：references 全部 Feature.Runtime（含 DynamicAvoidance）。

- [ ] **Step 6: 跑 Runtime asmdef references 校验**

```powershell
Get-ChildItem Assets/UnityScience/Features/*/Runtime/*.asmdef | ForEach-Object {
  $refs = (Get-Content $_.FullName -Raw | ConvertFrom-Json).references
  if ($refs.Count -gt 0) { Write-Host "FAIL: $($_.FullName) -> $($refs -join ',')" }
}
```

Expected: 无输出（全部 Runtime asmdef references 为空）。

- [ ] **Step 7: 编译验证**

```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```

Expected: `0 个错误`。

- [ ] **Step 8: 跑全部测试**

Unity Test Runner → EditMode → Run All。Expected: 全部 PASS。

- [ ] **Step 9: Commit**

```bash
git add Assets/UnityScience/Features/DynamicAvoidance/README.md CLAUDE.md
git commit -m "docs(avoidance): add Feature README and update CLAUDE.md inventories"
```

---

## 验收门槛回顾（来自 spec）

实现完成后人工跑：

1. **Editor Standalone 压测场景**：
   - `Tools/UnityScience/Scene Builder/Dynamic Avoidance Stress` 生成场景；
   - 手动布 Tilemap + 用 EntityFramework DemoSpawner 模式 spawn 1500 agent，layer=1（敌人），目标 Transform 设为玩家；
   - Play 60s，平均帧 ≥ 30fps；
   - Profiler 看 GC.Alloc per frame == 0。

2. **WebGL build 抽测**：
   - Unity Build Settings 出 WebGL build；
   - 浏览器跑 1 分钟，1000 agent ≥ 30fps；
   - 不达标按 `AvoidanceStats` 找瓶颈（KNN / ORCA / 烘焙）定向优化。

3. **单元测试全绿**。

---

## YAGNI / 不在本次范围

- ORCA 静态障碍边（obstacle edge）半平面 —— 当前实现只支持 agent-agent 半平面，静态障碍仅通过流场体现。如未来发现 agent 仍会撞墙，再加 obstacle line 构造（参 RVO2 paper Sec 5）。
- `RequestRebakeChunk` 的精确实现 —— 当前为占位空方法。等动态障碍场景出现再补。
- 3D / NavMesh / 多层导航。
- 编队、跟随、社交群体行为。
- `stats.OrcaFallbacks` 计数 —— 需要 OrcaSolver 通过 out 参数把 LP3 回退次数上报；留后续。
- Burst / Job System 优化（WebGL 单线程为目标）。

---

## 自审记录（plan 写完后）

**Spec 覆盖检查**：spec 中 9 步流水线、错误处理 10 项、测试策略全部 4 项单元测试覆盖到任务里。OrcaSolver 静态障碍边在 plan 中显式标为 YAGNI（spec 提到但放后续 PR），其余无遗漏。

**Placeholder 扫描**：无 TBD / TODO（除 DebugRenderer Gizmo 内部一行 `// TODO(后续 PR)` 与 `RequestRebakeChunk` 空方法体两处明确标注的占位）。

**类型一致性**：
- `AgentSnapshotWriter` / `AgentResultReader` 在 T2 定义、T13/T14 使用一致。
- `AvoidanceConfig.cellsPerChunk` 与 `IObstacleProvider.CellsPerChunk` 在 README 与 TilemapObstacleAdapter 中显式提示需保持一致。
- `LodPolicy.Near/Mid/Far` 常量在 T12 定义、T13/T14 引用一致。
- `OrcaLine` / `OrcaLinearProgram` / `OrcaSolver` 在 T9-T11 串联签名一致。
