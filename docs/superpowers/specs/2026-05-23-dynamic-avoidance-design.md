# DynamicAvoidance 设计文档

**日期**：2026-05-23
**作者**：xiehongnnn (与 Claude Code 协作)
**状态**：待实现

## 目标

为 UnityScience 仓库新增一个 RPG 用动态避障系统 Feature：**流场寻路 + RVO/ORCA 局部避让**，2D 俯视，WebGL 平台单线程下支持 1000–2000 agent 同屏，逻辑层框架无关（GameObject、EntityFramework、自研 ECS 均可接入）。

## 约束与原则

- 遵循仓库硬规则：`Features/DynamicAvoidance/Runtime/*.asmdef` 的 `references` 字段为空。
- 与其它 Feature 不产生 Runtime → Runtime 横向依赖；与外部系统通过接口 + Demos 装配层协作。
- 平台：Unity 2022.3.10f1 LTS + URP 14.0.8，WebGL2，无 Compute Shader 依赖，无 MRT 依赖。
- 单线程（WebGL IL2CPP 单线程）。
- 运行时零分配（与 EntityFramework / Light2D 同口径）。

## 已确定的需求骨架

| 维度 | 决策 |
|---|---|
| 坐标系 | 2D 俯视，Vector2 |
| API 形式 | 接口拉模式 `IAgentProvider` / `IObstacleProvider` / `IGoalSource`，Demos 层实现 |
| 同屏规模 | 1000–2000 agent |
| 地图 | 大地图，按 chunk 流式烘焙，LRU 缓存流场 |
| 目标点 | 少量并发（≤8），LRU 容量 8 |
| LOD | 近 / 中 / 远 三档（按相机距离） |
| 调试 | Gizmo + Editor 烘焙面板 + Runtime overlay + Demos 压力场景 |

## 架构

### 三层

```
Demos 装配层
  ├─ EntityAgentAdapter          : 实现 IAgentProvider，从 EntityManager.SoA 读
  ├─ TilemapObstacleAdapter      : 实现 IObstacleProvider，吐静态遮挡 cell mask
  └─ GoalDispatcher              : 实现 IGoalSource，把 AI 决策的目标点映射为 goalId
        ↑ 实现接口 / 注入数据
DynamicAvoidance Feature (Runtime, references: 空)
  ├─ 门面与数据   : AvoidanceManager / AgentData / AgentNeighborGrid
  ├─ 寻路求解     : FlowFieldGrid / FlowFieldBaker / OrcaSolver
  └─ 外围         : 三接口 / LodPolicy / DebugRenderer / AvoidanceConfig
        ↑ 仅由 Unity / URP / 标准库依赖
Engine + URP
```

### Feature 目录结构

```
Assets/UnityScience/Features/DynamicAvoidance/
├── Runtime/
│   ├── Adapter/                              # 对外接口定义
│   │   ├── IAgentProvider.cs
│   │   ├── IObstacleProvider.cs
│   │   ├── IGoalSource.cs
│   │   ├── AgentSnapshotWriter.cs
│   │   └── AgentResultReader.cs
│   ├── Configs/
│   │   └── AvoidanceConfig.cs                # ScriptableObject
│   ├── Core/
│   │   ├── AvoidanceManager.cs               # 唯一对外门面
│   │   ├── AgentData.cs                      # SoA 数据
│   │   └── AvoidanceStats.cs
│   ├── Systems/
│   │   ├── AgentNeighborGrid.cs              # 本 Feature 内 UniformGrid 复刻
│   │   ├── FlowFieldGrid.cs
│   │   ├── FlowFieldBaker.cs
│   │   ├── OrcaSolver.cs
│   │   └── LodPolicy.cs
│   ├── Debug/
│   │   └── DebugRenderer.cs                  # Gizmo + overlay
│   └── UnityScience.DynamicAvoidance.asmdef  # references: []
├── Editor/
│   ├── AvoidanceConfigInspector.cs
│   ├── FlowFieldBakeWindow.cs                # Editor 烘焙/查看面板
│   └── UnityScience.DynamicAvoidance.Editor.asmdef
├── Tests/
│   └── UnityScience.DynamicAvoidance.Tests.asmdef
└── README.md
```

## 对外接口

### IAgentProvider（batch 拉取）

```csharp
namespace UnityScience.DynamicAvoidance
{
    public interface IAgentProvider
    {
        int AgentCount { get; }

        // 每帧第一阶段：manager 把 SoA buffer 给 provider，provider 一次性写入快照
        void PullSnapshot(AgentSnapshotWriter writer);

        // 每帧最后阶段：manager 把结果速度推回 provider；provider 决定如何积分位置
        void PushResults(AgentResultReader reader);
    }

    public readonly ref struct AgentSnapshotWriter
    {
        public Span<Vector2> Pos       { get; }
        public Span<Vector2> PrefVel   { get; }
        public Span<float>   Radius    { get; }
        public Span<float>   MaxSpeed  { get; }
        public Span<int>     GoalId    { get; }
        // provider 直接写这些 Span，count 必须 == AgentCount
    }

    public readonly ref struct AgentResultReader
    {
        public ReadOnlySpan<Vector2> NewVel { get; }
        public ReadOnlySpan<byte>    LodTier { get; }
    }
}
```

### IObstacleProvider

```csharp
public interface IObstacleProvider
{
    int   CellsPerChunk { get; }   // 例如 64
    float CellSize      { get; }   // 世界坐标尺寸（米）

    // 0 = 可通过，1 = 阻挡
    // mask.Length 必须 == CellsPerChunk * CellsPerChunk
    bool TryGetChunk(Vector2Int chunkCoord, byte[] mask);
}
```

### IGoalSource

```csharp
public interface IGoalSource
{
    int GoalCount { get; }
    Vector2 GetGoalPosition(int goalId);
    // version 变化触发 LRU 中所有 (goalId, *) 流场失效
    int GetGoalVersion(int goalId);
}
```

## 门面 API

```csharp
public sealed class AvoidanceManager
{
    public AvoidanceManager(AvoidanceConfig config);

    public void SetAgentProvider(IAgentProvider p);
    public void SetObstacleProvider(IObstacleProvider p);
    public void SetGoalSource(IGoalSource g);

    public void Tick(float dt, Vector2 cameraCenter);
    public AvoidanceStats GetStats();

    public void RequestRebakeChunk(Vector2Int chunkCoord);
    public void InvalidateGoal(int goalId);
}
```

外部宿主自己负责调 `Tick` 与位置积分；本 Feature 只产出速度。

## SoA 数据布局

```csharp
internal sealed class AgentData
{
    public int Capacity;
    public int Count;

    public Vector2[] Pos;          // 当前位置
    public Vector2[] PrefVel;      // 流场给出的期望速度
    public Vector2[] NewVel;       // ORCA 求解后的实际速度（写回外部）
    public float[]   Radius;
    public float[]   MaxSpeed;
    public int[]     GoalId;       // -1 = 静止
    public byte[]    LodTier;      // 0=Near, 1=Mid, 2=Far

    // 邻居查询结果（每帧重算）
    public int[]     NeighborStart;
    public int[]     NeighborIds;
    public int       NeighborTotal;
}
```

数组容量在 `AvoidanceConfig.maxAgents` 处一次性分配，不在帧循环中扩容。

## 配置

```csharp
public sealed class AvoidanceConfig : ScriptableObject
{
    public int   maxAgents          = 2048;
    public float agentNeighborRadius = 4f;
    public int   maxNeighborsNear    = 12;
    public int   maxNeighborsMid     = 6;
    public float lodNearRadius       = 20f;
    public float lodMidRadius        = 60f;
    public int   midTimeSliceFrames  = 2;

    [Header("Flow Field")]
    public int   cellsPerChunk         = 64;
    public float flowFieldCellSize     = 0.5f;
    public int   flowFieldCacheSize    = 8;
    public float bakeBudgetMsPerFrame  = 1.0f;

    [Header("ORCA")]
    public float timeHorizonAgent      = 1.5f;
    public float timeHorizonObstacle   = 0.5f;
}
```

## 每帧流水线（9 步）

| 步 | 工作 | 复杂度 |
|---|---|---|
| 1. PullSnapshot | provider 一次写 Pos/PrefVel/Radius/GoalId/MaxSpeed | O(N) |
| 2. LOD 分级 | 按 \|pos - camera\| 与 lodNearRadius/lodMidRadius 比较 | O(N) |
| 3. 重建邻居网格 | Clear + Insert（仅 Near + Mid 入网格） | O(N) |
| 4. 烘焙预算 | LRU 待算队列 pop chunk，BFS 解到预算耗尽 | ≤ bakeBudgetMsPerFrame |
| 5. 流场采样 | 每 agent 取 `flowField[goalId].Sample(pos)` → PrefVel | O(N) |
| 6. KNN 查询 | Near ≤ 12 邻居；Mid ≤ 6；Far 跳过 | O(N · k) |
| 7. ORCA 求解 | Near 全跑；Mid 按 `idx % T == frame % T` 切片；Far 用 PrefVel | 切片摊销 |
| 8. PushResults | provider 把 NewVel 写回外部 | O(N) |
| 9. 调试输出 | stats 累计耗时、命中率、错误计数 | O(1) |

位置积分**不在本 Feature 内**：避障只产生速度，外部决定如何走（可做物理、动画、卡墙修正）。

## 关键算法

### 流场：BFS 4 邻接

- chunk = 64 × 64 = 4096 cell。
- 朴素 BFS：从 goal cell 起向外推，记 `cost[cell]` 与 `dir[cell]`。
- `Sample(worldPos)`：双线性混合 4 邻 cell 的 dir 向量，避免方向锯齿。
- 不用 Eikonal（8 向 + 二次插值）：BFS 在单线程 WebGL 上 4096 cell 烘焙 < 0.3 ms，复杂度收益不抵实现成本。
- 多 goal 共享同一 chunk 时各自烘一份（LRU 最小单位 = (goalId, chunkCoord)）。

### ORCA 求解（论文 Sec 4，零 GC）

- 每 agent 一次：拿 `neighbors[]` → 构造 `Lines[]`（半平面集合）→ 2D Linear Program 找点 → 失败回退 3D LP。
- `Lines[]` 使用 `stackalloc Span<Line>(maxNeighborsNear)`，避免堆分配。
- 静态障碍：从 `IObstacleProvider` 提供的 chunk mask 抽边（在 LRU 缓存条目里同时缓存 `ObstacleEdge[]`），扔进同一个 LP。
- 重叠 agent 微扰：用 `(idx XOR otherIdx)` 哈希作种子，保持 deterministic。

### 时间切片

- Mid 档：按 `idx % midTimeSliceFrames == frame % midTimeSliceFrames` 分组，每帧只算 1/T。没算的帧用上次 `NewVel`（不是 PrefVel，避免回流场）。
- Near 不切片；Far 完全跳过 ORCA，PrefVel 直接 = NewVel。

### LRU 流场缓存

- 容量 8；key = `(goalId, chunkCoord)`；命中即 touch；满时淘汰 LRU 末位。
- 每条目内存：64×64 cell × 5 byte（dx/dy fp16 + 1 byte cost flag）≈ 20 KB；外加该 chunk 的 `ObstacleEdge[]` 通常 ≤ 2 KB。8 条目共计 ≈ 180 KB。
- 玩家移动跨 chunk 时主动 `RequestRebakeChunk` 当前 + 邻 8 chunk。
- `GetGoalVersion` 变化时同步淘汰该 goalId 的所有条目。

## 错误处理

| 场景 | 行为 |
|---|---|
| `AgentCount > maxAgents` | 只处理前 `maxAgents` 个；stats 计数 `overflowAgents`，overlay 红字；不抛异常、不扩容 |
| `GoalId` 未注册 | PrefVel = 0；stats 计数 `unknownGoals` |
| BFS 未触达 agent cell（孤岛） | `Sample` 返回 zero；agent 原地。不回退到"直线朝目标" |
| ORCA LP 求解失败 | 论文标准回退 3D LP；再失败用 PrefVel |
| LRU 容量被打爆 | 老条目淘汰；该 agent 那帧 PrefVel = 0；下帧重烘焙后生效；stats 标 `lruThrash` |
| 烘焙预算单帧未完 | 队列保留 `(chunkCoord, goalId, partialQueue, costSoFar)` 断点续算，下帧继续 |
| `IObstacleProvider.TryGetChunk` 返回 false | 视该 chunk 为全可走；overlay 警告 `missingObstacleChunk` |
| Provider 在 Tick 中改 Count | 不允许；`PullSnapshot` 入口冻结 Count；越界写直接抛 |
| 半径 ≤ 0 | clamp 到 0.05；warn 一次 |
| 两 agent 完全重叠 | 用 `(idx XOR otherIdx)` 哈希微扰，deterministic |

**不做**的容错：
- 不为 provider 提供 GC alloc 路径（接口实现的性能问题由调用方负责）。
- 不为 BFS 不到的孤岛重规划（设计层问题）。

## 测试策略

按 Feature 归属：`Tests/UnityScience.DynamicAvoidance.Tests.asmdef`。

### 单元测试（EditMode）

1. **OrcaSolver 几何对拍**
   - 单 agent 单邻居正面相向 → NewVel 偏转。
   - 两 agent 90° 交叉 → 各偏约 45°。
   - 三 agent 三角对冲 → 不卡死。
   - 4 边形 obstacle 拐角 → 沿边缘走。
   - 用例数值对照 RVO2 官方 C# 实现的 reference output（预生成 fixture）。

2. **FlowFieldBaker BFS 正确性**
   - 16 × 16 无障碍 → `cost[0,0]` == manhattan(15,15)。
   - 单墙分割 → 墙两侧 cost 反映绕路距离。
   - 孤岛 → 孤岛 cell cost == ∞。

3. **AgentNeighborGrid 查询**
   - 1000 随机点插入，半径 r = 2 圆查询 → 与暴力 O(N²) 结果集合相等。

4. **LRU 缓存语义**
   - 容量 3，访问 A B C D A → 命中 A，淘汰 B。

### 集成测试（Demos PlayMode）

- `Demos/Editor/SceneBuilder` 添加菜单 `Tools > UnityScience > Scene Builder > Dynamic Avoidance Stress`：
  - 生成 1500 agent + 随机墙块 + 玩家可控。
  - Runtime overlay 显示：帧时长、agent 数、邻居总数、烘焙 ms、LRU 命中率、ORCA 失败次数。

### 验收门槛

**编辑器 Standalone**：
- 1500 agent + 玩家移动 60s，平均帧 ≥ 30fps、稳态 ≤ 33ms。
- `GC.Alloc per frame == 0`（Profiler 验证）。
- 无 NullRef / IndexOutOfRange / NaN 速度。

**WebGL build 抽测**：
- Unity Build Settings 出 WebGL build，浏览器跑 Stress 场景 1 分钟。
- 1000 agent 30fps（WebGL 单线程 IL2CPP 比 Standalone 慢约 1.5–2×）。
- 不达标按 `stats` 找瓶颈（KNN / ORCA / 烘焙）定向优化。

## 与现有 Feature 的关系

- **EntityFramework**：不直接依赖。Demos 层 `EntityAgentAdapter` 实现 `IAgentProvider`，每帧把 `EntityManager.Positions / Velocities / ColliderSizes` 拷到 `AgentSnapshotWriter`；把 `NewVel` 写回 `EntityManager.Velocities`，由 `MovementSystem` 积分位置。
- **Light2D**：无关系。
- **SDFFrameBlend / SpineGPUAnimation**：无关系。

## 跨 Feature 协作接口清单（更新到 CLAUDE.md）

新增：

| 接口 | 位置 | 用途 | 已知实现 |
|---|---|---|---|
| `IAgentProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 为避障系统提供 agent 数据 | `Demos/Runtime/EntityAgentAdapter.cs` |
| `IObstacleProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供静态遮挡 cell mask | `Demos/Runtime/TilemapObstacleAdapter.cs` |
| `IGoalSource` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供目标点映射 | `Demos/Runtime/GoalDispatcher.cs` |

## 不在本 spec 范围内（YAGNI）

- 3D 体素流场 / NavMesh / 多层导航。
- 编队、跟随、社交群体行为（boids 风格）。
- Agent 之间的优先级让行（VIP agent）。
- 动态障碍（可破坏地形）实时重烘焙（当前设计支持运行时 `RequestRebakeChunk`，但触发逻辑由调用方负责）。
- GPU 加速（WebGL2 无 Compute Shader；fragment-shader 伪 GPU 路线留待后续 spec）。
- 跨平台 Burst/Job 优化（WebGL 单线程为目标，先在 IL2CPP 单线程下达标）。
