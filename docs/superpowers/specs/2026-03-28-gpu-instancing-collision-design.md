# GPU Instancing 渲染 + 空间网格碰撞系统设计

## 概述

为 Unity WebGL 2.0 平台（兼容微信小游戏、抖音小游戏）设计的高性能 2D 游戏架构，目标支撑 **万级（10K+）2D 精灵**的实时渲染与碰撞检测。

### 约束条件

- Unity 2022.3.10f1 LTS + URP 14.0.8
- 目标平台：WebGL 2.0（兼容微信小游戏、抖音小游戏）
- WebGL 2.0 无 Compute Shader，无 AsyncGPUReadback
- WebGL 单线程，无 Web Worker 多线程
- 小游戏平台内存和包体限制较桌面浏览器更严格
- 运行时零 GC 分配

### 技术选型

- **渲染**：GPU Instancing（`Graphics.DrawMeshInstanced`）
- **碰撞**：自定义空间网格（Uniform Grid）+ 碰撞层矩阵 + 时间分片
- **数据架构**：纯数据数组 SoA 布局，无 GameObject / MonoBehaviour 实体

---

## 一、渲染系统 — GPU Instancing

### 架构

```
SpriteInstanceManager（单例）
  ├── 共享 Quad Mesh（所有精灵共用一个四边形）
  ├── 数据缓冲区：
  │     ├── matrices[]      — 每个精灵的 TRS 变换矩阵
  │     ├── uvOffsets[]      — 每个精灵在图集中的 UV 偏移/缩放
  │     └── colors[]         — 每个精灵的颜色/透明度
  ├── 每帧调用 Graphics.DrawMeshInstanced()
  │     └── 每批最多 1023 个实例（API 限制），自动分批
  └── Instancing Shader：
        ├── 顶点着色器：从 InstanceID 读取矩阵和 UV
        └── 片元着色器：采样图集纹理 + 应用颜色
```

### 关键细节

- **图集（Atlas）**：所有精灵打入一张或少量图集，减少纹理切换
- **排序**：2D 游戏需要 Z 排序，按 sortingOrder 分组后分批提交
- **兼容性**：`Graphics.DrawMeshInstanced` 在 WebGL 2.0 上通过 `ANGLE_instanced_arrays` 扩展支持，微信/抖音小游戏均可用

### 预期性能

10K 个精灵从 ~10,000 Draw Calls 降到 ~10 Draw Calls。

---

## 二、碰撞检测系统 — 空间网格

### 架构

```
CollisionSystem
  ├── CollisionConfig（ScriptableObject，可配置）
  │     ├── gridCellSize: float          — 网格单元格大小
  │     ├── layerMatrix: bool[,]         — 碰撞层矩阵（哪些层之间检测）
  │     ├── layerPriority: int[]         — 每层优先级（决定检测频率）
  │     └── timeSliceIntervals: int[MAX_LAYERS * MAX_LAYERS]
  │           └── 一维数组展开，timeSliceIntervals[a * MAX_LAYERS + b] = 每N帧检测一次（避免 Dictionary 装箱）
  │
  ├── UniformGrid（空间网格）
  │     ├── cellSize 由 CollisionConfig 驱动
  │     ├── cells[] — 对象按层标记，插入时带 layerMask
  │     └── 空格子跳过
  │
  ├── 宽阶段（Broad Phase）
  │     ├── 查碰撞层矩阵，不相关的层对直接跳过
  │     ├── 查时间分片规则，非当前帧的层对跳过
  │     └── 只对剩余的层对做邻格检测，产出候选对
  │
  ├── 窄阶段（Narrow Phase）
  │     ├── 圆形 vs 圆形：距离² < (r1+r2)²
  │     ├── AABB vs AABB：轴对齐矩形重叠检测
  │     ├── 圆形 vs AABB：最近点距离检测
  │     └── 范围查询（AOE）：遍历覆盖格子，受时间分片控制
  │
  └── 碰撞事件
        ├── OnCollisionEnter / Stay / Exit
        └── 时间分片的层对：Exit 事件延迟到下次实际检测帧触发
```

### 碰撞层配置示例

```
层定义：0=玩家, 1=敌人, 2=玩家子弹, 3=敌人子弹, 4=AOE

碰撞层矩阵：
        玩家  敌人  玩家子弹  敌人子弹  AOE
玩家     ✗    ✓      ✗        ✓       ✓
敌人     ✓    ✗      ✓        ✗       ✓
玩家子弹  ✗    ✓      ✗        ✗       ✗
敌人子弹  ✓    ✗      ✗        ✗       ✗
AOE      ✓    ✓      ✗        ✗       ✗

时间分片：
  (玩家子弹, 敌人) → 1（每帧）
  (敌人子弹, 玩家) → 1（每帧）
  (AOE, 敌人)     → 3（每3帧）
  (AOE, 玩家)     → 3（每3帧）
  (玩家, 敌人)     → 2（隔帧）
```

### 预期性能

10K 对象中假设 8K 子弹，通过碰撞层矩阵 + 时间分片，每帧实际检测量压缩到 3000~5000 对，低端机碰撞耗时目标 < 3ms。

---

## 三、数据架构与对象管理

### EntityManager — 核心数据容器

```
EntityManager
  ├── 数据存储（SoA 布局，连续数组）
  │     ├── positions: Vector2[]        — 位置
  │     ├── velocities: Vector2[]       — 速度
  │     ├── rotations: float[]          — 旋转角度
  │     ├── scales: Vector2[]           — 缩放
  │     ├── colliderTypes: byte[]       — 碰撞体类型（圆/AABB）
  │     ├── colliderSizes: Vector2[]    — 碰撞体尺寸（半径/半宽高）
  │     ├── layerMasks: byte[]          — 碰撞层
  │     ├── spriteIds: ushort[]         — 图集中的精灵索引
  │     ├── colors: Color32[]           — 颜色
  │     ├── aliveFlags: bool[]          — 存活标记
  │     └── tags: ushort[]              — 对象类型标签
  │
  └── 对象池管理
        ├── capacity: int               — 预分配总容量（如 20000）
        ├── activeCount: int            — 当前活跃数量
        ├── freeIndices: Stack<int>     — 回收的空闲索引栈（预分配）
        ├── Spawn() → int              — 从池中取一个索引，设 alive=true
        └── Despawn(int index)          — 标记 alive=false，索引回收
```

### 设计要点

- **无 GameObject**：场景中不创建任何 GameObject 来表示子弹/敌人等，彻底避免 Unity 对象管理开销
- **预分配**：启动时一次性分配所有数组到最大容量，运行时零内存分配
- **紧凑遍历**：当 alive 对象稀疏时，维护一个 `activeIndices[]` 紧凑数组，避免遍历大量死亡槽位
- **数据局部性**：同一系统每帧只访问它需要的几个数组，CPU 缓存友好

---

## 四、系统总览与模块集成

### 整体架构

```
GameManager (MonoBehaviour, 唯一入口)
  ├── Update() 按固定顺序驱动所有系统
  ├── EntityManager          — 数据容器 + 对象池
  ├── MovementSystem         — 位置更新
  ├── CollisionSystem        — 空间网格 + 碰撞检测
  ├── GameLogicSystem        — 游戏逻辑（伤害、生成、AI）
  └── SpriteInstanceManager  — GPU Instancing 渲染
```

### 模块间通信

模块之间不互相引用，全部通过 EntityManager 的数据数组通信：

```
GameLogicSystem → 写 velocities, 调用 Spawn/Despawn
       ↓
MovementSystem  → 读 velocities, 写 positions
       ↓
CollisionSystem → 读 positions/colliders, 输出 CollisionEvent[]
       ↓
GameLogicSystem → 读 CollisionEvent[], 写 aliveFlags
       ↓
SpriteInstanceManager → 读 positions/sprites/colors, 提交 GPU
```

### 每帧更新顺序

```
1. GameLogicSystem  — 更新 velocities、spawn/despawn
2. MovementSystem   — positions += velocities * dt
3. CollisionSystem  — 读 positions + colliders，输出碰撞事件
4. DamageSystem     — 处理碰撞事件，despawn 死亡对象
5. RenderSystem     — 读 positions/sprites/colors，提交 GPU Instancing
```

### CollisionEvent 结构

```csharp
struct CollisionEvent  // 无 GC，值类型
{
    int entityA;       // 对象索引
    int entityB;       // 对象索引
    byte type;         // Enter=0, Stay=1, Exit=2
}

// 预分配固定大小数组，每帧复用
CollisionEvent[] events = new CollisionEvent[MAX_EVENTS];
int eventCount;        // 当前帧事件数量
```

### 配置体系

```
ScriptableObject 配置文件
  ├── CollisionConfig        — 网格大小、碰撞层矩阵、时间分片规则
  ├── RenderConfig           — 图集引用、最大实例数、排序规则
  └── EntityConfig           — 预分配容量、各类型对象上限
```

### WebGL / 小游戏适配要点

- 所有数组预分配，运行时零 `new`，避免 GC 暂停
- 不使用 `Dictionary`/`List` 做热路径数据结构，全部用原生数组 + 计数器
- 碰撞对缓存用固定大小 `int[]` 哈希表替代 `Dictionary`，避免装箱
- `Graphics.DrawMeshInstanced` 每批 1023 上限，自动分批逻辑写死不动态分配
