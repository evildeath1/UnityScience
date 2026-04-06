# CLAUDE.md

本文件为 Claude Code (claude.ai/code) 在此仓库中工作时提供指引。

## 项目概述

UnityScience 是基于 Unity 2022.3.10f1 LTS (URP 14.0.8) 的高性能实体模拟框架。使用 ECS 风格的 Structure-of-Arrays 数据布局、空间分区和 GPU Instancing，管理 10,000+ 实体。同时包含 GPU Spine 动画管线，将骨骼动画烘焙为纹理供 Shader 驱动蒙皮。

## 代码约定

- **中文注释**：所有代码注释、`[Header]`、`[Tooltip]`、`Debug.Log` 均使用中文，新代码也应遵循。
- **碰撞体类型编码**：`0` = Circle（半径存于 `ColliderSizes.x`），`1` = AABB（半尺寸存于 `ColliderSizes`）。
- **图层约定**：`0`=玩家, `1`=敌人, `2`=玩家子弹, `3`=敌人子弹（最多 8 层，由 `LayerMasks` byte 数组索引）。
- **实体数据访问**：直接 SoA 数组下标访问 — `em.Positions[idx]`、`em.Velocities[idx]` 等。`Spawn()` 返回索引，池耗尽返回 `-1`。
- **系统初始化方式**：纯 C# 系统（EntityManager、MovementSystem、CollisionSystem、SpriteInstanceManager）在 `GameManager.Awake()` 中创建；MonoBehaviour 系统（Light2DManager、GPUSpineAnimator、SDFFrameAnimator）通过 Inspector 挂载。

## 编译验证

修改或新增 C# 代码后，必须运行 MSBuild 验证编译通过，再视为任务完成：

```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```

预期输出：`0 个错误`。若出现 `error CS` 行，先修复再继续。

## 运行测试

```bash
# 运行全部 EditMode 测试
unity -runTests -testPlatform EditMode -projectPath . -testResults results.xml

# 运行单个测试套件
unity -runTests -testPlatform EditMode -projectPath . -testFilter EntityManagerTests

# 运行单个测试
unity -runTests -testPlatform EditMode -projectPath . -testFilter "Tick_LoopingClip_Wraps"
```

测试位于 `Assets/UnityScience/Tests/EditMode/`（程序集：EditModeTests，仅编辑器）。
12 个测试套件，60+ 个测试：EntityManager、UniformGrid、CollisionSystem、MovementSystem、GPUAnimationData、GPUSpineAnimator、SDFGenerator、SDFFrameData、SDFFrameAnimator、Light2DData、Shadow2DSystem、Shadow2DAdapter。
测试使用 NUnit，直接实例化系统/ScriptableObject（大部分无需 MonoBehaviour；GPUSpineAnimator 测试通过 `AddComponent` 挂载到临时 GameObject）。

## 架构

### 更新管线（每帧，顺序执行）

```
GameManager.Update()
  1. MovementSystem.Update(dt)       — position += velocity * dt
  2. CollisionSystem.Update(frame)   — 宽相位网格 -> 窄相位 -> 碰撞事件
  3. SpriteInstanceManager.Render()  — GPU Instancing 批量渲染
  4. Light2DManager.UpdateAndRender() — 可选 2D 光影

Light2DManager.UpdateAndRender()
  1. Shadow2DAdapter.Sync()          — 将 ECS 实体转换为遮挡边
  2. Shadow2DSystem.Update()         — 生成阴影几何体
  3. Light2DRenderer.Render()        — 光照 RT 累积 + 合成

GPUSpineAnimator.Update()  — 每对象独立运行，通过 MaterialPropertyBlock 驱动 Shader
```

### 核心数据 (Assets/UnityScience/Core/)

- **EntityManager** — SoA 存储全部实体数据（位置、速度、旋转、缩放、碰撞体、图层、精灵、颜色、存活标记、标签）。对象池 + 空闲栈实现 O(1) 生成/回收，预分配至 `EntityConfig.maxEntityCount`（默认 20,000）。
- **EntityConfig / RenderConfig / CollisionConfig / Light2DConfig** — ScriptableObject 存储所有可调参数，无硬编码常量。
- **GPUAnimationData** — ScriptableObject 存储烘焙动画片段信息、骨骼名称、Setup Pose 矩阵。由 Spine GPU Animation Baker 创建。
- **SDFFrameData** — ScriptableObject 存储帧动画元数据（帧数、FPS、逐帧 UV、SDF 最大距离）。由 ParticleToSpriteSheet 导出或手动创建。

### 系统 (Assets/UnityScience/Systems/)

- **MovementSystem** — 简单欧拉积分，跳过已死亡实体。
- **CollisionSystem** — 宽相位使用 UniformGrid，窄相位支持 Circle-Circle、AABB-AABB、Circle-AABB。碰撞事件（Enter/Stay/Exit）通过开放寻址哈希表（key = 排序后的实体对）实现。支持逐图层对时间切片（频率节流）和 8x8 图层碰撞矩阵。
- **UniformGrid** — 固定大小的网格空间分区。网格大小须 >= 2 倍最大碰撞体半径。超范围实体被钳制到世界边界。
- **SpriteInstanceManager** — 每次 `Graphics.DrawMeshInstanced()` 调用最多批处理 1023 个实体，通过 MaterialPropertyBlock 传递 UV/颜色数据。
- **GPUSpineAnimator** — 逐实例 MonoBehaviour，驱动 GPU 蒙皮 Spine 动画。支持 `Play()` 和 `CrossFade()` 混合。通过 MaterialPropertyBlock 传递 `_AnimParams`/`_BlendParams`/`_BlendWeight` 给 Shader。CPU 端 `GetBoneMatrix()` 读取动画纹理用于骨骼挂载。
- **GPUBoneAttachment** — 将 Transform 挂载到 GPUSpineAnimator 的指定骨骼上，支持局部偏移。
- **SDFFrameAnimator** — 逐实例 MonoBehaviour，驱动 SDF 帧混合动画。支持 `Play()`、`Stop()`、`Pause()`、`SetNormalizedTime()`。通过 MaterialPropertyBlock 传递帧 UV 和插值数据给 Shader。
- **Light2DManager** — 2D 点光源 + 阴影系统的入口 MonoBehaviour。提供添加/移除光源和遮挡物（边、矩形）的公开 API。可通过 `AttachToEntitySystem()` 与 ECS 关联。
- **Light2DData** — 光源和遮挡物的 SoA 数组，空闲栈 ID 管理。
- **Shadow2DSystem** — CPU 阴影几何体生成。对每个光源做遮挡边背面测试、拉伸阴影梯形、可选半影三角形实现软阴影。预分配零 GC 缓冲区。
- **Shadow2DAdapter** — 读取 EntityManager 的 SoA 数组（ShadowCasterFlags、ColliderTypes、ColliderSizes），转换为 OccluderEdge 列表，与静态边合并。
- **Light2DRenderer** — 管理光照 RenderTexture。每个光源：叠加光照四边形 + 反减阴影网格。可选 Kawase 模糊。最终乘法合成到场景。

### Shader (Assets/UnityScience/Shaders/)

- **SpriteInstancing.shader** — 实体系统的精灵图集 GPU Instancing。
- **SpineGPUSkinning.shader** — URP 透明 Shader，在顶点阶段采样 `_AnimTex` 骨骼纹理，支持动画混合。
- **SDFFrameBlend** — 模块化 HLSL Shader 库（`Assets/UnityScience/Shaders/SDFFrameBlend/`），用于 SDF 帧插值。`SDFFrameBlendInput.hlsl` 声明逐实例属性，`SDFFrameBlend.hlsl` 提供可复用混合函数，`SDFFrameBlend.shader` 是完整的 URP 参考实现，可被任意自定义 Shader 包含。
- **Light2D** — 模块化 Shader 库（`Assets/UnityScience/Shaders/Light2D/`），用于 2D 光照。`Light2DInput.hlsl`（共享衰减）、`Light2D.shader`（叠加光照）、`Light2DShadow.shader`（反减阴影）、`Light2DComposite.shader`（乘法合成）、`Light2DBlur.shader`（Kawase 模糊）。全部兼容 WebGL，无需 Compute/MRT。

### 编辑器工具 (Assets/UnityScience/Editor/)

- **ParticleToSpriteSheet** — EditorWindow（`Tools > UnityScience > Particle To Sprite Sheet`），捕获粒子系统帧为精灵图集或单独 PNG，支持实时预览。独立 asmdef：`ParticleToSpriteSheet`。
- **SpineGPUAnimationBaker** — EditorWindow（`Tools > UnityScience > Spine GPU Animation Baker`），将 Spine 骨骼动画烘焙为骨骼纹理 + 网格 + GPUAnimationData + 材质。依赖 `spine-unity`。编译入 Assembly-CSharp-Editor（无独立 asmdef，需访问 Assembly-CSharp 中的 GPUAnimationData）。
- **SDFGenerator** — 静态工具类（`Assets/UnityScience/Editor/SDFGenerator/`），使用 8SSEDT 算法生成亚像素精度 SDF 纹理。可处理单张图片或打包多帧为 SDF 精灵图集。独立 asmdef：`SDFGenerator`。

### 关键设计决策

- **SoA 而非 AoS**：实体数据按字段存储在并行数组中，而非逐实体结构体，以获得缓存友好的系统迭代。
- **运行时零分配**：所有数组在初始化时预分配。空闲栈避免 GC 压力。
- **碰撞对缓存**：开放寻址哈希表（`ulong key = 排序后的实体对`）跟踪前帧与当前帧，用于生成 Enter/Stay/Exit 事件。
- **时间切片**：`CollisionConfig` 定义逐图层对检测间隔（如粒子-粒子每 3 帧检测一次）以降低开销。
- **无主程序集定义**：游戏代码编译进默认 Assembly-CSharp。仅测试和编辑器工具有 `.asmdef` 文件（EditModeTests、ParticleToSpriteSheet、SDFGenerator — 均为仅编辑器）。
- **骨骼纹理编码**：每根骨骼每帧占 2 像素（2D 仿射矩阵存为 RGBA）。动画纹理宽度 = boneCount * 2，高度 = 所有片段的总帧数。
- **CPU 骨骼读取**：`GPUSpineAnimator.GetBoneMatrix()` 在 CPU 端读取 `_AnimTex` 用于运行时骨骼挂载 — 纹理必须标记为可读。

### 程序集定义

运行时游戏代码（Core/、Systems/、GameManager、DemoSpawner）**无 asmdef** — 编译进默认 Assembly-CSharp。仅编辑器工具和测试有独立程序集：

| 程序集 | 路径 | 依赖 |
|--------|------|------|
| `SDFGenerator` | `Editor/SDFGenerator/` | — |
| `ParticleToSpriteSheet` | `Editor/ParticleToSpriteSheet/` | `SDFGenerator` |
| `spine-unity` | `Assets/Spine/Runtime/` | — |
| `spine-unity-editor` | `Assets/Spine/Editor/` | `spine-unity` |
| `EditModeTests` | `Tests/EditMode/` | （仅编辑器） |

### 文档

- `docs/light2d-usage.md` — Light2D 阴影系统使用手册（独立模式和 ECS 集成模式）
- `Assets/UnityScience/Editor/ParticleToSpriteSheet/README.md` — 粒子捕获工具手册
- `Assets/UnityScience/Editor/SpineGPUAnimation/README.md` — Spine GPU 动画烘焙工具手册
