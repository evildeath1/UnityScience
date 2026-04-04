using UnityEngine;

public class SpriteInstanceManager
{
    private readonly EntityManager em;
    private readonly RenderConfig renderConfig;

    private readonly Mesh quadMesh;
    private readonly Matrix4x4[] batchMatrices;
    private readonly Vector4[] batchUVs;
    private readonly Vector4[] batchColors;
    private readonly Vector4[] batchFrameAUVs;
    private readonly Vector4[] batchFrameBUVs;
    private readonly float[] batchFrameLerps;
    private readonly MaterialPropertyBlock propertyBlock;

    private static readonly int UVOffsetScaleId = Shader.PropertyToID("_UVOffsetScale");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int FrameA_UVId = Shader.PropertyToID("_FrameA_UVOffsetScale");
    private static readonly int FrameB_UVId = Shader.PropertyToID("_FrameB_UVOffsetScale");
    private static readonly int FrameLerpId = Shader.PropertyToID("_FrameLerp");
    private static readonly int SDFThresholdId = Shader.PropertyToID("_SDFThreshold");
    private static readonly int SDFSoftnessId = Shader.PropertyToID("_SDFSoftness");

    public SpriteInstanceManager(EntityManager em, RenderConfig renderConfig)
    {
        this.em = em;
        this.renderConfig = renderConfig;

        quadMesh = CreateQuadMesh();
        int batchSize = renderConfig.maxInstancesPerBatch;
        batchMatrices = new Matrix4x4[batchSize];
        batchUVs = new Vector4[batchSize];
        batchColors = new Vector4[batchSize];
        batchFrameAUVs = new Vector4[batchSize];
        batchFrameBUVs = new Vector4[batchSize];
        batchFrameLerps = new float[batchSize];
        propertyBlock = new MaterialPropertyBlock();
    }

    private SDFFrameData[] _sdfFrameDataRegistry;
    private Material _sdfMaterial;
    private float _sdfThreshold = 0.5f;
    private float _sdfSoftness = 0.02f;

    public void SetSDFRenderConfig(SDFFrameData[] registry, Material sdfMaterial,
        float threshold = 0.5f, float softness = 0.02f)
    {
        _sdfFrameDataRegistry = registry;
        _sdfMaterial = sdfMaterial;
        _sdfThreshold = threshold;
        _sdfSoftness = softness;
    }

    public void Render()
    {
        int batchCount = 0;
        int cap = em.Capacity;
        var positions = em.Positions;
        var rotations = em.Rotations;
        var scales = em.Scales;
        var spriteIds = em.SpriteIds;
        var colors = em.Colors;
        var alive = em.AliveFlags;
        var animTimes = em.AnimTimes;
        var animDataIds = em.AnimDataIds;
        var animEnabled = em.AnimEnabled;
        var spriteUVs = renderConfig.spriteUVs;
        int maxBatch = renderConfig.maxInstancesPerBatch;

        for (int i = 0; i < cap; i++)
        {
            if (!alive[i]) continue;

            batchMatrices[batchCount] = Matrix4x4.TRS(
                new Vector3(positions[i].x, positions[i].y, 0f),
                Quaternion.Euler(0f, 0f, rotations[i]),
                new Vector3(scales[i].x, scales[i].y, 1f)
            );

            ushort sid = spriteIds[i];
            batchUVs[batchCount] = (spriteUVs != null && sid < spriteUVs.Length)
                ? spriteUVs[sid]
                : new Vector4(0f, 0f, 1f, 1f);

            Color32 c = colors[i];
            batchColors[batchCount] = new Vector4(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);

            if (animEnabled[i] && _sdfFrameDataRegistry != null)
            {
                ushort dataId = animDataIds[i];
                if (dataId < _sdfFrameDataRegistry.Length && _sdfFrameDataRegistry[dataId] != null)
                {
                    var sdfData = _sdfFrameDataRegistry[dataId];
                    sdfData.GetFrameInterpolation(animTimes[i], true,
                        out int fA, out int fB, out float ft);
                    batchFrameAUVs[batchCount] = sdfData.frameUVs[fA];
                    batchFrameBUVs[batchCount] = sdfData.frameUVs[fB];
                    batchFrameLerps[batchCount] = ft;
                }
            }
            else
            {
                batchFrameAUVs[batchCount] = Vector4.zero;
                batchFrameBUVs[batchCount] = Vector4.zero;
                batchFrameLerps[batchCount] = 0f;
            }

            batchCount++;

            if (batchCount >= maxBatch)
            {
                FlushBatch(batchCount, renderConfig.instanceMaterial);
                batchCount = 0;
            }
        }

        if (batchCount > 0)
        {
            FlushBatch(batchCount, renderConfig.instanceMaterial);
        }
    }

    private void FlushBatch(int count, Material material)
    {
        propertyBlock.SetVectorArray(UVOffsetScaleId, batchUVs);
        propertyBlock.SetVectorArray(ColorId, batchColors);

        if (_sdfMaterial != null)
        {
            propertyBlock.SetVectorArray(FrameA_UVId, batchFrameAUVs);
            propertyBlock.SetVectorArray(FrameB_UVId, batchFrameBUVs);
            propertyBlock.SetFloatArray(FrameLerpId, batchFrameLerps);
            propertyBlock.SetFloat(SDFThresholdId, _sdfThreshold);
            propertyBlock.SetFloat(SDFSoftnessId, _sdfSoftness);
        }

        Graphics.DrawMeshInstanced(
            quadMesh, 0, material, batchMatrices, count, propertyBlock);
    }

    private static Mesh CreateQuadMesh()
    {
        var mesh = new Mesh();
        mesh.vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.uv = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
