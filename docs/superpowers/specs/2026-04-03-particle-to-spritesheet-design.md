# Particle to Sprite Sheet Tool - Design Spec

## Overview

Unity Editor 工具，将包含多个 ParticleSystem 的预制件（prefab）捕获为序列帧，支持逐帧 PNG 和 Sprite Sheet 两种导出格式。基于 RenderTexture 离屏捕获方案实现。

## File Structure

所有代码位于单一文件夹：

```
Assets/UnityScience/Editor/ParticleToSpriteSheet/
├── ParticleToSpriteSheetWindow.cs   — EditorWindow 主界面
├── ParticleCapturer.cs              — 离屏捕获核心逻辑
├── SpriteSheetPacker.cs             — 逐帧 PNG / Sprite Sheet 合并导出
├── BoundsCalculator.cs              — 自动尺寸计算（最大包围盒）
├── FrameSequencePreview.cs          — 导出后序列帧回放预览
└── ParticleToSpriteSheet.asmdef     — Editor-only assembly definition
```

## EditorWindow Layout

窗口从上到下分为三个区域：

### Settings Area (Top)

| Field | Type | Default | Description |
|-------|------|---------|-------------|
| Particle Prefab | ObjectField | null | 拖入粒子预制件 |
| Frame Rate | IntField | 30 | 捕获帧率 (fps) |
| Scale | Slider | 1x (0.25x ~ 4x) | 缩放比例，基于原始包围盒比例 |
| Output Resolution | Label (readonly) | auto | 由原始比例 x 缩放倍率自动计算 |
| Export Format | EnumPopup | Both | 逐帧 PNG / Sprite Sheet / Both |
| Sheet Columns | IntField | auto | Sprite Sheet 列数，仅 Sheet 模式显示 |
| Export Directory | TextField + Browse | Assets/Export/SpriteSheets/ | 导出路径 |

### Preview Area (Middle, largest)

分为左右两栏（窗口较窄时切换为上下排列）：

- **Left: Real-time Preview** — 离屏 Camera 实时渲染粒子效果
  - 棋盘格背景表示透明区域
  - 播放/暂停/重置按钮 + 时间进度条
  - 预览分辨率跟随缩放比例设置

- **Right: Frame Sequence Playback** — 导出后的帧图片播放
  - 未导出时显示 "尚未导出" 占位
  - 导出后自动加载帧，按设定 fps 循环播放
  - 帧索引滑块可手动拖动查看单帧
  - 显示当前帧号 / 总帧数

两个预览区独立控制，可直接对比渲染与导出结果。

### Export Button + Progress Bar

- "Export" 按钮触发导出
- 导出期间显示进度条

## Capture Pipeline

### Initialization

1. 在隐藏场景中 `Instantiate` prefab
2. 所有子 ParticleSystem 设置 `useAutoRandomSeed = false`（保证可重复性）
3. 创建临时 Camera：
   - `ClearFlags = SolidColor`
   - `backgroundColor = Color(0, 0, 0, 0)`（透明）
   - `cullingMask` 仅渲染粒子所在层
   - `orthographic = true`
4. 创建 RenderTexture，格式 `ARGBFloat`

### Auto-Sizing (BoundsCalculator)

1. 用 `ParticleSystem.Simulate()` 以 `1/fps` 步长遍历全生命周期
2. 每帧通过 `ParticleSystem.GetParticles()` 获取活跃粒子
3. 结合粒子 position + size 计算世界空间包围盒
4. 合并所有子 ParticleSystem、所有帧的包围盒，取最大值
5. 加 5% padding
6. 由包围盒宽高比和基准分辨率（短边 256px）计算原始分辨率
7. 用户通过缩放滑条调整，输出分辨率 = 原始分辨率 x scale
8. Camera `orthographicSize` = 包围盒半高，宽高比 = 包围盒宽/高

### Frame-by-Frame Capture

1. 重置所有 ParticleSystem：`Clear()` + `Simulate(0)`
2. `deltaTime = 1.0f / fps`
3. 每步调用 `Simulate(deltaTime, withChildren: true, restart: false)`
4. `Camera.Render()` → `RenderTexture.active` → `Texture2D.ReadPixels()` → 存入帧列表
5. 总帧数 = `Mathf.CeilToInt((maxDuration + maxStartLifetime) * fps)`
   - `maxDuration`、`maxStartLifetime` 取所有子 ParticleSystem 的最大值

### Cleanup

- 销毁临时 Camera、RenderTexture、实例化的 prefab

## Export (SpriteSheetPacker)

### Individual PNGs

- 目录：`{ExportDir}/{PrefabName}/`
- 命名：`{PrefabName}_frame_{000}.png`
- 编码：`Texture2D.EncodeToPNG()`

### Sprite Sheet

- 列数默认：`Mathf.CeilToInt(Mathf.Sqrt(totalFrames))`（趋近正方形）
- 可手动指定列数
- 创建大 Texture2D，逐帧 `SetPixels` 到网格位置
- 导出：`{ExportDir}/{PrefabName}/{PrefabName}_sheet.png`
- 元数据：`{ExportDir}/{PrefabName}/{PrefabName}_sheet.json`
  ```json
  {
    "frameCount": 60,
    "columns": 8,
    "rows": 8,
    "frameWidth": 256,
    "frameHeight": 144,
    "fps": 30
  }
  ```

### Post-Export

- `AssetDatabase.Refresh()` 刷新
- 自动加载帧到序列帧回放预览区

## Preview System

### Real-time Preview (Left Panel)

- 拖入 prefab 后自动实例化，复用离屏 Camera + RenderTexture
- `EditorApplication.update` 驱动，每帧 `Simulate()` + `Camera.Render()`
- 棋盘格背景 + 当前帧纹理绘制
- 控制：播放/暂停、重置、时间进度条（可拖动跳转）

### Frame Playback (Right Panel)

- 导出后自动加载帧纹理
- 按设定 fps 循环播放
- 控制：播放/暂停、帧索引滑块、帧号显示

## Technical Notes

- Assembly Definition: `ParticleToSpriteSheet.asmdef`，`Editor-only`，引用 `UnityEditor`
- 不依赖项目主代码（不引用 Assembly-CSharp）
- Unity 2022 LTS + URP 14 兼容
- 透明背景：Camera clear color `(0,0,0,0)` + RenderTexture `ARGBFloat` 格式
