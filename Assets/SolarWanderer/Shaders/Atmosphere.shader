Shader "Solar/Atmosphere"
{
    Properties
    {
        _Color ("Color", Color) = (0.35,0.65,1,1)
        _Intensity ("Intensity", Float) = 1
        _Power ("Rim Power", Float) = 3.2
        _SunBoost ("Sun Boost", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+2" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Back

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
                float _Power;
                float _SunBoost;
            CBUFFER_END

            float4 _SolarSunPos;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - input.positionWS);
                float3 L = normalize(_SolarSunPos.xyz - input.positionWS);
                float rim = pow(1.0 - saturate(dot(N, V)), _Power);
                float sunFacing = saturate(dot(N, L) * 0.5 + 0.5);
                float amount = rim * _Intensity * (0.35 + _SunBoost * sunFacing);
                return half4(_Color.rgb * amount, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
