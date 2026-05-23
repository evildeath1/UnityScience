Shader "UnityScience/Light2DShadow"
{
    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        // 改造：阴影区写入 shadowRT（绝对覆盖色），不再用 RevSub 从 lightRT 扣光。
        // 标准 alpha blend：多盏灯阴影按写入顺序叠加，前一盏的 shadowColor 会被后一盏的高 alpha 区域覆盖。
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Light2DInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldPos : TEXCOORD0;
                float4 color : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(worldPos);
                output.worldPos = worldPos.xy;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 顶点 RGB = 该灯的 shadowColor（CPU 端 Shadow2DSystem 写入）
                // 顶点 alpha：阴影主体=1，penumbra 外缘=0 → frag 阶段顶点插值自然得到柔化过渡
                // 距离衰减 atten 与光强度 _LightColor.a 进一步压低远端 / 弱光的阴影 alpha
                float atten = Light2DAttenuation(input.worldPos);
                half a = input.color.a * atten * _LightColor.a;
                return half4(input.color.rgb, a);
            }
            ENDHLSL
        }
    }
}
