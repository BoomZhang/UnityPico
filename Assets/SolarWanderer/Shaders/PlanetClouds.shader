Shader "Solar/PlanetClouds"
{
    Properties
    {
        _CloudMap ("Clouds", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Opacity ("Opacity", Range(0,1)) = 0.9
        _Terminator ("Terminator", Range(0.001,0.5)) = 0.08
        _Shadow ("Shadow", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _CloudMap_ST;
                float4 _Color;
                float _Opacity;
                float _Terminator;
                float _Shadow;
            CBUFFER_END

            float4 _SolarSunPos;
            float4 _SolarSunColor;
            float _SolarSunIntensity;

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
                o.uv = TRANSFORM_TEX(input.uv, _CloudMap);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, input.uv);
                float alpha = tex.a * _Opacity * _Color.a;
                float3 N = normalize(input.normalWS);
                float3 L = normalize(_SolarSunPos.xyz - input.positionWS);
                float lit = smoothstep(-_Terminator, _Terminator * 2.5, dot(N, L));
                float3 col = _Color.rgb * (_SolarSunColor.rgb * _SolarSunIntensity * (0.08 + lit * 0.95));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
