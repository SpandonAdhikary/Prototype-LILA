// The kill burn (the art engine's drawBurn): her fire tears the Blight out pixel by pixel, outward from the wound.
// _KeyTex (_KeySize square) holds each sprite pixel's burn key (0 at the wound, 1 at the far edge, with noise), written once at the kill.
// _Front sweeps from -0.05 to 1.07: behind it pixels are gone, at it they burn white then gold, then go to ichor and char.
Shader "Hearthwitch/SpriteBurn"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _KeyTex ("Burn keys", 2D) = "white" {}
        _White ("White", Color) = (1, 1, 1, 1)
        _Flame ("Flame White", Color) = (1, 0.949, 0.839, 1)
        _GoldL ("Gold light", Color) = (1, 0.878, 0.541, 1)
        _Gold ("Hearth Gold", Color) = (1, 0.784, 0.341, 1)
        _Ichor ("Ichor", Color) = (0.067, 0.051, 0.071, 1)
        _Char ("Char", Color) = (0.165, 0.102, 0.11, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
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
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); float4 _MainTex_TexelSize;
            TEXTURE2D(_KeyTex); SAMPLER(sampler_KeyTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _White, _Flame, _GoldL, _Gold, _Ichor, _Char;
            CBUFFER_END
            // per renderer: the sprite's rect in the atlas (px), burn front, frame (30 fps) and age (s)
            float4 _Rect;
            float _Front, _Frame, _Age, _KeySize;

            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }

            float rnd(float x, float y, float s) { return frac(sin(dot(float3(x, y, s), float3(12.9898, 78.233, 37.719))) * 43758.5453); }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float2 px = floor(i.uv * _MainTex_TexelSize.zw - _Rect.xy);
                float key = SAMPLE_TEXTURE2D(_KeyTex, sampler_KeyTex, (px + 0.5) / _KeySize).r * 1.5 - 0.25;
                float d = key - _Front;
                clip(d);
                clip(t.a - 0.01);
                half3 c;
                if (d < 0.03) c = rnd(px.x, px.y, _Frame) < 0.4 ? _White.rgb : _Flame.rgb;
                else if (d < 0.07) c = rnd(px.x, px.y, _Frame + 7) < 0.5 ? _GoldL.rgb : _Gold.rgb;
                else if (d < 0.13) c = (rnd(px.x, px.y, 13) < 0.18 && rnd(px.x, _Frame, 2) < 0.6) ? _Gold.rgb : _Ichor.rgb;
                else if (d < 0.2) c = lerp(t.rgb, _Char.rgb, 0.6);
                else c = _Age < 0.06 ? _Flame.rgb : t.rgb;
                return half4(c, t.a);
            }
            ENDHLSL
        }
    }
}
