using UnityEditor;
using UnityEngine;

/// <summary>
/// 一键在当前场景搭好 CrowdFlow 演示：创建/复用 CrowdFlowConfig 与材质资产、确保有 Main Camera、
/// 放置并接线好 CrowdFlowHost。菜单：Tools/UnityScience/CrowdFlow/Build Demo In Current Scene。
/// 自包含，不依赖 Demos 装配层——符合仓库"取走一个 Feature 目录即可用"的独立哲学。
/// </summary>
public static class CrowdFlowSceneBuilder
{
    private const string FeatureDir = "Assets/UnityScience/Features/CrowdFlow";
    private const string ConfigPath = FeatureDir + "/CrowdFlowConfig.asset";
    private const string AgentMatPath = FeatureDir + "/CrowdFlowAgent.mat";
    private const string QuadMatPath = FeatureDir + "/CrowdFlowQuad.mat";

    [MenuItem("Tools/UnityScience/CrowdFlow/Build Demo In Current Scene")]
    public static void BuildDemo()
    {
        var config = LoadOrCreateConfig();
        var agentMat = LoadOrCreateMaterial(AgentMatPath, "UnityScience/CrowdFlow/Agent");
        var quadMat = LoadOrCreateMaterial(QuadMatPath, "Universal Render Pipeline/Unlit");

        EnsureMainCamera();

        var existing = Object.FindObjectOfType<CrowdFlowHost>();
        if (existing == null)
        {
            var go = new GameObject("CrowdFlowHost");
            existing = go.AddComponent<CrowdFlowHost>();
        }
        existing.config = config;
        existing.agentMaterial = agentMat;
        existing.quadMaterial = quadMat;
        existing.spawnCount = Mathf.Min(2000, config.maxAgents);

        EditorUtility.SetDirty(existing);
        Selection.activeGameObject = existing.gameObject;
        Debug.Log("[CrowdFlow] 演示已搭建。运行后 WASD 移动目标、左键造墙、右键拆墙。");
    }

    private static CrowdFlowConfig LoadOrCreateConfig()
    {
        var cfg = AssetDatabase.LoadAssetAtPath<CrowdFlowConfig>(ConfigPath);
        if (cfg != null) return cfg;
        cfg = ScriptableObject.CreateInstance<CrowdFlowConfig>();
        EnsureFolder();
        AssetDatabase.CreateAsset(cfg, ConfigPath);
        AssetDatabase.SaveAssets();
        return cfg;
    }

    private static Material LoadOrCreateMaterial(string path, string shaderName)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var sh = Shader.Find(shaderName);
        if (sh == null)
        {
            Debug.LogWarning($"[CrowdFlow] 找不到 Shader '{shaderName}'，跳过材质创建（运行时会 Shader.Find 兜底）。");
            return null;
        }
        mat = new Material(sh) { enableInstancing = true };
        EnsureFolder();
        AssetDatabase.CreateAsset(mat, path);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static void EnsureMainCamera()
    {
        if (Camera.main != null) return;
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 32f;
        cam.transform.position = new Vector3(0f, 0f, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.07f, 0.09f);
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(FeatureDir))
            AssetDatabase.CreateFolder("Assets/UnityScience/Features", "CrowdFlow");
    }
}
