# CLAUDE.md

本文件为 Claude Code (claude.ai/code) 在此仓库中工作时提供指引。

## 项目定位

UnityScience 是基于 Unity 2022.3.10f1 LTS + URP 14.0.8 的 **功能合集仓库**。每个功能（Feature）是一个独立、可单独取用的子模块，相互之间不产生运行时依赖。任何人可以从本仓库取走某一个 Feature 目录直接集成到其他 Unity 项目，不需要拖整个仓库。

## 仓库布局

```
Assets/UnityScience/
├── Features/                       # 14 个功能模块，每个独立
│   ├── EntityFramework/            # ECS 实体池 + 碰撞 + GPU 批渲染
│   ├── Light2D/                    # 2D 点光源 + 软阴影
│   ├── SpineGPUAnimation/          # Spine 骨骼烘焙 + GPU 蒙皮
│   ├── SDFFrameBlend/              # SDF 帧混合 Shader + Animator
│   ├── SDFGenerator/               # 8SSEDT SDF 生成工具（Editor）
│   ├── ParticleToSpriteSheet/      # 粒子帧捕获工具（Editor）
│   ├── DynamicAvoidance/           # 流场 + ORCA 动态避障
│   ├── SwarmChase/                 # 土豆兄弟式怪物追击（seek + 分离 + 软挤推）
│   └── CrowdFlow/                  # 2000 单位共享目标寻路避障（整图流场 + 廉价避障 + 动态障碍）
├── Demos/                          # 多 Feature 装配演示（唯一允许跨 Feature 的位置）
│   ├── Runtime/                    # GameManager、DemoSpawner、Adapter 等装配脚本
│   ├── Editor/                     # SceneBuilder 等编辑器装配工具
│   └── Configs/                    # 所有 ScriptableObject .asset 实例
docs/
├── architecture.md                 # 跨 Feature 装配示意 + 解耦原则
├── adding-a-feature.md             # 新增 Feature 操作模板
└── superpowers/                    # 历史 plans/specs
```

每个 Feature 目录内部统一结构：

```
Features/<Name>/
├── Runtime/                                # 运行时 C# + Shader
│   ├── ... 视需要细分 Configs/Core/Systems/Shaders/Adapter ...
│   └── UnityScience.<Name>.asmdef          # references: []（硬规则）
├── Editor/                                 # 该 Feature 配套的编辑器工具（可空）
│   └── UnityScience.<Name>.Editor.asmdef   # Editor only
├── Tests/                                  # EditMode 测试（asmdef 占位，代码待补）
│   └── UnityScience.<Name>.Tests.asmdef
└── README.md                               # 自包含使用说明
```

**例外**：`SDFGenerator` 与 `ParticleToSpriteSheet` 是纯 Editor 工具，没有 `Runtime/` 目录，也没有 Runtime asmdef，仅有 `Editor/` + `Tests/` + `README.md`。

## Feature 独立性硬规则（最重要）

1. **任何 Runtime asmdef 的 `references` 字段必须为空**。Feature A 的 Runtime 程序集不允许引用 Feature B 的 Runtime 程序集。
2. **跨 Feature 协作必须通过接口**：被依赖方在自己的 Runtime 下定义接口（例如 `IOccluderProvider`、`ISpriteFrameOverride`），依赖方在 Demos 装配层实现接口。
3. **唯一允许跨 Feature 引用的位置**：
   - `Demos/Runtime/UnityScience.Demos.asmdef`：可同时引用所有 Feature 的 Runtime。
   - 编辑器工具间的合理工作流依赖（如 `UnityScience.ParticleToSpriteSheet.Editor` 引用 `UnityScience.SDFGenerator.Editor`）。
   - 同 Feature 内 Editor → Runtime、Tests → Runtime。
4. 违反上述任一条 = 破坏 Feature 独立性，必须拒收。

### 校验脚本

```powershell
Get-ChildItem Assets/UnityScience/Features/*/Runtime/*.asmdef | ForEach-Object {
  $refs = (Get-Content $_.FullName -Raw | ConvertFrom-Json).references
  if ($refs.Count -gt 0) { Write-Host "FAIL: $($_.FullName) -> $($refs -join ',')" }
}
```

## 各 Feature 概览

| Feature | 核心类型 | 对外接口 | 备注 |
|---|---|---|---|
| **EntityFramework** | `EntityManager`, `MovementSystem`, `CollisionSystem`, `SpriteInstanceManager`, `UniformGrid` | `ISpriteFrameOverride`（帧 UV 覆盖源） | SoA 实体池 + 宽相位网格 + GPU Instancing |
| **Light2D** | `Light2DManager`, `Light2DData`, `Shadow2DSystem`, `Light2DRenderer` | `IOccluderProvider`（外部遮挡数据源） | 2D 点光源 + 软阴影 + 每盏灯独立 shadowColor，WebGL 兼容；URP 接入位于 `Features/Light2D/URP/`（需手动注册 `Light2DRendererFeature`） |
| **SpineGPUAnimation** | `GPUSpineAnimator`, `GPUBoneAttachment`, `GPUAnimationData` | — | 烘焙 Spine 骨骼到纹理，GPU 蒙皮 |
| **SDFFrameBlend** | `SDFFrameAnimator`, `SDFFrameData` | — | SDF 帧混合，挂在任意 MeshRenderer |
| **SDFGenerator** | `SDFGenerator`（静态工具类） | — | 纯 Editor，8SSEDT 算法 |
| **ParticleToSpriteSheet** | `ParticleToSpriteSheetWindow` | — | 纯 Editor，依赖 `SDFGenerator` |
| **DynamicAvoidance** | `AvoidanceManager`, `OrcaSolver`, `FlowFieldBaker`, `FlowFieldCache` | `IAgentProvider`, `IObstacleProvider`, `IGoalSource` | 流场 + ORCA，2D 俯视，WebGL 1000-2000 agent |
| **FogOfWar** | `FogOfWarManager`, `FogGrid`, `DissolveTimer`, `GridPicker` | — | SLG 大地图迷雾：RGB Mask 分工（R=解锁/G=选中/B=溶解）+ 双向流动云 + 投影 Pass，WebGL 兼容 |
| **ScreenMirror** | `ScreenMirrorRegistry`, `ScreenMirrorSurface`, `ScreenMirrorCapturePass`, `ScreenMirrorDrawPass`, `ScreenMirrorRendererFeature` | — | 屏幕抓取镜面：URP RendererFeature 降采样抓 cameraColor 成全局纹理，镜面 Shader 屏幕空间 UV 采样（UV 偏移 + 水平镜像插值 + 法线流动扭曲），WebGL 兼容。镜面 Shader Pass 用自定义 `LightMode="ScreenMirror"`（内置渲染 Pass 均跳过它）→ 抓屏拿到无镜面的干净场景、根除自照反馈 → 由 `ScreenMirrorDrawPass` 在抓屏后单独绘制镜面，**兼容 2D Renderer 与 3D Universal Renderer**。URP 接入位于 `Features/ScreenMirror/URP/`（需手动注册 `ScreenMirrorRendererFeature`，否则镜面不可见） |
| **RainWeather** | `RainWeatherController`, `RainWeatherRegistry`, `RainWeatherConfig`, `RainGroundSurface`, `RainWeatherComposePass`, `RainWeatherRendererFeature` | — | 2D 雨水天气：全屏 URP 后处理（多层 UV 雨丝 + 镜头水珠折射 + 湿润压暗 + 雷电闪白，cmd.Blit 两次过中转 RT 折射场景）+ 世界空间地面涟漪/积水（`RainGround` shader），晴↔暴雨强度过渡（`SetWeather`），WebGL 兼容；URP 接入位于 `Features/RainWeather/URP/`（需手动注册 `RainWeatherRendererFeature`） |
| **Glass2D** | `Glass2DSurface`, `Glass2DRegistry`, `Glass2DUtil`, `Glass2DCapturePass`, `Glass2DRendererFeature` | — | 2D 世界空间玻璃：URP RendererFeature 抓 cameraColor 成全局锐纹理 + 可分离高斯模糊成模糊纹理（水平/垂直两 Pass 多轮 ping-pong，低分辨率基底 + 全局 `blurStrength` 调强度，硬件双线性平滑无块状），玻璃 Shader 屏幕空间采样并按 `_FrostStrength` 插值（毛玻璃/清玻璃折射/彩色/碎裂四合一，同一 shader 参数预设：折射法线扭曲 + 染色 + 边缘高光 + 反光条 + 静态裂纹贴图），WebGL 兼容；URP 接入位于 `Features/Glass2D/URP/`（需手动注册 `Glass2DRendererFeature`） |
| **SwarmChase** | `SwarmManager`, `SwarmAgents`, `SwarmGrid`, `SwarmSteering`, `SoftBodyResolver` | — | 《土豆兄弟》式怪物追击：直线 seek + boid 分离力（flock push）+ 软体碰撞挤推（怪-怪/怪-玩家），四种移动类型（直扑/蓄力冲锋/绕圈/抖动斜插），WASD 控制主角；自包含 SoA 怪物池 + 均匀网格 + 池化 SpriteRenderer，无伤害/子弹，WebGL 兼容 |
| **Afterimage** | `AfterimageEmitter`, `AfterimagePool`, `AfterimageUtil`, `GhostSnapshot` | — | 通用精灵残影：挂 `AfterimageEmitter` 于任意 SpriteRenderer，移动按距离/速度自动喷发（或 `EmitBurst` 手动）逐渐淡出的快照幽灵；全局共享池（懒加载单例）+ 两共享材质（Alpha/Additive），可配染色色/强度/寿命/淡出曲线，管线无关、运行时零分配、WebGL 兼容 |
| **CrowdFlow** | `CrowdManager`, `CrowdAgents`, `CrowdFlowField`, `CrowdFlowFieldBaker`, `CrowdCostField`, `CrowdClearanceField`, `CrowdGrid`, `CrowdSteering`, `CrowdSoftBody` | `ICrowdObstacleSource`（障碍批量源） | 约 2000 单位共享少数目标的寻路避障，WebGL 纯 CPU 单线程、运行时零分配：每目标一张**整图流场**（8 邻接 Dijkstra 积分场，断点续算 + 帧预算时间切片）全员 O(1) 采样；局部用**廉价 boid 分离 + 软体重叠推开**替代 ORCA（高密度同目标不死锁）；**动态障碍三类全支持**——单位互避、移动环境障碍（Boss/载具单向推开不进流场）、可破坏地形（改 CPU `CostField` → 脏标记驱动流场/距离场增量重烘，**零 GPU 回读无 stall**）；近墙排斥/沿墙滑动基于 CPU 8SSEDT `ClearanceField`；自带 `CrowdFlowHost`（WASD 移动目标 + 鼠标造/拆墙演示）+ 实例化渲染。**关键取舍**：移动/避障关键路径全 CPU（WebGL 高频地形 + 无异步回读下，GPU 算 SDF 喂 CPU 会持续 stall）；GPU JFA SDF 仅作可选纯视觉伴生 |

## Demos 装配层

`Demos/Runtime/` 是 **唯一允许同时引用多个 Feature** 的代码位置。当前包含：

- `GameManager.cs` — EntityFramework 入口宿主，可选挂接 Light2DManager。
- `DemoSpawner.cs` — 生成示例实体的脚本。
- `Light2DDemoController.cs` — Light2D 独立演示控制器，可选通过 Adapter 把 ECS 实体接入光照。
- `EntityLight2DOccluderAdapter.cs` — 实现 `IOccluderProvider`，把 ECS 实体作为光遮挡数据源。
- `EntitySDFFrameOverride.cs` — 实现 `ISpriteFrameOverride`，把 `SDFFrameData[]` 注册表作为批渲染的帧 UV 源。
- `SceneInfoPrinter.cs` — 调试用，打印场景信息。
- `EntityAgentAdapter.cs` — 实现 `IAgentProvider`，从 EntityManager SoA 读位置/速度，将 ORCA 输出速度写回。
- `TilemapObstacleAdapter.cs` — 实现 `IObstacleProvider`，提供静态遮挡 cell mask。
- `GoalDispatcher.cs` — 实现 `IGoalSource`，提供目标点映射。
- `RainWeatherDemoController.cs` — RainWeather 演示控制器，OnGUI 滑条调雨势强度 + 触发雷电按钮。
- `SwarmChaseDemoController.cs` — SwarmChase 演示控制器，OnGUI 滑条调分离强度/玩家被推/转向加速/主角速度 + 重生怪群按钮。
- `AfterimageDemoController.cs` — Afterimage 演示控制器，自动巡逻/WASD 移动精灵，OnGUI 调喷发距离/寿命/透明度/染色强度 + Alpha/Additive 切换 + 冲刺 Burst 按钮。
- `Editor/SceneBuilder.cs` — `Tools > UnityScience > Scene Builder` 一键生成各演示场景。

## 命名空间

当前阶段保留全局命名（不加 `namespace`），以避免 Unity 场景中 MonoBehaviour 引用失效。未来可分批迁移到：

- Runtime: `UnityScience.<Feature>`
- Editor: `UnityScience.<Feature>.Editor`
- Tests: `UnityScience.<Feature>.Tests`
- Demos: `UnityScience.Demos` / `UnityScience.Demos.Editor`

例外：`Features/SDFGenerator/Editor/SDFGenerator.cs` 与 `Features/ParticleToSpriteSheet/Editor/*.cs` 历史上已带 `UnityScience.Editor.SDFGenerator` / `UnityScience.Editor.ParticleToSpriteSheet` namespace，迁移后保留以避免破坏内部 using 引用。

## 跨 Feature 协作接口清单

| 接口 | 位置 | 用途 | 已知实现 |
|---|---|---|---|
| `IOccluderProvider` | `Features/Light2D/Runtime/Adapter/` | 为 Light2D 提供遮挡边数据 | `Demos/Runtime/EntityLight2DOccluderAdapter.cs` |
| `ISpriteFrameOverride` | `Features/EntityFramework/Runtime/Rendering/` | 为 `SpriteInstanceManager` 提供逐帧 UV 覆盖 | `Demos/Runtime/EntitySDFFrameOverride.cs` |
| `IAgentProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 为避障系统提供 agent 数据 | `Demos/Runtime/EntityAgentAdapter.cs` |
| `IObstacleProvider` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供静态遮挡 cell mask | `Demos/Runtime/TilemapObstacleAdapter.cs` |
| `IGoalSource` | `Features/DynamicAvoidance/Runtime/Adapter/` | 提供目标点映射 | `Demos/Runtime/GoalDispatcher.cs` |

新增 Feature 间协作 → 优先沿用这套"接口 + 装配层实现"模式。

## 代码约定

- **中文注释**：所有代码注释、`[Header]`、`[Tooltip]`、`Debug.Log` 均使用中文；新代码遵循。
- **碰撞体类型编码**（EntityFramework）：`0` = Circle（半径存于 `ColliderSizes.x`），`1` = AABB（半尺寸存于 `ColliderSizes`）。
- **图层约定**（EntityFramework）：`0` = 玩家，`1` = 敌人，`2` = 玩家子弹，`3` = 敌人子弹（最多 8 层，由 `LayerMasks` byte 索引）。
- **实体数据访问**：直接 SoA 数组下标 — `em.Positions[idx]`、`em.Velocities[idx]` 等。`Spawn()` 返回索引，池耗尽返回 `-1`。
- **运行时零分配**：Feature 内所有数组在初始化时预分配，不在帧循环中 `new`。

## Git 提交规范

- **一次提交 = 一个功能变更**：每次 `git commit` 只包含与单个功能/修复相关的代码，不要把多个无关变更混在一起提交。
- **最小文件集**：只把与本次变更真正相关的文件加入暂存区，避免顺手 `git add .` / `git add -A` 把无关文件（其他 Feature、临时文件、未完成实验）一起带上。
- 如果工作区累积了多个功能的改动，先分批 `git add <path>` 拆开提交。

## 编译验证

修改或新增 C# 代码后，必须运行 MSBuild 验证编译通过：

```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```

预期输出：`0 个错误`。

**单 Feature 编译性验证**：临时把其他 Feature 目录移出 `Assets/`，确认目标 Feature 仍能编译——这是检验 Feature 独立性的最严格手段。

## 运行测试

```bash
# 全部测试
unity -runTests -testPlatform EditMode -projectPath . -testResults results.xml

# 按 Feature 运行（验证独立性）
unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.EntityFramework.Tests
unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.Light2D.Tests
```

**测试现状**：当前每个 Feature 的 `Tests/` 目录下只有 asmdef 占位，**实际测试代码待补**。新增测试时按 Feature 归属，对应 asmdef 已就位。

## 新增 Feature 操作清单

1. 在 `Assets/UnityScience/Features/` 下新建 `<NewFeature>/Runtime/Editor/Tests/` 三级目录。
2. 在 `Runtime/` 下放置 asmdef：复制现有任意 Feature Runtime asmdef 作模板，重命名为 `UnityScience.<NewFeature>`，**`references` 字段保持为空**。
3. 在 `Editor/`、`Tests/` 下放置对应 asmdef（按现有 Feature 模板）。
4. 写 Runtime C# 代码与 Shader。如果需要与其他 Feature 协作：
   - 在 **本** Feature 的 `Runtime/Adapter/` 或类似目录下定义接口（IXxxProvider / IXxxOverride）。
   - 在 `Demos/Runtime/` 创建适配器实现该接口，由 Demos.asmdef 引用两侧。
5. 在 `Features/<NewFeature>/README.md` 写自包含使用说明。
6. 在本 CLAUDE.md 的"各 Feature 概览"和"跨 Feature 协作接口清单"中增加条目。
7. 运行 MSBuild 验证编译通过；按 Feature 跑测试。

## 关键设计决策

- **SoA 而非 AoS**（EntityFramework）：实体数据按字段存储在并行数组中，缓存友好。
- **运行时零分配**（所有 Feature）：池 + 空闲栈避免 GC 压力。
- **碰撞对缓存**（EntityFramework）：开放寻址哈希表（`ulong key = 排序后的实体对`）跟踪前帧 vs 当前帧，生成 Enter/Stay/Exit 事件。
- **时间切片**（EntityFramework）：`CollisionConfig` 按图层对定义检测间隔。
- **骨骼纹理编码**（SpineGPUAnimation）：每根骨骼每帧占 2 像素（2D 仿射矩阵存为 RGBA）。动画纹理宽度 = boneCount * 2，高度 = 所有片段总帧数。
- **CPU 骨骼读取**（SpineGPUAnimation）：`GPUSpineAnimator.GetBoneMatrix()` 在 CPU 端读取 `_AnimTex` — 纹理必须可读。
- **接口解耦**：Light2D 与 ECS 通过 `IOccluderProvider`，EntityFramework 与 SDF 通过 `ISpriteFrameOverride`。被依赖方持有接口定义，依赖方在 Demos 装配层实现。
- **WebGL 兼容**（Light2D、SDFFrameBlend）：所有 Shader 不依赖 Compute / MRT。

## 程序集定义清单

### Runtime（references 全部为空）

| asmdef | 路径 |
|---|---|
| `UnityScience.EntityFramework` | `Features/EntityFramework/Runtime/` |
| `UnityScience.Light2D` | `Features/Light2D/Runtime/` |
| `UnityScience.SpineGPUAnimation` | `Features/SpineGPUAnimation/Runtime/` |
| `UnityScience.SDFFrameBlend` | `Features/SDFFrameBlend/Runtime/` |
| `UnityScience.Light2D.URP`*（references 含 URP，例外）* | `Features/Light2D/URP/Runtime/` — 把 URP 依赖隔离到独立子 asmdef，保持主 `UnityScience.Light2D` 的 references 为空 |
| `UnityScience.DynamicAvoidance` | `Features/DynamicAvoidance/Runtime/` |
| `UnityScience.FogOfWar` | `Features/FogOfWar/Runtime/` |
| `UnityScience.ScreenMirror` | `Features/ScreenMirror/Runtime/` |
| `UnityScience.ScreenMirror.URP`*（references 含 URP，例外）* | `Features/ScreenMirror/URP/Runtime/` — 把 URP 依赖隔离到独立子 asmdef，保持主 `UnityScience.ScreenMirror` 的 references 为空 |
| `UnityScience.RainWeather` | `Features/RainWeather/Runtime/` |
| `UnityScience.RainWeather.URP`*（references 含 URP，例外）* | `Features/RainWeather/URP/Runtime/` — 把 URP 依赖隔离到独立子 asmdef，保持主 `UnityScience.RainWeather` 的 references 为空 |
| `UnityScience.Glass2D` | `Features/Glass2D/Runtime/` |
| `UnityScience.Glass2D.URP`*（references 含 URP，例外）* | `Features/Glass2D/URP/Runtime/` — 把 URP 依赖隔离到独立子 asmdef，保持主 `UnityScience.Glass2D` 的 references 为空 |
| `UnityScience.SwarmChase` | `Features/SwarmChase/Runtime/` |
| `UnityScience.Afterimage` | `Features/Afterimage/Runtime/` |
| `UnityScience.CrowdFlow` | `Features/CrowdFlow/Runtime/` |
| `UnityScience.Demos` | `Demos/Runtime/`（references 全部 Feature.Runtime） |

### Editor

| asmdef | references |
|---|---|
| `UnityScience.SDFGenerator.Editor` | — |
| `UnityScience.ParticleToSpriteSheet.Editor` | `UnityScience.SDFGenerator.Editor` |
| `UnityScience.SpineGPUAnimation.Editor` | `UnityScience.SpineGPUAnimation`, `spine-unity`, `spine-unity-editor` |
| `UnityScience.Demos.Editor` | `UnityScience.Demos` + 4 个含 Runtime 的 Feature（EntityFramework、Light2D、SpineGPUAnimation、SDFFrameBlend） |
| `UnityScience.DynamicAvoidance.Editor` | `UnityScience.DynamicAvoidance` |
| `UnityScience.FogOfWar.Editor` | `UnityScience.FogOfWar` |
| `UnityScience.ScreenMirror.Editor` | `UnityScience.ScreenMirror` |
| `UnityScience.RainWeather.Editor` | `UnityScience.RainWeather` |
| `UnityScience.Glass2D.Editor` | `UnityScience.Glass2D` |
| `UnityScience.SwarmChase.Editor` | `UnityScience.SwarmChase` |
| `UnityScience.Afterimage.Editor` | `UnityScience.Afterimage` |
| `UnityScience.CrowdFlow.Editor` | `UnityScience.CrowdFlow` |

### Tests（全部仅 Editor + TestAssemblies）

每个 Feature 一个：`UnityScience.<Feature>.Tests`，仅引用对应 Feature.Runtime + UnityTestRunner + nunit。

## 文档清单

- `docs/architecture.md` — 跨 Feature 装配与解耦原则细节。
- `docs/adding-a-feature.md` — 新增 Feature 的完整操作模板。
- `Features/<Name>/README.md` — 每个 Feature 自包含使用手册（API、示例、配置项）。
- `docs/superpowers/` — 各 Feature 的历史 plan/spec 文档（保留作历史记录）。
