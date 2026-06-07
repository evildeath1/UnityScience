# Afterimage 残影渐消

通用精灵残影组件：挂在任意带 `SpriteRenderer` 的物体上，移动时自动在身后留下逐渐淡出的"幽灵"拷贝（动漫冲刺 / 速度残留观感）。管线无关（URP / 内置皆可）、运行时零分配、WebGL 兼容。

## 快速使用

1. 给一个带 `SpriteRenderer` 的物体添加 `AfterimageEmitter` 组件。
2. 运行，移动该物体即可看到残影自动喷发并淡出。
3. 冲刺 / 技能瞬间想强制喷发：在代码里调 `emitter.EmitBurst()`。

```csharp
var emitter = player.AddComponent<AfterimageEmitter>();
emitter.lifetime = 0.4f;
emitter.tintColor = new Color(0.6f, 0.9f, 1f);
emitter.tintStrength = 0.7f;
emitter.blendMode = AfterimageBlendMode.Additive;

// 闪避瞬间手动喷一串：连续几帧调用，或单帧多次
emitter.EmitBurst();
```

## 组件与职责

| 类型 | 职责 |
|---|---|
| `AfterimageEmitter` | 挂物体上：判定喷发时机（按距离/速度自动，或 `EmitBurst` 手动），采集源 SpriteRenderer 快照 |
| `AfterimagePool` | 懒加载单例：预分配幽灵 SpriteRenderer + 空闲栈 + Alpha/Additive 两共享材质，每帧按淡出曲线写 `color.a`，到期回池。首次喷发时自动创建，无需手动布场 |
| `GhostSnapshot` | 值类型外观快照 + `AfterimageBlendMode` 枚举 |
| `AfterimageUtil` | 纯逻辑：`ShouldEmit` / `FadedAlpha`（可单测） |
| `Afterimage.shader` | CG unlit 透明 sprite shader：`_TintColor` / `_TintStrength` + 可切 Blend |

## 配置项（`AfterimageEmitter`）

| 字段 | 含义 | 默认 |
|---|---|---|
| `source` | 源 SpriteRenderer（空则自动抓同物体） | 自动 |
| `emitDistance` | 每移动多少世界单位喷一个残影 | 0.25 |
| `minSpeed` | 低于此速度（单位/秒）不自动喷 | 0.5 |
| `maxStepDistance` | 单帧移动超此值视为瞬移，跳过喷发 | 5 |
| `lifetime` | 单个残影存活秒数 | 0.5 |
| `startAlpha` | 残影起始透明度 | 0.6 |
| `fadeCurve` | 透明度随归一化寿命的曲线 | 线性 1→0 |
| `tintColor` | 染色色 | 青白 (0.6,0.9,1,1) |
| `tintStrength` | 染色强度 0=原色 / 1=纯染色 | 0.5 |
| `blendMode` | Alpha / Additive | Alpha |
| `sortingOrderOffset` | 排序序相对源的偏移（负=身后） | -1 |

池容量由 `AfterimagePool.DefaultCapacity`（默认 256）决定，池满回收最老活跃幽灵。

## 演示

`Tools > UnityScience > Scene Builder > 11 - Afterimage 残影渐消` 一键生成演示场景：黄色方块自动巡逻，OnGUI 滑条实时调参，可切 Alpha/Additive，按钮手动冲刺。

## 构建说明（重要）

残影材质在运行时经 `Shader.Find("UnityScience/Afterimage")` 创建，没有任何材质资产/场景显式引用该 shader。**打 player / WebGL 包时 Unity 可能把它剥离**，导致染色与 Additive 在构建里失效（淡出仍正常，会退回 `Sprites/Default`）。

要在构建中保留完整效果，二选一：
- 把 `UnityScience/Afterimage` 加入 `Project Settings > Graphics > Always Included Shaders`；或
- 在某个进入构建的场景里放一个引用该 shader 的材质。

编辑器 / PlayMode 不受影响。

## 设计要点

- alpha 走 `SpriteRenderer.color.a`（经 `UnitySprites.cginc` 的 `SpriteVert`，无论顶点色还是 `_RendererColor` 路径都正确生效），tint 走 `MaterialPropertyBlock`，混合模式走两个共享材质 → 每帧零分配、材质实例数恒为 2。
- shader 复用 Unity 自带精灵顶点路径，正确支持源的 `flipX` / `flipY` 与 PixelSnap。
- 只支持 `SpriteRenderer` 源（不含 Mesh / SDFFrameBlend / Spine）。
- 纯逻辑抽到 `AfterimageUtil` 以可单测。
