using UnityEngine;

/// <summary>
/// LOD 分级：按单位到相机中心的平面距离把单位分为 Near / Mid / Far 三档。
/// Near 跑完整局部避障，Mid 时间切片，Far 只跟流场不做避障——这是把单线程预算压在
/// "玩家看得见的几百个单位"上、撑住 2000 规模的关键（参照 World War Z 群体 LOD）。
/// </summary>
internal sealed class CrowdLodPolicy
{
    public const byte Near = 0;
    public const byte Mid  = 1;
    public const byte Far  = 2;

    private readonly float nearSqr;
    private readonly float midSqr;

    public CrowdLodPolicy(float nearRadius, float midRadius)
    {
        nearSqr = nearRadius * nearRadius;
        midSqr  = midRadius * midRadius;
    }

    public byte Classify(Vector2 pos, Vector2 cameraCenter)
    {
        float dx = pos.x - cameraCenter.x;
        float dy = pos.y - cameraCenter.y;
        float d2 = dx * dx + dy * dy;
        if (d2 <= nearSqr) return Near;
        if (d2 <= midSqr)  return Mid;
        return Far;
    }
}
