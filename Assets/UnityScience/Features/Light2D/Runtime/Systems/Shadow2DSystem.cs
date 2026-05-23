using UnityEngine;

public class Shadow2DSystem
{
    private readonly Light2DData data;
    private readonly float shadowLength;

    private Vector3[] vertices;
    private Color32[] colors;
    private int[] indices;

    public int VertexCount { get; private set; }
    public int IndexCount { get; private set; }
    public Mesh ShadowMesh { get; private set; }
    public Vector3[] ShadowVertices => vertices;
    public Color32[] ShadowColors => colors;

    private OccluderEdge[] allEdges;
    private int allEdgeCount;

    private int capacityEdges;

    // Per-light mesh 池：每盏光独立 Mesh 实例，懒分配。
    // 解决 ShadowMesh 跨光复用 + render thread 异步执行的 race：cmd.DrawMesh 只持 mesh 引用，
    // render thread 在主线程 BuildMesh 下一光之前未必完成 draw → 多光时所有光会画成最后一盏的几何。
    // 改成每光一个 Mesh 后，每个 Mesh 一帧内只被写一次，单次 ExecuteCommandBuffer 可安全提交所有 draws。
    private Mesh[] perLightMeshes;

    public Shadow2DSystem(Light2DData data, float shadowLength, int maxEdgesPerOccluder, int maxTotalEdges = 0)
    {
        this.data = data;
        this.shadowLength = shadowLength;

        // Buffer sized for single-light worst case (per-light generation)
        if (maxTotalEdges <= 0)
            maxTotalEdges = data.StaticEdges.Length;
        AllocateBuffers(maxTotalEdges);

        perLightMeshes = new Mesh[data.LightPositions.Length];

        ShadowMesh = new Mesh();
        ShadowMesh.MarkDynamic();
    }

    private void AllocateBuffers(int maxTotalEdges)
    {
        capacityEdges = maxTotalEdges;
        int maxVerts = maxTotalEdges * 10;
        int maxIdx = maxTotalEdges * 12;
        vertices = new Vector3[maxVerts];
        colors = new Color32[maxVerts];
        indices = new int[maxIdx];
        allEdges = new OccluderEdge[maxTotalEdges];
    }

    /// <summary>
    /// 扩容内部顶点/索引/边缓冲区到至少 maxTotalEdges 条边。
    /// 当外部 provider 注入的边总数超出 Awake 时的预算时由 Light2DManager 调用。
    /// 永不缩容。
    /// </summary>
    public void EnsureCapacity(int maxTotalEdges)
    {
        if (maxTotalEdges <= capacityEdges) return;
        AllocateBuffers(maxTotalEdges);
    }

    public void SetMergedEdges(OccluderEdge[] edges, int count)
    {
        allEdges = edges;
        allEdgeCount = count;
    }

    /// <summary>
    /// Resolve edge source (merged or static). Call once per frame before GenerateForLight().
    /// </summary>
    public void PrepareEdges()
    {
        if (allEdges == null || allEdgeCount == 0)
        {
            allEdges = data.StaticEdges;
            allEdgeCount = data.StaticEdgeCount;
        }
    }

    /// <summary>
    /// Generate shadow geometry for a single light into the shared ShadowMesh.
    /// 测试 / 单光路径使用；渲染路径请用 <see cref="GenerateForLightIntoOwnMesh"/>。
    /// </summary>
    public void GenerateForLight(int lightIndex)
    {
        VertexCount = 0;
        IndexCount = 0;

        Vector2 lightPos = data.LightPositions[lightIndex];
        float lightRadius = data.LightRadii[lightIndex];
        float softness = data.LightSoftness[lightIndex];
        Color shadowColor = data.LightShadowColors[lightIndex];

        GenerateEdgesForLight(lightPos, lightRadius, softness, shadowColor);
        BuildMesh();
    }

    /// <summary>
    /// 为单盏光生成阴影几何，写入该光独立的 Mesh 实例（懒分配）。
    /// 一帧内每个 lightIndex 最多调一次；之后用 <see cref="GetMeshForLight"/> 取 Mesh 提交 cmd.DrawMesh。
    /// </summary>
    public void GenerateForLightIntoOwnMesh(int lightIndex)
    {
        VertexCount = 0;
        IndexCount = 0;

        Vector2 lightPos = data.LightPositions[lightIndex];
        float lightRadius = data.LightRadii[lightIndex];
        float softness = data.LightSoftness[lightIndex];
        Color shadowColor = data.LightShadowColors[lightIndex];

        GenerateEdgesForLight(lightPos, lightRadius, softness, shadowColor);

        Mesh m = perLightMeshes[lightIndex];
        if (m == null)
        {
            m = new Mesh();
            m.MarkDynamic();
            // 16-bit 默认索引上限 65535 顶点；大量 occluder + 多边形近似下单光阴影可超过 → SetIndices 抛错。
            // 显式用 UInt32 兜住容量上限。
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            perLightMeshes[lightIndex] = m;
        }
        m.Clear();
        if (VertexCount == 0) return;
        m.SetVertices(vertices, 0, VertexCount);
        m.SetColors(colors, 0, VertexCount);
        m.SetIndices(indices, 0, IndexCount, MeshTopology.Triangles, 0);
    }

    /// <summary>
    /// 取上一次 <see cref="GenerateForLightIntoOwnMesh"/> 生成的 Mesh；若该光当帧未生成则返回 null。
    /// </summary>
    public Mesh GetMeshForLight(int lightIndex)
    {
        return perLightMeshes[lightIndex];
    }

    /// <summary>
    /// Reset edge count after all per-light generation is done. Call at end of frame.
    /// </summary>
    public void FinishFrame()
    {
        allEdgeCount = 0;
    }

    /// <summary>
    /// Generate shadow geometry for all active lights combined into one mesh.
    /// Used by tests for convenience. For rendering, use PrepareEdges/GenerateForLight/FinishFrame.
    /// </summary>
    public void Update()
    {
        VertexCount = 0;
        IndexCount = 0;

        PrepareEdges();

        int lightCap = data.LightPositions.Length;
        var lightActive = data.LightActive;

        for (int li = 0; li < lightCap; li++)
        {
            if (!lightActive[li]) continue;

            Vector2 lightPos = data.LightPositions[li];
            float lightRadius = data.LightRadii[li];
            float softness = data.LightSoftness[li];
            Color shadowColor = data.LightShadowColors[li];

            GenerateEdgesForLight(lightPos, lightRadius, softness, shadowColor);
        }

        FinishFrame();
        BuildMesh();
    }

    private void GenerateEdgesForLight(Vector2 lightPos, float lightRadius, float softness, Color shadowColor)
    {
        // 顶点 RGB = 该灯阴影色（Composite shader lerp 时用作绝对覆盖色）；
        // alpha 由几何决定：阴影主体 = 255（全阴影），penumbra 外缘 = 0（柔化过渡）。
        //
        // Linear color space 项目（m_ActiveColorSpace=1）下顶点 Color attribute 默认按 sRGB UNorm 解释，
        // GPU 在传给 vertex shader 前做 sRGB→linear 转换；Inspector 选的 Color 已是 gamma sRGB float，
        // 这里必须显式 .linear 转 linear-space 再 Color32 截断到 byte，配合 GPU 反向转换才回到原色。
        // MaterialPropertyBlock.SetColor 走的是另一条路径（Unity 自动转换），故 lightProps 那边无需手动 .linear。
        Color sc = QualitySettings.activeColorSpace == ColorSpace.Linear ? shadowColor.linear : shadowColor;
        Color32 fullShadow = (Color32)sc;
        fullShadow.a = 255;
        Color32 noShadow = fullShadow;
        noShadow.a = 0;

        for (int ei = 0; ei < allEdgeCount; ei++)
        {
            Vector2 start = allEdges[ei].Start;
            Vector2 end = allEdges[ei].End;

            // Spatial culling
            Vector2 mid = (start + end) * 0.5f;
            float edgeHalfLen = (end - start).magnitude * 0.5f;
            if ((mid - lightPos).sqrMagnitude > (lightRadius + edgeHalfLen) * (lightRadius + edgeHalfLen))
                continue;

            // Backface test：CCW 缠绕 + right-perpendicular (y,-x) = 外法线（见 Light2DData.AddOccluderRect）。
            // 光在边的外侧（dot>0）时该边面向光源，需投影阴影；
            // 光在内侧（dot<=0）时该边背对光源（被多边形自身遮挡），跳过。
            Vector2 edgeDir = end - start;
            Vector2 edgeNormal = new Vector2(edgeDir.y, -edgeDir.x);
            Vector2 toLight = lightPos - mid;

            if (Vector2.Dot(edgeNormal, toLight) <= 0f)
                continue;

            // Extrude shadow trapezoid
            Vector2 dirA = (start - lightPos).normalized;
            Vector2 dirB = (end - lightPos).normalized;
            Vector2 farA = start + dirA * shadowLength;
            Vector2 farB = end + dirB * shadowLength;

            int vi = VertexCount;
            int ii = IndexCount;

            vertices[vi + 0] = new Vector3(start.x, start.y, 0f);
            vertices[vi + 1] = new Vector3(end.x, end.y, 0f);
            vertices[vi + 2] = new Vector3(farB.x, farB.y, 0f);
            vertices[vi + 3] = new Vector3(farA.x, farA.y, 0f);
            colors[vi + 0] = fullShadow;
            colors[vi + 1] = fullShadow;
            colors[vi + 2] = fullShadow;
            colors[vi + 3] = fullShadow;

            indices[ii + 0] = vi + 0;
            indices[ii + 1] = vi + 1;
            indices[ii + 2] = vi + 2;
            indices[ii + 3] = vi + 0;
            indices[ii + 4] = vi + 2;
            indices[ii + 5] = vi + 3;

            VertexCount += 4;
            IndexCount += 6;

            // Penumbra triangles
            if (softness > 0f)
            {
                float penAngle = softness;

                // Penumbra A
                Vector2 penDirA = RotateVector(dirA, -penAngle);
                Vector2 penFarA = start + penDirA * shadowLength;

                vi = VertexCount;
                ii = IndexCount;
                vertices[vi + 0] = new Vector3(start.x, start.y, 0f);
                vertices[vi + 1] = new Vector3(farA.x, farA.y, 0f);
                vertices[vi + 2] = new Vector3(penFarA.x, penFarA.y, 0f);
                colors[vi + 0] = fullShadow;
                colors[vi + 1] = fullShadow;
                colors[vi + 2] = noShadow;
                indices[ii + 0] = vi + 0;
                indices[ii + 1] = vi + 1;
                indices[ii + 2] = vi + 2;
                VertexCount += 3;
                IndexCount += 3;

                // Penumbra B
                Vector2 penDirB = RotateVector(dirB, penAngle);
                Vector2 penFarB = end + penDirB * shadowLength;

                vi = VertexCount;
                ii = IndexCount;
                vertices[vi + 0] = new Vector3(end.x, end.y, 0f);
                vertices[vi + 1] = new Vector3(farB.x, farB.y, 0f);
                vertices[vi + 2] = new Vector3(penFarB.x, penFarB.y, 0f);
                colors[vi + 0] = fullShadow;
                colors[vi + 1] = fullShadow;
                colors[vi + 2] = noShadow;
                indices[ii + 0] = vi + 0;
                indices[ii + 1] = vi + 1;
                indices[ii + 2] = vi + 2;
                VertexCount += 3;
                IndexCount += 3;
            }
        }
    }

    private void BuildMesh()
    {
        ShadowMesh.Clear();
        if (VertexCount == 0) return;

        ShadowMesh.SetVertices(vertices, 0, VertexCount);
        ShadowMesh.SetColors(colors, 0, VertexCount);
        ShadowMesh.SetIndices(indices, 0, IndexCount, MeshTopology.Triangles, 0);
    }

    private static Vector2 RotateVector(Vector2 v, float angleRad)
    {
        float cos = Mathf.Cos(angleRad);
        float sin = Mathf.Sin(angleRad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    public void Dispose()
    {
        if (ShadowMesh != null)
            Object.Destroy(ShadowMesh);
        if (perLightMeshes != null)
        {
            for (int i = 0; i < perLightMeshes.Length; i++)
            {
                if (perLightMeshes[i] != null)
                    Object.Destroy(perLightMeshes[i]);
            }
            perLightMeshes = null;
        }
    }
}
