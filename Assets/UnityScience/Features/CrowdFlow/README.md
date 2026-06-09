# CrowdFlow —— 2000 单位共享目标寻路避障（WebGL 友好）

面向"少数共享目标 + 海量单位 + 动态障碍"的群体寻路避障 Feature。为 **WebGL 纯 CPU 单线程**设计，约 **2000 单位**同屏，运行时零 GC 分配。塔防 / 土豆兄弟式怪海 / RTS 集结的典型场景。

自包含、零外部依赖、Runtime asmdef `references` 为空——可单独取走本目录集成到其他 Unity 项目。

## 它解决什么

| 能力 | 做法 |
|---|---|
| **全局寻路** | 每个共享目标一张**整图流场**（8 邻接 Dijkstra 积分场 + 方向场）。2000 单位每帧只做 O(1) 双线性采样，单位数不是瓶颈。 |
| **单位互避** | 廉价 **boid 分离力 + 软体重叠推开**（均匀网格宽相位）。高密度同目标下不死锁、不抖，正是 Vampire Survivors / Brotato 的做法——比 ORCA 在此场景更稳更省。 |
| **可破坏/变化地形** | 改 CPU 障碍 `CostField` → 按 `Version`/脏标记触发流场与距离场**增量重烘 + 帧预算时间切片**。全 CPU、**零 GPU 回读**，故高频地形变化不产生同步 stall。 |
| **移动环境障碍**（Boss/载具） | 注册为 `MovingObstacle`，**不进流场**（否则每帧重烘抖死），由局部层做主动绕行排斥 + 单向推开（单位让路、障碍不被推）。 |
| **近墙安全** | CPU 8SSEDT 障碍距离场（`ClearanceField`）提供近墙排斥 + 沿墙滑动，单位不贴墙挤穿。 |

## 为什么是 CPU 流场而不是 GPU / ORCA / NavMesh（设计取舍）

- **WebGL 单线程**：无 Job/Burst/Compute。流场把重活按目标摊一次、全员共享，是海量单位共享目标的唯一务实解。
- **不上 GPU 烘焙**：在"地形高频变化 + CPU agent + Unity 2022.3.10（异步回读有 bug）"下，GPU 算的数据要给 CPU 用就得同步回读 → 持续 stall。故移动/避障关键路径 **100% 在 CPU**。（GPU JFA SDF 仅作可选的纯视觉伴生，见 Phase 4，不上移动路径。）
- **不用 ORCA**：2000 单位全挤同目标的超高密度下，ORCA 的 2D 线性规划大面积无解、退化卡死——"最贵时最没用"。廉价 separation + 软推更稳。
- **不引外部库**：A\* Pathfinding Project / NavMesh / DOTS 的提速核心（多线程 / Burst）在 WebGL 全失效，且违反仓库零依赖哲学。

## 快速开始

**一键**：菜单 `Tools > UnityScience > CrowdFlow > Build Demo In Current Scene`，运行即可。
- `WASD/方向键` 移动目标（移动目标 → 流场持续重烘）
- 鼠标 `左键造墙` / `右键拆墙`（高频改地形）
- 红块 Boss 自动游走（移动障碍）
- 左上角 OnGUI 调分离/近墙/绕 Boss/速度，看 Tick 耗时与 LOD 分布

**手动**：给场景加 `CrowdFlowHost` 组件，指定一个 `CrowdFlowConfig`（菜单 `Create > UnityScience/CrowdFlow/Config`）。

## 代码集成（自管单位池）

```csharp
var manager = new CrowdManager(config);     // 持有单位池 + 流场 + 代价场
manager.SetGoal(0, goalWorldPos);           // 设共享目标（可多目标，按 goalId）
for (...) manager.Spawn(spawnPos, goalId: 0);   // 取槽位，池满返回 -1

// 障碍（CPU 权威，可运行时高频改）
manager.LoadObstacles(myObstacleSource);    // 可选：整图批量载入（实现 ICrowdObstacleSource）
manager.StampObstacleCircle(center, r, true);   // 造墙
manager.StampObstacleBox(min, max, false);      // 拆墙

// 移动障碍（Boss/载具）
int boss = manager.AddMovingObstacle(pos, radius);
manager.UpdateMovingObstacle(boss, newPos, radius);   // 每帧更新

// 每帧驱动（dt + 相机中心用于 LOD）
manager.Tick(Time.deltaTime, cameraCenter);

// 读写单位（游戏逻辑：伤害/命中/生死，全 CPU 直接按下标）
Vector2 p = manager.GetPosition(i);
manager.Despawn(i);
```

渲染可用自带的 `CrowdRenderer`（`Graphics.DrawMeshInstanced`，每批 ≤500，WebGL 安全），或自行读 `manager.Agents` 的 SoA 数组渲染。

## 关键配置（`CrowdFlowConfig`）

| 分组 | 关键项 |
|---|---|
| 容量 | `maxAgents`(2048) `maxGoals`(4) `defaultAgentRadius` `defaultMaxSpeed` |
| 世界网格 | `gridWidth`/`gridHeight`(128) `cellSize`(0.5) `worldCenter` |
| 流场烘焙 | `bakeBudgetMsPerFrame`(1.0) `goalMoveRebakeThreshold` `diagonalCost`(√2) |
| LOD | `lodNearRadius`(20) `lodMidRadius`(60) |
| 局部避障 | `separationRadius` `separationStrength` `softPushIterations` `steeringAccel` |
| 近墙排斥 | `enableWallRepulsion` `wallRepelDistance` `wallRepelStrength` |
| 移动障碍 | `maxMovingObstacles` `movingObstacleAvoidMargin` `movingObstacleAvoidStrength` |

## 性能与 LOD

- **流场共享**：2000 单位寻路成本与单位数解耦，瓶颈在烘焙（帧预算时间切片）与局部避障。
- **LOD**：Near 完整避障 / Mid 完整避障 / Far 只跟流场不做避障（相机跟随时把单线程预算压在可见单位上）。
- **零分配**：所有池/缓冲构造期预分配；`CrowdManager.GetStats()` 暴露 Tick/烘焙/避障耗时与 LOD 分布供 Profiler 验证。

## 架构（每帧管线）

```
脏标记重烘(预算切片) → 近墙距离场重算 → LOD 分级 → 重建邻居网格
→ 流场采样 + 分离 + 近墙/绕Boss排斥 + 积分 → 软体推开 → 移动障碍单向推开
→ 沿墙滑动 → 边界钳制
```

核心文件：`Core/CrowdManager.cs`（门面/管线）、`Systems/CrowdFlowFieldBaker.cs`（8 邻 Dijkstra）、`Systems/CrowdFlowField.cs`、`Systems/CrowdCostField.cs`、`Systems/CrowdClearanceField.cs`（8SSEDT）、`Systems/CrowdSteering.cs` + `CrowdSoftBody.cs`（廉价避障）。

## 测试

EditMode：`Tests/` 下覆盖烘焙器代价/方向/绕墙/不可达/断点续算、距离场排斥、池、端到端聚拢与边界。
按 Feature 跑：`unity -runTests -testPlatform EditMode -assemblyNames UnityScience.CrowdFlow.Tests`

## Phase 4（可选未实现）：GPU JFA SDF 视觉伴生

可加一个 URP 子 asmdef（`UnityScience.CrowdFlow.URP`），用 fragment-shader JFA 在 GPU 产障碍 SDF 全局纹理，**仅供地面/单位视觉着色**（GPU 端自产自销、不回读、不上移动路径）。核心（寻路避障）不依赖它即完整。
