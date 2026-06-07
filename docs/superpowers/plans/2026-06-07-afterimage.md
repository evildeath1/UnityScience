# Afterimage 残影渐消 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 新增一个独立 Feature `Afterimage`——挂在任意 `SpriteRenderer` 上即可在移动时自动留下逐渐淡出的快照式残影，并暴露手动 `EmitBurst()`。

**Architecture:** 每物体一个 `AfterimageEmitter`（判定喷发时机、采集源快照），全局一个懒加载单例 `AfterimagePool`（预分配幽灵 SpriteRenderer + 空闲栈 + Alpha/Additive 两共享材质，每帧按淡出曲线写 `color.a`，到期回池）。纯逻辑抽到静态 `AfterimageUtil` 以可单测。一个 CG unlit 透明 sprite shader 支持染色 + 可切混合模式。管线无关、运行时零分配、WebGL 兼容。

**Tech Stack:** Unity 2022.3.10f1 LTS + URP 14.0.8（但本 Feature 不依赖 URP）；C#；ShaderLab/CG；NUnit EditMode 测试。

参考设计文档：`docs/superpowers/specs/2026-06-07-afterimage-design.md`

---

## File Structure

新建 `Assets/UnityScience/Features/Afterimage/`：

| 文件 | 职责 |
|---|---|
| `Runtime/UnityScience.Afterimage.asmdef` | Feature Runtime 程序集，`references: []`（硬规则） |
| `Runtime/GhostSnapshot.cs` | `AfterimageBlendMode` 枚举 + `GhostSnapshot` 值类型快照 |
| `Runtime/AfterimageUtil.cs` | 纯逻辑：`ShouldEmit` / `FadedAlpha`（可单测） |
| `Runtime/AfterimagePool.cs` | 懒加载单例幽灵池（SoA + 空闲栈 + 两共享材质 + 每帧淡出） |
| `Runtime/AfterimageEmitter.cs` | 发射器 MonoBehaviour（采集源快照、判定喷发、`EmitBurst`） |
| `Runtime/Shaders/Afterimage.shader` | CG unlit 透明 sprite shader（`_TintColor`/`_TintStrength` + 可切 Blend） |
| `Editor/UnityScience.Afterimage.Editor.asmdef` | Editor 程序集，`references: [UnityScience.Afterimage]` |
| `Editor/AfterimageEmitterEditor.cs` | 极简自定义 Inspector，运行时"测试喷发"按钮 |
| `Tests/UnityScience.Afterimage.Tests.asmdef` | Tests 程序集 |
| `Tests/AfterimageTests.cs` | `AfterimageUtil` 的真实 EditMode 测试 |
| `README.md` | 自包含使用说明 |

修改 Demos 装配层：

| 文件 | 改动 |
|---|---|
| `Demos/Runtime/AfterimageDemoController.cs` | 新建：OnGUI 实时调参 + 自动巡逻/WASD 移动 |
| `Demos/Runtime/UnityScience.Demos.asmdef` | references 加 `UnityScience.Afterimage` |
| `Demos/Editor/UnityScience.Demos.Editor.asmdef` | references 加 `UnityScience.Afterimage` |
| `Demos/Editor/SceneBuilder.cs` | 新增菜单 `11 - Afterimage 残影渐消` |

文档：

| 文件 | 改动 |
|---|---|
| `CLAUDE.md` | 概览表 / asmdef 清单 / Demos 列表 / 功能计数 12→13 |

> **Unity .meta 说明：** 通过文件系统创建 `.cs`/`.asmdef`/`.shader` 后，Unity 在导入时自动生成对应 `.meta`（含 GUID）。asmdef 的 `references` 用程序集名字符串（非 GUID），Unity 导入时按名解析。每个 Task 的 commit 前需让 Unity 完成一次导入（切到 Unity 编辑器或等其自动刷新），再连同生成的 `.meta` 一起 `git add`。

> **编译/测试验证说明：** 新增 asmdef 后，MSBuild 需要 Unity 重新生成 `.sln`/`.csproj` 才能看到新程序集（切到 Unity 编辑器触发一次 Sync，或 `unity -batchmode -quit -projectPath . -executeMethod UnityEditor.SyncVS.SyncSolution`）。EditMode 测试用仓库约定命令运行。

---

## Task 1: Feature 脚手架（三个 asmdef + 目录）

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/UnityScience.Afterimage.asmdef`
- Create: `Assets/UnityScience/Features/Afterimage/Editor/UnityScience.Afterimage.Editor.asmdef`
- Create: `Assets/UnityScience/Features/Afterimage/Tests/UnityScience.Afterimage.Tests.asmdef`
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/Shaders/`（空目录占位，下个 Task 放 shader）

- [ ] **Step 1: 创建 Runtime asmdef**

`Assets/UnityScience/Features/Afterimage/Runtime/UnityScience.Afterimage.asmdef`:

```json
{
    "name": "UnityScience.Afterimage",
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

- [ ] **Step 2: 创建 Editor asmdef**

`Assets/UnityScience/Features/Afterimage/Editor/UnityScience.Afterimage.Editor.asmdef`:

```json
{
    "name": "UnityScience.Afterimage.Editor",
    "rootNamespace": "",
    "references": [
        "UnityScience.Afterimage"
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

- [ ] **Step 3: 创建 Tests asmdef**

`Assets/UnityScience/Features/Afterimage/Tests/UnityScience.Afterimage.Tests.asmdef`:

```json
{
    "name": "UnityScience.Afterimage.Tests",
    "rootNamespace": "",
    "references": [
        "UnityScience.Afterimage",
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

- [ ] **Step 4: 让 Unity 导入并生成 .meta**

切到 Unity 编辑器等待导入完成（或 `unity -batchmode -quit -projectPath . -executeMethod UnityEditor.SyncVS.SyncSolution`）。
Expected: 三个目录下出现对应 `.meta`；Console 无 asmdef 报错。

- [ ] **Step 5: 校验 Runtime references 为空（Feature 独立性硬规则）**

Run:
```bash
python3 -c "import json,glob;[print('FAIL',f,d['references']) for f in glob.glob('Assets/UnityScience/Features/Afterimage/Runtime/*.asmdef') for d in [json.load(open(f))] if d['references']]" && echo "references 校验通过（无输出=空）"
```
Expected: 仅打印 `references 校验通过（无输出=空）`。

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Runtime/UnityScience.Afterimage.asmdef* \
        Assets/UnityScience/Features/Afterimage/Editor/UnityScience.Afterimage.Editor.asmdef* \
        Assets/UnityScience/Features/Afterimage/Tests/UnityScience.Afterimage.Tests.asmdef* \
        Assets/UnityScience/Features/Afterimage/Runtime/Shaders.meta 2>/dev/null
git add Assets/UnityScience/Features/Afterimage
git commit -m "chore(Afterimage): Feature 脚手架（Runtime/Editor/Tests asmdef）

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 2: `AfterimageUtil` 纯逻辑（TDD）

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Tests/AfterimageTests.cs`
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/AfterimageUtil.cs`

- [ ] **Step 1: 写失败的测试**

`Assets/UnityScience/Features/Afterimage/Tests/AfterimageTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Afterimage EditMode 测试：喷发判定 ShouldEmit + 淡出透明度 FadedAlpha。
/// </summary>
public class AfterimageTests
{
    // ---------- ShouldEmit ----------

    [Test]
    public void ShouldEmit_DistanceAndSpeedMet_ReturnsTrue()
    {
        // 逐帧位移 0.3（dt=0.1 → 速度 3 ≥ minSpeed）；自上次喷发位移 0.3 ≥ emitDistance 0.25
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.3f, 0f),
            0.1f, 0.25f, 0.5f, 5f, out bool teleport);
        Assert.IsTrue(emit);
        Assert.IsFalse(teleport);
    }

    [Test]
    public void ShouldEmit_DistanceTooSmall_ReturnsFalse()
    {
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.1f, 0f),
            0.1f, 0.25f, 0.5f, 5f, out _);
        Assert.IsFalse(emit);
    }

    [Test]
    public void ShouldEmit_SpeedTooLow_ReturnsFalse()
    {
        // 逐帧位移 0.3 但 dt=1 → 速度 0.3 < minSpeed 0.5；即便距离够也不喷
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.3f, 0f),
            1.0f, 0.25f, 0.5f, 5f, out _);
        Assert.IsFalse(emit);
    }

    [Test]
    public void ShouldEmit_Teleport_ReturnsFalseAndFlags()
    {
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 0f),
            0.1f, 0.25f, 0.5f, 5f, out bool teleport);
        Assert.IsFalse(emit);
        Assert.IsTrue(teleport);
    }

    [Test]
    public void ShouldEmit_ZeroDeltaTime_ReturnsFalse()
    {
        bool emit = AfterimageUtil.ShouldEmit(
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1f, 0f),
            0f, 0.25f, 0.5f, 5f, out _);
        Assert.IsFalse(emit);
    }

    // ---------- FadedAlpha ----------

    [Test]
    public void FadedAlpha_AtStart_ReturnsStartAlpha()
    {
        var curve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        float a = AfterimageUtil.FadedAlpha(0f, 0.5f, 0.6f, curve);
        Assert.AreEqual(0.6f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_AtEnd_ReturnsZero()
    {
        var curve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        float a = AfterimageUtil.FadedAlpha(0.5f, 0.5f, 0.6f, curve);
        Assert.AreEqual(0f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_BeyondLifetime_Clamped()
    {
        var curve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        float a = AfterimageUtil.FadedAlpha(10f, 0.5f, 0.6f, curve);
        Assert.AreEqual(0f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_NullCurve_UsesLinearFalloff()
    {
        // t=0.25/0.5=0.5 → (1-0.5)=0.5 → 0.6*0.5=0.3
        float a = AfterimageUtil.FadedAlpha(0.25f, 0.5f, 0.6f, null);
        Assert.AreEqual(0.3f, a, 1e-4f);
    }

    [Test]
    public void FadedAlpha_ZeroLifetime_ReturnsZero()
    {
        float a = AfterimageUtil.FadedAlpha(0f, 0f, 0.6f, null);
        Assert.AreEqual(0f, a, 1e-4f);
    }
}
```

- [ ] **Step 2: 运行测试确认失败（红）**

Run:
```bash
unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.Afterimage.Tests -testResults afterimage-results.xml
```
Expected: 编译失败 / 测试无法运行——`AfterimageUtil` 未定义（这是 TDD 的"红"）。

- [ ] **Step 3: 实现 `AfterimageUtil`**

`Assets/UnityScience/Features/Afterimage/Runtime/AfterimageUtil.cs`:

```csharp
using UnityEngine;

/// <summary>
/// Afterimage 与渲染无关的纯逻辑工具（对齐 Glass2DUtil 惯例），供发射器调用并被 EditMode 测试覆盖。
/// </summary>
public static class AfterimageUtil
{
    /// <summary>
    /// 判定本帧是否应喷发一个残影。
    /// 距离门限：自上次喷发的位移 distance(lastEmitPos, curPos) ≥ emitDistance；
    /// 速度门限：逐帧位移 distance(prevFramePos, curPos) / dt ≥ minSpeed；
    /// 瞬移：逐帧位移 > maxStepDistance → teleport=true，本帧不喷。
    /// dt ≤ 0 直接返回 false。
    /// </summary>
    public static bool ShouldEmit(Vector2 lastEmitPos, Vector2 prevFramePos, Vector2 curPos,
        float dt, float emitDistance, float minSpeed, float maxStepDistance, out bool teleport)
    {
        teleport = false;
        if (dt <= 0f) return false;

        float frameStep = Vector2.Distance(prevFramePos, curPos);
        if (frameStep > maxStepDistance)
        {
            teleport = true;
            return false;
        }

        float speed = frameStep / dt;
        if (speed < minSpeed) return false;

        float distSinceEmit = Vector2.Distance(lastEmitPos, curPos);
        return distSinceEmit >= emitDistance;
    }

    /// <summary>
    /// 求残影当前透明度：归一化寿命 t = clamp01(age / lifetime)，alpha = startAlpha * curve(t)。
    /// lifetime ≤ 0 返回 0；curve 为 null 时用线性 (1 - t) 衰减。
    /// </summary>
    public static float FadedAlpha(float age, float lifetime, float startAlpha, AnimationCurve fadeCurve)
    {
        if (lifetime <= 0f) return 0f;
        float t = Mathf.Clamp01(age / lifetime);
        float k = fadeCurve != null ? fadeCurve.Evaluate(t) : (1f - t);
        return startAlpha * k;
    }
}
```

- [ ] **Step 4: 运行测试确认通过（绿）**

Run:
```bash
unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.Afterimage.Tests -testResults afterimage-results.xml
```
Expected: 10 个测试全部 PASS。

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Runtime/AfterimageUtil.cs* \
        Assets/UnityScience/Features/Afterimage/Tests/AfterimageTests.cs*
git commit -m "feat(Afterimage): AfterimageUtil 喷发判定/淡出逻辑 + EditMode 测试

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 3: `GhostSnapshot` 快照与混合枚举

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/GhostSnapshot.cs`

- [ ] **Step 1: 创建枚举 + struct**

`Assets/UnityScience/Features/Afterimage/Runtime/GhostSnapshot.cs`:

```csharp
using UnityEngine;

/// <summary>
/// 残影混合模式：Alpha=常规半透明淡出；Additive=加色发光淡出。池中据此选用对应共享材质。
/// </summary>
public enum AfterimageBlendMode
{
    Alpha = 0,
    Additive = 1,
}

/// <summary>
/// 单次喷发的外观快照（值类型，避免装箱/分配）。由 <see cref="AfterimageEmitter"/> 从源
/// SpriteRenderer 采集，传给 <see cref="AfterimagePool"/> 生成一个淡出幽灵。
/// </summary>
public struct GhostSnapshot
{
    public Sprite sprite;             // 源当前 sprite（含动画帧）
    public Vector3 position;          // 世界位置
    public Quaternion rotation;       // 世界旋转
    public Vector3 scale;             // 世界缩放（lossyScale）
    public bool flipX;                // 源 flipX
    public bool flipY;                // 源 flipY
    public int sortingLayerID;        // 源排序层
    public int sortingOrder;          // 已加 offset 后的排序序
    public Color baseColor;           // 源颜色（RGB 保留；A 由淡出覆盖）
    public float lifetime;            // 存活秒数
    public float startAlpha;          // 起始透明度
    public Color tintColor;           // 染色色
    public float tintStrength;        // 染色强度 0..1
    public AfterimageBlendMode blendMode;
    public AnimationCurve fadeCurve;  // 透明度随归一化寿命曲线（引用，不复制）
}
```

- [ ] **Step 2: 让 Unity 导入并确认编译**

切到 Unity 编辑器等待导入。
Expected: Console 无报错（`GhostSnapshot` / `AfterimageBlendMode` 编译通过）。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Runtime/GhostSnapshot.cs*
git commit -m "feat(Afterimage): GhostSnapshot 快照 struct + AfterimageBlendMode 枚举

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 4: `Afterimage.shader`（CG unlit 透明 sprite）

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/Shaders/Afterimage.shader`

- [ ] **Step 1: 创建 shader**

`Assets/UnityScience/Features/Afterimage/Runtime/Shaders/Afterimage.shader`:

```shaderlab
Shader "UnityScience/Afterimage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _TintColor    ("Tint Color", Color) = (1,1,1,1)
        _TintStrength ("Tint Strength", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5  // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10 // OneMinusSrcAlpha
    }

    SubShader
    {
        Tags
        {
            "Queue"             = "Transparent"
            "RenderType"        = "Transparent"
            "IgnoreProjector"   = "True"
            "PreviewType"       = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _TintColor;
            fixed _TintStrength;

            v2f vert (appdata IN)
            {
                v2f OUT;
                OUT.pos = UnityObjectToClipPos(IN.vertex);
                OUT.uv = IN.uv;
                OUT.color = IN.color; // 顶点色 = SpriteRenderer.color（含 alpha）
                return OUT;
            }

            fixed4 frag (v2f IN) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, IN.uv) * IN.color;
                c.rgb = lerp(c.rgb, _TintColor.rgb, _TintStrength); // 向染色色插值，alpha 不变
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
```

- [ ] **Step 2: 让 Unity 导入并确认 shader 编译**

切到 Unity 编辑器；在 Project 窗口选中 `Afterimage.shader`，Inspector 确认无编译错误。
Expected: Shader 无报错；`Shader.Find("UnityScience/Afterimage")` 可解析。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Runtime/Shaders/Afterimage.shader*
git commit -m "feat(Afterimage): CG unlit 透明 sprite shader（染色 + 可切 Alpha/Additive）

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 5: `AfterimagePool` 懒加载单例幽灵池

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/AfterimagePool.cs`

依赖：`GhostSnapshot`（Task 3）、`AfterimageUtil`（Task 2）、`Afterimage.shader`（Task 4）。

- [ ] **Step 1: 创建池**

`Assets/UnityScience/Features/Afterimage/Runtime/AfterimagePool.cs`:

```csharp
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 残影幽灵池：懒加载自建单例（场景内）。预实例化一批幽灵 SpriteRenderer 与空闲栈，
/// 共享 Alpha / Additive 两个材质实例。每帧推进活跃幽灵年龄并按淡出曲线写 color.a，到期回池。
/// 运行时零分配（除首次预分配）、管线无关、WebGL 兼容。
/// </summary>
public class AfterimagePool : MonoBehaviour
{
    /// <summary>默认池容量（最大同时存在的幽灵数）。</summary>
    public const int DefaultCapacity = 256;

    private static AfterimagePool instance;

    /// <summary>懒加载单例：首次访问时自动创建隐藏 GameObject；场景卸载/退出播放随之销毁。</summary>
    public static AfterimagePool Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("~AfterimagePool");
                go.hideFlags = HideFlags.HideAndDontSave;
                instance = go.AddComponent<AfterimagePool>();
                instance.Init(DefaultCapacity);
            }
            return instance;
        }
    }

    // SoA 幽灵状态
    private SpriteRenderer[] ghosts;
    private float[] ages;
    private float[] lifetimes;
    private float[] startAlphas;
    private Color[] baseColors;
    private AnimationCurve[] fadeCurves;
    private bool[] active;
    private int[] spawnSeq;   // 喷发序号，越小越老（用于池满回收最老）
    private int seqCounter;
    private int[] freeStack;
    private int freeTop;

    private Material alphaMat;
    private Material additiveMat;
    private MaterialPropertyBlock mpb;

    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
    private static readonly int TintStrengthId = Shader.PropertyToID("_TintStrength");

    private void Init(int capacity)
    {
        capacity = Mathf.Max(1, capacity);

        var shader = Shader.Find("UnityScience/Afterimage");
        if (shader == null)
            Debug.LogWarning("[AfterimagePool] 找不到 Shader UnityScience/Afterimage，残影将退化为默认 sprite 材质。");

        alphaMat = CreateMat(shader, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, "AfterimageAlpha");
        additiveMat = CreateMat(shader, BlendMode.SrcAlpha, BlendMode.One, "AfterimageAdditive");
        mpb = new MaterialPropertyBlock();

        ghosts = new SpriteRenderer[capacity];
        ages = new float[capacity];
        lifetimes = new float[capacity];
        startAlphas = new float[capacity];
        baseColors = new Color[capacity];
        fadeCurves = new AnimationCurve[capacity];
        active = new bool[capacity];
        spawnSeq = new int[capacity];
        freeStack = new int[capacity];
        freeTop = capacity;

        for (int i = 0; i < capacity; i++)
        {
            var go = new GameObject("Ghost");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.enabled = false;
            ghosts[i] = sr;
            freeStack[i] = capacity - 1 - i; // 让栈顶先弹出索引 0
        }
    }

    private static Material CreateMat(Shader shader, BlendMode src, BlendMode dst, string name)
    {
        var s = shader != null ? shader : Shader.Find("Sprites/Default");
        var m = new Material(s) { name = name };
        if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)src);
        if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)dst);
        return m;
    }

    /// <summary>生成一个幽灵；池满则回收最老的活跃幽灵。sprite 为空直接忽略。</summary>
    public void Spawn(in GhostSnapshot snap)
    {
        if (snap.sprite == null) return;

        int idx;
        if (freeTop > 0)
            idx = freeStack[--freeTop];
        else
        {
            idx = OldestActiveIndex();
            if (idx < 0) return;
        }

        var sr = ghosts[idx];
        sr.sprite = snap.sprite;
        sr.flipX = snap.flipX;
        sr.flipY = snap.flipY;
        sr.sortingLayerID = snap.sortingLayerID;
        sr.sortingOrder = snap.sortingOrder;
        sr.sharedMaterial = snap.blendMode == AfterimageBlendMode.Additive ? additiveMat : alphaMat;

        var t = sr.transform;
        t.position = snap.position;
        t.rotation = snap.rotation;
        t.localScale = snap.scale;

        // 染色经 MPB 设一次（生命周期内不变）
        sr.GetPropertyBlock(mpb);
        mpb.SetColor(TintColorId, snap.tintColor);
        mpb.SetFloat(TintStrengthId, snap.tintStrength);
        sr.SetPropertyBlock(mpb);

        ages[idx] = 0f;
        lifetimes[idx] = snap.lifetime;
        startAlphas[idx] = snap.startAlpha;
        baseColors[idx] = snap.baseColor;
        fadeCurves[idx] = snap.fadeCurve;
        active[idx] = true;
        spawnSeq[idx] = seqCounter++;

        float a = AfterimageUtil.FadedAlpha(0f, snap.lifetime, snap.startAlpha, snap.fadeCurve);
        var bc = snap.baseColor;
        sr.color = new Color(bc.r, bc.g, bc.b, a);
        sr.enabled = true;
    }

    private int OldestActiveIndex()
    {
        int best = -1, bestSeq = int.MaxValue;
        for (int i = 0; i < active.Length; i++)
            if (active[i] && spawnSeq[i] < bestSeq) { bestSeq = spawnSeq[i]; best = i; }
        return best;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < ghosts.Length; i++)
        {
            if (!active[i]) continue;
            ages[i] += dt;
            if (ages[i] >= lifetimes[i]) { Recycle(i); continue; }

            float a = AfterimageUtil.FadedAlpha(ages[i], lifetimes[i], startAlphas[i], fadeCurves[i]);
            var c = baseColors[i];
            ghosts[i].color = new Color(c.r, c.g, c.b, a);
        }
    }

    private void Recycle(int idx)
    {
        active[idx] = false;
        var sr = ghosts[idx];
        sr.enabled = false;
        sr.sprite = null;
        fadeCurves[idx] = null;
        if (freeTop < freeStack.Length) freeStack[freeTop++] = idx;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        if (alphaMat != null) Destroy(alphaMat);
        if (additiveMat != null) Destroy(additiveMat);
    }
}
```

- [ ] **Step 2: 让 Unity 导入并确认编译**

切到 Unity 编辑器等待导入。
Expected: Console 无报错。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Runtime/AfterimagePool.cs*
git commit -m "feat(Afterimage): AfterimagePool 懒加载单例幽灵池（SoA + 空闲栈 + 两共享材质）

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 6: `AfterimageEmitter` 发射器组件

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Runtime/AfterimageEmitter.cs`

依赖：`AfterimageUtil`（Task 2）、`GhostSnapshot`（Task 3）、`AfterimagePool`（Task 5）。

- [ ] **Step 1: 创建发射器**

`Assets/UnityScience/Features/Afterimage/Runtime/AfterimageEmitter.cs`:

```csharp
using UnityEngine;

/// <summary>
/// 通用残影发射器：挂在任意带 SpriteRenderer 的物体上，移动时自动在身后喷发逐渐淡出的残影拷贝；
/// 也可手动调 EmitBurst() 在冲刺/技能瞬间强制喷发。管线无关、运行时零分配、WebGL 兼容。
/// </summary>
[AddComponentMenu("UnityScience/Afterimage/Afterimage Emitter")]
public class AfterimageEmitter : MonoBehaviour
{
    [Header("源")]
    [Tooltip("残影采样的源 SpriteRenderer；留空则自动取同物体上的。")]
    public SpriteRenderer source;

    [Header("喷发")]
    [Tooltip("每移动多少世界单位喷一个残影。")]
    public float emitDistance = 0.25f;
    [Tooltip("低于此速度（世界单位/秒）不自动喷发。")]
    public float minSpeed = 0.5f;
    [Tooltip("单帧移动超过此值视为瞬移，跳过喷发以免刷一长串。")]
    public float maxStepDistance = 5f;

    [Header("外观")]
    [Tooltip("单个残影存活秒数。")]
    public float lifetime = 0.5f;
    [Tooltip("残影起始透明度。")]
    [Range(0f, 1f)] public float startAlpha = 0.6f;
    [Tooltip("透明度随归一化寿命（0→1）的衰减曲线。")]
    public AnimationCurve fadeCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
    [Tooltip("染色色。")]
    public Color tintColor = new Color(0.6f, 0.9f, 1f, 1f);
    [Tooltip("染色强度：0=保留原色，1=完全染成染色色。")]
    [Range(0f, 1f)] public float tintStrength = 0.5f;
    [Tooltip("混合模式：Alpha 常规半透明 / Additive 加色发光。")]
    public AfterimageBlendMode blendMode = AfterimageBlendMode.Alpha;
    [Tooltip("残影排序序相对源的偏移（负数=渲染在源身后）。")]
    public int sortingOrderOffset = -1;

    private Vector2 lastEmitPos;
    private Vector2 prevFramePos;

    private void Reset()
    {
        source = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        Vector2 p = transform.position;
        lastEmitPos = p;
        prevFramePos = p;
    }

    private void LateUpdate()
    {
        Vector2 cur = transform.position;
        if (AfterimageUtil.ShouldEmit(lastEmitPos, prevFramePos, cur, Time.deltaTime,
                emitDistance, minSpeed, maxStepDistance, out bool teleport))
        {
            Emit();
            lastEmitPos = cur;
        }
        else if (teleport)
        {
            lastEmitPos = cur; // 瞬移：重置基准，不喷
        }
        prevFramePos = cur;
    }

    /// <summary>无视距离/速度门限，立即强制喷发一个残影（供冲刺/技能调用）。</summary>
    public void EmitBurst()
    {
        Emit();
        lastEmitPos = transform.position;
    }

    private void Emit()
    {
        if (source == null || source.sprite == null || !source.enabled) return;

        var t = source.transform;
        var snap = new GhostSnapshot
        {
            sprite = source.sprite,
            position = t.position,
            rotation = t.rotation,
            scale = t.lossyScale,
            flipX = source.flipX,
            flipY = source.flipY,
            sortingLayerID = source.sortingLayerID,
            sortingOrder = source.sortingOrder + sortingOrderOffset,
            baseColor = source.color,
            lifetime = lifetime,
            startAlpha = startAlpha,
            tintColor = tintColor,
            tintStrength = tintStrength,
            blendMode = blendMode,
            fadeCurve = fadeCurve,
        };
        AfterimagePool.Instance.Spawn(snap);
    }
}
```

- [ ] **Step 2: 让 Unity 导入并确认编译**

切到 Unity 编辑器等待导入。
Expected: Console 无报错。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Runtime/AfterimageEmitter.cs*
git commit -m "feat(Afterimage): AfterimageEmitter 发射器（自动按距离/速度 + EmitBurst 手动）

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 7: Editor 自定义 Inspector

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/Editor/AfterimageEmitterEditor.cs`

- [ ] **Step 1: 创建自定义 Inspector**

`Assets/UnityScience/Features/Afterimage/Editor/AfterimageEmitterEditor.cs`:

```csharp
using UnityEditor;
using UnityEngine;

/// <summary>
/// AfterimageEmitter 的极简自定义 Inspector：运行时提供"测试喷发"按钮，便于不写代码即可观察残影。
/// </summary>
[CustomEditor(typeof(AfterimageEmitter))]
public class AfterimageEmitterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("测试喷发（仅运行时）"))
                ((AfterimageEmitter)target).EmitBurst();
        }
        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("进入 PlayMode 后可点击上方按钮手动喷发一个残影。", MessageType.Info);
    }
}
```

- [ ] **Step 2: 让 Unity 导入并确认编译**

切到 Unity 编辑器等待导入。
Expected: Console 无报错；选中带 `AfterimageEmitter` 的物体可见按钮。

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/Editor/AfterimageEmitterEditor.cs*
git commit -m "feat(Afterimage): Editor 自定义 Inspector（运行时测试喷发按钮）

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 8: Demo 装配（控制器 + asmdef 引用 + SceneBuilder）

**Files:**
- Create: `Assets/UnityScience/Demos/Runtime/AfterimageDemoController.cs`
- Modify: `Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef`
- Modify: `Assets/UnityScience/Demos/Editor/UnityScience.Demos.Editor.asmdef`
- Modify: `Assets/UnityScience/Demos/Editor/SceneBuilder.cs`

- [ ] **Step 1: 创建演示控制器**

`Assets/UnityScience/Demos/Runtime/AfterimageDemoController.cs`:

```csharp
using UnityEngine;

/// <summary>
/// Afterimage 演示控制器：自动来回巡逻（或 WASD）移动一个精灵，OnGUI 滑条实时调
/// 喷发距离/寿命/起始透明度/染色强度 + Alpha/Additive 切换 + 冲刺 Burst 按钮。
/// 对标 SwarmChaseDemoController / Glass2DDemoController 的 OnGUI 模式。
/// </summary>
public class AfterimageDemoController : MonoBehaviour
{
    [Tooltip("被控制的发射器。")]
    public AfterimageEmitter emitter;

    [Tooltip("移动的精灵 Transform（默认自动巡逻；按住 WASD 手动）。")]
    public Transform mover;

    [Tooltip("自动巡逻半宽（沿 X 来回）。")]
    public float patrolHalfWidth = 6f;

    [Tooltip("自动巡逻速度（世界单位/秒，约值）。")]
    public float patrolSpeed = 8f;

    [Tooltip("WASD 手动移动速度。")]
    public float manualSpeed = 10f;

    private float phase;

    private void Update()
    {
        if (mover == null) return;

        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 0.01f)
        {
            // 手动 WASD
            mover.position += (Vector3)(input.normalized * (manualSpeed * Time.deltaTime));
        }
        else
        {
            // 自动来回巡逻：x = sin(phase) * 半宽，角频率 ≈ 速度/半宽
            float omega = patrolSpeed / Mathf.Max(0.01f, patrolHalfWidth);
            phase += Time.deltaTime * omega;
            var p = mover.position;
            p.x = Mathf.Sin(phase) * patrolHalfWidth;
            mover.position = p;
        }
    }

    private void OnGUI()
    {
        if (emitter == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 330, 240), GUI.skin.box);
        GUILayout.Label("Afterimage 残影渐消（自动巡逻 / WASD 手动）");

        GUILayout.Label($"喷发距离 EmitDistance: {emitter.emitDistance:F2}");
        emitter.emitDistance = GUILayout.HorizontalSlider(emitter.emitDistance, 0.05f, 1.5f);

        GUILayout.Label($"残影寿命 Lifetime: {emitter.lifetime:F2}s");
        emitter.lifetime = GUILayout.HorizontalSlider(emitter.lifetime, 0.1f, 1.5f);

        GUILayout.Label($"起始透明度 StartAlpha: {emitter.startAlpha:F2}");
        emitter.startAlpha = GUILayout.HorizontalSlider(emitter.startAlpha, 0.1f, 1f);

        GUILayout.Label($"染色强度 TintStrength: {emitter.tintStrength:F2}");
        emitter.tintStrength = GUILayout.HorizontalSlider(emitter.tintStrength, 0f, 1f);

        bool additive = emitter.blendMode == AfterimageBlendMode.Additive;
        bool newAdditive = GUILayout.Toggle(additive, " Additive 加色发光（取消=Alpha）");
        if (newAdditive != additive)
            emitter.blendMode = newAdditive ? AfterimageBlendMode.Additive : AfterimageBlendMode.Alpha;

        if (GUILayout.Button("冲刺 Burst（手动喷发）"))
            emitter.EmitBurst();

        GUILayout.EndArea();
    }
}
```

- [ ] **Step 2: 在 `UnityScience.Demos.asmdef` references 末尾加 `UnityScience.Afterimage`**

把 `Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef` 的 `references` 数组改为（在 `"UnityScience.SwarmChase"` 后加一行）：

```json
    "references": [
        "UnityScience.EntityFramework",
        "UnityScience.Light2D",
        "UnityScience.SpineGPUAnimation",
        "UnityScience.SDFFrameBlend",
        "UnityScience.DynamicAvoidance",
        "UnityScience.FogOfWar",
        "UnityScience.ScreenMirror",
        "UnityScience.RainWeather",
        "UnityScience.Glass2D",
        "UnityScience.SwarmChase",
        "UnityScience.Afterimage"
    ],
```

- [ ] **Step 3: 在 `UnityScience.Demos.Editor.asmdef` references 末尾加 `UnityScience.Afterimage`**

把 `Assets/UnityScience/Demos/Editor/UnityScience.Demos.Editor.asmdef` 的 `references` 数组末尾（`"UnityScience.SwarmChase"` 后）加一行：

```json
        "UnityScience.SwarmChase",
        "UnityScience.Afterimage"
```

（即在现有最后一项后追加逗号与新行，保持 JSON 合法。）

- [ ] **Step 4: 在 `SceneBuilder.cs` 内新增菜单方法**

在 `Assets/UnityScience/Demos/Editor/SceneBuilder.cs` 的 `BuildSwarmChaseScene()` 方法（约 528–578 行那段）之后、`BuildGlass2DScene()` 之前，插入以下方法（与其它 `Build*Scene` 方法同级，属于 `SceneBuilder` 静态类）：

```csharp
    // =========================================================
    //  11. Afterimage 残影渐消演示场景
    // =========================================================
    [MenuItem("Tools/UnityScience/Scene Builder/11 - Afterimage 残影渐消")]
    public static void BuildAfterimageScene()
    {
        var scene = CreateCleanScene("AfterimageDemo");

        var cam = CreateCamera(scene, 6f);
        cam.backgroundColor = new Color(0.06f, 0.07f, 0.10f, 1f);

        // 移动的精灵（黄色方块 + 发射器）
        var moverGo = new GameObject("Mover");
        SceneManager.MoveGameObjectToScene(moverGo, scene);
        moverGo.transform.position = Vector3.zero;
        moverGo.transform.localScale = Vector3.one * 1.2f;
        var sr = moverGo.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateColorSprite("AfterimageMover", new Color(1f, 0.85f, 0.3f));
        sr.sortingOrder = 10;
        var emitter = moverGo.AddComponent<AfterimageEmitter>();
        emitter.source = sr;

        // 演示控制器（OnGUI 实时调参）
        var ctrlGo = new GameObject("AfterimageDemoController");
        SceneManager.MoveGameObjectToScene(ctrlGo, scene);
        var ctrl = ctrlGo.AddComponent<AfterimageDemoController>();
        ctrl.emitter = emitter;
        ctrl.mover = moverGo.transform;

        CreateInfoText(scene,
            "Afterimage 残影渐消：黄色方块自动来回巡逻并在身后留下逐渐淡出的残影。" +
            "WASD 可手动移动；OnGUI 滑条实时调喷发距离/寿命/透明度/染色强度，" +
            "可切 Alpha/Additive，按钮手动冲刺喷发。");

        FinishScene(scene, "AfterimageDemo");
        Debug.Log("AfterimageDemo 场景已创建：进入 PlayMode 观察残影渐消（WASD 手动移动）。");
    }
```

- [ ] **Step 5: 让 Unity 导入并确认编译**

切到 Unity 编辑器等待导入。
Expected: Console 无报错；菜单 `Tools/UnityScience/Scene Builder/` 下出现 `11 - Afterimage 残影渐消`。

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Demos/Runtime/AfterimageDemoController.cs* \
        Assets/UnityScience/Demos/Runtime/UnityScience.Demos.asmdef \
        Assets/UnityScience/Demos/Editor/UnityScience.Demos.Editor.asmdef \
        Assets/UnityScience/Demos/Editor/SceneBuilder.cs
git commit -m "feat(Afterimage): Demo 控制器 + SceneBuilder 一键场景 + Demos asmdef 引用

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 9: 文档（README + CLAUDE.md）

**Files:**
- Create: `Assets/UnityScience/Features/Afterimage/README.md`
- Modify: `CLAUDE.md`

- [ ] **Step 1: 写 Feature README**

`Assets/UnityScience/Features/Afterimage/README.md`:

````markdown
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

## 设计要点

- alpha 走 `SpriteRenderer.color.a`（顶点色路径），tint 走 `MaterialPropertyBlock`，混合模式走两个共享材质 → 每帧零分配、材质实例数恒为 2。
- 只支持 `SpriteRenderer` 源（不含 Mesh / SDFFrameBlend / Spine）。
- 纯逻辑抽到 `AfterimageUtil` 以可单测。
````

- [ ] **Step 2: 更新 CLAUDE.md —「各 Feature 概览」表加一行**

在 CLAUDE.md「各 Feature 概览」表的 `SwarmChase` 行之后追加：

```markdown
| **Afterimage** | `AfterimageEmitter`, `AfterimagePool`, `AfterimageUtil`, `GhostSnapshot` | — | 通用精灵残影：挂 `AfterimageEmitter` 于任意 SpriteRenderer，移动按距离/速度自动喷发（或 `EmitBurst` 手动）逐渐淡出的快照幽灵；全局共享池（懒加载单例）+ 两共享材质（Alpha/Additive），可配染色色/强度/寿命/淡出曲线，管线无关、运行时零分配、WebGL 兼容 |
```

- [ ] **Step 3: 更新 CLAUDE.md —「Demos 装配层」列表加一项**

在「Demos 装配层」当前列表里 `SwarmChaseDemoController.cs` 那条之后追加：

```markdown
- `AfterimageDemoController.cs` — Afterimage 演示控制器，自动巡逻/WASD 移动精灵，OnGUI 调喷发距离/寿命/透明度/染色强度 + Alpha/Additive 切换 + 冲刺 Burst 按钮。
```

- [ ] **Step 4: 更新 CLAUDE.md —「程序集定义清单」Runtime/Editor 两表加行**

Runtime 表（`UnityScience.SwarmChase` 行之后）加：

```markdown
| `UnityScience.Afterimage` | `Features/Afterimage/Runtime/` |
```

Editor 表（`UnityScience.SwarmChase.Editor` 行之后）加：

```markdown
| `UnityScience.Afterimage.Editor` | `UnityScience.Afterimage` |
```

- [ ] **Step 5: 更新 CLAUDE.md — 功能计数 12 → 13**

把「仓库布局」ASCII 注释里的 `# 12 个功能模块，每个独立` 改为 `# 13 个功能模块，每个独立`。

- [ ] **Step 6: Commit**

```bash
git add Assets/UnityScience/Features/Afterimage/README.md* CLAUDE.md
git commit -m "docs(Afterimage): Feature README + CLAUDE.md 概览/asmdef 清单/计数 12→13

Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>"
```

---

## Task 10: 最终验证

**Files:** 无（仅验证）

- [ ] **Step 1: MSBuild 全量编译**

先让 Unity 重新生成解决方案（切到编辑器 / `executeMethod UnityEditor.SyncVS.SyncSolution`），再：

Run:
```bash
"/c/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe" UnityScience.sln -t:Build -verbosity:quiet 2>&1 | grep -iE "error CS|个错误"
```
Expected: `0 个错误`。

- [ ] **Step 2: 跑 Afterimage EditMode 测试**

Run:
```bash
unity -runTests -testPlatform EditMode -projectPath . -assemblyNames UnityScience.Afterimage.Tests -testResults afterimage-results.xml
```
Expected: 10 个测试全部 PASS。

- [ ] **Step 3: Feature 独立性校验（references 为空）**

Run:
```bash
python3 -c "import json,glob;[print('FAIL',f,d['references']) for f in glob.glob('Assets/UnityScience/Features/*/Runtime/*.asmdef') for d in [json.load(open(f))] if d['references']]" && echo "全部 Runtime references 为空"
```
Expected: 仅打印 `全部 Runtime references 为空`（无 FAIL）。

- [ ] **Step 4: 手动 PlayMode 验证**

`Tools > UnityScience > Scene Builder > 11 - Afterimage 残影渐消` 生成场景 → 进入 PlayMode：
Expected:
- 黄色方块自动来回巡逻，身后出现一串逐渐淡出的残影。
- OnGUI 滑条调 `emitDistance`（残影更密/更疏）、`lifetime`（拖尾更长/更短）、`startAlpha`、`tintStrength`（染色明显程度）即时生效。
- 切 Additive → 残影呈加色发光叠加。
- 点「冲刺 Burst」按钮 → 立刻多喷一个残影。
- 残影渲染在黄色方块身后（被本体压住）。

- [ ] **Step 5: 清理临时文件**

```bash
rm -f afterimage-results.xml
```

---

## Self-Review 结论（写计划时已自查）

- **Spec 覆盖**：设计文档各节（发射器/池/快照/shader/util、配置项、边界、测试、脚手架、Demo、文档、验证）均有对应 Task。✔
- **占位扫描**：无 TBD/TODO；所有代码步骤含完整代码。✔
- **类型一致性**：`ShouldEmit` / `FadedAlpha` 签名在 Util、Tests、Pool、Emitter 中一致；`GhostSnapshot` 字段在 Pool.Spawn 与 Emitter.Emit 中一致；`AfterimageBlendMode` 在枚举、Emitter、Pool、Demo 中一致；`_TintColor`/`_TintStrength`/`_SrcBlend`/`_DstBlend` 在 shader 与 Pool 中一致。✔
- **边界**：sprite 为 null / 源未启用 / 瞬移 / 池满 / 0 dt 均在 Util 或 Pool/Emitter 中处理并被测试或手动验证覆盖。✔
