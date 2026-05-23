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
- 一键场景 `Tools/UnityScience/Scene Builder/动态避障压力测试 (Dynamic Avoidance Stress)`。

## 性能门槛

- Standalone Editor：1500 agent + 玩家移动 60s 平均 ≥ 30fps、稳态 ≤ 33ms。
- WebGL：1000 agent ≥ 30fps。
- `GC.Alloc per frame == 0`（Profiler 验证）。
