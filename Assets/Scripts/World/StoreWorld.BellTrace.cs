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
    Texture cctvFeed;            // 지직거리는 동안 바꿔 둔 원래 CCTV 화면 (EndScares 가 되돌린다)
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

    // CCTV 화면을 sec 초 동안 지직거리게 (모래 화면)
    // CCTV 에만 비치는 검은 사람 (내 쪽 바닥에 그림자도, 충돌체도 없다). 띄워 둔 동안 BellGhostOn
    Transform CctvGhost(Vector3 at, float yaw)
    {
        var ghost = Figure(storeRoot, at, yaw, FigureDark, OnlyCctvLayer);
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
        if (cctvNoise == null) cctvNoise = NoiseTexture();
        var mat = cctvMonitor.material;
        if (cctvFeed == null) cctvFeed = mat.mainTexture;
        if (hiss != null) hiss.volume = 0.75f;
        float end = Time.time + sec;
        while (Time.time < end)
        {
            mat.mainTexture = Random.value < 0.8f ? (Texture)cctvNoise : cctvFeed;
            mat.mainTextureOffset = new Vector2(Random.value, Random.value);
            yield return null;
        }
        RestoreCctvFeed();
        if (hiss != null) hiss.volume = 0.3f;
    }

    void RestoreCctvFeed()
    {
        BellGhostOn = false;
        if (cctvFeed == null || cctvMonitor == null) return;
        var mat = cctvMonitor.material;
        mat.mainTexture = cctvFeed;
        mat.mainTextureOffset = Vector2.zero;
        cctvFeed = null;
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
