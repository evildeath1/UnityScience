using UnityEditor;
using UnityEngine;

/// <summary>
/// Glass2D 编辑器辅助：一键创建带 UnityScience/Glass2D 材质 + Glass2DSurface 组件的玻璃 Quad，
/// 提供 毛玻璃 / 清玻璃 / 彩色 / 碎裂 四种预设（参数写在 Surface 上，经 MPB 生效；共用一份材质）。
/// 菜单：Tools > UnityScience > Glass2D > Create ...
/// </summary>
public static class Glass2DMenu
{
    private const string MaterialDir = "Assets/UnityScience/Demos/Configs";

    [MenuItem("Tools/UnityScience/Glass2D/Create Frosted Glass (毛玻璃)")]
    public static void CreateFrosted()
    {
        var s = CreateGlassQuad("Glass_Frosted");
        if (s == null) return;
        s.frostStrength = 0.9f;
        s.tint = new Color(0.95f, 0.97f, 1f, 0.55f);
        s.edgeGlowColor = Color.white;
        s.edgeGlowWidth = 0.06f;
        s.edgeGlowIntensity = 0.4f;
        Finish(s);
    }

    [MenuItem("Tools/UnityScience/Glass2D/Create Clear Glass (清玻璃)")]
    public static void CreateClear()
    {
        var s = CreateGlassQuad("Glass_Clear");
        if (s == null) return;
        s.frostStrength = 0f;
        s.distortStrength = 12f;
        s.flowSpeed = new Vector2(0.02f, 0.015f);
        s.tint = new Color(1f, 1f, 1f, 0.35f);
        s.edgeGlowColor = Color.white;
        s.edgeGlowWidth = 0.05f;
        s.edgeGlowIntensity = 0.8f;
        s.glossColor = Color.white;
        s.glossWidth = 0.04f;
        s.glossSpeed = 0.15f;
        Finish(s);
    }

    [MenuItem("Tools/UnityScience/Glass2D/Create Tinted Glass (彩色)")]
    public static void CreateTinted()
    {
        var s = CreateGlassQuad("Glass_Tinted");
        if (s == null) return;
        s.frostStrength = 0.25f;
        s.tint = new Color(0.2f, 0.75f, 0.85f, 0.6f);
        s.edgeGlowColor = new Color(0.6f, 1f, 1f, 1f);
        s.edgeGlowWidth = 0.05f;
        s.edgeGlowIntensity = 0.5f;
        Finish(s);
    }

    [MenuItem("Tools/UnityScience/Glass2D/Create Cracked Glass (碎裂)")]
    public static void CreateCracked()
    {
        var s = CreateGlassQuad("Glass_Cracked");
        if (s == null) return;
        s.frostStrength = 0.1f;
        s.tint = new Color(0.9f, 0.92f, 0.95f, 0.5f);
        s.crackIntensity = 0.8f;
        s.crackDistort = 8f;
        s.crackTint = Color.white;
        s.edgeGlowWidth = 0.04f;
        s.edgeGlowIntensity = 0.3f;
        // 自动挂上示例裂纹贴图（RG=局部法线，B=亮度遮罩）；须在 Finish 之前赋值以便 Apply 写入 MPB
        s.crackMap = AssetDatabase.LoadAssetAtPath<Texture>(
            "Assets/UnityScience/Features/Glass2D/Runtime/Textures/Glass2DCrack_Sample.png");
        Finish(s);
        if (s.crackMap == null)
            EditorUtility.DisplayDialog("提示",
                "未找到示例裂纹贴图，请在 Inspector 给 Crack Map 指定一张裂纹贴图（RG=局部法线，B=亮度遮罩）。", "好的");
    }

    private static Glass2DSurface CreateGlassQuad(string name)
    {
        var shader = Shader.Find("UnityScience/Glass2D");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("缺少 Shader",
                "找不到 Shader \"UnityScience/Glass2D\"，请确认 Glass2D Feature 已导入。", "好的");
            return null;
        }
        var mat = GetOrCreateMaterial(shader);
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var s = go.AddComponent<Glass2DSurface>();
        Selection.activeGameObject = go;
        Undo.RegisterCreatedObjectUndo(go, "Create Glass2D Quad");
        return s;
    }

    private static void Finish(Glass2DSurface s)
    {
        s.Apply();   // 改了字段后刷新 MPB，否则编辑器预览仍是 OnEnable 时的默认值
    }

    private static Material GetOrCreateMaterial(Shader shader)
    {
        if (!AssetDatabase.IsValidFolder(MaterialDir))
        {
            System.IO.Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();   // 让 AssetDatabase 感知到新建文件夹，否则 CreateAsset 会失败
        }
        string path = $"{MaterialDir}/Glass2D.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        var mat = new Material(shader) { name = "Glass2D" };
        AssetDatabase.CreateAsset(mat, path);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
