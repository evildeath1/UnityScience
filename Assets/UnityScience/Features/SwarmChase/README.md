# SwarmChase — 土豆兄弟式怪物追击 + 群体避障

一群怪物像《土豆兄弟》(Brotato) 那样**直线扑向玩家、互相挤压、贴脸围住**；玩家用 WASD 控制主角移动。
**不含伤害 / 血量 / 子弹**——本 Feature 只复刻「追击 + 避障」的移动手感。

完全自包含：`Runtime` 程序集 `references` 为空，不依赖任何其他 Feature。渲染用池化 `SpriteRenderer`，跨渲染管线（URP 2D / 内置）、WebGL 兼容、运行时零 GC 分配。

## 为什么不是 ORCA / 流场

Brotato 的怪物移动其实非常简单，核心三件事：

1. **直线 seek 追击**：每帧朝玩家方向直线移动，**无寻路、无流场**。
2. **boid 分离力（flock push）**：把自己推离附近同类，避免叠成一点，但仍成群挤压。
3. **软体碰撞挤推**：怪物作为物理体互相挤、贴着玩家堆叠。

这与「礼貌预测、互不重叠、平滑绕行」的 ORCA / 流场人群算法（见仓库 `DynamicAvoidance`）是**相反的两套手感**。本 Feature 走 Brotato 模型。

## 四种移动类型

| 类型 | 颜色 | 行为 |
|---|---|---|
| `Chaser` 基础追击者 | 红 | 直线 beeline 扑向玩家。 |
| `Charger` 冲锋者 | 橙 | 接近后短暂蓄力（原地预兆）→ 朝锁定方向高速猛冲（途中不追踪，可走位躲）→ 慢速恢复。 |
| `Orbiter` 绕圈者 | 青 | 接近到 `orbitRange` 后不再贴脸，而是绕着玩家保持距离打转。 |
| `Jitter` 抖动斜插 | 紫 | 带正弦摇摆的非直线逼近，左右晃着靠近。 |

## 快速使用

**一键演示场景**：菜单 `Tools > UnityScience > Scene Builder > 10 - SwarmChase 土豆兄弟式追击`，进 PlayMode 即可 WASD 控制主角。

**手动接入（无需 Demos 装配层）**：
1. 主角物体：加 `SpriteRenderer` + `WasdMover`。
2. 空物体：加 `SwarmChaseHost`，指定 `config`（一份 `SwarmChaseConfig` 资产，可 `Create > UnityScience > SwarmChase Config`）与 `target`（主角 Transform）。
3. 设置各类型初始生成数量（`chaserCount` 等）。
4. 进 PlayMode。

## 主要类型

| 类型 | 职责 |
|---|---|
| `SwarmChaseConfig` | ScriptableObject，全部可调参数。 |
| `SwarmManager` | 纯 C# 门面：`Tick(dt)` 驱动整群。`TargetPosition`/`PlayerPushDelta`/`Spawn`/`Clear`/`AliveCount`。 |
| `SwarmAgents` | SoA 怪物池 + 空闲栈。 |
| `SwarmGrid` | 均匀空间网格（宽相位邻居查询，零分配）。 |
| `SwarmSteering` | 期望速度 = seek + 分离 + 逐类型修饰。 |
| `SoftBodyResolver` | 位置层重叠挤推（怪-怪 / 怪-玩家）。 |
| `SwarmRenderer` | 池化 SpriteRenderer，从池同步位置/颜色。 |
| `SwarmChaseHost` | MonoBehaviour 入口：装配 + 每帧驱动。 |
| `WasdMover` | 主角 WASD 移动（加速/摩擦）。 |
| `MonsterArchetype` / `ChargePhase` | 类型与冲锋状态机枚举。 |

## SwarmManager API

```csharp
var mgr = new SwarmManager(config);
mgr.Spawn(new Vector2(5, 3), MonsterArchetype.Chaser);   // 生成，返回索引；池满 -1
// 每帧：
mgr.TargetPosition = player.position;                    // 设置追击目标
mgr.Tick(Time.deltaTime);                                // 推进一帧
player.position += (Vector3)mgr.PlayerPushDelta;         // 可选：施加玩家被挤压位移
// 渲染访问：mgr.Capacity / mgr.IsAlive(i) / mgr.GetPosition(i) / mgr.GetArchetype(i) / mgr.GetRadius(i)
```

## Config 关键项

- **体积（按类型）**：`chaserRadius`/`chargerRadius`/`orbiterRadius`/`jitterRadius`——四种怪物各自的碰撞半径（米），按类型固定、可在配置中调整；体积影响渲染缩放、软体挤推占位与出生/场地边界（不改速度等行为）。
- **分离**：`separationRadius`、`separationStrength`（越大越松散、推搡越明显）。
- **软推**：`softPushIterations`、`playerRadius`、`playerPushBack`（玩家被围压时被推开比例，0=不动）。
- **转向**：`steeringAccel`（越大越跟手、越接近瞬时设速度，更像 Brotato）。
- **各类型**：`chaserSpeed`；`chargerSpeed`/`chargeTriggerRange`/`windupTime`/`lungeTime`/`lungeSpeed`/`recoverTime`；`orbiterSpeed`/`orbitRange`/`orbitBand`；`jitterSpeed`/`jitterFreq`/`jitterAmplitude`。

## 取走单独用

拷贝整个 `Features/SwarmChase/` 目录到任意 Unity 2022.3+ 项目即可。无任何 Feature 间依赖；若需要更高数量级（上千），把 `SwarmRenderer` 换成 `Graphics.DrawMeshInstanced` 即可，逻辑层不变。

## 程序集

| asmdef | references |
|---|---|
| `UnityScience.SwarmChase` | `[]`（Feature 独立性硬规则） |
| `UnityScience.SwarmChase.Editor` | `UnityScience.SwarmChase` |
| `UnityScience.SwarmChase.Tests` | `UnityScience.SwarmChase` + TestRunner + nunit |
