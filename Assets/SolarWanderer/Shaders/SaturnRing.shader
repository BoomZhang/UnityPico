Shader "Solar/SaturnRing"
{
    Properties
    {
        _RingTex ("Ring Texture", 2D) = "white" {}
        _Color ("Color", Color) = (0.95,0.88,0.72,1)
        _Opacity ("Opacity", Float) = 0.95
        _PlanetRadiusWS ("Planet Radius", Float) = 77.9
        _PlanetCenterWS ("Planet Center", Vector) = (0,0,0,0)
        _ShadowStrength ("Shadow Strength", Float) = 0.85
        _InnerRadius ("Inner Radius (xR)", Float) = 1.28
        _OuterRadius ("Outer Radius (xR)", Float) = 2.41
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_RingTex); SAMPLER(sampler_RingTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _RingTex_ST;
                float4 _Color;
                float _Opacity;
                float _PlanetRadiusWS;
                float4 _PlanetCenterWS;
                float _ShadowStrength;
                float _InnerRadius;
                float _OuterRadius;
            CBUFFER_END

            float4 _SolarSunPos;
            float4 _SolarSunColor;
            float _SolarSunIntensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 ring = SAMPLE_TEXTURE2D(_RingTex, sampler_RingTex, float2(input.uv.x, 0.5));
                float alpha = ring.a * _Opacity;

                float3 N = normalize(input.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float3 L = normalize(_SolarSunPos.xyz - input.positionWS);
                float ndl = abs(dot(N, L));
                float back = pow(saturate(dot(-V, L)), 3.0);

                float3 color = ring.rgb * _Color.rgb * _SolarSunColor.rgb * _SolarSunIntensity;
                color *= 0.12 + ndl * 0.75;
                color += _Color.rgb * back * 0.35 * ndl;

                // 行星在环上的投影（解析球体阴影）
                float3 oc = input.positionWS - _PlanetCenterWS.xyz;
                float tStar = -dot(oc, L);
                float3 closest = oc + tStar * L;
                float dist2 = dot(closest, closest);
                float radius = _PlanetRadiusWS;
                float shadow = 0.0;
                if (tStar > 0.0 && dist2 < radius * radius)
                {
                    float soft = smoothstep(radius * radius, radius * radius * 0.82, dist2);
                    shadow = soft;
                }
                color *= 1.0 - shadow * _ShadowStrength;

                // 靠近内/外边缘柔和淡出
                float edge = smoothstep(0.0, 0.02, input.uv.x) * smoothstep(1.0, 0.985, input.uv.x);
                alpha *= edge;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
