using UnityEngine;

/// <summary>
/// ORCA / RVO2 用到的几何小工具。零分配。
/// </summary>
internal static class OrcaMath
{
    public const float EPSILON = 1e-5f;

    /// <summary>2D 叉积。</summary>
    public static float Det(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    /// <summary>点 p 到通过 a-b 直线的距离平方。</summary>
    public static float DistSqPointLine(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        Vector2 ap = p - a;
        float r = Vector2.Dot(ap, ab) / ab.sqrMagnitude;
        Vector2 closest = a + r * ab;
        return (p - closest).sqrMagnitude;
    }

    /// <summary>把 v 归一化到 maxLen 长度（length > maxLen 时按比例缩短）。</summary>
    public static Vector2 ClampLength(Vector2 v, float maxLen)
    {
        float sqr = v.sqrMagnitude;
        if (sqr > maxLen * maxLen)
        {
            float len = Mathf.Sqrt(sqr);
            return v * (maxLen / len);
        }
        return v;
    }
}
