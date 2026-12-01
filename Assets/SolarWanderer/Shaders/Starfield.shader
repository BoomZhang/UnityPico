Shader "Solar/Starfield"
{
    Properties
    {
        _TopColor ("Zenith Tint", Color) = (0.012,0.016,0.035,1)
        _BottomColor ("Nadir Tint", Color) = (0.004,0.006,0.014,1)
        _StarBrightness ("Star Brightness", Float) = 1.2
        _GalaxyBrightness ("Galaxy Brightness", Float) = 0.55
        _GalaxyColor ("Galaxy Color", Color) = (0.62,0.68,0.9,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _TopColor;
                float4 _BottomColor;
                float _StarBrightness;
                float _GalaxyBrightness;
                float4 _GalaxyColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.direction = input.positionOS.xyz;
                return o;
            }

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float3 hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float starLayer(float3 dir, float scale, float threshold, float size, out float3 tint)
            {
                float3 p = dir * scale;
                float3 cell = floor(p);
                float3 f = frac(p) - 0.5;
                float h = hash31(cell);
                float3 rnd = hash33(cell + 3.71);
                float d = length(f - (rnd - 0.5) * 0.55);
                tint = lerp(float3(0.72, 0.82, 1.0), float3(1.0, 0.88, 0.72), rnd.z);
                float bright = step(threshold, h) * smoothstep(size, 0.0, d) * (0.35 + 0.65 * rnd.x);
                return bright * bright;
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i);
                float n100 = hash31(i + float3(1,0,0));
                float n010 = hash31(i + float3(0,1,0));
                float n110 = hash31(i + float3(1,1,0));
                float n001 = hash31(i + float3(0,0,1));
                float n101 = hash31(i + float3(1,0,1));
                float n011 = hash31(i + float3(0,1,1));
                float n111 = hash31(i + float3(1,1,1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float fbm3(float3 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    v += noise3(p) * a;
                    p *= 2.03;
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float up = saturate(dir.y * 0.5 + 0.5);
                float3 col = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, up));

                float3 tintA, tintB, tintC;
                float s1 = starLayer(dir, 620.0, 0.985, 0.30, tintA);
                float s2 = starLayer(dir, 340.0, 0.995, 0.34, tintB);
                float s3 = starLayer(dir, 150.0, 0.9985, 0.42, tintC);
                float3 stars = tintA * s1 * 1.4 + tintB * s2 * 2.2 + tintC * s3 * 3.4;
                col += stars * _StarBrightness;

                // 银河带
                float3 galacticNormal = normalize(float3(0.28, 0.86, 0.42));
                float band = exp(-pow(abs(dot(dir, galacticNormal)) / 0.09, 2.0));
                float cloud = fbm3(dir * 9.0 + float3(11.0, 3.0, 7.0));
                float dust = fbm3(dir * 23.0 - float3(4.0, 8.0, 2.0));
                float milky = band * saturate(cloud * 1.5 - 0.3) * (0.55 + 0.7 * dust);
                col += _GalaxyColor.rgb * milky * _GalaxyBrightness;
                col += float3(0.9, 0.6, 0.42) * band * pow(saturate(cloud), 3.0) * 0.12 * _GalaxyBrightness;

                // 极弱星云
                float nebula = fbm3(dir * 2.2 + float3(5.0, 1.0, 9.0));
                col += float3(0.12, 0.18, 0.35) * pow(saturate(nebula - 0.58), 2.0) * 0.08;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
