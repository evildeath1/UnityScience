# ScreenMirror 屏幕抓取镜面 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 新增独立 Feature `ScreenMirror`，用 URP RendererFeature 在可配置阶段把当前屏幕颜色降采样抓成全局纹理，镜面 Shader 用屏幕空间 UV 采样它（含 UV 偏移、水平镜像插值、法线流动扭曲），WebGL 兼容、一份抓取供多面镜子共享。

**Architecture:** 主 Runtime（references 为空）放纯逻辑 + 组件 + Shader：`ScreenMirrorRegistry`（静态注册表）、`ScreenMirrorSurface`（镜面组件，MaterialPropertyBlock 驱动逐物体参数）、`ScreenMirrorUtil`（降采样计算）、`ScreenMirror.shader`。URP 子 asmdef 放渲染接入：`ScreenMirrorCapturePass`（降采样 Blit cameraColor → 全局纹理）、`ScreenMirrorRendererFeature`（暴露 captureEvent + downsample，无镜面时跳过）。Editor 提供创建菜单；Demos 提供演示场景。

**Tech Stack:** Unity 2022.3.10f1 LTS、URP 14.0.8、HLSL（WebGL：无 Compute/MRT）、NUnit EditMode 测试、MSBuild 编译验证。

**关键约定（必须遵守）：**
- 主 `UnityScience.ScreenMirror` asmdef `references` 必须为空（Feature 独立性硬规则）。
- 所有代码注释、`[Header]`、`[Tooltip]`、`Debug.Log` 用中文。
- 运行时零分配：MaterialPropertyBlock / RTHandle 复用，不在帧循环 `new`。
- 每个 C# / asmdef / shader 文件在 Unity 重新导入后才会生成 `.meta` 与 `.csproj`；**MSBuild 验证前必须切回 Unity 编辑器让其 reimport**（窗口失焦自动触发，或菜单 `Assets > Refresh`）。
- MSBuild 编译命令（预期 `0 个错误`）：
  ```bash
  "/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
  ```
- EditMode 测试命令（需本机 Unity 且无其他 Unity 实例占用工程）：
  ```bash
  unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.ScreenMirror.Tests -testResults results.xml
  ```

---

## File Structure

新建文件：

| 文件 | 职责 |
|---|---|
| `Features/ScreenMirror/Runtime/UnityScience.ScreenMirror.asmdef` | 主 Runtime 程序集，references 为空 |
| `Features/ScreenMirror/Runtime/ScreenMirrorUtil.cs` | `ScreenMirrorDownsample` 枚举 + 降采样尺寸计算 + 全局纹理名常量 |
| `Features/ScreenMirror/Runtime/ScreenMirrorRegistry.cs` | 活跃镜面静态注册表 |
| `Features/ScreenMirror/Runtime/ScreenMirrorSurface.cs` | 镜面组件：注册 + MaterialPropertyBlock 逐物体参数 |
| `Features/ScreenMirror/Runtime/Shaders/ScreenMirror.shader` | 透明镜面 Shader，采样全局抓屏纹理 |
| `Features/ScreenMirror/URP/Runtime/UnityScience.ScreenMirror.URP.asmdef` | URP 子程序集（隔离 URP 依赖） |
| `Features/ScreenMirror/URP/Runtime/ScreenMirrorCapturePass.cs` | 降采样抓屏 → 全局纹理 |
| `Features/ScreenMirror/URP/Runtime/ScreenMirrorRendererFeature.cs` | RendererFeature，暴露配置、无镜面跳过 |
| `Features/ScreenMirror/Editor/UnityScience.ScreenMirror.Editor.asmdef` | Editor 程序集 |
| `Features/ScreenMirror/Editor/ScreenMirrorMenu.cs` | Tools 菜单：一键建镜面 Quad |
| `Features/ScreenMirror/Tests/UnityScience.ScreenMirror.Tests.asmdef` | 测试程序集 |
| `Features/ScreenMirror/Tests/ScreenMirrorTests.cs` | EditMode 测试 |
| `Features/ScreenMirror/README.md` | 自包含使用说明 |
| `Demos/Runtime/ScreenMirrorDemoController.cs` | 演示控制器：旋转物体 + OnGUI 调参 |

修改文件：

| 文件 | 修改 |
|---|---|
| `Demos/Runtime/UnityScience.Demos.asmdef` | references 增加 `UnityScience.ScreenMirror` |
| `Demos/Editor/UnityScience.Demos.Editor.asmdef` | references 增加 `UnityScience.ScreenMirror` |
| `Demos/Editor/SceneBuilder.cs` | 增加 `BuildScreenMirrorScene` + `WarnIfScreenMirrorRendererFeatureMissing` |
| `CLAUDE.md` | Feature 概览 / asmdef 清单补 ScreenMirror 条目 |

---

## Task 1: 脚手架 —— 目录与四个 asmdef

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/Runtime/UnityScience.ScreenMirror.asmdef`
- Create: `Assets/UnityScience/Features/ScreenMirror/URP/Runtime/UnityScience.ScreenMirror.URP.asmdef`
- Create: `Assets/UnityScience/Features/ScreenMirror/Editor/UnityScience.ScreenMirror.Editor.asmdef`
- Create: `Assets/UnityScience/Features/ScreenMirror/Tests/UnityScience.ScreenMirror.Tests.asmdef`

- [ ] **Step 1: 创建主 Runtime asmdef（references 为空）**

`Assets/UnityScience/Features/ScreenMirror/Runtime/UnityScience.ScreenMirror.asmdef`：
```json
{
    "name": "UnityScience.ScreenMirror",
    "rootNamespace": "",
    "references": [],
    "includePlatforms": [],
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

- [ ] **Step 2: 创建 URP 子 asmdef**

`Assets/UnityScience/Features/ScreenMirror/URP/Runtime/UnityScience.ScreenMirror.URP.asmdef`：
```json
{
    "name": "UnityScience.ScreenMirror.URP",
    "rootNamespace": "",
    "references": [
        "UnityScience.ScreenMirror",
        "Unity.RenderPipelines.Universal.Runtime",
        "Unity.RenderPipelines.Core.Runtime"
    ],
    "includePlatforms": [],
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

- [ ] **Step 3: 创建 Editor asmdef**

`Assets/UnityScience/Features/ScreenMirror/Editor/UnityScience.ScreenMirror.Editor.asmdef`：
```json
{
    "name": "UnityScience.ScreenMirror.Editor",
    "rootNamespace": "",
    "references": [
        "UnityScience.ScreenMirror"
    ],
    "includePlatforms": [
        "Editor"
    ],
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

- [ ] **Step 4: 创建 Tests asmdef**

`Assets/UnityScience/Features/ScreenMirror/Tests/UnityScience.ScreenMirror.Tests.asmdef`：
```json
{
    "name": "UnityScience.ScreenMirror.Tests",
    "rootNamespace": "",
    "references": [
        "UnityScience.ScreenMirror",
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 5: 切回 Unity 重新导入，确认无程序集错误**

切到 Unity 编辑器（窗口失焦触发 reimport）。预期：Console 无编译错误（此时四个程序集都为空，仅结构）。

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror
git commit -m "feat(ScreenMirror): 脚手架目录与四个 asmdef"
```

---

## Task 2: ScreenMirrorUtil —— 降采样计算（TDD）

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs`
- Create: `Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorUtil.cs`

- [ ] **Step 1: 写失败测试**

`Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs`：
```csharp
using NUnit.Framework;

/// <summary>
/// ScreenMirror EditMode 测试：降采样尺寸计算 + 注册表去重。
/// </summary>
public class ScreenMirrorTests
{
    [Test]
    public void CalcDownsampledSize_Full_ReturnsSameSize()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1920, 1080, ScreenMirrorDownsample.Full,
            out int w, out int h);
        Assert.AreEqual(1920, w);
        Assert.AreEqual(1080, h);
    }

    [Test]
    public void CalcDownsampledSize_Half_HalvesSize()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1920, 1080, ScreenMirrorDownsample.Half,
            out int w, out int h);
        Assert.AreEqual(960, w);
        Assert.AreEqual(540, h);
    }

    [Test]
    public void CalcDownsampledSize_Quarter_QuartersSize()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1920, 1080, ScreenMirrorDownsample.Quarter,
            out int w, out int h);
        Assert.AreEqual(480, w);
        Assert.AreEqual(270, h);
    }

    [Test]
    public void CalcDownsampledSize_NeverReturnsZero()
    {
        ScreenMirrorUtil.CalcDownsampledSize(1, 1, ScreenMirrorDownsample.Quarter,
            out int w, out int h);
        Assert.AreEqual(1, w);
        Assert.AreEqual(1, h);
    }
}
```

- [ ] **Step 2: 切回 Unity reimport，运行测试验证失败**

Run: `unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.ScreenMirror.Tests -testResults results.xml`
Expected: 编译失败（`ScreenMirrorUtil` / `ScreenMirrorDownsample` 未定义）。若无 Unity CLI，可改用 MSBuild 确认 `ScreenMirrorTests.cs` 因符号缺失报 `error CS`。

- [ ] **Step 3: 写实现**

`Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorUtil.cs`：
```csharp
using UnityEngine;

/// <summary>
/// ScreenMirror 抓屏纹理降采样档。枚举值即"屏幕尺寸的除数"：Full=1、Half=2、Quarter=4。
/// </summary>
public enum ScreenMirrorDownsample
{
    Full = 1,
    Half = 2,
    Quarter = 4,
}

/// <summary>
/// ScreenMirror 与 URP 无关的纯逻辑工具，放在主 Runtime（references 为空），
/// 供 URP 子 asmdef 的抓屏 Pass 调用，同时可被 EditMode 测试覆盖。
/// </summary>
public static class ScreenMirrorUtil
{
    /// <summary>镜面 Shader 采样的全局抓屏纹理名。</summary>
    public const string GlobalTextureName = "_ScreenMirrorTex";

    /// <summary>镜面 Shader 用的全局 texel size 向量名（xy=1/宽高，zw=宽高）。</summary>
    public const string GlobalTexelSizeName = "_ScreenMirrorTexelSize";

    /// <summary>
    /// 按降采样档计算抓屏 RT 的宽高。结果至少为 1，避免 0 尺寸 RT。
    /// </summary>
    public static void CalcDownsampledSize(int srcWidth, int srcHeight, ScreenMirrorDownsample mode,
        out int width, out int height)
    {
        int div = Mathf.Max(1, (int)mode);
        width = Mathf.Max(1, srcWidth / div);
        height = Mathf.Max(1, srcHeight / div);
    }
}
```

- [ ] **Step 4: 切回 Unity reimport，运行测试验证通过**

Run: `unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.ScreenMirror.Tests -testResults results.xml`
Expected: 4 个 `CalcDownsampledSize_*` 测试 PASS。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorUtil.cs Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs
git commit -m "feat(ScreenMirror): 降采样尺寸计算 + 测试"
```

---

## Task 3: ScreenMirrorRegistry —— 活跃镜面注册表（TDD）

**Files:**
- Modify: `Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs`（追加注册表测试）
- Create: `Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorRegistry.cs`

> 注：`ScreenMirrorSurface` 在 Task 4 才实现。本任务的注册表测试依赖 `ScreenMirrorSurface` 类型存在，因此**先在 Task 4 创建 `ScreenMirrorSurface` 的最小骨架，再回填**会更顺；但为保持 TDD，这里用 `null` + 计数验证去重逻辑，不依赖真实 Surface 实例。

- [ ] **Step 1: 追加失败测试**

在 `ScreenMirrorTests.cs` 末尾（类内）追加：
```csharp
    [SetUp]
    public void ClearRegistry()
    {
        ScreenMirrorRegistry.Surfaces.Clear();
    }

    [Test]
    public void Registry_RegisterNull_Ignored()
    {
        ScreenMirrorRegistry.Register(null);
        Assert.AreEqual(0, ScreenMirrorRegistry.Count);
    }

    [Test]
    public void Registry_StartsEmpty()
    {
        Assert.AreEqual(0, ScreenMirrorRegistry.Count);
    }
```

- [ ] **Step 2: 运行测试验证失败**

Run: `unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.ScreenMirror.Tests -testResults results.xml`
Expected: 编译失败（`ScreenMirrorRegistry` 未定义）。

- [ ] **Step 3: 写实现**

`Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorRegistry.cs`：
```csharp
using System.Collections.Generic;

/// <summary>
/// ScreenMirrorSurface 注册中介：让 URP 子 asmdef 的 RendererFeature 在不引用组件实现细节的前提下，
/// 判断"当前是否有活跃镜面"（Count），从而决定是否抓屏。
/// 放在主 Runtime、不依赖 URP，保持 UnityScience.ScreenMirror 的 references 为空（Feature 独立性硬规则）。
/// Surface.OnEnable/OnDisable 自行 Register/Unregister。
/// </summary>
public static class ScreenMirrorRegistry
{
    public static readonly List<ScreenMirrorSurface> Surfaces = new List<ScreenMirrorSurface>();

    public static int Count => Surfaces.Count;

    public static void Register(ScreenMirrorSurface s)
    {
        if (s == null) return;
        if (!Surfaces.Contains(s)) Surfaces.Add(s);
    }

    public static void Unregister(ScreenMirrorSurface s)
    {
        if (s == null) return;
        Surfaces.Remove(s);
    }
}
```

> 此文件引用了 `ScreenMirrorSurface` 类型。它在 Task 4 创建。**本任务编译会因 `ScreenMirrorSurface` 未定义而失败**，这是预期——Task 4 完成后整体编译通过。若希望每步可编译，可调换：先做 Task 4 的 Step（创建 `ScreenMirrorSurface`），再做本任务。执行者按需调整顺序，最终两者都到位即可。

- [ ] **Step 4: Commit（与 Task 4 合并验证）**

```bash
git add Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorRegistry.cs Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs
git commit -m "feat(ScreenMirror): 活跃镜面注册表 + 测试"
```

---

## Task 4: ScreenMirrorSurface —— 镜面组件

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorSurface.cs`
- Modify: `Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs`（追加组件注册测试）

- [ ] **Step 1: 写实现**

`Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorSurface.cs`：
```csharp
using UnityEngine;

/// <summary>
/// 镜面物体组件：挂在带 Renderer 的物体上（任意 mesh 均可）。职责：
/// 1) OnEnable/OnDisable 注册/注销到 ScreenMirrorRegistry，让 RendererFeature 知道是否需要抓屏。
/// 2) 用 MaterialPropertyBlock 驱动逐物体参数，使多面镜子共用同一材质也能各不相同。
/// 配合 UnityScience/ScreenMirror 材质使用；该材质采样全局纹理 _ScreenMirrorTex。
/// 注意：不要求 Renderer 存在也能注册（无 Renderer 时仅跳过 MPB 写入），便于纯逻辑测试。
/// </summary>
public class ScreenMirrorSurface : MonoBehaviour
{
    [Header("屏幕空间映射")]
    [Tooltip("屏幕空间 UV 偏移")]
    public Vector2 uvOffset = Vector2.zero;

    [Range(0f, 1f)]
    [Tooltip("水平镜像插值：0=直采(透视) / 1=左右翻转(镜像)")]
    public float flipBlend = 0f;

    [Header("扭曲（法线流动）")]
    [Tooltip("法线扭曲强度，0 = 纯净镜面")]
    public float distortStrength = 0f;

    [Tooltip("法线贴图流动速度（UV/秒）")]
    public Vector2 flowSpeed = Vector2.zero;

    [Tooltip("流动法线贴图（扭曲源）；留空则不扭曲")]
    public Texture normalMap;

    [Header("着色")]
    [Tooltip("镜面着色 / 不透明度")]
    public Color tint = Color.white;

    // Shader 属性 ID（静态缓存，避免每帧字符串查找）
    private static readonly int IdUVOffset = Shader.PropertyToID("_UVOffset");
    private static readonly int IdFlipBlend = Shader.PropertyToID("_FlipBlend");
    private static readonly int IdDistortStrength = Shader.PropertyToID("_DistortStrength");
    private static readonly int IdFlowSpeed = Shader.PropertyToID("_FlowSpeed");
    private static readonly int IdNormalMap = Shader.PropertyToID("_NormalMap");
    private static readonly int IdTint = Shader.PropertyToID("_Tint");

    private Renderer cachedRenderer;
    private MaterialPropertyBlock mpb;

    private void OnEnable()
    {
        ScreenMirrorRegistry.Register(this);
        Apply();
    }

    private void OnDisable()
    {
        ScreenMirrorRegistry.Unregister(this);
    }

    private void OnValidate()
    {
        // 编辑器下调参实时生效
        Apply();
    }

    /// <summary>把当前参数写入 MaterialPropertyBlock。运行时改参数后调用以刷新。</summary>
    public void Apply()
    {
        if (cachedRenderer == null) cachedRenderer = GetComponent<Renderer>();
        if (cachedRenderer == null) return;          // 无 Renderer（如纯测试对象）跳过
        if (mpb == null) mpb = new MaterialPropertyBlock();

        cachedRenderer.GetPropertyBlock(mpb);
        mpb.SetVector(IdUVOffset, uvOffset);
        mpb.SetFloat(IdFlipBlend, flipBlend);
        mpb.SetFloat(IdDistortStrength, distortStrength);
        mpb.SetVector(IdFlowSpeed, flowSpeed);
        if (normalMap != null) mpb.SetTexture(IdNormalMap, normalMap);
        mpb.SetColor(IdTint, tint);
        cachedRenderer.SetPropertyBlock(mpb);
    }
}
```

- [ ] **Step 2: 追加组件注册测试**

在 `ScreenMirrorTests.cs` 类内追加：
```csharp
    [Test]
    public void Registry_ComponentRegistersOnEnable_AndDedupes()
    {
        var go = new GameObject("MirrorTest");
        var surface = go.AddComponent<ScreenMirrorSurface>(); // OnEnable 自动注册一次
        Assert.AreEqual(1, ScreenMirrorRegistry.Count);

        ScreenMirrorRegistry.Register(surface);               // 重复注册被去重
        Assert.AreEqual(1, ScreenMirrorRegistry.Count);

        ScreenMirrorRegistry.Unregister(surface);
        Assert.AreEqual(0, ScreenMirrorRegistry.Count);

        Object.DestroyImmediate(go);
    }
```

- [ ] **Step 3: 切回 Unity reimport，运行测试验证通过**

Run: `unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.ScreenMirror.Tests -testResults results.xml`
Expected: 全部测试 PASS（含 Task 2/3 的）。

- [ ] **Step 4: MSBuild 验证编译**

Run:
```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```
Expected: `0 个错误`。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/Runtime/ScreenMirrorSurface.cs Assets/UnityScience/Features/ScreenMirror/Tests/ScreenMirrorTests.cs
git commit -m "feat(ScreenMirror): 镜面组件 ScreenMirrorSurface + 注册测试"
```

---

## Task 5: ScreenMirror.shader —— 镜面 Shader

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/Runtime/Shaders/ScreenMirror.shader`

- [ ] **Step 1: 写 Shader**

`Assets/UnityScience/Features/ScreenMirror/Runtime/Shaders/ScreenMirror.shader`：
```hlsl
Shader "UnityScience/ScreenMirror"
{
    Properties
    {
        _UVOffset        ("UV Offset (screen-space)", Vector) = (0,0,0,0)
        _FlipBlend       ("Flip Blend (0 direct / 1 mirror)", Range(0,1)) = 0
        _DistortStrength ("Distort Strength", Float) = 0
        _FlowSpeed       ("Flow Speed (uv/s)", Vector) = (0,0,0,0)
        _NormalMap       ("Flow Normal Map", 2D) = "bump" {}
        _NormalTiling    ("Normal Tiling", Vector) = (1,1,0,0)
        _Tint            ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Transparent"
            "Queue"          = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector"= "True"
        }

        Pass
        {
            Name "ScreenMirror"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 全局抓屏纹理（由 ScreenMirrorCapturePass 注入）
            TEXTURE2D(_ScreenMirrorTex);
            SAMPLER(sampler_ScreenMirrorTex);
            float4 _ScreenMirrorTexelSize;   // 全局：xy=1/宽高，zw=宽高

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            // 逐物体参数（MaterialPropertyBlock 覆盖）
            CBUFFER_START(UnityPerMaterial)
                float4 _UVOffset;
                float  _FlipBlend;
                float  _DistortStrength;
                float4 _FlowSpeed;
                float4 _NormalTiling;
                float4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
                float2 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(wp);
                o.screenPos  = ComputeScreenPos(o.positionCS);
                o.uv         = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 屏幕空间 UV（透视除法）
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // 法线贴图流动扭曲
                float2 nuv = i.uv * _NormalTiling.xy + _Time.y * _FlowSpeed.xy;
                float3 nrm = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, nuv));
                screenUV += nrm.xy * _DistortStrength * _ScreenMirrorTexelSize.xy;

                // 手动 UV 偏移
                screenUV += _UVOffset.xy;

                // 直采 vs 水平翻转，按 FlipBlend 插值
                float2 directUV = screenUV;
                float2 flipUV   = float2(1.0 - screenUV.x, screenUV.y);
                half4 colD = SAMPLE_TEXTURE2D(_ScreenMirrorTex, sampler_ScreenMirrorTex, directUV);
                half4 colF = SAMPLE_TEXTURE2D(_ScreenMirrorTex, sampler_ScreenMirrorTex, flipUV);
                half4 col  = lerp(colD, colF, _FlipBlend);

                col *= _Tint;
                return col;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
```

- [ ] **Step 2: 切回 Unity reimport，确认 Shader 无编译错误**

切到 Unity，在 Project 选中 `ScreenMirror.shader`，Inspector 顶部不应有红色错误。Console 无 shader error。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/Runtime/Shaders/ScreenMirror.shader
git commit -m "feat(ScreenMirror): 镜面 Shader（屏幕空间UV + 翻转插值 + 法线流动扭曲）"
```

---

## Task 6: ScreenMirrorCapturePass —— 降采样抓屏 Pass

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/URP/Runtime/ScreenMirrorCapturePass.cs`

- [ ] **Step 1: 写实现**

`Assets/UnityScience/Features/ScreenMirror/URP/Runtime/ScreenMirrorCapturePass.cs`：
```csharp
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 在配置的 RenderPassEvent 阶段把 cameraColor 降采样 Blit 到一张 RT，
/// 并用 SetGlobalTexture 注入为 _ScreenMirrorTex，供镜面 Shader 屏幕空间采样。
/// 仅主屏 Game 相机执行；无活跃镜面时由 RendererFeature 跳过 enqueue。
/// 一份抓取供任意多面镜子共享（N 面镜子仍只抓一次）。
/// </summary>
public class ScreenMirrorCapturePass : ScriptableRenderPass
{
    private RTHandle cameraColor;
    private RTHandle grab;
    private ScreenMirrorDownsample downsample = ScreenMirrorDownsample.Half;
    private int grabWidth = 1;
    private int grabHeight = 1;

    private static readonly int GrabId = Shader.PropertyToID(ScreenMirrorUtil.GlobalTextureName);
    private static readonly int TexelId = Shader.PropertyToID(ScreenMirrorUtil.GlobalTexelSizeName);

    public void Setup(ScreenMirrorDownsample mode)
    {
        downsample = mode;
    }

    public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
    {
        var desc = renderingData.cameraData.cameraTargetDescriptor;
        ScreenMirrorUtil.CalcDownsampledSize(desc.width, desc.height, downsample,
            out grabWidth, out grabHeight);
        desc.width = grabWidth;
        desc.height = grabHeight;
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;   // 抓屏目标单采样，Blit 顺带解析 MSAA
        RenderingUtils.ReAllocateIfNeeded(
            ref grab, desc,
            FilterMode.Bilinear, TextureWrapMode.Clamp,
            name: "_ScreenMirrorTex");

        cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
    }

    public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType != CameraType.Game) return;
        // RT 相机（minimap / portal 等）视角与主屏不一致，跳过
        if (renderingData.cameraData.camera.targetTexture != null) return;
        if (ScreenMirrorRegistry.Count == 0) return;
        if (cameraColor == null || grab == null) return;

        CommandBuffer cmd = CommandBufferPool.Get("ScreenMirror Capture");
        Blitter.BlitCameraTexture(cmd, cameraColor, grab);
        cmd.SetGlobalTexture(GrabId, grab.nameID);
        cmd.SetGlobalVector(TexelId, new Vector4(
            1f / grabWidth, 1f / grabHeight, grabWidth, grabHeight));
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
    }

    public void Cleanup()
    {
        grab?.Release();
        grab = null;
    }
}
```

- [ ] **Step 2: 切回 Unity reimport（暂不验证整体，RendererFeature 在 Task 7）**

切到 Unity 让其编译 URP 子程序集。预期：`ScreenMirrorCapturePass` 编译通过（仅类，未被使用不报错）。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/URP/Runtime/ScreenMirrorCapturePass.cs
git commit -m "feat(ScreenMirror): 降采样抓屏 RenderPass"
```

---

## Task 7: ScreenMirrorRendererFeature —— URP 接入

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/URP/Runtime/ScreenMirrorRendererFeature.cs`

- [ ] **Step 1: 写实现**

`Assets/UnityScience/Features/ScreenMirror/URP/Runtime/ScreenMirrorRendererFeature.cs`：
```csharp
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// URP 接入：在配置阶段把当前屏幕颜色降采样抓成全局纹理 _ScreenMirrorTex，供镜面 Shader 采样。
/// 使用方式：打开 UniversalRendererData → Add Renderer Feature → ScreenMirrorRendererFeature。
/// 主 ScreenMirror Runtime 通过 ScreenMirrorRegistry 暴露活跃镜面数，不直接依赖此 asmdef。
/// 无活跃镜面时直接 return，零额外开销。
/// </summary>
public class ScreenMirrorRendererFeature : ScriptableRendererFeature
{
    [Tooltip("在哪个阶段抓取屏幕颜色。镜面物体的渲染阶段必须晚于此，否则会自照反馈。")]
    public RenderPassEvent captureEvent = RenderPassEvent.AfterRenderingOpaques;

    [Tooltip("抓屏纹理降采样档：Full=1x / Half=0.5x / Quarter=0.25x")]
    public ScreenMirrorDownsample downsample = ScreenMirrorDownsample.Half;

    private ScreenMirrorCapturePass pass;

    public override void Create()
    {
        pass = new ScreenMirrorCapturePass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        // 无活跃镜面 → 零开销
        if (ScreenMirrorRegistry.Count == 0) return;
        // 只在 Game 相机抓取，避免 SceneView/Preview 视角错位
        if (renderingData.cameraData.cameraType != CameraType.Game) return;

        pass.renderPassEvent = captureEvent;
        pass.Setup(downsample);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        pass?.Cleanup();
    }
}
```

- [ ] **Step 2: 切回 Unity reimport，MSBuild 验证全量编译**

Run:
```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```
Expected: `0 个错误`。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/URP/Runtime/ScreenMirrorRendererFeature.cs
git commit -m "feat(ScreenMirror): URP RendererFeature 接入"
```

---

## Task 8: Editor 菜单 —— 一键创建镜面 Quad

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/Editor/ScreenMirrorMenu.cs`

- [ ] **Step 1: 写实现**

`Assets/UnityScience/Features/ScreenMirror/Editor/ScreenMirrorMenu.cs`：
```csharp
using UnityEditor;
using UnityEngine;

/// <summary>
/// ScreenMirror 编辑器辅助：一键创建带 UnityScience/ScreenMirror 材质 + ScreenMirrorSurface 组件的镜面物体。
/// 菜单：Tools > UnityScience > Screen Mirror > Create Mirror Quad
/// </summary>
public static class ScreenMirrorMenu
{
    private const string MaterialDir = "Assets/UnityScience/Demos/Configs";

    [MenuItem("Tools/UnityScience/Screen Mirror/Create Mirror Quad")]
    public static void CreateMirrorQuad()
    {
        var shader = Shader.Find("UnityScience/ScreenMirror");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("缺少 Shader",
                "找不到 Shader \"UnityScience/ScreenMirror\"，请确认 ScreenMirror Feature 已导入。", "好的");
            return;
        }

        var mat = GetOrCreateMaterial(shader);

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "ScreenMirror";
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.AddComponent<ScreenMirrorSurface>();

        Selection.activeGameObject = go;
        Undo.RegisterCreatedObjectUndo(go, "Create Screen Mirror Quad");

        EditorUtility.DisplayDialog("提示",
            "已创建镜面 Quad。\n\n请确认 URP 的 UniversalRendererData 上已 Add Renderer Feature → ScreenMirrorRendererFeature，否则镜面不会显示。",
            "好的");
    }

    private static Material GetOrCreateMaterial(Shader shader)
    {
        if (!AssetDatabase.IsValidFolder(MaterialDir))
            System.IO.Directory.CreateDirectory(MaterialDir);
        string path = $"{MaterialDir}/ScreenMirror.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var mat = new Material(shader) { name = "ScreenMirror" };
        AssetDatabase.CreateAsset(mat, path);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
```

- [ ] **Step 2: 切回 Unity reimport，MSBuild 验证编译**

Run:
```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```
Expected: `0 个错误`。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/Editor/ScreenMirrorMenu.cs
git commit -m "feat(ScreenMirror): Editor 创建镜面 Quad 菜单"
```

---

## Task 9: Demos 集成 —— 演示控制器 + 场景构建器

**Files:**
- Create: `Assets/UnityScience/Demos/Runtime/ScreenMirrorDemoController.cs`
- Modify: `Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef`
- Modify: `Assets/UnityScience/Demos/Editor/UnityScience.Demos.Editor.asmdef`
- Modify: `Assets/UnityScience/Demos/Editor/SceneBuilder.cs`

- [ ] **Step 1: 写演示控制器**

`Assets/UnityScience/Demos/Runtime/ScreenMirrorDemoController.cs`：
```csharp
using UnityEngine;

/// <summary>
/// ScreenMirror 演示控制器：旋转一组物体让镜面有动态内容，并用 OnGUI 滑块实时调镜面参数。
/// </summary>
public class ScreenMirrorDemoController : MonoBehaviour
{
    [Tooltip("要旋转的物体")]
    public Transform[] spinners;

    [Tooltip("旋转速度（度/秒）")]
    public float spinSpeed = 60f;

    [Tooltip("被演示调参的镜面")]
    public ScreenMirrorSurface mirror;

    private void Update()
    {
        if (spinners == null) return;
        for (int i = 0; i < spinners.Length; i++)
        {
            if (spinners[i] != null)
                spinners[i].Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }
    }

    private void OnGUI()
    {
        if (mirror == null) return;
        GUILayout.BeginArea(new Rect(10, 10, 300, 130), GUI.skin.box);
        GUILayout.Label("ScreenMirror 演示");
        GUILayout.Label($"FlipBlend（透视↔镜像）: {mirror.flipBlend:F2}");
        mirror.flipBlend = GUILayout.HorizontalSlider(mirror.flipBlend, 0f, 1f);
        GUILayout.Label($"DistortStrength（扭曲）: {mirror.distortStrength:F2}");
        mirror.distortStrength = GUILayout.HorizontalSlider(mirror.distortStrength, 0f, 20f);
        mirror.Apply();
        GUILayout.EndArea();
    }
}
```

- [ ] **Step 2: 给 Demos.asmdef 增加引用**

修改 `Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef`，在 `references` 数组末尾加一项 `"UnityScience.ScreenMirror"`，结果为：
```json
{
    "name": "UnityScience.Demos",
    "rootNamespace": "",
    "references": [
        "UnityScience.EntityFramework",
        "UnityScience.Light2D",
        "UnityScience.SpineGPUAnimation",
        "UnityScience.SDFFrameBlend",
        "UnityScience.DynamicAvoidance",
        "UnityScience.FogOfWar",
        "UnityScience.ScreenMirror"
    ],
    "includePlatforms": [],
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

- [ ] **Step 3: 给 Demos.Editor.asmdef 增加引用**

修改 `Assets/UnityScience/Demos/Editor/UnityScience.Demos.Editor.asmdef`，在 `references` 数组末尾加一项 `"UnityScience.ScreenMirror"`，结果为：
```json
{
    "name": "UnityScience.Demos.Editor",
    "rootNamespace": "",
    "references": [
        "UnityScience.Demos",
        "UnityScience.EntityFramework",
        "UnityScience.Light2D",
        "UnityScience.SpineGPUAnimation",
        "UnityScience.SDFFrameBlend",
        "UnityScience.DynamicAvoidance",
        "UnityScience.FogOfWar",
        "UnityScience.FogOfWar.Editor",
        "UnityScience.ScreenMirror"
    ],
    "includePlatforms": [
        "Editor"
    ],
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

- [ ] **Step 4: 在 SceneBuilder.cs 增加场景构建方法**

在 `Assets/UnityScience/Demos/Editor/SceneBuilder.cs` 的 `SceneBuilder` 类内（任意现有 `[MenuItem]` 方法之后、辅助方法 `CreateCleanScene` 之前）插入以下两个方法：
```csharp
    // =========================================================
    //  ScreenMirror 屏幕抓取镜面演示场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/Screen Mirror 镜面 (Screen-grab Mirror)")]
    public static void BuildScreenMirrorScene()
    {
        var scene = CreateCleanScene("ScreenMirrorDemo");

        // 透视相机（镜面需要 3D 视角才直观）
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = false;
        cam.fieldOfView = 60f;
        cam.transform.position = new Vector3(0f, 2.5f, -7f);
        cam.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.12f, 1f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        // 方向光
        var lightGo = new GameObject("Directional Light");
        SceneManager.MoveGameObjectToScene(lightGo, scene);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 地面
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        SceneManager.MoveGameObjectToScene(floor, scene);
        floor.name = "Floor";
        floor.transform.position = new Vector3(0f, -1f, 0f);

        // 旋转 Cube 群（给镜面提供动态内容）
        var spinners = new System.Collections.Generic.List<Transform>();
        Color[] cols = { Color.red, Color.green, Color.cyan, Color.yellow };
        var litShader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i = 0; i < 4; i++)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(cube, scene);
            cube.name = $"Spinner_{i}";
            cube.transform.position = new Vector3(-3f + i * 2f, 0f, 1.5f);
            if (litShader != null)
            {
                var m = new Material(litShader);
                m.color = cols[i];
                cube.GetComponent<Renderer>().sharedMaterial = m;
            }
            spinners.Add(cube.transform);
        }

        // 镜面材质
        var mirrorShader = Shader.Find("UnityScience/ScreenMirror");
        Material mirrorMat = null;
        if (mirrorShader != null)
            mirrorMat = new Material(mirrorShader) { name = "ScreenMirror" };
        else
            Debug.LogWarning("[SceneBuilder] 找不到 Shader UnityScience/ScreenMirror，镜面将使用默认材质。");

        // 镜面 Quad（竖直，置于物体后方，FlipBlend=1 像镜子）
        var mirrorQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        SceneManager.MoveGameObjectToScene(mirrorQuad, scene);
        mirrorQuad.name = "MirrorQuad";
        mirrorQuad.transform.position = new Vector3(0f, 0.5f, 3.5f);
        mirrorQuad.transform.localScale = new Vector3(5f, 3f, 1f);
        if (mirrorMat != null) mirrorQuad.GetComponent<Renderer>().sharedMaterial = mirrorMat;
        var quadSurface = mirrorQuad.AddComponent<ScreenMirrorSurface>();
        quadSurface.flipBlend = 1f;
        quadSurface.tint = Color.white;

        // 镜面球
        var mirrorSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        SceneManager.MoveGameObjectToScene(mirrorSphere, scene);
        mirrorSphere.name = "MirrorSphere";
        mirrorSphere.transform.position = new Vector3(3.5f, 0.2f, 0.5f);
        if (mirrorMat != null) mirrorSphere.GetComponent<Renderer>().sharedMaterial = mirrorMat;
        mirrorSphere.AddComponent<ScreenMirrorSurface>();

        // 演示控制器
        var ctrlGo = new GameObject("ScreenMirrorDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<ScreenMirrorDemoController>();
        ctrl.spinners = spinners.ToArray();
        ctrl.mirror = quadSurface;

        WarnIfScreenMirrorRendererFeatureMissing();
        FinishScene(scene, "ScreenMirrorDemo");
    }

    private static void WarnIfScreenMirrorRendererFeatureMissing()
    {
        bool found = false;
        string[] guids = AssetDatabase.FindAssets("t:ScriptableRendererData");
        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.ScriptableObject>(path);
            if (asset == null) continue;
            var so = new SerializedObject(asset);
            var features = so.FindProperty("m_RendererFeatures");
            if (features == null || !features.isArray) continue;
            for (int i = 0; i < features.arraySize; i++)
            {
                var elem = features.GetArrayElementAtIndex(i);
                if (elem == null || elem.objectReferenceValue == null) continue;
                if (elem.objectReferenceValue.GetType().Name == "ScreenMirrorRendererFeature")
                {
                    found = true;
                    break;
                }
            }
            if (found) break;
        }

        if (!found)
        {
            EditorUtility.DisplayDialog(
                "ScreenMirror 需要 RendererFeature 注册",
                "ScreenMirrorDemo 场景已创建，但当前项目的 URP RendererData 上未检测到 ScreenMirrorRendererFeature。\n\n" +
                "缺失 Feature 时不会抓屏，镜面将显示为空/默认色。\n\n" +
                "请在 Project 中定位 UniversalRendererData 资产 → Inspector → Add Renderer Feature → Screen Mirror Renderer Feature。",
                "好的");
            Debug.LogWarning("[SceneBuilder] ScreenMirrorDemo 缺少 ScreenMirrorRendererFeature 注册，镜面不会显示。请在 URP RendererData 上 Add Renderer Feature。");
        }
    }
```

- [ ] **Step 5: 切回 Unity reimport，MSBuild 验证编译**

Run:
```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```
Expected: `0 个错误`。

- [ ] **Step 6: 运行验证（手动，需 Unity）**

1. 菜单 `Tools > UnityScience > Scene Builder > Screen Mirror 镜面`。
2. 弹窗提示添加 RendererFeature → 打开 `Assets/Settings` 下的 UniversalRendererData → Add Renderer Feature → `Screen Mirror Renderer Feature`。
3. 进入 Play：镜面 Quad/球上出现旋转 Cube 的画面；左上 GUI 拖 `FlipBlend` 0↔1 看透视/镜像切换、拖 `DistortStrength` 看水波扭曲。

- [ ] **Step 7: Commit**

```bash
git add Assets/UnityScience/Demos/Runtime/ScreenMirrorDemoController.cs Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef Assets/UnityScience/Demos/Editor/UnityScience.Demos.Editor.asmdef Assets/UnityScience/Demos/Editor/SceneBuilder.cs
git commit -m "feat(ScreenMirror): Demos 演示控制器 + 场景构建器"
```

---

## Task 10: README + CLAUDE.md 文档

**Files:**
- Create: `Assets/UnityScience/Features/ScreenMirror/README.md`
- Modify: `CLAUDE.md`

- [ ] **Step 1: 写 README**

`Assets/UnityScience/Features/ScreenMirror/README.md`：
````markdown
# ScreenMirror（屏幕抓取镜面）

把当前屏幕已渲染的颜色 buffer 显示在任意模型表面，呈现"类似镜面"的观感。屏幕抓取投影方案，WebGL 兼容、性能优秀。

## 原理

URP RendererFeature 在可配置阶段把 cameraColor 降采样 Blit 到一张全局纹理 `_ScreenMirrorTex`，镜面 Shader 用屏幕空间 UV 采样它，叠加 UV 偏移、水平镜像插值、法线贴图流动扭曲。一份抓取供任意多面镜子共享（N 面镜子仍只抓一次）；无镜面时零开销。

## 安装到 URP

打开 `UniversalRendererData` → **Add Renderer Feature → Screen Mirror Renderer Feature**。
配置项：
- **Capture Event**：抓屏阶段，默认 `After Rendering Opaques`。
- **Downsample**：`Full`(1x) / `Half`(0.5x，默认) / `Quarter`(0.25x)。

## 使用

1. 任意带 `MeshRenderer` 的物体上挂材质 `UnityScience/ScreenMirror`（或菜单 `Tools > UnityScience > Screen Mirror > Create Mirror Quad` 一键创建）。
2. 加 `ScreenMirrorSurface` 组件 —— 它注册到 `ScreenMirrorRegistry` 并通过 MaterialPropertyBlock 驱动逐物体参数。

### 组件参数（ScreenMirrorSurface）

| 参数 | 说明 |
|---|---|
| `uvOffset` | 屏幕空间 UV 偏移 |
| `flipBlend` (0..1) | 水平镜像插值：0=直采(透视)/1=左右翻转(镜像) |
| `distortStrength` | 法线扭曲强度，0 = 纯净镜面 |
| `flowSpeed` | 法线贴图流动速度（UV/秒） |
| `normalMap` | 流动法线贴图（扭曲源） |
| `tint` | 着色 / 不透明度 |

运行时改参数后调用 `Apply()` 刷新 MaterialPropertyBlock。

## 反馈循环约定

**镜面物体的渲染阶段必须晚于 `Capture Event` 阶段**，否则镜面会把自己抓进 buffer 产生反馈/拖影。默认 `After Rendering Opaques` 抓取 + 镜面材质走透明队列即满足，无需额外处理。

## WebGL / 性能

- Shader 无 Compute / MRT，纯 `SAMPLE_TEXTURE2D`，WebGL 兼容。
- 默认 0.5x 降采样 ≈ 全屏 1/4 像素；带扭曲时几乎无损。
- 运行时零分配：RTHandle 与 MaterialPropertyBlock 复用。

## 演示

菜单 `Tools > UnityScience > Scene Builder > Screen Mirror 镜面` 一键生成演示场景（旋转方块 + 镜面 Quad/球 + 调参 GUI）。记得按上面"安装到 URP"添加 RendererFeature。
````

- [ ] **Step 2: 更新 CLAUDE.md —— Feature 概览表**

在 `CLAUDE.md` 「各 Feature 概览」表格的 `FogOfWar` 行之后追加一行：
```markdown
| **ScreenMirror** | `ScreenMirrorRegistry`, `ScreenMirrorSurface`, `ScreenMirrorCapturePass`, `ScreenMirrorRendererFeature` | — | 屏幕抓取镜面：URP RendererFeature 在可配置阶段降采样抓 cameraColor 成全局纹理，镜面 Shader 屏幕空间 UV 采样（UV 偏移 + 水平镜像插值 + 法线流动扭曲），WebGL 兼容；URP 接入位于 `Features/ScreenMirror/URP/`（需手动注册 `ScreenMirrorRendererFeature`） |
```

- [ ] **Step 3: 更新 CLAUDE.md —— Runtime asmdef 清单**

在 「程序集定义清单 → Runtime」表格中，`UnityScience.FogOfWar` 行之后追加两行：
```markdown
| `UnityScience.ScreenMirror` | `Features/ScreenMirror/Runtime/` |
| `UnityScience.ScreenMirror.URP`*（references 含 URP，例外）* | `Features/ScreenMirror/URP/Runtime/` — 把 URP 依赖隔离到独立子 asmdef，保持主 `UnityScience.ScreenMirror` 的 references 为空 |
```
同时把 `UnityScience.Demos` 行的说明保持不变（references 已在 Task 9 实际加上 ScreenMirror）。

- [ ] **Step 4: 更新 CLAUDE.md —— Editor asmdef 清单**

在 「程序集定义清单 → Editor」表格末尾追加一行：
```markdown
| `UnityScience.ScreenMirror.Editor` | `UnityScience.ScreenMirror` |
```

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/ScreenMirror/README.md CLAUDE.md
git commit -m "docs(ScreenMirror): README + CLAUDE.md 条目"
```

---

## Task 11: 最终验收

**Files:** 无新增（验证）

- [ ] **Step 1: 全量 MSBuild 编译**

Run:
```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```
Expected: `0 个错误`。

- [ ] **Step 2: Feature 独立性校验（主 Runtime references 为空）**

Run（在仓库根，bash）：
```bash
python3 -c "import json,sys; d=json.load(open('Assets/UnityScience/Features/ScreenMirror/Runtime/UnityScience.ScreenMirror.asmdef')); print('FAIL' if d['references'] else 'OK: references 为空')"
```
Expected: `OK: references 为空`。

- [ ] **Step 3: 运行 EditMode 测试**

Run: `unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.ScreenMirror.Tests -testResults results.xml`
Expected: 全部 PASS（降采样 4 项 + 注册表 4 项）。无 Unity CLI 时跳过，依赖 Task 4 Step 3 已在编辑器内跑过。

- [ ] **Step 4: 单 Feature 独立编译性（最严格，可选）**

把其他 Feature 目录临时移出 `Assets/`（保留 `ScreenMirror` + `Demos` 视情况），切回 Unity reimport，确认 `UnityScience.ScreenMirror` 与 `.URP` 仍编译通过；验证后移回。

- [ ] **Step 5: 运行时手动验收**

按 Task 9 Step 6 跑演示场景，确认：镜面显示旋转物体画面、`FlipBlend` 切换透视/镜像、`DistortStrength` 产生扭曲、移除全部 `ScreenMirrorSurface` 后 Profiler 无 "ScreenMirror Capture" Pass。

- [ ] **Step 6: 清理临时文件**

删除根目录可能生成的 `results.xml`：
```bash
rm -f results.xml
```

---

## Self-Review（计划自检结果）

**1. Spec 覆盖：**
- 屏幕抓取投影 → Task 5/6（Shader + 抓屏 Pass）✓
- 可配置抓取阶段 → Task 7 `captureEvent` ✓
- 屏幕空间 UV + UV 偏移 + 水平镜像插值 → Task 5 Shader（`_UVOffset` / `_FlipBlend` lerp）✓
- 法线贴图流动扭曲，强度可调 0=纯净 → Task 5（`_NormalMap` / `_FlowSpeed` / `_DistortStrength`）✓
- 可配置降采样默认 Half → Task 2 枚举 + Task 7 字段 ✓
- 一份抓取共享 / 无镜面零开销 → Task 6/7（Registry.Count 门控）✓
- WebGL 兼容（无 Compute/MRT）→ Task 5 纯 SAMPLE ✓
- 完整 Feature + Demo → Task 1-10（Runtime/URP/Editor/Tests/README + Demos 场景）✓
- Feature 独立性（主 references 空、URP 子 asmdef 隔离）→ Task 1 + Task 11 Step 2 ✓
- 反馈循环约定 → Task 7 Tooltip + Task 10 README ✓

**2. 占位符扫描：** 无 TBD/TODO；每步含完整代码或完整命令。✓

**3. 类型一致性：**
- `ScreenMirrorDownsample`（Full/Half/Quarter）在 Task 2 定义，Task 6/7 一致使用。✓
- `ScreenMirrorUtil.GlobalTextureName` = `_ScreenMirrorTex`、`GlobalTexelSizeName` = `_ScreenMirrorTexelSize`：Task 2 定义，Task 6 Pass 用于 `SetGlobalTexture/SetGlobalVector`，Task 5 Shader 声明同名 `_ScreenMirrorTex` / `_ScreenMirrorTexelSize`。✓
- Shader 属性名 `_UVOffset/_FlipBlend/_DistortStrength/_FlowSpeed/_NormalMap/_Tint` 在 Task 4 组件 `Shader.PropertyToID` 与 Task 5 Shader Properties/CBUFFER 一致。✓
- `ScreenMirrorSurface.Apply()` 在 Task 4 定义，Task 9 控制器调用。✓
- `ScreenMirrorRegistry.Count` 在 Task 3 定义，Task 6/7 使用。✓

**已知执行顺序提示：** Task 3（Registry，引用 `ScreenMirrorSurface`）与 Task 4（`ScreenMirrorSurface`）互相需要对方类型存在，整体编译需两者都到位；执行者可视情况把 Task 4 的实现步骤提前到 Task 3 之前。已在 Task 3 正文标注。
