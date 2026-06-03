# Glass2D（2D 玻璃效果）

世界空间 2D 玻璃物体：透出并扭曲/模糊背后已渲染的画面。四种风格 = 同一 shader 的参数预设：
**毛玻璃（磨砂）/ 清玻璃折射 / 彩色（染色）/ 碎裂**。复用"抓背景→屏幕空间表面采样"范式，WebGL 兼容。

## 工作原理

1. URP `Glass2DRendererFeature` 在 `captureEvent`（默认 `AfterRenderingOpaques`）把 `cameraColor` 降采样抓成全局锐纹理 `_Glass2DTex`。
2. 对锐图做可分离高斯模糊（水平 Pass + 垂直 Pass，多轮 ping-pong）得到 `_Glass2DBlurTex`（供毛玻璃）——大范围模糊靠「低分辨率基底 + 多轮 H+V 迭代」获得，全局 `blurStrength` 调每轮采样间距，全程硬件双线性插值，平滑无块状。
3. 玻璃材质（透明队列）用屏幕空间 UV 采样两张纹理，按 `_FrostStrength` 插值，叠加折射扭曲 / 染色 / 边缘高光 / 反光条 / 裂纹。

一份抓取 + 模糊供任意多块玻璃共享；无活跃玻璃时整条 Pass 跳过，零开销。

## 快速开始

1. **注册 RendererFeature**：打开项目的 `UniversalRendererData` → `Add Renderer Feature` → `Glass2DRendererFeature`。
2. **创建玻璃物体**：菜单 `Tools > UnityScience > Glass2D > Create Frosted / Clear / Tinted / Cracked Glass`，会生成带 `UnityScience/Glass2D` 材质 + `Glass2DSurface` 组件的 Quad（也可手动给任意 SpriteRenderer/MeshRenderer 挂该材质 + 组件）。
3. **一键演示场景**：菜单 `Tools > UnityScience > Scene Builder > Glass2D 玻璃效果 (2D Glass)`。

## 组件参数（Glass2DSurface）

逐物体参数通过 `MaterialPropertyBlock` 生效，多块玻璃可共用一份材质而各不相同。运行时改字段后调用 `Apply()` 刷新。

| 分组 | 参数 | 说明 |
|---|---|---|
| 毛玻璃 | `frostStrength` (0~1) | 锐↔模糊插值，1=全磨砂 |
| 折射 | `distortStrength` / `normalMap` / `flowSpeed` / `normalTiling` | 法线流动折射，留空法线图=无折射 |
| 着色 | `tint` (RGBA) | RGB 染色，A=整体不透明度 |
| 边缘高光 | `edgeGlowColor` / `edgeGlowWidth` / `edgeGlowIntensity` | UV 到边距离近似菲涅尔，width=0 关闭 |
| 反光条 | `glossColor` / `glossWidth` / `glossSpeed` | 斜向流动反光带，width=0 关闭 |
| 裂纹 | `crackMap` / `crackIntensity` / `crackDistort` / `crackTint` | 裂纹贴图(RG=法线,B=遮罩)，intensity 可运行时调（越打越碎） |

> 已随附示例裂纹贴图 `Runtime/Textures/Glass2DCrack_Sample.png`（蛛网状，按线性/非 sRGB 导入）。`Tools > UnityScience > Glass2D > Create Cracked Glass` 与 Scene Builder 的碎裂预设会自动挂上它；自备裂纹图时注意在导入设置里关闭 sRGB（RG 当法线数据用）。

## RendererFeature 参数

| 字段 | 默认 | 说明 |
|---|---|---|
| `captureEvent` | `AfterRenderingOpaques` | 抓屏阶段；玻璃渲染阶段必须**晚于**它 |
| `captureDownsample` | `Half` | 锐抓屏降采样档 |
| `blurDownsample` | `Quarter` | 高斯模糊基底分辨率档（越低越糊越省） |
| `blurIterations` | 5 | H+V 高斯迭代轮数（每轮 2 次 Blit，0=不模糊；越多越宽越糊） |
| `blurStrength` | 1.3 | 全局高斯模糊采样间距倍率（Range 0.5~2.0；加宽优先用迭代轮数与降采样档，>2 会出块状） |

## 反馈循环约定

`captureEvent = AfterRenderingOpaques` + 玻璃走透明队列 → 玻璃自身不进抓取 buffer，无反馈。
若把 `captureEvent` 调到 `AfterRenderingTransparents` 且玻璃也在透明队列，玻璃会自照产生反馈/拖影。
多块玻璃互相重叠时不互相折射（抓屏在不透明后一次性完成）——已接受的取舍。

## WebGL 注意

模糊走 `Blit`、表面 shader 纯 `SAMPLE_TEXTURE2D`，不依赖 Compute / MRT，WebGL 兼容。

## 程序集

| asmdef | references |
|---|---|
| `UnityScience.Glass2D` | `[]`（空，Feature 独立性硬规则） |
| `UnityScience.Glass2D.URP` | `UnityScience.Glass2D` + URP.Runtime + Core.Runtime |
| `UnityScience.Glass2D.Editor` | `UnityScience.Glass2D` |
| `UnityScience.Glass2D.Tests` | `UnityScience.Glass2D` + TestRunner + nunit |
