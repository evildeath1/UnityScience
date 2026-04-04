// Assets/UnityScience/Systems/Shadow2DAdapter.cs
using UnityEngine;

public class Shadow2DAdapter
{
    private readonly EntityManager em;
    private readonly Light2DData lightData;
    private readonly int circleSegments;

    private OccluderEdge[] mergedEdges;
    public int MergedEdgeCount { get; private set; }

    public Shadow2DAdapter(EntityManager em, Light2DData lightData, int maxEdgesPerOccluder)
    {
        this.em = em;
        this.lightData = lightData;
        this.circleSegments = Mathf.Min(maxEdgesPerOccluder, 12);

        int maxEntityEdges = em.Capacity * maxEdgesPerOccluder;
        int maxStaticEdges = lightData.StaticEdges.Length;
        mergedEdges = new OccluderEdge[maxEntityEdges + maxStaticEdges];
    }

    public void Sync()
    {
        MergedEdgeCount = 0;

        int staticCount = lightData.StaticEdgeCount;
        for (int i = 0; i < staticCount; i++)
        {
            mergedEdges[MergedEdgeCount++] = lightData.StaticEdges[i];
        }

        int activeCount;
        int[] activeIndices = em.GetActiveIndices(out activeCount);

        for (int ai = 0; ai < activeCount; ai++)
        {
            int idx = activeIndices[ai];
            if (!em.ShadowCasterFlags[idx]) continue;
            if (em.ShadowShapeTypes[idx] != ShadowShapeType.FromCollider) continue;

            Vector2 pos = em.Positions[idx];
            byte colliderType = em.ColliderTypes[idx];
            Vector2 size = em.ColliderSizes[idx];

            if (colliderType == 0) // Circle
            {
                float radius = size.x;
                AppendCircleEdges(pos, radius);
            }
            else // AABB
            {
                float hw = size.x;
                float hh = size.y;
                AppendRectEdges(pos, hw, hh);
            }
        }
    }

    public OccluderEdge[] GetMergedEdges()
    {
        return mergedEdges;
    }

    private void AppendCircleEdges(Vector2 center, float radius)
    {
        float angleStep = Mathf.PI * 2f / circleSegments;
        Vector2 prev = center + new Vector2(Mathf.Cos(0f) * radius, Mathf.Sin(0f) * radius);

        for (int i = 1; i <= circleSegments; i++)
        {
            float angle = i * angleStep;
            Vector2 curr = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = prev, End = curr };
            prev = curr;
        }
    }

    private void AppendRectEdges(Vector2 center, float halfW, float halfH)
    {
        Vector2 tl = center + new Vector2(-halfW, halfH);
        Vector2 tr = center + new Vector2(halfW, halfH);
        Vector2 br = center + new Vector2(halfW, -halfH);
        Vector2 bl = center + new Vector2(-halfW, -halfH);

        // CCW winding so right-perpendicular (y,-x) gives outward normals
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = tl, End = bl };
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = bl, End = br };
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = br, End = tr };
        mergedEdges[MergedEdgeCount++] = new OccluderEdge { Start = tr, End = tl };
    }
}
