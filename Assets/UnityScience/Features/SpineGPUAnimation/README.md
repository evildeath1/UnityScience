# SpineGPUAnimation

将 Spine 骨骼动画烘焙为骨骼纹理 + 网格 + ScriptableObject，运行时用 GPU 顶点着色器做蒙皮，零 CPU 骨骼计算。

## 程序集

- Runtime: `UnityScience.SpineGPUAnimation`（references: 空）
- Editor: `UnityScience.SpineGPUAnimation.Editor`（references: `spine-unity`, `spine-unity-editor`）
- Tests: `UnityScience.SpineGPUAnimation.Tests`

## 核心类型

| 类型 | 路径 | 用途 |
|---|---|---|
| `GPUAnimationData` | `Runtime/Data/` | ScriptableObject：骨骼名/Setup Pose/动画片段表 |
| `GPUSpineAnimator` | `Runtime/Systems/` | 逐实例 MonoBehaviour：`Play`/`CrossFade`/驱动 Shader |
| `GPUBoneAttachment` | `Runtime/Systems/` | 把 Transform 挂到指定骨骼上 |

## 编辑器工具

`Tools > UnityScience > Spine GPU Animation Baker` — 选择 SkeletonDataAsset，一键烘焙生成：
- 骨骼纹理（PNG，每骨骼每帧 2 像素 = 2D 仿射矩阵）
- 蒙皮网格（绑定 BlendWeights/BlendIndices）
- `GPUAnimationData` 资产
- 材质（绑 `UnityScience/SpineGPUSkinning`）

## 快速上手

挂 `GPUSpineAnimator` 到带 MeshRenderer 的 GameObject：

```csharp
var animator = GetComponent<GPUSpineAnimator>();
animator.Play("idle", loop: true);
animator.CrossFade("attack", duration: 0.2f);

// 骨骼挂载
var attachment = transform.Find("Weapon").gameObject.AddComponent<GPUBoneAttachment>();
attachment.targetAnimator = animator;
attachment.boneName = "hand_R";
attachment.localOffset = new Vector2(0.5f, 0);
```

## Shader

- `UnityScience/SpineGPUSkinning` — URP Transparent，顶点阶段采样 `_AnimTex` 完成蒙皮，支持双片段混合。
- `Runtime/Shaders/SpineGPUAnimation.hlsl` / `SpineGPUAnimInput.hlsl` — 共享 HLSL 库。

## 关键设计

- **骨骼纹理编码**：每骨骼每帧 2 像素（RGBA = 2D 仿射矩阵 a/b/c/d/tx/ty）。纹理宽度 = boneCount * 2，高度 = 所有片段总帧数。
- **CPU 骨骼读取**：`GetBoneMatrix(boneIndex, t)` 读取 `_AnimTex.GetPixel`——纹理必须勾选 Read/Write。
- **混合**：`MaterialPropertyBlock` 传 `_AnimParams (frameA, frameB, t)` + `_BlendParams` + `_BlendWeight`。
- **依赖**：仅 Editor 依赖 `spine-unity`（烘焙时需要）；Runtime 不依赖 Spine 运行时。

## 测试

`Tests/UnityScience.SpineGPUAnimation.Tests.asmdef` 已就位，测试代码待补。
