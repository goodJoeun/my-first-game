using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 위험도에 따라 매장이 변한다 (PLAN_NEXT 작은 수정, GameController 가 날마다·판단마다 SetRiskAmbience 를 부른다).
// 형광등은 건드리지 않는다 (순찰의 '꺼진 형광등'·계산대 그림자 단서와 부딪힌다).
//  창밖: 위험도 3·5·7·9 에서 하나씩 늘어나는 잿빛 사람 (RunRules.RiskWatchers). 매장 불빛이 닿는 유리 바로 밖,
//        계산대에서 가운데 통로 끝으로 보이는 자리에 서서 매장(계산대)을 본다(길 건너편은 계산대에서 새카맣게 보여 쓰지 않는다).
//        처음에는 정해진 차례의 자리에 서고(넷째는 출입문 바로 옆 유리), 한자리에 오래 있지 않는다:
//        RunRules.WatcherStay* 초쯤 보다가 떠나고(보고 있으면 인도를 따라 걸어 나가고, 안 보면 사라진다),
//        WatcherAway* 초 뒤 다른 자리로 다시 온다. 다시 올 때는 위험도가 높을수록 유리에 바짝 붙은 자리를 고른다.
//        보고 있는 자리에는 새로 서지 않는다(20초가 넘으면 선다). 걸을 때 발소리가 없다(손님 발소리 단서와 헷갈리지 않게).
//        계산대 일을 하는 동안만 있고 순찰·출근길·아침에는 없다. 손님이 아니고 단서도 아니다(판단과 상관없다).
//  냉장고 소리: 위험도 3부터 한 단계마다 낮고 크고 멀리까지 들린다. 7부터 가끔 뚝 끊겼다가 다시 돈다.
//  그 밖의 안팎 효과(유리의 김·입김·냉장고 불·화면·심장 소리)는 StoreWorld.RiskSigns.cs. 위쪽 위험도 칸은 12-10 에 뺐다.
public partial class StoreWorld
{
    // 계산대에서 보면 손님 몸(가운데)에 가리지 않게 비켜 선다. 손님이 걷는 인도 줄(z 11.75~)·파라솔 탁자·
    // 돌려보낸 미믹이 서는 창가(StoreLayout.WindowSpot)·출입문 앞(x -0.9~0.9)과 겹치지 않는다.
    // 앞의 넷이 처음 서는 차례, 뒤의 셋은 다시 올 때만 쓴다. near: 유리에 바짝 붙은 자리.
    static readonly Vector3[] WatcherSpots =
    {
        new Vector3(-1.95f, 0, 11.4f), new Vector3(1.15f, 0, 10.5f),
        new Vector3(-2.95f, 0, 11.3f), new Vector3(-1.15f, 0, 10.55f),
        new Vector3(-4.35f, 0, 11.25f), new Vector3(-2.25f, 0, 10.42f), new Vector3(1.05f, 0, 11.5f),
    };
    static readonly bool[] WatcherNear = { false, true, false, true, false, true, false };
    static readonly Color WatcherColor = new Color(0.22f, 0.23f, 0.27f);   // 밤 유리 너머에서도 보이게 잿빛

    class Watcher
    {
        public GameObject go;
        public Transform body;
        public ProceduralWalk walk;
        public int spot;
        public float leaveAt;
        public bool leaving;
        public Renderer breath;          // 유리에 닿는 입김 (StoreWorld.RiskSigns.cs)
        public bool breathOff;           // 유리에서 멀어 입김이 닿지 않는다
        public float breathT0, breathPeriod, breathFade;
    }

    readonly List<Watcher> watchers = new List<Watcher>();
    readonly List<float> watchersAway = new List<float>();   // 떠난 사람이 다시 올 때
    int watchersWanted, ambienceRisk, watcherLastLeft = -1;
    float watcherPendingSince = -1f;
    readonly Dictionary<AudioSource, Vector2> humBase = new Dictionary<AudioSource, Vector2>();   // (볼륨, 들리는 거리)
    float humCutUntil, humNextCut;

    // 지금 창밖에 서 있는 수 (걸어 나가는 중인 것은 빼고)
    public int WatcherCount
    {
        get
        {
            watchers.RemoveAll(w => w.go == null);
            int n = 0;
            foreach (var w in watchers) if (!w.leaving) n++;
            return n;
        }
    }

    // 봇용: 창밖 사람들의 자리
    public string WatcherDebug()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var w in watchers) if (w.go != null) sb.Append(" #" + w.spot + (w.leaving ? "(leaving)" : "") + "@" + WatcherPos(w).ToString("F1") + " leave=" + (w.leaveAt - Time.time).ToString("F0"));
        sb.Append(" away=" + watchersAway.Count);
        return sb.ToString();
    }

    // 봇·검사용: 서 있는 사람 모두 곧 떠나게 한다
    public void WatchersLeaveSoon(float after)
    {
        foreach (var w in watchers) if (!w.leaving) w.leaveAt = Time.time + after;
    }

    // risk: 지금 위험도, counterWork: 계산대 일을 하는 중인지 (아니면 창밖 사람을 곧바로 치운다)
    public void SetRiskAmbience(int risk, bool counterWork)
    {
        ambienceRisk = risk;
        riskCounter = counterWork;
        watchersWanted = counterWork ? Mathf.Min(RunRules.RiskWatchers(risk), 4) : 0;
    }

    public void ClearWatchers()
    {
        foreach (var w in watchers) if (w.go != null) Destroy(w.go);
        watchers.Clear();
        watchersAway.Clear();
        watcherPendingSince = -1f;
    }

    // Update 에서
    void UpdateRiskAmbience()
    {
        watchers.RemoveAll(w => w.go == null);
        if (watchersWanted == 0) { if (watchers.Count > 0 || watchersAway.Count > 0) ClearWatchers(); }
        else
        {
            // 오래 본 사람은 떠난다
            foreach (var w in watchers)
                if (!w.leaving && Time.time >= w.leaveAt) WatcherLeave(w);
            int standing = WatcherCount;
            int total = standing + watchersAway.Count;
            if (total > watchersWanted)
            {
                // 위험도가 내려가면: 떠나 있는 사람부터 안 돌아오게, 그다음 안 볼 때 하나씩 사라진다
                if (watchersAway.Count > 0) watchersAway.RemoveAt(watchersAway.Count - 1);
                else
                {
                    var last = watchers.FindLast(w => !w.leaving);
                    if (last != null && (!WatcherInView(WatcherPos(last)) || PendingLong())) { Destroy(last.go); watchers.Remove(last); watcherPendingSince = -1f; }
                }
            }
            else
            {
                // 떠났던 사람이 다시 온다: 방금 떠난 자리가 아닌 다른 자리로
                int due = watchersAway.FindIndex(t => Time.time >= t);
                if (due >= 0)
                {
                    int spot = ReturnSpot();
                    if (spot >= 0 && (!WatcherInView(WatcherSpots[spot]) || PendingLong()))
                    {
                        watchersAway.RemoveAt(due);
                        SpawnWatcher(spot);
                        watcherPendingSince = -1f;
                    }
                }
                else if (total < watchersWanted)
                {
                    // 처음 서는 사람: 정해진 차례의 빈자리 (방금 누가 떠난 자리는 건너뛴다)
                    int spot = -1;
                    for (int i = 0; i < 4 && spot < 0; i++) if (!SpotTaken(i) && i != watcherLastLeft) spot = i;
                    if (spot < 0) spot = ReturnSpot();
                    if (spot >= 0 && (!WatcherInView(WatcherSpots[spot]) || PendingLong())) { SpawnWatcher(spot); watcherPendingSince = -1f; }
                }
                else watcherPendingSince = -1f;
            }
        }
        UpdateFridgeHum();
        UpdateRiskSigns();   // 유리의 김·입김·냉장고 불·화면·심장 소리 (StoreWorld.RiskSigns.cs)
    }

    // 보고 있어서 미루기 시작한 지 20초가 넘었는지
    bool PendingLong()
    {
        if (watcherPendingSince < 0f) watcherPendingSince = Time.time;
        return Time.time - watcherPendingSince > 20f;
    }

    bool SpotTaken(int i)
    {
        foreach (var w in watchers)
            if (w.go != null && (w.spot == i || Flat(WatcherPos(w), WatcherSpots[i]) < 0.8f)) return true;
        return false;
    }

    static Vector3 WatcherPos(Watcher w) { return w.body != null ? w.body.position : WatcherSpots[w.spot]; }

    // 다시 올 자리: 비어 있고 방금 떠난 자리가 아닌 곳. 위험도가 높을수록 유리에 바짝 붙은 자리.
    int ReturnSpot()
    {
        var free = new List<int>();
        for (int i = 0; i < WatcherSpots.Length; i++) if (!SpotTaken(i) && i != watcherLastLeft) free.Add(i);
        if (free.Count == 0) for (int i = 0; i < WatcherSpots.Length; i++) if (!SpotTaken(i)) free.Add(i);
        if (free.Count == 0) return -1;
        bool wantNear = Random.value < Mathf.Clamp01((ambienceRisk - 3) / 7f) + 0.25f;
        var near = free.FindAll(i => WatcherNear[i] == wantNear);
        var from = near.Count > 0 ? near : free;
        return from[Random.Range(0, from.Count)];
    }

    bool WatcherInView(Vector3 spot)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var v = cam.WorldToViewportPoint(spot + Vector3.up * 1.2f);
        return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    void SpawnWatcher(int i)
    {
        var spot = WatcherSpots[i];
        var root = new GameObject("RiskWatcher_" + i);
        var to = new Vector3(0, 0, -0.9f) - spot;   // 계산대(점원) 쪽을 본다
        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + Random.Range(-6f, 6f);
        var body = Figure(root.transform, spot, yaw, WatcherColor, 0);
        var w = new Watcher
        {
            go = root, body = body, spot = i,
            walk = root.GetComponentInChildren<ProceduralWalk>(true),
            leaveAt = Time.time + Random.Range(RunRules.WatcherStayMin, RunRules.WatcherStayMax),
        };
        watchers.Add(w);
    }

    // 떠난다: 보고 있으면 인도를 따라 걸어 나가고, 안 보면 그냥 없다
    void WatcherLeave(Watcher w)
    {
        w.leaving = true;
        watcherLastLeft = w.spot;
        watchersAway.Add(Time.time + Random.Range(RunRules.WatcherAwayMin, RunRules.WatcherAwayMax));
        var pos = WatcherPos(w);
        if (!WatcherInView(pos) || w.body == null) { Destroy(w.go); return; }
        // 왼쪽 자리는 왼쪽 옆 건물 쪽으로, 오른쪽 자리는 파라솔 뒤 인도로 돌아 오른쪽으로
        var path = new List<Vector3>();
        if (pos.x < 0.5f) { path.Add(new Vector3(pos.x - 0.6f, 0, 11.45f)); path.Add(new Vector3(OutsideLayout.LeftEnd + 0.5f, 0, 11.6f)); }
        else { path.Add(new Vector3(pos.x + 0.2f, 0, 12.35f)); path.Add(new Vector3(OutsideLayout.RightEnd - 1f, 0, 12.4f)); }
        StartCoroutine(WatcherWalkAway(w, path));
    }

    // 발소리 없이 천천히 걸어 나간다 (손님 Walk 는 발소리를 내서 쓰지 않는다)
    IEnumerator WatcherWalkAway(Watcher w, List<Vector3> path)
    {
        yield return new WaitForSeconds(Random.Range(0.2f, 0.9f));
        if (w.go == null || w.body == null) yield break;
        if (w.walk != null) { w.walk.enabled = true; w.walk.speed = 0f; }
        float speed = 0f, top = Random.Range(0.85f, 1.1f);
        foreach (var target in path)
        {
            while (w.go != null && w.body != null)
            {
                var to = target - w.body.position;
                to.y = 0;
                if (to.magnitude < 0.08f) break;
                speed = Mathf.MoveTowards(speed, top, 1.6f * Time.deltaTime);
                if (w.walk != null) w.walk.speed = speed;
                var want = Quaternion.LookRotation(to.normalized);
                w.body.rotation = Quaternion.RotateTowards(w.body.rotation, want, 160f * Time.deltaTime);
                // 몸이 돌아간 만큼만 나아간다 (제자리에서 미끄러지지 않게)
                float face = Mathf.Clamp01(Vector3.Dot(w.body.forward, to.normalized));
                w.body.position += to.normalized * Mathf.Min(to.magnitude, speed * face * Time.deltaTime);
                yield return null;
            }
        }
        if (w.go != null) Destroy(w.go);
    }

    void UpdateFridgeHum()
    {
        int steps = Mathf.Clamp(ambienceRisk - 2, 0, 7);
        if (ambienceRisk >= 7 && Time.time >= humNextCut)
        {
            humCutUntil = Time.time + Random.Range(1.2f, 2.6f);
            humNextCut = humCutUntil + Random.Range(16f, 32f);
        }
        bool cut = ambienceRisk >= 7 && Time.time < humCutUntil;
        humCut = cut;
        foreach (var h in hums)
        {
            if (h == null || h.clip == null || !h.clip.name.Contains("fridge")) continue;
            Vector2 b;
            if (!humBase.TryGetValue(h, out b)) humBase[h] = b = new Vector2(h.volume, h.maxDistance);
            float vol = cut ? 0f : b.x * (1f + 0.12f * steps);
            h.volume = Mathf.MoveTowards(h.volume, vol, Time.deltaTime * (cut ? 3f : 0.5f));   // 끊길 땐 뚝, 돌아올 땐 천천히
            h.pitch = Mathf.MoveTowards(h.pitch, 1f - 0.03f * steps, Time.deltaTime * 0.1f);
            h.maxDistance = b.y + 1.1f * steps;   // 계산대까지 들린다
        }
    }
}
