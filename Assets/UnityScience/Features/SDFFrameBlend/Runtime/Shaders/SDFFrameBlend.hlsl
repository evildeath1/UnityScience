#ifndef SDF_FRAME_BLEND_INCLUDED
#define SDF_FRAME_BLEND_INCLUDED

float SampleSDFBlend(Texture2D sdfTex, SamplerState sdfSampler,
                     float2 uvA, float2 uvB, float t)
{
    float sdfA = SAMPLE_TEXTURE2D(sdfTex, sdfSampler, uvA).r;
    float sdfB = SAMPLE_TEXTURE2D(sdfTex, sdfSampler, uvB).r;
    return lerp(sdfA, sdfB, t);
}

float SDFAlpha(float sdf, float threshold, float softness)
{
    return smoothstep(threshold - softness, threshold + softness, sdf);
}

float4 SDFFrameBlendColor(Texture2D mainTex, SamplerState mainSampler,
                          Texture2D sdfTex, SamplerState sdfSampler,
                          float2 uvA, float2 uvB,
                          float t, float threshold, float softness)
{
    float4 colorA = SAMPLE_TEXTURE2D(mainTex, mainSampler, uvA);
    float4 colorB = SAMPLE_TEXTURE2D(mainTex, mainSampler, uvB);
    float4 colorMix = lerp(colorA, colorB, t);

    float sdfMix = SampleSDFBlend(sdfTex, sdfSampler, uvA, uvB, t);

    float alpha = SDFAlpha(sdfMix, threshold, softness);

    return float4(colorMix.rgb, colorMix.a * alpha);
}

#endif // SDF_FRAME_BLEND_INCLUDED
