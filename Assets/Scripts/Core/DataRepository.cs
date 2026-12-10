using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Resources/Data/{events,days,rules,npcs,endings} 아래 JSON 을 읽어 온다.
// 새 날이나 새 이벤트는 파일만 추가하면 된다.
public class DataRepository
{
    public readonly Dictionary<string, EventData> Events = new Dictionary<string, EventData>();
    public readonly Dictionary<int, DayData> Days = new Dictionary<int, DayData>();
    public readonly List<RuleData> Rules = new List<RuleData>();
    public readonly Dictionary<string, NpcData> Npcs = new Dictionary<string, NpcData>();
    public readonly Dictionary<string, EndingData> Endings = new Dictionary<string, EndingData>();
    public readonly Dictionary<string, AnomalyData> Anomalies = new Dictionary<string, AnomalyData>();
    public readonly List<CigaretteBrand> Cigarettes = new List<CigaretteBrand>();
    public readonly List<GoodsPrice> Prices = new List<GoodsPrice>();
    public MessengerData Messenger;   // Data/chores/messenger.json (없으면 null)
    public HandoverData Handover;     // Data/chores/handover.json (없으면 null)
    public CommuteData Commute;       // Data/story/commute.json (없으면 null)
    public HomeData Home;             // Data/story/home.json (없으면 null)
    public readonly Dictionary<string, ChoreData> Chores = new Dictionary<string, ChoreData>();   // Data/chores/*.json (메신저 빼고)

    public void Load()
    {
        ReadAll<EventData>("events", (e, f) => { if (!string.IsNullOrEmpty(e.id)) Events[e.id] = e; });
        ReadAll<DayData>("days", (d, f) => { if (d.day > 0) Days[d.day] = d; });
        ReadAll<RuleData>("rules", (r, f) => { if (!string.IsNullOrEmpty(r.id)) Rules.Add(r); });
        ReadAll<NpcData>("npcs", (n, f) => { if (!string.IsNullOrEmpty(n.id)) Npcs[n.id] = n; });
        ReadAll<EndingData>("endings", (en, f) => { if (!string.IsNullOrEmpty(en.id)) Endings[en.id] = en; });
        ReadAll<CigaretteList>("cigarettes", (l, f) => { if (l.brands != null) Cigarettes.AddRange(l.brands); });
        ReadAll<GoodsPriceList>("goods", (l, f) => { if (l.goods != null) Prices.AddRange(l.goods); });
        ReadAll<AnomalyData>("anomalies", (an, f) => { if (!string.IsNullOrEmpty(an.id)) Anomalies[an.id] = an; });
        ReadAll<ChoreData>("chores", (c, f) => { if (!string.IsNullOrEmpty(c.id) && c.steps != null) Chores[c.id] = c; }, "messenger", "handover");
        Messenger = ReadOne<MessengerData>("chores/messenger");
        Handover = ReadOne<HandoverData>("chores/handover");
        Commute = ReadOne<CommuteData>("story/commute");
        Home = ReadOne<HomeData>("story/home");
        Rules.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        Translate();
        Validate();
    }

    // Resources/Data/<dir> 의 파일마다 읽어 add(값, 파일 이름). skip 에 든 파일은 읽지 않는다
    static void ReadAll<T>(string dir, System.Action<T, string> add, params string[] skip) where T : class
    {
        foreach (var t in Resources.LoadAll<TextAsset>("Data/" + dir))
        {
            if (System.Array.IndexOf(skip, t.name) >= 0) continue;
            var v = Parse<T>(t);
            if (v != null) add(v, t.name);
        }
    }

    // 파일 하나 (없으면 null)
    static T ReadOne<T>(string path) where T : class
    {
        var t = Resources.Load<TextAsset>("Data/" + path);
        return t != null ? Parse<T>(t) : null;
    }

    // 글 칸이 있는 데이터 전부와 그 이름 (Translate·CollectText 가 같은 목록을 돈다: 새 종류를 번역에서 빠뜨리지 않게)
    IEnumerable<KeyValuePair<object, string>> TextParts()
    {
        foreach (var e in Events.Values) yield return Part(e, "events/" + e.id);
        foreach (var d in Days.Values) yield return Part(d, "days/day" + d.day);
        foreach (var r in Rules) yield return Part(r, "rules/" + r.id);
        foreach (var n in Npcs.Values) yield return Part(n, "npcs/" + n.id);
        foreach (var en in Endings.Values) yield return Part(en, "endings/" + en.id);
        foreach (var a in Anomalies.Values) yield return Part(a, "anomalies/" + a.id);
        yield return Part(Cigarettes, "cigarettes");
        yield return Part(Prices, "goods");
        foreach (var c in Chores.Values) yield return Part(c, "chores/" + c.id);
        yield return Part(Messenger, "chores/messenger");
        yield return Part(Handover, "chores/handover");
        yield return Part(Commute, "story/commute");
        yield return Part(Home, "story/home");
    }

    static KeyValuePair<object, string> Part(object o, string where) { return new KeyValuePair<object, string>(o, where); }

    // 글 칸을 지금 언어로 (PLAN_STEAM 6-1). 한국어면 아무것도 하지 않는다.
    void Translate()
    {
        if (Lang.Korean) return;
        foreach (var p in TextParts()) Lang.Data(p.Key);
    }

    // LangCheck: 불러온 데이터의 한글 칸을 모두 (원문, 어디)로
    public void CollectText(System.Action<string, string> add)
    {
        foreach (var p in TextParts()) Lang.Collect(p.Key, p.Value, add);
    }

    static T Parse<T>(TextAsset asset) where T : class
    {
        try { return JsonUtility.FromJson<T>(asset.text); }
        catch (System.Exception ex)
        {
            Debug.LogError("JSON 파싱 실패: " + asset.name + " - " + ex.Message);
            return null;
        }
    }

    // 데이터 오류를 시작 시점에 로그로 알려 준다.
    void Validate()
    {
        foreach (var day in Days.Values)
        {
            Require(day.briefing, "day" + day.day + ".briefing");
            Require(day.settle, "day" + day.day + ".settle");
            if (day.slots == null) continue;
            foreach (var s in day.slots)
                if (!string.IsNullOrEmpty(s.@fixed)) Require(s.@fixed, "day" + day.day + " slot " + s.time);
                else if (s.choice != null) foreach (var id in s.choice) Require(id, "day" + day.day + " slot " + s.time + " choice");
        }
        foreach (var id in RunRules.EndingOrder)
            if (!Endings.ContainsKey(id)) Debug.LogError("엔딩 데이터가 없습니다: " + id);
        foreach (var e in Events.Values)
        {
            if (!string.IsNullOrEmpty(e.npc) && !Npcs.ContainsKey(e.npc)) Debug.LogError(e.id + ": NPC '" + e.npc + "' 정의가 없습니다.");
            if (e.choices == null || e.outcomes == null) continue;
            foreach (var c in e.choices)
                if (e.outcomes.Get(c) == null) Debug.LogError(e.id + ": 선택지 '" + c + "' 의 결과가 없습니다.");
            if (e.truth == "human" || e.truth == "mimic")
            {
                bool anyWrong = false;
                foreach (var c in e.choices)
                    if (e.outcomes.Get(c) != null && !e.outcomes.Get(c).correct) anyWrong = true;
                if (anyWrong && (e.replay == null || string.IsNullOrEmpty(e.replay.text)))
                    Debug.LogError(e.id + ": 오답 선택에 대한 리플레이 문구가 없습니다.");
            }
        }
    }

    void Require(string id, string where)
    {
        if (string.IsNullOrEmpty(id) || !Events.ContainsKey(id))
            Debug.LogError("참조된 이벤트가 없습니다: '" + id + "' (" + where + ")");
    }

    public EventData Get(string id)
    {
        EventData e;
        return Events.TryGetValue(id, out e) ? e : null;
    }

    public bool HasDay(int day) { return Days.ContainsKey(day); }

    // 포스기 가격: 이름이 같은 줄이 먼저, 없으면 id 가 같은 줄 (없으면 null)
    public GoodsPrice PriceOf(string id, string name)
    {
        GoodsPrice byId = null;
        foreach (var p in Prices)
        {
            if (p.id != id) continue;
            if (!string.IsNullOrEmpty(p.name) && p.name == name) return p;
            if (string.IsNullOrEmpty(p.name) && byId == null) byId = p;
        }
        return byId;
    }

    public NpcData Npc(string id)
    {
        NpcData n;
        return !string.IsNullOrEmpty(id) && Npcs.TryGetValue(id, out n) ? n : null;
    }

    public RunPlanner.Source PlannerSource()
    {
        return new RunPlanner.Source { events = Events, days = Days, npcs = Npcs, rules = Rules, anomalies = Anomalies, chores = Chores };
    }
}

public static class SaveFile
{
    static string Path { get { return System.IO.Path.Combine(Application.persistentDataPath, "save.json"); } }

    public static void Save(GameState state)
    {
        try { File.WriteAllText(Path, JsonUtility.ToJson(state, true)); }
        catch (System.Exception ex) { Debug.LogWarning("저장 실패: " + ex.Message); }
    }

    public static GameState Load()
    {
        try { if (File.Exists(Path)) return JsonUtility.FromJson<GameState>(File.ReadAllText(Path)); }
        catch (System.Exception ex) { Debug.LogWarning("불러오기 실패: " + ex.Message); }
        return null;
    }

    public static bool Exists() { return File.Exists(Path); }
}
