using System.Collections.Generic;
using UnityEngine;

// 순찰 위협의 3D 쪽 (GameController.Threat.cs, 수칙 R10).
//  등 뒤의 형체: 새카만 사람 하나가 매장 통로 자리(StalkerSpots)를 건너 다가온다. 화면에 보이는 동안은 움직이지 않고,
//   안 보는 동안 StalkerStepSec 마다 한 자리씩(보이지 않는 자리로만) 옮기며 그때마다 끌리는 발소리를 낸다.
//   3.4m 안까지 오면 내 바로 등 뒤로 오고, 거기서 StalkerCatchSec 동안 돌아보지 않으면 붙잡는다.
//   잡무를 하는 동안(돌아볼 수 없을 때)에는 통로를 건너오기만 하고 등 뒤로 오거나 붙잡지는 않는다.
//   신고 판정은 이상현상과 같다(kind "stalker", 조준 보조 이름 '사람').
//  계산대 호출벨: 계산대 위에서 '띵' (몇 번 울릴지 정한다). 소리가 나는 쪽으로 돌아가면 된다.
public partial class StoreWorld
{
    Transform stalker;
    float stalkerMoveAt, stalkerUnseen;
    bool stalkerCaught, stalkerClose;
    readonly List<Vector3> stalkerSpots = new List<Vector3>();
    AudioClip deskBell, catchHit;

    const float StalkerStepSec = 2.2f;   // 안 보는 동안 이만큼마다 한 자리씩
    const float StalkerStepMax = 3.2f;   // 한 번에 건너는 거리 (매장 끝에서 등 뒤까지 네댓 번, 10초 남짓)
    const float StalkerCatchSec = 0.9f;  // 바로 등 뒤에서 이만큼 안 보면 붙잡는다
    const float StalkerNearSec = 3.4f;   // 이만큼 가까우면 다음엔 바로 등 뒤로
    static readonly Color StalkerColor = new Color(0.05f, 0.05f, 0.06f);

    public bool StalkerActive { get { return stalker != null; } }
    public Vector3 StalkerPosition { get { return stalker != null ? stalker.position : Vector3.zero; } }

    // 매장 통로 자리: 세로 통로 셋 × 6, 계산대 앞·출입문 앞 가로 통로, 워크인 안. 막힌 자리는 뺀다.
    void BuildStalkerSpots()
    {
        stalkerSpots.Clear();
        var raw = new List<Vector3>();
        float[] xs = { StoreLayout.LeftAisleX, 0f, StoreLayout.RightAisleX };
        float[] zs = { 2.0f, 3.4f, 4.8f, 6.2f, 7.6f, 9.0f };
        foreach (var x in xs) foreach (var z in zs) raw.Add(new Vector3(x, 0, z));
        raw.Add(new Vector3(-2.4f, 0, 1.9f)); raw.Add(new Vector3(2.4f, 0, 1.9f));
        raw.Add(new Vector3(-1.1f, 0, 9.1f)); raw.Add(new Vector3(1.2f, 0, 8.3f)); raw.Add(new Vector3(2.4f, 0, 8.7f));
        foreach (var z in new[] { 1.3f, 2.9f, 4.5f, 6.1f, 7.7f }) raw.Add(new Vector3((StoreLayout.HalfWidth + StoreLayout.WalkInInnerX) / 2f, 0, z));
        foreach (var p in raw) if (SpotFree(p)) stalkerSpots.Add(p);
    }

    // 사람 하나 설 자리가 비었는지 (충돌체 기준, 걷기용 충돌체·판정 영역은 빼고)
    bool SpotFree(Vector3 p)
    {
        foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.35f, p + Vector3.up * 1.55f, 0.24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (c != walker) return false;
        if (StoreLayout.InWalkIn(p)) return true;
        return Mathf.Abs(p.x) < StoreLayout.HalfWidth - 0.3f && p.z > StoreLayout.BackZ + 0.3f && p.z < StoreLayout.FrontZ - 0.3f;
    }

    // 두 자리 사이가 트였는지 (몸통 높이)
    bool StalkerClear(Vector3 a, Vector3 b)
    {
        var from = a + Vector3.up * 1.1f;
        var dir = (b - a);
        float len = dir.magnitude;
        if (len < 0.01f) return true;
        foreach (var h in Physics.RaycastAll(from, dir / len, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (h.collider != walker) return false;
        return true;
    }

    // 그 자리에 선 사람이 지금 화면에 보이는지 (머리나 몸통이 화면 안에 있고 가리는 것이 없으면)
    bool StalkerSeen(Vector3 pos)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var from = cam.transform.position;
        for (int i = 0; i < 2; i++)
        {
            var p = pos + Vector3.up * (i == 0 ? 1.55f : 1.0f);
            var v = cam.WorldToViewportPoint(p);
            if (v.z <= 0.1f || v.x < -0.03f || v.x > 1.03f || v.y < -0.05f || v.y > 1.05f) continue;
            var dir = p - from;
            float len = dir.magnitude;
            bool blocked = false;
            foreach (var h in Physics.RaycastAll(from, dir / len, len - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (h.collider != walker) { blocked = true; break; }
            if (!blocked) return true;
        }
        return false;
    }

    static float FlatDist(Vector3 v) { v.y = 0; return v.magnitude; }

    // 형체를 세운다: 플레이어에게서 가장 먼, 보이지 않는 자리 (5m 넘게). 세울 자리가 없으면 false.
    public bool BeginStalker(int day)
    {
        EndStalker();
        Deactivate(RunRules.StalkerKind);
        var main = Camera.main;
        if (main == null || !patrolling || outsideMode) return false;
        if (stalkerSpots.Count == 0) BuildStalkerSpots();
        var me = main.transform.position;
        float bestD = -1f;
        var best = Vector3.zero;
        foreach (var s in stalkerSpots)
        {
            float d = FlatDist(s - me);
            if (d > bestD && d >= 5f && !StalkerSeen(s)) { bestD = d; best = s; }
        }
        if (bestD < 0f) return false;

        var a = new Anomaly();
        anomalies[RunRules.StalkerKind] = a;
        var root = new GameObject("Anomaly_" + RunRules.StalkerKind).transform;
        root.position = best;
        a.spawned.Add(root.gameObject);
        Figure(root, best, 0f, StalkerColor, 0);
        Target(RunRules.StalkerKind, a, root, best + new Vector3(0, 0.95f, 0), new Vector3(0.8f, 1.9f, 0.8f), Lang.T("사람"));
        stalker = root;
        StalkerDimAt(best);   // 그 통로의 형광등이 낮아진다 (StoreWorld.StalkerDim.cs)
        FaceStalker(me);
        where[RunRules.StalkerKind] = Area(best);
        stalkerMoveAt = Time.time + StalkerStepSec;
        stalkerUnseen = 0f;
        stalkerClose = stalkerCaught = false;
        return true;
    }

    // 순찰이 끝날 때 (남아 있으면 EndPatrol 이 놓친 이상현상으로 치운다)
    public void EndStalker()
    {
        StalkerDimClear();
        stalker = null;
        stalkerClose = false;
    }

    // 붙잡혔으면 한 번 true (GameController 가 위험도를 더한다)
    public bool TakeStalkerCatch()
    {
        if (!stalkerCaught) return false;
        stalkerCaught = false;
        return true;
    }

    void FaceStalker(Vector3 me)
    {
        var d = me - stalker.position;
        d.y = 0;
        if (d.sqrMagnitude > 0.01f) stalker.rotation = Quaternion.LookRotation(d);
    }

    void MoveStalker(Vector3 to, Vector3 me)
    {
        stalker.position = to;
        StalkerDimAt(to);
        FaceStalker(me);
        where[RunRules.StalkerKind] = Area(to);
        PlayFoot("shuffle", to, stalkerClose ? 0.5f : 0.36f);   // 질질 끌리는 발소리: 돌아볼 단서
    }

    // UpdatePatrol 에서
    void UpdateStalker()
    {
        if (stalker == null) return;
        var main = Camera.main;
        if (main == null) return;
        var me = main.transform.position;
        var pos = stalker.position;
        if (StalkerSeen(pos))
        {
            stalkerUnseen = 0f;
            stalkerMoveAt = Mathf.Max(stalkerMoveAt, Time.time + StalkerStepSec);   // 눈을 떼고 한 박자 뒤에 움직인다
            return;
        }
        stalkerUnseen += Time.deltaTime;
        float dist = FlatDist(pos - me);
        if (stalkerClose)
        {
            if (dist > 2.2f) stalkerClose = false;   // 멀어졌다: 다시 통로를 건너온다
            else
            {
                // 잡무를 하는 중(돌아볼 수 없을 때)에는 붙잡지 않는다. 손을 떼면 그때부터 센다.
                if (!patrolInput) stalkerUnseen = 0f;
                else if (stalkerUnseen >= StalkerCatchSec) CatchByStalker();
                return;
            }
        }
        if (Time.time < stalkerMoveAt) return;
        stalkerMoveAt = Time.time + StalkerStepSec * Random.Range(0.85f, 1.15f);

        // 가까우면 바로 등 뒤로
        var back = main.transform.forward;
        back.y = 0;
        var behind = new Vector3(me.x, 0, me.z) - back.normalized * 0.95f;
        if (patrolInput && dist <= StalkerNearSec && StalkerClear(pos, behind) && SpotFree(behind) && !StalkerSeen(behind))
        {
            stalkerClose = true;
            stalkerUnseen = 0f;
            MoveStalker(behind, me);
            return;
        }
        // 아니면 더 가까운 통로 자리로 (지금 자리에서 StalkerStepMax 안, 보이지 않는 곳)
        float nd = dist - 0.8f;
        bool found = false;
        var next = Vector3.zero;
        foreach (var s in stalkerSpots)
        {
            float d = FlatDist(s - me);
            if (d < nd && d >= 1.6f && FlatDist(s - pos) <= StalkerStepMax && !StalkerSeen(s)) { nd = d; next = s; found = true; }
        }
        if (found) MoveStalker(next, me);
    }

    // 붙잡았다: 그 모습은 잡히는 장면(어깨 너머로 얼굴을 들이댄다, StoreWorld.Catch.cs)이 가져가고, 이상현상은 치운다
    void CatchByStalker()
    {
        stalkerCaught = true;
        if (catchHit == null) catchHit = CatchHitClip();
        audioSource.PlayOneShot(catchHit, 0.9f);
        var fig = stalker;
        Anomaly a;
        if (fig != null && anomalies.TryGetValue(RunRules.StalkerKind, out a)) a.spawned.Remove(fig.gameObject);
        Deactivate(RunRules.StalkerKind);
        where.Remove(RunRules.StalkerKind);
        stalker = null;
        stalkerClose = false;
        BeginCatchScene(fig, true);
    }

    // 계산대 호출벨: times 번 '띵'
    public void CounterBell(int times)
    {
        if (deskBell == null) deskBell = DeskBellClip();
        var at = new Vector3(0.35f, 1.02f, 0.15f);
        for (int i = 0; i < times; i++)
        {
            var go = new GameObject("DeskBell");
            go.transform.position = at;
            var s = Mix.Route(go.AddComponent<AudioSource>(), Mix.Kind.Sfx);
            s.clip = deskBell;
            s.spatialBlend = 0.85f;
            s.minDistance = 2.5f;
            s.maxDistance = 30f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.volume = 0.75f;
            s.pitch = 1f + (i % 2) * 0.004f;
            s.PlayDelayed(i * 0.24f);
            Destroy(go, deskBell.length + i * 0.24f + 0.2f);
        }
    }

    // 손으로 누르는 은색 호출벨: 높은 기본음과 어긋난 배음 둘, 짧은 '딱'
    static AudioClip DeskBellClip()
    {
        var rec = Recorded("desk_bell");
        if (rec != null) return rec;
        const int rate = 44100;
        int n = (int)(rate * 1.9f);
        var data = new float[n];
        var rng = new System.Random(7);
        const float f = 2093f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 1.9f)
                    + 0.45f * Mathf.Sin(2 * Mathf.PI * f * 2.32f * t) * Mathf.Exp(-t * 3.4f)
                    + 0.22f * Mathf.Sin(2 * Mathf.PI * f * 4.07f * t) * Mathf.Exp(-t * 7f);
            if (t < 0.006f) s += (float)(rng.NextDouble() * 2 - 1) * (1f - t / 0.006f) * 0.8f;
            data[i] = s * 0.42f * Mathf.Clamp01(t / 0.0015f);
        }
        var clip = AudioClip.Create("desk_bell", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 붙잡힐 때: 낮은 쿵과 숨 같은 잡음
    static AudioClip CatchHitClip()
    {
        var rec = Recorded("stalker_catch");
        if (rec != null) return rec;
        const int rate = 44100;
        int n = (int)(rate * 1.2f);
        var data = new float[n];
        var rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float thump = Mathf.Sin(2 * Mathf.PI * (44f + 30f * Mathf.Exp(-t * 18f)) * t) * Mathf.Exp(-t * 5f);
            lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.08f;   // 낮게 거른 잡음 (숨)
            float breath = lp * 2.4f * Mathf.Exp(-t * 2.6f) * Mathf.Clamp01(t / 0.04f);
            data[i] = Mathf.Clamp(thump * 0.85f + breath, -1f, 1f);
        }
        var clip = AudioClip.Create("stalker_catch", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
