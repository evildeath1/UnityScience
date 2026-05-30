# UnityScience 使用手册

本手册集中收录仓库内 **全部 10 个功能模块** 的「使用方法 + 注意事项」，以及 **跨模块集成配方**。每个模块本身仍以各自的 `Features/<Name>/README.md` 为最详细的一手文档，本手册偏重「怎么用 + 有哪些坑」，并把分散在代码各处的关键约束集中沉淀，便于整体浏览与排错。

> 运行环境：Unity 2022.3.10f1 LTS + URP 14.0.8。
> 架构原则见 `docs/architecture.md`，新增模块流程见 `docs/adding-a-feature.md`。

---

## 〇、总览

UnityScience 是一个 **功能合集仓库**：每个 Feature 独立、可单独取走，相互之间无运行时依赖。需要跨 Feature 协作时，由 `Demos/` 装配层通过接口适配器粘合（详见第三章）。

### 模块速查表

| # | 模块 | 一句话 | 类型 | 需手动注册 URP Feature | WebGL |
|---|---|---|---|:---:|:---:|
| 1 | **EntityFramework** | SoA 实体池 + 宽相位碰撞 + GPU Instancing 批渲染 | Runtime | 否 | ✅ |
| 2 | **SDFFrameBlend** | SDF 帧间平滑混合（消除帧切换锯齿） | Runtime | 否 | ✅ |
| 3 | **SDFGenerator** | 8SSEDT 生成 SDF 纹理 | 纯 Editor | — | — |
| 4 | **ParticleToSpriteSheet** | 粒子系统逐帧捕获为精灵图集（可附带 SDF） | 纯 Editor | — | — |
| 5 | **Light2D** | 2D 点光源 + 软阴影 | Runtime + URP | **是** | ✅ |
| 6 | **DynamicAvoidance** | 流场 + ORCA 动态避障（2D 俯视） | Runtime | 否 | ✅ |
| 7 | **SpineGPUAnimation** | Spine 骨骼烘焙到纹理 + GPU 蒙皮 | Runtime + Editor | 否 | ✅ |
| 8 | **FogOfWar** | SLG 大地图迷雾（解锁/选中/溶解 + 流动云） | Runtime + Editor | 否 | ✅ |
| 9 | **ScreenMirror** | 屏幕抓取镜面反射 | Runtime + URP | **是** | ✅ |
| 10 | **RainWeather** | 2D 雨水天气全屏后处理 + 地面涟漪/积水 | Runtime + URP | **是** | ✅ |

### 阅读指引

- 只想用某一个模块 → 直接看对应小节（第二章）。
- 想把两个模块接起来 → 看第三章「跨模块集成配方」。
- 想把某模块搬到别的工程 → 看第一章「如何取走单个 Feature」。

---

## 一、通用前置

### 如何取走单个 Feature

每个 Feature 自包含。以搬走 Light2D 为例：

1. 复制 `Assets/UnityScience/Features/Light2D/` **整个目录** 到目标工程。
2. 该目录内的 `Runtime/`、`Editor/`、`Tests/`（及 `URP/`）各自带 asmdef，**Runtime asmdef 的 references 为空**，不依赖任何其他 Feature。
3. 如需让该 Feature 读到目标工程的数据，实现它对外暴露的接口即可（如 Light2D 的 `IOccluderProvider`）。

> 验证独立性的最严格手段：临时把其他 Feature 目录移出 `Assets/`，确认目标 Feature 仍能编译。

### URP RendererFeature 通用注册步骤（Light2D / ScreenMirror / RainWeather 共用）

这三个模块依赖 URP 的 `ScriptableRendererFeature`，**必须手动注册**才能生效：

1. 在 Project 里定位当前使用的 **UniversalRendererData**（通常在 `Assets/Settings/` 下，名字形如 `*Renderer.asset`）。
2. 选中它，Inspector 中点 **Add Renderer Feature**，选择对应的 Feature：
   - `Light2D Renderer Feature`
   - `Screen Mirror Renderer Feature`
   - `Rain Weather Renderer Feature`
3. **每个相机使用的 RendererData 都要各加一次**（多 RendererData 工程尤其注意）。

> 三者均通过静态 Registry 解耦：组件 `OnEnable` 自动注册到 Registry，RendererFeature 从 Registry 读取活跃对象。**无活跃对象时 Pass 直接 return，零开销**。

### 通用约定

- 所有 Shader **不使用 Compute Shader / MRT / GrabPass**，WebGL 兼容。
- Runtime **运行时零分配**：数组在初始化时一次性预分配，帧循环内不 `new`。
- 所有 Editor 工具入口集中在菜单 **`Tools > UnityScience`** 下；配置资产集中在 **`Assets > Create > UnityScience`** 下。
- 代码注释、`[Header]`、`[Tooltip]`、`Debug.Log` 一律中文。

---

## 二、各模块手册

### 1. EntityFramework

> SoA 实体池 + 宽相位网格碰撞 + GPU Instancing 批渲染。纯 C# 逻辑，无 URP 依赖，WebGL 兼容。

**程序集**：`UnityScience.EntityFramework`（Runtime，references 空）/ `UnityScience.EntityFramework.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `EntityManager` | `Runtime/Core/` | SoA 实体池（位置/速度/碰撞/层/精灵等并行数组） |
| `MovementSystem` | `Runtime/Systems/` | 欧拉积分 `pos += vel * dt` |
| `CollisionSystem` | `Runtime/Systems/` | 宽相位网格 + 窄相位 + Enter/Stay/Exit 事件 |
| `SpriteInstanceManager` | `Runtime/Systems/` | 按精灵分组 GPU Instancing 渲染 |
| `EntityConfig` / `RenderConfig` / `CollisionConfig` | `Runtime/Configs/` | 配置 ScriptableObject |
| `ISpriteFrameOverride` | `Runtime/Rendering/` | 逐帧 UV 覆盖接口（供 SDFFrameBlend 接入） |

**使用方法**

框架是「无容器」设计——没有总入口 MonoBehaviour，由你自己 `new` 各系统并按顺序驱动（通常在一个 GameManager 里）：

```csharp
// 初始化（一次性预分配）
var em        = new EntityManager(capacity: 20000, maxEvents: 10000);
var movement  = new MovementSystem(em);
var collision = new CollisionSystem(em, collisionConfig, worldW, worldH, maxEvents: 10000);
var renderer  = new SpriteInstanceManager(em, renderConfig);

// 碰撞层矩阵必须显式配置（默认全 false 不检测）
collisionConfig.SetLayerCollision(0, 1, collide: true, timeSlice: 1); // 玩家 vs 敌人，每帧
collisionConfig.SetLayerCollision(1, 2, collide: true, timeSlice: 2); // 敌人 vs 玩家子弹，每 2 帧

// 生成实体（直接写 SoA 数组）
int idx = em.Spawn();                 // 返回索引；池满返回 -1
if (idx >= 0) {
    em.Positions[idx]     = new Vector2(0, 0);
    em.Velocities[idx]    = new Vector2(1, 0);
    em.ColliderTypes[idx] = 0;        // 0=Circle（半径存 ColliderSizes.x），1=AABB（半尺寸存 ColliderSizes）
    em.ColliderSizes[idx] = new Vector2(0.5f, 0.5f);
    em.LayerMasks[idx]    = 1;        // 图层：0=玩家 1=敌人 2=玩家子弹 3=敌人子弹
    em.SpriteIds[idx]     = 0;
}

// 每帧驱动
movement.Update(Time.deltaTime);
collision.Update(frameCount++);
renderer.Render();

// 读碰撞事件
var events = collision.GetEvents(out int count);
for (int i = 0; i < count; i++) {
    var e = events[i];                // e.entityA, e.entityB, e.type(0=Enter,1=Stay,2=Exit)
}
```

**配置要点**

- `EntityConfig`：`maxEntityCount`、`maxCollisionEvents`（决定预分配规模）。
- `CollisionConfig`：`gridCellSize`（宽相位网格格子尺寸）、`maxColliderRadius`；`SetLayerCollision(a, b, collide, timeSlice)` 配置层对碰撞与检测频率。
- `RenderConfig`：`spriteAtlas`、`spriteUVs`、`instanceMaterial`。

**⚠️ 注意事项**

- **碰撞层矩阵默认全 `false`**——不调用 `SetLayerCollision` 则任何两层都不检测碰撞，这是最常见的「碰撞不触发」原因。
- `gridCellSize` 应 **≥ 2 × maxColliderRadius**，否则跨格碰撞可能漏检。
- `Spawn()` 池满返回 **-1**，必须判负再使用。
- 槽位会被复用，**外部维护的并行数组需在复用时清理**：订阅 `EntityManager.EntitySpawned` / `EntityDespawned` 事件做清理。
- 碰撞体类型编码固定：**0 = Circle（半径放在 `ColliderSizes.x`）**，**1 = AABB（半尺寸放在 `ColliderSizes`）**。
- 实体数据全部 **直接 SoA 下标访问**（`em.Positions[idx]` 等），没有包装对象。

---

### 2. SDFFrameBlend

> 把 SDF 精灵帧序列做帧间平滑混合，消除帧切换时的轮廓锯齿。挂在任意 MeshRenderer 上。WebGL 兼容。

**程序集**：`UnityScience.SDFFrameBlend`（Runtime，references 空）/ `UnityScience.SDFFrameBlend.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `SDFFrameAnimator` | `Runtime/Systems/` | MonoBehaviour 动画器（播放/暂停/跳转） |
| `SDFFrameData` | `Runtime/Data/` | 帧 UV 表 + fps（ScriptableObject） |
| `UnityScience/SDFFrameBlend` | `Runtime/Shaders/` | 双帧 SDF 采样 + lerp + 阈值化 |

**使用方法**

1. 先用 **ParticleToSpriteSheet + SDFGenerator** 烘焙出「颜色图集 + SDF 图集」（见第 4 节）。
2. `Assets > Create > UnityScience > SDFFrameData` 创建数据资产，填入 `frameUVs` / `fps`。
3. 在带 MeshRenderer 的物体上挂 `SDFFrameAnimator`，材质用 `UnityScience/SDFFrameBlend` Shader：

```csharp
var animator  = GetComponent<SDFFrameAnimator>();
animator.data = mySDFFrameData;
animator.Play();                     // playOnAwake 默认 true
animator.Pause();
animator.SetNormalizedTime(0.5f);    // 跳到中点
animator.Stop();
```

**配置要点**

- `SDFFrameAnimator`：`loop`、`playOnAwake`、`sdfThreshold`（[0,1] 默认 0.5）、`sdfSoftness`（[0,0.2] 默认 0.02）。
- `SDFFrameData`：`frameCount`、`fps`、`frameUVs[]`（每帧 offset/scale）、`sdfMaxDistance`。

**⚠️ 注意事项**

- 依赖 **预先烘焙好的 SDF 图集**；没有 SDF 数据无法工作。SDF 图集应把距离场存在某个通道（R）。
- 渲染时 **同时采样 FrameA / FrameB 两帧**，先线性插值再阈值化——所以过渡平滑无锯齿，但单帧采样成本约为普通精灵的 2 倍。
- `sdfThreshold` 控制轮廓粗细、`sdfSoftness` 控制边缘羽化，二者需配合 SDF 生成时的 `maxDistance` 调。
- **与 EntityFramework 批渲染集成不直接用本组件**，而是在 Demos 层实现 `ISpriteFrameOverride`（见第三章配方 A）。

---

### 3. SDFGenerator（纯 Editor）

> 8SSEDT 算法生成亚像素精度的 SDF 纹理。可处理单图或打包多帧为 SDF 图集。纯编辑器工具。

**程序集**：`UnityScience.SDFGenerator.Editor`（references 空）/ `UnityScience.SDFGenerator.Tests`。
命名空间：`UnityScience.Editor.SDFGenerator`（历史遗留）。

**核心类型**：静态类 `SDFGenerator`（`Editor/SDFGenerator.cs`）。

**使用方法**

作为代码 API 调用（通常被 ParticleToSpriteSheet 间接使用）：

```csharp
using SDFGen = UnityScience.Editor.SDFGenerator.SDFGenerator;

// 单图：生成 R8 SDF 纹理
Texture2D sdf = SDFGen.GenerateSDF(sourceTexture, maxDistance: 16f);
// 多帧打包：columns=0 时自动取 ceil(sqrt(frameCount))
Texture2D sheet = SDFGen.PackSDFSheet(frames, columns: 0, maxDistance: 16f);
```

**⚠️ 注意事项**

- **纯 Editor**，无 Runtime 程序集，不能在运行时调用。
- 输出归一化到 `[0,1]`，**0.5 = 边界**，>0.5 内部、<0.5 外部。Shader 中用 `(value - 0.5) / maxDistance` 还原为带符号距离（单位：源像素）。
- 以 **源图 alpha 通道** 作为边界依据；源图需带正确 alpha。
- `maxDistance` 越大可表达的距离范围越广，但精度（量化步长）越粗，需与下游 Shader 阈值匹配。

---

### 4. ParticleToSpriteSheet（纯 Editor）

> 把 ParticleSystem 逐帧捕获，自动裁边并打包为精灵图集，可选同时烘焙 SDF 图集。纯编辑器工具。

**程序集**：`UnityScience.ParticleToSpriteSheet.Editor`（references: `UnityScience.SDFGenerator.Editor`）/ `UnityScience.ParticleToSpriteSheet.Tests`。
命名空间：`UnityScience.Editor.ParticleToSpriteSheet`。

**核心类型**：`ParticleToSpriteSheetWindow`（EditorWindow）+ `ParticleCapturer` / `BoundsCalculator` / `SpriteSheetPacker` / `FrameSequencePreview`。

**使用方法**

1. 打开菜单 **`Tools > UnityScience > Particle To Sprite Sheet`**。
2. 把 ParticleSystem Prefab 拖入 `_prefab` 字段。
3. 调 `_fps`（1–120）/ `_scale`（0.25–4）/ `_exportFormat`（Sheet / IndividualPNGs / Both）。
4. 点 **Preview** 实时预览帧序列。
5. 点 **Export** 导出到 `_exportDir`（默认 `Assets/Export/SpriteSheets`）：
   - `SpriteSheet`：单张图集 + 元数据 JSON（frameCount/columns/rows/帧宽高/fps/sdf 路径等）。
   - `IndividualPNGs`：每帧独立 PNG。
6. 勾选 **Generate SDF**（设 `_sdfMaxDistance`，默认 16）时，额外产出 `{prefab}_sdf.png`，供 SDFFrameBlend 使用。

**⚠️ 注意事项**

- **纯 Editor**，编辑器工作流工具，不参与运行时。
- 勾选 Generate SDF 才会产出 SDF 图集；这是 SDFFrameBlend 的输入来源。
- 导出 Sheet 会附带 **元数据 JSON**，下游构建 `SDFFrameData` 时按其中的列数/帧数/帧尺寸计算 `frameUVs`。
- 依赖 `SDFGenerator.Editor`（同为 Editor 程序集间的合理工作流依赖，不违反 Feature 独立性）。

---

### 5. Light2D

> 2D 点光源 + 软阴影。CPU 阴影几何 + 单 RT 累积合成，无 Compute / MRT，WebGL 兼容。可完全独立于 ECS 使用。**需手动注册 URP RendererFeature。**

**程序集**：`UnityScience.Light2D`（Runtime，references 空）/ `UnityScience.Light2D.URP`（隔离 URP 依赖）/ `UnityScience.Light2D.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `Light2DManager` | `Runtime/Systems/` | MonoBehaviour 入口：光源/遮挡/Provider API |
| `Light2DData` | `Runtime/Core/` | SoA 光源 + 静态遮挡边数据 |
| `OccluderEdge` | `Runtime/Core/` | 遮挡边结构（Start, End） |
| `Light2DConfig` | `Runtime/Configs/` | 容量/外观/性能配置 |
| `IOccluderProvider` | `Runtime/Adapter/` | 外部动态遮挡数据源接口 |
| `Light2DRendererFeature` | `URP/Runtime/` | URP 合成 Pass（需手动注册） |

**使用方法**

1. `Assets > Create > UnityScience > Light2DConfig` 创建配置资产。
2. GameObject 挂 `Light2DManager`，把 Config 赋给 `config` 字段；四个材质字段 **留空**（`Awake` 自动按 Shader 名创建）。
3. **在 UniversalRendererData 添加 `Light2D Renderer Feature`**（见第一章通用步骤）。
4. 运行时操作光源与遮挡：

```csharp
var mgr = GetComponent<Light2DManager>();

int lightId = mgr.AddLight(
    pos:         new Vector2(0, 0),
    color:       Color.yellow,
    radius:      20f,
    intensity:   1.5f,
    falloff:     2f,                        // 衰减指数
    softness:    0.3f,                      // 半影角度(rad)
    shadowColor: new Color(0.1f, 0, 0.2f)); // 阴影绝对覆盖色

int wallId = mgr.AddOccluderRect(new Vector2(5, 0), new Vector2(2, 4));

mgr.SetLightPosition(lightId, newPos);
mgr.SetShadowColor(lightId, Color.black);

// 每帧（LateUpdate）：Composite 由 RenderPass 自动完成
mgr.UpdateAndRender();
```

**配置要点**

- `ambientColor`（无光区基底色）、`maxLights`（默认 32）、`maxOccluders`（默认 256）。
- `downscale`（Full / Half / Quarter，光照 RT 降采样换性能）、`blurQuality`（None / Low / Medium，软阴影模糊）。

**⚠️ 注意事项**

- **必须手动注册 `Light2D Renderer Feature`**，否则光照不会合成到画面——这是最常见的「灯没效果」原因。每个相机的 RendererData 各加一次。
- **遮挡边必须 CCW（逆时针）绕序**：边的右垂直方向为外法线，朝向光源的「前面」会被背面剔除跳过。绕序反了会导致该遮挡物/Provider **完全失效**。`AddOccluderRect` 已自动按 CCW 展开。
- 材质字段留空让其自动创建；手动赋错 Shader 会渲染异常。
- `UpdateAndRender()` 应在 **LateUpdate** 调；Composite 阶段由 RenderPass 在 `AfterRenderingOpaques` 完成，无需手动调。
- 每盏灯 **独立 shadowColor**；多灯阴影重叠按 blend 顺序混合（最后写入的灯占主导）。
- 接入动态遮挡走 `IOccluderProvider`（见第三章配方 B）。

---

### 6. DynamicAvoidance

> 流场 + ORCA 动态避障，2D 俯视。纯 C# 逻辑，三接口解耦，零 GC。WebGL 支持 1000–2000 agent。

**程序集**：`UnityScience.DynamicAvoidance`（Runtime，references 空）/ `UnityScience.DynamicAvoidance.Editor` / `UnityScience.DynamicAvoidance.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `AvoidanceManager` | `Runtime/Core/` | 对外门面（非 MonoBehaviour） |
| `AvoidanceConfig` | `Runtime/Configs/` | 容量/LOD/流场/ORCA 配置 |
| `IAgentProvider` | `Runtime/Adapter/` | agent 数据源（位置/偏好速度/半径，并写回速度） |
| `IObstacleProvider` | `Runtime/Adapter/` | 静态遮挡 cell mask 源 |
| `IGoalSource` | `Runtime/Adapter/` | 目标点映射源 |
| `DebugRenderer` | `Runtime/Debug/` | 流场箭头 / 邻居连线 / 帧统计 overlay |

**使用方法**

`AvoidanceManager` 不是 MonoBehaviour，需自己 `new` 并在某个 MonoBehaviour 里驱动：

```csharp
var cfg = ScriptableObject.CreateInstance<AvoidanceConfig>(); // 或 Create 菜单创建资产
var mgr = new AvoidanceManager(cfg);

mgr.SetAgentProvider(agentProvider);       // 实现 IAgentProvider
mgr.SetObstacleProvider(obstacleProvider); // 实现 IObstacleProvider
mgr.SetGoalSource(goalSource);             // 实现 IGoalSource

// 每帧唯一驱动点（推荐 FixedUpdate / LateUpdate）
mgr.Tick(Time.deltaTime, mainCamera.transform.position);

var stats = mgr.GetStats();  // AgentCount / TickMs / OrcaMs / LOD 分布 等
```

`Assets > Create > UnityScience > Avoidance > Config` 创建配置资产。

**配置要点**

- 容量：`maxAgents`（默认 2048）、`agentNeighborRadius`、`maxNeighborsNear/Mid`。
- LOD：`lodNearRadius` / `lodMidRadius`（按距相机分 Near/Mid/Far）、`midTimeSliceFrames`。
- 流场：`cellsPerChunk`、`flowFieldCellSize`、`flowFieldCacheSize`（LRU）、`bakeBudgetMsPerFrame`。
- ORCA：`timeHorizonAgent` / `timeHorizonObstacle`；到达 `arrivalRadius`、`separationStrength`。

**⚠️ 注意事项**

- `AvoidanceManager` **非 MonoBehaviour**，自己持有并 `Tick` 驱动；不要找它的组件。
- `IObstacleProvider` 的 mask 编码：**0 = 可通过，非 0 = 阻挡**；mask 长度必须 == `CellsPerChunk × CellsPerChunk`。
- 目标移动后需 **递增 `IGoalSource.GetGoalVersion`**，否则流场缓存不会重烘、agent 朝旧目标走。
- LRU 流场缓存按 `(chunkCoord, goalId, goalVersion)` 三元组缓存；缓存抖动（`LruThrash`）说明 `flowFieldCacheSize` 偏小。
- Far 档 agent 复用上一帧速度、Mid 档按 `midTimeSliceFrames` 时间切片，是性能与精度的权衡。
- 性能门槛：Standalone 1500 agent ≥ 30fps、WebGL 1000 agent ≥ 30fps，**每帧 GC.Alloc == 0**。

---

### 7. SpineGPUAnimation

> 把 Spine 骨骼动画烘焙到纹理，运行时 GPU 蒙皮。Runtime 零 Spine 依赖（仅烘焙时 Editor 依赖 spine-unity）。WebGL 兼容，仅 URP。

**程序集**：`UnityScience.SpineGPUAnimation`（Runtime，references 空）/ `UnityScience.SpineGPUAnimation.Editor`（references 含 spine-unity）/ `UnityScience.SpineGPUAnimation.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `GPUSpineAnimator` | `Runtime/Systems/` | 播放/CrossFade/读骨骼矩阵 |
| `GPUBoneAttachment` | `Runtime/Systems/` | 让 Transform 跟随某根骨骼 |
| `GPUAnimationData` | `Runtime/Data/` | 骨骼数/片段表/骨骼名（ScriptableObject） |
| `UnityScience/SpineGPUSkinning` | `Runtime/Shaders/` | 顶点蒙皮（采样骨骼纹理） |

**使用方法**

1. 菜单 **`Tools > UnityScience > Spine GPU Animation Baker`**，输入 SkeletonDataAsset，一键烘焙生成：骨骼纹理 PNG + 蒙皮网格 + `GPUAnimationData` + 材质。
2. 运行时挂 `GPUSpineAnimator`（自带 `[RequireComponent(MeshFilter, MeshRenderer)]`）：

```csharp
var animator      = GetComponent<GPUSpineAnimator>();
animator.animData = bakedData;
animator.Play("idle", loop: true);
animator.CrossFade("attack", fadeDuration: 0.2f);

// 武器跟手：挂 GPUBoneAttachment
var att      = weapon.AddComponent<GPUBoneAttachment>();
att.animator = animator;
att.boneName = "hand_R";       // 必须在 GPUAnimationData.boneNames 内

// CPU 读骨骼世界矩阵（需纹理可读）
Matrix4x4 m = animator.GetBoneMatrix("head");
```

**⚠️ 注意事项**

- **`GetBoneMatrix()` 需要骨骼纹理勾选 Read/Write**，否则 CPU 读取失败；勾选会增加内存占用。仅在需要 CPU 读骨骼（如挂载点）时开启。
- 烘焙（Editor）依赖 **spine-unity**；但 **Runtime 程序集零 Spine 依赖**，发布产物不带 Spine。
- Shader 仅支持 **URP**，不支持 Built-in RP。
- 骨骼纹理编码：每骨骼每帧 2 像素（2D 仿射矩阵）；**纹理宽 = boneCount × 2，高 = 所有片段总帧数**。
- `CrossFade` 时 Shader 同时采样两个片段按权重 lerp，成本略高于单片段。
- `GPUBoneAttachment.boneName` 必须存在于 `boneNames` 中，否则跟随失效。

---

### 8. FogOfWar

> SLG 大地图迷雾：RGB Mask 分工（R=解锁 / G=选中 / B=溶解）+ 双向流动云 + 投影 Pass。单 Quad 双 Pass，WebGL 兼容。**无需 RendererFeature。**

**程序集**：`UnityScience.FogOfWar`（Runtime，references 空）/ `UnityScience.FogOfWar.Editor` / `UnityScience.FogOfWar.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `FogOfWarManager` | `Runtime/Core/` | 入口：解锁/回云/选中/视野/坐标转换 |
| `FogOfWarConfig` | `Runtime/Configs/` | 网格/云层/边缘/投影/选中/溶解/视野配置 |
| `FogGrid` / `DissolveTimer` | `Runtime/Core/` | CPU Color32[] + GPU 上传（dirty 才传）/ 零分配溶解计时器 |
| `GridPicker` | `Runtime/Systems/` | 鼠标射线拾取（左键解锁、右键选中） |
| `UnityScience/FogOfWar` | `Runtime/Shaders/` | 双 Pass（投影 + 云主体），屏幕空间采样 Mask |

**使用方法**

1. 菜单 **`Tools > UnityScience > Fog Texture Generator`** 程序化生成云/溶解贴图 + 默认 `FogOfWarConfig.asset`（或 `Assets > Create > UnityScience > FogOfWar > Config` 手动建）。
2. 建一个 Quad，材质用 `UnityScience/FogOfWar` Shader；scale 设为 `gridSize × cellSize`。
3. 挂 `FogOfWarManager`，赋 `config` 与 `fogRenderer`（同物体的 MeshRenderer），调用 `Initialize`：

```csharp
mgr.Initialize(config);

mgr.Unlock(x, y);                       // 解锁：R 即时置位 + B 正向溶解动画
bool open = mgr.IsUnlocked(x, y);
mgr.Select(x, y);                       // 选中闪烁（G 通道）
mgr.ClearSelection();

var cell = mgr.WorldToCell(worldPos, FogOfWarConfig.GridAnchor.Floor);

// 视野跟随（每帧）
mgr.RevealCircle(playerWorldPos, radius);
// EndViewerFrame 由 LateUpdate 自动收尾（手动也可）
```

可选挂 `GridPicker`（设 `targetCamera` / `fog` / `planeZ`）做鼠标交互。

**配置要点**

- 网格：`gridSize`（默认 128，Mask 贴图同分辨率）、`cellSize`、`gridAnchor`（Floor/Round）、`gridOrigin`。
- 视野：`defaultVisionRadius`、`refogDuration`、`clearUnlockOnRefog`。
- 表现：云层 `cloudTilingA/B`+`cloudSpeedA/B`、`edgeSoftness`、`dissolveDuration`、`selectBlinkSpeed`。

**⚠️ 注意事项**

- 使用前 **必须 `Initialize(config)`**；可重复调用（会先释放旧资源）。
- `fogRenderer` 必须是用 **`UnityScience/FogOfWar` Shader** 的 MeshRenderer。
- Quad scale 必须 = `gridSize × cellSize`，否则世界坐标与格子错位。
- 数据/表现解耦：**R 通道即时写（数据），B 通道缓动推进（表现）**——查询用 `IsUnlocked`（看 R），与动画无关。
- `WorldToCell` 的 **Floor / Round 锚点要与场景摆放一致**，否则边界格子偏移。
- Mask 贴图用 Bilinear 采样让相邻格 B 通道平滑过渡；这是软边缘的来源。
- **无需注册 RendererFeature**，走标准 URP 透明队列即可。

---

### 9. ScreenMirror

> URP RendererFeature 在可配置阶段降采样抓 cameraColor 成全局纹理，镜面 Shader 屏幕空间采样（UV 偏移 + 水平镜像插值 + 法线流动扭曲）。WebGL 兼容。**需手动注册 URP RendererFeature。**

**程序集**：`UnityScience.ScreenMirror`（Runtime，references 空）/ `UnityScience.ScreenMirror.URP`（隔离 URP 依赖）/ `UnityScience.ScreenMirror.Editor` / `UnityScience.ScreenMirror.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `ScreenMirrorSurface` | `Runtime/` | 镜面组件（参数 + 自动注册到 Registry） |
| `ScreenMirrorRegistry` | `Runtime/` | 活跃镜面静态注册表 |
| `ScreenMirrorRendererFeature` | `URP/Runtime/` | 抓屏 Pass（需手动注册） |
| `UnityScience/ScreenMirror` | `Runtime/Shaders/` | 屏幕空间采样 + 镜像 + 法线扭曲 |

**使用方法**

1. **在 UniversalRendererData 添加 `Screen Mirror Renderer Feature`**（设 `captureEvent` / `downsample`）。
2. 菜单 **`Tools > UnityScience > Screen Mirror > Create Mirror Quad`** 一键创建镜面 Quad（或手动建 Quad + `UnityScience/ScreenMirror` 材质）。
3. 挂 `ScreenMirrorSurface`（自动注册），调参后调 `Apply()`：

```csharp
var surface = quad.AddComponent<ScreenMirrorSurface>();
surface.flipBlend       = 1f;                     // 0=直采(透视) 1=左右翻转(镜像)
surface.distortStrength = 0.02f;
surface.flowSpeed       = new Vector2(0.5f, 0.2f);
surface.normalMap       = myNormalMap;            // 留空则不扭曲
surface.Apply();                                   // 运行时改参后刷新 MPB
```

**配置要点**

- 组件：`uvOffset`、`flipBlend`[0,1]、`distortStrength`、`flowSpeed`、`normalMap`、`tint`。
- Feature：`captureEvent`（默认 AfterRenderingOpaques）、`downsample`（Full / Half / Quarter，默认 Half）。

**⚠️ 注意事项**

- **必须注册 `Screen Mirror Renderer Feature`**，否则无抓屏纹理、镜面为黑。
- **反馈循环约定**：镜面物体的渲染阶段 **必须晚于** `captureEvent`。默认（AfterRenderingOpaques 抓屏 + 镜面走透明队列）已满足；若把镜面放进不透明队列且早于抓屏，会把自己抓进 buffer 产生 **反馈/拖影**。
- 运行时改参数后必须调 `Apply()` 才生效（OnValidate 已覆盖编辑器调参）。
- 部分平台（D3D vs GLES）可能 **Y 轴反向**：画面上下颠倒时在 Shader 片元取反 `screenUV.y`。
- 无活跃镜面（`Registry.Count == 0`）时 Pass 直接 return，零开销。

---

### 10. RainWeather

> 2D 雨水天气：全屏 URP 后处理（多层 UV 雨丝 + 镜头水珠折射 + 湿润压暗 + 雷电闪白）+ 世界空间地面涟漪/积水。晴↔暴雨强度过渡。WebGL 兼容。**需手动注册 URP RendererFeature。**

**程序集**：`UnityScience.RainWeather`（Runtime，references 空）/ `UnityScience.RainWeather.URP`（隔离 URP 依赖）/ `UnityScience.RainWeather.Editor` / `UnityScience.RainWeather.Tests`。

**核心类型**

| 类型 | 路径 | 用途 |
|---|---|---|
| `RainWeatherController` | `Runtime/` | 入口：强度过渡 / 触发雷电 |
| `RainWeatherConfig` | `Runtime/` | 雨丝/水珠/压暗/雷电/地面配置 |
| `RainGroundSurface` | `Runtime/` | 地面涟漪/积水组件 |
| `RainWeatherRegistry` | `Runtime/` | 活跃控制器静态注册表 |
| `RainWeatherRendererFeature` | `URP/Runtime/` | 全屏合成 Pass（需手动注册） |
| `UnityScience/RainWeather` / `UnityScience/RainGround` | `Runtime/Shaders/` | 全屏雨效 / 地面涟漪 |

**使用方法**

最快路径（菜单三连）：

1. **`Tools > UnityScience > RainWeather > Generate Textures`** — 生成 rainTex/noiseTex + 默认 `RainWeatherConfig.asset`。
2. **`Tools > UnityScience > RainWeather > Create Rain Weather Controller`** — 建控制器并关联 Config。
3. **`Tools > UnityScience > RainWeather > Create Rain Ground Quad`** — 建地面涟漪 Quad。
4. **在 UniversalRendererData 添加 `Rain Weather Renderer Feature`**（设 `renderEvent`，默认 AfterRenderingTransparents）。

运行时控制：

```csharp
var controller = GetComponent<RainWeatherController>();
controller.SetWeather(1f, 3f);   // 3 秒过渡到暴雨(intensity 0~1)
controller.SetWeather(0f, 5f);   // 5 秒放晴
controller.TriggerLightning();   // 立即闪电
float now = controller.CurrentIntensity;
```

**配置要点**

- 强度：`defaultIntensity`、`transitionDuration`。
- 雨丝：`layer1/2/3`（三层景深 tiling/speed）、`windTilt`、`rainBrightness`。
- 水珠/压暗：`dropletDensity`、`refractStrength`、`wetTint`。
- 雷电：`lightningInterval`、`lightningDecay`。
- 地面：`rippleSpeed/Strength/Freq`、`puddleTint`、`wetGloss`。

**⚠️ 注意事项**

- **必须注册 `Rain Weather Renderer Feature`**，否则全屏雨效不渲染。
- **仅 PlayMode 生效**（无 ExecuteAlways），Editor 编辑态不预览。
- **打包防 Shader Stripping**：把 `UnityScience/RainWeather` 与 `UnityScience/RainGround` 两个 Shader 加入 **Project Settings > Graphics > Always Included Shaders**，或确保场景里有引用它们的 Material，否则打包后雨效消失。
- 地面联动：`RainWeatherController` 通过全局 `Shader.SetGlobalFloat("_GlobalRainIntensity", ...)` 驱动地面材质；地面 Quad 需用 `UnityScience/RainGround` 材质 + 挂 `RainGroundSurface`（改参后调 `Apply()`）。禁用控制器会复位全局强度为 0。
- 部分平台 Blit 可能 Y 轴反向：雨丝方向反了时在 Shader 取反 `uv.y`。
- 无活跃控制器时 Pass 直接 return，零开销。

---

## 三、跨模块集成配方（Demos 装配层）

> **总原则**：Feature 之间无运行时依赖。被依赖方在自己的 Runtime 下定义接口；依赖方 **不直接引用**，而是在 `Demos/Runtime/`（唯一允许跨 Feature 引用的位置）写 Adapter 实现该接口，装配时注入。下面的 Adapter 都可在 `Demos/Runtime/` 找到现成实现作模板。

### 配方 A：EntityFramework × SDFFrameBlend（帧动画批渲染）

接口 `ISpriteFrameOverride`（定义于 `Features/EntityFramework/Runtime/Rendering/`）。

```
EntityFramework 定义:  ISpriteFrameOverride
Demos 实现:           EntitySDFFrameOverride（持有 SDFFrameData[] 注册表）
装配:                 spriteInstanceManager.SetFrameOverride(override, sdfMaterial, threshold, softness);
```

要点：Adapter 在 `TryGet(animDataId, time, ...)` 里调 `SDFFrameData.GetFrameInterpolation` 返回 FrameA/FrameB UV + lerp。每个实体设 `em.AnimEnabled[idx]=true`、`em.AnimDataIds[idx]=注册表下标`、`em.AnimTimes[idx]=时间`。`SetFrameOverride` 的 override 与 material **必须同时非空或同时为空**。

### 配方 B：Light2D × EntityFramework（实体作为遮挡物）

接口 `IOccluderProvider`（定义于 `Features/Light2D/Runtime/Adapter/`）。

```
Light2D 定义:   IOccluderProvider
Demos 实现:     EntityLight2DOccluderAdapter（读 EntityManager SoA，输出 OccluderEdge[]）
装配:           lightManager.AttachOccluderProvider(adapter);
```

要点：`CollectEdges(buffer, writeOffset)` 把实体边写入 buffer，返回写入条数；`MaxEdges` 声明单帧上限。**输出边必须 CCW 绕序**（否则被 Light2D 背面剔除）。

### 配方 C：DynamicAvoidance × EntityFramework（ECS 实体避障）

三接口 `IAgentProvider` / `IObstacleProvider` / `IGoalSource`（定义于 `Features/DynamicAvoidance/Runtime/Adapter/`）。

```
Demos 实现:  EntityAgentAdapter（PullSnapshot 从 em 读位置/速度 → PushResults 写回速度）
            TilemapObstacleAdapter（提供静态遮挡 cell mask）
            GoalDispatcher（提供目标点映射）
装配:        mgr.SetAgentProvider(...) / SetObstacleProvider(...) / SetGoalSource(...)
```

要点：批量接口——一次 `Tick` 只调 `PullSnapshot` / `PushResults` 各一次（避免逐 agent 跨接口）。ORCA 输出写回 `em.Velocities` 后，由 `MovementSystem` 继续积分。

### 配方 D：资产生产管线（Editor 烘焙 → 运行时播放）

```
ParticleToSpriteSheet（捕获粒子帧 + 调用 SDFGenerator 烘 SDF 图集）
        ↓ 导出 颜色图集 + SDF 图集 + 元数据 JSON
SDFFrameData（按元数据填 frameUVs / fps）
        ↓
SDFFrameAnimator（运行时播放，平滑帧混合）
   或  EntitySDFFrameOverride（接入 EntityFramework 批渲染，见配方 A）
```

要点：这是一条 **编辑器期产出资产 → 运行时消费** 的链路；`SDFGenerator` 与 `ParticleToSpriteSheet` 均为纯 Editor，不进运行时。

---

## 附录

### A. 对外协作接口清单

| 接口 | 定义位置 | 用途 | 已知实现（Demos） |
|---|---|---|---|
| `ISpriteFrameOverride` | `Features/EntityFramework/Runtime/Rendering/` | 为批渲染提供逐帧 UV 覆盖 | `EntitySDFFrameOverride.cs` |
| `IOccluderProvider` | `Features/Light2D/Runtime/Adapter/` | 为 Light2D 提供遮挡边 | `EntityLight2DOccluderAdapter.cs` |
| `IAgentProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供 agent 数据并接收避障速度 | `EntityAgentAdapter.cs` |
| `IObstacleProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供静态遮挡 cell mask | `TilemapObstacleAdapter.cs` |
| `IGoalSource` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供目标点映射 | `GoalDispatcher.cs` |

### B. Editor 菜单项清单（`Tools > UnityScience` 下）

| 菜单路径 | 模块 | 作用 |
|---|---|---|
| `Particle To Sprite Sheet` | ParticleToSpriteSheet | 打开粒子帧捕获窗口 |
| `Spine GPU Animation Baker` | SpineGPUAnimation | 烘焙 Spine 骨骼到纹理 |
| `Fog Texture Generator` | FogOfWar | 生成云/溶解贴图 + Config |
| `Screen Mirror / Create Mirror Quad` | ScreenMirror | 一键创建镜面 Quad |
| `RainWeather / Generate Textures` | RainWeather | 生成雨丝/噪声贴图 + Config |
| `RainWeather / Create Rain Weather Controller` | RainWeather | 创建天气控制器 |
| `RainWeather / Create Rain Ground Quad` | RainWeather | 创建地面涟漪 Quad |
| `Avoidance / Flow Field Bake Tester` | DynamicAvoidance | 流场烘焙测试工具 |
| `Scene Builder` | Demos | 一键生成各演示场景（位于 Demos/Editor） |

> 配置资产创建菜单均在 `Assets > Create > UnityScience` 下：`EntityConfig` / `RenderConfig` / `CollisionConfig` / `Light2DConfig` / `SDFFrameData` / `GPUAnimationData` / `FogOfWar > Config` / `Avoidance > Config` / `RainWeather > Config`。

### C. WebGL / URP 兼容性一览

| 模块 | WebGL | 需 URP RendererFeature | 备注 |
|---|:---:|:---:|---|
| EntityFramework | ✅ | 否 | 需硬件支持 GPU Instancing |
| SDFFrameBlend | ✅ | 否 | — |
| SDFGenerator | — | — | 纯 Editor |
| ParticleToSpriteSheet | — | — | 纯 Editor |
| Light2D | ✅ | **是** | 无 Compute/MRT |
| DynamicAvoidance | ✅ | 否 | 单线程 1000–2000 agent |
| SpineGPUAnimation | ✅ | 否 | 仅 URP，不支持 Built-in |
| FogOfWar | ✅ | 否 | 单 Quad 双 Pass |
| ScreenMirror | ✅ | **是** | 注意反馈循环阶段约束 |
| RainWeather | ✅ | **是** | 注意 Shader Stripping |

---

*本手册为全模块概览索引；每个模块的完整字段表与设计细节以 `Features/<Name>/README.md` 为准。*
