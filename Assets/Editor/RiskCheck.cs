using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Unity -batchmode -executeMethod RiskCheck.Run : 위험도가 실제로 10 에 닿는지 (PLAN_STEAM 1-3, 12-07). DataCheck.Run 도 부른다.
// DataCheck 의 엔딩 전략은 정답만 두거나 일부러 틀리기만 해서 순찰을 두지 않는다. 그래서 위험도 숫자가 정답 봇(7일 내내 0)과
// 12-06 회차(최고 5) 둘뿐이었다. 여기서는 사람처럼 가끔 틀리는 플레이어로 회차를 끝까지 둔다.
// 회차 배치·이벤트 결과·순찰 위협·잡무·메신저는 게임과 같은 데이터·함수를 쓰고, 플레이어가 하는 것만 확률로 굴린다.
//  judge  손님·전화·물류 기사·마지막 손님을 맞게 판단할 확률. 틀리면 틀린 선택 하나 (그 선택의 risk·플래그 그대로)
//         괴물의 부탁을 들어줌(+GameController.RequestMonsterRisk), 어제 벨 없이 돌려보낸 것에게 문을 열어 줌(FU_return answer),
//         점장 번호로 온 이상한 문자를 따름(메신저 risk 답)도 1-judge 로.
//  miss   순찰 이상현상(매장·바깥·잡무 이상 변형)을 놓칠 확률(+1, 매장·바깥 것은 다음 날 같은 순찰에 다시: 하루 ReturnMax).
//         폐기 '10년 전' 삼각김밥을 먹음(miss×0.6, +1)도.
//         이상 없는 순찰은 1-miss 로 '이상 없음'(−1). 오인 신고를 하면 없다.
//  threat 호출벨·워크인 차임에 늦을 확률 (+1)
//  catchP 등 뒤의 형체·달려오는 사람(RunnerFromDay~)에게 붙잡힐 확률 (+1, PLAN_STEAM 1-1: 그 순찰은 거기서 끝난다 —
//         그때 남은 이상현상은 놓친 것. 붙잡히기 전에 찾았을 것은 반으로 본다). 안 붙잡히면 그것도 이상현상: miss 로 놓침.
// 위험도 10 에 닿으면 게임처럼 그날을 처음부터 다시 한다(같은 날이라 기억한다: 다시 할 때마다 틀릴 확률 ×RetryLearn). 시간 초과·오인 신고 벌금은 위험도가 아니라 뺐다.
public static class RiskCheck
{
    const int Seeds = 2000;
    const int RiskLimit = 10;
    const int MaxRetries = 20;

    class Profile
    {
        public string name;
        public double judge, miss, threat, catchP;
        public Profile(string n, double j, double m, double t, double c) { name = n; judge = j; miss = m; threat = t; catchP = c; }
        // 같은 날을 다시 할 때: 손님·이상현상·위협이 처음과 같으므로 사람은 기억한다. 다시 할 때마다 틀릴 확률을 RetryLearn 배로
        public Profile Retry(int attempt)
        {
            if (attempt <= 0) return this;
            double f = System.Math.Pow(RetryLearn, attempt);
            return new Profile(name, 1.0 - (1.0 - judge) * f, miss * f, threat * f, catchP * f);
        }
    }
    const double RetryLearn = 0.6;

    // 보통 플레이어는 PLAN_STEAM 1-3 의 정의 (손님 70~80% 정답, 이상현상 30% 놓침). 위협·붙잡힘 확률은 어림값이다.
    static readonly Profile[] Profiles =
    {
        new Profile("careful", 0.90, 0.15, 0.15, 0.20),
        new Profile("normal80", 0.80, 0.30, 0.30, 0.35),
        new Profile("normal70", 0.70, 0.30, 0.30, 0.35),
        new Profile("poor", 0.60, 0.45, 0.45, 0.50),
    };

    static readonly string[] Sources =
    {
        "customer", "phone", "delivery", "finale", "request", "door_return", "messenger", "handover", "waste",
        "anomaly", "returned", "chore_odd", "empty_ok", "bell", "chime", "stalker_catch", "runner_catch", "caught_left",
    };

    class Day
    {
        public int risk;
        public List<string> returning = new List<string>();
        public List<string> followups = new List<string>();   // "return:ID" (다음 날 문밖) — 이 시뮬레이션은 돌아오기만 본다
        public string tracker;   // GameState JSON (엔딩 집계)
    }

    [MenuItem("Tools/Check Risk")]
    public static void Run()
    {
        var repo = new DataRepository();
        repo.Load();
        Run(repo);
    }

    public static void Run(DataRepository repo)
    {
        var src = repo.PlannerSource();
        var plans = new List<List<DayPlan>>();
        var scheds = new List<List<RunPlanner.DaySchedule>>();
        for (int seed = 0; seed < Seeds; seed++)
        {
            var plan = RunPlanner.Build(src, seed, null);
            plans.Add(plan);
            scheds.Add(RunPlanner.Expand(src, plan));
        }
        foreach (var pf in Profiles) RunProfile(repo, pf, plans, scheds);
        Debug.Log("RISK done");
    }

    static void RunProfile(DataRepository repo, Profile pf, List<List<DayPlan>> plans, List<List<RunPlanner.DaySchedule>> scheds)
    {
        int reached = 0, reached8 = 0, twoCatchRuns = 0, stuck = 0;
        var firstDay = new int[8];
        var retriesHist = new int[6];
        var finals = new List<int>();
        var peaks = new List<int>();
        var src = new Dictionary<string, double>();
        foreach (var s in Sources) src[s] = 0;
        var endings = new Dictionary<string, int>();
        var misHist = new int[9];   // 사람을 잘못 내보낸 수 (해고 문턱 FiredMisjudged 를 정할 때 본다)
        var humans = new List<int>();
        int totalRetries = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            var rng = new System.Random(unchecked(seed * 92821 + pf.name.GetHashCode()));
            var plan = plans[seed];
            var sched = scheds[seed];
            var st = new GameState();
            int risk = 0, peak = 0, retries = 0, first = 0;
            bool hit8 = false, twoCatch = false, gaveUp = false;
            var returning = new List<string>();
            var doorReturn = new List<string>();   // 오늘 문밖에 올 것 (어제 벨 없이 돌려보낸 괴물)
            var runSrc = new Dictionary<string, double>();

            for (int day = 1; day <= 7 && !gaveUp; day++)
            {
                var ds = sched.Find(x => x.day == day);
                var p = plan.Find(x => x.day == day);
                if (ds == null) continue;
                // 그날 처음 상태 (위험도 10 이면 여기로 돌아온다)
                int risk0 = risk;
                var ret0 = new List<string>(returning);
                var door0 = new List<string>(doorReturn);
                string st0 = JsonUtility.ToJson(st);
                for (int attempt = 0; ; attempt++)
                {
                    var daySrc = new Dictionary<string, double>();
                    var nextDoor = new List<string>();
                    int catches = 0;
                    bool over = PlayDay(repo, pf.Retry(attempt), rng, seed, ds, p, st, ref risk, ref peak, returning, door0, nextDoor, daySrc, ref catches);
                    if (risk >= 8) hit8 = true;
                    if (catches >= 2) twoCatch = true;
                    if (!over)
                    {
                        foreach (var kv in daySrc) { double v; runSrc.TryGetValue(kv.Key, out v); runSrc[kv.Key] = v + kv.Value; }
                        doorReturn = nextDoor;
                        break;
                    }
                    if (first == 0) first = day;
                    retries++;
                    if (attempt >= MaxRetries) { gaveUp = true; break; }
                    risk = risk0;
                    returning.Clear(); returning.AddRange(ret0);
                    st = JsonUtility.FromJson<GameState>(st0);
                }
            }

            if (first > 0) { reached++; firstDay[first]++; }
            if (hit8) reached8++;
            if (twoCatch) twoCatchRuns++;
            if (gaveUp) stuck++;
            totalRetries += retries;
            retriesHist[Mathf.Min(retries, 5)]++;
            finals.Add(risk);
            peaks.Add(peak);
            foreach (var kv in runSrc) src[kv.Key] += kv.Value;
            misHist[Mathf.Min(st.misjudged_human_count, 8)]++;
            humans.Add(st.customers_met - st.monsters_met);
            string end = gaveUp ? "stuck" : RunRules.Judge(st);
            int c; endings.TryGetValue(end, out c); endings[end] = c + 1;
        }

        finals.Sort(); peaks.Sort();
        System.Func<List<int>, int, int> pct = (l, q) => l[Mathf.Clamp(l.Count * q / 100, 0, l.Count - 1)];
        Debug.Log(string.Format("RISK profile={0} judge={1:0.00} miss={2:0.00} threat={3:0.00} catch={4:0.00} | reach10={5:0.0}% first-day d2..7={6} retries mean={7:0.00} hist0..5+={8} stuck={9}"
            + " | final mean={10:0.0} p50={11} p90={12} | peak p50={13} p90={14} max={15} | reach8={16:0.0}% | two catches in one day={17:0.0}%",
            pf.name, pf.judge, pf.miss, pf.threat, pf.catchP, 100.0 * reached / Seeds,
            string.Join("/", Enumerable.Range(2, 6).Select(d => (100.0 * firstDay[d] / Seeds).ToString("0.0")).ToArray()),
            totalRetries / (double)Seeds, string.Join("/", retriesHist.Select(x => (100.0 * x / Seeds).ToString("0")).ToArray()), stuck,
            finals.Average(), pct(finals, 50), pct(finals, 90), pct(peaks, 50), pct(peaks, 90), peaks[peaks.Count - 1],
            100.0 * reached8 / Seeds, 100.0 * twoCatchRuns / Seeds));
        Debug.Log("RISK sources profile=" + pf.name + " (회차 평균, 다시 한 날은 마지막 것만): "
            + string.Join(" ", Sources.Where(s => System.Math.Abs(src[s]) > 0.0005).Select(s => s + "=" + (src[s] / Seeds).ToString("+0.00;-0.00")).ToArray()));
        Debug.Log("RISK misjudged humans profile=" + pf.name + " (사람 손님 평균 " + humans.Average().ToString("0.0") + "명) 0..8+=" + string.Join("/", misHist.Select(x => (100.0 * x / Seeds).ToString("0.0")).ToArray()));
        Debug.Log("RISK endings profile=" + pf.name + ": " + string.Join(" ", endings.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + "=" + (100.0 * kv.Value / Seeds).ToString("0.0") + "%").ToArray()));
    }

    // 하루를 둔다. 위험도 10 에 닿으면 true (그날 다시)
    static bool PlayDay(DataRepository repo, Profile pf, System.Random rng, int seed, RunPlanner.DaySchedule ds, DayPlan p, GameState st, ref int risk, ref int peak,
                        List<string> returning, List<string> doorToday, List<string> doorTomorrow, Dictionary<string, double> daySrc, ref int catches)
    {
        st.day = ds.day;
        int r = risk, pk = peak;
        System.Func<string, int, bool> add = (source, v) =>
        {
            if (v == 0) return false;
            r = Mathf.Clamp(r + v, 0, RiskLimit);
            double old; daySrc.TryGetValue(source, out old); daySrc[source] = old + v;
            if (r > pk) pk = r;
            return r >= RiskLimit;
        };
        bool over = false;

        // 점장 메신저: 이상한 문자를 따른다
        if (!over && repo.Messenger != null && repo.Messenger.days != null)
            foreach (var md in repo.Messenger.days)
            {
                if (md.day != ds.day || md.messages == null) continue;
                foreach (var m in md.messages)
                {
                    if (m.replies == null || !m.replies.Any(x => x.risk != 0)) continue;
                    if (!string.IsNullOrEmpty(m.if_anomaly) && !ds.anomalies.Any(id => repo.Anomalies.ContainsKey(id) && repo.Anomalies[id].kind == m.if_anomaly)) continue;
                    if (rng.NextDouble() >= pf.judge) { var bad = m.replies.First(x => x.risk != 0); if (!over) over |= add("messenger", bad.risk); }
                }
            }

        // 그날 순서 (손님·전화·순찰). 물류·문밖·마지막 손님은 게임이 끼워 넣는 자리에 가깝게
        var seq = ds.sequence.Count > 0 ? ds.sequence : ds.ordered.Select(e => e.id).ToList();
        int n = seq.Count;
        int deliveryAt = n / 2, doorAt = Mathf.Max(1, n / 2);
        for (int i = 0; i < n && !over; i++)
        {
            if (i == doorAt)
                foreach (var id in doorToday)
                {
                    var fu = repo.Get("FU_return");
                    if (fu == null || over) continue;
                    string ch = rng.NextDouble() < pf.judge ? "ignore" : "answer";
                    var o = fu.outcomes != null ? fu.outcomes.Get(ch) : null;
                    if (o != null) over |= add("door_return", o.risk);
                }
            if (i == deliveryAt && !over && !string.IsNullOrEmpty(p != null ? p.delivery : null))
            {
                var e = repo.Get(p.delivery);
                if (e != null) over |= Judge(e, pf, rng, st, add, "delivery", null);
            }
            if (over) break;
            string tok = seq[i];
            if (tok == RunRules.PatrolToken) { over |= Patrol(repo, pf, rng, seed, ds, p, false, returning, add, ref catches); continue; }
            if (tok == RunRules.OutsideToken) { over |= Patrol(repo, pf, rng, seed, ds, p, true, returning, add, ref catches); continue; }
            var ev = repo.Get(tok);
            if (ev == null) continue;
            over |= Judge(ev, pf, rng, st, add, RunRules.IsPhone(ev) ? "phone" : "customer", doorTomorrow);
        }
        // 7일차 마지막 손님 (밤에 온 점장, 언제나 가짜)
        if (!over && ds.data != null && ds.data.finale != null && ds.data.finale.Length > 0)
        {
            var fin = repo.Get(ds.data.finale[(seed & 0x7fffffff) % ds.data.finale.Length]);
            if (fin != null) over |= Judge(fin, pf, rng, st, add, "finale", null);
        }
        risk = r;
        peak = pk;
        return over;
    }

    // 손님·전화·물류 기사 하나. 맞으면 정답, 틀리면 틀린 선택 하나 (선택마다 같은 확률)
    static bool Judge(EventData e, Profile pf, System.Random rng, GameState st, System.Func<string, int, bool> add, string source, List<string> doorTomorrow)
    {
        if (e.choices == null || e.outcomes == null) return false;
        string right = null;
        var wrong = new List<string>();
        foreach (var c in e.choices)
        {
            var o = e.outcomes.Get(c);
            if (o == null) continue;
            if (o.correct && right == null) right = c; else wrong.Add(c);
        }
        if (right == null) right = e.choices.Contains("ignore") ? "ignore" : e.choices[0];
        wrong.Remove(right);
        string choice = wrong.Count == 0 || rng.NextDouble() < pf.judge ? right : wrong[rng.Next(wrong.Count)];
        var oc = e.outcomes.Get(choice);
        bool over = false;
        if (oc != null)
        {
            over |= add(source, RunRules.ChoiceRisk(e, choice, oc));
            RunTracker.Apply(st, e, choice, oc);
        }
        // 괴물의 부탁: 판단을 틀리는 만큼 들어준다
        if (!over && e.request != null && RunRules.IsMonster(e) && rng.NextDouble() >= pf.judge) over |= add("request", GameController.RequestMonsterRisk);
        // 벨 없이 돌려보낸 괴물은 내일 문밖에 온다 (GameController.AddFollowup)
        if (doorTomorrow != null && RunRules.IsMonster(e) && e.type != "finale" && !RunRules.IsVisitor(e) && choice == "refuse" && !RunRules.PosesAsKnown(e))
            doorTomorrow.Add(e.id);
        return over;
    }

    // 순찰 하나 (매장 / 바깥)
    static bool Patrol(DataRepository repo, Profile pf, System.Random rng, int seed, RunPlanner.DaySchedule ds, DayPlan p, bool outside,
                       List<string> returning, System.Func<string, int, bool> add, ref int catches)
    {
        bool empty = outside ? ds.emptyOutside : ds.emptyStore;
        var items = new List<KeyValuePair<string, string>>();   // (이상현상 ID 또는 잡무 변형, 출처)
        var kinds = new List<string>();
        foreach (var id in ds.anomalies)
        {
            AnomalyData a;
            if (!repo.Anomalies.TryGetValue(id, out a) || RunRules.IsOutside(a) != outside) continue;
            items.Add(new KeyValuePair<string, string>(id, "anomaly"));
            kinds.Add(a.kind);
        }
        // 어제 놓친 것 (빈 순찰이면 다음으로 미룬다)
        if (!empty)
        {
            var keep = new List<string>();
            int back = 0;
            foreach (var id in returning)
            {
                AnomalyData a;
                if (!repo.Anomalies.TryGetValue(id, out a)) continue;
                if (RunRules.IsOutside(a) != outside || back >= RunRules.ReturnMax || a.day > ds.day) { keep.Add(id); continue; }
                back++;
                if (!items.Any(x => x.Key == id)) items.Add(new KeyValuePair<string, string>(id, "returned"));
            }
            returning.Clear(); returning.AddRange(keep);
        }
        bool over = false;
        string threat = "";
        bool chime = false, wasteDate = false;
        if (!outside && p != null)
        {
            foreach (var c in p.chores)
            {
                var head = RunRules.ChoreHead(c);
                if (head == "walkin:chime") chime = true;
                else if (head == "waste:date") wasteDate = true;
                else if (head.Contains(":")) items.Add(new KeyValuePair<string, string>(head, "chore_odd"));
            }
            threat = RunRules.PatrolThreat(seed, ds.day, kinds, p.chores, empty);
        }
        bool runner = outside && ds.day >= RunRules.RunnerFromDay && kinds.Contains("out_figure");
        // 붙잡히는가 (등 뒤의 형체 / 달려오는 사람)
        bool caught = false;
        if (threat == RunRules.StalkerKind || runner)
        {
            if (rng.NextDouble() < pf.catchP)
            {
                caught = true;
                catches++;
                over |= add(outside ? "runner_catch" : "stalker_catch", outside ? RunRules.OutsideCatchRisk : RunRules.StalkerRisk);
            }
            else if (threat == RunRules.StalkerKind && rng.NextDouble() < pf.miss) over |= add("anomaly", RunRules.MissedAnomalyRisk);   // 끝까지 신고하지 않았다
        }
        if (over) return true;
        // 잡무 중 일 (잡무를 다 하기 전에 붙잡히면 못 먹는다: 반으로)
        if (wasteDate && rng.NextDouble() < pf.miss * 0.6 * (caught ? 0.5 : 1.0)) over |= add("waste", RunRules.WasteOddRisk);
        if (!over && chime && !caught && rng.NextDouble() < pf.threat) over |= add("chime", RunRules.WalkInChimeRisk);
        if (!over && threat == "bell" && rng.NextDouble() < pf.threat) over |= add("bell", RunRules.BellRisk);
        // 이상현상: 놓치면 +1 (붙잡혔으면 그 전에 못 찾은 것도 놓친 것)
        bool missedAny = false;
        foreach (var it in items)
        {
            if (over) break;
            if (runner && caught && repo.Anomalies.ContainsKey(it.Key) && repo.Anomalies[it.Key].kind == "out_figure") continue;   // 덮친 것은 놓친 것으로 세지 않는다
            bool miss = rng.NextDouble() < pf.miss;
            bool left = !miss && caught && rng.NextDouble() < 0.5;
            if (!miss && !left) continue;
            missedAny = true;
            over |= add(left ? "caught_left" : it.Value, RunRules.MissedAnomalyRisk);
            if (it.Value != "chore_odd" && !returning.Contains(it.Key)) returning.Add(it.Key);   // 내일 같은 순찰에 다시
        }
        // 이상 없는 순찰: 오인 신고 없이 돌아오면 −1
        if (!over && empty && !missedAny && !caught && rng.NextDouble() >= pf.miss) over |= add("empty_ok", RunRules.EmptyReportRisk);
        return over;
    }
}
