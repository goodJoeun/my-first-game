using System.Collections.Generic;
using UnityEngine;

// 위험도에 따라 매장이 변한다 (PLAN_NEXT 작은 수정, GameController 가 날마다·판단마다 SetRiskAmbience 를 부른다).
// 형광등은 건드리지 않는다 (순찰의 '꺼진 형광등'·계산대 그림자 단서와 부딪힌다).
//  창밖: 위험도 3·5·7·9 에서 하나씩 늘어나는 잿빛 사람 (RunRules.RiskWatchers). 매장 불빛이 닿는 유리 바로 밖,
//        계산대에서 가운데 통로 끝으로 보이는 자리에 서서 매장을 보고 가만히 있다(길 건너편은 계산대에서 새카맣게 보여 쓰지 않는다).
//        넷째는 출입문 바로 옆 유리에 붙어 선다.
//        보고 있는 자리에는 새로 서지 않는다(20초가 넘으면 선다).
//        계산대 일을 하는 동안만 있고 순찰·출근길·아침에는 없다. 손님이 아니고 단서도 아니다(판단과 상관없다).
//  냉장고 소리: 위험도 3부터 한 단계마다 낮고 크고 멀리까지 들린다. 7부터 가끔 뚝 끊겼다가 다시 돈다.
public partial class StoreWorld
{
    // 계산대에서 보면 손님 몸(가운데)에 가리지 않게 비켜 선다. 손님이 걷는 인도 줄(z 11.75~)·파라솔 탁자·
    // 돌려보낸 미믹이 서는 창가(StoreLayout.WindowSpot)와 겹치지 않는다.
    static readonly Vector3[] WatcherSpots =
    {
        new Vector3(-1.95f, 0, 11.4f), new Vector3(1.15f, 0, 10.5f),
        new Vector3(-2.95f, 0, 11.3f), new Vector3(-1.15f, 0, 10.55f),
    };
    static readonly Color WatcherColor = new Color(0.22f, 0.23f, 0.27f);   // 밤 유리 너머에서도 보이게 잿빛

    readonly List<GameObject> watchers = new List<GameObject>();
    int watchersWanted, ambienceRisk;
    float watcherPendingSince = -1f;
    readonly Dictionary<AudioSource, Vector2> humBase = new Dictionary<AudioSource, Vector2>();   // (볼륨, 들리는 거리)
    float humCutUntil, humNextCut;

    public int WatcherCount { get { watchers.RemoveAll(w => w == null); return watchers.Count; } }

    // risk: 지금 위험도, counterWork: 계산대 일을 하는 중인지 (아니면 창밖 사람을 곧바로 치운다)
    public void SetRiskAmbience(int risk, bool counterWork)
    {
        ambienceRisk = risk;
        watchersWanted = counterWork ? Mathf.Min(RunRules.RiskWatchers(risk), WatcherSpots.Length) : 0;
    }

    public void ClearWatchers()
    {
        foreach (var w in watchers) if (w != null) Destroy(w);
        watchers.Clear();
        watcherPendingSince = -1f;
    }

    // Update 에서
    void UpdateRiskAmbience()
    {
        watchers.RemoveAll(w => w == null);
        if (watchersWanted == 0) { if (watchers.Count > 0) ClearWatchers(); }
        else if (watchers.Count != watchersWanted)
        {
            if (watcherPendingSince < 0f) watcherPendingSince = Time.time;
            bool add = watchers.Count < watchersWanted;
            var spot = add ? WatcherSpots[watchers.Count] : watchers[watchers.Count - 1].transform.position;
            if (!WatcherInView(spot) || Time.time - watcherPendingSince > 20f)
            {
                if (add) SpawnWatcher(watchers.Count);
                else { Destroy(watchers[watchers.Count - 1]); watchers.RemoveAt(watchers.Count - 1); }
                watcherPendingSince = -1f;
            }
        }
        else watcherPendingSince = -1f;
        UpdateFridgeHum();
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
        var to = new Vector3(0, 0, StoreLayout.FrontZ) - spot;
        float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        Figure(root.transform, spot, yaw, WatcherColor, 0);
        watchers.Add(root);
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
