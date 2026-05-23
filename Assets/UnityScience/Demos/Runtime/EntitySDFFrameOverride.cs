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

        // 兜底校验：frameUVs 为 null 或长度为 0 时（资产未配置帧）返回 false，
        // 避免抛 NullRef/IndexOutOfRange 中断整帧渲染。fA/fB 越界同样兜底。
        var uvs = data.frameUVs;
        if (uvs == null || uvs.Length == 0 || (uint)fA >= (uint)uvs.Length || (uint)fB >= (uint)uvs.Length)
        {
            frameAUV = default;
            frameBUV = default;
            lerp = 0f;
            return false;
        }

        frameAUV = uvs[fA];
        frameBUV = uvs[fB];
        lerp = t;
        return true;
    }
}
