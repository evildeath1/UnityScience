# Afterimage 残影渐消 — 设计文档

- 日期：2026-06-07
- 状态：已通过 brainstorming 评审，待写实现计划
- Feature 名：`Afterimage`（残影渐消）

## 目标

提供一个**可复用的通用精灵残影组件**：任何挂上它的 `SpriteRenderer` 物体在移动时，自动在身后留下一串逐渐淡出的"幽灵"拷贝（动漫冲刺 / 速度残留观感）。同时暴露手动 `EmitBurst()`，供冲刺 / 闪避 / 技能瞬间手动喷发。

作为本仓库一个**独立 Feature**：Runtime asmdef references 为空，管线无关（纯 `SpriteRenderer` + 一个 sprite shader，URP / 内置皆可），WebGL 兼容，运行时零分配。

## 非目标（YAGNI）

- 不做全屏 feedback 后处理拖影（那是另一条路线，与"通用任意精灵残影"诉求不符）。
- 不支持非 `SpriteRenderer` 的渲染源（Mesh / SDFFrameBlend / Spine 等不在范围内）。
- v1 不做残影随寿命缩放 / 形变动画（仅 alpha + 染色淡出）；如需后续再加。
- 不引入 ScriptableObject 配置资产；配置内联在发射器组件上。

## 技术路线

**快照式精灵残影**：每次喷发时拷贝源 `SpriteRenderer` 当前的外观快照（sprite、翻转、世界变换、颜色、排序），生成一个**池化**的幽灵 `SpriteRenderer`，用残影材质随生命周期淡出，到期回池。

被否决的替代路线：
- **每发射器自带小池**（无全局状态）：更纯粹的"挂上就行"，但无法封顶全局总幽灵数、N 份材质与池，内存不可控。→ 弃用，改用全局共享池。
- **全屏 URP feedback 拖影**：与"通用任意精灵"诉求不符。→ 弃用。

## 架构与组件

三个 Runtime 组件 + 一个 shader，保持全局命名（无 namespace，沿用仓库惯例避免 Unity 场景 MonoBehaviour 引用失效）。

### ① `AfterimageEmitter`（MonoBehaviour）

挂在任意 `SpriteRenderer` 旁。

- `Reset` / `Awake` 自动抓同物体上的 `SpriteRenderer` 作为源（`source` 字段为空时）；源在子物体时可手动指定。
- `LateUpdate` 追踪源移动：
  - 自上次喷发以来移动距离 ≥ `emitDistance` **且** 当前速度 ≥ `minSpeed` → 喷发一个快照。
  - 低于阈值或静止 → 不喷。
  - 每帧最多喷 1 个（防瞬移刷屏）。
  - 单帧移动 > `maxStepDistance` 视为瞬移 → 不喷，重置 `lastEmitPosition`（避免两点间刷一长串）。
- 公开 `EmitBurst()`：无视距离门限，立刻强制喷一个（供冲刺 / 技能手动调用）。
- 喷发 = 读取源当前快照（sprite、flipX/flipY、世界 position/rotation/lossyScale、color、sortingLayerID、sortingOrder）→ 组 `GhostSnapshot` → 调 `AfterimagePool.Instance.Spawn(...)`。
- 源 SR 为 null / sprite 为 null / 源未启用 → 跳过喷发，不报错。

### ② `AfterimagePool`（懒加载自建单例 MonoBehaviour，场景内）

- 首次被 `Spawn` 时自动创建一个隐藏 `GameObject`（场景内，不 `DontDestroyOnLoad`，随场景卸载销毁，无跨场景泄漏）。
- 预实例化 `maxGhosts`（默认 256）个幽灵 `SpriteRenderer` + 一个空闲栈（int 索引栈）。
- **共享两个材质实例**：Alpha 混合 / Additive 混合，同一 shader 不同 `Blend` 状态。按发射器选定的 `blendMode` 给幽灵挂对应材质 → 全程零额外材质分配。
- `Spawn(in GhostSnapshot snap)`：
  - 从空闲栈取一个幽灵；池满则回收**最老的活跃幽灵**（保证最新残影一定可见）。
  - 套上快照的 sprite / 翻转 / transform / 排序层；排序序 = `源 sortingOrder + sortingOrderOffset`（默认 -1，渲染在源身后）。
  - 选对应混合材质；用 `MaterialPropertyBlock` 在生成时设一次 `_TintColor` / `_TintStrength`。
  - 记录 `age=0`、`lifetime`、`startAlpha`、`fadeCurve`、`baseColor`。
- `Tick`（每帧，`Update` 或 `LateUpdate`）：
  - 活跃幽灵 `age += Time.deltaTime`。
  - `alpha = AfterimageUtil.FadedAlpha(age, lifetime, startAlpha, fadeCurve)`，通过 `SpriteRenderer.color.a` 写入（顶点色 alpha 路径，零分配）。
  - `age ≥ lifetime` → 禁用幽灵，索引压回空闲栈。
- `Time.timeScale = 0` → `Time.deltaTime` 为 0 → 残影自然冻结。

### ③ `GhostSnapshot`（struct）

值类型快照载体，避免装箱 / 分配。字段：`Sprite sprite`、`Vector3 position`、`Quaternion rotation`、`Vector3 scale`、`bool flipX`、`bool flipY`、`int sortingLayerID`、`int sortingOrder`、`Color baseColor`、`float lifetime`、`float startAlpha`、`Color tintColor`、`float tintStrength`、`AfterimageBlendMode blendMode`、`AnimationCurve fadeCurve`（引用，不复制）。

### ④ `Afterimage.shader`（Runtime/Shaders/）

透明 unlit sprite shader：

- 采样 `_MainTex` × 顶点色（顶点色 a 即 alpha，由 `SpriteRenderer.color.a` 驱动）。
- RGB 向 `_TintColor` 按 `_TintStrength` 插值（`lerp`）；alpha 不受染色影响。
- `Blend [_SrcBlend] [_DstBlend]`：池中两材质分别配 `(SrcAlpha, OneMinusSrcAlpha)` 与 `(SrcAlpha, One)`。
- 透明队列、`ZWrite Off`、`Cull Off`。无 compute / MRT，WebGL 兼容。

### ⑤ `AfterimageUtil`（静态纯逻辑，可单测）

把判定 / 数学从 MonoBehaviour 抽出（对齐 Glass2D 的 `Glass2DUtil`）：

- `bool ShouldEmit(Vector2 lastEmitPos, Vector2 prevFramePos, Vector2 curPos, float dt, float emitDistance, float minSpeed, float maxStepDistance, out bool teleport)` — 判定本帧是否喷发，并回报是否瞬移。
  - 距离门限：`distance(curPos, lastEmitPos) ≥ emitDistance`。
  - 速度门限：`speed = distance(curPos, prevFramePos) / dt ≥ minSpeed`（基于**逐帧**位移，非自上次喷发的位移）。
  - 瞬移：`distance(curPos, prevFramePos) > maxStepDistance` → `teleport = true`，本帧不喷。
  - 发射器需同时维护 `lastEmitPos`（上次喷发处，喷发后更新）与 `prevFramePos`（上一帧处，每帧更新）。
- `float FadedAlpha(float age, float lifetime, float startAlpha, AnimationCurve fadeCurve)` — 归一化寿命求当前 alpha，超寿命钳制为 0。

## 配置项（`AfterimageEmitter` 序列化字段，中文 `[Header]`/`[Tooltip]`）

| 字段 | 含义 | 默认 |
|---|---|---|
| `source` | 源 SpriteRenderer（空则自动抓同物体） | null→自动 |
| `emitDistance` | 每移动多少世界单位喷一个残影 | 0.25 |
| `minSpeed` | 低于此速度（单位/秒）不自动喷 | 0.5 |
| `maxStepDistance` | 单帧移动超此值视为瞬移，跳过喷发并重置 | 5 |
| `lifetime` | 单个残影存活秒数 | 0.5 |
| `startAlpha` | 残影起始透明度 | 0.6 |
| `fadeCurve` | 透明度随归一化寿命的曲线（默认线性 1→0） | 线性 |
| `tintColor` | 染色色 | 青白色 RGBA(0.6, 0.9, 1.0, 1.0) |
| `tintStrength` | 染色强度 0=原色 / 1=纯染色 | 0.5 |
| `blendMode` | `AfterimageBlendMode` 枚举：Alpha / Additive | Alpha |
| `sortingOrderOffset` | 排序序相对源的偏移（负=身后） | -1 |

`AfterimagePool` 仅一个可调容量 `maxGhosts`（默认 256），池满回收最老活跃幽灵。

## 边界处理

- 源 SR 为 null / sprite 为 null / 源未启用 → 跳过喷发，不报错。
- 瞬移：单帧移动 > `maxStepDistance` → 不喷，重置 `lastEmitPosition`。
- 池耗尽：回收最老活跃幽灵。
- `Time.timeScale = 0` → 残影冻结（`Time.deltaTime` 为 0）。
- 场景卸载：池随场景销毁。

## 测试（EditMode，真实测试非占位）

针对 `AfterimageUtil`：

- `ShouldEmit`：距离够 / 不够、速度够 / 不够、瞬移（> maxStepDistance）三类分支。
- `FadedAlpha`：t=0 起始值、t=1 归零、超寿命钳制、线性与自定义曲线。

（池的空闲栈取 / 还 / 池满回收逻辑若能不依赖 MonoBehaviour 测试则一并覆盖；否则留作 PlayMode 后续。）

## Feature 脚手架

```
Features/Afterimage/
├── Runtime/
│   ├── AfterimageEmitter.cs
│   ├── AfterimagePool.cs
│   ├── AfterimageUtil.cs
│   ├── GhostSnapshot.cs                       # 含 AfterimageBlendMode 枚举
│   ├── Shaders/Afterimage.shader
│   └── UnityScience.Afterimage.asmdef          # references: []
├── Editor/
│   ├── AfterimageEmitterEditor.cs              # 极简自定义 Inspector，运行时"测试喷发"按钮
│   └── UnityScience.Afterimage.Editor.asmdef   # references: UnityScience.Afterimage
├── Tests/
│   ├── AfterimageTests.cs
│   └── UnityScience.Afterimage.Tests.asmdef    # references: UnityScience.Afterimage + TestRunner + nunit
└── README.md
```

## Demo 装配层（唯一允许跨 Feature 处）

- `Demos/Runtime/AfterimageDemoController.cs` — 自动巡逻 / WASD 移动一个精灵；OnGUI 滑条调 `emitDistance` / `lifetime` / `startAlpha` / `tintStrength` + Alpha/Additive 切换 + "冲刺 Burst" 按钮（调 `EmitBurst()`）。
- `Demos/Editor/SceneBuilder.cs` — 新增菜单项 `Tools/UnityScience/Scene Builder/11 - Afterimage 残影渐消`（取下一个空闲编号；现有占用 1/2/3/4/6/7/9/10），一键生成移动精灵 + `AfterimageEmitter` + 演示控制器的场景。
- `UnityScience.Demos.asmdef` references 加 `UnityScience.Afterimage`。
- `UnityScience.Demos.Editor.asmdef` references 加 `UnityScience.Afterimage`。

## 文档更新

- `Features/Afterimage/README.md`：自包含使用说明（API、示例、配置项表）。
- `CLAUDE.md`：
  - "各 Feature 概览"表加一行 Afterimage。
  - 程序集清单 Runtime / Editor / Tests 加条目。
  - Demos 装配层列表加 `AfterimageDemoController`。
  - 仓库布局功能计数 12 → 13。

## 验证

- 改完 C# 后跑 MSBuild，期望 `0 个错误`。
- 跑 `UnityScience.Afterimage.Tests`（EditMode）。
- 单 Feature 编译性：临时移出其他 Feature 目录，确认 `Afterimage` 仍能独立编译。

## 关键设计决策小结

- 全局共享池 + 懒加载单例：总量可控、共享材质、零分配，对齐仓库 Manager/Registry 惯例，同时保持"挂上组件即工作"的即插即用。
- alpha 走 `SpriteRenderer.color.a`（顶点色路径），tint 走 `MaterialPropertyBlock`，混合模式走两个共享材质 → 每帧零分配、单材质实例数恒为 2。
- 纯逻辑抽到 `AfterimageUtil` 以可单测。
