// 화면 질감 C 'VHS' (PLAN_STEAM 4-1, 12-07): 낡은 비디오테이프처럼 조금 흐리고, 색이 옆으로 번지고, 가로 줄이 가끔 떨린다.
// NightVhsFeature 가 메인 카메라(후처리를 켠 카메라)에만 건다. CCTV 화면과 헷갈리지 않게 시각·흑백·글자는 넣지 않는다.
// _VhsAmount 0 이면 그대로, 1 이면 다 건다 (NightLook 이 전역 값으로 준다).
// _NightGamma: 설정의 밝기 (12-08, PLAN_RELEASE 3-5). 화면 값(sRGB)에 감마로 건다: 검정·흰색은 그대로, 어두운 쪽만 오르내린다. 1 이면 그대로.
Shader "Night/Vhs"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "NightVhs"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _VhsAmount;
            float _NightGamma;

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            float3 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }

            // 밝기: 화면 값에서 감마 (값이 아직 안 들어왔으면(0) 그대로)
            float3 Bright(float3 c)
            {
                float e = _NightGamma > 0.01 ? _NightGamma : 1.0;
                if (abs(e - 1.0) < 0.001) return c;
                return SRGBToLinear(pow(LinearToSRGB(max(c, 0.0)), e));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float a = saturate(_VhsAmount);
                if (a <= 0.0) return half4(Bright(Tap(uv)), 1.0);   // 밝기만
                float px = 1.0 / _ScreenParams.x;
                float t = _Time.y;

                // 가로 떨림: 1초에 열두 번 바뀌는 무작위 줄 몇 개만 조금 밀린다
                float row = floor(uv.y * 240.0);
                float tick = floor(t * 12.0);
                float n = Hash(float2(row, tick));
                float shift = n > 0.965 ? (Hash(float2(row + 7.0, tick)) - 0.5) * 6.0 * px : 0.0;
                // 위에서 아래로 천천히 지나가는 트래킹 띠 (7초에 한 번): 띠 안은 조금 더 밀리고 밝다
                float bandY = 1.0 - frac(t / 7.0);
                float band = 1.0 - smoothstep(0.0, 0.025, abs(uv.y - bandY));
                shift += band * (Hash(float2(row, tick + 3.0)) - 0.5) * 8.0 * px;
                float2 u = float2(uv.x + shift * a, uv.y);

                // 조금 흐리게 (가로로만, 테이프의 낮은 가로 해상도) + 색 번짐 (빨강은 오른쪽, 파랑은 왼쪽)
                float b = 1.2 * px;
                float3 soft = Tap(u) * 0.5 + (Tap(u + float2(b, 0)) + Tap(u - float2(b, 0))) * 0.25;
                float c = 1.8 * px;
                float3 col = float3(Tap(u + float2(c, 0)).r * 0.6 + soft.r * 0.4, soft.g, Tap(u - float2(c, 0)).b * 0.6 + soft.b * 0.4);

                // 밝기를 만지는 것은 화면에 보이는 값(sRGB)에서: 이 텍스처는 선형 값이라 0.008 만 더해도 검정이 23/255 로 떠서 뿌옇게 보였다 (12-07 시안 비교)
                float3 g = LinearToSRGB(max(col, 0.0));
                g += band * 0.012;                                          // 트래킹 띠는 아주 조금만 밝게
                g *= 0.975 + 0.025 * sin(i.positionCS.y * 2.094);           // 주사선: 3픽셀마다 아주 옅게
                g = g * 0.985 + 0.012;                                      // 테이프는 아주 검은색을 못 낸다: 검정을 3/255 쯤
                col = SRGBToLinear(g);

                float3 src = Tap(uv);
                return half4(Bright(lerp(src, col, a)), 1.0);
            }
            ENDHLSL
        }
    }
}
