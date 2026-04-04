using NUnit.Framework;
using UnityEngine;
using UnityScience.Editor.SDFGenerator;

public class SDFGeneratorTests
{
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

    private Color32[] CreateEmptyPixels(int size)
    {
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, 0);
        return pixels;
    }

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
        int size = 16;
        var pixels = CreateCirclePixels(size, 4);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 8f);
        float center = sdf[8 * size + 8];
        Assert.Greater(center, 0.5f, "Center of circle should be > 0.5 (inside)");
    }

    [Test]
    public void GenerateSDF_OutsidePixelIsBelowHalf()
    {
        int size = 16;
        var pixels = CreateCirclePixels(size, 4);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 8f);
        float corner = sdf[0];
        Assert.Less(corner, 0.5f, "Corner should be < 0.5 (outside)");
    }

    [Test]
    public void GenerateSDF_DistanceDecreasesTowardBoundary()
    {
        int size = 32;
        var pixels = CreateCirclePixels(size, 8);
        float[] sdf = SDFGenerator.GenerateSDF(pixels, size, size, 16f);
        float center = sdf[16 * size + 16];
        float nearEdge = sdf[16 * size + 23];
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
