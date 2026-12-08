using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 공포 연출의 3D 쪽 (GameController.SetPiece.cs, RunRules.SetPiece*). 12-07
// 놀람(StoreWorld.Scares.cs)처럼 판정 영역도 충돌체도 없고, 보고 나면 남는 것이 없다 (EndScares 가 치운다).
// 사람 모습은 '불이 깜빡이는 한순간'만 쓴다 (Scares.cs 머리말): 가만히 선 사람인 이상현상과 헷갈리지 않게.
//  counter_me        CounterBeeps: 계산대 포스기에서 바코드 찍는 소리. CounterMe: 계산대를 보면 형광등이 떨리다 꺼지고,
//                    켜지는 한순간마다 계산대 안 내 자리에 초록 조끼를 입은 내가(CCTV 속 나와 같은 clerk 모델) 서서 나를 본다.
//                    단계 3(approach, PLAN_STEAM 2-2): 켜질 때마다 내가 다가온다 — 계산대 안 → 계산대 앞 → 내 눈앞 1m, 그리고 켜지면 없다.
//                    (CCTV 에만 비치게 하지 않았다: 이상현상 'CCTV에만 보이는 사람'과 헷갈린다)
//  ice_knock         IceKnock: 냉동고 안 낮은 곳에서 먹먹하게 똑똑똑, 얼음 봉지가 바스락. IceKnockAgain: 뚜껑을 안에서 쿵
//  parcel_me         ParcelKnock: 쌓인 택배 맨 위 상자 안에서 똑똑똑 (상자가 들썩인다). scratch 면 들고 있는 상자 안에서 손톱으로 긁는다
//  out_store_me      StoreMe: 바깥에서 매장을 보면 매장 불만 꺼지고(StoreLightsFromOutside), 깜빡이며 돌아오는 한순간마다
//                    유리 바로 안쪽에 내가 서 있다. 한 번 깜빡일 때마다 유리에 더 가깝다.
//                    단계 2(follow): 깜빡일 때마다 내 바로 앞 유리 쪽으로 따라오다 유리에 붙어 서고, 불이 돌아오면 없다. 그리고 내 등 뒤에서 숨소리
//  out_glass_writing GlassWriting: 매장 앞이 안 보일 때 유리를 손가락으로 문지르는 소리(유리 너머라 먹먹하다)와 함께
//                    출입문 왼쪽 유리 안쪽에 김 서린 글씨가 붙는다 (Resources/Anomaly/glass_writing_*, Tools/story/glass_writing.py).
//                    밖에서 읽히게 썼다. 보고 있으면 그 아래에 한 글자씩 한 줄이 더 써지고(GlassWritingLive), 다 쓰면 유리 안쪽에서
//                    단계 1 은 똑 한 번, 단계 2 는 손바닥으로 쾅 쾅. 그리고 몇 초 뒤 김이 걷히며 사라진다
//  photo_me          PhoneBuzz: 주머니 속 휴대폰이 떤다. PhotoBehindMe: 지금 내 뒤 3~4m, 눈높이보다 조금 위에서 나를 찍은 사진을
//                    임시 카메라로 실제로 찍는다 (내 자리에 CCTV 속 나와 같은 모델을 잠깐 세운다). someone 이면 내 바로 뒤에 새카만 사람이
//                    렌즈를 보고 서 있다. 찍는 동안만 세웠다 같은 프레임에 치운다 (내 시점에는 그려지지 않는다).
//                    사진 카메라는 내 눈과 같은 것만 찍는다: CCTV 에만 비치는 것(CCTV 속 나·'CCTV 속 사람' 이상현상)은 안 찍힌다
public partial class StoreWorld
{
    string setPieceNote;     // GameController 에 넘길 글 (드러난 뒤에)
    static AudioClip glassSqueak, nailScratch, parcelKnock;
    GameObject glassWriting;
    Material glassWritingMat;
    bool glassWritingFading;
    int glassWritingLevel = 1;
    // 출입문 왼쪽 틀(x -0.75)과 창살(x -4.75) 사이 유리 안쪽. 가슴 높이: 손전등을 들고 마주 서면 정면 유리(매끈함 0.95)에
    // 눈높이(1.62m)로 하얀 점이 맺혀 번지는데, 그 점이 윗줄을 덮지 않게 눈보다 아래에 쓴다
    static readonly Vector3 GlassWritingAt = new Vector3(-2.05f, 1.22f, StoreLayout.FrontZ + 0.024f);
    static readonly Vector2 GlassWritingSize = new Vector2(1.3f, 0.65f);

    public string TakeSetPieceNote() { var n = setPieceNote; setPieceNote = null; return n; }

    public static string GlassWritingText(int level) { return level >= 2 ? Lang.T("왜 나갔어") : Lang.T("들어오지 마"); }
    // 보는 앞에서 그 아래에 써지는 줄 (그림은 글자 수만큼 한 장씩: glass_writing_{단계-1}_{글자 수}. 영어는 번역 글자 수만큼 _en, 띄어쓰기도 한 장)
    public static string GlassWritingLive(int level) { return level >= 2 ? Lang.T("들어와") : Lang.T("아직"); }
    public static string GlassWritingArt(int level, int letters) { return "Anomaly/glass_writing_" + (level >= 2 ? 1 : 0) + "_" + letters; }

    // 계산대 안 내 자리 (순찰을 떠난 자리. CCTV 속 나는 순찰 중엔 나를 따라 걸으니 그 자리를 쓰지 않는다)
    Vector3 CounterMeSpot { get { return counterPos.z < 0.5f && counterPos != Vector3.zero ? new Vector3(counterPos.x, 0f, counterPos.z) : new Vector3(0.45f, 0f, -1.0f); } }

    public bool AwayFromCounter(float minDist)
    {
        var cam = Camera.main;
        return cam != null && Flat(cam.transform.position, CounterMeSpot) > minDist;
    }

    public bool CounterInSight(float maxDist)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var head = CounterMeSpot + Vector3.up * 1.45f;
        return Flat(cam.transform.position, head) < maxDist && ScareSeen(head);
    }

    // ------------------------------------------------------------ counter_me

    public void CounterBeeps() { Run(CounterBeepsRun()); }

    IEnumerator CounterBeepsRun()
    {
        if (scanBeep == null) scanBeep = Sound("beep") ?? Tone("scan_beep", new[] { 2350f }, 0.075f, true);
        var reg = Find("Register", new Vector3(0.5f, 1.0f, -0.25f));
        int n = Day >= 5 ? 3 : 2;
        for (int i = 0; i < n; i++)
        {
            var s = ScareSound(reg, scanBeep, 0.85f, 2.5f, 30f);
            s.pitch = 1f;
            yield return new WaitForSeconds(i == 0 ? Random.Range(1.1f, 1.5f) : Random.Range(0.6f, 0.9f));
        }
        LastScareNote = "counter_beeps x" + n;
    }

    // 지금 계산대가 보이면 깜빡임을 시작한다 (아니면 false: 다음 프레임에 다시). approach: 단계 3, 깜빡일 때마다 다가온다
    public bool CounterMe(bool approach)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || outsideMode || InWalkIn) return false;
        if (darkScare != 0 || flicker || blackout) return false;
        var spot = CounterMeSpot;
        float d = Flat(cam.transform.position, spot);
        if (d < 2.6f || d > 13f || !ScareSeen(spot + Vector3.up * 1.45f)) return false;
        Run(approach ? CounterMeNearRun(spot) : CounterMeRun(spot));
        LastScareNote = (approach ? "counter_me_near" : "counter_me") + " d=" + d.ToString("F1");
        return true;
    }

    // 단계 3: 켜질 때마다 더 가까이 (계산대 안 → 계산대 앞 → 내 눈앞). 서 있을 수 없는 자리(진열대·계산대 속)는 건너뛴다
    IEnumerator CounterMeNearRun(Vector3 spot)
    {
        darkScare = 1;
        if (ballastBuzz == null) ballastBuzz = BallastBuzzClip();
        if (tubeTink == null) tubeTink = TubeTinkClip();
        var cam = Camera.main;
        var eye = cam != null ? cam.transform.position : spot + Vector3.forward * 4f;
        var above = new Vector3(spot.x, StoreLayout.Height - 0.1f, spot.z + 1.2f);
        var me = MeFigure(spot, eye);
        var buzz = ScareSound(above, ballastBuzz, 0.7f, 2.5f, 22f, true);
        float end = Time.time + 0.7f;
        while (Time.time < end)
        {
            bool off = Random.value < 0.6f;
            SetLights(off ? Random.Range(0.02f, 0.12f) : Random.Range(0.55f, 1f));
            if (buzz != null) buzz.volume = off ? 0.25f : 0.75f;
            yield return new WaitForSeconds(off ? Random.Range(0.04f, 0.1f) : Random.Range(0.03f, 0.08f));
        }
        SetLights(0f);
        if (buzz != null) Destroy(buzz.gameObject);
        yield return new WaitForSeconds(0.55f);
        // 켜질 때의 자리: 계산대 안, 계산대 앞(계산대에서 1.3~2.4m), 내 눈앞 1m
        var flat = eye - spot; flat.y = 0f;
        float len = flat.magnitude;
        var dir = len > 0.01f ? flat / len : Vector3.forward;
        var spots = new System.Collections.Generic.List<Vector3> { spot };
        foreach (float a in new[] { 1.6f, 1.3f, 2.0f, 2.4f })
            if (a < len - 2f && StandClear(spot + dir * a)) { spots.Add(spot + dir * a); break; }
        foreach (float b in new[] { 1.0f, 1.25f, 1.5f })
        {
            var p = spot + dir * Mathf.Max(0f, len - b);
            if (len - b > 1.2f && StandClear(p)) { spots.Add(p); break; }
        }
        for (int i = 0; i < spots.Count; i++)
        {
            bool last = i == spots.Count - 1;
            if (me != null) { me.position = spots[i]; FaceMe(me, cam != null ? cam.transform.position : eye); me.gameObject.SetActive(true); }
            SetLights(1f);
            ScareSound(above, tubeTink, 0.5f, 2f, 18f).pitch = 1f + i * 0.06f;
            yield return new WaitForSeconds(last ? 0.42f : 0.13f);
            if (me != null) me.gameObject.SetActive(false);
            SetLights(0f);
            yield return new WaitForSeconds(last ? 0.7f : 0.34f);
        }
        if (me != null) Destroy(me.gameObject);
        SetLights(1f);
        ScareSound(above, tubeTink, 0.4f, 2f, 18f).pitch = 1.12f;
        darkScare = 0;
        setPieceNote = spots.Count >= 3
            ? Lang.T("…불이 켜질 때마다 초록 조끼를 입은 내가 가까이 있었다. 계산대 안에서, 계산대 앞에서, 그리고 바로 눈앞에서. 불이 다시 켜지자 아무도 없다.")
            : Lang.T("…불이 켜질 때마다 초록 조끼를 입은 내가 더 가까이 서 있었다. 불이 다시 켜지자 아무도 없다.");
    }

    // 사람 하나가 설 수 있는 자리인가 (진열대·계산대·벽에 걸리지 않는다. 나는 빼고)
    bool StandClear(Vector3 floor)
    {
        foreach (var c in Physics.OverlapCapsule(floor + Vector3.up * 0.35f, floor + Vector3.up * 1.6f, 0.24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c != walker) return false;
        return floor.x > -StoreLayout.HalfWidth + 0.3f && floor.x < StoreLayout.HalfWidth - 0.3f && floor.z > StoreLayout.BackZ + 0.3f && floor.z < StoreLayout.FrontZ - 0.3f;
    }

    IEnumerator CounterMeRun(Vector3 spot)
    {
        darkScare = 1;
        if (ballastBuzz == null) ballastBuzz = BallastBuzzClip();
        if (tubeTink == null) tubeTink = TubeTinkClip();
        var cam = Camera.main;
        var above = new Vector3(spot.x, StoreLayout.Height - 0.1f, spot.z + 1.2f);
        var me = MeFigure(spot, cam != null ? cam.transform.position : spot + Vector3.forward);
        var buzz = ScareSound(above, ballastBuzz, 0.7f, 2.5f, 22f, true);
        // 떨리다 꺼진다
        float end = Time.time + 0.7f;
        while (Time.time < end)
        {
            bool off = Random.value < 0.6f;
            SetLights(off ? Random.Range(0.02f, 0.12f) : Random.Range(0.55f, 1f));
            if (buzz != null) buzz.volume = off ? 0.25f : 0.75f;
            yield return new WaitForSeconds(off ? Random.Range(0.04f, 0.1f) : Random.Range(0.03f, 0.08f));
        }
        SetLights(0f);
        if (buzz != null) Destroy(buzz.gameObject);
        yield return new WaitForSeconds(0.55f);
        // 켜졌다(내가 서 있다) 꺼졌다 켜졌다(서 있다) 꺼졌다 … 켜진다(없다)
        float[] steps = { 0.13f, 0.32f, 0.1f, 0.55f };
        for (int i = 0; i < steps.Length; i++)
        {
            bool on = i % 2 == 0;
            SetLights(on ? 1f : 0f);
            if (on) ScareSound(above, tubeTink, 0.5f, 2f, 18f).pitch = 1f + i * 0.05f;
            if (me != null)
            {
                if (on && cam != null) FaceMe(me, cam.transform.position);
                me.gameObject.SetActive(on);
            }
            yield return new WaitForSeconds(steps[i]);
        }
        if (me != null) Destroy(me.gameObject);
        SetLights(1f);
        ScareSound(above, tubeTink, 0.4f, 2f, 18f).pitch = 1.12f;
        darkScare = 0;
        setPieceNote = Lang.T("…불이 깜빡이는 사이, 계산대 안 내 자리에 초록 조끼를 입은 사람이 서서 이쪽을 보고 있었다. 명찰까지 똑같았다. …나였다.");
    }

    // 초록 조끼를 입은 나 (CCTV 속 나와 같은 모델). 꺼 둔 채 돌려준다. 조준·신고에 걸리지 않게 ScareLayer.
    Transform MeFigure(Vector3 pos, Vector3 look)
    {
        var holder = new GameObject("Scare_Me").transform;
        holder.SetParent(storeRoot, true);
        scareProps.Add(holder.gameObject);
        holder.position = pos;
        var prefab = CharacterPrefab("clerk") ?? CharacterModels.Template("clerk", customerMaterial);
        if (prefab != null)
        {
            var m = SpawnModel(prefab, holder);
            var walk = m.GetComponentInChildren<ProceduralWalk>();
            if (walk != null) walk.enabled = false;
        }
        else Figure(holder, pos, 0f, new Color(0.16f, 0.5f, 0.32f), ScareLayer);
        foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
        {
            r.gameObject.layer = ScareLayer;
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        foreach (var c in holder.GetComponentsInChildren<Collider>(true)) Destroy(c);
        FaceMe(holder, look);
        holder.gameObject.SetActive(false);
        return holder;
    }

    // 몸을 그쪽으로 돌리고 고개를 들어 눈을 맞춘다
    static void FaceMe(Transform who, Vector3 look)
    {
        var flat = look - who.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f) who.rotation = Quaternion.LookRotation(flat);
        var walk = who.GetComponentInChildren<ProceduralWalk>(true);
        if (walk == null) return;
        walk.speed = 0f;
        walk.breath = 0f;
        walk.lookAt = look;
        for (int i = 0; i < 12; i++) walk.Step(0.1f, i * 0.1f);   // 고개가 다 돌아가게 몇 번 진행한다
    }

    // ------------------------------------------------------------ ice_knock

    public void IceKnock() { Run(IceKnockRun()); }

    IEnumerator IceKnockRun()
    {
        if (doorKnock1 == null) doorKnock1 = Thud("door_knock1", 1, 0.3f, 135f, 0.5f, 0.85f);
        var at = StoreLayout.Freezer + new Vector3(0.15f, 0.35f, 0f);   // 얼음 봉지 밑, 바닥 가까이
        int n = Day >= 5 ? 4 : 3;
        for (int i = 0; i < n; i++)
        {
            var s = ScareSound(at, doorKnock1, 1f, 1.5f, 14f);
            s.pitch = Random.Range(0.62f, 0.7f);
            Dull(s, 650f);
            if (i == 1) Dull(ScareSound(at + Vector3.up * 0.25f, Rustle(0), 0.5f, 1.2f, 10f), 2200f);   // 얼음 봉지가 밀린다
            yield return new WaitForSeconds(i == n - 2 ? Random.Range(0.85f, 1.1f) : Random.Range(0.42f, 0.55f));
        }
        LastScareNote = "ice_knock x" + n;
    }

    public bool IceKnockAgain()
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var at = StoreLayout.Freezer + new Vector3(0f, 0.85f, 0f);
        float d = Flat(cam.transform.position, at);
        if (d < 1.6f || d > 11f) return false;
        if (lidThump == null) lidThump = Thud("lid_thump", 1, 0.3f, 95f, 0.45f, 0.55f);
        ScareSound(at, lidThump, 1f, 2f, 18f).pitch = 0.85f;
        ScareSound(at, FreezerSlideClip(), 0.5f, 1.8f, 14f).pitch = 1.3f;
        LastScareNote = "ice_knock_again d=" + d.ToString("F1");
        return true;
    }

    static AudioSource Dull(AudioSource s, float cutoff)
    {
        if (s == null) return s;
        var lp = s.gameObject.AddComponent<AudioLowPassFilter>();
        lp.cutoffFrequency = cutoff;
        return s;
    }

    // ------------------------------------------------------------ parcel_me

    public void ParcelKnock(bool scratch) { Run(ParcelKnockRun(scratch)); }

    IEnumerator ParcelKnockRun(bool scratch)
    {
        var cam = Camera.main;
        if (scratch)
        {
            // 들고 있는 상자 안에서
            if (nailScratch == null) nailScratch = NailScratchClip();
            var hands = cam != null ? cam.transform.position + cam.transform.forward * 0.45f - Vector3.up * 0.4f : ParcelShelfAt + Vector3.up * 0.6f;
            var s = ScareSound(hands, nailScratch, 0.9f, 0.6f, 8f);
            s.pitch = Random.Range(0.92f, 1.05f);
            LastScareNote = "parcel_scratch";
            yield break;
        }
        if (parcelKnock == null) parcelKnock = Thud("parcel_knock", 1, 0.3f, 230f, 0.75f, 0.8f);
        Transform top = null;
        float topY = -1f;
        if (parcelRoot != null)
            foreach (Transform t in parcelRoot)
            {
                var r = t.GetComponentInChildren<Renderer>();
                if (r != null && r.bounds.max.y > topY) { topY = r.bounds.max.y; top = t; }
            }
        var at = top != null ? top.position + Vector3.up * 0.1f : ParcelAt + Vector3.up * 0.7f;
        for (int i = 0; i < 3; i++)
        {
            ScareSound(at, parcelKnock, 0.95f, 1.5f, 14f).pitch = Random.Range(0.95f, 1.08f);
            if (top != null) StartCoroutine(Jolt(top, 0.16f, 2.2f));
            yield return new WaitForSeconds(i == 1 ? 0.62f : 0.4f);
        }
        LastScareNote = "parcel_knock top=" + (top != null ? top.name : "none");
    }

    // 안에서 친 것처럼 잠깐 들썩인다
    IEnumerator Jolt(Transform t, float sec, float deg)
    {
        if (t == null) yield break;
        var rot = t.localRotation;
        var pos = t.localPosition;
        float e = 0f;
        while (e < sec && t != null)
        {
            e += Time.deltaTime;
            float k = 1f - e / sec;
            t.localRotation = rot * Quaternion.Euler(Random.Range(-deg, deg) * k, 0f, Random.Range(-deg, deg) * k);
            t.localPosition = pos + Vector3.up * 0.008f * k;
            yield return null;
        }
        if (t != null) { t.localRotation = rot; t.localPosition = pos; }
    }

    // ------------------------------------------------------------ out_store_me

    // follow: 단계 2, 깜빡일 때마다 내 앞으로 따라와 유리에 붙는다
    public bool StoreMe(bool follow)
    {
        var cam = Camera.main;
        if (cam == null || !outsideMode || darkScare != 0 || blackout) return false;
        var eye = cam.transform.position;
        var inside = new Vector3(Mathf.Clamp(eye.x, -4.4f, 4.4f), 1.5f, StoreLayout.FrontZ - 1.5f);
        var v = cam.WorldToViewportPoint(inside);
        float d = Vector3.Distance(eye, inside);
        if (eye.z < StoreLayout.FrontZ + 0.6f || d < 3.2f || d > 20f || v.z < 0.5f || v.x < 0.15f || v.x > 0.85f || v.y < 0.05f || v.y > 0.95f) return false;
        Run(StoreMeRun(eye, follow));
        LastScareNote = (follow ? "out_store_me_follow" : "out_store_me") + " d=" + d.ToString("F1");
        return true;
    }

    IEnumerator StoreMeRun(Vector3 eye, bool follow)
    {
        darkScare = 2;
        if (breakerClunk == null) breakerClunk = Thud("breaker_clunk", 1, 0.3f, 62f, 1.8f, 1f);
        if (tubeTink == null) tubeTink = TubeTinkClip();
        var center = new Vector3(0f, 2.2f, StoreLayout.FrontZ - 3f);
        ScareSound(center, breakerClunk, 1f, 4f, 45f);
        StoreLightsFromOutside(0f);
        // 눈앞 유리 안쪽 (창살·출입문 틀에 걸리지 않게)
        float x = Mathf.Clamp(eye.x + Random.Range(-0.5f, 0.5f), -4.3f, 4.3f);
        foreach (float m in new[] { -4.75f, -0.75f, 0.75f, 2.6f, 4.4f }) if (Mathf.Abs(x - m) < 0.35f) x = m + (x < m ? -0.35f : 0.35f);
        var me = MeFigure(new Vector3(x, 0f, StoreLayout.FrontZ - 1.7f), eye);
        yield return new WaitForSeconds(Random.Range(3.0f, 3.8f));
        // 켜질 때마다 유리에 더 가깝다: 1.7m 안쪽 → 0.45m 안쪽 → 없다
        // 단계 2: 1.7m → 0.9m → 유리에 붙어(0.14m) 조금 더 길게, 켜질 때마다 내 앞으로 옮겨 온다
        float[] steps = follow ? new[] { 0.12f, 0.34f, 0.12f, 0.34f, 0.32f, 0.7f } : new[] { 0.12f, 0.34f, 0.15f, 0.5f };
        float[] back = follow ? new[] { 1.7f, 0f, 0.9f, 0f, 0.14f, 0f } : new[] { 1.7f, 0f, 0.45f, 0f };
        for (int i = 0; i < steps.Length; i++)
        {
            bool on = i % 2 == 0;
            StoreLightsFromOutside(on ? 1f : 0f);
            if (on) ScareSound(center, tubeTink, 0.45f, 3f, 30f).pitch = 1f + i * 0.04f;
            if (me != null)
            {
                if (on)
                {
                    if (follow && Camera.main != null) x = GlassX(Camera.main.transform.position.x);
                    me.position = new Vector3(x, 0f, StoreLayout.FrontZ - back[i]);
                    var cam = Camera.main;
                    FaceMe(me, cam != null ? cam.transform.position : eye);
                }
                me.gameObject.SetActive(on);
            }
            yield return new WaitForSeconds(steps[i]);
        }
        if (me != null) Destroy(me.gameObject);
        StoreLightsFromOutside(1f);
        ScareSound(center, tubeTink, 0.4f, 3f, 30f).pitch = 1.1f;
        darkScare = 0;
        if (!follow)
        {
            setPieceNote = Lang.T("…매장 불이 다 꺼졌다가 깜빡이며 돌아오는 사이, 유리 바로 안쪽에 초록 조끼를 입은 사람이 서 있었다. 깜빡일 때마다 유리에 더 가까이. 내 얼굴이었다.");
            yield break;
        }
        // 매장 안은 비었다. 그리고 내 등 뒤에서 숨을 한 번 들이쉬고 내쉰다
        yield return new WaitForSeconds(0.9f);
        var cam2 = Camera.main;
        if (cam2 != null)
        {
            var s = ScareSound(cam2.transform.position - cam2.transform.forward * 0.45f + Vector3.up * 0.05f, BreathClip(), 0.7f, 0.35f, 5f);
            s.spatialBlend = 0.85f;
        }
        setPieceNote = Lang.T("…불이 깜빡일 때마다 유리 안쪽의 내가 내 앞으로 따라왔다. 마지막엔 유리에 얼굴을 붙이고. 불이 켜지자 매장 안은 비었고, 내 등 뒤에서 숨소리가 났다.");
    }

    // 유리 안쪽에 설 x (창살·출입문 틀에 걸리지 않게)
    static float GlassX(float wantX)
    {
        float x = Mathf.Clamp(wantX, -4.3f, 4.3f);
        foreach (float m in new[] { -4.75f, -0.75f, 0.75f, 2.6f, 4.4f }) if (Mathf.Abs(x - m) < 0.35f) x = m + (x < m ? -0.35f : 0.35f);
        return x;
    }

    // ------------------------------------------------------------ out_glass_writing

    // 매장 앞 유리가 안 보이는 곳에 있는가 (골목·뒷마당). 유리 바로 바깥 점들이 가리지 않고 보이면 보이는 것이다.
    public bool FrontHidden()
    {
        var cam = Camera.main;
        if (cam == null || !outsideMode) return false;
        var eye = cam.transform.position;
        if (Flat(eye, new Vector3(0f, 0f, StoreLayout.FrontZ)) < 9f) return false;
        foreach (float x in MyPosterXs)
            if (ScareSeenFrom(eye, new Vector3(x, 1.45f, StoreLayout.FrontZ + 0.35f))) return false;
        return true;
    }

    // ScareSeen 은 화면 밖이면 false 라서, 방향과 상관없이 가리는 것만 본다
    bool ScareSeenFrom(Vector3 from, Vector3 p)
    {
        var dir = p - from;
        float len = dir.magnitude;
        if (len < 0.01f) return true;
        foreach (var h in Physics.RaycastAll(from, dir / len, Mathf.Max(0f, len - 0.2f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.collider != walker) return false;
        return true;
    }

    public void GlassWriting(int level)
    {
        if (storeRoot == null) return;
        if (glassWriting != null) Destroy(glassWriting);
        glassWritingLevel = level;
        var tex = Resources.Load<Texture2D>(Lang.Res(GlassWritingArt(level, 0)));   // 영어면 _en (PLAN_RELEASE 4-4)
        if (tex != null)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            glassWritingMat = ArtGlow(tex, new Color(0.88f, 0.9f, 0.92f, 1f));
            // 밖에서 읽히게: 앞면이 바깥(+z)을 본다 (Quad 는 -z 가 앞면). Sprites/Default 는 양면이라 안에서는 거꾸로 보인다
            var holder = new GameObject("Scare_GlassWriting").transform;
            holder.SetParent(storeRoot, true);
            glassWriting = holder.gameObject;
            scareProps.Add(glassWriting);
            Card(holder, GlassWritingAt, Quaternion.Euler(0f, 180f, 0f), GlassWritingSize, glassWritingMat).layer = ScareLayer;
        }
        glassWritingFading = false;
        Run(GlassSqueakRun());
    }

    IEnumerator GlassSqueakRun()
    {
        if (glassSqueak == null) glassSqueak = GlassSqueakClip();
        // 한 글자씩 쓰는 것처럼: 끼익, 짧게, 끼이익 … (유리 너머라 먹먹하다)
        for (int i = 0; i < 6; i++)
        {
            var at = GlassWritingAt + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.12f, 0.12f), -0.05f);
            var s = Dull(ScareSound(at, glassSqueak, 1f, 4f, 45f), 2800f);
            s.pitch = Random.Range(0.85f, 1.2f);
            yield return new WaitForSeconds(Random.Range(0.35f, 0.75f));
        }
    }

    // 김 서린 글씨를 봤는가 (처음 본 때부터 몇 초 뒤 김이 걷히며 사라진다)
    public bool GlassWritingSeen()
    {
        var cam = Camera.main;
        if (glassWriting == null || cam == null || !outsideMode) return false;
        var eye = cam.transform.position;
        var front = new Vector3(GlassWritingAt.x, GlassWritingAt.y, StoreLayout.FrontZ + 0.35f);
        if (eye.z < StoreLayout.FrontZ + 0.3f || Flat(eye, front) > 14f || !ScareSeen(front)) return false;
        if (!glassWritingFading) { glassWritingFading = true; Run(GlassWritingLiveRun()); }
        return true;
    }

    // 김 서린 글씨가 앞에서 보이는가 (거리 maxDist 안, 가리지 않고 화면 안)
    bool GlassWritingInView(float maxDist)
    {
        var cam = Camera.main;
        if (glassWriting == null || cam == null || !outsideMode) return false;
        var front = new Vector3(GlassWritingAt.x, GlassWritingAt.y, StoreLayout.FrontZ + 0.35f);
        return cam.transform.position.z > StoreLayout.FrontZ + 0.3f && Flat(cam.transform.position, front) < maxDist && ScareSeen(front);
    }

    // 보고 있으면 그 아래에 한 글자씩 써진다 (멀리서 처음 봤으면 10m 안으로 오거나 4초가 지나도 보고 있을 때).
    // 다 쓰면 유리 안쪽에서 두드린다. 20초 안에 다시 보지 않으면 쓰지 않고 걷힌다
    IEnumerator GlassWritingLiveRun()
    {
        float seenAt = Time.time;
        while (glassWriting != null && Time.time - seenAt < 20f && !(GlassWritingInView(10f) || (Time.time - seenAt > 4f && GlassWritingInView(14f))))
            yield return null;
        if (glassWriting != null && Time.time - seenAt < 20f)
        {
            yield return new WaitForSeconds(1.1f);
            if (glassSqueak == null) glassSqueak = GlassSqueakClip();
            string live = GlassWritingLive(glassWritingLevel);
            for (int k = 1; k <= live.Length && glassWriting != null; k++)
            {
                // 한 글자: 끼익 끼익 (유리 너머라 먹먹하다) 하는 동안 그 글자가 닦인다
                var at = GlassWritingAt + new Vector3(Random.Range(-0.25f, 0.25f), -0.12f, -0.05f);
                Dull(ScareSound(at, glassSqueak, 1f, 4f, 45f), 3400f).pitch = Random.Range(0.9f, 1.15f);
                yield return new WaitForSeconds(0.28f);
                var tex = Resources.Load<Texture2D>(Lang.Res(GlassWritingArt(glassWritingLevel, k)));
                if (tex != null && glassWritingMat != null) { tex.wrapMode = TextureWrapMode.Clamp; glassWritingMat.mainTexture = tex; }
                yield return new WaitForSeconds(Random.Range(0.5f, 0.7f));
            }
            yield return new WaitForSeconds(0.9f);
            if (glassWriting != null)
            {
                // 다 쓰고 나서 유리 안쪽에서: 단계 1 은 똑 한 번, 단계 2 는 손바닥으로 쾅, 쾅 (눈높이, 글씨 바로 옆)
                var hit = GlassWritingAt + new Vector3(0.75f, 0.12f, -0.05f);
                if (glassWritingLevel >= 2)
                {
                    if (glassSlam == null) glassSlam = GlassSlamClip();
                    Dull(ScareSound(hit, glassSlam, 1f, 4f, 45f), 4200f);
                    yield return new WaitForSeconds(0.38f);
                    Dull(ScareSound(hit + new Vector3(-0.3f, -0.05f, 0f), glassSlam, 1f, 4f, 45f), 4200f).pitch = 0.94f;
                    setPieceNote = Lang.F("…보는 앞에서, 그 아래에 한 글자씩 써졌다. '{0}'. 그리고 유리 안쪽에서 손바닥으로 쾅, 쾅. 매장 안에는 아무도 없다.", live);
                }
                else
                {
                    if (glassKnock == null) glassKnock = GlassKnockClip();
                    Dull(ScareSound(hit, glassKnock, 1f, 3f, 35f), 3600f);
                    setPieceNote = Lang.F("…보는 앞에서, 그 아래에 한 글자씩 글씨가 늘었다. '{0}'. 그리고 유리 안쪽에서 똑, 한 번.", live);
                }
                LastScareNote = "out_glass_writing_live L" + glassWritingLevel;
            }
        }
        yield return GlassWritingFade();
    }

    IEnumerator GlassWritingFade()
    {
        yield return new WaitForSeconds(6f);
        var m = glassWritingMat;
        float t = 0f;
        var c = m != null ? m.color : Color.white;
        while (t < 9f && m != null)
        {
            t += Time.deltaTime;
            m.color = new Color(c.r, c.g, c.b, c.a * (1f - t / 9f));
            yield return null;
        }
        if (glassWriting != null) Destroy(glassWriting);
    }

    // ------------------------------------------------------------ photo_me

    static AudioClip phoneBuzz;
    const int SnapW = 300, SnapH = 400;

    public void PhoneBuzz()
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (phoneBuzz == null) phoneBuzz = PhoneBuzzClip();
        var s = ScareSound(cam.transform.position - Vector3.up * 0.75f + cam.transform.right * 0.15f, phoneBuzz, 0.75f, 0.4f, 4f);
        s.spatialBlend = 0.5f;
        s.pitch = 1f;
        LastScareNote = "photo_buzz";
    }

    // 지금 내 뒤에서 나를 찍은 세로 사진. 찍을 자리가 없으면(워크인, 벽에 붙어 있다 …) null. 카메라를 돌리므로 Update 에서 부른다.
    public Texture2D PhotoBehindMe(bool someone)
    {
        var main = Camera.main;
        if (main == null || storeRoot == null || InWalkIn || outsideMode) return null;
        var eye = main.transform.position;
        var fwd = main.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        var right = Vector3.Cross(Vector3.up, fwd);
        var feet = new Vector3(eye.x, 0f, eye.z);
        var head = feet + Vector3.up * 1.5f;
        // 찍는 자리: 뒤로, 눈높이보다 조금 위 (진열대·벽에 가리지 않는 곳)
        Vector3 shot = Vector3.zero;
        bool found = false;
        foreach (float dist in new[] { 3.6f, 2.9f, 4.4f, 2.2f })
        {
            foreach (float side in new[] { 0.4f, -0.4f, 0.9f, -0.9f, 0f })
            {
                var p = feet - fwd * dist + right * side + Vector3.up * 1.8f;
                if (Mathf.Abs(p.x) > StoreLayout.HalfWidth - 0.3f || p.z > StoreLayout.FrontZ - 0.3f || p.z < StoreLayout.BackZ + 0.3f) continue;
                if (!ScareSeenFrom(p, head) || !ScareSeenFrom(p, feet + Vector3.up * 0.9f)) continue;
                shot = p;
                found = true;
                break;
            }
            if (found) break;
        }
        if (!found) return null;

        // 내 자리에 나 (일하는 쪽을 본다), 그리고 바로 뒤에 새카만 사람 (렌즈를 본다)
        var temp = new System.Collections.Generic.List<GameObject>();
        var me = MeFigure(feet, feet + fwd * 3f + Vector3.up * 1.3f);
        scareProps.Remove(me.gameObject);
        temp.Add(me.gameObject);
        me.gameObject.SetActive(true);
        if (someone)
        {
            var side = Vector3.Dot(shot - feet, right) > 0f ? -1f : 1f;   // 찍는 쪽 반대편 어깨 너머
            var at = feet - fwd * 0.5f + right * side * 0.3f;
            var holder = new GameObject("Photo_Someone").transform;
            holder.SetParent(storeRoot, true);
            temp.Add(holder.gameObject);
            var look = shot - at;
            look.y = 0f;
            Figure(holder, at, Quaternion.LookRotation(look).eulerAngles.y, new Color(0.04f, 0.04f, 0.05f), ScareLayer);
        }
        // 찍는 동안만 세웠다가 이 프레임 안에 치운다 (내 시점에 그려지기 전에)

        var camGo = new GameObject("Photo_Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.fieldOfView = 60f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 40f;
        cam.cullingMask = main.cullingMask;   // 내 눈에 보이는 것만 (CCTV 에만 비치는 'CCTV 속 사람' 이상현상이 사진에 찍혀 자리를 알려 주지 않게)
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        var aim = feet + Vector3.up * 1.05f;
        cam.transform.SetPositionAndRotation(shot, Quaternion.LookRotation(aim - shot));
        var rt = RenderTexture.GetTemporary(SnapW, SnapH, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        for (int i = 0; i < 2; i++) cam.Render();   // URP 는 첫 장이 덜 준비될 때가 있다 (StoreWorld.Faces)
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(SnapW, SnapH, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, SnapW, SnapH), 0, 0);
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        DestroyImmediate(camGo);
        foreach (var g in temp) DestroyImmediate(g);

        // 휴대폰으로 몰래 찍은 사진처럼: 노이즈, 누런 색, 가장자리 어둡게
        var px = tex.GetPixels();
        var rng = new System.Random(Time.frameCount);
        for (int y = 0; y < SnapH; y++)
            for (int x = 0; x < SnapW; x++)
            {
                int i = y * SnapW + x;
                float u = x / (float)SnapW - 0.5f, v = y / (float)SnapH - 0.5f;
                float vig = Mathf.Clamp01(1.15f - (u * u + v * v) * 1.6f);
                float n = ((float)rng.NextDouble() - 0.5f) * 0.09f;
                var c = px[i];
                px[i] = new Color((c.r * 1.02f + n) * vig, (c.g * 0.98f + n) * vig, (c.b * 0.86f + n) * vig);
            }
        tex.SetPixels(px);
        tex.Apply(false);
        tex.wrapMode = TextureWrapMode.Clamp;
        LastScareNote = "photo_me from " + shot.ToString("F1") + (someone ? " someone" : "");
        return tex;
    }

    // 주머니 속 진동: 부웅 — 부웅
    static AudioClip PhoneBuzzClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.15f)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            bool on = t < 0.42f || (t > 0.62f && t < 1.04f);
            if (!on) continue;
            float local = t < 0.5f ? t : t - 0.62f;
            float env = Mathf.Clamp01(local / 0.02f) * Mathf.Clamp01((0.42f - local) / 0.03f);
            float w = Mathf.Sin(2 * Mathf.PI * 172f * t);
            float rattle = Mathf.Sign(w) * 0.35f + w * 0.5f + Mathf.Sin(2 * Mathf.PI * 344f * t) * 0.15f;
            d[i] = rattle * env * 0.8f;
        }
        return MakeClip("phone_buzz", d);
    }

    // ------------------------------------------------------------ 소리

    // 젖은 손가락으로 유리를 문지르는 소리: 붙었다 미끄러졌다 하며(스틱-슬립) 끼이익
    static AudioClip GlassSqueakClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 0.62f)];
        var rng = new System.Random(91);
        float ph = 0f, slip = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((0.62f - t) / 0.12f);
            float f = Mathf.Lerp(980f, 1320f, t / 0.62f) + Mathf.Sin(t * 37f) * 60f;
            ph += 2 * Mathf.PI * f / rate;
            slip += (38f + Mathf.Sin(t * 9f) * 8f) / rate;
            float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * slip)), 6f);
            float tone = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.25f + Mathf.Sin(ph * 3f) * 0.12f;
            float n = (float)rng.NextDouble() * 2f - 1f;
            d[i] = env * (tone * (0.45f + 0.55f * pulse) + n * 0.04f);
        }
        return MakeClip("glass_squeak", d);
    }

    // 골판지 안쪽을 손톱으로 긁는 소리
    static AudioClip NailScratchClip()
    {
        const int rate = 44100;
        var d = new float[(int)(rate * 1.1f)];
        var rng = new System.Random(23);
        float hp = 0f, prev = 0f, bp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            float w = (float)rng.NextDouble() * 2f - 1f;
            hp = 0.7f * hp + (w - prev); prev = w;
            bp = 0.55f * bp + 0.45f * hp;
            // 세 번 긁는다, 손톱 끝이 걸렸다 풀리며 드르륵
            float strokes = Mathf.Max(0f, Mathf.Sin(2 * Mathf.PI * 2.7f * t));
            float chatter = 0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * 31f * t);
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((1.1f - t) / 0.2f);
            d[i] = bp * strokes * chatter * env;
        }
        return MakeClip("nail_scratch", d);
    }
}
