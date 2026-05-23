// Assets/UnityScience/EntitySDFFrameOverride.cs
// 装配代码：把 SDFFrameData 注册表作为 SpriteInstanceManager 的帧 UV 覆盖源。
// 同时依赖 EntityFramework（ISpriteFrameOverride）和 SDFFrameBlend（SDFFrameData），因此必须位于 Demos 装配层。
using UnityEngine;

public class EntitySDFFrameOverride : ISpriteFrameOverride
{
    private readonly SDFFrameData[] registry;
    private readonly bool loop;

    public EntitySDFFrameOverride(SDFFrameData[] registry, bool loop = true)
    {
        this.registry = registry;
        this.loop = loop;
    }

    public bool TryGet(ushort animDataId, float time,
        out Vector4 frameAUV, out Vector4 frameBUV, out float lerp)
    {
        if (registry == null || animDataId >= registry.Length || registry[animDataId] == null)
        {
            frameAUV = default;
            frameBUV = default;
            lerp = 0f;
            return false;
        }

        var data = registry[animDataId];
        data.GetFrameInterpolation(time, loop, out int fA, out int fB, out float t);
        frameAUV = data.frameUVs[fA];
        frameBUV = data.frameUVs[fB];
        lerp = t;
        return true;
    }
}
