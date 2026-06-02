# Glass2D（2D 玻璃效果）设计文档

- 日期：2026-06-02
- 状态：已确认，待实现
- 所属仓库：UnityScience（Unity 2022.3.10f1 LTS + URP 14.0.8）

## 1. 目标与定位

新增一个独立 Feature `Glass2D`：在 2D 场景里把**世界空间玻璃物体**（窗户、冰块、能量罩、瓶子、护盾等）渲染成有真实质感的玻璃，透出并扭曲/模糊背后已渲染的画面。

核心手法与 ScreenMirror 同源——**屏幕抓取投影（screen-grab projection）**：URP RendererFeature 在可配置阶段把相机颜色抓成全局纹理（并额外产一张模糊版），玻璃表面 Shader 用**屏幕空间 UV** 采样它，叠加折射扭曲、毛玻璃模糊、染色、边缘高光、反光条、裂纹。

四种玻璃风格 **归一为同一个 shader 的参数预设**，不拆成四个 Feature：

| 风格 | 主要参数 |
|---|---|
| A · 毛玻璃 / 磨砂 | `_FrostStrength` 高 |
| B · 清玻璃折射 | `_DistortStrength` + 法线图 + 边缘高光 + 反光条 |
| C · 彩色 / 染色 | `_Tint` 着色 + 轻模糊 |
| D · 碎裂 | `_CrackMap` + `_CrackIntensity`（可代码调，越打越碎） |

设计约束（来自仓库硬规则）：

- WebGL 兼容：Shader 与模糊 Pass 不依赖 Compute / MRT，纯 `SAMPLE_TEXTURE2D` + `Blit`。
- 性能优秀：一份抓取（+一份模糊）供任意多块玻璃共享；无玻璃时零额外开销；运行时零分配。
- Feature 独立性：主 `UnityScience.Glass2D` Runtime asmdef 的 `references` 为空；URP 依赖隔离到独立子 asmdef。

明确**不做**（YAGNI）：

- 不做受击碎裂动画 / 程序化碎片飞散（碎裂只做**静态裂纹贴图** + 强度参数）。
- 不做程序运行时生成裂纹路径。
- 不做全屏 / UI 磨砂面板（只做世界空间玻璃物体；屏幕空间 UI 磨砂留待后续，如有需要另起）。
- 不做真折射（厚度/IOR 物理折射）；这是"抓屏近似折射"，是已接受的取舍。

## 2. 核心决策（brainstorm 收敛结果）

| 维度 | 决策 |
|---|---|
| 应用形式 | **世界空间玻璃物体**（挂 SpriteRenderer / MeshRenderer），复用 ScreenMirror 表面采样范式 |
| 风格归一 | 四种风格 = **同一 shader 的参数预设**，Editor 菜单生成 4 个预设 `.mat` |
| 毛玻璃模糊 | **方案一**：抓屏 + 专用可分离/盒状模糊 Pass（仿 Light2DBlur，ping-pong），产**两张全局纹理**（锐 + 模糊） |
| 折射 | 法线贴图 + 流动扭曲（同 ScreenMirror），强度可调 |
| 碎裂 | 静态裂纹贴图 + `_CrackIntensity`（运行时可调，模拟"越打越碎"） |
| 边缘高光 | 2D 平面无真菲涅尔，用 **UV 到边缘距离** 近似边缘菲涅尔高光 |
| 抓取时机 | 可配置 `captureEvent`，默认 `AfterRenderingOpaques`（玻璃走透明队列，晚于抓取，避免自反馈） |
| 交付范围 | 完整 Feature（Runtime + URP 子 asmdef + Editor + Tests + README）+ Demos 演示 |

## 3. 架构与数据流

```
[Glass2DSurface 组件] --OnEnable/OnDisable--> [Glass2DRegistry(静态表)]
                                                      |
                                                      v
[Glass2DRendererFeature] --仅 Game 相机 & Count>0 时 enqueue--> [Glass2DCapturePass]
                                                      |
   ① Blitter.BlitCameraTexture(cameraColor -> 降采样 grabSharp)
        -> cmd.SetGlobalTexture("_Glass2DTex", grabSharp) + texel size
   ② Blit grabSharp -> blurA（更小降采样）-> ping-pong 模糊 N 次（Glass2DBlur.shader，递增 _BlurOffset）
        -> cmd.SetGlobalTexture("_Glass2DBlurTex", blurFinal) + texel size
                                                      |
                                                      v
[Glass2D.shader（透明队列）] screenUV = screenPos.xy/screenPos.w
   screenUV += 法线扭曲(normalMap*distort) + crackMap 扭曲
   colSharp = SAMPLE(_Glass2DTex, screenUV)
   colBlur  = SAMPLE(_Glass2DBlurTex, screenUV)
   col = lerp(colSharp, colBlur, _FrostStrength)
   col = col * _Tint + 边缘高光 + 反光条 + 裂纹亮线
```

数据流步骤：

1. 玻璃物体上的 `Glass2DSurface` 组件 `OnEnable` 注册进 `Glass2DRegistry`，`OnDisable` 注销。
2. `Glass2DRendererFeature.AddRenderPasses`：仅当 `cameraType == Game` 且 `Glass2DRegistry.Count > 0` 时 enqueue 抓取 Pass——**没有玻璃时直接 return，零开销**。
3. `Glass2DCapturePass`：
   - `OnCameraSetup`：取 `cameraTargetDescriptor`，按 `captureDownsample` 缩放出 `grabSharp` 尺寸；按 `blurDownsample` 缩放出模糊 ping-pong RT 尺寸；`depthBufferBits = 0`、`msaaSamples = 1`，用 `RenderingUtils.ReAllocateIfNeeded` 复用 RTHandle。
   - `Execute`：
     - `Blitter.BlitCameraTexture(cmd, cameraColor, grabSharp)` → `SetGlobalTexture("_Glass2DTex", grabSharp)` + 设 `_Glass2DTexelSize`。
     - `Blit(grabSharp → blurA)` 降采样；对 `blurA/blurB` 用 `Glass2DBlur.shader` ping-pong `blurIterations` 次，每次 `_BlurOffset` 递增 → 最终 `SetGlobalTexture("_Glass2DBlurTex", blurFinal)` + 设 `_Glass2DBlurTexelSize`。
   - `renderPassEvent` 由 Feature 的 `captureEvent` 决定。
4. 玻璃 Shader（透明队列）用 `screenPos.xy / screenPos.w` 得屏幕 UV，采样两张全局纹理。

### 解耦方式（沿用 Light2D / ScreenMirror 范式）

- `Glass2DRegistry`、`Glass2DUtil` 放在**主 Runtime**（不依赖 URP），保持 `UnityScience.Glass2D` 的 `references` 为空。
- URP 子 asmdef `UnityScience.Glass2D.URP` 引用主 Runtime（拿 Registry / Util）+ URP.Runtime + Core.Runtime。
- 主 Runtime **不**反向引用 URP。

## 4. 目录结构与程序集

```
Features/Glass2D/
├── Runtime/
│   ├── Glass2DRegistry.cs              # 静态注册表，供 URP 子 asmdef 取活跃玻璃数
│   ├── Glass2DSurface.cs              # 玻璃组件：注册 + MaterialPropertyBlock 逐物体参数
│   ├── Glass2DUtil.cs                 # 降采样枚举 + 尺寸计算 + 全局纹理/texel 名常量
│   ├── Shaders/
│   │   ├── Glass2D.shader            # 透明，采样双全局纹理，WebGL 兼容
│   │   └── Glass2DBlur.shader        # 盒状模糊（仿 Light2DBlur），供毛玻璃 ping-pong
│   └── UnityScience.Glass2D.asmdef          # references: []  ← 硬规则：空
├── URP/Runtime/
│   ├── Glass2DRendererFeature.cs     # 暴露 captureEvent + captureDownsample + blur 参数
│   ├── Glass2DCapturePass.cs         # 抓屏 + 模糊 → 双全局纹理
│   └── UnityScience.Glass2D.URP.asmdef      # refs: Glass2D + URP.Runtime + Core.Runtime
├── Editor/
│   ├── Glass2DMenu.cs                # Tools 菜单：创建 4 种预设玻璃 Quad
│   └── UnityScience.Glass2D.Editor.asmdef   # refs: UnityScience.Glass2D
├── Tests/
│   ├── Glass2DTests.cs               # EditMode：Util 尺寸 + 注册表
│   └── UnityScience.Glass2D.Tests.asmdef    # refs: Glass2D + UnityTestRunner + nunit
└── README.md
```

asmdef 清单：

| asmdef | 路径 | references |
|---|---|---|
| `UnityScience.Glass2D` | `Features/Glass2D/Runtime/` | `[]`（空） |
| `UnityScience.Glass2D.URP` | `Features/Glass2D/URP/Runtime/` | `UnityScience.Glass2D`, `Unity.RenderPipelines.Universal.Runtime`, `Unity.RenderPipelines.Core.Runtime` |
| `UnityScience.Glass2D.Editor` | `Features/Glass2D/Editor/` | `UnityScience.Glass2D` |
| `UnityScience.Glass2D.Tests` | `Features/Glass2D/Tests/` | `UnityScience.Glass2D` + UnityTestRunner + nunit |

## 5. 组件 / Shader API

### `Glass2DRegistry`（静态）

```csharp
public static class Glass2DRegistry
{
    public static readonly List<Glass2DSurface> Surfaces;
    public static int Count { get; }          // RendererFeature 用它判断是否抓取
    public static void Register(Glass2DSurface s);
    public static void Unregister(Glass2DSurface s);
}
```

### `Glass2DUtil`（静态，与 URP 无关）

```csharp
public enum Glass2DDownsample { Full = 1, Half = 2, Quarter = 4 }

public static class Glass2DUtil
{
    public const string GlobalTextureName      = "_Glass2DTex";
    public const string GlobalTexelSizeName     = "_Glass2DTexelSize";
    public const string GlobalBlurTextureName  = "_Glass2DBlurTex";
    public const string GlobalBlurTexelSizeName = "_Glass2DBlurTexelSize";

    // 至少为 1，避免 0 尺寸 RT
    public static void CalcDownsampledSize(int srcW, int srcH, Glass2DDownsample mode,
        out int w, out int h);
}
```

### `Glass2DSurface`（MonoBehaviour）

挂在带 `Renderer`（Sprite/Mesh 均可）的玻璃物体上。`OnEnable`/`OnDisable` 注册/注销；通过 `MaterialPropertyBlock` 驱动逐物体参数，使多块玻璃共用同一材质也能各不相同；`OnValidate`/`Apply()` 刷新 MPB；无 `Renderer` 时跳过 MPB 写入（便于纯逻辑测试）。Shader 属性 ID 静态缓存。

| 参数 | 类型 | 默认 | 含义 | 风格 |
|---|---|---|---|---|
| `FrostStrength` | float 0..1 | 0 | 锐↔模糊插值（0=清透 / 1=全模糊） | A |
| `DistortStrength` | float | 0 | 法线折射扭曲强度 | B |
| `FlowSpeed` | Vector2 | (0,0) | 法线贴图流动速度（UV/秒） | B |
| `NormalMap` | Texture | null | 折射法线贴图（亦可放材质上） | B |
| `NormalTiling` | Vector2 | (1,1) | 法线 UV 平铺 | B |
| `Tint` | Color(RGBA) | white | 染色 + 整体不透明度（A 通道） | C/全部 |
| `EdgeGlowColor` | Color | white | 边缘高光颜色 | B/全部 |
| `EdgeGlowWidth` | float 0..0.5 | 0 | 边缘高光宽度（UV 到边距离阈值；0=关闭） | B/全部 |
| `EdgeGlowIntensity` | float | 0 | 边缘高光强度 | B/全部 |
| `GlossColor` | Color | white | 斜向反光条颜色 | B |
| `GlossWidth` | float | 0 | 反光条宽度（0=关闭） | B |
| `GlossSpeed` | float | 0 | 反光条流动速度 | B |
| `CrackMap` | Texture | null | 裂纹贴图（RG=裂纹局部法线，B/A=裂纹亮度遮罩；留空=无裂纹） | D |
| `CrackIntensity` | float 0..1 | 0 | 裂纹可见度/强度（运行时可调，越打越碎） | D |
| `CrackDistort` | float | 0 | 裂纹处额外折射扭曲 | D |
| `CrackTint` | Color | white | 裂纹亮线颜色 | D |

### `Glass2D.shader`（表面）

- `Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }`，`Blend SrcAlpha OneMinusSrcAlpha`，`ZWrite Off`，`Cull Off`（兼容 SpriteRenderer 翻转 / 双面玻璃）。
- 全局纹理 `_Glass2DTex` / `_Glass2DBlurTex`（由 CapturePass 注入），逐物体参数走 `CBUFFER_START(UnityPerMaterial)`。
- WebGL 兼容：无 compute / MRT，纯 `SAMPLE_TEXTURE2D`。
- 片元逻辑：
  1. `screenUV = i.screenPos.xy / i.screenPos.w`。
  2. 折射：采 `NormalMap`（按 `_Time.y * FlowSpeed` 滚动）→ `screenUV += nrm.xy * DistortStrength * _Glass2DTexelSize.xy`。
  3. 裂纹：采 `CrackMap`，`crackMask = crack.b * CrackIntensity`；`screenUV += crackNormal.xy * CrackDistort * crackMask * _Glass2DTexelSize.xy`。
  4. `colSharp = SAMPLE(_Glass2DTex, screenUV)`；`colBlur = SAMPLE(_Glass2DBlurTex, screenUV)`；`col = lerp(colSharp, colBlur, FrostStrength)`。
  5. `col.rgb *= Tint.rgb`；`alpha = Tint.a`。
  6. 边缘高光：`edge = 1 - smoothstep(0, EdgeGlowWidth, min(uv到四边距离))`；`col.rgb += EdgeGlowColor.rgb * edge * EdgeGlowIntensity`。
  7. 反光条：沿 `(uv.x + uv.y)` 斜向坐标 + `_Time.y * GlossSpeed`，取窄带 → `col.rgb += GlossColor.rgb * band`。
  8. 裂纹亮线：`col.rgb += CrackTint.rgb * crackMask`；`alpha = max(alpha, crackMask)`（裂纹处更实）。
  9. 输出 `half4(col.rgb, alpha)`。
- 材质上同时暴露全部属性（作为 MPB 默认值来源），MPB 覆盖逐物体值。

### `Glass2DBlur.shader`（模糊）

- 仿 `Light2DBlur`：单 Pass，4-tap（或 5-tap 含中心）盒状模糊，`_BlurOffset * _MainTex_TexelSize.xy` 控制半径，`ZWrite Off` `Cull Off`。CapturePass ping-pong 调用，逐次增大 `_BlurOffset` 形成更宽模糊。

### `Glass2DRendererFeature`（Inspector）

| 字段 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `captureEvent` | `RenderPassEvent` | `AfterRenderingOpaques` | 在哪个阶段抓屏（玻璃必须晚于此阶段渲染） |
| `captureDownsample` | `Glass2DDownsample` | `Half` | 锐抓屏降采样档 |
| `blurDownsample` | `Glass2DDownsample` | `Quarter` | 模糊源降采样档（更小更快） |
| `blurIterations` | int 0..6 | 3 | 毛玻璃 ping-pong 模糊迭代次数 |
| `blurOffset` | float | 1.5 | 单次模糊基础偏移（逐迭代递增） |

使用方式：打开 `UniversalRendererData` → Add Renderer Feature → `Glass2DRendererFeature`（与 Light2D / ScreenMirror 一致，需手动注册）。

## 6. 反馈循环约定

- **默认安全**：`captureEvent = AfterRenderingOpaques` + 玻璃材质走透明队列 → 玻璃自身不进抓取 buffer，无反馈。
- README 写明硬约定：**玻璃物体的渲染阶段必须晚于 `captureEvent`**。若把 `captureEvent` 调到 `AfterRenderingTransparents` 且玻璃也在透明队列，玻璃会自照产生反馈/拖影。
- 多块玻璃互相重叠时，后渲染的玻璃采样的是"含前一块玻璃之前"的抓屏（抓屏是渲染不透明后一次性的），因此玻璃之间不互相折射——这是已接受的取舍（避免逐玻璃重抓）。

## 7. 性能与 WebGL

- 无玻璃：`Glass2DRegistry.Count == 0` → `AddRenderPasses` 直接 return，零额外开销。
- 抓取成本：单次降采样 Blit（默认 0.5x）+ 模糊链（默认 0.25x 源、3 次 ping-pong）。两张全局纹理被任意多块玻璃共享 → **N 块玻璃仍只抓+模糊一次**。
- v1 取舍：即使场景没有毛玻璃面板也会产 `_Glass2DBlurTex`。后续可加 `Glass2DRegistry.AnyFrosted` 标志，无毛玻璃时跳过模糊链（spec 标记为可选优化，非 v1 必需）。
- 运行时零分配：RTHandle 用 `ReAllocateIfNeeded` 复用；`MaterialPropertyBlock` 实例复用；模糊材质实例在 Pass 内复用。
- MSAA：抓取目标 `msaaSamples = 1`，`Blitter.BlitCameraTexture` 顺带解析。
- WebGL：模糊走 Blit，无 Compute / MRT，全兼容。

## 8. Demo / Editor / 文档

- `Demos/Editor/SceneBuilder.cs` 增加 "Glass2D Demo" 生成：彩色 2D 背景（精灵/方块/旋转物体）+ 四块玻璃 Quad（分别用 Frost / Clear / Tinted / Cracked 预设材质）+ 相机；并在控制台/README 提示需手动把 `Glass2DRendererFeature` 加到 `UniversalRendererData`。
- `Demos/Runtime/Glass2DDemoController.cs`：OnGUI 滑条调 `FrostStrength` / `DistortStrength` / `CrackIntensity` / `Tint`，按钮切换预设，演示"越打越碎"（递增 CrackIntensity）。
- `UnityScience.Demos` 与 `UnityScience.Demos.Editor` asmdef 增加对 `UnityScience.Glass2D` 的引用。
- Feature Editor `Glass2DMenu`：`Tools > UnityScience > Glass2D > Create Frosted / Clear / Tinted / Cracked Glass` 四个菜单项，各创建带对应预设材质 + `Glass2DSurface` 组件的 Quad；预设材质放 `Assets/UnityScience/Demos/Configs`（仿 ScreenMirrorMenu）。
- 写 `Features/Glass2D/README.md` 自包含使用说明（4 预设、参数表、URP 接入、反馈约定、WebGL 注意）。
- 在仓库 `CLAUDE.md` 的「各 Feature 概览」「程序集定义清单」补 `Glass2D` 条目（含 URP 子 asmdef 例外说明，类比 ScreenMirror.URP）；功能模块数量 10 → 11。Glass2D 无对外协作接口，不进「跨 Feature 协作接口清单」。

## 9. 测试

- EditMode（`UnityScience.Glass2D.Tests`，仿 ScreenMirrorTests）：
  - `Glass2DUtil.CalcDownsampledSize`：Full / Half / Quarter 对给定屏幕尺寸的预期宽高，且永不为 0。
  - `Glass2DRegistry`：Register/Unregister 去重与计数；Register(null) 被忽略；起始为空；组件 `OnEnable` 自动注册并去重。
- Shader 不做单测（仓库约定）。

## 10. 验收

- MSBuild 编译 `0 个错误`。
- 单 Feature 独立性：把其他 Feature 临时移出 `Assets/`，`UnityScience.Glass2D` + `.URP` 仍能编译。
- 主 `UnityScience.Glass2D` asmdef `references` 为空（校验脚本通过）。
- Demo 场景：背景物体透过四块玻璃分别呈现 毛玻璃模糊 / 清玻璃折射+高光 / 彩色染色 / 裂纹；`FrostStrength` 0↔1 切清透↔磨砂；`DistortStrength` 提升出现折射扭曲；`CrackIntensity` 递增裂纹加重；无玻璃时 Profiler 无抓取/模糊 Pass。
```
