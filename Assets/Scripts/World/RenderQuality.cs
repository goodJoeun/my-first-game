using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 그래픽 품질·수직 동기 (12-08, PLAN_RELEASE 3-5). 설정 '화면' 탭이 고른다 (GameSettings.Quality·VSync).
//  높음(2): URP_Asset 그대로 (MSAA 4, 그림자 지도 2048·4096, 그림자 거리 25m, 렌더 배율 1)
//  보통(1): MSAA 2, 그림자 지도 2048·2048, 그림자 거리 22m
//  낮음(0): MSAA 끔, 렌더 배율 0.8, 그림자 지도 1024·1024, 부드러운 그림자 그대로, 그림자 거리 18m (낮은 사양 PC, PLAN_RELEASE 4-5)
// 품질 단계(QualitySettings)는 모두 같은 URP_Asset 을 쓰므로, 낮음·보통은 URP_Asset 의 복사본을 고쳐 지금 단계에 건다
// (에디터에서 원본 에셋이 바뀌지 않게). 높음으로 돌아오면 원본을 다시 건다.
public static class RenderQuality
{
    static RenderPipelineAsset original;
    static UniversalRenderPipelineAsset copy;
    public static int Current = 2;

    public static void Apply(int level, bool vsync)
    {
        QualitySettings.vSyncCount = vsync ? 1 : 0;
        level = Mathf.Clamp(level, 0, 2);
        if (original == null) original = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
        var src = original as UniversalRenderPipelineAsset;
        if (src == null) return;
        Current = level;
        if (level >= 2)
        {
            if (QualitySettings.renderPipeline != original) QualitySettings.renderPipeline = original;
            return;
        }
        if (copy == null)
        {
            copy = Object.Instantiate(src);
            copy.name = src.name + "_quality";
        }
        copy.msaaSampleCount = level == 0 ? 1 : 2;
        copy.renderScale = level == 0 ? 0.8f : 1f;
        copy.mainLightShadowmapResolution = level == 0 ? 1024 : 2048;
        copy.additionalLightsShadowmapResolution = level == 0 ? 1024 : 2048;
        copy.shadowDistance = level == 0 ? 18f : 22f;
        if (QualitySettings.renderPipeline != copy) QualitySettings.renderPipeline = copy;
    }
}
