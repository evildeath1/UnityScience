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

    public Shadow2DSystem(Light2DData data, float shadowLength, int maxEdgesPerOccluder, int maxTotalEdges = 0)
    {
        this.data = data;
        this.shadowLength = shadowLength;

        // Buffer sized for single-light worst case (per-light generation)
        if (maxTotalEdges <= 0)
            maxTotalEdges = data.StaticEdges.Length;
        AllocateBuffers(maxTotalEdges);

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
    /// Generate shadow geometry for a single light. Resets vertex/index counters and builds mesh.
    /// Call PrepareEdges() once before calling this per-light.
    /// </summary>
    public void GenerateForLight(int lightIndex)
    {
        VertexCount = 0;
        IndexCount = 0;

        Vector2 lightPos = data.LightPositions[lightIndex];
        float lightRadius = data.LightRadii[lightIndex];
        float softness = data.LightSoftness[lightIndex];

        GenerateEdgesForLight(lightPos, lightRadius, softness);
        BuildMesh();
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

            GenerateEdgesForLight(lightPos, lightRadius, softness);
        }

        FinishFrame();
        BuildMesh();
    }

    private void GenerateEdgesForLight(Vector2 lightPos, float lightRadius, float softness)
    {
        for (int ei = 0; ei < allEdgeCount; ei++)
        {
            Vector2 start = allEdges[ei].Start;
            Vector2 end = allEdges[ei].End;

            // Spatial culling
            Vector2 mid = (start + end) * 0.5f;
            float edgeHalfLen = (end - start).magnitude * 0.5f;
            if ((mid - lightPos).sqrMagnitude > (lightRadius + edgeHalfLen) * (lightRadius + edgeHalfLen))
                continue;

            // Backface test
            Vector2 edgeDir = end - start;
            Vector2 edgeNormal = new Vector2(edgeDir.y, -edgeDir.x);
            Vector2 toLight = lightPos - mid;

            if (Vector2.Dot(edgeNormal, toLight) >= 0f)
                continue;

            // Extrude shadow trapezoid
            Vector2 dirA = (start - lightPos).normalized;
            Vector2 dirB = (end - lightPos).normalized;
            Vector2 farA = start + dirA * shadowLength;
            Vector2 farB = end + dirB * shadowLength;

            int vi = VertexCount;
            int ii = IndexCount;

            Color32 fullShadow = new Color32(0, 0, 0, 255);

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
                Color32 noShadow = new Color32(0, 0, 0, 0);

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
    }
}
