Shader "WhereKingdomsGrow/URP/StylizedWater"
{
    Properties
    {
        _ShallowColor ("Shallow Water", Color) = (0.24, 0.64, 0.64, 0.84)
        _DeepColor ("Deep Water", Color) = (0.12, 0.40, 0.48, 0.92)
        _FoamColor ("Ripple Highlight", Color) = (0.88, 0.96, 0.96, 0.88)
        _WaveSpeed ("Wave Speed", Range(0, 3)) = 0.75
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _WaveSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 posWS = TransformObjectToWorld(posOS);
                posOS.y += sin(posWS.x * 0.45 + _Time.y * _WaveSpeed) * 0.04
                         + cos(posWS.z * 0.55 + _Time.y * _WaveSpeed * 1.2) * 0.04;
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float ripple1 = sin(IN.positionWS.x * 1.1 + t * 1.4) * cos(IN.positionWS.z * 0.9 - t * 1.1);
                float ripple2 = sin((IN.positionWS.x + IN.positionWS.z) * 0.65 - t * 1.7);
                float sparkle = smoothstep(0.68, 0.92, (ripple1 + ripple2) * 0.5 + 0.35);

                Light mainLight = GetMainLight();
                half3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, ripple1 * 0.5 + 0.5);
                waterCol = lerp(waterCol, _FoamColor.rgb, sparkle * 0.38);
                waterCol *= lerp(0.5, 1.05, saturate(mainLight.direction.y * 1.6 + 0.4)) * mainLight.color + 0.16;

                waterCol = MixFog(waterCol, IN.fogFactor);
                return half4(waterCol, _ShallowColor.a);
            }
            ENDHLSL
        }
    }
}
