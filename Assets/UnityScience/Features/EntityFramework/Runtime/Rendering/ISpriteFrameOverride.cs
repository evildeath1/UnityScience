// Assets/UnityScience/Systems/ISpriteFrameOverride.cs
// EntityFramework Feature 的对外接口：允许外部数据源（SDF 帧动画、序列帧、自定义动画）
// 为 SpriteInstanceManager 的批渲染提供逐帧 UV 与插值，
// 使 EntityFramework 不依赖 SDFFrameBlend 或其他动画 Feature。
using UnityEngine;

public interface ISpriteFrameOverride
{
    /// <summary>
    /// 根据实体的 animDataId 和归一化/秒级 time，输出帧 A/B 的 UV 和插值因子。
    /// 返回 false 表示不覆盖（使用默认精灵 UV）。
    /// </summary>
    bool TryGet(ushort animDataId, float time, out Vector4 frameAUV, out Vector4 frameBUV, out float lerp);
}
