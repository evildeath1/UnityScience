# RainWeather（2D 雨水天气效果）

以 **UV 动画为主、非粒子** 的 2D 雨水天气合集：全屏雨丝、镜头水珠（折射扭曲）、地面涟漪/积水、湿润压暗、雷电闪白，并支持晴↔暴雨强度过渡。WebGL 兼容（无 Compute / MRT / GrabPass，仅 `SAMPLE_TEXTURE2D` + 单 RT Blit）。

> 参考：知乎《基于Unity的2D天气效果--雨水》的「多层 UV 滚动叠加营造景深」思路。

## 原理

两条渲染路径，共享一个雨势强度：

1. **全屏雨效（URP 后处理）**：`RainWeatherRendererFeature` → `RainWeatherComposePass` 在 `AfterRenderingTransparents` 阶段把 `cameraColor` 用雨材质两次 Blit（`cameraColor →(折射+雨丝+水珠+压暗+雷电) temp → cameraColor`）。材质来自 `RainWeatherController` 持有的运行时材质实例，经 `RainWeatherRegistry` 暴露给 Pass；无控制器时零开销。
2. **地面涟漪/积水（世界空间）**：`UnityScience/RainGround` 普通透明物体材质，贴在俯视地面 Quad 上，世界 XY → 网格 hash 涟漪 + 径向 sin 扩散 + 湿润反光，由 `RainGroundSurface`（MaterialPropertyBlock）驱动。

`RainWeatherController` 每帧把雨势强度推给全屏材质，并用 `Shader.SetGlobalFloat("_GlobalRainIntensity", ...)` 共享给地面材质。

## 安装到 URP

打开 `UniversalRendererData` → **Add Renderer Feature → RainWeather Renderer Feature**。
- **Render Event**：合成阶段，默认 `After Rendering Transparents`。

## 使用

1. 菜单 `Tools > UnityScience > RainWeather > Generate Textures` 程序化生成雨丝/噪声贴图并创建 `RainWeatherConfig`。
2. 菜单 `Tools > UnityScience > RainWeather > Create Rain Weather Controller` 创建天气控制器（自动关联 Config）。
3. （可选）`Tools > UnityScience > RainWeather > Create Rain Ground Quad` 创建地面涟漪 Quad。
4. 确认已按「安装到 URP」添加 RendererFeature。

运行时 API（`RainWeatherController`）：

```csharp
controller.SetWeather(1f, 3f);   // 3 秒内过渡到暴雨
controller.SetWeather(0f, 5f);   // 5 秒内放晴
controller.TriggerLightning();   // 立即触发一次雷电闪白
```

### 组件参数（RainWeatherController）

| 参数 | 说明 |
|---|---|
| `config` | RainWeatherConfig，全部可调参数 |
| `CurrentIntensity` | 只读，当前雨势强度（0=晴 1=暴雨） |

### 主要配置项（RainWeatherConfig）

| 分组 | 字段 | 说明 |
|---|---|---|
| 强度 | `defaultIntensity` / `transitionDuration` | 起始强度 / 过渡时长 |
| 雨丝 | `layer1/2/3` / `windTilt` / `windJitter` / `rainBrightness` | 三层景深 tiling&speed / 倾角 / 抖动 / 亮度 |
| 水珠 | `dropletDensity` / `dropFall` / `refractStrength` | 密度 / 下滑&拖尾 / 折射强度 |
| 压暗 | `wetTint` | 冷色调 rgb + 压暗权重 a |
| 雷电 | `lightningInterval` / `lightningDecay` | 随机间隔 / 闪白衰减 |
| 地面 | `rippleTiling/Speed/Strength/Freq` / `puddleTint` / `wetGloss` | 涟漪与积水 |

## WebGL / 性能

- 全屏后处理：两次 Blit + 单张中转 RT，无 Compute/MRT/GrabPass。
- 雨丝/水珠为 UV 动画 + 内联 hash，无粒子，移动端友好。
- 无活跃控制器时 RendererFeature 直接 return，零开销。
- 运行时零分配：运行时材质 + RTHandle + MaterialPropertyBlock 复用。

## 打包注意（Shader Stripping）

`RainWeatherController` 运行时用 `Shader.Find("UnityScience/RainWeather")` 创建材质。打包（Build）时若该 Shader 未被任何场景中的 Material 资产引用，可能被 Shader Stripping 移除，导致运行时 `Shader.Find` 返回 null、全屏雨效静默失效。

规避：把 `UnityScience/RainWeather` 与 `UnityScience/RainGround` 加入 `Project Settings > Graphics > Always Included Shaders`；或确保场景里至少有一个使用这两个 Shader 的 Material 资产（用 `Create Rain Ground Quad` 菜单生成的 `RainGround.mat` 即满足地面 Shader 的引用）。

## 已知平台差异

抓屏/Blit 在不同图形 API 下可能存在 Y 轴方向差异；若雨丝方向反了，把全屏 Shader frag 里采样 `_RainTex` 的 `luv.y` 滚动方向取反，或对 `uv.y` 取反。

## 演示

菜单 `Tools > UnityScience > Scene Builder > RainWeather 雨水天气` 一键生成演示场景（俯视相机 + 彩色内容 + 地面涟漪 Quad + 控制器 + 调参 GUI）。记得按「安装到 URP」添加 RendererFeature。
