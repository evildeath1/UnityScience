Shader "UnityScience/Afterimage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TintColor    ("Afterimage Tint Color", Color) = (1,1,1,1)
        _TintStrength ("Tint Strength", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5  // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10 // OneMinusSrcAlpha
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"             = "Transparent"
            "IgnoreProjector"   = "True"
            "RenderType"        = "Transparent"
            "PreviewType"       = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment fragAfterimage
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            // 复用 Unity 自带精灵顶点路径：正确处理 _RendererColor（SpriteRenderer.color）、_Flip、PixelSnap，
            // 与 Sprites/Default 同一经过验证的渲染管线行为；frag 仅在其上叠加残影染色。
            #include "UnitySprites.cginc"

            fixed4 _TintColor;
            fixed _TintStrength;

            fixed4 fragAfterimage(v2f IN) : SV_Target
            {
                // IN.color = 顶点色 * _RendererColor * _Color，已含 SpriteRenderer.color 的 alpha（淡出经此生效）
                fixed4 c = SampleSpriteTexture(IN.texcoord) * IN.color;
                c.rgb = lerp(c.rgb, _TintColor.rgb, _TintStrength); // 向染色色插值，alpha 不变
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
