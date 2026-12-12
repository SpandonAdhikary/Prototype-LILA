// Additive sprite light (the art engine's light layer): adds texture x vertex colour x strength onto what is below.
Shader "Hearthwitch/SpriteAdd"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        ZWrite Off
        Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ UNITY_COLORSPACE_GAMMA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.color = v.color; o.uv = v.uv; return o; }
            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // The art engine adds light in sRGB. Here colours are linear, so the strength (alpha) is taken
                // to linear too: faint light stays faint instead of washing everything pale.
                half k = t.a * i.color.a;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                k = pow(max(k, 1e-4h), 2.2h);
                #endif
                return half4(t.rgb * i.color.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
