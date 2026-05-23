# ParticleToSpriteSheet

纯编辑器工具：把 Unity ParticleSystem 的帧序列捕获为精灵图集或独立 PNG，支持实时预览、自动边界裁剪、可选 SDF 烘焙。

## 程序集

- Editor: `UnityScience.ParticleToSpriteSheet.Editor`（references: `UnityScience.SDFGenerator.Editor`）
- Tests: `UnityScience.ParticleToSpriteSheet.Tests`

## 打开工具

`Tools > UnityScience > Particle To Sprite Sheet`

## 工作流

1. 在场景里准备 ParticleSystem 的 Prefab。
2. 工具窗口拖入 prefab，设置：
   - **FPS** — 采样帧率
   - **Scale** — 渲染缩放
   - **Export Format** — Sheet（图集）/ Individual（独立 PNG）/ Both
   - **Sheet Columns** — 0 = 自动计算
   - **Export Dir** — 输出路径（默认 `Assets/Export/SpriteSheets`）
   - **Generate SDF** — 勾选后调用 `SDFGenerator` 生成 SDF 图集
   - **SDF Max Distance** — SDF 最大距离（像素）
3. 点击 **Preview** 实时预览帧序列。
4. 点击 **Export** 完成导出。
5. 若勾选了 SDF，会同时生成 `SDFFrameData.asset` 供 `SDFFrameBlend` Feature 使用。

## 核心类型

| 类型 | 文件 | 用途 |
|---|---|---|
| `ParticleToSpriteSheetWindow` | `Editor/ParticleToSpriteSheetWindow.cs` | EditorWindow 主体 |
| `ParticleCapturer` | `Editor/ParticleCapturer.cs` | 帧捕获循环 |
| `BoundsCalculator` | `Editor/BoundsCalculator.cs` | 自动裁剪边界计算 |
| `SpriteSheetPacker` | `Editor/SpriteSheetPacker.cs` | 行列打包逻辑（可调用 `SDFGenerator`） |
| `FrameSequencePreview` | `Editor/FrameSequencePreview.cs` | 窗口内序列预览 |

Namespace: `UnityScience.Editor.ParticleToSpriteSheet`（历史遗留，未改）。

## 依赖

仅依赖 `UnityScience.SDFGenerator.Editor`（可选 SDF 烘焙）。这是合法的编辑器工具间依赖，已在 asmdef 中显式声明。

## 测试

`Tests/UnityScience.ParticleToSpriteSheet.Tests.asmdef` 已就位，测试代码待补。
