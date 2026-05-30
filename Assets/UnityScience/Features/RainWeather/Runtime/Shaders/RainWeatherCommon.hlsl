#ifndef UNITYSCIENCE_RAINWEATHER_COMMON_INCLUDED
#define UNITYSCIENCE_RAINWEATHER_COMMON_INCLUDED

// 内联 hash / 噪声，shader 自包含、不依赖随机纹理（WebGL 友好）。
// 命名加 RW_ 前缀避免与 URP 库符号冲突。

// 2D -> 1D hash（参考 Shadertoy "Heartfelt" 思路）
float RW_N21(float2 p)
{
    p = frac(p * float2(123.34, 345.45));
    p += dot(p, p + 34.345);
    return frac(p.x + p.y);
}

// 2D -> 2D hash
float2 RW_N22(float2 p)
{
    float n = RW_N21(p);
    return float2(n, RW_N21(p + n));
}

// value noise（hash 双线性插值），用于地面湿润扰动
float RW_ValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = RW_N21(i + float2(0.0, 0.0));
    float b = RW_N21(i + float2(1.0, 0.0));
    float c = RW_N21(i + float2(0.0, 1.0));
    float d = RW_N21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

#endif
