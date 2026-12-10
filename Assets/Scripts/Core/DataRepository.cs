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
        foreach (var t in Resources.LoadAll<TextAsset>("Data/events"))
        {
            var e = Parse<EventData>(t);
            if (e != null && !string.IsNullOrEmpty(e.id)) Events[e.id] = e;
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/days"))
        {
            var d = Parse<DayData>(t);
            if (d != null && d.day > 0) Days[d.day] = d;
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/rules"))
        {
            var r = Parse<RuleData>(t);
            if (r != null && !string.IsNullOrEmpty(r.id)) Rules.Add(r);
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/npcs"))
        {
            var n = Parse<NpcData>(t);
            if (n != null && !string.IsNullOrEmpty(n.id)) Npcs[n.id] = n;
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/endings"))
        {
            var en = Parse<EndingData>(t);
            if (en != null && !string.IsNullOrEmpty(en.id)) Endings[en.id] = en;
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/cigarettes"))
        {
            var list = Parse<CigaretteList>(t);
            if (list != null && list.brands != null) Cigarettes.AddRange(list.brands);
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/goods"))
        {
            var list = Parse<GoodsPriceList>(t);
            if (list != null && list.goods != null) Prices.AddRange(list.goods);
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/anomalies"))
        {
            var an = Parse<AnomalyData>(t);
            if (an != null && !string.IsNullOrEmpty(an.id)) Anomalies[an.id] = an;
        }
        foreach (var t in Resources.LoadAll<TextAsset>("Data/chores"))
        {
            if (t.name == "messenger" || t.name == "handover") continue;
            var c = Parse<ChoreData>(t);
            if (c != null && !string.IsNullOrEmpty(c.id) && c.steps != null) Chores[c.id] = c;
        }
        var msg = Resources.Load<TextAsset>("Data/chores/messenger");
        if (msg != null) Messenger = Parse<MessengerData>(msg);
        var ho = Resources.Load<TextAsset>("Data/chores/handover");
        if (ho != null) Handover = Parse<HandoverData>(ho);
        var cm = Resources.Load<TextAsset>("Data/story/commute");
        if (cm != null) Commute = Parse<CommuteData>(cm);
        var hm = Resources.Load<TextAsset>("Data/story/home");
        if (hm != null) Home = Parse<HomeData>(hm);
        Rules.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        Translate();
        Validate();
    }

    // 글 칸을 지금 언어로 (PLAN_STEAM 6-1). 한국어면 아무것도 하지 않는다.
    void Translate()
    {
        if (Lang.Korean) return;
        Lang.Data(Events.Values); Lang.Data(Days.Values); Lang.Data(Rules); Lang.Data(Npcs.Values); Lang.Data(Endings.Values);
        Lang.Data(Anomalies.Values); Lang.Data(Cigarettes); Lang.Data(Prices); Lang.Data(Chores.Values);
        Lang.Data(Messenger); Lang.Data(Handover); Lang.Data(Commute); Lang.Data(Home);
    }

    // LangCheck: 불러온 데이터의 한글 칸을 모두 (원문, 어디)로
    public void CollectText(System.Action<string, string> add)
    {
        foreach (var e in Events.Values) Lang.Collect(e, "events/" + e.id, add);
        foreach (var d in Days.Values) Lang.Collect(d, "days/day" + d.day, add);
        foreach (var r in Rules) Lang.Collect(r, "rules/" + r.id, add);
        foreach (var n in Npcs.Values) Lang.Collect(n, "npcs/" + n.id, add);
        foreach (var en in Endings.Values) Lang.Collect(en, "endings/" + en.id, add);
        foreach (var a in Anomalies.Values) Lang.Collect(a, "anomalies/" + a.id, add);
        Lang.Collect(Cigarettes, "cigarettes", add); Lang.Collect(Prices, "goods", add);
        foreach (var c in Chores.Values) Lang.Collect(c, "chores/" + c.id, add);
        Lang.Collect(Messenger, "chores/messenger", add); Lang.Collect(Handover, "chores/handover", add);
        Lang.Collect(Commute, "story/commute", add); Lang.Collect(Home, "story/home", add);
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
