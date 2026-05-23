# EntityFramework

SoA（Structure-of-Arrays）实体池 + 宽相位空间分区碰撞 + GPU Instancing 批渲染。可独立使用，支持 10,000+ 实体在 60fps 下并发更新。

## 程序集

- Runtime: `UnityScience.EntityFramework`（references: 空）
- Tests: `UnityScience.EntityFramework.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `EntityManager` | `Runtime/Core/` | SoA 实体数据存储 + 对象池 |
| `EntityConfig` | `Runtime/Configs/` | 实体池容量、最大碰撞事件数 |
| `CollisionConfig` | `Runtime/Configs/` | 网格大小、碰撞层矩阵、时间切片 |
| `RenderConfig` | `Runtime/Configs/` | 精灵图集、Instancing 材质、UV 数组 |
| `MovementSystem` | `Runtime/Systems/` | 欧拉积分：`pos += vel * dt` |
| `CollisionSystem` | `Runtime/Systems/` | 宽相位网格 + 窄相位 + Enter/Stay/Exit 事件 |
| `UniformGrid` | `Runtime/Systems/` | 固定大小空间分区 |
| `SpriteInstanceManager` | `Runtime/Systems/` | `Graphics.DrawMeshInstanced` 批渲染 |
| `ISpriteFrameOverride` | `Runtime/Rendering/` | 帧 UV 覆盖接口（供外部动画 Feature 实现） |

## 快速上手

```csharp
var em = new EntityManager(entityConfig.maxEntityCount, entityConfig.maxCollisionEvents);
var movement = new MovementSystem(em);
var collision = new CollisionSystem(em, collisionConfig, worldW, worldH, maxEvents);
var renderer = new SpriteInstanceManager(em, renderConfig);

// 生成实体
int idx = em.Spawn();                       // -1 = 池已满
em.Positions[idx] = new Vector2(0, 0);
em.Velocities[idx] = new Vector2(1, 0);
em.ColliderTypes[idx] = 0;                  // 0=Circle, 1=AABB
em.ColliderSizes[idx] = new Vector2(0.3f, 0);
em.LayerMasks[idx] = 1;
em.SpriteIds[idx] = 0;

// 每帧
movement.Update(Time.deltaTime);
collision.Update(frameCount);
renderer.Render();
```

## 碰撞事件

```csharp
var events = collision.GetEvents(out int count);
for (int i = 0; i < count; i++)
{
    var e = events[i];
    // e.entityA, e.entityB, e.phase (Enter/Stay/Exit)
}
```

## 接入帧动画

外部 Feature（如 SDFFrameBlend）实现 `ISpriteFrameOverride` 接口，注入到 SpriteInstanceManager：

```csharp
ISpriteFrameOverride source = /* 由 Demos 层提供 */;
renderer.SetFrameOverride(source, sdfMaterial, threshold: 0.5f, softness: 0.02f);
em.AnimEnabled[idx] = true;
em.AnimDataIds[idx] = 0;   // 在 source 注册表中的索引
em.AnimTimes[idx] = t;
```

`EntityFramework` 自身不依赖任何动画 Feature。具体的 SDF 帧动画实现在 `SDFFrameBlend` Feature 中，装配代码在 `Demos/Runtime/EntitySDFFrameOverride.cs`。

## 设计要点

- **SoA**：全部数据按字段并行数组存储，缓存命中率高。
- **零运行时分配**：所有数组在 `EntityManager(capacity)` 中预分配；空闲栈 O(1) Spawn/Despawn。
- **碰撞对哈希**：`ulong key = 排序后的 (entityA, entityB)` 在开放寻址哈希表中跟踪 Enter/Stay/Exit。
- **时间切片**：`CollisionConfig` 按图层对定义检测间隔，例如粒子-粒子可设每 3 帧一次。

## 图层约定（推荐）

`LayerMasks[idx]` 为 `byte`，最多 8 层。本仓库默认：

| 值 | 含义 |
|---|---|
| 0 | 玩家 |
| 1 | 敌人 |
| 2 | 玩家子弹 |
| 3 | 敌人子弹 |

`CollisionConfig.layerMatrix` 是 8×8 矩阵，决定哪些层之间检测碰撞。

## 测试

`Tests/UnityScience.EntityFramework.Tests.asmdef` 已就位，测试代码待补。
