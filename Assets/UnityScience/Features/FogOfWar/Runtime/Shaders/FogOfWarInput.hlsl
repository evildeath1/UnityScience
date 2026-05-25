#ifndef UNITYSCIENCE_FOGOFWAR_INPUT_INCLUDED
#define UNITYSCIENCE_FOGOFWAR_INPUT_INCLUDED

// 三张纹理：mask 由 CPU 端 FogGrid 上传；cloud / dissolve 由 Editor 工具程序化生成。
TEXTURE2D(_FogMask);     SAMPLER(sampler_FogMask);
TEXTURE2D(_CloudTex);    SAMPLER(sampler_CloudTex);
TEXTURE2D(_DissolveTex); SAMPLER(sampler_DissolveTex);

CBUFFER_START(UnityPerMaterial)
    float4 _MainColor;
    float4 _CloudTiling;       // xy = tilingA, zw = tilingB
    float4 _CloudSpeed;        // xy = speedA,  zw = speedB
    float4 _EdgeParams;        // x = softness, y = distortStrength, zw = offsetXY
    float4 _ShadowOffset;      // xy = offset(米), zw 未用
    float4 _ShadowColor;
    float4 _SelectTint;
    float  _SelectBlinkSpeed;
    float4 _GridParams;        // x = gridSize(N), y = cellSize, zw = gridOrigin(米)
CBUFFER_END

// 世界 XY → maskUV，归一化到 [0,1]
float2 FogOfWar_WorldToMaskUV(float2 wpXY)
{
    float worldSize = _GridParams.x * _GridParams.y; // N * cellSize
    return (wpXY - _GridParams.zw) / max(1e-4, worldSize);
}

#endif
