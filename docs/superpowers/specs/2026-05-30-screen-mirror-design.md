# ScreenMirror（屏幕抓取镜面）设计文档

- 日期：2026-05-30
- 状态：已确认，待实现
- 所属仓库：UnityScience（Unity 2022.3.10f1 LTS + URP 14.0.8）

## 1. 目标与定位

新增一个独立 Feature `ScreenMirror`：把**当前屏幕已渲染的颜色 buffer** 显示在任意模型表面上，呈现"类似镜面"的观感。

核心手法是**屏幕抓取投影（screen-grab projection）**：URP RendererFeature 在**可配置的渲染阶段**把相机颜色降采样抓成一张**全局纹理**，镜面 Shader 用**屏幕空间 UV** 采样它，并叠加 UV 偏移、水平镜像插值、法线贴图流动扭曲。

设计约束（来自仓库硬规则）：

- WebGL 兼容：Shader 不依赖 Compute / MRT，纯 `SAMPLE_TEXTURE2D`。
- 性能优秀：一份抓取供任意多面镜子共享；无镜面时零额外开销；运行时零分配。
- Feature 独立性：主 `UnityScience.ScreenMirror` Runtime asmdef 的 `references` 为空；URP 依赖隔离到独立子 asmdef。

明确**不做**（YAGNI）：

- 不做平面反射（镜像相机重渲场景）。
- 不做屏幕空间反射 SSR（depth raymarch）。
- 不做几何精确反射；这是"伪镜面/抓屏近似"，是已接受的取舍。

## 2. 核心决策（brainstorm 收敛结果）

| 维度 | 决策 |
|---|---|
| 镜面类型 | 屏幕抓取投影 |
| 抓取源 / 时机 | **可配置抓取阶段**（RendererFeature 暴露 `RenderPassEvent`），对应"任意 buffer" |
| 表面映射 | 屏幕空间 UV 采样 + 可选扰动；额外加 **UV 偏移** 参数与 **翻转渲染** 参数 |
| 翻转含义 | **水平镜像插值**：0 = 直采（透视感），1 = 屏幕 UV 水平翻转（镜像），中间 lerp |
| 降采样 | **可配置降采样**（Full 1x / Half 0.5x / Quarter 0.25x），默认 Half |
| 扭曲源 | **法线贴图 + 流动**，强度可调，0 = 纯净镜面 |
| 交付范围 | 完整 Feature（Runtime + URP 子 asmdef + Editor + Tests + README）+ Demos 演示场景 |

## 3. 架构与数据流

```
[ScreenMirrorSurface 组件] --OnEnable/OnDisable--> [ScreenMirrorRegistry(静态表)]
                                                          |
                                                          v
[ScreenMirrorRendererFeature] --仅 Game 相机 & Count>0 时 enqueue--> [ScreenMirrorCapturePass]
                                                          |
                  Blitter.BlitCameraTexture(cameraColor -> 降采样 grabRT)
                                                          |
                  cmd.SetGlobalTexture("_ScreenMirrorTex", grabRT) + 全局 texel size
                                                          |
                                                          v
[ScreenMirror.shader（透明队列）] 用 screenPos.xy/screenPos.w 采样 _ScreenMirrorTex
```

数据流步骤：

1. 镜面物体上的 `ScreenMirrorSurface` 组件 `OnEnable` 时把自己注册进 `ScreenMirrorRegistry`，`OnDisable` 时注销。
2. `ScreenMirrorRendererFeature.AddRenderPasses`：仅当 `cameraType == Game` 且 `ScreenMirrorRegistry.Count > 0` 时 enqueue 抓取 Pass —— **没有镜面时直接 return，零开销**。
3. `ScreenMirrorCapturePass`：
   - `OnCameraSetup`：取 `cameraTargetDescriptor`，按 `downsample` 档缩放宽高，`depthBufferBits = 0`、`msaaSamples = 1`，用 `RenderingUtils.ReAllocateIfNeeded` 复用 RTHandle。
   - `Execute`：`Blitter.BlitCameraTexture(cmd, cameraColor, grabRT)`（顺带把 MSAA 解析为单采样）→ `cmd.SetGlobalTexture("_ScreenMirrorTex", grabRT)` → 设全局 texel size（供 Shader 做扭曲偏移用）。
   - `renderPassEvent` 由 Feature 配置的 `captureEvent` 决定。
4. 镜面 Shader（透明队列）用 `screenPos.xy / screenPos.w` 得到屏幕 UV，采样 `_ScreenMirrorTex`。

### 解耦方式（沿用 Light2D 范式）

- `ScreenMirrorRegistry` 放在**主 Runtime**（不依赖 URP），保持 `UnityScience.ScreenMirror` 的 `references` 为空。
- URP 子 asmdef `UnityScience.ScreenMirror.URP` 引用主 Runtime（拿 Registry）+ URP.Runtime + Core.Runtime。
- 主 Runtime **不**反向引用 URP。

## 4. 目录结构与程序集

```
Features/ScreenMirror/
├── Runtime/
│   ├── ScreenMirrorRegistry.cs          # 静态注册表，供 URP 子 asmdef 取活跃镜面
│   ├── ScreenMirrorSurface.cs           # 镜面组件：注册 + MaterialPropertyBlock 逐物体参数
│   ├── Shaders/
│   │   └── ScreenMirror.shader          # 透明，采样 _ScreenMirrorTex，WebGL 兼容
│   └── UnityScience.ScreenMirror.asmdef          # references: []  ← 硬规则：空
├── URP/Runtime/
│   ├── ScreenMirrorRendererFeature.cs   # 暴露 captureEvent + downsample
│   ├── ScreenMirrorCapturePass.cs       # 降采样抓屏 → 全局纹理
│   └── UnityScience.ScreenMirror.URP.asmdef      # refs: ScreenMirror + URP.Runtime + Core.Runtime
├── Editor/
│   ├── ScreenMirrorMenu.cs              # Tools 菜单：创建镜面材质/Quad
│   └── UnityScience.ScreenMirror.Editor.asmdef
├── Tests/
│   └── UnityScience.ScreenMirror.Tests.asmdef    # 占位 + 少量 EditMode 测试
└── README.md
```

asmdef 清单：

| asmdef | 路径 | references |
|---|---|---|
| `UnityScience.ScreenMirror` | `Features/ScreenMirror/Runtime/` | `[]`（空） |
| `UnityScience.ScreenMirror.URP` | `Features/ScreenMirror/URP/Runtime/` | `UnityScience.ScreenMirror`, `Unity.RenderPipelines.Universal.Runtime`, `Unity.RenderPipelines.Core.Runtime` |
| `UnityScience.ScreenMirror.Editor` | `Features/ScreenMirror/Editor/` | `UnityScience.ScreenMirror` |
| `UnityScience.ScreenMirror.Tests` | `Features/ScreenMirror/Tests/` | `UnityScience.ScreenMirror` + UnityTestRunner + nunit |

## 5. 组件 API

### `ScreenMirrorRegistry`（静态）

```csharp
public static class ScreenMirrorRegistry
{
    public static readonly List<ScreenMirrorSurface> Surfaces;
    public static int Count { get; }          // RendererFeature 用它判断是否抓取
    public static void Register(ScreenMirrorSurface s);
    public static void Unregister(ScreenMirrorSurface s);
}
```

### `ScreenMirrorSurface`（MonoBehaviour）

挂在带 `MeshRenderer` 的镜面物体上（任意 mesh 均可）。`OnEnable`/`OnDisable` 注册/注销；通过 `MaterialPropertyBlock` 驱动逐物体参数，使多面镜子共用同一材质也能各不相同。参数变化时刷新 MPB（编辑器下 `OnValidate` 亦刷新）。

| 参数 | 类型 | 默认 | 含义 |
|---|---|---|---|
| `UVOffset` | Vector2 | (0,0) | 屏幕空间 UV 偏移 |
| `FlipBlend` | float 0..1 | 0 | 水平镜像插值：0=直采（透视）/1=左右翻转（镜像） |
| `DistortStrength` | float | 0 | 法线扭曲强度，0 = 纯净镜面 |
| `FlowSpeed` | Vector2 | (0,0) | 法线贴图流动速度（UV/秒） |
| `NormalMap` | Texture | null | 流动法线贴图（扭曲源；亦可放材质上） |
| `Tint` | Color | white | 着色 / 不透明度 |

### `ScreenMirror.shader`

- `Tags { "Queue"="Transparent" "RenderType"="Transparent" }`，`Blend SrcAlpha OneMinusSrcAlpha`，`ZWrite Off`。
- WebGL 兼容：无 compute / MRT，纯 `SAMPLE_TEXTURE2D(_ScreenMirrorTex, ...)`。
- 片元逻辑：
  1. `screenUV = IN.screenPos.xy / IN.screenPos.w`。
  2. 采 `NormalMap`（按 `_Time * FlowSpeed` 滚动），得扰动向量；`screenUV += distort.xy * DistortStrength * _ScreenMirrorTex_TexelSize.xy`。
  3. `screenUV += UVOffset`。
  4. `directUV = screenUV`；`flipUV = float2(1 - screenUV.x, screenUV.y)`。
  5. `col = lerp(SAMPLE(directUV), SAMPLE(flipUV), FlipBlend)`。
  6. `col *= Tint`，输出。
- 属性同时在材质上暴露（作为 MPB 的默认值来源），MPB 覆盖逐物体值。

### `ScreenMirrorRendererFeature`（Inspector）

| 字段 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `captureEvent` | `RenderPassEvent` | `AfterRenderingOpaques` | 在哪个阶段抓屏（"任意 buffer"） |
| `downsample` | enum `Full / Half / Quarter` | `Half` | 抓屏纹理降采样档（1x / 0.5x / 0.25x） |

使用方式：打开 `UniversalRendererData` → Add Renderer Feature → `ScreenMirrorRendererFeature`（与 Light2D 一致，需手动注册）。

## 6. 反馈循环约定

- **默认安全**：`captureEvent = AfterRenderingOpaques` + 镜面材质走透明队列 → 镜面自身不进抓取 buffer，无反馈。
- README 写明硬约定：**镜面物体的渲染阶段必须晚于 `captureEvent` 阶段**。若把 `captureEvent` 调到 `AfterRenderingTransparents` 且镜面也在透明队列，镜面会自照产生反馈/拖影。

## 7. 性能与 WebGL

- 无镜面：`ScreenMirrorRegistry.Count == 0` → Feature `AddRenderPasses` 直接 return，零额外开销。
- 抓取成本：单次降采样 Blit（默认 0.5x ≈ 全屏 1/4 像素）。全局纹理被任意多面镜子共享 → **N 面镜子仍只抓一次**。
- 运行时零分配：RTHandle 用 `ReAllocateIfNeeded` 复用；`MaterialPropertyBlock` 实例复用，不在帧循环 `new`。
- MSAA：抓取目标 `msaaSamples = 1`，`Blitter.BlitCameraTexture` 顺带解析，避免采样 MSAA RT 的兼容问题。

## 8. Demo / Editor / 文档

- `Demos/Editor/SceneBuilder.cs` 增加 "Screen Mirror Demo" 生成：地面 + 一组旋转 Cube + 一面竖直镜面 Quad + 一个镜面球；摆好相机；并在控制台/README 提示需手动把 `ScreenMirrorRendererFeature` 加到 `UniversalRendererData`。
- 可选 `Demos/Runtime/ScreenMirrorDemoController.cs`：运行时用键盘/UI 调 `FlipBlend`、`DistortStrength` 演示效果切换。
- `UnityScience.Demos` 与 `UnityScience.Demos.Editor` asmdef 增加对 `UnityScience.ScreenMirror` 的引用。
- Feature Editor `ScreenMirrorMenu`：`Tools > UnityScience > Screen Mirror > Create Mirror Quad` 一键创建带材质 + `ScreenMirrorSurface` 组件的镜面物体。
- 写 `Features/ScreenMirror/README.md` 自包含使用说明（API、配置、反馈约定、WebGL 注意）。
- 在仓库 `CLAUDE.md` 的「各 Feature 概览」「程序集定义清单」补 `ScreenMirror` 条目（含 URP 子 asmdef 例外说明，类比 Light2D.URP）。

## 9. 测试

- EditMode（`UnityScience.ScreenMirror.Tests`）：
  - `ScreenMirrorRegistry` Register/Unregister 去重与计数正确。
  - 降采样档 → RT 尺寸计算（Full/Half/Quarter 对给定屏幕尺寸的预期宽高）。
- Shader 不做单测（仓库约定）。

## 10. 验收

- MSBuild 编译 `0 个错误`。
- 单 Feature 独立性：把其他 Feature 临时移出 `Assets/`，`UnityScience.ScreenMirror` + `.URP` 仍能编译。
- 主 `UnityScience.ScreenMirror` asmdef `references` 为空（校验脚本通过）。
- Demo 场景：旋转物体的画面正确显示在镜面 Quad / 球上；`FlipBlend` 0↔1 切换透视/镜像；`DistortStrength` 提升出现水波扭曲；无镜面时 Profiler 无抓取 Pass。
