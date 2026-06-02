# ScreenMirror（屏幕抓取镜面）

把当前屏幕已渲染的颜色 buffer 显示在任意模型表面，呈现"类似镜面"的观感。屏幕抓取投影方案，WebGL 兼容、性能优秀。

## 原理

URP RendererFeature 在可配置阶段把 cameraColor 降采样 Blit 到一张全局纹理 `_ScreenMirrorTex`，镜面 Shader 用屏幕空间 UV 采样它，叠加 UV 偏移、水平镜像插值、法线贴图流动扭曲。一份抓取供任意多面镜子共享（N 面镜子仍只抓一次）；无镜面时零开销。

**避免自照反馈（关键）**：镜面 Shader 的 Pass 使用自定义 `LightMode = "ScreenMirror"`（见 `ScreenMirrorUtil.LightModeTag`）。任何内置渲染 Pass（含 URP 2D Renderer 的 `Render2DLightingPass`，它只识别 `Universal2D`/`SRPDefaultUnlit`/`NormalsRendering`）都不会绘制镜面，因此抓屏阶段拿到的是"无镜面的干净场景"；镜面改由本 Feature 的 `ScreenMirrorDrawPass` 在抓屏**之后**按该 LightMode 单独绘制到相机 color+depth。

> 这一设计让 ScreenMirror 同时兼容 **URP 2D Renderer 与 3D Universal Renderer**。2D Renderer 把不透明+透明几何体塞在同一个 Pass 里一次画完，没有"不透明已画、透明未画"的中间时点，无法靠 `RenderPassEvent` 切出无镜面的场景；自定义 LightMode + 独立绘制 Pass 是绕过该架构限制的通用方案。**正因镜面只由本 Feature 的绘制 Pass 渲染，Feature 未挂到 Renderer 上时镜面将不可见。**

## 安装到 URP

打开你的 Renderer Data（**2D Renderer 或 Universal Renderer 均可**）→ **Add Renderer Feature → Screen Mirror Renderer Feature**。
配置项：
- **Capture Event**：抓屏阶段，默认 `After Rendering Opaques`。
- **Downsample**：`Full`(1x) / `Half`(0.5x，默认) / `Quarter`(0.25x)。

## 使用

1. 任意带 `MeshRenderer` 的物体上挂材质 `UnityScience/ScreenMirror`（或菜单 `Tools > UnityScience > Screen Mirror > Create Mirror Quad` 一键创建）。
2. 加 `ScreenMirrorSurface` 组件 —— 它注册到 `ScreenMirrorRegistry` 并通过 MaterialPropertyBlock 驱动逐物体参数。

### 组件参数（ScreenMirrorSurface）

| 参数 | 说明 |
|---|---|
| `uvOffset` | 屏幕空间 UV 偏移 |
| `flipBlend` (0..1) | 水平镜像插值：0=直采(透视)/1=左右翻转(镜像) |
| `distortStrength` | 法线扭曲强度，0 = 纯净镜面 |
| `flowSpeed` | 法线贴图流动速度（UV/秒） |
| `normalMap` | 流动法线贴图（扭曲源） |
| `tint` | 着色 / 不透明度 |

运行时改参数后调用 `Apply()` 刷新 MaterialPropertyBlock。

## 反馈循环约定

自照反馈已由"自定义 LightMode + 独立绘制 Pass"在架构上根除（见上文「原理」），无需依赖 `Capture Event` 与镜面绘制阶段的先后约定。`Capture Event` 只需满足"晚于场景主绘制、早于镜面绘制阶段（`After Rendering Transparents`）"，默认 `After Rendering Opaques` 即可。

## 已知平台差异

抓屏纹理在不同图形 API 下可能存在 Y 轴方向差异；若在某平台镜面画面上下颠倒，在 Shader 片元里把 `screenUV.y` 取反即可。WebGL（GLES）与 D3D 实测一致，通常无需处理。

## WebGL / 性能

- Shader 无 Compute / MRT，纯 `SAMPLE_TEXTURE2D`，WebGL 兼容。
- 默认 0.5x 降采样 ≈ 全屏 1/4 像素；带扭曲时几乎无损。
- 运行时零分配：RTHandle 与 MaterialPropertyBlock 复用。

## 演示

菜单 `Tools > UnityScience > Scene Builder > Screen Mirror 镜面` 一键生成演示场景（旋转方块 + 镜面 Quad/球 + 调参 GUI）。记得按上面"安装到 URP"添加 RendererFeature。
