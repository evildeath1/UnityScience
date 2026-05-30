using UnityEditor;
using UnityEngine;

/// <summary>
/// RainWeather 编辑器辅助：一键创建天气控制器与地面 Quad。
/// 菜单：Tools/UnityScience/RainWeather/...
/// </summary>
public static class RainWeatherMenu
{
    private const string ConfigDir = "Assets/UnityScience/Demos/Configs";
    private const string CfgPath = ConfigDir + "/RainWeatherConfig.asset";
    private const string GroundMatPath = ConfigDir + "/RainGround.mat";

    [MenuItem("Tools/UnityScience/RainWeather/Create Rain Weather Controller")]
    public static void CreateController()
    {
        var cfg = AssetDatabase.LoadAssetAtPath<RainWeatherConfig>(CfgPath);
        if (cfg == null)
        {
            if (EditorUtility.DisplayDialog("缺少 Config",
                    "未找到 RainWeatherConfig，是否先生成贴图与配置？", "生成", "取消"))
            {
                RainTextureGenerator.Generate();
                cfg = AssetDatabase.LoadAssetAtPath<RainWeatherConfig>(CfgPath);
            }
        }

        var go = new GameObject("RainWeatherController");
        var ctrl = go.AddComponent<RainWeatherController>();
        ctrl.config = cfg;
        Selection.activeGameObject = go;
        Undo.RegisterCreatedObjectUndo(go, "Create Rain Weather Controller");

        EditorUtility.DisplayDialog("提示",
            "已创建 RainWeatherController。\n\n请确认 URP 的 UniversalRendererData 已 Add Renderer Feature → RainWeatherRendererFeature，否则全屏雨效不会显示。",
            "好的");
    }

    [MenuItem("Tools/UnityScience/RainWeather/Create Rain Ground Quad")]
    public static void CreateGroundQuad()
    {
        var shader = Shader.Find("UnityScience/RainGround");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("缺少 Shader",
                "找不到 Shader \"UnityScience/RainGround\"，请确认 RainWeather Feature 已导入。", "好的");
            return;
        }

        var cfg = AssetDatabase.LoadAssetAtPath<RainWeatherConfig>(CfgPath);

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "RainGround";
        go.transform.localScale = new Vector3(40f, 40f, 1f);
        go.GetComponent<Renderer>().sharedMaterial = GetOrCreateGroundMaterial(shader);
        var surface = go.AddComponent<RainGroundSurface>();
        surface.config = cfg;
        surface.Apply();

        Selection.activeGameObject = go;
        Undo.RegisterCreatedObjectUndo(go, "Create Rain Ground Quad");
    }

    // 持久化地面材质到 Configs 目录，避免非资产 Material 在场景保存时丢失/膨胀
    private static Material GetOrCreateGroundMaterial(Shader shader)
    {
        if (!AssetDatabase.IsValidFolder(ConfigDir))
        {
            System.IO.Directory.CreateDirectory(ConfigDir);
            AssetDatabase.Refresh();
        }
        var existing = AssetDatabase.LoadAssetAtPath<Material>(GroundMatPath);
        if (existing != null) return existing;
        var mat = new Material(shader) { name = "RainGround" };
        AssetDatabase.CreateAsset(mat, GroundMatPath);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
