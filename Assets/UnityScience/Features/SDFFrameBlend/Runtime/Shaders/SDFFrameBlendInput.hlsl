#ifndef SDF_FRAME_BLEND_INPUT_INCLUDED
#define SDF_FRAME_BLEND_INPUT_INCLUDED

// Per-instance SDF frame blend properties (set via MaterialPropertyBlock)
// _FrameA_UVOffsetScale: (offsetU, offsetV, scaleU, scaleV) for current frame
// _FrameB_UVOffsetScale: (offsetU, offsetV, scaleU, scaleV) for next frame
// _FrameLerp: interpolation factor between frameA and frameB [0, 1]
// _SDFThreshold: SDF boundary threshold (default 0.5)
// _SDFSoftness: edge softness radius (default 0.02)
UNITY_INSTANCING_BUFFER_START(SDFFrameBlendProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FrameA_UVOffsetScale)
    UNITY_DEFINE_INSTANCED_PROP(float4, _FrameB_UVOffsetScale)
    UNITY_DEFINE_INSTANCED_PROP(float,  _FrameLerp)
    UNITY_DEFINE_INSTANCED_PROP(float,  _SDFThreshold)
    UNITY_DEFINE_INSTANCED_PROP(float,  _SDFSoftness)
UNITY_INSTANCING_BUFFER_END(SDFFrameBlendProps)

#endif // SDF_FRAME_BLEND_INPUT_INCLUDED
