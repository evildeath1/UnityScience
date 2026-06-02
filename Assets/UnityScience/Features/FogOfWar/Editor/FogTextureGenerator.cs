using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 程序化生成 FogOfWar 所需的两张贴图（Cloud.png / Dissolve.png），
/// 并创建/重置 Demos/Configs/FogOfWarConfig.asset 到推荐参数。
/// 关键：噪声用 4-corner blend tileable Perlin，让贴图在 Repeat wrap 时
/// 边界完全无缝，消除"明显裂缝"。
/// 菜单：Tools/UnityScience/Fog Texture Generator
/// </summary>
public static class FogTextureGenerator
{
    private const string TexDir   = "Assets/UnityScience/Features/FogOfWar/Runtime/Textures";
    private const string CfgDir   = "Assets/UnityScience/Demos/Configs";
    private const string CloudName    = "Cloud.png";
    private const string DissolveName = "Dissolve.png";
    private const int    TexSize  = 512;

    [MenuItem("Tools/UnityScience/FogOfWar/Generate Textures")]
    public static void GenerateMenu()
    {
        Generate();
        EditorUtility.DisplayDialog(
            "FogOfWar 贴图生成",
            $"已生成无缝噪声贴图：\n{TexDir}/{CloudName}\n{TexDir}/{DissolveName}\n并重置 {CfgDir}/FogOfWarConfig.asset 到推荐参数。",
            "好的");
    }

    /// <summary>
    /// 公开入口：供 SceneBuilder 在缺少资源时直接调用。
    /// </summary>
    public static void Generate()
    {
        try
        {
            EditorUtility.DisplayProgressBar("FogTextureGenerator", "准备目录", 0f);
            EnsureDirectory(TexDir);
            EnsureDirectory(CfgDir);

            EditorUtility.DisplayProgressBar("FogTextureGenerator", "生成无缝云贴图 Cloud.png", 0.1f);
            string cloudPath = $"{TexDir}/{CloudName}";
            GenerateCloudPng(cloudPath);

            EditorUtility.DisplayProgressBar("FogTextureGenerator", "生成无缝溶解贴图 Dissolve.png", 0.5f);
            string dissolvePath = $"{TexDir}/{DissolveName}";
            GenerateDissolvePng(dissolvePath);

            EditorUtility.DisplayProgressBar("FogTextureGenerator", "刷新 AssetDatabase", 0.8f);
            AssetDatabase.Refresh();

            ConfigureImporter(cloudPath, sRGB: true);
            ConfigureImporter(dissolvePath, sRGB: false);

            EditorUtility.DisplayProgressBar("FogTextureGenerator", "重置 FogOfWarConfig.asset", 0.95f);
            var cloudTex    = AssetDatabase.LoadAssetAtPath<Texture2D>(cloudPath);
            var dissolveTex = AssetDatabase.LoadAssetAtPath<Texture2D>(dissolvePath);
            var cfg = GetOrCreateConfig();
            ResetConfigToRecommended(cfg, cloudTex, dissolveTex);
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();

            Debug.Log("[FogTextureGenerator] 已生成无缝 Cloud / Dissolve 并把 FogOfWarConfig 重置到推荐参数");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---------------- 贴图生成 ----------------

    private static void GenerateCloudPng(string path)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
        var pixels = new Color[TexSize * TexSize];

        // 4 个 octave，越高频率振幅越小，营造云的层次
        const int octaves = 4;
        Vector2 phase = new Vector2(Random.Range(0f, 100f), Random.Range(0f, 100f));

        for (int y = 0; y < TexSize; y++)
        {
            float v = y / (float)TexSize;
            for (int x = 0; x < TexSize; x++)
            {
                float u = x / (float)TexSize;
                float fbm = TileableFbm(u, v, octaves, baseFreq: 3f, phase);
                // 拉对比，让云有"团"
                float lum = Mathf.SmoothStep(0.28f, 0.82f, fbm);
                // 轻微冷色偏移，让云不是纯灰
                pixels[y * TexSize + x] = new Color(
                    lum * 0.96f + 0.04f,
                    lum * 0.98f + 0.02f,
                    lum,
                    1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        byte[] png = tex.EncodeToPNG();
        File.WriteAllBytes(path, png);
        Object.DestroyImmediate(tex);
    }

    private static void GenerateDissolvePng(string path)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
        var pixels = new Color[TexSize * TexSize];

        // 高频细碎噪声，溶解时形成"碎边"
        const int octaves = 3;
        Vector2 phase = new Vector2(Random.Range(200f, 300f), Random.Range(200f, 300f));

        for (int y = 0; y < TexSize; y++)
        {
            float v = y / (float)TexSize;
            for (int x = 0; x < TexSize; x++)
            {
                float u = x / (float)TexSize;
                float fbm = TileableFbm(u, v, octaves, baseFreq: 5f, phase);
                float n01 = Mathf.SmoothStep(0.18f, 0.82f, fbm);
                pixels[y * TexSize + x] = new Color(n01, n01, n01, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        byte[] png = tex.EncodeToPNG();
        File.WriteAllBytes(path, png);
        Object.DestroyImmediate(tex);
    }

    // ---------------- 无缝噪声 ----------------

    /// <summary>
    /// 4-corner blend 实现的无缝 fBm。
    /// 在 (u,v) ∈ [0,1)² 域内 wrap：贴图边界完全连续，Repeat 采样不再有可见接缝。
    /// 每个 octave 频率翻倍、振幅减半，模拟自然云的多尺度结构。
    /// </summary>
    private static float TileableFbm(float u, float v, int octaves, float baseFreq, Vector2 phase)
    {
        float total = 0f;
        float amp = 1f;
        float freq = baseFreq;
        float norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            total += TileablePerlin(u, v, freq, phase) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return total / Mathf.Max(0.0001f, norm);
    }

    /// <summary>
    /// 单 octave 的无缝 Perlin：在 (u,v) ∈ [0,1)² 上 wrap。
    /// 算法：在 4 个偏移版本上做双线性插值，使得
    /// noise(0, v) ≡ noise(1, v) 且 noise(u, 0) ≡ noise(u, 1)，从而 PNG 边界严格连续。
    /// </summary>
    private static float TileablePerlin(float u, float v, float freq, Vector2 phase)
    {
        float fu = u * freq + phase.x;
        float fv = v * freq + phase.y;

        float n00 = Mathf.PerlinNoise(fu,        fv);
        float n10 = Mathf.PerlinNoise(fu - freq, fv);
        float n01 = Mathf.PerlinNoise(fu,        fv - freq);
        float n11 = Mathf.PerlinNoise(fu - freq, fv - freq);

        // 权重：右下角权重 = u*v，左上角权重 = (1-u)*(1-v)
        float a = Mathf.Lerp(n00, n10, u);
        float b = Mathf.Lerp(n01, n11, u);
        return Mathf.Lerp(a, b, v);
    }

    // ---------------- Config 重置 ----------------

    /// <summary>
    /// 把 Config 重置到经过手动调试的推荐参数：
    /// - 云块更大、流速更自然
    /// - 边缘扰动更明显
    /// - 贴图引用回填
    /// 调用此方法会覆盖用户的手动 tweak，仅在"重新生成贴图"流程触发。
    /// </summary>
    private static void ResetConfigToRecommended(FogOfWarConfig cfg, Texture2D cloudTex, Texture2D dissolveTex)
    {
        cfg.cloudTex          = cloudTex;
        cfg.dissolveTex       = dissolveTex;
        cfg.cloudTilingA      = new Vector2(0.018f, 0.018f);
        cfg.cloudTilingB      = new Vector2(0.032f, 0.032f);
        cfg.cloudSpeedA       = new Vector2(0.025f, 0.012f);
        cfg.cloudSpeedB       = new Vector2(-0.018f, -0.028f);
        cfg.edgeSoftness      = 0.5f;
        cfg.edgeDistortStrength = 1.2f;  // 单位是"格子数"：1.2 ≈ 最大 ±0.6 格偏移
        cfg.edgeOffsetXY      = Vector2.zero;
    }

    private static void ConfigureImporter(string assetPath, bool sRGB)
    {
        var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (imp == null) return;
        imp.textureType        = TextureImporterType.Default;
        imp.wrapMode           = TextureWrapMode.Repeat;
        imp.filterMode         = FilterMode.Bilinear;
        imp.mipmapEnabled      = true;
        imp.sRGBTexture        = sRGB;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.SaveAndReimport();
    }

    private static FogOfWarConfig GetOrCreateConfig()
    {
        string path = $"{CfgDir}/FogOfWarConfig.asset";
        var cfg = AssetDatabase.LoadAssetAtPath<FogOfWarConfig>(path);
        if (cfg == null)
        {
            cfg = ScriptableObject.CreateInstance<FogOfWarConfig>();
            AssetDatabase.CreateAsset(cfg, path);
        }
        return cfg;
    }

    private static void EnsureDirectory(string assetDir)
    {
        if (AssetDatabase.IsValidFolder(assetDir)) return;
        string[] parts = assetDir.Split('/');
        string current = parts[0]; // "Assets"
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
