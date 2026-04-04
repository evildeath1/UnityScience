# Spine GPU Animation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a Spine-to-GPU bone animation system with editor baking tool, modular shaders, and runtime components supporting animation blending and bone attachment.

**Architecture:** Editor bakes Spine bone 2D affine transforms (relative to setup pose) into RGBAHalf textures (2 pixels/bone). Runtime shader samples textures for GPU skinning. Fully decoupled from Spine Runtime at runtime. Shaders split into reusable `.hlsl` includes so the core skinning code can be inserted into any shader.

**Tech Stack:** Unity 2022 LTS, URP 14.0.8, HLSL, Spine Runtime 3.7 (editor-only dependency)

**Prerequisite:** Spine Runtime 3.7 for Unity must be imported before executing Tasks 5-6.

---

## File Structure

```
Assets/UnityScience/
├── Core/
│   └── GPUAnimationData.cs              — ScriptableObject: animation metadata + clip lookup
├── Systems/
│   ├── GPUSpineAnimator.cs              — MonoBehaviour: animation state, blending, MaterialPropertyBlock
│   └── GPUBoneAttachment.cs             — MonoBehaviour: CPU-side bone transform for mounting
├── Shaders/
│   └── SpineGPUAnimation/
│       ├── SpineGPUAnimation.hlsl       — Core: texture sampling + skinning functions (no instancing deps)
│       ├── SpineGPUAnimInput.hlsl       — Instanced properties + SpineGPUAnimate() convenience wrapper
│       └── SpineGPUSkinning.shader      — Example complete URP shader
├── Editor/
│   └── SpineGPUAnimation/
│       ├── SpineGPUAnimation.asmdef     — Editor assembly (references Spine Runtime)
│       ├── SpineGPUAnimationBaker.cs    — EditorWindow UI
│       ├── SpineBoneTextureBaker.cs     — Bone texture baking logic
│       └── SpineMeshBaker.cs            — Mesh extraction + bone weight encoding
└── Tests/
    └── EditMode/
        ├── GPUAnimationDataTests.cs     — Data model tests
        └── GPUSpineAnimatorTests.cs     — Animation state machine tests
```

---

### Task 1: GPUAnimationData ScriptableObject

**Files:**
- Create: `Assets/UnityScience/Core/GPUAnimationData.cs`
- Create: `Assets/UnityScience/Tests/EditMode/GPUAnimationDataTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// Assets/UnityScience/Tests/EditMode/GPUAnimationDataTests.cs
using NUnit.Framework;
using UnityEngine;

public class GPUAnimationDataTests
{
    [Test]
    public void TryGetClip_ExistingClip_ReturnsTrue()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.clips = new GPUAnimClipInfo[]
        {
            new GPUAnimClipInfo { name = "idle", startFrame = 0, frameCount = 30, duration = 1f, loop = true },
            new GPUAnimClipInfo { name = "walk", startFrame = 30, frameCount = 24, duration = 0.8f, loop = true },
        };

        Assert.IsTrue(data.TryGetClip("walk", out var clip));
        Assert.AreEqual(30, clip.startFrame);
        Assert.AreEqual(24, clip.frameCount);
        Assert.AreEqual(0.8f, clip.duration, 0.001f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void TryGetClip_MissingClip_ReturnsFalse()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.clips = new GPUAnimClipInfo[]
        {
            new GPUAnimClipInfo { name = "idle", startFrame = 0, frameCount = 30, duration = 1f, loop = true },
        };

        Assert.IsFalse(data.TryGetClip("attack", out _));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void TryGetClip_NullClips_ReturnsFalse()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.clips = null;

        Assert.IsFalse(data.TryGetClip("idle", out _));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetBoneIndex_ExistingBone_ReturnsIndex()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneNames = new[] { "root", "hip", "spine", "weapon" };

        Assert.AreEqual(0, data.GetBoneIndex("root"));
        Assert.AreEqual(2, data.GetBoneIndex("spine"));
        Assert.AreEqual(3, data.GetBoneIndex("weapon"));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetBoneIndex_MissingBone_ReturnsNegativeOne()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneNames = new[] { "root", "hip" };

        Assert.AreEqual(-1, data.GetBoneIndex("nonexistent"));

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetBoneIndex_NullBoneNames_ReturnsNegativeOne()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneNames = null;

        Assert.AreEqual(-1, data.GetBoneIndex("root"));

        Object.DestroyImmediate(data);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: Unity EditMode tests, filter `GPUAnimationDataTests`
Expected: FAIL — `GPUAnimationData` type not defined

- [ ] **Step 3: Implement GPUAnimationData**

```csharp
// Assets/UnityScience/Core/GPUAnimationData.cs
using System;
using UnityEngine;

[Serializable]
public struct GPUAnimClipInfo
{
    public string name;
    public int startFrame;
    public int frameCount;
    public float duration;
    public bool loop;
}

[CreateAssetMenu(fileName = "GPUAnimationData", menuName = "UnityScience/GPUAnimationData")]
public class GPUAnimationData : ScriptableObject
{
    public int boneCount;
    public int fps = 30;
    public GPUAnimClipInfo[] clips;
    public string[] boneNames;

    [Tooltip("Setup pose bone world transforms (2D affine as 4x4), for CPU-side attachment")]
    public Matrix4x4[] setupBoneMatrices;

    public bool TryGetClip(string clipName, out GPUAnimClipInfo clip)
    {
        if (clips != null)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].name == clipName)
                {
                    clip = clips[i];
                    return true;
                }
            }
        }
        clip = default;
        return false;
    }

    public int GetBoneIndex(string boneName)
    {
        if (boneNames != null)
        {
            for (int i = 0; i < boneNames.Length; i++)
            {
                if (boneNames[i] == boneName) return i;
            }
        }
        return -1;
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: Unity EditMode tests, filter `GPUAnimationDataTests`
Expected: All 6 tests PASS

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Core/GPUAnimationData.cs Assets/UnityScience/Tests/EditMode/GPUAnimationDataTests.cs
git commit -m "feat: add GPUAnimationData ScriptableObject with clip and bone lookup"
```

---

### Task 2: Shader Files

**Files:**
- Create: `Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimation.hlsl`
- Create: `Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimInput.hlsl`
- Create: `Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUSkinning.shader`

No automated tests — verify via Unity Console (no shader compile errors).

- [ ] **Step 1: Create SpineGPUAnimation.hlsl (core functions)**

This file declares the animation texture and provides pure sampling/skinning functions. No instanced property access — any shader can include this and feed parameters manually.

```hlsl
// Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimation.hlsl
#ifndef SPINE_GPU_ANIMATION_INCLUDED
#define SPINE_GPU_ANIMATION_INCLUDED

// Animation texture: baked bone 2D affine transforms
// Layout: width = boneCount * 2, height = totalFrames
// Per bone, 2 pixels: (a,b,c,d) and (tx,ty,0,0)
TEXTURE2D(_AnimTex);
SAMPLER(sampler_AnimTex);
float4 _AnimTex_TexelSize; // (1/w, 1/h, w, h)

// Sample a single bone's 2D affine transform (relative to setup pose)
// boneIndex: 0-based bone index
// frameRow: row in texture (fractional for future interpolation)
// rotScale: output (a, b, c, d) — 2x2 rotation/scale
// translate: output (tx, ty) — translation
void SampleBone(float boneIndex, float frameRow,
                out float4 rotScale, out float2 translate)
{
    float texW = _AnimTex_TexelSize.z;
    float texH = _AnimTex_TexelSize.w;

    float u0 = (boneIndex * 2.0 + 0.5) / texW;
    float u1 = (boneIndex * 2.0 + 1.5) / texW;
    float v  = (frameRow + 0.5) / texH;

    rotScale  = SAMPLE_TEXTURE2D_LOD(_AnimTex, sampler_AnimTex, float2(u0, v), 0);
    translate = SAMPLE_TEXTURE2D_LOD(_AnimTex, sampler_AnimTex, float2(u1, v), 0).xy;
}

// Apply 2D affine transform to a position
// posOS: input position (setup-pose world space, stored in mesh)
// rotScale: (a, b, c, d)
// translate: (tx, ty)
float3 ApplyBoneTransform(float3 posOS, float4 rotScale, float2 translate)
{
    float3 result;
    result.x = rotScale.x * posOS.x + rotScale.y * posOS.y + translate.x;
    result.y = rotScale.z * posOS.x + rotScale.w * posOS.y + translate.y;
    result.z = posOS.z;
    return result;
}

// Calculate frame row from animation parameters
// startFrame: first row in texture for this clip
// frameCount: number of frames in clip
// normalizedTime: 0..1 progress through the clip
float CalcFrameRow(float startFrame, float frameCount, float normalizedTime)
{
    float frame = normalizedTime * (frameCount - 1.0);
    return startFrame + frame;
}

// Skin a vertex with up to 4 bone influences
// posOS: vertex in setup-pose world space
// bw0: (boneIndex0, weight0, boneIndex1, weight1) — from UV2
// bw1: (boneIndex2, weight2, boneIndex3, weight3) — from UV3
// frameRow: which row to sample
float3 SpineGPUSkin(float3 posOS, float4 bw0, float4 bw1, float frameRow)
{
    float3 skinned = float3(0, 0, posOS.z);
    float4 rs;
    float2 tr;

    // Bone 0
    if (bw0.y > 0.001)
    {
        SampleBone(bw0.x, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw0.y;
    }

    // Bone 1
    if (bw0.w > 0.001)
    {
        SampleBone(bw0.z, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw0.w;
    }

    // Bone 2
    if (bw1.y > 0.001)
    {
        SampleBone(bw1.x, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw1.y;
    }

    // Bone 3
    if (bw1.w > 0.001)
    {
        SampleBone(bw1.z, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw1.w;
    }

    return skinned;
}

#endif // SPINE_GPU_ANIMATION_INCLUDED
```

- [ ] **Step 2: Create SpineGPUAnimInput.hlsl (instanced properties + convenience wrapper)**

This file adds instanced animation parameters and the one-call `SpineGPUAnimate()` entry point. Include this for the full-package experience; include only `SpineGPUAnimation.hlsl` for manual control.

```hlsl
// Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimInput.hlsl
#ifndef SPINE_GPU_ANIM_INPUT_INCLUDED
#define SPINE_GPU_ANIM_INPUT_INCLUDED

#include "SpineGPUAnimation.hlsl"

// Per-instance animation parameters (set via MaterialPropertyBlock)
// _AnimParams:  (startFrame, frameCount, normalizedTime, unused)
// _BlendParams: (startFrame, frameCount, normalizedTime, unused)
// _BlendWeight: 0 = only current anim, 1 = only blend target
UNITY_INSTANCING_BUFFER_START(SpineAnimProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _AnimParams)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BlendParams)
    UNITY_DEFINE_INSTANCED_PROP(float,  _BlendWeight)
UNITY_INSTANCING_BUFFER_END(SpineAnimProps)

// Full entry point: reads instanced props, skins with blending
// posOS: vertex in setup-pose world space
// bw0: (boneIndex0, weight0, boneIndex1, weight1) from UV2
// bw1: (boneIndex2, weight2, boneIndex3, weight3) from UV3
float3 SpineGPUAnimate(float3 posOS, float4 bw0, float4 bw1)
{
    float4 anim = UNITY_ACCESS_INSTANCED_PROP(SpineAnimProps, _AnimParams);
    float frameA = CalcFrameRow(anim.x, anim.y, anim.z);
    float3 posA = SpineGPUSkin(posOS, bw0, bw1, frameA);

    float blendW = UNITY_ACCESS_INSTANCED_PROP(SpineAnimProps, _BlendWeight);
    if (blendW > 0.001)
    {
        float4 blend = UNITY_ACCESS_INSTANCED_PROP(SpineAnimProps, _BlendParams);
        float frameB = CalcFrameRow(blend.x, blend.y, blend.z);
        float3 posB = SpineGPUSkin(posOS, bw0, bw1, frameB);
        return lerp(posA, posB, blendW);
    }

    return posA;
}

#endif // SPINE_GPU_ANIM_INPUT_INCLUDED
```

- [ ] **Step 3: Create SpineGPUSkinning.shader (example URP shader)**

```hlsl
// Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUSkinning.shader
Shader "UnityScience/SpineGPUSkinning"
{
    Properties
    {
        _MainTex ("Spine Atlas", 2D) = "white" {}
        _AnimTex ("Animation Texture", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SpineGPUAnimInput.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float2 uv           : TEXCOORD0;
                float4 boneWeights0 : TEXCOORD2; // UV2
                float4 boneWeights1 : TEXCOORD3; // UV3
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                // GPU bone skinning + animation blending
                float3 skinnedPos = SpineGPUAnimate(
                    input.positionOS.xyz,
                    input.boneWeights0,
                    input.boneWeights1);

                output.positionCS = TransformObjectToHClip(skinnedPos);
                output.uv = input.uv;
                output.color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                return texColor * input.color;
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 4: Verify no shader compile errors**

Open Unity Editor, check Console window for any shader compilation errors. Select the `SpineGPUSkinning` shader in Project and verify the Inspector shows no errors.

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Shaders/SpineGPUAnimation/
git commit -m "feat: add modular GPU bone animation shaders (hlsl includes + example shader)"
```

---

### Task 3: GPUSpineAnimator Runtime Component

**Files:**
- Create: `Assets/UnityScience/Systems/GPUSpineAnimator.cs`
- Create: `Assets/UnityScience/Tests/EditMode/GPUSpineAnimatorTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// Assets/UnityScience/Tests/EditMode/GPUSpineAnimatorTests.cs
using NUnit.Framework;
using UnityEngine;

public class GPUSpineAnimatorTests
{
    private GPUAnimationData CreateTestData()
    {
        var data = ScriptableObject.CreateInstance<GPUAnimationData>();
        data.boneCount = 3;
        data.fps = 30;
        data.boneNames = new[] { "root", "hip", "weapon" };
        data.setupBoneMatrices = new[]
        {
            Matrix4x4.identity,
            Matrix4x4.identity,
            Matrix4x4.identity,
        };
        data.clips = new[]
        {
            new GPUAnimClipInfo { name = "idle", startFrame = 0, frameCount = 30, duration = 1f, loop = true },
            new GPUAnimClipInfo { name = "walk", startFrame = 30, frameCount = 24, duration = 0.8f, loop = true },
            new GPUAnimClipInfo { name = "attack", startFrame = 54, frameCount = 15, duration = 0.5f, loop = false },
        };
        return data;
    }

    [Test]
    public void Play_SetsCurrentClip()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("walk");

        Assert.AreEqual("walk", animator.CurrentClipName);
        Assert.AreEqual(0f, animator.BlendWeight);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Play_InvalidClip_DoesNothing()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.Play("nonexistent");

        Assert.AreEqual("idle", animator.CurrentClipName);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Tick_AdvancesNormalizedTime()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle"); // duration = 1.0s
        animator.Tick(0.5f);

        Assert.AreEqual(0.5f, animator.NormalizedTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Tick_LoopingClip_Wraps()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle", true); // duration = 1.0s, loop
        animator.Tick(1.3f);

        Assert.AreEqual(0.3f, animator.NormalizedTime, 0.01f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void Tick_NonLoopingClip_ClampsAtEnd()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("attack", false); // duration = 0.5s, no loop
        animator.Tick(1.0f);

        Assert.AreEqual(1f, animator.NormalizedTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void CrossFade_SetsBlendState()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.Tick(0.2f);
        animator.CrossFade("walk", 0.3f);

        Assert.AreEqual("walk", animator.CurrentClipName);
        Assert.AreEqual(1f, animator.BlendWeight, 0.001f); // starts at 1 (fully blending)

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void CrossFade_BlendWeightDecreases()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.CrossFade("walk", 0.4f);
        animator.Tick(0.2f); // half of fade duration

        Assert.AreEqual(0.5f, animator.BlendWeight, 0.01f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void CrossFade_CompletesBlend()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("idle");
        animator.CrossFade("walk", 0.2f);
        animator.Tick(0.3f); // past fade duration

        Assert.AreEqual(0f, animator.BlendWeight, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }

    [Test]
    public void GetAnimParams_ReturnsCorrectVector()
    {
        var go = new GameObject();
        var animator = go.AddComponent<GPUSpineAnimator>();
        animator.animData = CreateTestData();

        animator.Play("walk"); // startFrame=30, frameCount=24
        animator.Tick(0.4f);   // normalizedTime = 0.4/0.8 = 0.5

        Vector4 p = animator.GetAnimParams();
        Assert.AreEqual(30f, p.x, 0.001f);  // startFrame
        Assert.AreEqual(24f, p.y, 0.001f);  // frameCount
        Assert.AreEqual(0.5f, p.z, 0.01f);  // normalizedTime

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.animData);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: Unity EditMode tests, filter `GPUSpineAnimatorTests`
Expected: FAIL — `GPUSpineAnimator` type not defined

- [ ] **Step 3: Implement GPUSpineAnimator**

```csharp
// Assets/UnityScience/Systems/GPUSpineAnimator.cs
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GPUSpineAnimator : MonoBehaviour
{
    public GPUAnimationData animData;

    // Current animation state
    private GPUAnimClipInfo _currentClip;
    private float _currentTime;
    private bool _currentLoop;

    // Blend state (previous animation fading out)
    private GPUAnimClipInfo _blendClip;
    private float _blendTime;
    private bool _blendLoop;
    private float _blendWeight;
    private float _fadeDuration;

    // Cached texture for CPU bone reads
    private Texture2D _animTexture;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _mpb;

    private static readonly int AnimParamsId = Shader.PropertyToID("_AnimParams");
    private static readonly int BlendParamsId = Shader.PropertyToID("_BlendParams");
    private static readonly int BlendWeightId = Shader.PropertyToID("_BlendWeight");

    public string CurrentClipName => _currentClip.name;
    public float NormalizedTime => _currentClip.duration > 0f
        ? Mathf.Clamp01(_currentTime / _currentClip.duration)
        : 0f;
    public float BlendWeight => _blendWeight;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _mpb = new MaterialPropertyBlock();
    }

    public void Play(string clipName, bool loop = true)
    {
        if (animData == null || !animData.TryGetClip(clipName, out var clip)) return;
        _currentClip = clip;
        _currentTime = 0f;
        _currentLoop = loop;
        _blendWeight = 0f;
        _fadeDuration = 0f;
    }

    public void CrossFade(string clipName, float fadeDuration = 0.2f)
    {
        if (animData == null || !animData.TryGetClip(clipName, out var clip)) return;

        // Move current → blend (the animation fading out)
        _blendClip = _currentClip;
        _blendTime = _currentTime;
        _blendLoop = _currentLoop;

        // New clip becomes current
        _currentClip = clip;
        _currentTime = 0f;
        _currentLoop = true;

        _blendWeight = 1f;
        _fadeDuration = Mathf.Max(fadeDuration, 0.001f);
    }

    public void Tick(float deltaTime)
    {
        // Advance current animation
        _currentTime += deltaTime;
        if (_currentLoop && _currentClip.duration > 0f)
            _currentTime %= _currentClip.duration;
        else if (_currentTime > _currentClip.duration)
            _currentTime = _currentClip.duration;

        // Advance blend
        if (_blendWeight > 0f)
        {
            _blendTime += deltaTime;
            if (_blendLoop && _blendClip.duration > 0f)
                _blendTime %= _blendClip.duration;
            else if (_blendTime > _blendClip.duration)
                _blendTime = _blendClip.duration;

            _blendWeight -= deltaTime / _fadeDuration;
            if (_blendWeight <= 0f)
                _blendWeight = 0f;
        }
    }

    private void Update()
    {
        Tick(Time.deltaTime);
        ApplyMaterialProperties();
    }

    public Vector4 GetAnimParams()
    {
        float norm = _currentClip.duration > 0f
            ? Mathf.Clamp01(_currentTime / _currentClip.duration)
            : 0f;
        return new Vector4(_currentClip.startFrame, _currentClip.frameCount, norm, 0f);
    }

    public Vector4 GetBlendParams()
    {
        float norm = _blendClip.duration > 0f
            ? Mathf.Clamp01(_blendTime / _blendClip.duration)
            : 0f;
        return new Vector4(_blendClip.startFrame, _blendClip.frameCount, norm, 0f);
    }

    private void ApplyMaterialProperties()
    {
        if (_renderer == null) return;
        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(AnimParamsId, GetAnimParams());
        _mpb.SetVector(BlendParamsId, GetBlendParams());
        _mpb.SetFloat(BlendWeightId, _blendWeight);
        _renderer.SetPropertyBlock(_mpb);
    }

    /// <summary>
    /// Get current world-space bone matrix (CPU-side, reads texture).
    /// Requires animation texture to be readable.
    /// Returns relative-to-setup matrix; multiply by setupBoneMatrices for world.
    /// </summary>
    public Matrix4x4 GetBoneMatrix(string boneName)
    {
        if (animData == null) return Matrix4x4.identity;
        int boneIdx = animData.GetBoneIndex(boneName);
        if (boneIdx < 0) return Matrix4x4.identity;

        if (_animTexture == null)
        {
            _renderer.GetPropertyBlock(_mpb);
            _animTexture = _mpb.GetTexture(Shader.PropertyToID("_AnimTex")) as Texture2D;
            if (_animTexture == null && _renderer.sharedMaterial != null)
                _animTexture = _renderer.sharedMaterial.GetTexture("_AnimTex") as Texture2D;
        }
        if (_animTexture == null) return Matrix4x4.identity;

        // Calculate frame row
        Vector4 anim = GetAnimParams();
        int frameRow = Mathf.RoundToInt(anim.x + anim.z * Mathf.Max(0, anim.y - 1));

        // Sample pixels
        Color px0 = _animTexture.GetPixel(boneIdx * 2, frameRow);
        Color px1 = _animTexture.GetPixel(boneIdx * 2 + 1, frameRow);

        // Relative 2D affine → 4x4
        Matrix4x4 relative = Matrix4x4.identity;
        relative.m00 = px0.r; // a
        relative.m01 = px0.g; // b
        relative.m10 = px0.b; // c
        relative.m11 = px0.a; // d
        relative.m03 = px1.r; // tx
        relative.m13 = px1.g; // ty

        // World = relative * setup
        Matrix4x4 setup = animData.setupBoneMatrices[boneIdx];
        return relative * setup;
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: Unity EditMode tests, filter `GPUSpineAnimatorTests`
Expected: All 9 tests PASS

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Systems/GPUSpineAnimator.cs Assets/UnityScience/Tests/EditMode/GPUSpineAnimatorTests.cs
git commit -m "feat: add GPUSpineAnimator with play, crossfade, and bone matrix readback"
```

---

### Task 4: GPUBoneAttachment Component

**Files:**
- Create: `Assets/UnityScience/Systems/GPUBoneAttachment.cs`

No separate tests — this is a thin wrapper over `GPUSpineAnimator.GetBoneMatrix()`.

- [ ] **Step 1: Implement GPUBoneAttachment**

```csharp
// Assets/UnityScience/Systems/GPUBoneAttachment.cs
using UnityEngine;

public class GPUBoneAttachment : MonoBehaviour
{
    [Tooltip("The GPUSpineAnimator providing bone data")]
    public GPUSpineAnimator animator;

    [Tooltip("Name of the bone to attach to (must match baked boneNames)")]
    public string boneName;

    [Tooltip("Local offset relative to the bone")]
    public Vector3 localOffset;

    private void LateUpdate()
    {
        if (animator == null || string.IsNullOrEmpty(boneName)) return;

        Matrix4x4 boneMat = animator.GetBoneMatrix(boneName);
        Vector3 worldPos = animator.transform.TransformPoint(
            boneMat.MultiplyPoint3x4(localOffset));

        transform.position = worldPos;

        // Extract 2D rotation from the bone matrix
        float angle = Mathf.Atan2(boneMat.m10, boneMat.m00) * Mathf.Rad2Deg;
        transform.rotation = animator.transform.rotation * Quaternion.Euler(0f, 0f, angle);
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Systems/GPUBoneAttachment.cs
git commit -m "feat: add GPUBoneAttachment for runtime bone mounting"
```

---

### Task 5: Editor Assembly + Baking Logic

**Files:**
- Create: `Assets/UnityScience/Editor/SpineGPUAnimation/SpineGPUAnimation.asmdef`
- Create: `Assets/UnityScience/Editor/SpineGPUAnimation/SpineBoneTextureBaker.cs`
- Create: `Assets/UnityScience/Editor/SpineGPUAnimation/SpineMeshBaker.cs`

**Prerequisite:** Spine Runtime 3.7 for Unity must be imported into the project. The asmdef references the `spine-unity` assembly.

- [ ] **Step 1: Create editor assembly definition**

```json
// Assets/UnityScience/Editor/SpineGPUAnimation/SpineGPUAnimation.asmdef
{
    "name": "SpineGPUAnimation",
    "rootNamespace": "UnityScience.Editor.SpineGPUAnimation",
    "references": ["spine-unity"],
    "includePlatforms": ["Editor"],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

Note: The `"references": ["spine-unity"]` assumes the Spine Runtime assembly name is `spine-unity`. Adjust to match the actual assembly name after importing Spine 3.7 (could be `Spine.Unity` or `spine-csharp`). Check the `.asmdef` file inside the Spine package.

- [ ] **Step 2: Implement SpineBoneTextureBaker**

This is the core baking logic: samples Spine animations frame-by-frame and writes bone transforms to a texture.

```csharp
// Assets/UnityScience/Editor/SpineGPUAnimation/SpineBoneTextureBaker.cs
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace UnityScience.Editor.SpineGPUAnimation
{
    /// <summary>
    /// 2D affine: [a, b, tx; c, d, ty; 0, 0, 1]
    /// </summary>
    public struct Affine2D
    {
        public float a, b, c, d, tx, ty;

        public static Affine2D FromBone(Bone bone)
        {
            return new Affine2D
            {
                a = bone.A, b = bone.B,
                c = bone.C, d = bone.D,
                tx = bone.WorldX, ty = bone.WorldY
            };
        }

        public Affine2D Inverse()
        {
            float det = a * d - b * c;
            float inv = 1f / det;
            return new Affine2D
            {
                a = d * inv,
                b = -b * inv,
                c = -c * inv,
                d = a * inv,
                tx = (b * ty - d * tx) * inv,
                ty = (c * tx - a * ty) * inv
            };
        }

        /// <summary> this * other (matrix multiply) </summary>
        public Affine2D Multiply(Affine2D other)
        {
            return new Affine2D
            {
                a = a * other.a + b * other.c,
                b = a * other.b + b * other.d,
                c = c * other.a + d * other.c,
                d = c * other.b + d * other.d,
                tx = a * other.tx + b * other.ty + tx,
                ty = c * other.tx + d * other.ty + ty
            };
        }

        public Matrix4x4 ToMatrix4x4()
        {
            var m = Matrix4x4.identity;
            m.m00 = a; m.m01 = b; m.m03 = tx;
            m.m10 = c; m.m11 = d; m.m13 = ty;
            return m;
        }
    }

    public struct BakeResult
    {
        public Texture2D animTexture;
        public GPUAnimationData animData;
    }

    public static class SpineBoneTextureBaker
    {
        /// <summary>
        /// Bake selected animations from a SkeletonDataAsset into an animation texture.
        /// </summary>
        /// <param name="skeletonDataAsset">Spine skeleton data asset</param>
        /// <param name="animationNames">Names of animations to bake</param>
        /// <param name="fps">Sample rate</param>
        public static BakeResult Bake(SkeletonDataAsset skeletonDataAsset,
                                      List<string> animationNames, int fps)
        {
            SkeletonData skeletonData = skeletonDataAsset.GetSkeletonData(true);
            Skeleton skeleton = new Skeleton(skeletonData);
            int boneCount = skeleton.Bones.Count;

            // Calculate total frames
            var clipInfos = new List<GPUAnimClipInfo>();
            int totalFrames = 0;
            foreach (string animName in animationNames)
            {
                var anim = skeletonData.FindAnimation(animName);
                if (anim == null) continue;
                int frameCount = Mathf.Max(1, Mathf.CeilToInt(anim.Duration * fps) + 1);
                clipInfos.Add(new GPUAnimClipInfo
                {
                    name = animName,
                    startFrame = totalFrames,
                    frameCount = frameCount,
                    duration = anim.Duration,
                    loop = true
                });
                totalFrames += frameCount;
            }

            if (totalFrames == 0)
                return default;

            // Capture setup-pose bone transforms
            skeleton.SetToSetupPose();
            skeleton.UpdateWorldTransform();
            var setupTransforms = new Affine2D[boneCount];
            var setupInverses = new Affine2D[boneCount];
            var setupMatrices = new Matrix4x4[boneCount];
            var boneNames = new string[boneCount];
            for (int b = 0; b < boneCount; b++)
            {
                setupTransforms[b] = Affine2D.FromBone(skeleton.Bones.Items[b]);
                setupInverses[b] = setupTransforms[b].Inverse();
                setupMatrices[b] = setupTransforms[b].ToMatrix4x4();
                boneNames[b] = skeleton.Bones.Items[b].Data.Name;
            }

            // Create texture: width = boneCount * 2, height = totalFrames
            int texWidth = boneCount * 2;
            var texture = new Texture2D(texWidth, totalFrames, TextureFormat.RGBAHalf, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            // Bake each animation
            foreach (var clipInfo in clipInfos)
            {
                var anim = skeletonData.FindAnimation(clipInfo.name);
                for (int f = 0; f < clipInfo.frameCount; f++)
                {
                    float time = clipInfo.duration > 0
                        ? (float)f / Mathf.Max(1, clipInfo.frameCount - 1) * clipInfo.duration
                        : 0f;

                    skeleton.SetToSetupPose();
                    anim.Apply(skeleton, 0, time, false, null);
                    skeleton.UpdateWorldTransform();

                    int row = clipInfo.startFrame + f;
                    for (int b = 0; b < boneCount; b++)
                    {
                        Affine2D current = Affine2D.FromBone(skeleton.Bones.Items[b]);
                        Affine2D relative = current.Multiply(setupInverses[b]);

                        // Pixel 0: (a, b, c, d)
                        texture.SetPixel(b * 2, row,
                            new Color(relative.a, relative.b, relative.c, relative.d));
                        // Pixel 1: (tx, ty, 0, 0)
                        texture.SetPixel(b * 2 + 1, row,
                            new Color(relative.tx, relative.ty, 0f, 0f));
                    }
                }
            }

            texture.Apply(false, false); // keep readable for CPU bone queries

            // Build animation data
            var animData = ScriptableObject.CreateInstance<GPUAnimationData>();
            animData.boneCount = boneCount;
            animData.fps = fps;
            animData.clips = clipInfos.ToArray();
            animData.boneNames = boneNames;
            animData.setupBoneMatrices = setupMatrices;

            return new BakeResult { animTexture = texture, animData = animData };
        }
    }
}
```

- [ ] **Step 3: Implement SpineMeshBaker**

Extracts the Spine mesh (all visible attachments in default skin) with bone weight encoding.

```csharp
// Assets/UnityScience/Editor/SpineGPUAnimation/SpineMeshBaker.cs
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace UnityScience.Editor.SpineGPUAnimation
{
    public static class SpineMeshBaker
    {
        /// <summary>
        /// Extract a static mesh from a Spine skeleton's default skin in setup pose.
        /// Vertex positions are in setup-pose world space.
        /// Bone weights are encoded in UV2 (boneIdx0, weight0, boneIdx1, weight1)
        /// and UV3 (boneIdx2, weight2, boneIdx3, weight3).
        /// </summary>
        public static Mesh BakeMesh(SkeletonDataAsset skeletonDataAsset)
        {
            SkeletonData skeletonData = skeletonDataAsset.GetSkeletonData(true);
            Skeleton skeleton = new Skeleton(skeletonData);
            skeleton.SetToSetupPose();
            skeleton.UpdateWorldTransform();

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var uv2s = new List<Vector4>(); // bone weights channel 0
            var uv3s = new List<Vector4>(); // bone weights channel 1
            var triangles = new List<int>();

            var drawOrder = skeleton.DrawOrder;
            float zStep = -0.001f; // small z offset per slot for draw order
            for (int s = 0; s < drawOrder.Count; s++)
            {
                Slot slot = drawOrder.Items[s];
                Attachment attachment = slot.Attachment;
                if (attachment == null) continue;

                float zOffset = s * zStep;

                if (attachment is RegionAttachment region)
                {
                    BakeRegionAttachment(region, slot, zOffset,
                        vertices, uvs, uv2s, uv3s, triangles);
                }
                else if (attachment is MeshAttachment mesh)
                {
                    BakeMeshAttachment(mesh, slot, skeleton, zOffset,
                        vertices, uvs, uv2s, uv3s, triangles);
                }
            }

            var result = new Mesh { name = "BakedSpineMesh" };
            result.SetVertices(vertices);
            result.SetUVs(0, uvs);
            result.SetUVs(2, uv2s); // UV2 = TEXCOORD2
            result.SetUVs(3, uv3s); // UV3 = TEXCOORD3
            result.SetTriangles(triangles, 0);
            result.RecalculateBounds();
            return result;
        }

        private static void BakeRegionAttachment(RegionAttachment region, Slot slot,
            float zOffset,
            List<Vector3> vertices, List<Vector2> uvs,
            List<Vector4> uv2s, List<Vector4> uv3s, List<int> triangles)
        {
            int baseVertex = vertices.Count;
            float[] worldVerts = new float[8];
            region.ComputeWorldVertices(slot.Bone, worldVerts, 0, 2);

            int boneIndex = slot.Bone.Data.Index;
            for (int i = 0; i < 4; i++)
            {
                vertices.Add(new Vector3(worldVerts[i * 2], worldVerts[i * 2 + 1], zOffset));
                uv2s.Add(new Vector4(boneIndex, 1f, 0f, 0f)); // single bone, weight=1
                uv3s.Add(Vector4.zero);
            }

            // UVs from RegionAttachment
            float[] regionUVs = region.UVs;
            for (int i = 0; i < 4; i++)
            {
                uvs.Add(new Vector2(regionUVs[i * 2], regionUVs[i * 2 + 1]));
            }

            // Two triangles
            triangles.Add(baseVertex + 0);
            triangles.Add(baseVertex + 1);
            triangles.Add(baseVertex + 2);
            triangles.Add(baseVertex + 2);
            triangles.Add(baseVertex + 3);
            triangles.Add(baseVertex + 0);
        }

        private static void BakeMeshAttachment(MeshAttachment meshAttachment, Slot slot,
            Skeleton skeleton, float zOffset,
            List<Vector3> vertices, List<Vector2> uvs,
            List<Vector4> uv2s, List<Vector4> uv3s, List<int> triangles)
        {
            int vertexCount = meshAttachment.WorldVerticesLength / 2;
            int baseVertex = vertices.Count;

            // Get world positions in setup pose
            float[] worldVerts = new float[meshAttachment.WorldVerticesLength];
            meshAttachment.ComputeWorldVertices(slot, 0, meshAttachment.WorldVerticesLength,
                worldVerts, 0, 2);

            for (int i = 0; i < vertexCount; i++)
            {
                vertices.Add(new Vector3(worldVerts[i * 2], worldVerts[i * 2 + 1], zOffset));
            }

            // UVs
            float[] meshUVs = meshAttachment.UVs;
            for (int i = 0; i < vertexCount; i++)
            {
                uvs.Add(new Vector2(meshUVs[i * 2], meshUVs[i * 2 + 1]));
            }

            // Bone weights
            int[] bones = meshAttachment.Bones;
            if (bones == null)
            {
                // Non-weighted: all vertices belong to slot's bone
                int boneIndex = slot.Bone.Data.Index;
                for (int i = 0; i < vertexCount; i++)
                {
                    uv2s.Add(new Vector4(boneIndex, 1f, 0f, 0f));
                    uv3s.Add(Vector4.zero);
                }
            }
            else
            {
                // Weighted: parse bones/vertices arrays
                float[] verts = meshAttachment.Vertices;
                int vi = 0; // index into bones array
                int wi = 0; // index into vertices array
                for (int i = 0; i < vertexCount; i++)
                {
                    int boneInfluences = bones[vi++];

                    // Collect up to 4 strongest influences
                    var influences = new List<(int boneIdx, float weight)>();
                    for (int j = 0; j < boneInfluences; j++)
                    {
                        int boneIdx = bones[vi++];
                        float localX = verts[wi++];
                        float localY = verts[wi++];
                        float weight = verts[wi++];
                        influences.Add((boneIdx, weight));
                    }

                    // Sort by weight descending, take top 4
                    influences.Sort((a, b) => b.weight.CompareTo(a.weight));

                    // Normalize weights for top 4
                    float totalWeight = 0f;
                    int count = Mathf.Min(influences.Count, 4);
                    for (int j = 0; j < count; j++)
                        totalWeight += influences[j].weight;

                    float invTotal = totalWeight > 0f ? 1f / totalWeight : 0f;

                    float boneIdx0 = 0, w0 = 0;
                    float boneIdx1 = 0, w1 = 0;
                    float boneIdx2 = 0, w2 = 0;
                    float boneIdx3 = 0, w3 = 0;

                    if (count > 0) { boneIdx0 = influences[0].boneIdx; w0 = influences[0].weight * invTotal; }
                    if (count > 1) { boneIdx1 = influences[1].boneIdx; w1 = influences[1].weight * invTotal; }
                    if (count > 2) { boneIdx2 = influences[2].boneIdx; w2 = influences[2].weight * invTotal; }
                    if (count > 3) { boneIdx3 = influences[3].boneIdx; w3 = influences[3].weight * invTotal; }

                    uv2s.Add(new Vector4(boneIdx0, w0, boneIdx1, w1));
                    uv3s.Add(new Vector4(boneIdx2, w2, boneIdx3, w3));
                }
            }

            // Triangles
            int[] meshTriangles = meshAttachment.Triangles;
            for (int i = 0; i < meshTriangles.Length; i++)
            {
                triangles.Add(baseVertex + meshTriangles[i]);
            }
        }
    }
}
```

- [ ] **Step 4: Commit**

```bash
git add Assets/UnityScience/Editor/SpineGPUAnimation/
git commit -m "feat: add Spine bone texture baker and mesh baker (editor-only)"
```

---

### Task 6: SpineGPUAnimationBaker EditorWindow

**Files:**
- Create: `Assets/UnityScience/Editor/SpineGPUAnimation/SpineGPUAnimationBaker.cs`

- [ ] **Step 1: Implement EditorWindow**

```csharp
// Assets/UnityScience/Editor/SpineGPUAnimation/SpineGPUAnimationBaker.cs
using System.Collections.Generic;
using System.IO;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

namespace UnityScience.Editor.SpineGPUAnimation
{
    public class SpineGPUAnimationBaker : EditorWindow
    {
        private SkeletonDataAsset _skeletonDataAsset;
        private int _fps = 30;
        private string _outputPath = "Assets/BakedAnimations";

        // Animation selection
        private List<string> _animNames = new List<string>();
        private List<bool> _animSelected = new List<bool>();

        // Cached
        private SkeletonDataAsset _prevAsset;
        private Vector2 _scrollPos;

        [MenuItem("Tools/UnityScience/Spine GPU Animation Baker")]
        public static void ShowWindow()
        {
            var win = GetWindow<SpineGPUAnimationBaker>("Spine GPU Anim Baker");
            win.minSize = new Vector2(400, 350);
        }

        private void OnGUI()
        {
            DrawSettings();
            DrawAnimationList();
            DrawBakeButton();
        }

        private void DrawSettings()
        {
            EditorGUILayout.LabelField("Settings", EditorStyles.boldLabel);

            _skeletonDataAsset = (SkeletonDataAsset)EditorGUILayout.ObjectField(
                "Skeleton Data Asset", _skeletonDataAsset, typeof(SkeletonDataAsset), false);

            if (_skeletonDataAsset != _prevAsset)
            {
                _prevAsset = _skeletonDataAsset;
                RefreshAnimationList();
            }

            _fps = Mathf.Clamp(EditorGUILayout.IntField("Sample FPS", _fps), 1, 120);

            EditorGUILayout.BeginHorizontal();
            _outputPath = EditorGUILayout.TextField("Output Path", _outputPath);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
            {
                string dir = EditorUtility.OpenFolderPanel("Select Output Directory", _outputPath, "");
                if (!string.IsNullOrEmpty(dir))
                {
                    string projectPath = Application.dataPath;
                    if (dir.StartsWith(projectPath))
                        dir = "Assets" + dir.Substring(projectPath.Length);
                    _outputPath = dir;
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
        }

        private void DrawAnimationList()
        {
            if (_skeletonDataAsset == null) return;

            EditorGUILayout.LabelField("Animations", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select All"))
                for (int i = 0; i < _animSelected.Count; i++) _animSelected[i] = true;
            if (GUILayout.Button("Deselect All"))
                for (int i = 0; i < _animSelected.Count; i++) _animSelected[i] = false;
            EditorGUILayout.EndHorizontal();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.MaxHeight(200));
            for (int i = 0; i < _animNames.Count; i++)
            {
                _animSelected[i] = EditorGUILayout.ToggleLeft(_animNames[i], _animSelected[i]);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);
        }

        private void DrawBakeButton()
        {
            GUI.enabled = _skeletonDataAsset != null && HasSelectedAnimations();
            if (GUILayout.Button("Bake", GUILayout.Height(30)))
            {
                DoBake();
            }
            GUI.enabled = true;
        }

        private void DoBake()
        {
            var selectedAnims = new List<string>();
            for (int i = 0; i < _animNames.Count; i++)
            {
                if (_animSelected[i])
                    selectedAnims.Add(_animNames[i]);
            }

            if (selectedAnims.Count == 0) return;

            string name = _skeletonDataAsset.name;
            string dir = Path.Combine(_outputPath, name);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // Bake bone texture + animation data
            EditorUtility.DisplayProgressBar("Baking", "Baking bone animations...", 0.2f);
            BakeResult result = SpineBoneTextureBaker.Bake(_skeletonDataAsset, selectedAnims, _fps);

            // Bake mesh
            EditorUtility.DisplayProgressBar("Baking", "Extracting mesh...", 0.6f);
            Mesh bakedMesh = SpineMeshBaker.BakeMesh(_skeletonDataAsset);

            // Save assets
            EditorUtility.DisplayProgressBar("Baking", "Saving assets...", 0.8f);

            string texPath = Path.Combine(dir, $"{name}_AnimTex.asset");
            string meshPath = Path.Combine(dir, $"{name}_Mesh.asset");
            string dataPath = Path.Combine(dir, $"{name}_AnimData.asset");
            string matPath = Path.Combine(dir, $"{name}_Mat.mat");

            AssetDatabase.CreateAsset(result.animTexture, texPath);
            AssetDatabase.CreateAsset(bakedMesh, meshPath);
            AssetDatabase.CreateAsset(result.animData, dataPath);

            // Create material with the shader
            var shader = Shader.Find("UnityScience/SpineGPUSkinning");
            if (shader != null)
            {
                var material = new Material(shader);
                material.SetTexture("_AnimTex", result.animTexture);
                // User should assign _MainTex (Spine atlas) manually
                AssetDatabase.CreateAsset(material, matPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.ClearProgressBar();

            EditorUtility.DisplayDialog("Bake Complete",
                $"Baked {selectedAnims.Count} animations ({result.animData.boneCount} bones)\n" +
                $"Texture: {result.animTexture.width}x{result.animTexture.height}\n" +
                $"Output: {dir}/", "OK");
        }

        private void RefreshAnimationList()
        {
            _animNames.Clear();
            _animSelected.Clear();

            if (_skeletonDataAsset == null) return;

            var skeletonData = _skeletonDataAsset.GetSkeletonData(true);
            if (skeletonData == null) return;

            var anims = skeletonData.Animations;
            for (int i = 0; i < anims.Count; i++)
            {
                _animNames.Add(anims.Items[i].Name);
                _animSelected.Add(true);
            }
        }

        private bool HasSelectedAnimations()
        {
            for (int i = 0; i < _animSelected.Count; i++)
            {
                if (_animSelected[i]) return true;
            }
            return false;
        }
    }
}
```

- [ ] **Step 2: Verify the window opens**

In Unity Editor: `Tools > UnityScience > Spine GPU Animation Baker`.
Expected: Window opens, shows settings and empty animation list.

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Editor/SpineGPUAnimation/SpineGPUAnimationBaker.cs
git commit -m "feat: add SpineGPUAnimationBaker EditorWindow"
```

---

## Implementation Notes

### Shader Integration Quick Reference

**Full-package (recommended for most shaders):**
```hlsl
#include "Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimInput.hlsl"

// In vertex shader:
float3 skinnedPos = SpineGPUAnimate(posOS.xyz, uv2, uv3);
```

**Manual control (for custom instancing layouts):**
```hlsl
#include "Assets/UnityScience/Shaders/SpineGPUAnimation/SpineGPUAnimation.hlsl"

// In vertex shader:
float frameRow = CalcFrameRow(myStartFrame, myFrameCount, myNormalizedTime);
float3 skinnedPos = SpineGPUSkin(posOS.xyz, uv2, uv3, frameRow);
```

### Texture Data Semantics

The animation texture stores **relative** bone transforms (`current * setup_inverse`), not absolute world transforms. This means:
- In the setup-pose frame, all bones are identity `(1, 0, 0, 1, 0, 0)`
- Shader directly applies the relative transform to setup-pose vertex positions
- For CPU-side bone attachment, multiply `relative * setup` to recover world transform

### Spine 3.7 API Compatibility

The baking code uses Spine 3.7 API. Key types:
- `Spine.Skeleton`, `Spine.Bone`, `Spine.Slot`
- `Spine.Animation.Apply(skeleton, lastTime, time, loop, events)`
- `Spine.RegionAttachment.ComputeWorldVertices(bone, float[], offset, stride)`
- `Spine.MeshAttachment.ComputeWorldVertices(slot, start, count, float[], offset, stride)`
- `Spine.Unity.SkeletonDataAsset.GetSkeletonData(quiet)`

If the exact API differs in your Spine 3.7 build, adjust method signatures in Tasks 5-6 accordingly.
