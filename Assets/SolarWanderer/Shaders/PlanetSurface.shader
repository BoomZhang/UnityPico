Shader "Solar/PlanetSurface"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _NightMap ("Night Lights", 2D) = "black" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.05
        _SpecStrength ("Specular", Float) = 0
        _Shininess ("Shininess", Float) = 32
        _AtmoColor ("Atmosphere Color", Color) = (0.3,0.6,1,1)
        _AtmoStrength ("Atmosphere Rim", Range(0,3)) = 0.5
        _NightIntensity ("Night Lights", Float) = 0
        _Terminator ("Terminator Softness", Range(0.001,0.5)) = 0.06
        _Ambient ("Ambient", Range(0,0.3)) = 0.012
        _UseAlphaAsMask ("Use Alpha As Ocean Mask", Float) = 0
        _RingShadow ("Ring Shadow", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NightMap);  SAMPLER(sampler_NightMap);
            TEXTURE2D(_BumpMap);   SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _NightMap_ST;
                float4 _BumpMap_ST;
                float4 _Tint;
                float _BumpScale;
                float _Smoothness;
                float _SpecStrength;
                float _Shininess;
                float4 _AtmoColor;
                float _AtmoStrength;
                float _NightIntensity;
                float _Terminator;
                float _Ambient;
                float _UseAlphaAsMask;
                float _RingShadow;
            CBUFFER_END

            float4 _SolarSunPos;
            float4 _SolarSunColor;
            float _SolarSunIntensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                o.tangentWS = nrm.tangentWS;
                o.bitangentWS = nrm.bitangentWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            float3 FresnelSchlick(float3 F0, float cosTheta)
            {
                return F0 + (1.0 - F0) * pow(1.0 - saturate(cosTheta), 5.0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float3 L = normalize(_SolarSunPos.xyz - input.positionWS);
                float3 N = normalize(input.normalWS);

                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                N = normalize(nTS.x * input.tangentWS + nTS.y * input.bitangentWS + nTS.z * N);

                float4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float3 albedo = albedoSample.rgb * _Tint.rgb;
                float ocean = 1.0;
                if (_UseAlphaAsMask > 0.5)
                    ocean = saturate((albedoSample.b - albedoSample.r * 1.05) * 4.0);

                float ndl = dot(N, L);
                float soft = max(_Terminator, 0.002);
                float lit = smoothstep(-soft, soft * 2.4, ndl);
                float diff = saturate(ndl) * 0.94 + 0.06 * saturate(ndl + 0.25);

                float3 sun = _SolarSunColor.rgb * _SolarSunIntensity;
                float3 color = albedo * (sun * diff + _Ambient);

                // 海面高光
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), _Shininess) * _SpecStrength * ocean * lit;
                float3 F0 = float3(0.06, 0.08, 0.1);
                color += FresnelSchlick(F0, saturate(dot(N, H))) * spec * sun;

                // 夜面城市灯光
                float night = SAMPLE_TEXTURE2D(_NightMap, sampler_NightMap, input.uv).r;
                color += float3(1.0, 0.72, 0.35) * night * _NightIntensity * (1.0 - lit) * smoothstep(0.15, -0.25, ndl);

                // 大气边缘散射
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);
                float forward = 0.25 + 0.75 * saturate(ndl * 0.5 + 0.5);
                color += _AtmoColor.rgb * fresnel * _AtmoStrength * forward;

                // 环阴影（简化：土星环投影）
                color *= 1.0 - _RingShadow * 0.35;

                // 轻微暗角保护，避免过曝
                color = max(color, 0.0);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
