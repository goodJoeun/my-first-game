using UnityEngine;

// CCTV 화면을 언제 그리나 (12-17, Steam 출시 전 최적화 점검)
// CCTV 카메라는 매장 전체를 한 번 더 그린다(그림자·SSAO 까지, 그리기 호출이 내 화면보다 많다). 예전에는 늘 켜 두어 바깥 순찰·출근길·엔딩에서도
// 매 프레임 그렸고, 계산대 프레임 시간의 40% 가까이(10.1ms 중 3.9ms, RTX 4060·i5-12400F 1080p) 들었다.
// 이제 모니터 화면이 내 화면에 들어올 때만, 초당 CctvFps 번 그린다(CCTV 다운 끊김이기도 하다). 안 볼 때는 마지막 장면이 남고,
// 다시 보는 그 프레임에 바로 새로 그린다(어제 장면이 비치지 않게). 일시정지 중에는 그리지 않는다.
// CCTV 속 연출(cctv_glimpse·cctv_aisle·cctv_me 등)은 모두 몇 초씩 이어져 초당 15번이면 다 잡힌다.
// 그림자는 그대로 둔다: 끄면 계산대 불빛 아래 점원의 긴 그림자가 사라져 떠 보였고, 아끼는 것은 평균 0.5ms 뿐이었다(12-17 측정).
// CCTV 를 그리는 프레임은 다른 프레임보다 6ms 쯤 더 들지만(계산대 p95 10.5~11ms) 예전에 늘 그리던 모든 프레임(9.8~10.7ms)과 비슷하다.
// 빠른 화면에서 몇 프레임마다 꼭 그리게 해 봤지만 나아지지 않아 뺐다.
public partial class StoreWorld
{
    public const float CctvFps = 15f;
    readonly Plane[] cctvPlanes = new Plane[6];
    float cctvNextAt;
    bool cctvWasSeen;

    // 모니터 화면이 지금 내 화면에 보이는가 (앞쪽에서, 화면 틀 안에)
    bool CctvMonitorInView()
    {
        if (cctvMonitor == null || !cctvMonitor.enabled || !cctvMonitor.gameObject.activeInHierarchy) return false;
        var main = Camera.main;
        if (main == null || !main.enabled) return false;
        var b = cctvMonitor.bounds;
        // 화면은 -forward 를 본다 (StoreWorld.CounterPiece.cs 와 같은 기준). 옆으로 비스듬히 보는 것까지는 보이는 것으로
        if (Vector3.Dot(main.transform.position - b.center, -cctvMonitor.transform.forward) < -0.05f) return false;
        GeometryUtility.CalculateFrustumPlanes(main, cctvPlanes);
        return GeometryUtility.TestPlanesAABB(cctvPlanes, b);
    }

    // Update 맨 앞에서 (일시정지로 Update 가 돌아가기 전): 이번 프레임에 CCTV 카메라를 켤지
    void UpdateCctvFeed()
    {
        if (cctvCamera == null) return;
        bool seen = !GameTime.Paused && CctvMonitorInView();
        bool draw = false;
        if (seen)
        {
            float now = Time.unscaledTime;
            if (!cctvWasSeen || now >= cctvNextAt)
            {
                draw = true;
                // 일정한 간격으로 (프레임이 조금씩 늦어도 초당 15번에 맞게), 오래 멈췄다 오면 지금부터
                cctvNextAt = cctvWasSeen && now - cctvNextAt < 0.25f ? cctvNextAt + 1f / CctvFps : now + 1f / CctvFps;
            }
        }
        cctvWasSeen = seen;
        if (cctvCamera.enabled != draw) cctvCamera.enabled = draw;
    }
}
