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

        BlendOp RevSub
        Blend One One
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
                float shadowAlpha : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(worldPos);
                output.worldPos = worldPos.xy;
                output.shadowAlpha = input.color.a;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float atten = Light2DAttenuation(input.worldPos);
                float val = _LightColor.a * atten * input.shadowAlpha;
                return half4(_LightColor.rgb * val, 1.0);
            }
            ENDHLSL
        }
    }
}
