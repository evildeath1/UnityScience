#ifndef SPINE_GPU_ANIMATION_INCLUDED
#define SPINE_GPU_ANIMATION_INCLUDED

// Animation texture: baked bone 2D affine transforms
// Layout: width = boneCount * 2, height = totalFrames
// Per bone, 2 pixels: (a,b,c,d) and (tx,ty,0,0)
TEXTURE2D(_AnimTex);
SAMPLER(sampler_AnimTex);
float4 _AnimTex_TexelSize; // (1/w, 1/h, w, h)

// Sample a single bone's 2D affine transform (relative to setup pose)
// boneIndex: 0-based bone index (integer stored as float)
// frameRow: row in texture (fractional for future interpolation)
// rotScale: output (a, b, c, d) — 2x2 rotation/scale
// translate: output (tx, ty) — translation
void SampleBone(float boneIndex, float frameRow,
                out float4 rotScale, out float2 translate)
{
    float texW = _AnimTex_TexelSize.z;
    float texH = _AnimTex_TexelSize.w;

    float u0 = (boneIndex * 2.0 + 0.5) / texW;
    float u1 = (boneIndex * 2.0 + 1.5) / texW;
    float v  = (frameRow + 0.5) / texH;

    rotScale  = SAMPLE_TEXTURE2D_LOD(_AnimTex, sampler_AnimTex, float2(u0, v), 0);
    translate = SAMPLE_TEXTURE2D_LOD(_AnimTex, sampler_AnimTex, float2(u1, v), 0).xy;
}

// Apply 2D affine transform to a position
// posOS: input position (setup-pose world space, stored in mesh)
// rotScale: (a, b, c, d) from SampleBone
// translate: (tx, ty) from SampleBone
float3 ApplyBoneTransform(float3 posOS, float4 rotScale, float2 translate)
{
    float3 result;
    result.x = rotScale.x * posOS.x + rotScale.y * posOS.y + translate.x;
    result.y = rotScale.z * posOS.x + rotScale.w * posOS.y + translate.y;
    result.z = posOS.z;
    return result;
}

// Calculate frame row from animation parameters
float CalcFrameRow(float startFrame, float frameCount, float normalizedTime)
{
    float frame = normalizedTime * (frameCount - 1.0);
    return startFrame + frame;
}

// Skin a vertex with up to 4 bone influences
// bw0: (boneIndex0, weight0, boneIndex1, weight1) from UV2
// bw1: (boneIndex2, weight2, boneIndex3, weight3) from UV3
float3 SpineGPUSkin(float3 posOS, float4 bw0, float4 bw1, float frameRow)
{
    float3 skinned = float3(0, 0, posOS.z);
    float4 rs;
    float2 tr;

    // Bone 0
    if (bw0.y > 0.001)
    {
        SampleBone(bw0.x, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw0.y;
    }

    // Bone 1
    if (bw0.w > 0.001)
    {
        SampleBone(bw0.z, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw0.w;
    }

    // Bone 2
    if (bw1.y > 0.001)
    {
        SampleBone(bw1.x, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw1.y;
    }

    // Bone 3
    if (bw1.w > 0.001)
    {
        SampleBone(bw1.z, frameRow, rs, tr);
        float3 p = ApplyBoneTransform(posOS, rs, tr);
        skinned.xy += p.xy * bw1.w;
    }

    return skinned;
}

#endif // SPINE_GPU_ANIMATION_INCLUDED
