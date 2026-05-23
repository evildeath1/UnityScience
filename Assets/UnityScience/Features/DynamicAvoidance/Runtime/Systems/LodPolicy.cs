using UnityEngine;

internal sealed class LodPolicy
{
    public const byte Near = 0;
    public const byte Mid  = 1;
    public const byte Far  = 2;

    private readonly float nearRadiusSq;
    private readonly float midRadiusSq;

    public LodPolicy(float nearRadius, float midRadius)
    {
        nearRadiusSq = nearRadius * nearRadius;
        midRadiusSq  = midRadius  * midRadius;
    }

    public byte Classify(Vector2 pos, Vector2 cameraCenter)
    {
        float distSq = (pos - cameraCenter).sqrMagnitude;
        if (distSq <= nearRadiusSq) return Near;
        if (distSq <= midRadiusSq)  return Mid;
        return Far;
    }
}
