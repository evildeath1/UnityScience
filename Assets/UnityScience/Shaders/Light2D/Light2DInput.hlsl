#ifndef LIGHT2D_INPUT_INCLUDED
#define LIGHT2D_INPUT_INCLUDED

CBUFFER_START(Light2DParams)
    float2 _LightPos;
    float4 _LightColor;
    float  _LightRadius;
    float  _LightFalloff;
CBUFFER_END

float Light2DAttenuation(float2 worldPos)
{
    float dist = distance(worldPos, _LightPos);
    float atten = saturate(1.0 - dist / _LightRadius);
    return pow(atten, _LightFalloff);
}

#endif
