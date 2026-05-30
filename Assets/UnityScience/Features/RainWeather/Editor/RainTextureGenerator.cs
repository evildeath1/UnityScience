using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 程序化生成 RainWeather 所需的两张贴图：
/// - RainStreak.png：竖向雨丝条纹（横向 Repeat、纵向整数周期 → 纵向滚动无缝）；
/// - RainNoise.png：tileable fBm 噪声（复用 FogTextureGenerator 同款 4-corner blend，供雨丝横扰 + 地面湿润）。
/// 生成后回填 Demos/Configs/RainWeatherConfig.asset（缺则创建）。
/// 菜单：Tools/UnityScience/RainWeather/Generate Textures
/// </summary>
public static class RainTextureGenerator
{
    private const string TexDir = "Assets/UnityScience/Features/RainWeather/Runtime/Textures";
    private const string CfgDir = "Assets/UnityScience/Demos/Configs";
    private const string RainName = "RainStreak.png";
    private const string NoiseName = "RainNoise.png";
    private const int TexSize = 512;

    [MenuItem("Tools/UnityScience/RainWeather/Generate Textures")]
    public static void GenerateMenu()
    {
        Generate();
        EditorUtility.DisplayDialog(
            "RainWeather 贴图生成",
            $"已生成：\n{TexDir}/{RainName}\n{TexDir}/{NoiseName}\n并回填 {CfgDir}/RainWeatherConfig.asset。",
            "好的");
    }

    /// <summary>公开入口：供 SceneBuilder 在缺资源时直接调用。</summary>
    public static void Generate()
    {
        try
        {
            EditorUtility.DisplayProgressBar("RainTextureGenerator", "准备目录", 0f);
            EnsureDirectory(TexDir);
            EnsureDirectory(CfgDir);

            EditorUtility.DisplayProgressBar("RainTextureGenerator", "生成雨丝条纹 RainStreak.png", 0.15f);
            string rainPath = $"{TexDir}/{RainName}";
            GenerateRainPng(rainPath);

            EditorUtility.DisplayProgressBar("RainTextureGenerator", "生成无缝噪声 RainNoise.png", 0.5f);
            string noisePath = $"{TexDir}/{NoiseName}";
            GenerateNoisePng(noisePath);

            EditorUtility.DisplayProgressBar("RainTextureGenerator", "刷新 AssetDatabase", 0.8f);
            AssetDatabase.Refresh();
            ConfigureImporter(rainPath);
            ConfigureImporter(noisePath);

            EditorUtility.DisplayProgressBar("RainTextureGenerator", "回填 RainWeatherConfig.asset", 0.95f);
            var rainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(rainPath);
            var noiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(noisePath);
            var cfg = GetOrCreateConfig();
            cfg.rainTex = rainTex;
            cfg.noiseTex = noiseTex;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();

            Debug.Log("[RainTextureGenerator] 已生成雨丝/噪声贴图并回填 RainWeatherConfig");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---------------- 贴图生成 ----------------

    // 雨丝：竖向条纹。按列独立（横向 Repeat 天然无缝），沿 y 用整数周期 sin → 纵向滚动 wrap 连续。
    private static void GenerateRainPng(string path)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
        var pixels = new Color[TexSize * TexSize];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(0f, 0f, 0f, 1f);

        var rng = new System.Random(12345);
        for (int x = 0; x < TexSize; x++)
        {
            // 约 35% 的列有雨丝
            if (rng.NextDouble() > 0.35) continue;
            float brightness = 0.5f + (float)rng.NextDouble() * 0.5f;
            int period = 2 + rng.Next(0, 4);                       // 整数周期 → 纵向无缝
            float phase = (float)rng.NextDouble() * Mathf.PI * 2f;

            for (int y = 0; y < TexSize; y++)
            {
                float v = y / (float)TexSize;
                float seg = Mathf.Sin(v * Mathf.PI * 2f * period + phase) * 0.5f + 0.5f;
                seg = Mathf.Pow(seg, 3f);                          // 拉成细长雨丝
                float val = brightness * seg;
                int idx = y * TexSize + x;
                pixels[idx] = new Color(val, val, val, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateNoisePng(string path)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
        var pixels = new Color[TexSize * TexSize];

        const int octaves = 4;
        Vector2 phase = new Vector2(37.2f, 91.5f);
        for (int y = 0; y < TexSize; y++)
        {
            float v = y / (float)TexSize;
            for (int x = 0; x < TexSize; x++)
            {
                float u = x / (float)TexSize;
                float fbm = TileableFbm(u, v, octaves, 4f, phase);
                float n = Mathf.SmoothStep(0.2f, 0.8f, fbm);
                pixels[y * TexSize + x] = new Color(n, n, n, 1f);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    // ---------------- 无缝噪声（复用 FogTextureGenerator 同款算法）----------------

    private static float TileableFbm(float u, float v, int octaves, float baseFreq, Vector2 phase)
    {
        float total = 0f, amp = 1f, freq = baseFreq, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            total += TileablePerlin(u, v, freq, phase) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return total / Mathf.Max(0.0001f, norm);
    }

    private static float TileablePerlin(float u, float v, float freq, Vector2 phase)
    {
        float fu = u * freq + phase.x;
        float fv = v * freq + phase.y;
        float n00 = Mathf.PerlinNoise(fu, fv);
        float n10 = Mathf.PerlinNoise(fu - freq, fv);
        float n01 = Mathf.PerlinNoise(fu, fv - freq);
        float n11 = Mathf.PerlinNoise(fu - freq, fv - freq);
        float a = Mathf.Lerp(n00, n10, u);
        float b = Mathf.Lerp(n01, n11, u);
        return Mathf.Lerp(a, b, v);
    }

    // ---------------- 工具 ----------------

    private static void ConfigureImporter(string assetPath)
    {
        var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Default;
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.filterMode = FilterMode.Bilinear;
        imp.mipmapEnabled = true;
        imp.sRGBTexture = false;                  // 雨丝/噪声当数据用，线性
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.SaveAndReimport();
    }

    private static RainWeatherConfig GetOrCreateConfig()
    {
        string path = $"{CfgDir}/RainWeatherConfig.asset";
        var cfg = AssetDatabase.LoadAssetAtPath<RainWeatherConfig>(path);
        if (cfg == null)
        {
            cfg = ScriptableObject.CreateInstance<RainWeatherConfig>();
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
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
