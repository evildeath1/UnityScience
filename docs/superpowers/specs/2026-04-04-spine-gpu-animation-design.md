# Spine GPU Animation Design Spec

## Overview

将 Spine 2D 骨骼动画烘焙为 GPU 动画，运行时完全脱离 Spine Runtime，通过纹理采样 + Shader 蒙皮实现动画播放。支持大规模 GPU Instancing、动画融合和骨骼挂载。

## Approach

**GPU 骨骼动画 + 2D 仿射矩阵存储（2 像素/骨骼）**

利用 Spine 的 2D 特性，每根骨骼存储 6 个浮点数（a, b, c, d, worldX, worldY），打包为 2 个 RGBA 像素。相比标准 3×4 矩阵方案节省 33% 纹理空间。

## Architecture

```
┌─────────────────── Editor Time ───────────────────┐
│                                                     │
│  SpineGPUAnimationBaker (EditorWindow)              │
│    ├─ 输入: SkeletonDataAsset + 选择的动画列表       │
│    ├─ 采样: 逐帧提取所有骨骼 2D 仿射变换             │
│    └─ 输出:                                         │
│        ├─ AnimationTexture (RGBAHalf) — 骨骼矩阵    │
│        ├─ BakedMesh (.asset) — 合并的静态 Mesh       │
│        │   └─ UV2/UV3 存储骨骼索引和权重              │
│        └─ GPUAnimationData (ScriptableObject)       │
│            └─ 动画名→帧范围映射、骨骼数、帧率等元数据  │
│                                                     │
└─────────────────────────────────────────────────────┘

┌─────────────────── Runtime ────────────────────────┐
│                                                     │
│  GPUSpineAnimator (MonoBehaviour)                   │
│    ├─ 管理动画状态: 当前动画、融合、计时              │
│    ├─ 通过 MaterialPropertyBlock 传参给 Shader       │
│    └─ 骨骼挂载: CPU 端读取纹理获取骨骼矩阵           │
│                                                     │
│  GPUBoneAttachment (MonoBehaviour)                  │
│    └─ LateUpdate 中读取骨骼矩阵，更新挂载物 Transform │
│                                                     │
│  Shader 模块化结构:                                  │
│    ├─ SpineGPUAnimInput.hlsl    — 属性/纹理声明      │
│    ├─ SpineGPUAnimation.hlsl    — 核心采样+蒙皮函数  │
│    └─ SpineGPUSkinning.shader   — 示例完整 Shader    │
│                                                     │
└─────────────────────────────────────────────────────┘
```

## Animation Texture Layout

```
格式: RGBAHalf, FilterMode.Point, WrapMode.Clamp
宽度 = boneCount × 2
高度 = 所有动画总帧数

         bone0        bone1        bone2      ...
       px0    px1   px2    px3   px4    px5
      ┌──────┬──────┬──────┬──────┬──────┬──────┐
帧 0  │a,b,c,d│tx,ty,0,0│a,b,c,d│tx,ty,0,0│......│  ← idle start
帧 1  │      │      │      │      │      │      │
...   │      │      │      │      │      │      │
帧29  │      │      │      │      │      │      │  ← idle end
帧30  │      │      │      │      │      │      │  ← walk start
...   │      │      │      │      │      │      │
帧59  │      │      │      │      │      │      │  ← walk end
      └──────┴──────┴──────┴──────┴──────┴──────┘
```

- 像素 1 `(a, b, c, d)`: Spine 骨骼 2×2 旋转/缩放矩阵
- 像素 2 `(tx, ty, 0, 0)`: 世界空间平移，后两通道保留

### Mesh 骨骼权重编码

```
UV2 (float4): boneIndex0, boneWeight0, boneIndex1, boneWeight1
UV3 (float4): boneIndex2, boneWeight2, boneIndex3, boneWeight3
```

最多 4 骨骼影响/顶点。

## Shader Modular Design

### 文件结构

```
Assets/UnityScience/Shaders/SpineGPUAnimation/
├── SpineGPUAnimInput.hlsl      — 纹理/属性声明
├── SpineGPUAnimation.hlsl      — 核心采样 + 蒙皮函数
└── SpineGPUSkinning.shader     — 示例完整 Shader (URP)
```

### SpineGPUAnimInput.hlsl

声明动画纹理、采样器和逐实例动画参数：

```hlsl
TEXTURE2D(_AnimTex);
SAMPLER(sampler_AnimTex);
float4 _AnimTex_TexelSize;

UNITY_INSTANCING_BUFFER_START(SpineAnimProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _AnimParams)   // (startFrame, frameCount, normalizedTime, unused)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BlendParams)  // (startFrame, frameCount, normalizedTime, unused) 融合目标
    UNITY_DEFINE_INSTANCED_PROP(float,  _BlendWeight)  // 0=当前, 1=目标
UNITY_INSTANCING_BUFFER_END(SpineAnimProps)
```

### SpineGPUAnimation.hlsl

核心函数：

- `SampleBone(frameRow, boneIndex)` — 采样单根骨骼 2D 仿射变换
- `SpineGPUSkin(posOS, bw0, bw1, frameRow)` — 多骨骼蒙皮
- `CalcFrameRow(animParams)` — 计算当前帧行号
- `SpineGPUAnimate(posOS, bw0, bw1)` — 完整入口（采样 + 融合 + 蒙皮）

### 其他 Shader 集成方式

```hlsl
#include "Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimation.hlsl"

// 顶点着色器中一行调用:
v.positionOS.xyz = SpineGPUAnimate(v.positionOS.xyz, v.uv2, v.uv3);
```

## Runtime Components

### GPUSpineAnimator

```csharp
public class GPUSpineAnimator : MonoBehaviour
{
    public GPUAnimationData animData;
    public Material material;
    
    public void Play(string animName, bool loop = true);
    public void CrossFade(string animName, float fadeDuration = 0.2f);
    public Matrix4x4 GetBoneMatrix(string boneName);
}
```

- `Play()`: 立即切换，`_BlendWeight = 0`
- `CrossFade()`: 当前动画移入 `_BlendParams`，新动画设为 `_AnimParams`，`_BlendWeight` 从 1 递减到 0

### GPUBoneAttachment

```csharp
public class GPUBoneAttachment : MonoBehaviour
{
    public GPUSpineAnimator animator;
    public string boneName;
    public Vector3 localOffset;
}
```

在 `LateUpdate` 中通过 `animator.GetBoneMatrix(boneName)` 读取纹理获取骨骼矩阵，更新 Transform。

### 大规模 Instancing 集成

无需挂载的大规模单位，通过批量管理器的 `MaterialPropertyBlock` 批量设置 `_AnimParams`/`_BlendParams`/`_BlendWeight`，CPU 只做计时。

## GPUAnimationData (ScriptableObject)

```csharp
[System.Serializable]
public struct GPUAnimClipInfo
{
    public string name;
    public int startFrame;
    public int frameCount;
    public float duration;
    public bool loop;
}

public class GPUAnimationData : ScriptableObject
{
    public int boneCount;
    public int fps;
    public GPUAnimClipInfo[] clips;
    public string[] boneNames;
}
```

## Baker (EditorWindow)

### 烘焙流程

1. 实例化 Skeleton（无需场景 GameObject）
2. 遍历选中动画，逐帧采样：
   - `skeleton.SetToSetupPose()`
   - `animState.SetAnimation(0, anim, false)`
   - `animState.Update(frame / fps)`
   - `animState.Apply(skeleton)` + `skeleton.UpdateWorldTransform()`
   - 写入每根骨骼的 `(a, b, c, d, worldX, worldY)` 到纹理
3. 合并 Spine submesh 为静态 Mesh，写入骨骼权重到 UV2/UV3
4. 导出资产

### 输出产物

| 文件 | 说明 |
|------|------|
| `{name}_AnimTex.asset` | 骨骼动画纹理 (RGBAHalf) |
| `{name}_Mesh.asset` | 烘焙后的静态 Mesh |
| `{name}_AnimData.asset` | 动画元数据 |
| `{name}_Mat.mat` | 预配置材质 |

## Dependencies

- Spine Runtime 3.7 for Unity（仅 Editor 烘焙时需要）
- Unity 2022 LTS, URP 14.0.8

## Out of Scope

- 动画事件系统（后续扩展）
- 换肤/部位替换（后续扩展）
- 3D 骨骼动画支持（需改为 3×4 矩阵方案）
