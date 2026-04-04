# SDF Frame Blend Design

## Overview

基于距离场（SDF）的序列帧帧间插值系统。通过离线预烘焙每帧的 SDF 纹理，在运行时对相邻帧的 SDF 做 lerp，实现形状平滑变形的帧间过渡效果（类似 metaball 融合感）。

**目标：**
- 让低帧率序列帧动画在帧间产生平滑的形状变形过渡
- 支持 GPU 实例化（大量实体）和单独对象两种使用场景
- 模块化设计：SDF 生成器、Shader 模块、运行时组件均可独立使用

## 1. SDF 生成器（编辑器工具模块）

### 模块：`SDFGenerator`

独立的纯静态工具类，不依赖任何 UnityScience 系统。

**路径：** `Assets/UnityScience/Editor/SDFGenerator/SDFGenerator.cs`

**程序集：** 独立 editor-only asmdef `SDFGenerator`，零外部依赖。

**算法：** 8SSEDT（Eight-Points Signed Sequential Euclidean Distance Transform）
- 亚像素精度的精确有符号距离场算法
- 两遍扫描，O(n) 复杂度
- 从 alpha 通道提取二值边界

**公共 API：**

```csharp
public static class SDFGenerator
{
    /// 单张图片生成 SDF 纹理
    /// source: 输入纹理（从 alpha 通道提取边界）
    /// maxDistance: SDF 有效范围（像素单位）
    /// 返回: R8 格式纹理，0.5=边界，>0.5=内部，<0.5=外部
    public static Texture2D GenerateSDF(Texture2D source, float maxDistance);

    /// 原始像素数据生成 SDF 数组
    public static float[] GenerateSDF(Color32[] pixels, int width, int height, float maxDistance);

    /// 多帧打包为 SDF SpriteSheet
    public static Texture2D PackSDFSheet(Texture2D[] frames, int columns, float maxDistance);
}
```

**归一化规则：**
- 距离值映射到 [0, 1] 范围
- 0.5 = 边界
- \>0.5 = 内部（1.0 = 距离边界 maxDistance 像素的内部点）
- <0.5 = 外部（0.0 = 距离边界 maxDistance 像素的外部点）

### ParticleToSpriteSheet 集成

**修改文件：**
- `ParticleToSpriteSheetWindow.cs` — 增加 "Generate SDF" 开关（Toggle）
- `SpriteSheetPacker.cs` — 导出时可选调用 `SDFGenerator.PackSDFSheet()`

**导出产物变化：**
- 新增：SDF SpriteSheet PNG（单通道，与颜色 SpriteSheet 布局一一对应）
- JSON 元数据增加字段：
  - `sdfTexturePath`: string — SDF 纹理文件路径
  - `sdfMaxDistance`: float — 归一化用的最大距离值

## 2. Shader 模块

### 文件结构

```
Assets/UnityScience/Shaders/SDFFrameBlend/
├── SDFFrameBlendInput.hlsl   // per-instance 属性声明
├── SDFFrameBlend.hlsl        // 核心采样与混合函数
└── SDFFrameBlend.shader      // 参考实现（开箱即用）
```

模块化方式与 `SpineGPUAnimation/` 完全一致，任何 shader 可以 include 使用。

### SDFFrameBlendInput.hlsl

Per-instance 属性声明，用于 GPU Instancing：

```hlsl
UNITY_INSTANCING_BUFFER_START(SDFFrameBlendProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FrameA_UVOffsetScale)  // 当前帧 UV (xy=offset, zw=scale)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FrameB_UVOffsetScale)  // 下一帧 UV
    UNITY_DEFINE_INSTANCED_PROP(float,  _FrameLerp)             // 帧间插值系数 0~1
    UNITY_DEFINE_INSTANCED_PROP(float,  _SDFThreshold)          // SDF 边界阈值（默认 0.5）
    UNITY_DEFINE_INSTANCED_PROP(float,  _SDFSoftness)           // 边缘柔和度
UNITY_INSTANCING_BUFFER_END(SDFFrameBlendProps)
```

### SDFFrameBlend.hlsl

纯函数，不依赖特定 shader 结构：

```hlsl
// 采样两帧 SDF 并插值
float SampleSDFBlend(Texture2D sdfTex, SamplerState sdfSampler,
                     float2 uvA, float2 uvB, float t);

// SDF 值 → alpha（smoothstep 边缘）
float SDFAlpha(float sdf, float threshold, float softness);

// 完整的颜色 + SDF 混合，一步到位
float4 SDFFrameBlendColor(Texture2D mainTex, SamplerState mainSampler,
                          Texture2D sdfTex, SamplerState sdfSampler,
                          float2 uvA, float2 uvB,
                          float t, float threshold, float softness);
```

**片元逻辑（SDFFrameBlendColor 内部）：**
1. 采样当前帧颜色 `colorA` 和 SDF `sdfA`
2. 采样下一帧颜色 `colorB` 和 SDF `sdfB`
3. `sdfMix = lerp(sdfA, sdfB, t)` — SDF 形状插值
4. `colorMix = lerp(colorA, colorB, t)` — 颜色插值
5. `alpha = smoothstep(threshold - softness, threshold + softness, sdfMix)` — 插值后 SDF 决定形状
6. 返回 `float4(colorMix.rgb, colorMix.a * alpha)`

### SDFFrameBlend.shader

开箱即用的参考实现：
- URP 兼容，Transparent 渲染队列
- 支持 GPU Instancing
- 纹理属性：`_MainTex`（颜色 SpriteSheet）、`_SDFTex`（SDF SpriteSheet）
- include `SDFFrameBlendInput.hlsl` 和 `SDFFrameBlend.hlsl`
- 当 `_FrameLerp` 为 0 或 1 时退化为普通单帧渲染

## 3. 运行时驱动

### SDFFrameData (ScriptableObject)

**路径：** `Assets/UnityScience/Core/SDFFrameData.cs`

存储序列帧动画的元信息，类似 `GPUAnimationData`：

```csharp
[CreateAssetMenu(menuName = "UnityScience/SDF Frame Data")]
public class SDFFrameData : ScriptableObject
{
    public int frameCount;
    public float fps;
    public Vector4[] frameUVs;       // 每帧的 UV offset/scale
    public float sdfMaxDistance;      // SDF 归一化参数
}
```

### SDFFrameAnimator (MonoBehaviour)

**路径：** `Assets/UnityScience/Systems/SDFFrameAnimator.cs`

挂在单独 GameObject 上，驱动 SDF 帧融合动画：

**配置字段：**
- `SDFFrameData data` — 动画数据引用
- `bool loop` — 是否循环
- `bool playOnAwake` — 自动播放

**运行时状态：**
- `float currentTime` — 当前播放时间
- `bool isPlaying`

**公共 API：**
- `Play()` / `Stop()` / `Pause()`
- `SetNormalizedTime(float t)` — 外部精确控制进度（0~1）

**Update 逻辑：**
1. 推进 `currentTime += Time.deltaTime`
2. 根据 `fps` 计算当前帧索引 `frameIndex` 和插值系数 `t`（小数部分）
3. 从 `SDFFrameData.frameUVs` 查表得到 frameA / frameB 的 UV
4. 通过 `MaterialPropertyBlock` 设置 `_FrameA_UVOffsetScale`、`_FrameB_UVOffsetScale`、`_FrameLerp`

### GPU 实例化集成

**修改文件：**
- `EntityManager.cs` — 增加 SoA 字段：`float[] AnimTimes`、`ushort[] AnimDataIds`
- `SpriteInstanceManager.cs` — batch 渲染时，对使用 SDF 材质的实体额外设置 `_FrameA/B_UVOffsetScale` 和 `_FrameLerp` 到 MaterialPropertyBlock

不需要新的系统组件，复用现有的渲染批处理流程。

## 4. 文件清单与依赖关系

### 新增文件

| 文件 | 类型 | 依赖 |
|------|------|------|
| `Editor/SDFGenerator/SDFGenerator.cs` | Editor 静态工具类 | 无 |
| `Editor/SDFGenerator/SDFGenerator.asmdef` | 程序集定义 | 无 |
| `Shaders/SDFFrameBlend/SDFFrameBlendInput.hlsl` | Shader include | 无 |
| `Shaders/SDFFrameBlend/SDFFrameBlend.hlsl` | Shader include | SDFFrameBlendInput.hlsl |
| `Shaders/SDFFrameBlend/SDFFrameBlend.shader` | 完整 Shader | 上述两个 hlsl |
| `Core/SDFFrameData.cs` | ScriptableObject | 无 |
| `Systems/SDFFrameAnimator.cs` | MonoBehaviour | SDFFrameData |

### 修改文件

| 文件 | 改动内容 |
|------|----------|
| `Editor/ParticleToSpriteSheet/ParticleToSpriteSheetWindow.cs` | 增加 Generate SDF 开关 |
| `Editor/ParticleToSpriteSheet/SpriteSheetPacker.cs` | 导出时可选调用 SDFGenerator，元数据增加 SDF 字段 |
| `Systems/SpriteInstanceManager.cs` | batch 渲染增加 SDF 属性设置 |
| `EntityManager.cs` | 增加 AnimTimes / AnimDataIds SoA 字段 |

### 依赖图

```
SDFGenerator (editor-only, 零依赖)
    ↑ 被调用
ParticleToSpriteSheet (editor-only)

SDFFrameBlend.hlsl (零依赖)
    ↑ include
SDFFrameBlend.shader / 任意自定义 shader

SDFFrameData (零依赖)
    ↑ 引用
SDFFrameAnimator (运行时, 单对象)
SpriteInstanceManager (运行时, 批量)
```

所有新增模块之间无循环依赖。`SDFGenerator` 和 `SDFFrameBlend.hlsl` 均可完全独立使用。
