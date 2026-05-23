# Spine GPU Animation - 使用手册

## 简介

将 Spine 2D 骨骼动画烘焙为 GPU 动画，运行时完全脱离 Spine Runtime，通过纹理采样 + Shader 蒙皮实现动画播放。支持大规模 GPU Instancing、动画融合（CrossFade）和骨骼挂载。

## 环境要求

- Unity 2022 LTS
- Universal Render Pipeline (URP) 14.0.8
- Spine Runtime 3.7 for Unity（仅烘焙时需要）

## 系统架构

```
Editor 烘焙                          Runtime 播放
┌──────────────────┐           ┌─────────────────────┐
│ SkeletonDataAsset│           │ GPUSpineAnimator     │
│       ↓          │    导出   │   ├ Play / CrossFade │
│ SpineBoneTexture │ ───────→  │   ├ MaterialProperty │
│ Baker + MeshBaker│           │   └ GetBoneMatrix    │
│       ↓          │           │         ↓            │
│ AnimTex + Mesh   │           │ GPUBoneAttachment    │
│ + AnimData + Mat │           │   └ 武器挂载         │
└──────────────────┘           └─────────────────────┘
```

## 烘焙工具

### 打开工具

Unity 菜单栏：**Tools > UnityScience > Spine GPU Animation Baker**

### 界面说明

| 参数 | 说明 | 默认值 |
|------|------|--------|
| **Skeleton Data Asset** | 拖入 Spine 的 SkeletonDataAsset | 无 |
| **Sample FPS** | 烘焙采样帧率，范围 1-120 | 30 |
| **Output Path** | 导出目录，点击 Browse 可浏览选择 | Assets/BakedAnimations |

拖入 SkeletonDataAsset 后，工具自动列出所有动画，可通过复选框选择要烘焙的动画。

### 使用流程

1. 导入 Spine Runtime 3.7 for Unity
2. 打开工具窗口（Tools > UnityScience > Spine GPU Animation Baker）
3. 将 SkeletonDataAsset 拖入槽位
4. 勾选需要烘焙的动画（默认全选）
5. 设置采样帧率和导出路径
6. 点击 **Bake** 开始烘焙

### 导出产物

烘焙完成后在 `{Output Path}/{资产名}/` 下生成 4 个文件：

```
SpineBoy/
  SpineBoy_AnimTex.asset     骨骼动画纹理 (RGBAHalf)
  SpineBoy_Mesh.asset        烘焙后的静态 Mesh
  SpineBoy_AnimData.asset    动画元数据 (ScriptableObject)
  SpineBoy_Mat.mat           预配置材质 (引用了 AnimTex)
```

## 运行时使用

### 基础设置

1. 创建 GameObject，添加 `MeshFilter` + `MeshRenderer`（`GPUSpineAnimator` 会自动要求）
2. 将烘焙的 Mesh 拖入 MeshFilter
3. 将烘焙的 Material 拖入 MeshRenderer（需手动设置 Spine Atlas 贴图到 `_MainTex`）
4. 添加 `GPUSpineAnimator` 组件
5. 将 AnimData 拖入 `animData` 字段

### 播放动画

```csharp
var animator = GetComponent<GPUSpineAnimator>();

// 直接播放（循环）
animator.Play("idle");

// 播放一次（不循环）
animator.Play("attack", false);

// 平滑过渡到另一个动画（0.2 秒融合）
animator.CrossFade("walk", 0.2f);
```

### 骨骼挂载（武器/装备）

1. 创建子物体（如武器 Sprite）
2. 添加 `GPUBoneAttachment` 组件
3. 设置参数：

| 参数 | 说明 |
|------|------|
| **Animator** | 拖入父物体的 GPUSpineAnimator |
| **Bone Name** | 骨骼名称，必须与烘焙时的骨骼名一致 |
| **Local Offset** | 相对于骨骼的本地偏移 |

挂载物会在 `LateUpdate` 中自动跟随骨骼位置和旋转。

注意：骨骼挂载需要动画纹理设置为 **Read/Write Enabled**（烘焙时已自动设置）。

## Shader 集成

Shader 采用模块化设计，核心蒙皮代码可以插入到任何自定义 Shader 中。

### 方式 A：全套集成（推荐）

适用于大多数情况，一行代码完成蒙皮 + 动画融合：

```hlsl
#include "Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimInput.hlsl"

// 自动处理动画采样、多骨骼蒙皮、动画融合
// 需要在 Shader 中声明 multi_compile_instancing
v.positionOS.xyz = SpineGPUAnimate(v.positionOS.xyz, v.uv2, v.uv3);
```

此方式会引入 `SpineAnimProps` instancing buffer（`_AnimParams`、`_BlendParams`、`_BlendWeight`）。你的 Shader 可以在另外的 instancing buffer 中声明自己的属性（如 `_Color`）。

### 方式 B：手动控制

适用于需要自定义动画参数传递方式的高级场景：

```hlsl
#include "Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimation.hlsl"

// 手动计算帧行号
float frameRow = CalcFrameRow(startFrame, frameCount, normalizedTime);

// 手动执行蒙皮（不含融合逻辑）
v.positionOS.xyz = SpineGPUSkin(v.positionOS.xyz, v.uv2, v.uv3, frameRow);
```

### 可用函数一览

| 函数 | 所在文件 | 说明 |
|------|----------|------|
| `SampleBone(boneIndex, frameRow, out rotScale, out translate)` | SpineGPUAnimation.hlsl | 采样单根骨骼的 2D 仿射变换 |
| `ApplyBoneTransform(posOS, rotScale, translate)` | SpineGPUAnimation.hlsl | 对顶点施加骨骼变换 |
| `CalcFrameRow(startFrame, frameCount, normalizedTime)` | SpineGPUAnimation.hlsl | 计算纹理行号 |
| `SpineGPUSkin(posOS, bw0, bw1, frameRow)` | SpineGPUAnimation.hlsl | 多骨骼蒙皮（最多 4 根） |
| `SpineGPUAnimate(posOS, bw0, bw1)` | SpineGPUAnimInput.hlsl | 完整入口：采样 + 融合 + 蒙皮 |

### Mesh 数据约定

烘焙 Mesh 的 UV 通道布局：

| 通道 | 语义 | 内容 |
|------|------|------|
| UV0 (TEXCOORD0) | 贴图 UV | Spine Atlas 的原始 UV |
| UV2 (TEXCOORD2) | 骨骼权重 0 | (boneIndex0, weight0, boneIndex1, weight1) |
| UV3 (TEXCOORD3) | 骨骼权重 1 | (boneIndex2, weight2, boneIndex3, weight3) |

## 大规模 Instancing

对于不需要骨骼挂载的大量同类单位，可以不使用 `GPUSpineAnimator` 组件，而是通过批量管理器直接调用 `Graphics.DrawMeshInstanced`：

```csharp
// 每个实例设置不同的动画参数
propertyBlock.SetVectorArray("_AnimParams", animParamsArray);
propertyBlock.SetVectorArray("_BlendParams", blendParamsArray);
propertyBlock.SetFloatArray("_BlendWeight", blendWeightArray);

Graphics.DrawMeshInstanced(bakedMesh, 0, material, matrices, count, propertyBlock);
```

`_AnimParams` 格式：`Vector4(startFrame, frameCount, normalizedTime, 0)`

## 动画纹理格式

| 属性 | 值 |
|------|-----|
| 格式 | RGBAHalf (16-bit float/通道) |
| 过滤模式 | Point（无插值） |
| Wrap 模式 | Clamp |
| 宽度 | 骨骼数 x 2 |
| 高度 | 所有动画总帧数 |

每根骨骼占 2 个像素（相对于 Setup Pose 的 2D 仿射变换）：
- 像素 0：`(a, b, c, d)` — 2x2 旋转/缩放矩阵
- 像素 1：`(tx, ty, 0, 0)` — 平移

## 注意事项

- Editor 烘焙代码依赖 Spine Runtime 3.7，运行时代码零 Spine 依赖
- asmdef 中 `"references": ["spine-unity"]` 可能需要根据实际 Spine 包的程序集名称调整
- 烘焙时骨骼变换存储为相对矩阵（`当前帧 × Setup Pose 逆矩阵`），Setup Pose 对应纹理中的单位矩阵
- 每个顶点最多支持 4 根骨骼影响（Spine 通常 2-3 根足够）
- 骨骼挂载通过 CPU 端 `Texture2D.GetPixel()` 读取，需确保纹理可读
- 动画融合（CrossFade）在 Shader 中通过 `lerp` 实现，融合期间 GPU 采样两次

## 文件结构

```
Assets/UnityScience/
  Core/
    GPUAnimationData.cs                 动画元数据 ScriptableObject
  Systems/
    GPUSpineAnimator.cs                 运行时动画控制器
    GPUBoneAttachment.cs                骨骼挂载组件
  Shaders/SpineGPUAnimation/
    SpineGPUAnimation.hlsl              核心采样 + 蒙皮函数
    SpineGPUAnimInput.hlsl              Instancing 属性 + 便捷入口
    SpineGPUSkinning.shader             示例 URP Shader
  Editor/SpineGPUAnimation/
    SpineGPUAnimation.asmdef            编辑器程序集定义
    SpineBoneTextureBaker.cs            骨骼纹理烘焙
    SpineMeshBaker.cs                   Mesh 提取 + 权重编码
    SpineGPUAnimationBaker.cs           EditorWindow 烘焙界面
    README.md                           本手册
  Tests/EditMode/
    GPUAnimationDataTests.cs            数据模型测试 (6 个)
    GPUSpineAnimatorTests.cs            动画状态机测试 (9 个)
```
