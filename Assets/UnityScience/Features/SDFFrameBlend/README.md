# SDFFrameBlend

SDF（有向距离场）帧间平滑混合 Shader 库 + Animator。把粒子帧 SDF 序列在 Shader 中插值，得到无锯齿、流畅的过渡。

## 程序集

- Runtime: `UnityScience.SDFFrameBlend`（references: 空）
- Tests: `UnityScience.SDFFrameBlend.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `SDFFrameData` | `Runtime/Data/` | ScriptableObject：frameCount、fps、逐帧 UV 数组、sdfMaxDistance |
| `SDFFrameAnimator` | `Runtime/Systems/` | 逐实例 MonoBehaviour：`Play`/`Stop`/`Pause`/`SetNormalizedTime` |

## 编辑器准备

1. 用 `ParticleToSpriteSheet` Feature 把粒子捕获为帧序列 + SDF 图集（勾选 Generate SDF）。
2. 该工具会自动生成对应的 `SDFFrameData.asset`，含 frameUVs 数组。
3. 或手动 `Assets > Create > UnityScience > SDFFrameData` 后填字段。

## 快速上手

```csharp
// 挂在带 MeshRenderer 的 GameObject 上
var animator = GetComponent<SDFFrameAnimator>();
animator.data = mySDFFrameData;
animator.material = sdfMaterial;     // 使用 SDFFrameBlend.shader 的材质
animator.Play(loop: true);

// 手动控制
animator.Pause();
animator.SetNormalizedTime(0.5f);    // 跳到序列中点
animator.Stop();
```

## Shader

| 名称 | 路径 | 用途 |
|---|---|---|
| `UnityScience/SDFFrameBlend` | `Runtime/Shaders/SDFFrameBlend.shader` | 完整 URP 参考实现 |
| `SDFFrameBlend.hlsl` | `Runtime/Shaders/` | 可复用混合函数（`SampleSDFFrameBlend(...)`） |
| `SDFFrameBlendInput.hlsl` | `Runtime/Shaders/` | 逐实例属性声明（FrameA_UV/FrameB_UV/FrameLerp/SDFThreshold/SDFSoftness） |

把 `SDFFrameBlendInput.hlsl` + `SDFFrameBlend.hlsl` `#include` 到任何自定义 Shader，即可获得 SDF 帧混合能力。

## 与 EntityFramework 集成

SDFFrameBlend 自身只是独立的 MonoBehaviour 动画。若要让 EntityFramework 的 `SpriteInstanceManager` 批渲染使用 SDF 帧混合：

1. 在 `Demos/Runtime/EntitySDFFrameOverride.cs` 中实现了 `ISpriteFrameOverride`（EntityFramework 的对外接口），把 `SDFFrameData[]` 注册表作为帧 UV 源。
2. 装配代码：
   ```csharp
   var override = new EntitySDFFrameOverride(sdfFrameDataArray, loop: true);
   spriteInstanceManager.SetFrameOverride(override, sdfMaterial, threshold: 0.5f, softness: 0.02f);
   ```

SDFFrameBlend 本身不依赖 EntityFramework；这种集成是 Demos 层的"上层装配"。

## 关键设计

- **运行时双帧采样**：Shader 同时采样 FrameA、FrameB SDF，按 lerp 插值后阈值化。
- **零 alpha 渐变锯齿**：SDF 值在帧间线性插值后再做阈值，得到平滑过渡的轮廓。
- **WebGL 兼容**：不依赖 Compute / MRT。

## 测试

`Tests/UnityScience.SDFFrameBlend.Tests.asmdef` 已就位，测试代码待补。
