#ifndef SPINE_GPU_ANIM_INPUT_INCLUDED
#define SPINE_GPU_ANIM_INPUT_INCLUDED

#include "SpineGPUAnimation.hlsl"

// Per-instance animation parameters (set via MaterialPropertyBlock)
// _AnimParams:  (startFrame, frameCount, normalizedTime, unused)
// _BlendParams: (startFrame, frameCount, normalizedTime, unused)
// _BlendWeight: 0 = only current anim, 1 = only blend target
UNITY_INSTANCING_BUFFER_START(SpineAnimProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _AnimParams)
    UNITY_DEFINE_INSTANCED_PROP(float4, _BlendParams)
    UNITY_DEFINE_INSTANCED_PROP(float,  _BlendWeight)
UNITY_INSTANCING_BUFFER_END(SpineAnimProps)

// Full entry point: reads instanced props, skins with blending
float3 SpineGPUAnimate(float3 posOS, float4 bw0, float4 bw1)
{
    float4 anim = UNITY_ACCESS_INSTANCED_PROP(SpineAnimProps, _AnimParams);
    float frameA = CalcFrameRow(anim.x, anim.y, anim.z);
    float3 posA = SpineGPUSkin(posOS, bw0, bw1, frameA);

    float blendW = UNITY_ACCESS_INSTANCED_PROP(SpineAnimProps, _BlendWeight);
    if (blendW > 0.001)
    {
        float4 blend = UNITY_ACCESS_INSTANCED_PROP(SpineAnimProps, _BlendParams);
        float frameB = CalcFrameRow(blend.x, blend.y, blend.z);
        float3 posB = SpineGPUSkin(posOS, bw0, bw1, frameB);
        return lerp(posA, posB, blendW);
    }

    return posA;
}

#endif // SPINE_GPU_ANIM_INPUT_INCLUDED
