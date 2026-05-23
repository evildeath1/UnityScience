// Assets/UnityScience/Systems/Light2DManager.cs
using System.Collections.Generic;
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
    private Light2DRenderer lightRenderer;

    // 外部遮挡数据源：通过 IOccluderProvider 解耦，Light2D 不感知数据来源
    private readonly List<IOccluderProvider> providers = new List<IOccluderProvider>();
    private OccluderEdge[] mergedEdges;

    private Camera mainCamera;

    public Light2DData Data => data;

    private void Awake()
    {
        data = new Light2DData(config.maxLights, config.maxOccluders);
        // 预算：静态边 + provider 边的总和（按 config 上限估算）
        int maxTotalEdges = data.StaticEdges.Length + config.maxOccluders * config.maxEdgesPerOccluder;
        shadowSystem = new Shadow2DSystem(data, config.shadowLength, config.maxEdgesPerOccluder, maxTotalEdges);
        mergedEdges = new OccluderEdge[maxTotalEdges];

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

    // --- Occluder Provider API ---

    public void AttachOccluderProvider(IOccluderProvider provider)
    {
        if (provider == null || providers.Contains(provider)) return;
        providers.Add(provider);

        // 若 provider 容量超过现有 buffer，扩容（保留已分配的静态边大小作下限）；
        // shadowSystem 内部 vertices/indices/allEdges 也必须同步扩容，
        // 否则下一帧 GenerateForLight 写入越界。
        int required = data.StaticEdges.Length;
        for (int i = 0; i < providers.Count; i++) required += providers[i].MaxEdges;
        if (required > mergedEdges.Length)
            mergedEdges = new OccluderEdge[required];
        shadowSystem.EnsureCapacity(required);
    }

    public void DetachOccluderProvider(IOccluderProvider provider)
    {
        providers.Remove(provider);
    }

    // --- Update ---

    public void UpdateAndRender()
    {
        // 合并静态边 + 所有 provider 边
        int totalCount = 0;
        int bufferLen = mergedEdges.Length;

        int staticCount = data.StaticEdgeCount;
        int copyStatic = staticCount < bufferLen ? staticCount : bufferLen;
        for (int i = 0; i < copyStatic; i++)
            mergedEdges[totalCount++] = data.StaticEdges[i];

        for (int p = 0; p < providers.Count; p++)
        {
            int remaining = bufferLen - totalCount;
            if (remaining <= 0) break;
            int written = providers[p].CollectEdges(mergedEdges, totalCount);
            if (written > remaining) written = remaining;
            totalCount += written;
        }

        shadowSystem.SetMergedEdges(mergedEdges, totalCount);

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null)
            lightRenderer.RenderLights(mainCamera);
    }

    /// <summary>
    /// 在渲染阶段将光照 RT 合成到屏幕（URP 兼容）。
    /// OnRenderObject 在每个相机渲染当前 GameObject 时都会触发（包括 Scene View / Preview Camera），
    /// 必须限定为 mainCamera 才合成，否则 Scene View 同帧多次乘法合成造成颜色异常。
    /// </summary>
    private void OnRenderObject()
    {
        if (lightRenderer == null) return;
        if (Camera.current != mainCamera) return;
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
