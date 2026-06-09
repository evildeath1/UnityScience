using UnityEngine;

/// <summary>
/// 单位实例化渲染器：用 Graphics.DrawMeshInstanced 批量画 2000 个四边形（每批 ≤500，WebGL 安全；
/// WebGL 不支持 DrawMeshInstancedIndirect，故走普通 instanced 批次）。逐实例颜色按 LOD/到达状态区分，
/// 便于直观看出 Near/Mid/Far 分层与"已到达"堆积。纯渲染脚手架，不属于寻路核心逻辑。
/// </summary>
public sealed class CrowdRenderer
{
    private const int BatchSize = 500;

    private readonly Mesh quad;
    private readonly Material material;
    private readonly MaterialPropertyBlock mpb;
    private readonly Matrix4x4[] matrices = new Matrix4x4[BatchSize];
    private readonly Vector4[] colors = new Vector4[BatchSize];
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public Color NearColor    = new Color(1.0f, 1.0f, 1.0f, 1f);
    public Color MidColor     = new Color(0.6f, 0.85f, 1.0f, 1f);
    public Color FarColor     = new Color(0.5f, 0.5f, 0.55f, 1f);
    public Color ArrivedColor = new Color(0.4f, 1.0f, 0.5f, 1f);
    public float RenderZ = 0f;

    public CrowdRenderer(Material agentMaterial)
    {
        material = agentMaterial;
        material.enableInstancing = true;
        mpb = new MaterialPropertyBlock();
        quad = BuildQuad();
    }

    private static Mesh BuildQuad()
    {
        var m = new Mesh { name = "CrowdFlowAgentQuad" };
        m.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
        };
        m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        m.RecalculateBounds();
        return m;
    }

    /// <summary>每帧（通常 LateUpdate）调用：把所有存活单位画出来。</summary>
    public void Render(CrowdManager manager)
    {
        if (manager == null || material == null) return;

        var agents = manager.Agents;
        int cap = agents.Capacity;
        int n = 0;

        for (int i = 0; i < cap; i++)
        {
            if (!agents.Alive[i]) continue;

            Vector2 p = agents.Positions[i];
            float d = agents.Radii[i] * 2f;
            matrices[n] = Matrix4x4.TRS(new Vector3(p.x, p.y, RenderZ), Quaternion.identity, new Vector3(d, d, 1f));
            colors[n] = PickColor(agents, i);
            n++;

            if (n == BatchSize) { Flush(n); n = 0; }
        }
        if (n > 0) Flush(n);
    }

    private Vector4 PickColor(CrowdAgents a, int i)
    {
        if (a.Arrived[i]) return ArrivedColor;
        switch (a.LodTier[i])
        {
            case CrowdLodPolicy.Near: return NearColor;
            case CrowdLodPolicy.Mid:  return MidColor;
            default:                  return FarColor;
        }
    }

    private void Flush(int count)
    {
        mpb.SetVectorArray(BaseColorId, colors);
        Graphics.DrawMeshInstanced(quad, 0, material, matrices, count, mpb);
    }
}
