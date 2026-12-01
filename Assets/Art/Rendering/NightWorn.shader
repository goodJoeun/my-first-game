// 오래 쓴 사물의 재질. URP Lit 에 사용감을 더한다:
//   모서리(정점 색 r): 칠이 닳아 속 재질이 드러나고 반질반질해진다
//   바닥 쪽(정점 색 g): 걸레질과 발길에 낀 때
//   면 전체: 빛이 바랜 큰 얼룩, 긁힌 자국, 손때(매끈함이 고르지 않다), 윗면의 먼지, 완전히 평평하지 않은 판
// 무늬(Assets/Art/Textures/Worn)를 모델 공간의 세 방향에서 입혀서 크기나 UV 와 관계없이 이어지고, 물건마다 다른 자리에서 시작한다.
// 정점 색이 없는 메시(b = 1)는 모서리·때 없이 면의 사용감만 쓴다.
Shader "Night/Worn"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0, 1)) = 0.4
        _Metallic("Metallic", Range(0, 1)) = 0
        _UnderColor("Under paint", Color) = (0.5, 0.48, 0.45, 1)
        _UnderSmooth("Under smoothness", Range(0, 1)) = 0.35
        _Wear("Edge wear", Range(0, 1)) = 0.4
        _Dirt("Dirt", Range(0, 1)) = 0.4
        _Dust("Dust on top", Range(0, 1)) = 0.3
        _Scratch("Scratches", Range(0, 1)) = 0.4
        _Smudge("Smudges", Range(0, 1)) = 0.4
        _Fade("Uneven fade", Range(0, 1)) = 0.3
        _Bow("Uneven surface", Range(0, 2)) = 0.6
        _Tile("Meters per tile", Float) = 0.7
        _Seeded("Offset per object", Float) = 1
        _EmissionColor("Emission", Color) = (0,0,0,0)
        [NoScaleOffset] _WornMask("Worn mask", 2D) = "gray" {}
        [NoScaleOffset] _WornNormal("Worn normal (RGB linear)", 2D) = "bump" {}
        _Cutoff("Cutoff", Float) = 0.5
        _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(_DBUFFER_MRT1) || defined(_DBUFFER_MRT2) || defined(_DBUFFER_MRT3)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #endif

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_WornMask); SAMPLER(sampler_WornMask);
            TEXTURE2D(_WornNormal); SAMPLER(sampler_WornNormal);
            float4 _BaseColor, _UnderColor, _EmissionColor;
            float _Smoothness, _Metallic, _UnderSmooth, _Wear, _Dirt, _Dust, _Scratch, _Smudge, _Fade, _Bow, _Tile, _Seeded;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 lightmapUV : TEXCOORD1; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
                float4 wear : TEXCOORD5;       // r 모서리 g 때 b 안개
                float2 lightmapUV : TEXCOORD6;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs v = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                // 크기가 늘어난 물체도 무늬는 미터 단위로
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                float3 at = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                o.positionOS = i.positionOS.xyz * scale + frac(at * float3(3.17, 5.31, 4.73)) * 1.7 * _Seeded;
                o.normalOS = i.normalOS;
                o.uv = i.uv;
                float has = step(i.color.b, 0.5);
                o.wear = float4(i.color.rg * has, ComputeFogFactor(v.positionCS.z), 0);
                o.lightmapUV = i.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 세 방향에서 입힌 무늬
                float3 p = i.positionOS / _Tile;
                float3 w = pow(abs(normalize(i.normalOS)), 6);
                w /= w.x + w.y + w.z;
                half4 m = SAMPLE_TEXTURE2D(_WornMask, sampler_WornMask, p.zy) * w.x + SAMPLE_TEXTURE2D(_WornMask, sampler_WornMask, p.xz) * w.y + SAMPLE_TEXTURE2D(_WornMask, sampler_WornMask, p.xy) * w.z;
                half3 nx = SAMPLE_TEXTURE2D(_WornNormal, sampler_WornNormal, p.zy).rgb * 2 - 1;
                half3 ny = SAMPLE_TEXTURE2D(_WornNormal, sampler_WornNormal, p.xz).rgb * 2 - 1;
                half3 nz = SAMPLE_TEXTURE2D(_WornNormal, sampler_WornNormal, p.xy).rgb * 2 - 1;
                half3 bend = (half3(0, nx.y, nx.x) * w.x + half3(ny.x, 0, ny.y) * w.y + half3(nz.x, nz.y, 0) * w.z) * _Bow;
                half3 normalWS = normalize(i.normalWS + TransformObjectToWorldDir(bend, false) * 0.9);
                half3 flat = normalize(i.normalWS);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half smooth_ = _Smoothness, metal = _Metallic;

                // 빛바램: 밝고 어두운 큰 얼룩
                albedo *= 1 + (m.r - 0.5) * 0.30 * _Fade;
                // 손때: 매끈함이 고르지 않다
                smooth_ *= 1 + (m.b - 0.5) * 0.85 * _Smudge;
                albedo *= 1 - saturate(m.b - 0.45) * 0.10 * _Smudge;
                // 긁힌 자국
                half scr = m.g * _Scratch;
                albedo = lerp(albedo, albedo * 0.72 + _UnderColor.rgb * 0.18, scr * 0.55);
                smooth_ *= 1 - scr * 0.45;

                // 모서리: 먼저 문질러져 밝고 반질해지고, 더 닳으면 속 재질이 보인다
                half edge = i.wear.r;
                half rub = saturate(edge * 1.1 - 0.15 + (m.r - 0.5) * 0.5) * _Wear;
                albedo = lerp(albedo, albedo * 1.12 + 0.015, rub * 0.55);
                smooth_ = lerp(smooth_, saturate(smooth_ + 0.10), rub * 0.6);
                half chip = edge * 0.74 + (m.a - 0.5) * 0.62 + (m.r - 0.5) * 0.46 + scr * 0.10;
                chip = smoothstep(1.00 - 0.40 * _Wear, 1.06 - 0.40 * _Wear, chip) * step(0.02, _Wear);
                albedo = lerp(albedo, _UnderColor.rgb * (0.82 + 0.36 * m.a), chip);
                smooth_ = lerp(smooth_, _UnderSmooth, chip);

                // 때: 바닥 쪽에서 올라오고, 얼룩을 따라 낀다
                half dirt = saturate(i.wear.g * 1.15 * (0.45 + m.r * 0.9) + saturate(m.r * 0.55 + m.a * 0.35 - 0.58) * 0.8) * _Dirt;
                albedo *= lerp(half3(1, 1, 1), half3(0.40, 0.365, 0.32), saturate(dirt * 0.85));
                smooth_ *= 1 - dirt * 0.55;
                // 먼지: 위를 보는 면, 구석에 더
                half up = saturate(flat.y * 1.6 - 0.6);
                half dust = up * _Dust * saturate(0.25 + m.a * 0.75 + (m.r - 0.5) * 0.7) * (1 - rub * 0.8);
                albedo = lerp(albedo, half3(0.50, 0.48, 0.45), dust * 0.42);
                smooth_ *= 1 - dust * 0.60;

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = lerp(metal, metal * 0.6, saturate(dirt + dust));
                s.smoothness = saturate(smooth_);
                s.normalTS = half3(0, 0, 1);
                s.occlusion = 1 - 0.18 * i.wear.g * _Dirt;
                s.emission = _EmissionColor.rgb;
                s.alpha = 1;
                s.clearCoatSmoothness = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.wear.b);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                #if defined(_DBUFFER_MRT1) || defined(_DBUFFER_MRT2) || defined(_DBUFFER_MRT3)
                ApplyDecalToSurfaceData(i.positionCS, s, inputData);
                #endif
                #if defined(LIGHTMAP_ON)
                inputData.bakedGI = SampleLightmap(i.lightmapUV, flat);
                #else
                inputData.bakedGI = SampleSH(flat);
                #endif

                half4 c = UniversalFragmentPBR(inputData, s);
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
    FallBack "Universal Render Pipeline/Lit"
}
