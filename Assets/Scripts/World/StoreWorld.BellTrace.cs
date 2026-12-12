using System.Collections;
using UnityEngine;
using static SynthClips;

// 호출벨을 받으러 계산대 앞에 왔을 때 가끔 (GameController.Threat.cs 가 고른다, RunRules.BellTrace*). 12-06
// 놀라는 일이다 (StoreWorld.Scares.cs 와 같다): 판정 영역도 충돌체도 없고 남는 것도 없다. 신고할 것도, 위험도도 없다.
//  ring    눈앞의 호출벨이 한 번 더 '띵' 울린다. 아무도 없다
//  breath  계산대 안쪽, 늘 내가 서는 자리에서 숨소리가 난다
//  cctv    계산대 안쪽 CCTV 모니터가 지직거린다. 화면 속에는 내 바로 뒤에 누가 서 있다 (CCTV 에만 비친다).
//          모니터를 보면 화면이 한 번 지직, 하고 그 사람은 없다 (사람 모습은 한순간만: Scares.cs 머리말). 안 보면 20초 뒤 그냥 그친다.
public partial class StoreWorld
{
    Texture2D cctvNoise;
    int cctvNoiseFrame = -100;   // 모래 화면을 마지막으로 칠한 프레임 (GuardCctvFeed 가 본다)
    public bool BellGhostOn { get; private set; }   // 봇·로그용: CCTV 속 내 뒤에 누가 서 있다

    public bool BellTrace(string kind)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || outsideMode) return false;
        LastScareNote = null;
        switch (kind)
        {
            case "ring":
                Run(BellAgain());
                LastScareNote = "bell_ring";
                return true;
            case "breath":
            {
                var at = new Vector3(counterPos.x, 1.5f, counterPos.z);
                if (Flat(cam.transform.position, at) < 1.0f) return false;   // 이미 그 자리에 서 있다
                Run(BellBreath(at));
                LastScareNote = "bell_breath";
                return true;
            }
            case "cctv":
                if (cctvMonitor == null || clerk == null || BellGhostOn) return false;
                Run(BellCctv());
                LastScareNote = "bell_cctv";
                return true;
        }
        return false;
    }

    IEnumerator BellAgain()
    {
        yield return new WaitForSeconds(Random.Range(1.4f, 2.2f));
        CounterBell(1);
    }

    IEnumerator BellBreath(Vector3 at)
    {
        yield return new WaitForSeconds(Random.Range(1.2f, 2f));
        var s = ScareSound(at, BreathClip(), 0.8f, 0.6f, 7f);
        s.spatialBlend = 1f;
    }

    IEnumerator BellCctv()
    {
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var hiss = ScareSound(mon, StaticClip(), 0.3f, 0.5f, 7f, true);
        yield return CctvStatic(0.5f, hiss);
        var ghost = CctvGhost(clerk.position, clerk.eulerAngles.y);
        float end = Time.time + 20f, seen = 0f, nextBurst = Time.time + Random.Range(3f, 5f);
        while (Time.time < end && ghost != null && cam != null)
        {
            // 화면 속 내 바로 뒤에, 나를 보고 선다
            var back = clerk.position - clerk.forward * 0.55f;
            ghost.position = new Vector3(back.x, 0f, back.z);
            ghost.rotation = Quaternion.Euler(0, clerk.eulerAngles.y, 0);
            bool looking = MonitorLooked(cam, mon, 180f);   // 화면 쪽에서 볼 때만
            seen = looking ? seen + Time.deltaTime : 0f;
            if (seen > 0.45f) break;
            if (Time.time > nextBurst && !looking)
            {
                yield return CctvStatic(0.18f, hiss);
                nextBurst = Time.time + Random.Range(3f, 5f);
                continue;
            }
            yield return null;
        }
        yield return CctvStatic(0.35f, hiss);   // 보자마자 지직, 하고 없다
        ClearCctvGhost(ghost);
        if (hiss != null) Destroy(hiss.gameObject);
    }

    // ------------------------------------------------------------ 점장 문자 "계산대 뒤에 누구예요?"

    // 12-11 (사용자: "사장한테 '계산대 뒤에 누구예요?' 할 때, CCTV 에는 진짜 누가 있는 것처럼 보이도록"):
    // 3일차 점장 문자(Data/chores/messenger.json, cctv "behind")가 올 때 CCTV 속 내 바로 뒤(담배 진열장 쪽)에 사람이 서서
    // CCTV 카메라를 올려다본다. 검은 형체가 아니라 옷 색 그대로인 사람 (CCTV 에만 비친다, 눈앞에는 없다).
    //  - 모니터로 1.2초 넘게 본 뒤 눈을 떼면 소리 없이 없다 (다시 보면 빈 자리).
    //  - 눈을 떼지 않고 8초 넘게 보고 있으면 지직, 하고 없다. 아무도 안 보면 40초 뒤 그냥 없다.
    // 문자 답("화면이 튀었나 봐요")과 맞물린다. 놀람 칸(scareRunning)은 쓰지 않는다: 손님을 받는 동안 오래 떠 있어 순찰 글을 붙잡았다.
    public bool MessengerCctv(string kind)
    {
        if (kind != "behind" || cctvMonitor == null || clerk == null || storeRoot == null || outsideMode || patrolling) return false;
        if (BellGhostOn || CounterPieceRunning) return false;
        scareRuns.Add(StartCoroutine(MessengerBehind()));
        LastScareNote = "msg_cctv_behind";
        return true;
    }

    static readonly Vector3 MsgBehindOffset = new Vector3(-0.7f, 0f, -0.35f);   // 내 몸(clerk)에서 왼쪽 어깨 뒤로. 바로 뒤(+0.12, -0.62)는 CCTV(왼쪽 뒤 구석) 화면 오른쪽 끝에 반쯤 잘렸다 (12-11 봇 msg)

    IEnumerator MessengerBehind()
    {
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var at = clerk.position + MsgBehindOffset;
        var look = StoreLayout.CctvCamera - at;
        look.y = 0f;
        var ghost = CctvGhost(new Vector3(at.x, 0f, at.z), Quaternion.LookRotation(look).eulerAngles.y, true);
        float seen = 0f, away = 0f, end = Time.time + 40f;
        bool saw = false;
        while (Time.time < end && ghost != null && cam != null && !patrolling && !outsideMode)
        {
            var p = clerk.position + MsgBehindOffset;
            ghost.position = new Vector3(p.x, 0f, p.z);
            if (MonitorLooked(cam, mon))
            {
                seen += Time.deltaTime;
                away = 0f;
                if (seen > 1.2f) saw = true;
                if (seen > 8f)
                {
                    var hiss = ScareSound(mon, StaticClip(), 0.3f, 0.5f, 7f, true);
                    yield return CctvStatic(0.4f, hiss);
                    if (hiss != null) Destroy(hiss.gameObject);
                    break;
                }
            }
            else if (saw && (away += Time.deltaTime) > 0.25f) break;
            yield return null;
        }
        ClearCctvGhost(ghost);
    }

    // CCTV 화면을 sec 초 동안 지직거리게 (모래 화면)
    // CCTV 에만 비치는 검은 사람 (내 쪽 바닥에 그림자도, 충돌체도 없다). 띄워 둔 동안 BellGhostOn. real: 검게 칠하지 않은 사람
    Transform CctvGhost(Vector3 at, float yaw, bool real = false)
    {
        var ghost = Figure(storeRoot, at, yaw, FigureDark, OnlyCctvLayer, !real);
        foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
        scareProps.Add(ghost.gameObject);
        BellGhostOn = true;
        return ghost;
    }

    void ClearCctvGhost(Transform ghost)
    {
        if (ghost != null) Destroy(ghost.gameObject);
        BellGhostOn = false;
    }

    IEnumerator CctvStatic(float sec, AudioSource hiss)
    {
        if (cctvMonitor == null) yield break;
        if (hiss != null) hiss.volume = 0.75f;
        float end = Time.time + sec;
        while (Time.time < end)
        {
            CctvNoiseNow(0.8f);
            yield return null;
        }
        ShowCctvFeed();   // 세워 둔 사람(BellGhostOn)은 그대로: 여기서 꺼 버려 다른 CCTV 연출이 겹쳐 시작됐다 (12-12)
        if (hiss != null) hiss.volume = 0.3f;
    }

    // 이번 프레임의 모래 화면 (chance 만큼, 나머지는 원래 화면이 튄다). 지직거리는 동안 프레임마다 부른다
    void CctvNoiseNow(float chance)
    {
        if (cctvMonitor == null) return;
        if (cctvNoise == null) cctvNoise = NoiseTexture();
        var mat = cctvMonitor.material;
        mat.mainTexture = Random.value < chance || cctvCamera == null ? cctvNoise : (Texture)cctvCamera.targetTexture;
        mat.mainTextureOffset = new Vector2(Random.value, Random.value);
        cctvNoiseFrame = Time.frameCount;
    }

    // 원래 화면 = CCTV 카메라가 그리는 텍스처. 예전에는 지직거리기 직전 화면을 기억해 두었다가 되돌렸는데, 둘이 겹치면
    // 먼저 끝난 쪽이 기억을 지우고 다음 지직거림이 모래 화면을 '원래 화면'으로 기억해 그대로 굳었다 (12-12 사용자: "CCTV 가 저 상태로 쭉 간다")
    void ShowCctvFeed()
    {
        if (cctvMonitor == null || cctvCamera == null) return;
        var mat = cctvMonitor.material;
        mat.mainTexture = cctvCamera.targetTexture;
        mat.mainTextureOffset = Vector2.zero;
        cctvNoiseFrame = -100;
    }

    // Update 에서: 모래 화면을 칠하던 코루틴이 멈췄는데(하루 끝의 StopAllCoroutines 등) 화면이 남아 있으면 되돌린다
    void GuardCctvFeed()
    {
        if (cctvNoiseFrame >= 0 && Time.frameCount - cctvNoiseFrame > 2) ShowCctvFeed();
    }

    void RestoreCctvFeed()
    {
        BellGhostOn = false;
        ShowCctvFeed();
    }

    static Texture2D NoiseTexture()
    {
        var t = new Texture2D(128, 96, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var px = new Color32[128 * 96];
        for (int i = 0; i < px.Length; i++)
        {
            byte v = (byte)Random.Range(10, 230);
            if ((i / 128) % 7 == 0) v = (byte)Mathf.Min(255, v + 40);   // 가로줄
            px[i] = new Color32(v, v, v, 255);
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

}
