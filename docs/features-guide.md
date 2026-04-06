# UnityScience 功能使用指南

本文档介绍项目中每个功能系统的使用方式。所有测试场景可通过菜单 **Tools > UnityScience > Scene Builder** 一键生成。

---

## 1. 实体系统（Entity + Collision + Render）

万物基础。管理大量实体的运动、碰撞检测和 GPU Instancing 批量渲染。

### 场景搭建

菜单：`Tools > UnityScience > Scene Builder > 1 - 实体系统`

该操作会自动创建：
- **ScriptableObject 配置资产**（`Assets/UnityScience/Configs/` 下）
  - `EntityConfig` — 实体池容量、最大碰撞事件数
  - `CollisionConfig` — 网格大小、碰撞层矩阵、时间分片
  - `RenderConfig` — 精灵图集、Instancing 材质
- **场景对象**
  - `Main Camera`（正交，size=50）
  - `GameManager`（挂载 GameManager + DemoSpawner）

### 手动搭建

1. 创建配置资产：`Assets > Create > UnityScience > EntityConfig / CollisionConfig / RenderConfig`
2. 创建精灵图集纹理，设置 `RenderConfig.spriteAtlas`
3. 创建使用 `UnityScience/SpriteInstancing` shader 的材质，赋给 `RenderConfig.instanceMaterial`
4. 设置 `RenderConfig.spriteUVs` 数组（每个精灵的 UV 偏移和缩放）
5. 设置 `CollisionConfig.layerMatrix` 决定哪些层之间检测碰撞
6. 场景中创建 GameObject，挂载 `GameManager`，赋入三个配置资产
7. 运行时通过代码生成实体：

```csharp
var em = gameManager.EntityManager;
int idx = em.Spawn();                       // 返回实体索引，-1 = 池满
em.Positions[idx] = new Vector2(0, 0);      // 设置位置
em.Velocities[idx] = new Vector2(1, 0);     // 设置速度
em.ColliderTypes[idx] = 0;                  // 0=Circle, 1=AABB
em.ColliderSizes[idx] = new Vector2(0.3f, 0); // Circle 半径
em.LayerMasks[idx] = 1;                     // 碰撞层
em.Colors[idx] = new Color32(255, 100, 50, 255);
em.SpriteIds[idx] = 0;                      // 图集中的精灵索引
```

### 碰撞事件

```csharp
var events = gameManager.CollisionSystem.GetEvents(out int count);
for (int i = 0; i < count; i++)
{
    var e = events[i];
    // e.entityA, e.entityB — 碰撞实体索引
    // e.type — CollisionEventType.Enter / Stay / Exit
}
```

---

## 2. Light2D 光影系统

基于 CPU 的 2D 点光源 + 阴影系统，支持软阴影和 Kawase 模糊。

### 场景搭建

菜单：`Tools > UnityScience > Scene Builder > 2 - Light2D 光影系统`

该操作会自动创建实体系统 + Light2D 系统 + 演示控制器。运行后可看到：
- 多个彩色光源绕原点旋转
- 随机分布的矩形遮挡物投射阴影
- 实体自动作为阴影投射体

### 手动搭建

1. 创建配置：`Assets > Create > UnityScience > Light2DConfig`
2. 场景中创建 GameObject，挂载 `Light2DManager`，赋入 Light2DConfig
3. 材质会从 Shader 自动创建，也可手动指定
4. 在 `GameManager` Inspector 中将 `Light2DManager` 字段赋值

### 代码 API

```csharp
var lm = gameManager.Light2DManager;

// 添加光源（返回 lightId）
int id = lm.AddLight(
    pos: new Vector2(10, 5),    // 位置
    color: Color.cyan,           // 颜色
    radius: 20f,                 // 照射半径
    intensity: 1.5f,             // 强度
    falloff: 2f,                 // 衰减指数
    softness: 0.5f               // 阴影柔和度
);

// 动态更新
lm.SetLightPosition(id, newPos);
lm.SetLightColor(id, Color.red);
lm.SetLightEnabled(id, false);

// 添加遮挡物
lm.AddOccluderRect(center, size);       // 矩形遮挡物
lm.AddOccluderEdge(start, end);         // 单边遮挡物

// 移除
lm.RemoveLight(id);
lm.RemoveOccluder(occluderId);

// 与实体系统关联（实体自动成为阴影投射体）
lm.AttachToEntitySystem(gameManager.EntityManager);
```

### 配置说明

| 字段 | 默认值 | 说明 |
|------|--------|------|
| `ambientColor` | (0.1, 0.1, 0.15) | 无光照区域的基底颜色 |
| `maxLights` | 32 | 最大光源数量 |
| `maxOccluders` | 256 | 最大遮挡物数量（不含 ECS 实体）|
| `shadowLength` | 50 | 阴影投射最大距离 |
| `downscale` | Full | Light RT 降采样：Full / Half / Quarter |
| `blurQuality` | None | 软阴影模糊：None / Low / Medium |
| `blurOffset` | 1.5 | Kawase blur 偏移量 |

---

## 3. GPU Spine 动画

将 Spine 骨骼动画烘焙为纹理，由 Shader 在顶点阶段完成蒙皮，实现高性能骨骼动画。

### 前置条件

- 项目中已导入 Spine Runtime（`Assets/Spine/`）
- 有 `.json` + `.atlas` + `.png` 格式的 Spine 骨骼数据（`Spine Examples/Spine Skeletons/` 中有示例）

### 使用流程

#### 第一步：烘焙动画资产

1. 菜单 `Tools > UnityScience > Spine GPU Animation Baker`
2. **Skeleton Data Asset**：拖入 `*_SkeletonData.asset`（如 `spineboy-pro_SkeletonData`）
3. **Sample FPS**：采样帧率（默认 30，越高越平滑，纹理越大）
4. 勾选要烘焙的动画片段
5. **Output Path**：输出目录
6. 点击 **Bake**

烘焙产出 4 个文件：
- `*_AnimTex.asset` — 骨骼动画纹理（每骨骼每帧 2 像素）
- `*_Mesh.asset` — 烘焙后的静态网格
- `*_AnimData.asset` — 动画元数据（GPUAnimationData）
- `*_Mat.mat` — 使用 SpineGPUSkinning shader 的材质

#### 第二步：搭建场景

菜单 `Tools > UnityScience > Scene Builder > 3 - GPU Spine 动画` 可生成空架子。

手动搭建：
1. 创建 GameObject，添加 `MeshFilter` + `MeshRenderer`
2. `MeshFilter.mesh` = 烘焙的 `*_Mesh.asset`
3. `MeshRenderer.material` = 烘焙的 `*_Mat.mat`
4. 添加 `GPUSpineAnimator` 组件，`animData` = 烘焙的 `*_AnimData.asset`

#### 第三步：控制动画

```csharp
var animator = GetComponent<GPUSpineAnimator>();

// 播放动画
animator.Play("walk", loop: true);

// 交叉混合切换
animator.CrossFade("run", fadeDuration: 0.2f);

// 读取状态
string current = animator.CurrentClipName;
float progress = animator.NormalizedTime;  // 0~1
```

#### 骨骼挂载

将武器、特效等挂到骨骼上：

1. 创建子 GameObject，添加 `GPUBoneAttachment` 组件
2. `animator` = 目标 GPUSpineAnimator
3. `boneName` = 骨骼名（见 GPUAnimationData.boneNames）
4. `localOffset` = 相对骨骼的偏移

---

## 4. SDF 帧动画

将粒子特效等捕获为精灵图集，使用 SDF（Signed Distance Field）实现帧间平滑插值。

### 使用流程

#### 第一步：捕获粒子帧

1. 创建粒子特效 Prefab
2. 菜单 `Tools > UnityScience > Particle To Sprite Sheet`
3. **Particle Prefab**：拖入粒子 Prefab
4. **Frame Rate**：捕获帧率
5. **Scale**：输出缩放
6. **Export Format**：
   - `IndividualPNGs` — 逐帧 PNG
   - `SpriteSheet` — 合并为精灵图集
   - `Both` — 两者都导出
7. 勾选 **Generate SDF** 并设置 SDF Max Distance
8. 左侧实时预览，确认效果后点击 **Export**

导出产出：
- `*_sheet.png` — 颜色精灵图集
- `*_sdf.png` — SDF 精灵图集
- `*_sheet.json` — 元数据（帧数、列数、尺寸、FPS）

#### 第二步：创建 SDFFrameData

1. `Assets > Create > UnityScience > SDFFrameData`
2. 根据导出的 JSON 填入：
   - `frameCount` — 总帧数
   - `fps` — 播放帧率
   - `sdfMaxDistance` — 与导出时一致
   - `frameUVs` — 每帧的 UV 偏移和缩放（根据 columns/rows 计算）

每帧 UV 计算公式：
```
scaleU = 1.0 / columns
scaleV = 1.0 / rows
帧 i: offsetU = (i % columns) * scaleU
       offsetV = (rows - 1 - i / columns) * scaleV
frameUVs[i] = (offsetU, offsetV, scaleU, scaleV)
```

#### 第三步：搭建场景

菜单 `Tools > UnityScience > Scene Builder > 4 - SDF 帧动画` 可生成空架子。

手动搭建：
1. 创建材质，使用 `UnityScience/SDFFrameBlend` shader
2. 将 SDF 纹理赋给材质的 `_MainTex`
3. 创建 GameObject，添加 `MeshFilter`（Quad 网格）+ `MeshRenderer`（上述材质）
4. 添加 `SDFFrameAnimator` 组件，`data` = SDFFrameData 资产

#### 第四步：控制动画

```csharp
var animator = GetComponent<SDFFrameAnimator>();

animator.Play();                        // 从头播放
animator.Pause();                       // 暂停
animator.Stop();                        // 停止并归零
animator.SetNormalizedTime(0.5f);       // 跳转到 50%

bool playing = animator.IsPlaying;
float progress = animator.NormalizedTime;
```

### 批量实体 SDF 动画

SDF 帧动画也可通过实体系统批量渲染（无需逐对象 SDFFrameAnimator）：

```csharp
// 注册 SDF 数据到 SpriteInstanceManager
spriteInstanceManager.SetSDFRenderConfig(
    registry: new SDFFrameData[] { sdfData },
    sdfMaterial: sdfMaterial,
    threshold: 0.5f,
    softness: 0.02f
);

// 生成实体时启用动画
int idx = em.Spawn();
em.AnimEnabled[idx] = true;
em.AnimDataIds[idx] = 0;    // registry 中的索引
em.AnimTimes[idx] = 0f;     // 运行时自行递增
```

---

## 编辑器工具

### Particle To Sprite Sheet

菜单：`Tools > UnityScience > Particle To Sprite Sheet`

捕获 ParticleSystem 帧到精灵图集，支持：
- 实时预览（左面板）和帧回放（右面板）
- 自动计算包围盒和分辨率
- 可选 SDF 生成（基于 8SSEDT 算法）

### Spine GPU Animation Baker

菜单：`Tools > UnityScience > Spine GPU Animation Baker`

将 Spine 骨骼动画烘焙为 GPU 驱动的纹理动画，产出网格 + 动画纹理 + 元数据 + 材质。

### SDF Generator

非 UI 工具，由 `ParticleToSpriteSheet` 内部调用。也可在代码中直接使用：

```csharp
using UnityScience.Editor.SDFGenerator;

// 单张图片生成 SDF
Texture2D sdf = SDFGenerator.GenerateSDF(sourceTexture, maxDistance: 16f);

// 多帧打包为 SDF 图集
Texture2D sdfSheet = SDFGenerator.PackSDFSheet(frames, columns: 4, maxDistance: 16f);
```
