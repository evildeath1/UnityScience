using UnityEngine;

public class SpriteInstanceManager
{
    private readonly EntityManager em;
    private readonly RenderConfig renderConfig;

    private readonly Mesh quadMesh;
    private readonly Matrix4x4[] batchMatrices;
    private readonly Vector4[] batchUVs;
    private readonly Vector4[] batchColors;
    private readonly MaterialPropertyBlock propertyBlock;

    private static readonly int UVOffsetScaleId = Shader.PropertyToID("_UVOffsetScale");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public SpriteInstanceManager(EntityManager em, RenderConfig renderConfig)
    {
        this.em = em;
        this.renderConfig = renderConfig;

        quadMesh = CreateQuadMesh();
        int batchSize = renderConfig.maxInstancesPerBatch;
        batchMatrices = new Matrix4x4[batchSize];
        batchUVs = new Vector4[batchSize];
        batchColors = new Vector4[batchSize];
        propertyBlock = new MaterialPropertyBlock();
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

            batchCount++;

            if (batchCount >= maxBatch)
            {
                FlushBatch(batchCount);
                batchCount = 0;
            }
        }

        if (batchCount > 0)
        {
            FlushBatch(batchCount);
        }
    }

    private void FlushBatch(int count)
    {
        propertyBlock.SetVectorArray(UVOffsetScaleId, batchUVs);
        propertyBlock.SetVectorArray(ColorId, batchColors);
        Graphics.DrawMeshInstanced(
            quadMesh,
            0,
            renderConfig.instanceMaterial,
            batchMatrices,
            count,
            propertyBlock
        );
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
