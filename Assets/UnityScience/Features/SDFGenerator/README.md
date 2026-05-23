# SDFGenerator

纯编辑器工具：使用 8SSEDT（8-point Sequential Sweep EDT）算法生成亚像素精度的 SDF（Signed Distance Field）纹理。可处理单张图片或打包多帧为 SDF 精灵图集。

## 程序集

- Editor: `UnityScience.SDFGenerator.Editor`（references: 空）
- Tests: `UnityScience.SDFGenerator.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `SDFGenerator`（静态类） | `Editor/SDFGenerator.cs` | `GenerateSDF(Texture2D, float)` 静态方法 |

Namespace: `UnityScience.Editor.SDFGenerator`（历史遗留，未改）。

## 快速上手

```csharp
using SDFGen = UnityScience.Editor.SDFGenerator.SDFGenerator;

Texture2D sdfTexture = SDFGen.GenerateSDF(sourceTexture, maxDistance: 16f);
// sdfTexture 中：0.5 = 边界，>0.5 = 内部，<0.5 = 外部
```

## 使用场景

- 烘焙单张轮廓图为 SDF（用于平滑放大、描边、阴影等）。
- 配合 `ParticleToSpriteSheet` 把粒子帧序列烘焙为 SDF 图集（供 `SDFFrameBlend` 使用）。

## 关键设计

- **算法**：8SSEDT，两次扫描完成距离场计算，O(n·m) 复杂度。
- **亚像素精度**：通过对源图 alpha 通道的双线性插值得到亚像素边界距离。
- **输出范围**：归一化到 `[0, 1]`，0.5 为边界。Shader 中减去 0.5 再除以 `maxDistance` 还原为带符号距离（单位：源像素）。

## 测试

`Tests/UnityScience.SDFGenerator.Tests.asmdef` 已就位，测试代码待补。
