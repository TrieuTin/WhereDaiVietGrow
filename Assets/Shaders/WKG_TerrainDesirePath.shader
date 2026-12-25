Shader "WhereKingdomsGrow/URP/TerrainDesirePath"
{
    Properties
    {
        _ControlMap ("Control Map (R=Wear G=Road B=Fertility A=Shore)", 2D) = "black" {}
        _GrassColor ("Lush Grass", Color) = (0.36, 0.56, 0.25, 1)
        _FertileGrassColor ("Fertile Valley Grass", Color) = (0.28, 0.52, 0.22, 1)
        _AutumnGrassColor ("Autumn Meadow", Color) = (0.64, 0.54, 0.24, 1)
        _HillRockColor ("Hill Rock", Color) = (0.48, 0.45, 0.40, 1)
        _DirtPathColor ("Desire Dirt Path", Color) = (0.58, 0.44, 0.29, 1)
        _BrickRoadColor ("Village Brick Road", Color) = (0.64, 0.34, 0.25, 1)
        _SandColor ("Riverbank Sand", Color) = (0.72, 0.65, 0.48, 1)
        _SnowColor ("Winter Frost Snow", Color) = (0.90, 0.93, 0.96, 1)
        _SeasonAutumn ("Autumn Blend", Range(0, 1)) = 0
        _SeasonWinter ("Winter Blend", Range(0, 1)) = 0
        _ShowFertilityOverlay ("Show Fertility Overlay", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_ControlMap);
            SAMPLER(sampler_ControlMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _GrassColor;
                half4 _FertileGrassColor;
                half4 _AutumnGrassColor;
                half4 _HillRockColor;
                half4 _DirtPathColor;
                half4 _BrickRoadColor;
                half4 _SandColor;
                half4 _SnowColor;
                float _SeasonAutumn;
                float _SeasonWinter;
                float _ShowFertilityOverlay;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 normalWS = normalize(IN.normalWS);
                half4 ctrl = SAMPLE_TEXTURE2D(_ControlMap, sampler_ControlMap, IN.uv);

                float desireWear = ctrl.r;
                float stoneRoad = ctrl.g;
                float fertility = ctrl.b;
                float shoreMask = ctrl.a;

                // Subtle organic world-space variation so meadows look painterly
                float grain = hash21(floor(IN.positionWS.xz * 1.8)) * 0.08 - 0.04;
                float fineGrain = sin(IN.positionWS.x * 1.4) * cos(IN.positionWS.z * 1.4) * 0.03;

                // Base grass tinted by fertility and seasons
                half3 baseGrass = lerp(_GrassColor.rgb, _FertileGrassColor.rgb, fertility);
                baseGrass = lerp(baseGrass, _AutumnGrassColor.rgb, _SeasonAutumn * 0.72);
                baseGrass += grain + fineGrain;

                // Steep slopes show warm hillside rock
                float slope = 1.0 - saturate(normalWS.y);
                half3 terrain = lerp(baseGrass, _HillRockColor.rgb, smoothstep(0.14, 0.36, slope));

                // Riverbank sand near water
                terrain = lerp(terrain, _SandColor.rgb + grain * 0.5, smoothstep(0.25, 0.85, shoreMask));

                // Organic Desire Paths (villager foot-worn trails!)
                float wearFactor = smoothstep(0.08, 0.75, desireWear);
                half3 dirtTint = _DirtPathColor.rgb + grain * 0.9;
                terrain = lerp(terrain, dirtTint, wearFactor);

                // Hand-laid Vietnamese terracotta brick/stone village lane with paving pattern
                float2 brickUV = frac(IN.positionWS.xz * 1.35);
                float mortar = (brickUV.x < 0.08 || brickUV.y < 0.08) ? 0.84 : 1.0;
                half3 brickTint = (_BrickRoadColor.rgb + grain * 0.5) * mortar;
                terrain = lerp(terrain, brickTint, smoothstep(0.2, 0.7, stoneRoad));

                // Gentle winter snow/frost dusting (worn paths stay slightly clearer!)
                float snowMask = _SeasonWinter * (1.0 - wearFactor * 0.45) * (1.0 - stoneRoad * 0.55) * (1.0 - shoreMask * 0.5);
                terrain = lerp(terrain, _SnowColor.rgb, saturate(snowMask * 0.78));

                // Optional fertility overlay when placing Rice Paddies
                if (_ShowFertilityOverlay > 0.01)
                {
                    half3 fertVis = lerp(half3(0.65, 0.45, 0.25), half3(0.18, 0.88, 0.32), fertility);
                    terrain = lerp(terrain, fertVis, _ShowFertilityOverlay * 0.52 * (1.0 - shoreMask));
                }

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half lit = lerp(0.35, 1.0, NdotL) * lerp(0.55, 1.0, mainLight.shadowAttenuation);
                half3 ambient = SampleSH(normalWS) * 0.65;

                half3 color = terrain * (mainLight.color * lit + ambient);
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
