# Particle To Sprite Sheet - 使用手册

## 简介

将包含多个 ParticleSystem 的预制件（Prefab）捕获为序列帧图片，支持逐帧 PNG 和 Sprite Sheet 两种导出格式。基于离屏 RenderTexture 捕获，输出透明背景 PNG。

## 环境要求

- Unity 2022 LTS
- Universal Render Pipeline (URP) 14.0.8

## 打开工具

Unity 菜单栏：**Tools > UnityScience > Particle To Sprite Sheet**

## 界面说明

窗口从上到下分为三个区域：

### 1. 设置区

| 参数 | 说明 | 默认值 |
|------|------|--------|
| **Particle Prefab** | 拖入粒子预制件（需包含 ParticleSystem 组件） | 无 |
| **Frame Rate (fps)** | 捕获帧率，范围 1-120 | 30 |
| **Scale** | 缩放比例，基于粒子原始包围盒计算的基准分辨率进行缩放 | 1x |
| **Output Resolution** | 只读，显示最终输出分辨率（= 基准分辨率 x Scale） | 自动计算 |
| **Export Format** | 导出格式：Individual PNGs / Sprite Sheet / Both | Both |
| **Sheet Columns** | Sprite Sheet 列数，0 表示自动（趋近正方形排列） | 0 (auto) |
| **Export Directory** | 导出目录，点击 Browse 可浏览选择 | Assets/Export/SpriteSheets |

### 2. 预览区

预览区分为左右两个面板：

- **左侧 - Real-time Preview（实时预览）**
  - 拖入 Prefab 后自动显示粒子效果的实时渲染
  - 棋盘格背景表示透明区域
  - 控制按钮：播放(▶) / 暂停(||) / 重置(Reset)
  - 时间进度条：可拖动跳转到任意帧

- **右侧 - Frame Playback（序列帧回放）**
  - 导出前显示"Not exported yet"
  - 导出后自动加载导出的帧图片并循环播放
  - 帧索引滑块可手动拖动查看单帧
  - 显示当前帧号 / 总帧数

两个面板独立控制，可以直接对比实时渲染与导出结果是否一致。

### 3. 导出按钮

点击 **Export** 开始导出，导出过程中会显示进度条。

## 使用流程

1. 打开工具窗口（Tools > UnityScience > Particle To Sprite Sheet）
2. 将包含 ParticleSystem 的 Prefab 拖入 **Particle Prefab** 槽位
3. 工具自动计算粒子的最大包围盒和基准分辨率
4. 调整参数：
   - 调节 **Scale** 滑条控制输出清晰度（1x = 短边 256px）
   - 设置 **Frame Rate** 控制帧率
   - 选择 **Export Format** 导出格式
5. 在左侧实时预览面板查看粒子效果，确认满意
6. 设置 **Export Directory** 导出路径
7. 点击 **Export** 导出

## 导出文件

导出文件存放在 `{Export Directory}/{Prefab名称}/` 目录下：

### 逐帧 PNG 模式

```
FireEffect/
  FireEffect_frame_000.png
  FireEffect_frame_001.png
  FireEffect_frame_002.png
  ...
```

### Sprite Sheet 模式

```
FireEffect/
  FireEffect_sheet.png      <- 合并的精灵表
  FireEffect_sheet.json     <- 元数据
```

JSON 元数据格式：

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

### Both 模式

同时导出逐帧 PNG 和 Sprite Sheet。

## 自动尺寸说明

工具会自动遍历粒子效果的整个生命周期，计算所有帧中所有粒子的最大包围盒，确保：

- 粒子效果在任意时刻都不会被裁切
- 保持粒子的原始宽高比
- 短边基准为 256px，通过 Scale 滑条可调整（0.25x ~ 4x）

例如：粒子包围盒宽高比为 16:9，Scale = 1x 时输出分辨率为 456x256；Scale = 2x 时为 912x512。

## 注意事项

- Prefab 中需要包含至少一个 ParticleSystem 组件
- 工具使用固定随机种子（42），保证每次捕获结果一致
- 导出完成后会自动调用 AssetDatabase.Refresh() 刷新资源
- 当 ParticleSystem 使用曲线（Curve）模式的 Start Lifetime 时，生命周期计算可能不够精确，建议使用 Constant 或 Random Between Two Constants 模式
- 导出路径在 Assets 目录外时，文件不会出现在 Unity Project 窗口中

## 文件结构

```
Assets/UnityScience/Editor/ParticleToSpriteSheet/
  ParticleToSpriteSheet.asmdef     Editor-only 程序集定义
  BoundsCalculator.cs              自动尺寸计算
  ParticleCapturer.cs              离屏捕获核心逻辑
  SpriteSheetPacker.cs             导出（PNG / Sprite Sheet / JSON）
  FrameSequencePreview.cs          序列帧回放
  ParticleToSpriteSheetWindow.cs   EditorWindow 主界面
  README.md                        本手册
```
