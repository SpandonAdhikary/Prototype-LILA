// Sprites for the character art. SpriteRenderer.color carries state, not tint, so the swarm still batches:
//   r = 1 - flash amount, g = 1 - frozen amount, b = which flash colour (0 = _FlashA, 1 = _FlashB), a = alpha.
// Color.white is the plain sprite.
Shader "Hearthwitch/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _FlashA ("Flash A", Color) = (1, 0.949, 0.839, 1)
        _FlashB ("Flash B", Color) = (1, 1, 1, 1)
        _Frozen ("Frozen tint", Color) = (0.722, 0.91, 1, 1)
        _AlphaCurve ("Alpha curve (effects: see SpriteFx.Fx)", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _FlashA;
                half4 _FlashB;
                half4 _Frozen;
                half _AlphaCurve;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // the body only: the baked floor shadow and soft glow stay as they are
                half body = step(0.9h, t.a);
                half flash = (1.0h - i.color.r) * body;
                half frozen = (1.0h - i.color.g) * body;
                half lum = dot(t.rgb, half3(0.3h, 0.59h, 0.11h));
                t.rgb = lerp(t.rgb, saturate(lum * 1.35h) * _Frozen.rgb, frozen * 0.65h);
                t.rgb = lerp(t.rgb, lerp(_FlashA.rgb, _FlashB.rgb, i.color.b), flash);
                // effects were composited in sRGB by the art engine; blended here in linear, faint fills read much
                // stronger, so their alpha is curved down (opaque pixels stay opaque)
                t.a = pow(max(t.a, 1e-4h), _AlphaCurve) * i.color.a;
                return t;
            }
            ENDHLSL
        }
    }
}
