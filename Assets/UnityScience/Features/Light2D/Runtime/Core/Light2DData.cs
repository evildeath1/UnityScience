using UnityEngine;

public struct OccluderEdge
{
    public Vector2 Start;
    public Vector2 End;
}

public class Light2DData
{
    // Light SoA arrays
    public Vector2[] LightPositions;
    public Color[] LightColors;
    public float[] LightRadii;
    public float[] LightIntensities;
    public float[] LightFalloffs;
    public float[] LightSoftness;
    // 每盏灯独立的阴影色（绝对覆盖色，Composite 阶段 lerp 用 alpha 作遮罩）
    public Color[] LightShadowColors;
    public bool[] LightActive;
    public int ActiveLightCount { get; private set; }

    private int[] lightFreeStack;
    private int lightFreeTop;
    private int lightCapacity;

    // Occluder data
    public OccluderEdge[] StaticEdges;
    public int StaticEdgeCount { get; private set; }

    // Occluder tracking: each occluder records its start index and edge count
    private int[] occluderStartIndex;
    private int[] occluderEdgeCount;
    private bool[] occluderActive;
    private int[] occluderFreeStack;
    private int occluderFreeTop;
    private int occluderCapacity;

    public Light2DData(int maxLights, int maxOccluders)
    {
        lightCapacity = maxLights;
        LightPositions = new Vector2[maxLights];
        LightColors = new Color[maxLights];
        LightRadii = new float[maxLights];
        LightIntensities = new float[maxLights];
        LightFalloffs = new float[maxLights];
        LightSoftness = new float[maxLights];
        LightShadowColors = new Color[maxLights];
        LightActive = new bool[maxLights];
        ActiveLightCount = 0;

        lightFreeStack = new int[maxLights];
        lightFreeTop = maxLights;
        for (int i = maxLights - 1; i >= 0; i--)
            lightFreeStack[maxLights - 1 - i] = i;

        occluderCapacity = maxOccluders;
        StaticEdges = new OccluderEdge[maxOccluders * 4];
        StaticEdgeCount = 0;

        occluderStartIndex = new int[maxOccluders];
        occluderEdgeCount = new int[maxOccluders];
        occluderActive = new bool[maxOccluders];
        occluderFreeStack = new int[maxOccluders];
        occluderFreeTop = maxOccluders;
        for (int i = maxOccluders - 1; i >= 0; i--)
            occluderFreeStack[maxOccluders - 1 - i] = i;
    }

    public int AddLight(Vector2 pos, Color color, float radius, float intensity, float falloff, float softness, Color shadowColor)
    {
        if (lightFreeTop == 0) return -1;
        lightFreeTop--;
        int id = lightFreeStack[lightFreeTop];
        LightPositions[id] = pos;
        LightColors[id] = color;
        LightRadii[id] = radius;
        LightIntensities[id] = intensity;
        LightFalloffs[id] = falloff;
        LightSoftness[id] = softness;
        LightShadowColors[id] = shadowColor;
        LightActive[id] = true;
        ActiveLightCount++;
        return id;
    }

    public void RemoveLight(int id)
    {
        if (!LightActive[id]) return;
        LightActive[id] = false;
        lightFreeStack[lightFreeTop] = id;
        lightFreeTop++;
        ActiveLightCount--;
    }

    public void IncrementActiveLightCount() { ActiveLightCount++; }
    public void DecrementActiveLightCount() { ActiveLightCount--; }

    public int AddOccluderEdge(Vector2 start, Vector2 end)
    {
        if (occluderFreeTop == 0) return -1;
        if (StaticEdgeCount >= StaticEdges.Length) return -1;

        occluderFreeTop--;
        int id = occluderFreeStack[occluderFreeTop];

        occluderStartIndex[id] = StaticEdgeCount;
        occluderEdgeCount[id] = 1;
        occluderActive[id] = true;

        StaticEdges[StaticEdgeCount] = new OccluderEdge { Start = start, End = end };
        StaticEdgeCount++;
        return id;
    }

    public int AddOccluderRect(Vector2 center, Vector2 size)
    {
        if (occluderFreeTop == 0) return -1;
        if (StaticEdgeCount + 4 > StaticEdges.Length) return -1;

        occluderFreeTop--;
        int id = occluderFreeStack[occluderFreeTop];

        float hw = size.x * 0.5f;
        float hh = size.y * 0.5f;
        Vector2 tl = center + new Vector2(-hw, hh);
        Vector2 tr = center + new Vector2(hw, hh);
        Vector2 br = center + new Vector2(hw, -hh);
        Vector2 bl = center + new Vector2(-hw, -hh);

        occluderStartIndex[id] = StaticEdgeCount;
        occluderEdgeCount[id] = 4;
        occluderActive[id] = true;

        // CCW winding so right-perpendicular (y,-x) gives outward normals
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = tl, End = bl };
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = bl, End = br };
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = br, End = tr };
        StaticEdges[StaticEdgeCount++] = new OccluderEdge { Start = tr, End = tl };
        return id;
    }

    // 原地覆盖已有矩形遮挡的 4 条边。仅当该 id 当前对应 4 条边时生效（即由 AddOccluderRect 创建）。
    public void SetOccluderRect(int id, Vector2 center, Vector2 size)
    {
        if (id < 0 || id >= occluderCapacity) return;
        if (!occluderActive[id]) return;
        if (occluderEdgeCount[id] != 4) return;

        int start = occluderStartIndex[id];

        float hw = size.x * 0.5f;
        float hh = size.y * 0.5f;
        Vector2 tl = center + new Vector2(-hw, hh);
        Vector2 tr = center + new Vector2(hw, hh);
        Vector2 br = center + new Vector2(hw, -hh);
        Vector2 bl = center + new Vector2(-hw, -hh);

        // 与 AddOccluderRect 保持相同的 CCW winding
        StaticEdges[start + 0] = new OccluderEdge { Start = tl, End = bl };
        StaticEdges[start + 1] = new OccluderEdge { Start = bl, End = br };
        StaticEdges[start + 2] = new OccluderEdge { Start = br, End = tr };
        StaticEdges[start + 3] = new OccluderEdge { Start = tr, End = tl };
    }

    public void RemoveOccluder(int id)
    {
        if (!occluderActive[id]) return;
        occluderActive[id] = false;

        int start = occluderStartIndex[id];
        int count = occluderEdgeCount[id];
        int moveCount = StaticEdgeCount - (start + count);

        if (moveCount > 0)
        {
            System.Array.Copy(StaticEdges, start + count, StaticEdges, start, moveCount);
            for (int i = 0; i < occluderCapacity; i++)
            {
                if (occluderActive[i] && occluderStartIndex[i] > start)
                    occluderStartIndex[i] -= count;
            }
        }

        StaticEdgeCount -= count;
        occluderFreeStack[occluderFreeTop] = id;
        occluderFreeTop++;
    }
}
