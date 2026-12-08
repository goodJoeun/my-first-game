using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// 화면 질감 C 'VHS' 를 거는 렌더러 기능 (PLAN_STEAM 4-1, 12-07). URP_Renderer 에 RenderSetup 이 붙인다.
// 메인 카메라(후처리를 켠 게임 카메라)에만 건다: CCTV·얼굴 사진 카메라는 후처리가 꺼져 있어 빠진다.
// NightLook.VhsAmount 가 0 이고 밝기가 그대로(NightLook.Gamma 1)면 아무것도 하지 않는다 (A·B 시안). 밝기만 바꾸면 밝기만 건다 (12-08, PLAN_RELEASE 3-5).
public class NightVhsFeature : ScriptableRendererFeature
{
    public Material material;
    VhsPass pass;

    public override void Create()
    {
        pass = new VhsPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if ((NightLook.VhsAmount <= 0f && NightLook.Gamma == 1f) || material == null) return;
        if (renderingData.cameraData.cameraType != CameraType.Game || !renderingData.cameraData.postProcessEnabled) return;
        pass.material = material;
        pass.requiresIntermediateTexture = true;
        renderer.EnqueuePass(pass);
    }

    class VhsPass : ScriptableRenderPass
    {
        public Material material;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var res = frameData.Get<UniversalResourceData>();
            if (res.isActiveTargetBackBuffer) return;
            var src = res.activeColorTexture;
            var desc = renderGraph.GetTextureDesc(src);
            desc.name = "_NightVhs";
            desc.clearBuffer = false;
            var dst = renderGraph.CreateTexture(desc);
            renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(src, dst, material, 0), "NightVhs");
            res.cameraColor = dst;
        }
    }
}
