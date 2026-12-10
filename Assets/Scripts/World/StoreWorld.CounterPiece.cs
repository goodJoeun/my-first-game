using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 계산대 연출 (RunRules.CounterPieces, GameController.CounterPiece.cs). 12-10 REVIEW_FEAR_1210 1
// 손님이 나간 뒤 하루 한 번, 대화창을 내린 조용한 틈에 하나. 놀람처럼 이상현상이 아니다: 판정 영역도 충돌체도 없고 남는 것도 없다.
//  door_steps  아무도 없는데 출입문 차임, 젖은 맨발 자국이 계산대 바로 앞까지 와서 멈추고 호출벨 (2: CCTV 화면 속 그 자리에 누가 서 있다)
//  cctv_behind CCTV 화면 속 내 바로 뒤에 누가 서 있다 (2: 어깨 바로 뒤, 끝에 귓가에서 숨소리)
//  glass_me    불이 깜빡인 사이 유리 밖에 초록 조끼를 입은 내가 서서 나를 본다 (2: 출입문 유리 바로 밖, 차임이 울리는데 문은 그대로)
//  cctv_aisle  CCTV 화면 속 가운데 통로 끝에 누가 서 있다. 모니터를 안 볼 때마다 한 칸씩 다가온다 (눈앞의 통로는 비어 있다)
//              (2: 끝내 계산대 바로 앞까지. 모니터에서 눈을 떼 앞을 보면 한순간 눈앞에 서 있다) 12-10
public partial class StoreWorld
{
    public bool CounterPieceRunning { get; private set; }
    public bool CounterPieceAborted { get; private set; }   // 지금은 할 수 없어 그만뒀다 (다음 손님 뒤에 다시)
    string counterPieceNote;
    Coroutine counterPieceRun;

    public string TakeCounterPieceNote() { var n = counterPieceNote; counterPieceNote = null; return n; }

    public bool CounterPiece(string kind, int level)
    {
        if (Camera.main == null || storeRoot == null || outsideMode || patrolling || CounterPieceRunning || HasQueue) return false;
        IEnumerator run;
        switch (kind)
        {
            case "door_steps": run = DoorSteps(level); break;
            case "cctv_behind":
                if (cctvMonitor == null || clerk == null || BellGhostOn) return false;
                run = CctvBehind(level);
                break;
            case "glass_me": run = GlassMe(level); break;
            case "cctv_aisle":
                if (cctvMonitor == null || BellGhostOn) return false;
                run = CctvAisle(level);
                break;
            default: return false;
        }
        CounterPieceRunning = true;
        CounterPieceAborted = false;
        counterPieceNote = null;
        LastScareNote = null;
        counterPieceRun = StartCoroutine(run);
        return true;
    }

    // 하루가 끝나거나 순찰을 나갈 때 (EndScares): 하던 것을 거둔다
    void EndCounterPiece()
    {
        if (counterPieceRun != null) StopCoroutine(counterPieceRun);
        counterPieceRun = null;
        if (CounterPieceRunning) { SetLights(1f); RestoreCctvFeed(); }
        CounterPieceRunning = false;
    }

    void CounterPieceFinish(string note)
    {
        counterPieceNote = note;
        CounterPieceRunning = false;
        counterPieceRun = null;
    }

    void CounterPieceAbort()
    {
        CounterPieceAborted = true;
        CounterPieceFinish(null);
    }

    // 나가는 손님이 매장 안·문 앞에 있다. 창밖에서 지켜보러 나가는 손님(dayObjects)은 문을 나설 때까지만
    // (나가서는 창밖에 계속 서 있다: 봇 12-10, 그 날 유리 밖의 나가 두 번 미뤄지고 끝내 없었다)
    bool LeaverInside(float pastDoor)
    {
        foreach (var o in leavers)
            if (o != null && o.transform.position.z < StoreLayout.FrontZ + pastDoor) return true;
        foreach (var o in dayObjects)
            if (o != null && o.transform.position.z < StoreLayout.FrontZ + 0.3f && o.GetComponentInChildren<ProceduralWalk>() != null) return true;
        return false;
    }

    // 화면 안에 있다 (유리 너머라 가림 검사는 하지 않는다)
    static bool InView(Vector3 p)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var v = cam.WorldToViewportPoint(p);
        return v.z > 0.1f && v.x > 0.08f && v.x < 0.92f && v.y > 0.05f && v.y < 0.95f;
    }

    // 바닥 자국을 천천히 마르게 (공유 재질은 그대로 두고 칸마다 색을 바꾼다)
    IEnumerator DryPrints(List<Renderer> prints, float sec)
    {
        var block = new MaterialPropertyBlock();
        for (float t = 0f; t < sec; t += Time.deltaTime)
        {
            float k = 1f - t / sec;
            foreach (var r in prints)
            {
                if (r == null || r.sharedMaterial == null) continue;
                var c = r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor") : Color.black;
                c.a *= k * k;
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
            yield return null;
        }
    }

    // ------------------------------------------------------------ door_steps

    IEnumerator DoorSteps(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.6f);
        var root = new GameObject("CounterPiece_Steps").transform;
        root.SetParent(storeRoot, true);
        scareProps.Add(root.gameObject);
        if (chime != null) audioSource.PlayOneShot(chime, 0.5f);   // 문은 그대로인데 차임만
        yield return new WaitForSeconds(1.3f);
        var from = new Vector3(0.18f, 0f, StoreLayout.FrontZ - 0.55f);
        var to = new Vector3(0.05f, 0f, StoreLayout.CounterSpot.z + 0.32f);   // 계산대 바로 앞 (계산대에 가려 마지막 몇 걸음은 안 보인다)
        var dir = to - from;
        dir.y = 0f;
        float len = dir.magnitude;
        dir /= len;
        int n = Mathf.Max(6, Mathf.RoundToInt(len / 0.62f));
        var prints = new List<Renderer>();
        bool left = Random.value < 0.5f;
        for (int i = 1; i <= n; i++)
        {
            var p = from + dir * (len * i / n);
            var side = Vector3.Cross(Vector3.up, dir) * (left ? -0.1f : 0.1f);
            var go = Print(root, "bare", new Vector3(p.x + side.x, 0.0055f + (i % 4) * 0.0004f, p.z + side.z), Quaternion.Euler(0f, left ? -6f : 6f, 0f) * dir, left, 1f);
            prints.Add(go.GetComponent<Renderer>());
            PlayFoot("shuffle", p, 0.45f + 0.5f * i / n);   // 가까워질수록 크게
            if (i == n / 2) LastScareNote = "counter_door_steps@" + level;   // 봇·로그: 바닥에 반쯤 찍혔다
            left = !left;
            yield return new WaitForSeconds(0.64f * (i > n - 3 ? 1.35f : 1f));   // 마지막 몇 걸음은 느리게
        }
        yield return new WaitForSeconds(2.2f);   // 내 바로 앞에서 멈췄다
        string note;
        if (level < 2)
        {
            CounterBell(1);   // 아무도 없는데 호출벨이 한 번
            yield return new WaitForSeconds(2.6f);
            note = Lang.T("…아무도 없는데 출입문 차임이 울렸다. 젖은 맨발 자국이 하나씩 찍히며 계산대 바로 앞까지 와서 멈췄다. 그리고 눈앞의 호출벨이 한 번 울렸다.");
        }
        else
        {
            // CCTV 화면 속, 발자국이 멈춘 자리에 누가 서 있다 (CCTV 에만 비친다)
            var cam = Camera.main;
            var mon = cctvMonitor != null ? cctvMonitor.bounds.center : to;
            var hiss = cctvMonitor != null ? ScareSound(mon, StaticClip(), 0.3f, 0.5f, 7f, true) : null;
            bool saw = false;
            if (cctvMonitor != null)
            {
                yield return CctvStatic(0.5f, hiss);
                var ghost = Figure(storeRoot, new Vector3(to.x, 0f, to.z + 0.05f), 180f, new Color(0.05f, 0.05f, 0.06f), OnlyCctvLayer);
                foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
                scareProps.Add(ghost.gameObject);
                BellGhostOn = true;
                LastScareNote = "counter_door_steps_cctv@" + level;
                ScareSound(new Vector3(to.x, 1.5f, to.z), BreathClip(), 0.7f, 0.6f, 6f);
                float seen = 0f, nextBurst = Time.time + Random.Range(3f, 4.5f);
                for (float end = Time.time + 14f; Time.time < end && ghost != null && cam != null;)
                {
                    seen = MonitorLooked(cam, mon) ? seen + Time.deltaTime : 0f;
                    if (seen > 0.6f) { saw = true; break; }
                    if (Time.time > nextBurst) { yield return CctvStatic(0.18f, hiss); nextBurst = Time.time + Random.Range(3f, 4.5f); continue; }
                    yield return null;
                }
                yield return CctvStatic(0.35f, hiss);
                if (ghost != null) Destroy(ghost.gameObject);
                BellGhostOn = false;
            }
            if (hiss != null) Destroy(hiss.gameObject);
            note = saw
                ? Lang.T("…젖은 맨발 자국이 계산대 바로 앞에서 멈췄다. CCTV 화면 속, 그 자리에 누가 서서 나를 보고 있었다. 내 눈앞에는 아무도 없다.")
                : Lang.T("…젖은 맨발 자국이 계산대 바로 앞에서 멈췄다. 바로 앞에서 숨소리가 났고, CCTV 모니터가 한참 지직거렸다.");
        }
        yield return DryPrints(prints, 3f);
        if (root != null) Destroy(root.gameObject);
        CounterPieceFinish(note);
    }

    // 계산대에서 CCTV 모니터 화면을 보고 있다. 계산대 시점에서는 모니터가 늘 화면 왼쪽 위에 걸려 있으니(12-10 천장에 매단 뒤. 그 전엔 왼쪽 아래 귀퉁이,
    // 봇 12-10: 보지도 않았는데 0.45초 만에 없어졌다) 화면 가운데 쪽(시선 22도 안)에 와야 본 것으로 친다. 곁눈으로 보이는 것은 '보는' 것이 아니다
    bool MonitorLooked(Camera cam, Vector3 mon)
    {
        if (cctvMonitor == null || cam == null) return false;
        bool front = Vector3.Dot(cam.transform.position - mon, -cctvMonitor.transform.forward) > 0.05f;
        return front && Vector3.Distance(cam.transform.position, mon) < 3.2f && Vector3.Angle(cam.transform.forward, mon - cam.transform.position) < 22f && ScareSeen(mon);
    }

    // ------------------------------------------------------------ cctv_behind

    IEnumerator CctvBehind(int level)
    {
        for (float w = 0f; w < 6f && LeaverInside(0.5f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.4f);
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var hiss = ScareSound(mon, StaticClip(), 0.35f, 0.5f, 7f, true);
        yield return CctvStatic(0.7f, hiss);
        var ghost = Figure(storeRoot, clerk.position, clerk.eulerAngles.y, new Color(0.05f, 0.05f, 0.06f), OnlyCctvLayer);
        foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
        scareProps.Add(ghost.gameObject);
        BellGhostOn = true;
        LastScareNote = "counter_cctv_behind@" + level;
        // 내 뒤 = 계산대 안쪽 담배 진열장 쪽(-z). 내 몸이 보는 쪽의 뒤로 두면, 모니터를 보려고 왼쪽으로 돌았을 때
        // 내 몸이 CCTV 카메라(왼쪽 뒤)와 그 사람 사이에 들어 가렸다 (봇 12-10)
        float back = level >= 2 ? 0.34f : 0.6f, aside = level >= 2 ? 0.14f : 0.05f;
        float seen = 0f, nextBurst = Time.time + Random.Range(2.5f, 4f);
        bool saw = false;
        for (float end = Time.time + 16f; Time.time < end && ghost != null && cam != null;)
        {
            // 화면 속 내 바로 뒤에 선다 (2: 어깨 바로 뒤, 조금 옆으로 기울여 얼굴을 댄다)
            var at = clerk.position + new Vector3(aside, 0f, -back);
            ghost.position = new Vector3(at.x, 0f, at.z);
            var face = clerk.position - ghost.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.0001f) ghost.rotation = Quaternion.LookRotation(face) * Quaternion.Euler(level >= 2 ? 6f : 0f, 0f, level >= 2 ? -5f : 0f);
            seen = MonitorLooked(cam, mon) ? seen + Time.deltaTime : 0f;
            if (seen > (level >= 2 ? 0.8f : 0.45f)) { saw = true; break; }
            if (Time.time > nextBurst) { yield return CctvStatic(0.18f, hiss); nextBurst = Time.time + Random.Range(2.5f, 4f); continue; }
            yield return null;
        }
        if (level >= 2 && cam != null)
        {
            // 보든 안 보든: 귓가에서 숨소리 (뒤를 돌아볼 수 없다)
            var ear = cam.transform.position - cam.transform.forward * 0.25f + cam.transform.right * 0.12f;
            var s = ScareSound(ear, BreathClip(), 0.95f, 0.25f, 3f);
            s.spatialBlend = 1f;
            yield return new WaitForSeconds(1.1f);
        }
        yield return CctvStatic(0.35f, hiss);
        if (ghost != null) Destroy(ghost.gameObject);
        BellGhostOn = false;
        if (hiss != null) Destroy(hiss.gameObject);
        string note;
        if (level >= 2)
            note = saw ? Lang.T("…CCTV 화면 속, 누가 내 어깨 바로 뒤에 얼굴을 대고 서 있었다. 귓가에 숨이 닿았다. 계산대 안에서는 뒤를 돌아볼 수가 없다.")
                       : Lang.T("…CCTV 모니터가 한참 지직거렸다. 그리고 귓가에, 바로 뒤에서 숨소리가 났다.");
        else
            note = saw ? Lang.T("…CCTV 모니터가 지직거렸다. 화면 속 내 바로 뒤에 누가 서 있었다. 모니터를 보자 화면이 한 번 지직, 하고 없었다.")
                       : Lang.T("…CCTV 모니터가 한참 지직거리다 그쳤다.");
        CounterPieceFinish(note);
    }

    // ------------------------------------------------------------ cctv_aisle (12-10, 사용자: "CCTV 로 얻는 공포도를 올려 줘")

    // 가운데 통로를 따라 출입문 쪽에서 계산대 쪽으로 (CCTV 카메라에서 보이게 통로 오른쪽으로: 왼쪽 진열대에 다리가 가린다)
    static readonly Vector3[] AislePath =
    {
        new Vector3(0.9f, 0f, 8.4f), new Vector3(0.8f, 0f, 6.4f), new Vector3(0.6f, 0f, 4.4f), new Vector3(0.35f, 0f, 2.5f),
        new Vector3(0.05f, 0f, StoreLayout.CounterSpot.z + 0.37f),   // 2단계만: 계산대 바로 앞 (손님이 서는 자리)
    };

    IEnumerator CctvAisle(int level)
    {
        for (float w = 0f; w < 8f && LeaverInside(0.5f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.2f);
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var hiss = ScareSound(mon, StaticClip(), 0.3f, 0.5f, 7f, true);
        yield return CctvStatic(0.6f, hiss);
        int last = level >= 2 ? AislePath.Length - 1 : AislePath.Length - 2, step = 0;
        var ghost = Figure(storeRoot, AislePath[0], 180f, new Color(0.05f, 0.05f, 0.06f), OnlyCctvLayer);
        foreach (var r in ghost.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // 눈앞 바닥에 그림자도 없다
        foreach (var c in ghost.GetComponentsInChildren<Collider>()) Destroy(c);
        scareProps.Add(ghost.gameObject);
        BellGhostOn = true;
        LastScareNote = "counter_cctv_aisle@" + level;
        float unseen = 0f, seen = 0f, endSeen = 0f;
        bool sawAny = false;
        for (float end = Time.time + 30f; Time.time < end && ghost != null && cam != null;)
        {
            bool looking = MonitorLooked(cam, mon);
            if (looking) { seen += Time.deltaTime; unseen = 0f; if (seen > 0.4f) sawAny = true; }
            else { unseen += Time.deltaTime; seen = 0f; }
            // 보는 동안에는 움직이지 않는다. 눈을 떼면 지직, 한 칸 가까이 (안 보면 그래도 다가온다)
            if (!looking && step < last && unseen > (sawAny ? 1.3f : 3.2f))
            {
                yield return CctvStatic(0.2f, hiss);
                step++;
                ghost.position = AislePath[step];
                var face = new Vector3(0f, 0f, -1f) + (step == last && level >= 2 ? Vector3.zero : new Vector3(-0.35f, 0f, 0f));   // 계산대(나) 쪽을, 끝 칸 전에는 조금 카메라 쪽으로
                ghost.rotation = Quaternion.LookRotation(face);
                PlayFoot("shuffle", AislePath[step], 0.22f + 0.12f * step);   // 눈앞의 빈 통로에서 발 끄는 소리
                unseen = 0f;
                if (step == last) LastScareNote = "counter_cctv_aisle_end@" + level;
                continue;
            }
            if (step == last) { endSeen = looking ? endSeen + Time.deltaTime : endSeen; if (endSeen > 0.9f) break; }
            else if (seen > 5f) break;   // 눈을 떼지 않고 한참 보고 있으면 지직, 없다 (다가오지 못한다)
            yield return null;
        }
        bool flash = false;
        if (level >= 2 && step == last && endSeen > 0.9f && cam != null)
        {
            // 모니터 속에선 내 바로 앞에 서 있다. 고개를 들어 앞을 보면, 한순간 진짜로 서 있다
            var front = AislePath[last] + Vector3.up * 1.5f;
            for (float w = 0f; w < 6f; w += Time.deltaTime)
            {
                if (Vector3.Angle(cam.transform.forward, front - cam.transform.position) < 24f) { flash = true; break; }
                yield return null;
            }
            if (flash)
            {
                var real = Figure(storeRoot, AislePath[last], 180f, new Color(0.05f, 0.05f, 0.06f), 0);
                foreach (var c in real.GetComponentsInChildren<Collider>()) Destroy(c);
                scareProps.Add(real.gameObject);
                LastScareNote = "counter_cctv_aisle_real@" + level;
                ScareSound(front, BreathClip(), 0.9f, 0.5f, 5f);
                yield return new WaitForSeconds(0.22f);
                if (real != null) Destroy(real.gameObject);
            }
        }
        yield return CctvStatic(0.35f, hiss);
        if (ghost != null) Destroy(ghost.gameObject);
        BellGhostOn = false;
        if (hiss != null) Destroy(hiss.gameObject);
        if (level >= 2 && step == last && !flash) ScareSound(AislePath[last] + Vector3.up * 1.5f, BreathClip(), 0.75f, 0.5f, 5f);
        string note;
        if (level >= 2 && step == last)
            note = flash ? Lang.T("…CCTV 화면 속, 통로의 누가 내가 안 볼 때마다 다가와 계산대 바로 앞에 섰다. 고개를 들자 한순간, 눈앞에 그것이 서 있었다.")
                 : sawAny ? Lang.T("…CCTV 화면 속, 통로의 누가 내가 안 볼 때마다 다가와 계산대 바로 앞에 섰다. 눈앞에는 아무도 없다. 숨소리만 났다.")
                 : Lang.T("…CCTV 모니터가 몇 번 지직거렸다. 그리고 계산대 바로 앞에서 숨소리가 났다.");
        else if (sawAny && step > 0)
            note = Lang.T("…CCTV 화면 속 통로에 누가 서 있었다. 모니터에서 눈을 뗄 때마다 한 칸씩 가까워졌다. 눈앞의 통로는 비어 있다.");
        else if (sawAny)
            note = Lang.T("…CCTV 화면 속 통로 끝에 누가 서서 이쪽을 보고 있었다. 눈을 떼지 않고 보고 있으니 지직, 하고 없었다.");
        else
            note = Lang.T("…CCTV 모니터가 몇 번 지직거렸다. 화면 속 통로에 무언가 서 있었던 것 같다.");
        CounterPieceFinish(note);
    }

    // ------------------------------------------------------------ glass_me

    IEnumerator GlassMe(int level)
    {
        for (float w = 0f; w < 10f && LeaverInside(3f); w += Time.deltaTime) yield return null;
        if (LeaverInside(3f)) { CounterPieceAbort(); yield break; }   // 유리 앞에 아직 사람이 있다
        // 서는 자리: 1 출입문 옆 유리창에 붙어서 (창밖에서 지켜보는 손님·파라솔 탁자와 떨어진 곳) / 2 출입문 유리 바로 밖
        // 계산대에서 가운데 통로로 곧장 보이는 곳만 (봇 12-10: x 2.7 에서는 진열대 끝에 가려 머리만 보였다)
        Vector3 spot = new Vector3(0.2f, 0f, StoreLayout.FrontZ + 0.32f);
        bool found = level >= 2;
        for (int tries = 0; tries < 16 && !found; tries++)
        {
            float side = Random.value < 0.7f ? -1f : 1f;
            spot = new Vector3(side * Random.Range(1.15f, 2.1f), 0f, StoreLayout.FrontZ + 0.35f);
            found = new Vector2(spot.x - OutsideLayout.ParasolTable.x, spot.z - OutsideLayout.ParasolTable.z).magnitude > OutsideLayout.ParasolRadius + 0.3f;
            foreach (var o in dayObjects) if (o != null && Flat(o.transform.position, spot) < 1.3f) found = false;
            if (found && !InView(spot + Vector3.up * 1.6f)) found = false;
        }
        if (!found) { CounterPieceAbort(); yield break; }
        yield return new WaitForSeconds(1.2f);
        var cam = Camera.main;
        if (ballastBuzz == null) ballastBuzz = BallastBuzzClip();
        if (tubeTink == null) tubeTink = TubeTinkClip();
        var above = new Vector3(0f, StoreLayout.Height - 0.1f, StoreLayout.FrontZ - 1.5f);
        var me = MeFigure(spot, cam != null ? cam.transform.position : spot - Vector3.forward);
        var head = spot + Vector3.up * 1.62f;
        // 매장 불이 떨리다 꺼지고, 켜지면 서 있다
        var buzz = ScareSound(above, ballastBuzz, 0.7f, 2.5f, 22f, true);
        for (float end = Time.time + 0.6f; Time.time < end;)
        {
            bool off = Random.value < 0.6f;
            SetLights(off ? Random.Range(0.02f, 0.12f) : Random.Range(0.55f, 1f));
            if (buzz != null) buzz.volume = off ? 0.25f : 0.75f;
            yield return new WaitForSeconds(off ? Random.Range(0.04f, 0.1f) : Random.Range(0.03f, 0.08f));
        }
        SetLights(0f);
        if (buzz != null) Destroy(buzz.gameObject);
        if (me != null) { me.gameObject.SetActive(true); if (cam != null) FaceMe(me, cam.transform.position); }
        yield return new WaitForSeconds(0.45f);
        SetLights(1f);
        ScareSound(above, tubeTink, 0.5f, 2f, 18f).pitch = 1.05f;
        LastScareNote = "counter_glass_me@" + level;
        // 한참 보고 있으면 (또는 한동안 안 보면) 다시 깜빡, 없다
        float seen = 0f;
        bool saw = false, chimed = false;
        for (float end = Time.time + 15f; Time.time < end && me != null;)
        {
            if (cam != null) FaceMe(me, cam.transform.position);
            bool looking = InView(head);
            seen = looking ? seen + Time.deltaTime : seen;
            if (seen > 0.6f) saw = true;
            if (level >= 2 && seen > 1.2f && !chimed)
            {
                chimed = true;   // 차임이 울리는데 문은 열리지 않았다
                if (chime != null) audioSource.PlayOneShot(chime, 0.55f);
            }
            if (seen > (level >= 2 ? 3.2f : 2.6f)) break;
            yield return null;
        }
        if (level >= 2 && !chimed && chime != null) { audioSource.PlayOneShot(chime, 0.55f); yield return new WaitForSeconds(0.9f); }
        if (level >= 2 && me != null && cam != null)
        {
            // 2: 다시 깜빡, 켜지면 계산대 바로 앞에 서 있다 (내 눈앞 2m). 숨소리
            SetLights(0f);
            me.gameObject.SetActive(false);
            yield return new WaitForSeconds(0.28f);
            if (me == null) { CounterPieceFinish(null); yield break; }
            var near = new Vector3(0.05f, 0f, StoreLayout.CounterSpot.z + 0.42f);
            me.position = near;
            FaceMe(me, cam.transform.position);
            me.gameObject.SetActive(true);
            SetLights(1f);
            ScareSound(above, tubeTink, 0.55f, 2f, 18f).pitch = 0.94f;
            ScareSound(near + Vector3.up * 1.55f, BreathClip(), 0.85f, 0.5f, 6f);
            saw = true;
            yield return new WaitForSeconds(0.75f);
        }
        float[] steps = { 0.12f, 0.3f, 0.1f };
        for (int i = 0; i < steps.Length; i++)
        {
            bool on = i % 2 == 1;
            SetLights(on ? 1f : 0f);
            if (i == 0 && me != null) me.gameObject.SetActive(false);
            if (on) ScareSound(above, tubeTink, 0.45f, 2f, 18f).pitch = 1.1f;
            yield return new WaitForSeconds(steps[i]);
        }
        SetLights(1f);
        if (me != null) Destroy(me.gameObject);
        string note;
        if (level >= 2)
            note = Lang.T("…불이 깜빡인 사이, 출입문 유리 바로 밖에 초록 조끼를 입은 사람이 서 있었다. 차임이 울렸는데 문은 열리지 않았다. 다시 깜빡이자 그것은 계산대 바로 앞에 서서 나를 보고 있었다. …나였다.");
        else
            note = saw ? Lang.T("…불이 깜빡인 사이, 유리 밖 인도에 초록 조끼를 입은 사람이 서서 이쪽을 보고 있었다. 명찰까지 똑같았다. …나였다.")
                       : Lang.T("…불이 한 번 깜빡였다. 유리 밖에 누가 서 있었던 것 같다.");
        CounterPieceFinish(note);
    }
}
