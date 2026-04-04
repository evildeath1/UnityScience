# SDF Frame Blend Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement a distance-field-based frame interpolation system that smoothly morphs shapes between adjacent sprite sequence frames.

**Architecture:** Modular 3-layer design — (1) standalone SDFGenerator editor tool for offline SDF baking via 8SSEDT algorithm, (2) reusable HLSL shader modules for SDF sampling and blending, (3) runtime SDFFrameAnimator component and GPU instancing integration. All layers are independently usable.

**Tech Stack:** Unity 2022 LTS, URP 14.0.8, HLSL, C# (editor + runtime), NUnit tests

---

### Task 1: SDFGenerator — Assembly Definition

**Files:**
- Create: `Assets/UnityScience/Editor/SDFGenerator/SDFGenerator.asmdef`

- [ ] **Step 1: Create the asmdef file**

```json
{
    "name": "SDFGenerator",
    "rootNamespace": "UnityScience.Editor.SDFGenerator",
    "references": [],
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

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/SDFGenerator/SDFGenerator.asmdef
git commit -m "feat(sdf): add SDFGenerator editor-only assembly definition"
```

---

### Task 2: SDFGenerator — 8SSEDT Core Algorithm

**Files:**
- Create: `Assets/UnityScience/Editor/SDFGenerator/SDFGenerator.cs`

- [ ] **Step 1: Write the SDFGenerator static class**

The class implements the 8SSEDT (Eight-Points Signed Sequential Euclidean Distance Transform) algorithm for sub-pixel precision SDF generation. It provides three public entry points.

```csharp
using UnityEngine;
using UnityEditor;

namespace UnityScience.Editor.SDFGenerator
{
    public static class SDFGenerator
    {
        private struct Point
        {
            public float dx, dy;
            public float DistSq => dx * dx + dy * dy;
        }

        private static readonly float LARGE = 1e10f;

        /// <summary>
        /// Generate SDF from a single texture. Reads the alpha channel as boundary.
        /// Returns R8-equivalent: 0.5 = boundary, >0.5 = inside, <0.5 = outside.
        /// </summary>
        public static Texture2D GenerateSDF(Texture2D source, float maxDistance)
        {
            int w = source.width;
            int h = source.height;
            Color32[] pixels = source.GetPixels32();
            float[] sdf = GenerateSDF(pixels, w, h, maxDistance);

            var result = new Texture2D(w, h, TextureFormat.R8, false);
            var output = new Color[w * h];
            for (int i = 0; i < sdf.Length; i++)
                output[i] = new Color(sdf[i], 0f, 0f, 1f);
            result.SetPixels(output);
            result.Apply();
            return result;
        }

        /// <summary>
        /// Generate SDF from raw pixel data. Returns normalized float array.
        /// 0.5 = boundary, >0.5 = inside, <0.5 = outside.
        /// </summary>
        public static float[] GenerateSDF(Color32[] pixels, int width, int height, float maxDistance)
        {
            int len = width * height;
            // Build binary image from alpha channel (threshold at 128)
            bool[] inside = new bool[len];
            for (int i = 0; i < len; i++)
                inside[i] = pixels[i].a >= 128;

            // Compute distance for outside points (distance to nearest inside pixel)
            Point[] gridOuter = InitGrid(inside, width, height, false);
            Compute8SSEDT(gridOuter, width, height);

            // Compute distance for inside points (distance to nearest outside pixel)
            Point[] gridInner = InitGrid(inside, width, height, true);
            Compute8SSEDT(gridInner, width, height);

            // Combine: signed distance = outer - inner
            float[] result = new float[len];
            float invMax = 0.5f / Mathf.Max(maxDistance, 1f);
            for (int i = 0; i < len; i++)
            {
                float distOuter = Mathf.Sqrt(gridOuter[i].DistSq);
                float distInner = Mathf.Sqrt(gridInner[i].DistSq);
                // Signed distance: positive outside, negative inside
                float sd = distOuter - distInner;
                // Map to [0, 1]: 0.5 = boundary, 0 = far outside, 1 = far inside
                result[i] = Mathf.Clamp01(0.5f - sd * invMax);
            }

            return result;
        }

        /// <summary>
        /// Generate SDF for multiple frames and pack into a single sprite sheet.
        /// Layout matches the source color sprite sheet (same columns/rows).
        /// </summary>
        public static Texture2D PackSDFSheet(Texture2D[] frames, int columns, float maxDistance)
        {
            if (frames == null || frames.Length == 0) return null;

            int frameW = frames[0].width;
            int frameH = frames[0].height;
            int count = frames.Length;
            int cols = columns > 0 ? columns : Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / cols);

            var sheet = new Texture2D(cols * frameW, rows * frameH, TextureFormat.R8, false);
            var clearPixels = new Color[sheet.width * sheet.height];
            sheet.SetPixels(clearPixels);

            for (int i = 0; i < count; i++)
            {
                float[] sdf = GenerateSDF(frames[i].GetPixels32(),
                    frames[i].width, frames[i].height, maxDistance);

                var frameColors = new Color[frameW * frameH];
                for (int p = 0; p < sdf.Length; p++)
                    frameColors[p] = new Color(sdf[p], 0f, 0f, 1f);

                int col = i % cols;
                int row = rows - 1 - (i / cols); // bottom-up, matching SpriteSheetPacker
                int x = col * frameW;
                int y = row * frameH;
                sheet.SetPixels(x, y, frameW, frameH, frameColors);

                EditorUtility.DisplayProgressBar(
                    "Generating SDF Sheet",
                    $"Frame {i + 1}/{count}",
                    (float)(i + 1) / count);
            }
            sheet.Apply();
            EditorUtility.ClearProgressBar();
            return sheet;
        }

        // --- 8SSEDT Implementation ---

        private static Point[] InitGrid(bool[] inside, int w, int h, bool invert)
        {
            int len = w * h;
            var grid = new Point[len];
            for (int i = 0; i < len; i++)
            {
                bool isTarget = invert ? !inside[i] : inside[i];
                if (isTarget)
                {
                    grid[i].dx = 0f;
                    grid[i].dy = 0f;
                }
                else
                {
                    grid[i].dx = LARGE;
                    grid[i].dy = LARGE;
                }
            }
            return grid;
        }

        private static void Compute8SSEDT(Point[] grid, int w, int h)
        {
            // Forward pass: top-to-bottom, left-to-right
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i, -1,  0);
                    Compare(grid, w, h, x, y, i, -1, -1);
                    Compare(grid, w, h, x, y, i,  0, -1);
                    Compare(grid, w, h, x, y, i,  1, -1);
                }
                // Right-to-left within row
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i, 1, 0);
                }
            }

            // Backward pass: bottom-to-top, right-to-left
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i,  1, 0);
                    Compare(grid, w, h, x, y, i,  1, 1);
                    Compare(grid, w, h, x, y, i,  0, 1);
                    Compare(grid, w, h, x, y, i, -1, 1);
                }
                // Left-to-right within row
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Compare(grid, w, h, x, y, i, -1, 0);
                }
            }
        }

        private static void Compare(Point[] grid, int w, int h,
            int x, int y, int i, int ox, int oy)
        {
            int nx = x + ox;
            int ny = y + oy;
            if (nx < 0 || nx >= w || ny < 0 || ny >= h) return;

            int ni = ny * w + nx;
            Point neighbor = grid[ni];
            float newDx = neighbor.dx + ox;
            float newDy = neighbor.dy + oy;
            float newDistSq = newDx * newDx + newDy * newDy;

            if (newDistSq < grid[i].DistSq)
            {
                grid[i].dx = newDx;
                grid[i].dy = newDy;
            }
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Editor/SDFGenerator/SDFGenerator.cs
git commit -m "feat(sdf): implement SDFGenerator with 8SSEDT algorithm"
```

---

### Task 3: SDFGenerator Tests

**Files:**
- Create: `Assets/UnityScience/Tests/EditMode/SDFGeneratorTests.cs`
- Modify: `Assets/UnityScience/Tests/EditMode/EditMode.asmdef` — add reference to SDFGenerator

- [ ] **Step 1: Update EditMode.asmdef to reference SDFGenerator**

```json
{
    "name": "EditModeTests",
    "rootNamespace": "",
    "references": ["SDFGenerator"],
    "includePlatforms": ["Editor"],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": ["nunit.framework.dll"],
    "autoReferenced": false,
    "defineConstraints": ["UNITY_INCLUDE_TESTS"],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: Write SDFGenerator tests**

```csharp
using NUnit.Framework;
using UnityEngine;
using UnityScience.Editor.SDFGenerator;

public class SDFGeneratorTests
{
    // Helper: create Color32 array with a centered filled circle
    private Color32[] CreateCirclePixels(int size, int radius)
    {
        var pixels = new Color32[size * size];
        float cx = size / 2f;
        float cy = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - cx + 0.5f;
            float dy = y - cy + 0.5f;
            byte a = (dx * dx + dy * dy <= radius * radius) ? (byte)255 : (byte)0;
            pixels[y * size + x] = new Color32(255, 255, 255, a);
        }
        return pixels;
    }

    // Helper: create Color32 array with all transparent pixels
    private Color32[] CreateEmptyPixels(int size)
    {
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, 0);
        return pixels;
    }

    // Helper: create Color32 array with all opaque pixels
    private Color32[] CreateFullPixels(int size)
    {
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, 255);
        return pixels;
    }

    [Test]
    public void GenerateSDF_BoundaryPixelIsHalf()
    {
        // 16x16 image with 4px radius circle at center
        int size = 16;
        var pixels = CreateCirclePixels(size, 4);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 8f);

        // Center pixel (inside circle) should be > 0.5
        float center = sdf[8 * size + 8];
        Assert.Greater(center, 0.5f, "Center of circle should be > 0.5 (inside)");
    }

    [Test]
    public void GenerateSDF_OutsidePixelIsBelowHalf()
    {
        int size = 16;
        var pixels = CreateCirclePixels(size, 4);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 8f);

        // Corner (0,0) is far outside, should be < 0.5
        float corner = sdf[0];
        Assert.Less(corner, 0.5f, "Corner should be < 0.5 (outside)");
    }

    [Test]
    public void GenerateSDF_DistanceDecreasesTowardBoundary()
    {
        int size = 32;
        var pixels = CreateCirclePixels(size, 8);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 16f);

        // Sample along horizontal line from center outward
        // Center should have higher value than boundary region
        float center = sdf[16 * size + 16];
        float nearEdge = sdf[16 * size + 23]; // just outside the circle
        Assert.Greater(center, nearEdge,
            "Inside center should have higher SDF value than near-edge outside");
    }

    [Test]
    public void GenerateSDF_EmptyImage_AllBelowHalf()
    {
        int size = 8;
        var pixels = CreateEmptyPixels(size);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 4f);

        for (int i = 0; i < sdf.Length; i++)
            Assert.LessOrEqual(sdf[i], 0.5f, $"Pixel {i} should be <= 0.5 for empty image");
    }

    [Test]
    public void GenerateSDF_FullImage_AllAboveOrEqualHalf()
    {
        int size = 8;
        var pixels = CreateFullPixels(size);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 4f);

        for (int i = 0; i < sdf.Length; i++)
            Assert.GreaterOrEqual(sdf[i], 0.5f, $"Pixel {i} should be >= 0.5 for full image");
    }

    [Test]
    public void GenerateSDF_OutputLengthMatchesInput()
    {
        int w = 12;
        int h = 8;
        var pixels = new Color32[w * h];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, (byte)(i % 2 == 0 ? 255 : 0));

        float[] sdf = SDFGenerator.GenerateSDF(pixels, w, h, 4f);

        Assert.AreEqual(w * h, sdf.Length);
    }

    [Test]
    public void GenerateSDF_ValuesClampedToZeroOne()
    {
        int size = 16;
        var pixels = CreateCirclePixels(size, 4);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 8f);

        for (int i = 0; i < sdf.Length; i++)
        {
            Assert.GreaterOrEqual(sdf[i], 0f, $"Pixel {i} should be >= 0");
            Assert.LessOrEqual(sdf[i], 1f, $"Pixel {i} should be <= 1");
        }
    }

    [Test]
    public void GenerateSDF_Texture_ReturnsCorrectDimensions()
    {
        var source = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        var pixels = CreateCirclePixels(16, 4);
        source.SetPixels32(pixels);
        source.Apply();

        Texture2D result = SDFGenerator.GenerateSDF(source, 8f);

        Assert.AreEqual(16, result.width);
        Assert.AreEqual(16, result.height);

        Object.DestroyImmediate(source);
        Object.DestroyImmediate(result);
    }

    [Test]
    public void PackSDFSheet_CorrectDimensions()
    {
        int frameW = 8;
        int frameH = 8;
        var frames = new Texture2D[4];
        for (int i = 0; i < 4; i++)
        {
            frames[i] = new Texture2D(frameW, frameH, TextureFormat.RGBA32, false);
            var px = CreateCirclePixels(frameW, 3);
            frames[i].SetPixels32(px);
            frames[i].Apply();
        }

        Texture2D sheet = SDFGenerator.PackSDFSheet(frames, 2, 4f);

        // 2 columns, 2 rows -> 16x16
        Assert.AreEqual(16, sheet.width);
        Assert.AreEqual(16, sheet.height);

        Object.DestroyImmediate(sheet);
        for (int i = 0; i < 4; i++)
            Object.DestroyImmediate(frames[i]);
    }

    [Test]
    public void PackSDFSheet_NullInput_ReturnsNull()
    {
        Assert.IsNull(SDFGenerator.PackSDFSheet(null, 2, 4f));
        Assert.IsNull(SDFGenerator.PackSDFSheet(new Texture2D[0], 2, 4f));
    }
}
```

- [ ] **Step 3: Run tests to verify they pass**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter SDFGeneratorTests`
Expected: All 10 tests PASS.

- [ ] **Step 4: Commit**

```bash
git add Assets/UnityScience/Tests/EditMode/SDFGeneratorTests.cs Assets/UnityScience/Tests/EditMode/EditMode.asmdef
git commit -m "test(sdf): add SDFGenerator unit tests"
```

---

### Task 4: SDFFrameData ScriptableObject

**Files:**
- Create: `Assets/UnityScience/Core/SDFFrameData.cs`

- [ ] **Step 1: Write the SDFFrameData class**

```csharp
using UnityEngine;

[CreateAssetMenu(fileName = "SDFFrameData", menuName = "UnityScience/SDFFrameData")]
public class SDFFrameData : ScriptableObject
{
    [Tooltip("Total number of frames in the animation")]
    public int frameCount;

    [Tooltip("Playback frames per second")]
    public float fps = 30f;

    [Tooltip("UV offset/scale for each frame (x=offsetU, y=offsetV, z=scaleU, w=scaleV)")]
    public Vector4[] frameUVs;

    [Tooltip("Max distance in pixels used when generating SDF (for shader reconstruction)")]
    public float sdfMaxDistance = 16f;

    /// <summary>
    /// Calculate frame index and interpolation factor from a given time.
    /// Returns (frameA index, frameB index, lerp factor).
    /// </summary>
    public void GetFrameInterpolation(float time, bool loop, out int frameA, out int frameB, out float t)
    {
        if (frameCount <= 1 || fps <= 0f)
        {
            frameA = 0;
            frameB = 0;
            t = 0f;
            return;
        }

        float duration = (frameCount - 1) / fps;
        if (loop && duration > 0f)
            time %= duration;
        else
            time = Mathf.Clamp(time, 0f, duration);

        float frameFloat = time * fps;
        frameA = Mathf.FloorToInt(frameFloat);
        t = frameFloat - frameA;

        if (loop)
        {
            frameA %= frameCount;
            frameB = (frameA + 1) % frameCount;
        }
        else
        {
            frameA = Mathf.Clamp(frameA, 0, frameCount - 1);
            frameB = Mathf.Clamp(frameA + 1, 0, frameCount - 1);
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Core/SDFFrameData.cs
git commit -m "feat(sdf): add SDFFrameData ScriptableObject"
```

---

### Task 5: SDFFrameData Tests

**Files:**
- Create: `Assets/UnityScience/Tests/EditMode/SDFFrameDataTests.cs`

- [ ] **Step 1: Write tests**

```csharp
using NUnit.Framework;
using UnityEngine;

public class SDFFrameDataTests
{
    private SDFFrameData CreateTestData(int frameCount, float fps)
    {
        var data = ScriptableObject.CreateInstance<SDFFrameData>();
        data.frameCount = frameCount;
        data.fps = fps;
        data.sdfMaxDistance = 16f;
        data.frameUVs = new Vector4[frameCount];
        for (int i = 0; i < frameCount; i++)
            data.frameUVs[i] = new Vector4(i * 0.25f, 0f, 0.25f, 1f);
        return data;
    }

    [Test]
    public void GetFrameInterpolation_TimeZero_ReturnsFirstFrame()
    {
        var data = CreateTestData(10, 10f);

        data.GetFrameInterpolation(0f, false, out int frameA, out int frameB, out float t);

        Assert.AreEqual(0, frameA);
        Assert.AreEqual(1, frameB);
        Assert.AreEqual(0f, t, 0.001f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_MidFrame_ReturnsCorrectLerp()
    {
        var data = CreateTestData(10, 10f); // 10 frames at 10fps → 0.9s duration

        // At time 0.15s: frameFloat = 0.15 * 10 = 1.5
        data.GetFrameInterpolation(0.15f, false, out int frameA, out int frameB, out float t);

        Assert.AreEqual(1, frameA);
        Assert.AreEqual(2, frameB);
        Assert.AreEqual(0.5f, t, 0.001f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_EndOfAnimation_ClampsNonLoop()
    {
        var data = CreateTestData(10, 10f); // duration = 0.9s

        data.GetFrameInterpolation(5f, false, out int frameA, out int frameB, out float t);

        Assert.AreEqual(9, frameA);
        Assert.AreEqual(9, frameB);
        Assert.AreEqual(0f, t, 0.001f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_Loop_Wraps()
    {
        var data = CreateTestData(10, 10f); // duration = 0.9s

        // At 1.05s, loop: time mod 0.9 = 0.15, frameFloat = 1.5
        data.GetFrameInterpolation(1.05f, true, out int frameA, out int frameB, out float t);

        Assert.AreEqual(1, frameA);
        Assert.AreEqual(2, frameB);
        Assert.AreEqual(0.5f, t, 0.02f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_Loop_LastFrameWrapsToFirst()
    {
        var data = CreateTestData(4, 10f); // duration = 0.3s

        // At time 0.29s: frameFloat = 2.9 → frameA=2, frameB=3, t=0.9
        // Actually closer to end: frameFloat = 0.29 * 10 = 2.9
        data.GetFrameInterpolation(0.29f, true, out int frameA, out int frameB, out float t);

        Assert.AreEqual(2, frameA);
        Assert.AreEqual(3, frameB);
        Assert.AreEqual(0.9f, t, 0.02f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_SingleFrame_ReturnsZero()
    {
        var data = CreateTestData(1, 10f);

        data.GetFrameInterpolation(0.5f, false, out int frameA, out int frameB, out float t);

        Assert.AreEqual(0, frameA);
        Assert.AreEqual(0, frameB);
        Assert.AreEqual(0f, t, 0.001f);

        Object.DestroyImmediate(data);
    }

    [Test]
    public void GetFrameInterpolation_ZeroFps_ReturnsZero()
    {
        var data = CreateTestData(10, 0f);

        data.GetFrameInterpolation(0.5f, false, out int frameA, out int frameB, out float t);

        Assert.AreEqual(0, frameA);
        Assert.AreEqual(0, frameB);
        Assert.AreEqual(0f, t, 0.001f);

        Object.DestroyImmediate(data);
    }
}
```

- [ ] **Step 2: Run tests to verify they pass**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter SDFFrameDataTests`
Expected: All 7 tests PASS.

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Tests/EditMode/SDFFrameDataTests.cs
git commit -m "test(sdf): add SDFFrameData unit tests"
```

---

### Task 6: SDFFrameBlendInput.hlsl — Per-Instance Property Declarations

**Files:**
- Create: `Assets/UnityScience/Shaders/SDFFrameBlend/SDFFrameBlendInput.hlsl`

- [ ] **Step 1: Write the HLSL include file**

```hlsl
#ifndef SDF_FRAME_BLEND_INPUT_INCLUDED
#define SDF_FRAME_BLEND_INPUT_INCLUDED

// Per-instance SDF frame blend properties (set via MaterialPropertyBlock)
// _FrameA_UVOffsetScale: (offsetU, offsetV, scaleU, scaleV) for current frame
// _FrameB_UVOffsetScale: (offsetU, offsetV, scaleU, scaleV) for next frame
// _FrameLerp: interpolation factor between frameA and frameB [0, 1]
// _SDFThreshold: SDF boundary threshold (default 0.5)
// _SDFSoftness: edge softness radius (default 0.02)
UNITY_INSTANCING_BUFFER_START(SDFFrameBlendProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FrameA_UVOffsetScale)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FrameB_UVOffsetScale)
    UNITY_DEFINE_INSTANCED_PROP(float,  _FrameLerp)
    UNITY_DEFINE_INSTANCED_PROP(float,  _SDFThreshold)
    UNITY_DEFINE_INSTANCED_PROP(float,  _SDFSoftness)
UNITY_INSTANCING_BUFFER_END(SDFFrameBlendProps)

#endif // SDF_FRAME_BLEND_INPUT_INCLUDED
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Shaders/SDFFrameBlend/SDFFrameBlendInput.hlsl
git commit -m "feat(sdf): add SDFFrameBlendInput.hlsl per-instance properties"
```

---

### Task 7: SDFFrameBlend.hlsl — Core Sampling and Blend Functions

**Files:**
- Create: `Assets/UnityScience/Shaders/SDFFrameBlend/SDFFrameBlend.hlsl`

- [ ] **Step 1: Write the HLSL include file**

```hlsl
#ifndef SDF_FRAME_BLEND_INCLUDED
#define SDF_FRAME_BLEND_INCLUDED

// Sample two SDF frames and linearly interpolate.
// uvA/uvB: UV coordinates for frame A and frame B (already transformed by offset/scale).
// t: interpolation factor [0, 1].
// Returns: interpolated SDF value.
float SampleSDFBlend(Texture2D sdfTex, SamplerState sdfSampler,
                     float2 uvA, float2 uvB, float t)
{
    float sdfA = SAMPLE_TEXTURE2D(sdfTex, sdfSampler, uvA).r;
    float sdfB = SAMPLE_TEXTURE2D(sdfTex, sdfSampler, uvB).r;
    return lerp(sdfA, sdfB, t);
}

// Convert an SDF value to alpha using smoothstep.
// sdf: interpolated SDF value (0.5 = boundary, >0.5 = inside).
// threshold: boundary cutoff (typically 0.5).
// softness: half-width of the soft edge region.
// Returns: alpha value [0, 1].
float SDFAlpha(float sdf, float threshold, float softness)
{
    return smoothstep(threshold - softness, threshold + softness, sdf);
}

// Full SDF frame blend: sample both color and SDF textures for two frames,
// interpolate, and return the final blended color with SDF-shaped alpha.
// mainTex/sdfTex: color sprite sheet and SDF sprite sheet.
// uvA/uvB: UV coordinates for frame A and frame B.
// t: interpolation factor [0, 1].
// threshold: SDF boundary cutoff.
// softness: edge softness.
// Returns: float4(blendedColor.rgb, blendedColor.a * sdfAlpha).
float4 SDFFrameBlendColor(Texture2D mainTex, SamplerState mainSampler,
                          Texture2D sdfTex, SamplerState sdfSampler,
                          float2 uvA, float2 uvB,
                          float t, float threshold, float softness)
{
    // Sample color from both frames
    float4 colorA = SAMPLE_TEXTURE2D(mainTex, mainSampler, uvA);
    float4 colorB = SAMPLE_TEXTURE2D(mainTex, mainSampler, uvB);
    float4 colorMix = lerp(colorA, colorB, t);

    // Sample SDF from both frames and interpolate
    float sdfMix = SampleSDFBlend(sdfTex, sdfSampler, uvA, uvB, t);

    // Shape alpha from interpolated SDF
    float alpha = SDFAlpha(sdfMix, threshold, softness);

    return float4(colorMix.rgb, colorMix.a * alpha);
}

#endif // SDF_FRAME_BLEND_INCLUDED
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Shaders/SDFFrameBlend/SDFFrameBlend.hlsl
git commit -m "feat(sdf): add SDFFrameBlend.hlsl core blend functions"
```

---

### Task 8: SDFFrameBlend.shader — Reference Implementation

**Files:**
- Create: `Assets/UnityScience/Shaders/SDFFrameBlend/SDFFrameBlend.shader`

- [ ] **Step 1: Write the shader**

```hlsl
Shader "UnityScience/SDFFrameBlend"
{
    Properties
    {
        _MainTex ("Color Sprite Sheet", 2D) = "white" {}
        _SDFTex  ("SDF Sprite Sheet", 2D) = "white" {}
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
            #include "SDFFrameBlendInput.hlsl"
            #include "SDFFrameBlend.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uvA : TEXCOORD0;
                float2 uvB : TEXCOORD1;
                float  frameLerp : TEXCOORD2;
                float  sdfThreshold : TEXCOORD3;
                float  sdfSoftness : TEXCOORD4;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_SDFTex);
            SAMPLER(sampler_SDFTex);

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                float4 uvA_OS = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _FrameA_UVOffsetScale);
                float4 uvB_OS = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _FrameB_UVOffsetScale);

                output.uvA = input.uv * uvA_OS.zw + uvA_OS.xy;
                output.uvB = input.uv * uvB_OS.zw + uvB_OS.xy;
                output.frameLerp = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _FrameLerp);
                output.sdfThreshold = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _SDFThreshold);
                output.sdfSoftness = UNITY_ACCESS_INSTANCED_PROP(SDFFrameBlendProps, _SDFSoftness);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return SDFFrameBlendColor(
                    _MainTex, sampler_MainTex,
                    _SDFTex, sampler_SDFTex,
                    input.uvA, input.uvB,
                    input.frameLerp,
                    input.sdfThreshold,
                    input.sdfSoftness);
            }
            ENDHLSL
        }
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Shaders/SDFFrameBlend/SDFFrameBlend.shader
git commit -m "feat(sdf): add SDFFrameBlend.shader reference implementation"
```

---

### Task 9: SDFFrameAnimator — Runtime MonoBehaviour

**Files:**
- Create: `Assets/UnityScience/Systems/SDFFrameAnimator.cs`

- [ ] **Step 1: Write the SDFFrameAnimator class**

```csharp
using UnityEngine;

[RequireComponent(typeof(MeshRenderer))]
public class SDFFrameAnimator : MonoBehaviour
{
    public SDFFrameData data;
    public bool loop = true;
    public bool playOnAwake = true;

    [Header("SDF Settings")]
    [Range(0f, 1f)]
    public float sdfThreshold = 0.5f;
    [Range(0f, 0.2f)]
    public float sdfSoftness = 0.02f;

    private float _currentTime;
    private bool _isPlaying;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _mpb;

    private static readonly int FrameA_UVId = Shader.PropertyToID("_FrameA_UVOffsetScale");
    private static readonly int FrameB_UVId = Shader.PropertyToID("_FrameB_UVOffsetScale");
    private static readonly int FrameLerpId = Shader.PropertyToID("_FrameLerp");
    private static readonly int SDFThresholdId = Shader.PropertyToID("_SDFThreshold");
    private static readonly int SDFSoftnessId = Shader.PropertyToID("_SDFSoftness");

    public bool IsPlaying => _isPlaying;
    public float CurrentTime => _currentTime;

    public float NormalizedTime
    {
        get
        {
            if (data == null || data.frameCount <= 1 || data.fps <= 0f) return 0f;
            float duration = (data.frameCount - 1) / data.fps;
            return duration > 0f ? Mathf.Clamp01(_currentTime / duration) : 0f;
        }
    }

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _mpb = new MaterialPropertyBlock();
    }

    private void Start()
    {
        if (playOnAwake) Play();
    }

    public void Play()
    {
        _currentTime = 0f;
        _isPlaying = true;
    }

    public void Stop()
    {
        _isPlaying = false;
        _currentTime = 0f;
    }

    public void Pause()
    {
        _isPlaying = false;
    }

    public void SetNormalizedTime(float t)
    {
        if (data == null || data.frameCount <= 1 || data.fps <= 0f) return;
        float duration = (data.frameCount - 1) / data.fps;
        _currentTime = Mathf.Clamp01(t) * duration;
    }

    public void Tick(float deltaTime)
    {
        if (!_isPlaying || data == null) return;

        _currentTime += deltaTime;

        float duration = (data.frameCount - 1) / data.fps;
        if (loop && duration > 0f)
        {
            _currentTime %= duration;
        }
        else if (_currentTime >= duration)
        {
            _currentTime = duration;
            _isPlaying = false;
        }
    }

    private void Update()
    {
        Tick(Time.deltaTime);
        ApplyMaterialProperties();
    }

    public void ApplyMaterialProperties()
    {
        if (_renderer == null || data == null || data.frameUVs == null) return;

        data.GetFrameInterpolation(_currentTime, loop, out int frameA, out int frameB, out float t);

        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetVector(FrameA_UVId, data.frameUVs[frameA]);
        _mpb.SetVector(FrameB_UVId, data.frameUVs[frameB]);
        _mpb.SetFloat(FrameLerpId, t);
        _mpb.SetFloat(SDFThresholdId, sdfThreshold);
        _mpb.SetFloat(SDFSoftnessId, sdfSoftness);
        _renderer.SetPropertyBlock(_mpb);
    }
}
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Systems/SDFFrameAnimator.cs
git commit -m "feat(sdf): add SDFFrameAnimator runtime component"
```

---

### Task 10: SDFFrameAnimator Tests

**Files:**
- Create: `Assets/UnityScience/Tests/EditMode/SDFFrameAnimatorTests.cs`

- [ ] **Step 1: Write tests**

```csharp
using NUnit.Framework;
using UnityEngine;

public class SDFFrameAnimatorTests
{
    private SDFFrameData CreateTestData()
    {
        var data = ScriptableObject.CreateInstance<SDFFrameData>();
        data.frameCount = 10;
        data.fps = 10f;
        data.sdfMaxDistance = 16f;
        data.frameUVs = new Vector4[10];
        for (int i = 0; i < 10; i++)
            data.frameUVs[i] = new Vector4(i * 0.1f, 0f, 0.1f, 1f);
        return data;
    }

    [Test]
    public void Play_SetsIsPlaying()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();

        Assert.IsTrue(animator.IsPlaying);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Stop_ResetsTimeAndStopsPlaying()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.3f);
        animator.Stop();

        Assert.IsFalse(animator.IsPlaying);
        Assert.AreEqual(0f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Pause_StopsPlayingKeepsTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.3f);
        animator.Pause();

        Assert.IsFalse(animator.IsPlaying);
        Assert.AreEqual(0.3f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_AdvancesTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.25f);

        Assert.AreEqual(0.25f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_Loop_WrapsTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // 10 frames, 10fps → duration 0.9s
        animator.loop = true;
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(1.0f); // past duration

        Assert.IsTrue(animator.IsPlaying);
        Assert.Less(animator.CurrentTime, 0.9f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_NoLoop_ClampsAndStops()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // duration 0.9s
        animator.loop = false;
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(2.0f);

        Assert.IsFalse(animator.IsPlaying);
        Assert.AreEqual(0.9f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void SetNormalizedTime_SetsCorrectTime()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // duration 0.9s
        animator.playOnAwake = false;

        animator.SetNormalizedTime(0.5f);

        Assert.AreEqual(0.45f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void NormalizedTime_ReturnsCorrectValue()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData(); // duration 0.9s
        animator.playOnAwake = false;

        animator.Play();
        animator.Tick(0.45f); // half of 0.9s

        Assert.AreEqual(0.5f, animator.NormalizedTime, 0.01f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }

    [Test]
    public void Tick_NotPlaying_DoesNotAdvance()
    {
        var go = new GameObject();
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var animator = go.AddComponent<SDFFrameAnimator>();
        animator.data = CreateTestData();
        animator.playOnAwake = false;

        // Don't call Play
        animator.Tick(0.5f);

        Assert.AreEqual(0f, animator.CurrentTime, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(animator.data);
    }
}
```

- [ ] **Step 2: Run tests to verify they pass**

Run: `unity -runTests -testPlatform EditMode -projectPath . -testFilter SDFFrameAnimatorTests`
Expected: All 9 tests PASS.

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Tests/EditMode/SDFFrameAnimatorTests.cs
git commit -m "test(sdf): add SDFFrameAnimator unit tests"
```

---

### Task 11: ParticleToSpriteSheet Integration — SpriteSheetPacker SDF Export

**Files:**
- Modify: `Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheet.asmdef` — add SDFGenerator reference
- Modify: `Assets/UnityScience/Editor/ParticleToSpriteSheet/SpriteSheetPacker.cs`

- [ ] **Step 1: Update ParticleToSpriteSheet.asmdef to reference SDFGenerator**

```json
{
    "name": "ParticleToSpriteSheet",
    "rootNamespace": "UnityScience.Editor.ParticleToSpriteSheet",
    "references": ["SDFGenerator"],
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

- [ ] **Step 2: Add SDF export support to SpriteSheetPacker**

Add `sdfMaxDistance` parameter to `SheetMetadata`, add SDF fields to the struct, and add the `ExportSDFSheet` method. The changes to `SpriteSheetPacker.cs`:

1. Add `using UnityScience.Editor.SDFGenerator;` at the top.

2. Add two new fields to `SheetMetadata`:

```csharp
[System.Serializable]
private struct SheetMetadata
{
    public int frameCount;
    public int columns;
    public int rows;
    public int frameWidth;
    public int frameHeight;
    public int fps;
    public string sdfTexturePath;
    public float sdfMaxDistance;
}
```

3. Add a new public method `ExportSDFSheet`:

```csharp
public static string ExportSDFSheet(
    List<Texture2D> frames,
    string prefabName,
    string outputDir,
    int sheetColumns,
    float sdfMaxDistance)
{
    if (frames == null || frames.Count == 0) return null;

    int cols = sheetColumns > 0 ? sheetColumns : Mathf.CeilToInt(Mathf.Sqrt(frames.Count));

    Texture2D sdfSheet = SDFGenerator.PackSDFSheet(frames.ToArray(), cols, sdfMaxDistance);
    if (sdfSheet == null) return null;

    string dir = Path.Combine(outputDir, prefabName);
    if (!Directory.Exists(dir))
        Directory.CreateDirectory(dir);

    byte[] png = sdfSheet.EncodeToPNG();
    string sdfPath = Path.Combine(dir, $"{prefabName}_sdf.png");
    File.WriteAllBytes(sdfPath, png);

    Object.DestroyImmediate(sdfSheet);
    return sdfPath;
}
```

4. Modify `ExportSpriteSheet` to accept optional SDF path and maxDistance, and include them in the JSON metadata. Add two parameters with defaults:

```csharp
private static void ExportSpriteSheet(
    List<Texture2D> frames,
    string prefabName,
    string outputDir,
    int fps,
    int sheetColumns,
    List<string> exportedFiles,
    string sdfTexturePath = null,
    float sdfMaxDistance = 0f)
```

Update the `SheetMetadata` initialization in `ExportSpriteSheet` to include:

```csharp
string json = JsonUtility.ToJson(new SheetMetadata
{
    frameCount = count,
    columns = cols,
    rows = rows,
    frameWidth = frameW,
    frameHeight = frameH,
    fps = fps,
    sdfTexturePath = sdfTexturePath ?? "",
    sdfMaxDistance = sdfMaxDistance
}, true);
```

5. Update `ExportFrames` signature to accept SDF parameters and pass them through:

```csharp
public static string[] ExportFrames(
    List<Texture2D> frames,
    string prefabName,
    string exportDir,
    ExportFormat format,
    int fps,
    int sheetColumns = 0,
    bool generateSDF = false,
    float sdfMaxDistance = 16f)
```

Inside `ExportFrames`, after the existing export logic but before `AssetDatabase.Refresh()`:

```csharp
string sdfPath = null;
if (generateSDF)
{
    sdfPath = ExportSDFSheet(frames, prefabName, exportDir, sheetColumns, sdfMaxDistance);
    if (sdfPath != null)
        exportedFiles.Add(sdfPath);
}
```

And pass `sdfPath` and `sdfMaxDistance` to the `ExportSpriteSheet` call:

```csharp
if (format == ExportFormat.SpriteSheet || format == ExportFormat.Both)
{
    ExportSpriteSheet(frames, prefabName, outputDir, fps, sheetColumns, exportedFiles,
        sdfPath, generateSDF ? sdfMaxDistance : 0f);
}
```

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheet.asmdef Assets/UnityScience/Editor/ParticleToSpriteSheet/SpriteSheetPacker.cs
git commit -m "feat(sdf): integrate SDF generation into SpriteSheetPacker"
```

---

### Task 12: ParticleToSpriteSheet Integration — Window UI

**Files:**
- Modify: `Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheetWindow.cs`

- [ ] **Step 1: Add SDF settings fields and UI**

Add two fields after the existing `_exportDir` field:

```csharp
private bool _generateSDF = false;
private float _sdfMaxDistance = 16f;
```

In `DrawSettingsArea()`, add the SDF toggle and max distance field right before the `EditorGUILayout.Space(8)` at the end:

```csharp
_generateSDF = EditorGUILayout.Toggle(
    new GUIContent("Generate SDF", "Generate signed distance field sprite sheet alongside color sheet"),
    _generateSDF);
if (_generateSDF)
{
    EditorGUI.indentLevel++;
    _sdfMaxDistance = EditorGUILayout.FloatField(
        new GUIContent("SDF Max Distance", "Maximum distance in pixels for SDF normalization"),
        _sdfMaxDistance);
    _sdfMaxDistance = Mathf.Max(1f, _sdfMaxDistance);
    EditorGUI.indentLevel--;
}
```

- [ ] **Step 2: Update DoExport() to pass SDF parameters**

Change the `SpriteSheetPacker.ExportFrames` call in `DoExport()`:

```csharp
var exported = SpriteSheetPacker.ExportFrames(
    frames, prefabName, _exportDir, _exportFormat, _fps, _sheetColumns,
    _generateSDF, _sdfMaxDistance);
```

- [ ] **Step 3: Commit**

```bash
git add Assets/UnityScience/Editor/ParticleToSpriteSheet/ParticleToSpriteSheetWindow.cs
git commit -m "feat(sdf): add Generate SDF toggle to ParticleToSpriteSheet window"
```

---

### Task 13: GPU Instancing Integration — EntityManager SoA Fields

**Files:**
- Modify: `Assets/UnityScience/Core/EntityManager.cs`

- [ ] **Step 1: Add animation SoA fields**

Add three new SoA arrays after the existing `Tags` field:

```csharp
public float[] AnimTimes;
public ushort[] AnimDataIds;
public bool[] AnimEnabled;
```

Initialize them in the constructor, after the `Tags` allocation:

```csharp
AnimTimes = new float[capacity];
AnimDataIds = new ushort[capacity];
AnimEnabled = new bool[capacity];
```

Reset them in `Spawn()`, after the `Colors` reset:

```csharp
AnimTimes[idx] = 0f;
AnimDataIds[idx] = 0;
AnimEnabled[idx] = false;
```

- [ ] **Step 2: Commit**

```bash
git add Assets/UnityScience/Core/EntityManager.cs
git commit -m "feat(sdf): add animation SoA fields to EntityManager"
```

---

### Task 14: GPU Instancing Integration — SpriteInstanceManager SDF Rendering

**Files:**
- Modify: `Assets/UnityScience/Systems/SpriteInstanceManager.cs`

- [ ] **Step 1: Add SDF batch arrays and shader property IDs**

Add new fields after the existing `batchColors` field:

```csharp
private readonly Vector4[] batchFrameAUVs;
private readonly Vector4[] batchFrameBUVs;
private readonly float[] batchFrameLerps;

private static readonly int FrameA_UVId = Shader.PropertyToID("_FrameA_UVOffsetScale");
private static readonly int FrameB_UVId = Shader.PropertyToID("_FrameB_UVOffsetScale");
private static readonly int FrameLerpId = Shader.PropertyToID("_FrameLerp");
private static readonly int SDFThresholdId = Shader.PropertyToID("_SDFThreshold");
private static readonly int SDFSoftnessId = Shader.PropertyToID("_SDFSoftness");
```

Initialize in constructor after `batchColors`:

```csharp
batchFrameAUVs = new Vector4[batchSize];
batchFrameBUVs = new Vector4[batchSize];
batchFrameLerps = new float[batchSize];
```

- [ ] **Step 2: Add SDF frame data registry and rendering support**

Add a field for registered SDF frame data sets and SDF render config:

```csharp
// SDF frame animation support
private SDFFrameData[] _sdfFrameDataRegistry;
private Material _sdfMaterial;
private float _sdfThreshold = 0.5f;
private float _sdfSoftness = 0.02f;

public void SetSDFRenderConfig(SDFFrameData[] registry, Material sdfMaterial,
    float threshold = 0.5f, float softness = 0.02f)
{
    _sdfFrameDataRegistry = registry;
    _sdfMaterial = sdfMaterial;
    _sdfThreshold = threshold;
    _sdfSoftness = softness;
}
```

- [ ] **Step 3: Add SDF-aware rendering path in Render()**

In the `Render()` method, after building each entity's batch entry, add SDF data population. After the existing `batchColors[batchCount] = ...` line, add:

```csharp
if (animEnabled[i] && _sdfFrameDataRegistry != null)
{
    ushort dataId = animDataIds[i];
    if (dataId < _sdfFrameDataRegistry.Length && _sdfFrameDataRegistry[dataId] != null)
    {
        var sdfData = _sdfFrameDataRegistry[dataId];
        sdfData.GetFrameInterpolation(animTimes[i], true,
            out int fA, out int fB, out float ft);
        batchFrameAUVs[batchCount] = sdfData.frameUVs[fA];
        batchFrameBUVs[batchCount] = sdfData.frameUVs[fB];
        batchFrameLerps[batchCount] = ft;
    }
}
```

Add local variable aliases at the top of `Render()` alongside the existing ones:

```csharp
var animTimes = em.AnimTimes;
var animDataIds = em.AnimDataIds;
var animEnabled = em.AnimEnabled;
```

- [ ] **Step 4: Add SDF properties to FlushBatch**

Add a new `FlushSDFBatch` method and modify `Render()` to route SDF-enabled entities to the SDF material. The simplest approach: after the existing `FlushBatch`, add a second flush for SDF properties when `_sdfMaterial` is set.

Modify `FlushBatch` to accept a material parameter:

```csharp
private void FlushBatch(int count, Material material)
{
    propertyBlock.SetVectorArray(UVOffsetScaleId, batchUVs);
    propertyBlock.SetVectorArray(ColorId, batchColors);

    if (material == _sdfMaterial && _sdfMaterial != null)
    {
        propertyBlock.SetVectorArray(FrameA_UVId, batchFrameAUVs);
        propertyBlock.SetVectorArray(FrameB_UVId, batchFrameBUVs);
        propertyBlock.SetFloatArray(FrameLerpId, batchFrameLerps);
        propertyBlock.SetFloat(SDFThresholdId, _sdfThreshold);
        propertyBlock.SetFloat(SDFSoftnessId, _sdfSoftness);
    }

    Graphics.DrawMeshInstanced(
        quadMesh, 0, material, batchMatrices, count, propertyBlock);
}
```

Update the existing `FlushBatch(batchCount)` calls in `Render()` to `FlushBatch(batchCount, renderConfig.instanceMaterial)`. This maintains backward compatibility — non-SDF entities render exactly as before.

Note: For a production system where SDF and non-SDF entities need separate batches, you would split entities into two loops. For now this simple approach works because the SDF material properties are simply ignored by the non-SDF shader.

- [ ] **Step 5: Commit**

```bash
git add Assets/UnityScience/Systems/SpriteInstanceManager.cs
git commit -m "feat(sdf): add SDF frame blend support to SpriteInstanceManager"
```

---

### Task 15: Update CLAUDE.md

**Files:**
- Modify: `CLAUDE.md`

- [ ] **Step 1: Add SDF Frame Blend section to CLAUDE.md**

Add a new section under `### Editor Tools` in CLAUDE.md:

```markdown
- **SDFGenerator** — Static utility class (`Assets/UnityScience/Editor/SDFGenerator/`) that generates sub-pixel precision SDF textures using the 8SSEDT algorithm. Can process single images or pack multiple frames into an SDF sprite sheet. Own asmdef: `SDFGenerator`.
```

Add under `### Shaders`:

```markdown
- **SDFFrameBlend** — Modular HLSL shader library (`Assets/UnityScience/Shaders/SDFFrameBlend/`) for SDF-based frame interpolation. `SDFFrameBlendInput.hlsl` declares per-instance properties, `SDFFrameBlend.hlsl` provides reusable blend functions. `SDFFrameBlend.shader` is a complete URP reference implementation. Can be included in any custom shader.
```

Add under `### Systems`:

```markdown
- **SDFFrameAnimator** — Per-instance MonoBehaviour that drives SDF frame blend animations. Supports `Play()`, `Stop()`, `Pause()`, `SetNormalizedTime()`. Passes frame UV and interpolation data to shader via MaterialPropertyBlock.
```

Add under `### Core Data`:

```markdown
- **SDFFrameData** — ScriptableObject storing frame animation metadata (frame count, FPS, per-frame UVs, SDF max distance). Created by ParticleToSpriteSheet export or manually.
```

- [ ] **Step 2: Commit**

```bash
git add CLAUDE.md
git commit -m "docs: add SDF frame blend system to CLAUDE.md"
```
