using UnityEngine;

/// <summary>
/// Afterimage 与渲染无关的纯逻辑工具（对齐 Glass2DUtil 惯例），供发射器调用并被 EditMode 测试覆盖。
/// </summary>
public static class AfterimageUtil
{
    /// <summary>
    /// 判定本帧是否应喷发一个残影。
    /// 距离门限：自上次喷发的位移 distance(lastEmitPos, curPos) ≥ emitDistance；
    /// 速度门限：逐帧位移 distance(prevFramePos, curPos) / dt ≥ minSpeed；
    /// 瞬移：逐帧位移 > maxStepDistance → teleport=true，本帧不喷。
    /// dt ≤ 0 直接返回 false。
    /// </summary>
    public static bool ShouldEmit(Vector2 lastEmitPos, Vector2 prevFramePos, Vector2 curPos,
        float dt, float emitDistance, float minSpeed, float maxStepDistance, out bool teleport)
    {
        teleport = false;
        if (dt <= 0f) return false;

        float frameStep = Vector2.Distance(prevFramePos, curPos);
        if (frameStep > maxStepDistance)
        {
            teleport = true;
            return false;
        }

        float speed = frameStep / dt;
        if (speed < minSpeed) return false;

        float distSinceEmit = Vector2.Distance(lastEmitPos, curPos);
        return distSinceEmit >= emitDistance;
    }

    /// <summary>
    /// 求残影当前透明度：归一化寿命 t = clamp01(age / lifetime)，alpha = startAlpha * curve(t)。
    /// lifetime ≤ 0 返回 0；curve 为 null 时用线性 (1 - t) 衰减。
    /// </summary>
    public static float FadedAlpha(float age, float lifetime, float startAlpha, AnimationCurve fadeCurve)
    {
        if (lifetime <= 0f) return 0f;
        float t = Mathf.Clamp01(age / lifetime);
        float k = fadeCurve != null ? fadeCurve.Evaluate(t) : (1f - t);
        return startAlpha * k;
    }
}
