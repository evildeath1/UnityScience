# FogOfWar

SLG 大地图迷雾：流动云层覆盖未解锁区域，点击解锁后触发溶解动画揭开地图；右键格子做选中闪烁。完整复现 B 站作者 MarxZYWang《[SLG] 大地图迷雾实现思路》（cv29469224）。

## 程序集

- Runtime: `UnityScience.FogOfWar`（references: 空）
- Editor:  `UnityScience.FogOfWar.Editor`
- Tests:   `UnityScience.FogOfWar.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `FogOfWarManager` | `Runtime/Core/` | 唯一对外门面：Unlock / IsUnlocked / Select / WorldToCell |
| `FogOfWarConfig`  | `Runtime/Configs/` | SO 配置：网格、云层、边缘、投影、选中、溶解全部参数 |
| `FogGrid`         | `Runtime/Core/`（internal）| CPU 端 `Color32[]` + GPU 端 RGBA32 Texture2D，dirty 才上传 |
| `DissolveTimer`   | `Runtime/Core/`（internal）| 零分配的多 cell 并行溶解计时器（SmoothStep 缓动） |
| `GridPicker`      | `Runtime/Systems/` | 鼠标射线 + XY 平面相交 → 转格子 → 转发 Unlock/Select |
| `FogOfWar.shader` | `Runtime/Shaders/` | URP Transparent 双 Pass：FogShadow + FogMain |

## 设计要点（与文章思路对应）

1. **双向流动云**：同一张 `_CloudTex` 采两次，`_CloudTiling.xy` / `_CloudSpeed.xy` 作为 A 层，`.zw` 作为 B 层（速度取反）。
2. **一张 RGBA Mask 分工**：R = 已解锁数据（点击瞬间立即写 1），G = 选中标记，B = 溶解进度（0→1 缓动）。
3. **边缘软化**：`smoothstep(0.5±edgeSoftness, maskR)` 在 mask 的二值边界上做平滑；同时用云贴图去色 `dot(cloud.rgb, 0.333)` 当噪声扰动 maskUV，加 `edgeOffsetXY` 修正整体偏移。
4. **投影 Pass 在主 Pass 前**：先画一张半透明黑色（按 `_ShadowOffset` 错位采样 mask 的 R）；主 Pass 的云体随后覆盖，视觉上阴影在云下方。
5. **选中闪烁**：`mask.G * (sin(_Time.y * _SelectBlinkSpeed) * 0.5 + 0.5)` 叠 `_SelectTint`。
6. **溶解**：`step(_DissolveTex, mask.B)` 取 cutoff，与 visibility 取 max。
7. **数据/动画解耦**：`FogOfWarManager.Unlock` 立即 `R=255` 并 `DissolveTimer.Start(idx)`；即便玩家中断进程，再进入时 R=1 不需要回放动画也能正确显示已解锁。
8. **两种格子锚点**：`FogOfWarConfig.GridAnchor.Floor`（左下对齐）/ `Round`（中心对齐）由 `FogOfWarManager.WorldToCell` 支持。

## 快速上手

1. 菜单 `Tools/UnityScience/Fog Texture Generator` 生成两张贴图 + 默认 `FogOfWarConfig.asset`。
2. 菜单 `Tools/UnityScience/Scene Builder/5 - FogOfWar SLG 迷雾` 一键建场景。
3. 进入 Play：左键解锁、右键选中。

手动接入：

```csharp
var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
quad.transform.localScale = new Vector3(128, 128, 1); // gridSize * cellSize
var mr  = quad.GetComponent<MeshRenderer>();
mr.sharedMaterial = new Material(Shader.Find("UnityScience/FogOfWar"));

var mgr = quad.AddComponent<FogOfWarManager>();
mgr.config = myFogOfWarConfig;
mgr.fogRenderer = mr;

var picker = quad.AddComponent<GridPicker>();
picker.targetCamera = Camera.main;
picker.fog = mgr;
```

## 调试

- `FogOfWarManager.MaskTexture` 返回内部 Texture2D，可挂到调试 UI 检查 RGB 通道。
- `FogOfWarManager.PushAllShaderParams()` 在运行时改 Config 字段后手动调用刷新。
- 如果云不流动 / 颜色错乱：确认 Cloud / Dissolve 的 TextureImporter `wrapMode=Repeat`。
- 如果材质洋红色：确认 Shader `UnityScience/FogOfWar` 已被 Unity 导入；URP 渲染设置无需任何 RendererFeature。

## 性能

- 128×128 RGBA32 mask ≈ 64KB；只在 R/G/B 真正改变时才标 dirty 触发 SetPixels32 + Apply。
- `DissolveTimer` 内部空闲栈复用，每帧 Tick 零 GC。
- Shader 单 Quad 两 Pass，无 Compute / 无 MRT，WebGL 兼容。
