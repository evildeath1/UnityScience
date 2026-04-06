// Assets/UnityScience/Systems/Light2DManager.cs
using UnityEngine;

public class Light2DManager : MonoBehaviour
{
    [Header("配置")]
    public Light2DConfig config;

    [Header("材质（自动查找 shader 创建，或手动指定）")]
    public Material lightMaterial;
    public Material shadowMaterial;
    public Material compositeMaterial;
    public Material blurMaterial;

    private Light2DData data;
    private Shadow2DSystem shadowSystem;
    private Shadow2DAdapter adapter;
    private Light2DRenderer lightRenderer;

    private EntityManager attachedEM;
    private Camera mainCamera;

    public Light2DData Data => data;

    private void Awake()
    {
        data = new Light2DData(config.maxLights, config.maxOccluders);
        // maxTotalEdges accounts for both static occluders and potential ECS entities
        int maxTotalEdges = config.maxOccluders * 4 + config.maxOccluders * config.maxEdgesPerOccluder;
        shadowSystem = new Shadow2DSystem(data, config.shadowLength, config.maxEdgesPerOccluder, maxTotalEdges);

        EnsureMaterials();
        mainCamera = Camera.main;
        lightRenderer = new Light2DRenderer(data, shadowSystem, config,
            lightMaterial, shadowMaterial, compositeMaterial, blurMaterial);
    }

    private void OnDestroy()
    {
        lightRenderer?.Dispose();
        shadowSystem?.Dispose();
    }

    // --- Light API ---

    public int AddLight(Vector2 pos, Color color, float radius, float intensity, float falloff, float softness)
    {
        return data.AddLight(pos, color, radius, intensity, falloff, softness);
    }

    public void RemoveLight(int lightId)
    {
        data.RemoveLight(lightId);
    }

    public void SetLightPosition(int lightId, Vector2 pos)
    {
        data.LightPositions[lightId] = pos;
    }

    public void SetLightColor(int lightId, Color color)
    {
        data.LightColors[lightId] = color;
    }

    public void SetLightEnabled(int lightId, bool enabled)
    {
        if (enabled == data.LightActive[lightId]) return;
        data.LightActive[lightId] = enabled;
        // Keep ActiveLightCount in sync
        if (enabled)
            data.IncrementActiveLightCount();
        else
            data.DecrementActiveLightCount();
    }

    // --- Occluder API ---

    public int AddOccluderEdge(Vector2 start, Vector2 end)
    {
        return data.AddOccluderEdge(start, end);
    }

    public int AddOccluderRect(Vector2 center, Vector2 size)
    {
        return data.AddOccluderRect(center, size);
    }

    public void RemoveOccluder(int occluderId)
    {
        data.RemoveOccluder(occluderId);
    }

    // --- ECS Integration ---

    public void AttachToEntitySystem(EntityManager em)
    {
        attachedEM = em;
        adapter = new Shadow2DAdapter(em, data, config.maxEdgesPerOccluder);
    }

    public void DetachFromEntitySystem()
    {
        attachedEM = null;
        adapter = null;
    }

    // --- Update ---

    public void UpdateAndRender()
    {
        if (adapter != null)
        {
            adapter.Sync();
            shadowSystem.SetMergedEdges(adapter.GetMergedEdges(), adapter.MergedEdgeCount);
        }

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null)
            lightRenderer.RenderLights(mainCamera);
    }

    /// <summary>
    /// 在渲染阶段将光照 RT 合成到屏幕（URP 兼容）
    /// </summary>
    private void OnRenderObject()
    {
        if (lightRenderer != null)
            lightRenderer.Composite();
    }

    private void EnsureMaterials()
    {
        if (lightMaterial == null)
            lightMaterial = new Material(Shader.Find("UnityScience/Light2D"));
        if (shadowMaterial == null)
            shadowMaterial = new Material(Shader.Find("UnityScience/Light2DShadow"));
        if (compositeMaterial == null)
            compositeMaterial = new Material(Shader.Find("UnityScience/Light2DComposite"));
        if (blurMaterial == null)
            blurMaterial = new Material(Shader.Find("UnityScience/Light2DBlur"));
    }
}
