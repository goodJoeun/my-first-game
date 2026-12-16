using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 불쾌한 일상, 순찰 쪽 (UneaseRules.Inside·Outside, 12-13). 언제 하는지는 GameController.Unease.cs, 무엇인지는 UneaseRules.
// 놀람처럼 이상현상이 아니다: 판정 영역이 없고(신고하면 아무 이상도 없다), 끝나면 모두 제자리로 돌아온다. 글은 다 끝난 뒤 한 줄 (TakeUneaseNote).
public partial class StoreWorld
{
    string uneaseNote;
    readonly List<Coroutine> uneaseRuns = new List<Coroutine>();   // 순찰 내내 지켜보는 것 (의자·쓰레기봉투): ScareShowing 에 넣지 않는다
    readonly List<KeyValuePair<Transform, Vector3>> uneaseMoved = new List<KeyValuePair<Transform, Vector3>>();          // 옮긴 물건과 원래 자리
    readonly List<KeyValuePair<Transform, Quaternion>> uneaseTurned = new List<KeyValuePair<Transform, Quaternion>>();   // 돌린 물건과 원래 방향
    readonly List<KeyValuePair<Transform, Vector3>> uneaseScaled = new List<KeyValuePair<Transform, Vector3>>();
    bool coolerWaving;
    AudioSource[] prankBell;      // 미친 듯이 누르는 벨
    Coroutine prankRun;

    public string TakeUneaseNote() { var n = uneaseNote; uneaseNote = null; return n; }

    // EndUnease 에서
    void EndUneasePatrol()
    {
        foreach (var c in uneaseRuns) if (c != null) StopCoroutine(c);
        uneaseRuns.Clear();
        foreach (var kv in uneaseMoved) if (kv.Key != null) kv.Key.position = kv.Value;
        foreach (var kv in uneaseTurned) if (kv.Key != null) kv.Key.rotation = kv.Value;
        foreach (var kv in uneaseScaled) if (kv.Key != null) kv.Key.localScale = kv.Value;
        uneaseMoved.Clear();
        uneaseTurned.Clear();
        uneaseScaled.Clear();
        if (coolerWaving) { coolerWaving = false; foreach (var k in new List<int>(fridgeDoors.Keys)) SetFridgeDoor(k, 0f); }
        prankRun = null;
        StopPrankBell(0f);
        uneaseNote = null;
    }

    // kind 를 지금 해 본다. 자리·거리·보는 쪽이 안 맞으면 false (조금 뒤 다시 부른다)
    public bool UneasePatrol(string kind, int level)
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null || walker == null || !patrolling) return false;
        switch (kind)
        {
            case "walkin_turn": return WalkInTurn(cam, level);
            case "cooler_push": return CoolerPush(cam, level);
            case "stool_sit": return StoolSit(cam, level);
            case "out_cooler_wave": return CoolerWave(cam, level);
            case "out_chair_turn": return ChairTurn(level);
            case "out_trash_breath": return TrashBreath(cam, level);
        }
        return false;
    }

    static Vector3 FlatDir(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

    // ------------------------------------------------------------ 워크인: 돌아서면 바로 앞

    // 지금 화면 밖이고 나와 0.85m 떨어진 자리. 통로는 사람 하나 너비다 (안쪽 벽은 상자 선반): 문 쪽, 아니면 안쪽
    bool WalkInBehind(Camera cam, out Vector3 spot)
    {
        spot = Vector3.zero;
        var eye = cam.transform.position;
        var f = FlatDir(cam.transform.forward);
        foreach (var d in new[] { Vector3.back, Vector3.forward })
        {
            var p = new Vector3(Mathf.Clamp(eye.x, StoreLayout.HalfWidth + 0.46f, StoreLayout.HalfWidth + 0.60f), 0f, eye.z + d.z * 0.85f);
            if (p.z < StoreLayout.WalkInZ0 + 0.35f || p.z > StoreLayout.WalkInZ1 - 0.35f) continue;
            if (Vector3.Angle(f, FlatDir(p - eye)) < cam.fieldOfView * 0.5f * cam.aspect * 0.62f + 20f) continue;   // 어깨까지 화면 밖
            spot = p;
            return true;
        }
        return false;
    }

    bool WalkInTurn(Camera cam, int level)
    {
        Vector3 p;
        if (!InWalkIn || UneaseVisitor == null || darkScare != 0 || blackout || !WalkInBehind(cam, out p)) return false;
        var c = SpawnVisitor(p, false);
        if (c == null) return false;
        Face(c.transform, cam.transform.position);
        // 몸이 있다: 돌아보지 않고 옆걸음·뒷걸음으로 나가려 하면 등에 무언가 부딪힌다 (조준·보는지 판정에는 걸리지 않는 층)
        var body = new GameObject("Unease_Body") { layer = ScareLayer };
        body.transform.SetParent(c.transform, false);
        var cap = body.AddComponent<CapsuleCollider>();
        cap.radius = 0.24f; cap.height = 1.7f; cap.center = new Vector3(0f, 0.85f, 0f);
        Run(WalkInTurnRun(c, level));
        LastScareNote = "walkin_turn@" + level + " " + p.ToString("F1");
        return true;
    }

    IEnumerator WalkInTurnRun(GameObject c, int level)
    {
        var cam = Camera.main;
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (body != null) body.lookTarget = cam.transform;
        // 일이 끝나면 돌아선다: 바로 앞에 있다. 나가는 것을 끝까지 본다
        var head0 = c.transform.position + Vector3.up * 1.5f;
        Gaze(() => { if (c != null) head0 = c.transform.position + Vector3.up * 1.5f; return head0; }, 1f,
             () => c != null && LineClear(cam.transform.position, c.transform.position + Vector3.up * 1.5f, 0.35f), 14f);
        // 돌아볼 때까지 소리 없이 바로 뒤에 있다 (내가 옮기면 안 보는 사이 따라 옮긴다)
        bool seen = false;
        for (float end = Time.time + 40f; Time.time < end && c != null && InWalkIn;)
        {
            var head = c.transform.position + Vector3.up * 1.5f;
            if (OnScreen(cam, head, 0.1f, 0.02f, 0.2f)) { seen = true; break; }
            Vector3 p;
            if (Flat(c.transform.position, cam.transform.position) > 1.2f && WalkInBehind(cam, out p)) c.transform.position = p;
            Face(c.transform, cam.transform.position);
            yield return null;
        }
        if (!seen || c == null) { DropVisitor(c); yield break; }
        LastScareNote = "walkin_turn_seen@" + level;
        var gasp = ScareSound(cam.transform.position, BreathClip(), 0.5f, 1f, 4f);   // 내가 숨을 들이켠다
        gasp.spatialBlend = 0f;
        gasp.pitch = 1.35f;
        for (float t = 0f; t < (level >= 2 ? 1.2f : 1.9f) && c != null; t += Time.deltaTime) { Face(c.transform, cam.transform.position); yield return null; }
        if (c == null) yield break;

        float doorZ = (StoreLayout.WalkInDoorZ0 + StoreLayout.WalkInDoorZ1) / 2f;
        bool blocked = cam.transform.position.z < c.transform.position.z - 0.2f;   // 내가 문 쪽에 있다: 지나갈 수 없다
        if (level < 2 && !blocked)
        {
            // 말없이 돌아서서 커튼을 젖히고 나간다
            if (body != null) body.lookTarget = null;
            float pace = Pace(c.transform);
            var corner = new Vector3(Mathf.Clamp(c.transform.position.x, StoreLayout.HalfWidth + 0.42f, StoreLayout.HalfWidth + 0.7f), 0f, doorZ);
            yield return FaceSlow(c.transform, Vector3.Distance(c.transform.position, corner) > 0.4f ? corner : corner + Vector3.left);
            if (c != null && Flat(c.transform.position, corner) > 0.3f) yield return Walk(c.transform, corner, pace * 0.8f, false, corner + Vector3.left * 1.5f);
            if (c != null) scareRuns.Add(StartCoroutine(Flattened(CurtainScare(new Vector3(StoreLayout.HalfWidth, 1.2f, doorZ)))));
            if (c != null) yield return Walk(c.transform, new Vector3(StoreLayout.HalfWidth - 1.1f, 0f, doorZ), pace * 0.9f, false, new Vector3(StoreLayout.HalfWidth - 1.9f, 0f, doorZ + 1.6f));
            // 매장으로 나가 냉장고 앞 통로로. 안 보이는 순간 없다
            var away = StartCoroutine(Flattened(WalkAway(c, pace)));
            scareRuns.Add(away);
            float hidden = 0f;
            for (float end = Time.time + 9f; Time.time < end && c != null;)
            {
                hidden = ScareSeen(c.transform.position + Vector3.up * 1.3f) ? 0f : hidden + Time.deltaTime;
                if (hidden > 0.25f) break;
                yield return null;
            }
            StopCoroutine(away);
            if (c != null && hidden <= 0.25f) { yield return BlinkAway(c, false); }
            DropVisitor(c);
            uneaseNote = Lang.T("등 뒤에 손님이 서 있다가 말없이 나갔다. 들어오는 차임은 없었다.");
        }
        else
        {
            yield return BlinkAway(c, true);
            uneaseNote = Lang.T("등 뒤에 손님이 서 있었다. 불이 깜빡이자 없었다.");
        }
    }

    IEnumerator WalkAway(GameObject c, float pace)
    {
        // 냉장고 앞 통로로 (12-14 곤돌라 4줄: 바깥 곤돌라 끝 행사 매대를 돌아 진열대와 계산대 사이 길로 먼저 간다)
        float rx = StoreLayout.RightAisleX;
        if (c != null) yield return Walk(c.transform, new Vector3(rx, 0f, 2.2f), pace, false, new Vector3(rx, 0f, 7f));
        if (c != null) yield return Walk(c.transform, new Vector3(rx, 0f, 3.4f), pace, false, new Vector3(rx, 0f, 7f));
        if (c != null) yield return Walk(c.transform, new Vector3(rx, 0f, 8.4f), pace, false);
    }

    // 불이 한 번 나갔다 들어오는 사이 없어진다. closer: 그 사이 한순간 코앞
    IEnumerator BlinkAway(GameObject c, bool closer)
    {
        var cam = Camera.main;
        darkScare = 1;
        ScareSound(cam.transform.position + Vector3.up * 0.6f, TubeTinkClip(), 0.6f, 1f, 12f);
        SetLights(0f);
        yield return new WaitForSeconds(0.32f);
        if (closer && c != null)
        {
            var p = cam.transform.position + FlatDir(cam.transform.forward) * 0.58f;
            c.transform.position = new Vector3(p.x, 0f, p.z);
            Face(c.transform, cam.transform.position);
            SetLights(0.75f);
            yield return new WaitForSeconds(0.15f);
            SetLights(0f);
            yield return new WaitForSeconds(0.42f);
        }
        DropVisitor(c);
        SetLights(1f);
        ScareSound(cam.transform.position + Vector3.up * 0.6f, TubeTinkClip(), 0.5f, 1f, 12f).pitch = 1.1f;
        darkScare = 0;
    }

    // ------------------------------------------------------------ 호출벨 장난

    // 계산대 앞이 눈에 들어온다 (벨을 누를 사람이 설 자리)
    public bool BellSpotInSight
    {
        get
        {
            var cam = Camera.main;
            if (cam == null || InStorage) return false;
            var bell = DeskBellAt + Vector3.up * 0.25f;
            return NearCounterDesk || (Flat(cam.transform.position, bell) < 9f && OnScreen(cam, bell, 0.06f, 0.02f) && LineClear(cam.transform.position, bell, 0.35f));
        }
    }

    // 장난 벨: 계산대 앞이 트여 보이면 그쪽을 보게 한다 (GameController.Witness.cs)
    public void SeekBell()
    {
        if (!InStorage) Seek(DeskBellAt + Vector3.up * 0.25f, 9f, 1.3f, null, 8f, 0.35f);
    }

    public bool PrankBellOn { get { return prankRun != null; } }

    // 마지막: 점점 빨라져 손바닥으로 두드리듯 이어진다. StopPrankBell 까지 (길어도 maxSec)
    public void PrankBellFrenzy(float maxSec)
    {
        if (prankRun != null) return;
        prankRun = StartCoroutine(Flattened(PrankBell(maxSec)));
        LastScareNote = "bell_frenzy";
    }

    IEnumerator PrankBell(float maxSec)
    {
        if (prankBell == null)
        {
            prankBell = new AudioSource[5];
            for (int i = 0; i < prankBell.Length; i++)
            {
                var go = new GameObject("PrankBell");
                go.transform.SetParent(transform, false);
                go.transform.position = DeskBellAt + Vector3.up * 0.05f;
                var s = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
                s.clip = DeskBellClip();
                s.spatialBlend = 0.85f;
                s.minDistance = 2.5f;
                s.maxDistance = 30f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                prankBell[i] = s;
            }
        }
        float gap = 0.42f, end = Time.time + maxSec;
        for (int i = 0; Time.time < end; i++)
        {
            var s = prankBell[i % prankBell.Length];
            s.volume = Random.Range(0.62f, 0.85f);
            s.pitch = 1f + Random.Range(-0.006f, 0.006f);
            s.Play();
            yield return new WaitForSeconds(gap * Random.Range(0.85f, 1.15f));
            gap = Mathf.Max(0.085f, gap * 0.84f);
        }
        prankRun = null;
        StopPrankBell(0.12f);
    }

    // 누가 벨을 손으로 덮은 것처럼 뚝
    public void StopPrankBell(float fade)
    {
        if (prankRun != null) { StopCoroutine(prankRun); prankRun = null; }
        if (prankBell == null) return;
        if (fade <= 0f) { foreach (var s in prankBell) if (s != null) s.Stop(); return; }
        StartCoroutine(MuffleBell(fade));
    }

    IEnumerator MuffleBell(float fade)
    {
        var from = System.Array.ConvertAll(prankBell, s => s != null ? s.volume : 0f);
        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            for (int i = 0; i < prankBell.Length; i++) if (prankBell[i] != null) prankBell[i].volume = from[i] * (1f - t / fade);
            yield return null;
        }
        foreach (var s in prankBell) if (s != null) s.Stop();
    }

    // ------------------------------------------------------------ 냉장고 음료가 안에서 밀린다

    bool CoolerPush(Camera cam, int level)
    {
        if (outsideMode || InWalkIn || InStorage) return false;
        var eye = cam.transform.position;
        float off = StoreLayout.FridgeFrontX - eye.x;
        if (off < 0.8f || off > 3.0f) return false;
        int door = -1;
        float best = 24f;
        for (int k = 0; k < 6; k++)
        {
            if (emptied.ContainsKey(k) || (doorNow.ContainsKey(k) && doorNow[k] > 1f)) continue;
            var p = new Vector3(StoreLayout.FridgeFrontX, 1.25f, StoreLayout.FridgeDoorZ(k));
            float a = Vector3.Angle(cam.transform.forward, p - eye);
            if (Vector3.Distance(p, eye) < 3.2f && a < best) { best = a; door = k; }
        }
        if (door < 0) return false;
        var rows = new List<Renderer>();
        float z = StoreLayout.FridgeDoorZ(door);
        foreach (var r in storeRoot.GetComponentsInChildren<Renderer>())
            if (r.name == "Fridge_Bottle" && r.enabled && Mathf.Abs(r.bounds.center.z - z) < 0.45f) rows.Add(r);
        if (rows.Count < 3) return false;
        rows.Sort((a, b) => Mathf.Abs(a.bounds.center.y - 1.25f).CompareTo(Mathf.Abs(b.bounds.center.y - 1.25f)));
        Run(CoolerPushRun(rows, z, level));
        LastScareNote = "cooler_push@" + level + " door " + door;
        return true;
    }

    IEnumerator CoolerPushRun(List<Renderer> rows, float z, int level)
    {
        int n = Mathf.Min(rows.Count, level >= 2 ? 5 : 3);
        var at = new Vector3(StoreLayout.FridgeFrontX + 0.2f, 1.2f, z);
        Gaze(() => at, 2f, ScareGoing, 7f);
        for (int i = 0; i < n; i++)
        {
            var t = rows[i].transform;
            at.y = rows[i].bounds.center.y;
            uneaseMoved.Add(new KeyValuePair<Transform, Vector3>(t, t.position));
            var from = t.position;
            var s = ScareSound(at, Loud(FreezerSlideClip(), 1.6f), 1f, 1.2f, 12f);   // 0.5 일 때 +3.8dB 로 묻혔다 (12-16 재평가)
            s.pitch = Random.Range(1.2f, 1.35f);
            // 두 번에 나눠 민다: 조금, 쉬고, 마저
            foreach (float to in new[] { 0.022f, 0.06f })
            {
                float a = from.x - t.position.x;
                for (float u = 0f; u < 0.22f && t != null; u += Time.deltaTime)
                {
                    t.position = new Vector3(from.x - Mathf.Lerp(a, to, Mathf.SmoothStep(0f, 1f, u / 0.22f)), from.y, from.z);
                    yield return null;
                }
                yield return new WaitForSeconds(0.16f);
            }
            ScareSound(at, Clink(), 0.7f, 1f, 9f).pitch = Random.Range(0.9f, 1.15f);
            yield return new WaitForSeconds(level >= 2 ? Random.Range(0.25f, 0.5f) : Random.Range(0.7f, 1.1f));
        }
        uneaseNote = Lang.T("냉장고 음료가 안쪽에서 한 줄씩 밀려 나왔다. 워크인엔 아무도 없다.");
        uneaseRuns.Add(StartCoroutine(RestoreMovedUnseen(at)));
    }

    // 눈을 떼면 제자리로
    IEnumerator RestoreMovedUnseen(Vector3 at)
    {
        for (float away = 0f; away < 1.5f;)
        {
            var cam = Camera.main;
            away = cam == null || !OnScreen(cam, at, -0.1f, -0.1f) ? away + Time.deltaTime : 0f;
            yield return null;
        }
        foreach (var kv in uneaseMoved) if (kv.Key != null) kv.Key.position = kv.Value;
        uneaseMoved.Clear();
    }

    // ------------------------------------------------------------ 취식대 의자

    bool StoolSit(Camera cam, int level)
    {
        if (outsideMode || InWalkIn || InStorage) return false;
        var eye = cam.transform.position;
        var groups = new Dictionary<float, List<Transform>>();   // 의자 하나 = 앉는 판 + 다리 (같은 자리)
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
            if (t.name == "Eat_Stool")
            {
                float key = Mathf.Round(t.position.x * 10f);
                if (!groups.ContainsKey(key)) groups[key] = new List<Transform>();
                groups[key].Add(t);
            }
        foreach (var g in groups.Values)
        {
            var p = g[0].position + Vector3.up * 0.6f;
            float d = Flat(p, eye);
            if (d < 1.9f || d > 6.5f || !OnScreen(cam, p, 0.12f, 0.04f) || !LineClear(eye, p, 0.35f)) continue;
            Run(StoolSitRun(g, level));
            LastScareNote = "stool_sit@" + level + " d=" + d.ToString("F1");
            return true;
        }
        return false;
    }

    IEnumerator StoolSitRun(List<Transform> parts, int level)
    {
        var from = parts.ConvertAll(t => t.position);
        for (int i = 0; i < parts.Count; i++) uneaseMoved.Add(new KeyValuePair<Transform, Vector3>(parts[i], from[i]));
        var at = from[0] + Vector3.up * 0.1f;
        Gaze(at + Vector3.up * 0.35f, 2f, ScareGoing, 6f);
        // 스르륵 빠진다 … 누가 앉은 듯 조금 당겨진다 … 한참 뒤 도로 들어간다
        yield return SlideStool(parts, from, 0f, 0.34f, 0.8f, at);
        yield return new WaitForSeconds(0.9f);
        yield return SlideStool(parts, from, 0.34f, 0.2f, 0.4f, at);
        if (level >= 2)
        {
            // 2: 선반을 손끝으로 두드린다. 톡 톡 … 톡
            yield return new WaitForSeconds(1.3f);
            var bar = at + new Vector3(0f, 0.9f, 0.3f);
            ScareSound(bar, BoxTick(), 0.6f, 1f, 10f);
            yield return new WaitForSeconds(0.22f);
            ScareSound(bar, BoxTick(), 0.6f, 1f, 10f);
            yield return new WaitForSeconds(0.7f);
            ScareSound(bar, BoxTick(), 0.5f, 1f, 10f);
        }
        yield return new WaitForSeconds(Random.Range(2.6f, 3.6f));
        yield return SlideStool(parts, from, 0.2f, 0.32f, 0.45f, at);
        yield return new WaitForSeconds(0.8f);
        yield return SlideStool(parts, from, 0.32f, 0f, 0.7f, at);
        uneaseMoved.Clear();
        uneaseNote = Lang.T("취식대 의자가 혼자 빠졌다가 들어갔다. 누가 앉았다 간 것처럼.");
    }

    IEnumerator SlideStool(List<Transform> parts, List<Vector3> from, float a, float b, float sec, Vector3 at)
    {
        var s = ScareSound(at, FreezerSlideClip(), 0.55f, 1.2f, 14f);
        s.pitch = 0.8f * 0.7f / Mathf.Max(0.3f, sec);
        for (float t = 0f; t < sec; t += Time.deltaTime)
        {
            float k = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / sec));
            for (int i = 0; i < parts.Count; i++) if (parts[i] != null) parts[i].position = from[i] + Vector3.back * k;
            yield return null;
        }
        for (int i = 0; i < parts.Count; i++) if (parts[i] != null) parts[i].position = from[i] + Vector3.back * b;
    }

    // ------------------------------------------------------------ 바깥: 냉장고 문이 차례로

    bool CoolerWave(Camera cam, int level)
    {
        if (!outsideMode || darkScare != 0 || coolerWaving || fridgeDoors.Count < 4) return false;
        var eye = cam.transform.position;
        if (eye.z < StoreLayout.FrontZ + 0.5f || eye.z > 18f || eye.x > 4.2f || eye.x < -7f) return false;
        // 냉장고 줄 가운데가 유리 너머 화면 안에 있을 때
        for (int k = 2; k <= 4; k++)
            if (!OnScreen(cam, new Vector3(StoreLayout.FridgeFrontX, 1.2f, StoreLayout.FridgeDoorZ(k)), 0.04f, 0.04f)) return false;
        Run(CoolerWaveRun(level));
        LastScareNote = "out_cooler_wave@" + level + " eye " + eye.ToString("F1");
        return true;
    }

    // 바깥에서 매장을 보지 않고 있다: 유리 너머에서 냉장고 문이 한 번 쿵 (보러 오게)
    public bool UneaseCoolerCue()
    {
        var cam = Camera.main;
        if (cam == null || !outsideMode || fridgeDoors.Count == 0 || cam.transform.position.z < StoreLayout.FrontZ + 0.3f) return false;
        ScareSound(new Vector3(StoreLayout.FridgeFrontX, 1.2f, StoreLayout.FridgeDoorZ(5)), fridgeDoor != null ? fridgeDoor : LidThump(), 0.9f, 6f, 45f);
        StartCoroutine(CoolerThud(5, 1.4f));
        return true;
    }

    const float CoolerDim = 0.14f;

    // 문이 열린 만큼 안쪽의 찬 불빛이 앞 바닥으로 새어 나온다: 멀리서도 빛이 차례로 번지는 것이 보인다
    IEnumerator CoolerSpill()
    {
        var spill = new Dictionary<int, Light>();
        foreach (var k in fridgeDoors.Keys)
        {
            var go = new GameObject("Scare_CoolerSpill");
            scareProps.Add(go);
            go.transform.position = new Vector3(StoreLayout.FridgeFrontX - 0.4f, 1.15f, StoreLayout.FridgeDoorZ(k));
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.78f, 0.9f, 1f);
            l.range = 2.3f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            spill[k] = l;
        }
        while (coolerWaving)
        {
            foreach (var kv in spill) if (kv.Value != null && doorNow.ContainsKey(kv.Key)) kv.Value.intensity = 2.4f * Mathf.Clamp01(doorNow[kv.Key] / 60f);
            yield return null;
        }
        foreach (var kv in spill) if (kv.Value != null) { scareProps.Remove(kv.Value.gameObject); Destroy(kv.Value.gameObject); }
    }

    IEnumerator CoolerWaveRun(int level)
    {
        coolerWaving = true;
        Gaze(new Vector3(StoreLayout.FridgeFrontX, 1.2f, StoreLayout.FridgeDoorZ(3)), 2f, ScareGoing, 6.5f);
        // 매장 불이 힘없이 잦아들고 냉장고만 환하다 (유리 너머 멀리서도 문이 보이게). 바깥은 그대로
        darkScare = 2;
        ScareSound(new Vector3(0f, 2.2f, StoreLayout.FrontZ - 3f), BreakerClunk(), 0.7f, 4f, 45f);
        for (float k = 1f; k > CoolerDim; k -= Time.deltaTime * 0.8f) { StoreLightsFromOutside(k); yield return null; }
        StoreLightsFromOutside(CoolerDim);
        uneaseRuns.Add(StartCoroutine(CoolerSpill()));
        yield return new WaitForSeconds(0.9f);
        // 계산대 쪽 안에서부터 내 쪽(출입문)으로 하나씩 열린다
        for (int k = 0; k < fridgeDoors.Count; k++)
        {
            if (!fridgeDoors.ContainsKey(k)) continue;
            doorWant[k] = 74f;
            CoolerSound(k, 0.75f);
            yield return new WaitForSeconds(0.46f);
        }
        LastScareNote = "out_cooler_wave_open@" + level;
        yield return new WaitForSeconds(1.5f);
        for (int k = 0; k < fridgeDoors.Count; k++)
        {
            if (!fridgeDoors.ContainsKey(k)) continue;
            doorWant[k] = 0f;
            StartCoroutine(CoolerThud(k, 1.35f));
            yield return new WaitForSeconds(0.46f);
        }
        yield return new WaitForSeconds(1.9f);
        if (level >= 2)
        {
            // 2: 다 닫힌 뒤, 나와 가장 가까운 문 하나가 다시 천천히 열렸다 닫힌다
            int last = fridgeDoors.Count - 1;
            yield return new WaitForSeconds(1.1f);
            CoolerSound(last, 0.6f);
            for (float a = 0f; a < 52f; a += 26f * Time.deltaTime) { SetFridgeDoor(last, a); yield return null; }
            yield return new WaitForSeconds(1.8f);
            doorWant[last] = 0f;
            yield return CoolerThud(last, 1.2f);
            yield return new WaitForSeconds(0.6f);
        }
        yield return new WaitForSeconds(0.5f);
        for (float k = CoolerDim; k < 1f; k += Time.deltaTime * 1.4f) { StoreLightsFromOutside(k); yield return null; }
        StoreLightsFromOutside(1f);
        darkScare = 0;
        coolerWaving = false;
        uneaseNote = Lang.T("매장 냉장고 문이 하나씩 열렸다가 하나씩 닫혔다. 안엔 아무도 없다.");
    }

    void CoolerSound(int k, float volume)
    {
        if (fridgeDoor == null) return;
        // 유리 너머로도 또렷하게: 들리는 거리를 넓힌다
        ScareSound(new Vector3(StoreLayout.FridgeFrontX, 1.2f, StoreLayout.FridgeDoorZ(k)), fridgeDoor, volume, 4f, 40f);
    }

    IEnumerator CoolerThud(int k, float after)
    {
        yield return new WaitForSeconds(after);
        ScareSound(new Vector3(StoreLayout.FridgeFrontX, 1.2f, StoreLayout.FridgeDoorZ(k)), LidThump(), 0.7f, 4f, 40f).pitch = 1.1f;
    }

    // ------------------------------------------------------------ 바깥: 파라솔 의자

    // 의자가 보는 쪽: 축 보정(x 축 둘레 -90°)까지 들어 있는 회전이라 모델의 아래(-y)가 앞이 된다 (StoreParasol 의 배치)
    static Vector3 ChairFront(Transform t) { return FlatDir(t.rotation * Vector3.down); }

    bool ChairTurn(int level)
    {
        if (!outsideMode) return false;
        var chairs = new List<Transform>();
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>()) if (t.name == "Prop_ParasolChair") chairs.Add(t);
        if (chairs.Count == 0) return false;
        foreach (var t in chairs) uneaseTurned.Add(new KeyValuePair<Transform, Quaternion>(t, t.rotation));
        uneaseRuns.Add(StartCoroutine(ChairTurnRun(chairs, level)));
        LastScareNote = "out_chair_turn@" + level;
        return true;
    }

    // 안 보는 사이마다 나를 향해 돌아앉는다. 보고 있는 동안은 그냥 의자다. 세 번째로 볼 때 알아챈다
    IEnumerator ChairTurnRun(List<Transform> chairs, int level)
    {
        var first = new Dictionary<Transform, Quaternion>();
        foreach (var t in chairs) first[t] = t.rotation;
        var unseen = new float[chairs.Count];
        int looks = 0;
        bool wasSeen = false, told = false;
        yield return new WaitForSeconds(6f);
        while (true)
        {
            var cam = Camera.main;
            if (cam == null) yield break;
            bool anySeen = false, turnedSeen = false;
            for (int i = 0; i < chairs.Count; i++)
            {
                var t = chairs[i];
                if (t == null) continue;
                var mid = t.position + Vector3.up * 0.45f;
                float d = Flat(cam.transform.position, mid);
                bool seen = OnScreen(cam, mid, -0.04f, -0.04f) && d < 22f;
                unseen[i] = seen ? 0f : unseen[i] + Time.deltaTime;
                if (seen && d < 9f) { anySeen = true; if (Quaternion.Angle(t.rotation, first[t]) > 20f) turnedSeen = true; }
                // 1: 매장을 보던 의자 하나만 / 2: 둘 다
                if (unseen[i] > 1.2f && (level >= 2 || i == 0))
                {
                    float turn = Vector3.SignedAngle(ChairFront(t), FlatDir(cam.transform.position - t.position), Vector3.up);
                    if (Mathf.Abs(turn) > 4f) t.rotation = Quaternion.AngleAxis(turn, Vector3.up) * t.rotation;
                }
            }
            if (anySeen && turnedSeen && !wasSeen) { looks++; LastScareNote = "out_chair_seen " + looks; }
            wasSeen = anySeen;
            if (looks >= 2 && !told && !anySeen)
            {
                told = true;
                uneaseNote = level >= 2
                    ? Lang.T("파라솔 의자 둘이 볼 때마다 나를 향해 있다. 바람은 없다.")
                    : Lang.T("파라솔 의자가 볼 때마다 나를 향해 있다. 바람은 없다.");
            }
            yield return null;
        }
    }

    // ------------------------------------------------------------ 바깥: 숨 쉬는 쓰레기봉투

    bool TrashBreath(Camera cam, int level)
    {
        if (!outsideMode || anomalies.ContainsKey("out_lying_figure")) return false;
        var eye = cam.transform.position;
        foreach (var pile in OutsideLayout.TrashPiles)
        {
            float d = Flat(eye, pile);
            if (d < 2.6f || d > 6.2f || !OnScreen(cam, pile + Vector3.up * 0.35f, 0.12f, 0.05f)) continue;
            Transform bag = null;
            float best = 1.2f;
            foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
                if (t.name == "Prop_Trash" && Flat(t.position, pile) < best && LineClear(eye, t.position + Vector3.up * 0.5f, 0.6f)) { best = Flat(t.position, pile); bag = t; }
            if (bag == null) continue;
            uneaseScaled.Add(new KeyValuePair<Transform, Vector3>(bag, bag.localScale));
            Run(TrashBreathRun(bag, level));
            LastScareNote = "out_trash_breath@" + level + " d=" + d.ToString("F1");
            return true;
        }
        return false;
    }

    IEnumerator TrashBreathRun(Transform bag, int level)
    {
        var size = bag.localScale;
        var at = bag.position + Vector3.up * 0.35f;
        float amp = level >= 2 ? 1.25f : 1f, puff = 0f, phase = 0f;
        int lastHalf = -1;
        bool near = false;
        Gaze(at, 4.2f);   // 한 번 부풀었다 꺼지는 동안
        for (float end = Time.time + 22f; Time.time < end && bag != null;)
        {
            var cam = Camera.main;
            if (cam != null && Flat(cam.transform.position, at) < 1.9f) { near = true; break; }
            // 들이쉬고 1.5초, 내쉬고 2.1초
            phase += Time.deltaTime;
            if (phase > 7.2f) LetGo();
            float cyc = phase % 3.6f;
            bool inhale = cyc < 1.5f;
            puff = inhale ? Mathf.SmoothStep(0f, 1f, cyc / 1.5f) : 1f - Mathf.SmoothStep(0f, 1f, (cyc - 1.5f) / 2.1f);
            Puff(bag, size, amp, puff);
            int half = (int)(phase / 3.6f) * 2 + (inhale ? 0 : 1);
            if (half != lastHalf)
            {
                lastHalf = half;
                ScareSound(at, Rustle(inhale ? 1 : 2), 0.3f, 1.2f, 10f).pitch = inhale ? 0.85f : 0.72f;
            }
            yield return null;
        }
        if (bag == null) yield break;
        if (near)
        {
            // 다가가자 부푼 채로 멈춘다 (숨을 참는다) … 그리고 길게 꺼진다
            float was = puff;
            for (float t = 0f; t < 0.18f; t += Time.deltaTime) { Puff(bag, size, amp, Mathf.Lerp(was, 0.85f, t / 0.18f)); yield return null; }
            yield return new WaitForSeconds(2.8f);
            ScareSound(at, Rustle(2), 0.4f, 1.2f, 10f).pitch = 0.6f;
            for (float t = 0f; t < 2.6f && bag != null; t += Time.deltaTime) { Puff(bag, size, amp, 0.85f * (1f - Mathf.SmoothStep(0f, 1f, t / 2.6f))); yield return null; }
        }
        if (bag != null) bag.localScale = size;
        uneaseNote = near
            ? Lang.T("쓰레기봉투가 숨 쉬듯 부풀었다 꺼졌다. 다가가자 숨을 참았다.")
            : Lang.T("골목 쓰레기봉투가 숨 쉬듯 부풀었다 꺼졌다.");
    }

    // 위로 13%, 옆으로 5% 부푼다. 위가 모델의 어느 축인지는 놓인 방향으로 (FBX 축 보정으로 y 가 아니다)
    static void Puff(Transform bag, Vector3 size, float amp, float k)
    {
        if (bag == null) return;
        var up = Quaternion.Inverse(bag.rotation) * Vector3.up;
        bag.localScale = Vector3.Scale(size, new Vector3(Swell(up.x, amp * k), Swell(up.y, amp * k), Swell(up.z, amp * k)));
    }

    static float Swell(float axis, float k) { return 1f + k * Mathf.Lerp(0.05f, 0.13f, axis * axis); }
}
