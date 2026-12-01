Shader "Solar/SunSurface"
{
    Properties
    {
        _MainTex ("Granulation", 2D) = "white" {}
        _Color ("Base Color", Color) = (1,0.62,0.2,1)
        _HotColor ("Hot Color", Color) = (1,0.95,0.75,1)
        _Intensity ("Intensity", Float) = 3.2
        _Scroll ("Scroll Speed", Float) = 0.01
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _HotColor;
                float _Intensity;
                float _Scroll;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 uv1 = input.uv * 6.0 + float2(t * _Scroll, t * _Scroll * 0.35);
                float2 uv2 = input.uv * 16.0 - float2(t * _Scroll * 1.7, t * _Scroll * 0.8);
                float g1 = noise2(uv1);
                float g2 = noise2(uv2);
                float gran = g1 * 0.6 + g2 * 0.4;

                float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(t * 0.0015, 0.0));
                float heat = saturate(gran * 0.85 + tex.r * 0.55);
                heat = pow(heat, 1.25);

                float3 N = normalize(input.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float limb = pow(saturate(dot(N, V)), 0.45);

                float3 col = lerp(_Color.rgb, _HotColor.rgb, saturate(heat * 1.15));
                col *= _Intensity * (0.45 + 0.75 * limb);
                col += _HotColor.rgb * pow(heat, 3.0) * _Intensity * 0.6;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
