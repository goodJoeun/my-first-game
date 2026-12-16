using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 계산대 연출 (RunRules.CounterPieces, GameController.CounterPiece.cs). 12-10 REVIEW_FEAR_1210 1
// 손님이 나간 뒤 하루 한 번, 대화창을 내린 조용한 틈에 하나. 놀람처럼 이상현상이 아니다: 판정 영역도 충돌체도 없고 남는 것도 없다.
//  door_steps  아무도 없는데 출입문 차임, 젖은 맨발 자국이 계산대 바로 앞까지 와서 멈추고 호출벨 (2: CCTV 화면 속 그 자리에 누가 서 있다)
//  cctv_behind CCTV 화면 속 내 바로 뒤에 누가 서 있다 (2: 어깨 바로 뒤, 끝에 귓가에서 숨소리)
//  desk_rise   계산대 밑에서 긁고 똑똑 두드리는 소리. 한참 조용하다가 바로 앞에서 벌떡 일어선다 (2: 깜깜해졌다 켜지면 계산대 위로 더 가까이). 12-15, 유리 밖의 나 대신
//  cctv_aisle  CCTV 화면 속 가운데 통로 끝에 누가 서 있다. 모니터를 안 볼 때마다 한 칸씩 다가온다 (눈앞의 통로는 비어 있다)
//              (2: 끝내 계산대 바로 앞까지. 모니터에서 눈을 떼 앞을 보면 한순간 눈앞에 서 있다) 12-10
//  cctv_turn   CCTV 가 지직거리다 화면 속, 내 앞 통로에 등을 돌린 새카만 것이 서 있다. 모니터로 보고 있으면 천천히 돌아서서
//              내 쪽으로 걸어온다 (보든 안 보든 멈추지 않는다). 눈앞에는 아무도 없고 발 끄는 소리만 가까워진다. 계산대 앞에 서면 지직, 없다
//              (2: 그때 고개를 들어 앞을 보면 한순간 진짜로 서 있다) 12-16 사용자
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
            case "desk_rise": run = DeskRise(level); break;   // StoreWorld.Jump.cs
            case "cctv_turn":
                if (cctvMonitor == null || BellGhostOn) return false;
                run = CctvTurn(level);
                break;
            case "runner_visit":
                if (UneaseVisitor == null) return false;
                run = RunnerVisit(level);   // StoreWorld.RunnerVisit.cs
                break;
            case "under_hand": run = UnderHand(level); break;   // StoreWorld.CounterMore.cs
            case "twin_queue":
                if (UneaseVisitor == null) return false;
                run = TwinQueue(level);
                break;
            case "repeat_visit":
                if (UneaseVisitor == null) return false;
                run = RepeatVisit(level);
                break;
            case "cctv_aisle":
                if (cctvMonitor == null || BellGhostOn) return false;
                run = CctvAisle(level);
                break;
            default:
                run = UneaseCounter(kind, level);   // 불쾌한 일상 (StoreWorld.Unease.cs)
                if (run == null) return false;
                break;
        }
        CounterPieceRunning = true;
        CounterPieceAborted = false;
        counterPieceNote = null;
        LastScareNote = null;
        counterPieceRun = StartCoroutine(Flattened(run));   // 안의 FlickerOut 도 EndCounterPiece 에 함께 멈춘다
        return true;
    }

    // 하루가 끝나거나 순찰을 나갈 때 (EndScares): 하던 것을 거둔다
    void EndCounterPiece()
    {
        if (counterPieceRun != null) StopCoroutine(counterPieceRun);
        counterPieceRun = null;
        if (CounterPieceRunning) { SetLights(1f); RestoreCctvFeed(); }
        CounterPieceRunning = false;
        CounterPieceSay = null;
        CounterMoreEnd();   // under_hand 가 늘린 시점 한계 (StoreWorld.CounterMore.cs)
    }

    void CounterPieceFinish(string note)
    {
        CounterPieceSay = null;
        CounterMoreEnd();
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
        return cam != null && OnScreen(cam, p, 0.08f, 0.05f);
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
        Hush(7f);   // 차임 뒤 조용한 데로 발소리만 다가온다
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
            note = Lang.T("…빈 문에서 차임이 울렸다. 젖은 발자국이 계산대 앞까지 와서 벨을 눌렀다.");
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
                var ghost = CctvGhost(new Vector3(to.x, 0f, to.z + 0.05f), 180f);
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
                ClearCctvGhost(ghost);
            }
            if (hiss != null) Destroy(hiss.gameObject);
            note = saw
                ? Lang.T("…젖은 발자국이 계산대 앞에서 멈췄다. CCTV 속 그 자리엔 누가 서 있었다.")
                : Lang.T("…젖은 발자국이 계산대 앞에서 멈췄다. 바로 앞에서 숨소리가 났다.");
        }
        yield return DryPrints(prints, 3f);
        if (root != null) Destroy(root.gameObject);
        CounterPieceFinish(note);
    }

    // 계산대에서 CCTV 모니터 화면을 보고 있다. 계산대 시점에서는 모니터가 늘 화면 왼쪽(12-10 전화기 자리 기둥 받침: 화면 가운데에서 28도쯤. 그 전엔 천장·왼쪽 아래 귀퉁이,
    // 봇 12-10: 보지도 않았는데 0.45초 만에 없어졌다) 화면 가운데 쪽(시선 22도 안)에 와야 본 것으로 친다. 곁눈으로 보이는 것은 '보는' 것이 아니다
    // maxAngle 180: 화면 쪽에서 가까이 보이기만 하면 (호출벨 뒤 CCTV·cctv_me. Quad 는 -forward 쪽이 앞면이라 계산대 앞에서는 모니터 뒤판만 보인다)
    bool MonitorLooked(Camera cam, Vector3 mon, float maxAngle = 22f)
    {
        if (cctvMonitor == null || cam == null) return false;
        bool front = Vector3.Dot(cam.transform.position - mon, -cctvMonitor.transform.forward) > 0.05f;
        return front && Vector3.Distance(cam.transform.position, mon) < 3.2f
            && (maxAngle >= 180f || ViewAngle(cam, mon) < maxAngle) && ScareSeen(mon);
    }

    // 화면 가운데에서 p 까지의 각도. 고개 방향(forward)이 아니라 화면에 비친 자리로 잰다:
    // CCTV 보기(C)는 고개를 돌리지 않고 시야만 모니터 쪽으로 옮기므로 (CounterCamera.ApplyZoom, 12-11) 그때는 모니터가 가운데다.
    static float ViewAngle(Camera cam, Vector3 p)
    {
        var v = cam.WorldToViewportPoint(p);
        if (v.z <= 0f) return 180f;
        float ty = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float x = (v.x - 0.5f) * 2f * ty * cam.aspect, y = (v.y - 0.5f) * 2f * ty;
        return Mathf.Atan(Mathf.Sqrt(x * x + y * y)) * Mathf.Rad2Deg;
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
        var ghost = CctvGhost(clerk.position, clerk.eulerAngles.y);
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
        ClearCctvGhost(ghost);
        if (hiss != null) Destroy(hiss.gameObject);
        string note;
        if (level >= 2)
            note = saw ? Lang.T("…CCTV 속, 누가 내 어깨 뒤에 얼굴을 대고 있었다. 귓가에 숨이 닿았다.")
                       : Lang.T("…CCTV가 한참 지직거렸다. 그리고 바로 뒤에서 숨소리가 났다.");
        else
            note = saw ? Lang.T("…CCTV 속 내 바로 뒤에 누가 서 있었다. 모니터를 보자 없었다.")
                       : Lang.T("…CCTV 모니터가 한참 지직거리다 그쳤다.");
        CounterPieceFinish(note);
    }

    // ------------------------------------------------------------ cctv_aisle (12-10, 사용자: "CCTV 로 얻는 공포도를 올려 줘")

    // 가운데 통로를 따라 출입문 쪽에서 계산대 쪽으로 (CCTV 카메라에서 보이게 통로 오른쪽으로: 왼쪽 진열대에 다리가 가린다).
    // 12-14 곤돌라 4줄: 오른쪽 곤돌라 면이 x 1.1 이라 0.85 보다 바깥으로는 못 간다
    static readonly Vector3[] AislePath =
    {
        new Vector3(0.9f, 0f, 8.4f), new Vector3(0.82f, 0f, 6.4f), new Vector3(0.65f, 0f, 4.4f), new Vector3(0.35f, 0f, 2.5f),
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
        var ghost = CctvGhost(AislePath[0], 180f);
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
                var real = Figure(storeRoot, AislePath[last], 180f, FigureDark, 0);
                foreach (var c in real.GetComponentsInChildren<Collider>()) Destroy(c);
                scareProps.Add(real.gameObject);
                LastScareNote = "counter_cctv_aisle_real@" + level;
                ScareSound(front, BreathClip(), 0.9f, 0.5f, 5f);
                yield return new WaitForSeconds(0.22f);
                if (real != null) Destroy(real.gameObject);
            }
        }
        yield return CctvStatic(0.35f, hiss);
        ClearCctvGhost(ghost);
        if (hiss != null) Destroy(hiss.gameObject);
        if (level >= 2 && step == last && !flash) ScareSound(AislePath[last] + Vector3.up * 1.5f, BreathClip(), 0.75f, 0.5f, 5f);
        string note;
        if (level >= 2 && step == last)
            note = flash ? Lang.T("…CCTV 속 누가 안 볼 때마다 다가왔다. 고개를 들자, 눈앞에 있었다.")
                 : sawAny ? Lang.T("…CCTV 속 누가 안 볼 때마다 다가와 계산대 앞에 섰다. 눈앞엔 숨소리뿐이다.")
                 : Lang.T("…CCTV가 몇 번 지직거렸다. 그리고 계산대 앞에서 숨소리가 났다.");
        else if (sawAny && step > 0)
            note = Lang.T("…CCTV 속 통로의 누가 눈을 뗄 때마다 가까워졌다. 눈앞의 통로는 비어 있다.");
        else if (sawAny)
            note = Lang.T("…CCTV 속 통로 끝에 누가 서 있었다. 계속 보고 있으니 지직, 사라졌다.");
        else
            note = Lang.T("…CCTV가 몇 번 지직거렸다. 통로에 무언가 서 있었던 것 같다.");
        CounterPieceFinish(note);
    }

    // ------------------------------------------------------------ cctv_turn (12-16 사용자: "CCTV가 치지직 거리다가 검은 형체가 보이는데,
    // 내 앞에서 천천히 돌아서 내쪽으로 걸어오게 한다")

    static readonly Vector3 TurnFrom = new Vector3(0.55f, 0f, 3.7f);
    static readonly Vector3 TurnTo = new Vector3(0.08f, 0f, StoreLayout.CounterSpot.z + 0.37f);   // 계산대 바로 앞 (손님이 서는 자리)

    IEnumerator CctvTurn(int level)
    {
        for (float w = 0f; w < 8f && LeaverInside(0.5f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.2f);
        var cam = Camera.main;
        var mon = cctvMonitor.bounds.center;
        var hiss = ScareSound(mon, StaticClip(), 0.3f, 0.5f, 7f, true);
        yield return CctvStatic(0.9f, hiss);
        var ghost = CctvGhost(TurnFrom, 0f);   // 등을 이쪽으로 (문 쪽을 보고 서 있다)
        var walk = ghost.GetComponentInChildren<ProceduralWalk>(true);
        LastScareNote = "counter_cctv_turn@" + level;
        // 모니터를 볼 때까지: 가끔 지직 (보러 오라고). 끝내 안 보면 그래도 돌아선다
        float seen = 0f, nextBurst = Time.time + 2.5f;
        bool sawAny = false;
        for (float end = Time.time + 14f; Time.time < end && ghost != null && cam != null;)
        {
            seen = MonitorLooked(cam, mon) ? seen + Time.deltaTime : 0f;
            if (seen > 1.1f) { sawAny = true; break; }
            if (Time.time > nextBurst) { yield return CctvStatic(0.15f, hiss); nextBurst = Time.time + Random.Range(2.5f, 3.5f); continue; }
            yield return null;
        }
        if (ghost == null) { CounterPieceAbort(); yield break; }
        // 천천히 돌아선다 (발을 끌며 제자리에서)
        LastScareNote = "counter_cctv_turn_turning@" + level;
        float yaw0 = ghost.eulerAngles.y, toYaw = Mathf.Atan2(TurnTo.x - TurnFrom.x, TurnTo.z - TurnFrom.z) * Mathf.Rad2Deg;
        const float turnSec = 3.4f;
        float nextShuffle = 0f;
        for (float t = 0f; t < turnSec && ghost != null; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / turnSec);
            ghost.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(yaw0, toYaw, k), 0f);
            if (t >= nextShuffle) { PlayFoot("shuffle", TurnFrom, 0.22f); nextShuffle = t + 0.9f; }
            if (MonitorLooked(cam, mon)) sawAny = true;
            yield return null;
        }
        // 내 쪽으로 걸어온다. 멈추지 않는다
        LastScareNote = "counter_cctv_turn_walk@" + level;
        bool foot = false;
        if (walk != null) walk.FootDown += l => { foot = true; };
        var dir = FlatDir(TurnTo - TurnFrom);
        float len = Flat(TurnTo, TurnFrom), went = 0f;
        nextBurst = Time.time + Random.Range(1.6f, 2.4f);
        while (went < len && ghost != null)
        {
            float dt = Time.deltaTime, v = 0.42f;
            went = Mathf.Min(len, went + v * dt);
            ghost.position = TurnFrom + dir * went;
            if (walk != null) { walk.speed = v; walk.Step(dt, Time.time); }
            if (foot) { foot = false; PlayFoot("shuffle", ghost.position, Mathf.Lerp(0.25f, 0.6f, went / len)); }   // 눈앞의 빈 바닥에서
            if (MonitorLooked(cam, mon)) sawAny = true;
            if (Time.time > nextBurst) { CctvNoiseNow(0.9f); if (Time.time > nextBurst + 0.12f) { ShowCctvFeed(); nextBurst = Time.time + Random.Range(1.6f, 2.4f); } }
            yield return null;
        }
        ShowCctvFeed();
        if (walk != null) { walk.speed = 0f; walk.Step(0.02f, Time.time); }
        LastScareNote = "counter_cctv_turn_end@" + level;
        ScareSound(TurnTo + Vector3.up * 1.55f, BreathClip(), 0.7f, 0.5f, 5f);
        // 계산대 앞에 서서 나를 본다. 모니터를 보든 앞을 보든: 한참 있다가 지직, 없다 (2: 앞을 보면 한순간 진짜로)
        bool flash = false;
        var front = TurnTo + Vector3.up * 1.5f;
        for (float w = 0f; w < 5f && cam != null; w += Time.deltaTime)
        {
            if (level >= 2 && !MonitorLooked(cam, mon) && Vector3.Angle(cam.transform.forward, front - cam.transform.position) < 24f) { flash = true; break; }
            yield return null;
        }
        if (flash)
        {
            var real = Figure(storeRoot, TurnTo, toYaw, FigureDark, 0);
            foreach (var c in real.GetComponentsInChildren<Collider>()) Destroy(c);
            scareProps.Add(real.gameObject);
            LastScareNote = "counter_cctv_turn_real@" + level;
            audioSource.PlayOneShot(JumpHitClip(), 0.6f);
            yield return new WaitForSeconds(0.3f);
            if (real != null) Destroy(real.gameObject);
        }
        yield return CctvStatic(0.4f, hiss);
        ClearCctvGhost(ghost);
        if (hiss != null) Destroy(hiss.gameObject);
        string note;
        if (flash) note = Lang.T("…CCTV 속 등을 돌린 것이 돌아서서 걸어왔다. 고개를 들자, 눈앞에 있었다.");
        else if (sawAny) note = Lang.T("…CCTV 속 등을 돌린 것이 천천히 돌아서서 계산대까지 걸어왔다. 눈앞엔 아무도 없다.");
        else note = Lang.T("…CCTV가 한참 지직거렸다. 계산대 앞까지 발 끄는 소리가 다가왔다.");
        CounterPieceFinish(note);
    }
}
