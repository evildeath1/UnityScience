using UnityEngine;

/// <summary>
/// 迷雾 Mask 网格的 CPU 端数据 + GPU 端贴图持有者。
/// R 通道 = 已/未解锁的离散数据；G 通道 = 选中标记；B 通道 = 溶解进度（0-255 缓动）。
/// 仅在标记 dirty 后才 Apply 上传 GPU，避免每帧无脑拷贝。
/// </summary>
internal sealed class FogGrid
{
    public readonly int N;
    public readonly Texture2D Tex;

    private readonly Color32[] pixels;
    private bool dirty;

    public FogGrid(int n)
    {
        if (n <= 0)
        {
            Debug.LogError("[FogGrid] gridSize 必须大于 0");
            n = 1;
        }

        N = n;
        pixels = new Color32[n * n];
        // 初始：R=0 全部未解锁，G=0 无选中，B=0 溶解 0，A=255 让贴图不参与 alpha 影响
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color32(0, 0, 0, 255);
        }

        // Bilinear 让相邻格子之间 m.b 平滑过渡 0→1，避免溶解动画的方形锐边
        // 由于 WorldToCell 仍按 Floor 取整，点击精度不受影响
        Tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
        {
            name = "FogOfWar_Mask",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave,
        };
        Tex.SetPixels32(pixels);
        Tex.Apply(false, false);
        dirty = false;
    }

    public int Index(int x, int y) => y * N + x;

    public bool InBounds(int x, int y) => (uint)x < (uint)N && (uint)y < (uint)N;

    public void WriteR(int idx, byte v)
    {
        var c = pixels[idx];
        if (c.r == v) return;
        c.r = v;
        pixels[idx] = c;
        dirty = true;
    }

    public void WriteG(int idx, byte v)
    {
        var c = pixels[idx];
        if (c.g == v) return;
        c.g = v;
        pixels[idx] = c;
        dirty = true;
    }

    public void WriteB(int idx, byte v)
    {
        var c = pixels[idx];
        if (c.b == v) return;
        c.b = v;
        pixels[idx] = c;
        dirty = true;
    }

    public byte ReadR(int idx) => pixels[idx].r;
    public byte ReadG(int idx) => pixels[idx].g;
    public byte ReadB(int idx) => pixels[idx].b;

    /// <summary>
    /// 把 CPU 端 pixels 上传到 GPU。脏标志为 false 时直接跳过。
    /// </summary>
    public void Apply()
    {
        if (!dirty) return;
        Tex.SetPixels32(pixels);
        Tex.Apply(false, false);
        dirty = false;
    }

    public void Dispose()
    {
        if (Tex != null)
        {
            Object.Destroy(Tex);
        }
    }
}
