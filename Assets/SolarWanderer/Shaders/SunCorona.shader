Shader "Solar/SunCorona"
{
    Properties
    {
        _Color ("Color", Color) = (1,0.7,0.28,1)
        _Intensity ("Intensity", Float) = 1.2
        _Falloff ("Falloff", Float) = 3.0
        _RaySpeed ("Ray Speed", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Falloff;
                float _RaySpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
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
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv - 0.5;
                float r = length(p) * 2.0;
                float inside = saturate(1.0 - r);
                float2 dir = normalize(p + 1e-5);
                float angle = atan2(dir.y, dir.x);

                float t = _Time.y * _RaySpeed;
                float rays = noise2(float2(angle * 9.0 + t, r * 4.0 - t * 0.7));
                rays = pow(rays, 1.6);
                float ring = noise2(float2(angle * 3.0 - t * 0.5, r * 2.0 + t));
                float glow = pow(inside, _Falloff) * (0.55 + rays * 0.9 + ring * 0.25);
                float core = pow(inside, 14.0) * 1.4;

                return half4(_Color.rgb * (glow + core) * _Intensity, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
