using System.Collections.Generic;

// 7일 회차의 손님 배치를 정한다.
// 날짜 JSON 의 pool "customer" / "phone" 슬롯을 채울 이벤트(= NPC 의 대사 변형)를 회차 시작 때 한 번에 고른다.
// 고정 슬롯은 그대로 두고, 골라 쓰는 슬롯(choice, 1일차)은 후보 가운데 하나를 고른다. 그 날의 등장도 회차 최소치에 센다.
// 같은 사람이 매일 오지 않게 (12-10, 사용자: "매일 오는 손님이 동일하다"): 일반·함정·미성년자·괴물 NPC 는 어제 온 사람과
// 이번 회차에 많이 온 사람을 덜 고르고(FreshWeight), 진짜 단골이 나오는 날은 되도록 이어지지 않게 고른다(PickSpread).
// 규칙 값은 RunRules, 설명은 Docs/RULES.md.
public class RunPlanner
{
    public class Source
    {
        public IDictionary<string, EventData> events;
        public IDictionary<int, DayData> days;
        public IDictionary<string, NpcData> npcs;
        public IList<RuleData> rules;
        public IDictionary<string, AnomalyData> anomalies;   // 순찰 이상현상 (없으면 순찰 없음)
        public IDictionary<string, ChoreData> chores;        // 순찰 잡무 (없으면 잡무 없음)
    }

    // 하루치 실제 배치 (고정 + 풀)
    public class DaySchedule
    {
        public int day;
        public DayData data;
        public List<EventData> customers = new List<EventData>();
        public List<EventData> phones = new List<EventData>();
        public List<EventData> picked = new List<EventData>();   // 풀 슬롯에 넣은 손님
        public List<EventData> pickedPhones = new List<EventData>();
        public List<EventData> chosen = new List<EventData>();   // 골라 쓰는 슬롯에 넣은 것 (슬롯 순서)
        public List<EventData> ordered = new List<EventData>();   // 슬롯 순서 (Expand 만 채운다)
        public bool patrol;                                       // 순찰 슬롯이 있는 날
        public bool outside;                                      // 바깥 순찰 슬롯이 있는 날
        public List<string> anomalies = new List<string>();      // 순찰 때 나올 이상현상 ID (매장 + 바깥)
        public bool emptyStore, emptyOutside;                     // 이상 없는 순찰 (RunRules.EmptyFromDay~): 그 순찰엔 이상현상이 하나도 없다
        public List<string> sequence = new List<string>();       // 슬롯을 채울 순서 (이벤트 ID, 순찰은 PatrolToken / OutsideToken)
    }

    const int Attempts = 400;

    readonly Source src;
    readonly System.Random rng;
    readonly int seed;
    readonly List<int> dayOrder = new List<int>();
    readonly Dictionary<string, List<EventData>> byNpc = new Dictionary<string, List<EventData>>();
    readonly List<EventData> phonePool = new List<EventData>();
    readonly HashSet<string> fixedIds = new HashSet<string>();

    public RunPlanner(Source src, int seed)
    {
        this.src = src;
        this.seed = seed;
        rng = new System.Random(seed);
        dayOrder.AddRange(src.days.Keys);
        dayOrder.Sort();

        foreach (var d in src.days.Values)
            if (d.slots != null)
                foreach (var s in d.slots)
                    if (!string.IsNullOrEmpty(s.@fixed)) fixedIds.Add(s.@fixed);

        var ids = new List<string>(src.events.Keys);
        ids.Sort(System.StringComparer.Ordinal); // 같은 시드면 같은 결과
        foreach (var id in ids)
        {
            var e = src.events[id];
            if (fixedIds.Contains(e.id)) continue;
            if (RunRules.IsVisitor(e)) continue;   // 물류 입고는 PickDelivery 가 따로 고르고, 경찰은 5일차에 따로 온다 (GameController.Police.cs)
            if (RunRules.IsCustomer(e) && !string.IsNullOrEmpty(e.npc))
            {
                List<EventData> list;
                if (!byNpc.TryGetValue(e.npc, out list)) byNpc[e.npc] = list = new List<EventData>();
                list.Add(e);
            }
            else if (RunRules.IsPhone(e)) phonePool.Add(e);
        }
    }

    public static List<DayPlan> Build(Source src, int seed, List<string> problems)
    {
        return new RunPlanner(src, seed).Build(problems);
    }

    public List<DayPlan> Build(List<string> problems)
    {
        List<DaySchedule> best = null;
        int bestDeviation = int.MaxValue;
        List<string> lastHard = null;

        for (int a = 0; a < Attempts; a++)
        {
            var sched = Attempt();
            if (sched == null) continue;
            var hard = new List<string>();
            var soft = new List<string>();
            Check(src, sched, hard, soft);
            if (hard.Count > 0) { lastHard = hard; continue; }
            if (soft.Count < bestDeviation)
            {
                best = sched;
                bestDeviation = soft.Count;
                if (bestDeviation == 0) break;
            }
        }

        if (best == null)
        {
            if (problems != null)
            {
                problems.Add(Lang.T("회차 배치를 만들지 못했습니다."));
                if (lastHard != null) problems.AddRange(lastHard);
            }
            return new List<DayPlan>();
        }
        if (bestDeviation > 0 && problems != null)
        {
            // 최소 등장이 난이도 표보다 우선한다. 남은 칸에서 최대한 맞췄다.
            var soft = new List<string>();
            Check(src, best, new List<string>(), soft);
            problems.AddRange(soft);
        }

        var plan = new List<DayPlan>();
        foreach (var ds in best)
        {
            if (ds.picked.Count == 0 && ds.pickedPhones.Count == 0 && ds.anomalies.Count == 0 && ds.sequence.Count == 0) continue;
            var p = new DayPlan { day = ds.day };
            foreach (var e in ds.picked) p.customers.Add(e.id);
            if (ds.pickedPhones.Count > 0) p.phone = ds.pickedPhones[0].id;
            p.anomalies.AddRange(ds.anomalies);
            p.empty_store = ds.emptyStore;
            p.empty_outside = ds.emptyOutside;
            p.sequence.AddRange(ds.sequence);
            if (ds.patrol) p.chores.AddRange(PickChores(src, seed, ds.day, ds.anomalies, ds.emptyStore));
            p.delivery = PickDelivery(src, seed, ds.day);
            plan.Add(p);
        }
        return plan;
    }

    // ------------------------------------------------------------ 잡무

    // 날마다 순찰 잡무를 고른다 (이상현상처럼 회차마다). 손님·이상현상 배치와 따로 섞어서 그 배치를 바꾸지 않는다.
    // 어제 한 잡무는 되도록 빼고 고른다. 고른 잡무마다 그 날 나올 수 있는 이상 변형을 ChoreOddChance 로 하나 켜고 ("waste:back"),
    // 단계를 고르는 잡무(pick)는 그날 할 단계도 고른다 ("clean:prints|mop,tray": 이상 변형이 필요로 하는 단계는 꼭 넣는다).
    // 예전 저장 파일(잡무가 없는 배치)은 GameController 가 회차 시드로 같은 함수를 부른다.
    // 날마다 물류 입고 하나를 고른다 (3일차부터, 손님 배치와 따로 섞는다). 첫날(3일차)은 평범한 입고만.
    // 4일차부터는 평범 45%, 송장에 없는 상자 30%, 사람이 아닌 기사 25% (그 날 쓸 수 있는 것 가운데).
    public static string PickDelivery(Source src, int seed, int day)
    {
        if (src == null || src.events == null || day < RunRules.DeliveryFromDay) return null;
        var r = new System.Random(unchecked(seed * 911 + day * 6151 + 17));
        var normal = new List<string>(); var extra = new List<string>(); var monster = new List<string>();
        var ids = new List<string>(src.events.Keys);
        ids.Sort(System.StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var e = src.events[id];
            if (!RunRules.IsDelivery(e) || e.delivery == null) continue;
            int from = e.condition != null ? e.condition.day : 0, to = e.condition != null ? e.condition.day_max : 0;
            if (from > day || (to > 0 && to < day)) continue;
            if (RunRules.IsMonster(e)) monster.Add(id); else if (e.delivery.extra > 0) extra.Add(id); else normal.Add(id);
        }
        double roll = r.NextDouble();
        var pick = day == RunRules.DeliveryFromDay || roll < 0.45 ? normal : roll < 0.75 ? extra : monster;
        if (pick.Count == 0) pick = normal.Count > 0 ? normal : extra.Count > 0 ? extra : monster;
        return pick.Count == 0 ? null : pick[r.Next(pick.Count)];
    }

    // noOdd: 이상 없는 매장 순찰 날은 잡무에도 이상 변형이 없다 (그것도 신고할 이상현상이다)
    public static List<string> PickChores(Source src, int seed, int day, IList<string> anomalyIds, bool noOdd = false)
    {
        var list = new List<string>();
        if (src == null || src.chores == null) return list;
        var todayKinds = new HashSet<string>();
        if (anomalyIds != null && src.anomalies != null)
            foreach (var id in anomalyIds) { AnomalyData a; if (src.anomalies.TryGetValue(id, out a)) todayKinds.Add(a.kind); }
        // 잡무 고르기와 그 안의 단계·이상 변형 고르기는 난수를 따로 쓴다: 어제 고른 잡무를 다시 셈할 때 그날 이상현상과 상관없이 같다
        var r = new System.Random(unchecked(seed * 577 + day * 3011 + 59));
        foreach (var c in PickChoreIds(src, seed, day))
        {
            var odds = new List<ChoreOdd>();
            if (c.odds != null)
                foreach (var o in c.odds)
                {
                    if (o == null || o.from_day > day) continue;
                    bool clash = false;
                    foreach (var pair in RunRules.ChoreOddClash) if (pair[0] == o.kind && todayKinds.Contains(pair[1])) clash = true;
                    if (o.needs != null) foreach (var need in o.needs) if (!StepOpen(c, need, day)) clash = true;
                    if (!clash) odds.Add(o);
                }
            ChoreOdd odd = null;
            if (odds.Count > 0 && r.NextDouble() < RunRules.ChoreOddChance && !noOdd) odd = odds[r.Next(odds.Count)];
            string entry = c.id + (odd != null ? ":" + odd.id : "");
            var steps = PickSteps(c, day, odd, r);
            if (steps != null) entry += "|" + string.Join(",", steps.ToArray());
            list.Add(entry);
        }
        return list;
    }

    // 그날 할 잡무 (RunRules.ChoresPerDay 개). 어제 한 잡무는 고를 것이 남아 있으면 빼서, 날마다 다른 일을 한다.
    // 회차에 한 번은 꼭 맡는 잡무(RunRules.ChoreOnceIds: 워크인 냉장고·창고 정리)는 회차 시드로 정한 날까지 안 나왔으면 그날 먼저 넣는다 (12-10).
    // 1일차부터 그날까지 차례로 고른다 (어제 고른 것과 그때까지 나온 것을 알아야 하므로).
    public static List<ChoreData> PickChoreIds(Source src, int seed, int day)
    {
        var today = new List<ChoreData>();
        if (src == null || src.chores == null || day < 1) return today;
        var ids = new List<string>(src.chores.Keys);
        ids.Sort(System.StringComparer.Ordinal);
        var all = new List<ChoreData>();
        foreach (var id in ids) { var c = src.chores[id]; if (c != null && c.where == "patrol") all.Add(c); }
        var must = ChoreOnceDays(src, seed);
        var before = new HashSet<string>();
        var yesterday = new List<ChoreData>();
        for (int d = 1; d <= day; d++)
        {
            today = new List<ChoreData>();
            var cand = all.FindAll(c => c.from_day <= d);
            var yest = new HashSet<string>();
            if (d > 2) foreach (var c in yesterday) yest.Add(c.id);
            foreach (var kv in must)
            {
                if (kv.Value != d || before.Contains(kv.Key) || today.Count >= RunRules.ChoresPerDay) continue;
                var c = cand.Find(x => x.id == kv.Key);
                if (c == null) continue;
                today.Add(c);
                cand.Remove(c);
            }
            var fresh = cand.FindAll(c => !yest.Contains(c.id));
            var r = new System.Random(unchecked(seed * 397 + d * 7919 + 131));
            while (today.Count < RunRules.ChoresPerDay && cand.Count > 0)
            {
                var from = fresh.Count > 0 ? fresh : cand;
                var c = from[r.Next(from.Count)];
                cand.Remove(c);
                fresh.Remove(c);
                today.Add(c);
            }
            foreach (var c in today) before.Add(c.id);
            yesterday = today;
        }
        return today;
    }

    // 회차에 한 번은 꼭 맡는 잡무마다 늦어도 그날에는 넣을 날 (서로 다른 날, 회차 시드로)
    public static List<KeyValuePair<string, int>> ChoreOnceDays(Source src, int seed)
    {
        var list = new List<KeyValuePair<string, int>>();
        if (src == null || src.chores == null) return list;
        var r = new System.Random(unchecked(seed * 733 + 4049));
        var used = new HashSet<int>();
        foreach (var id in RunRules.ChoreOnceIds)
        {
            ChoreData c;
            if (!src.chores.TryGetValue(id, out c) || c == null || c.where != "patrol") continue;
            var days = new List<int>();
            for (int d = System.Math.Max(2, c.from_day); d <= RunRules.ChoreLastDay; d++) if (!used.Contains(d)) days.Add(d);
            if (days.Count == 0) continue;
            int pick = days[r.Next(days.Count)];
            used.Add(pick);
            list.Add(new KeyValuePair<string, int>(id, pick));
        }
        return list;
    }

    // 그날 창고 정리가 있는가 (그날은 창고 문을 연다: 이상현상 '열린 창고 문'을 고르지 않는다)
    public static bool BackroomDay(Source src, int seed, int day)
    {
        foreach (var c in PickChoreIds(src, seed, day)) if (c.id == "backroom") return true;
        return false;
    }

    static bool StepOpen(ChoreData c, string step, int day)
    {
        if (c.steps == null) return false;
        foreach (var s in c.steps) if (s != null && s.id == step) return s.from_day <= day;
        return false;
    }

    // 단계를 고르는 잡무(pick)면 그날 할 단계 id 들 (데이터 순서), 아니면 null (모든 단계). 이상 변형이 필요로 하는 단계는 꼭 넣는다.
    static List<string> PickSteps(ChoreData c, int day, ChoreOdd odd, System.Random r)
    {
        if (c.pick <= 0 || c.steps == null) return null;
        var open = new List<string>();
        foreach (var s in c.steps) if (s != null && s.from_day <= day) open.Add(s.id);
        if (c.pick >= open.Count) return null;
        var chosen = new HashSet<string>();
        if (odd != null && odd.needs != null) foreach (var need in odd.needs) if (open.Contains(need)) chosen.Add(need);
        var rest = open.FindAll(id => !chosen.Contains(id));
        while (chosen.Count < c.pick && rest.Count > 0)
        {
            var id = rest[r.Next(rest.Count)];
            rest.Remove(id);
            chosen.Add(id);
        }
        return open.FindAll(id => chosen.Contains(id));
    }

    // ------------------------------------------------------------ 한 번 시도

    int Range(int min, int max) { return max <= min ? min : rng.Next(min, max + 1); }

    T Pick<T>(List<T> list) { return list[rng.Next(list.Count)]; }

    void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            var t = list[i]; list[i] = list[j]; list[j] = t;
        }
    }

    string Kind(string npc)
    {
        NpcData n;
        return npc != null && src.npcs.TryGetValue(npc, out n) ? n.kind : null;
    }

    List<DaySchedule> Attempt()
    {
        var used = new HashSet<string>(fixedIds);
        var sched = new List<DaySchedule>();
        var poolDays = new List<DaySchedule>();
        var firstSeen = new Dictionary<string, int>();
        seenDays.Clear();
        int fixedYoon = 0, fixedPark = 0, fixedChoi = 0, fixedMinors = 0, fixedSusp = 0, fixedHidden = 0;

        foreach (var d in dayOrder)
        {
            var ds = new DaySchedule { day = d, data = src.days[d] };
            sched.Add(ds);
            if (ds.data.slots == null) continue;
            bool pool = false;
            foreach (var s in ds.data.slots)
            {
                bool choice = string.IsNullOrEmpty(s.@fixed) && s.choice != null && s.choice.Length > 0;
                if (!string.IsNullOrEmpty(s.@fixed) || choice)
                {
                    EventData e;
                    if (choice)
                    {
                        // 골라 쓰는 슬롯: 아직 안 쓴 후보 가운데, 오늘 이미 온 NPC 는 빼고
                        var opts = new List<EventData>();
                        foreach (var id in s.choice)
                        {
                            EventData c;
                            if (!src.events.TryGetValue(id, out c) || used.Contains(c.id)) continue;
                            bool dup = false;
                            foreach (var x in ds.customers) if (!string.IsNullOrEmpty(c.npc) && x.npc == c.npc) dup = true;
                            if (!dup) opts.Add(c);
                        }
                        if (opts.Count == 0) return null;
                        e = Pick(opts);
                        used.Add(e.id);
                        ds.chosen.Add(e);
                    }
                    else if (!src.events.TryGetValue(s.@fixed, out e)) continue;
                    if (RunRules.IsCustomer(e))
                    {
                        ds.customers.Add(e);
                        Seen(e.npc, d);
                        if (RunRules.IsRealRegular(e))
                        {
                            if (!firstSeen.ContainsKey(e.npc)) firstSeen[e.npc] = d;
                            if (e.npc == "yoon") fixedYoon++;
                            if (e.npc == "park") fixedPark++;
                            if (e.npc == "choi") fixedChoi++;
                        }
                        if (e.minor) fixedMinors++;
                        if (RunRules.HidesFromCctv(e)) fixedHidden++;
                    }
                    else if (RunRules.IsPhone(e) || e.type == "event")
                    {
                        ds.phones.Add(e);
                        if (e.suspicious) fixedSusp++;
                    }
                }
                else if (s.pool == "customer" || s.pool == "phone") pool = true;
                else if (s.pool == "patrol") { pool = true; ds.patrol = true; }
                else if (s.pool == "outside") { pool = true; ds.outside = true; }
            }
            if (pool) poolDays.Add(ds);
        }

        // 날마다 목표 수
        var mim = new Dictionary<int, int>();
        var trp = new Dictionary<int, int>();
        var cap = new Dictionary<int, int>();
        var phoneCap = new Dictionary<int, int>();
        foreach (var ds in poolDays)
        {
            var df = ds.data.difficulty;
            int fixedMon = 0, fixedTrap = 0;
            foreach (var e in ds.customers) { if (RunRules.IsMonster(e)) fixedMon++; if (RunRules.IsTrap(e)) fixedTrap++; }
            mim[ds.day] = System.Math.Max(0, Range(df.mimics, System.Math.Max(df.mimics, df.mimics_max)) - fixedMon);
            trp[ds.day] = System.Math.Max(0, Range(df.traps, System.Math.Max(df.traps, df.traps_max)) - fixedTrap);
            int c = 0, p = 0;
            foreach (var s in ds.data.slots) { if (s.pool == "customer") c++; if (s.pool == "phone") p++; }
            cap[ds.day] = c;
            phoneCap[ds.day] = p;
        }

        // 1) 진짜 단골이 나오는 날
        var realDays = new Dictionary<string, List<int>>();
        var dayIds = new List<int>();
        foreach (var ds in poolDays) if (cap[ds.day] > 0) dayIds.Add(ds.day);

        int yoonNeed = Range(RunRules.YoonMin, RunRules.YoonMax) - fixedYoon;
        int parkNeed = System.Math.Max(0, RunRules.MinPark - fixedPark) + Range(0, 1);   // 12-10: 0~2 번 더 → 0~1 번 더 (단골이 매일 오는 것 같지 않게)
        int choiNeed = System.Math.Max(0, RunRules.MinChoi - fixedChoi) + Range(0, 1);
        if (yoonNeed < 0) return null;
        realDays["yoon"] = PickSpread(dayIds.FindAll(x => x <= RunRules.YoonLastDay), yoonNeed, "yoon");   // 그 뒤로는 실종됐다
        realDays["park"] = PickSpread(dayIds, parkNeed, "park");
        realDays["choi"] = PickSpread(dayIds, choiNeed, "choi");
        if (realDays["yoon"] == null || realDays["park"] == null || realDays["choi"] == null) return null;
        foreach (var kv in realDays)
            foreach (var d in kv.Value)
                if (!firstSeen.ContainsKey(kv.Key) || firstSeen[kv.Key] > d) firstSeen[kv.Key] = d;

        // 2) 위장 단골: 3일차부터, 진짜가 그 전 날까지 한 번은 나온 뒤, 그 날엔 진짜가 안 나온다. 하루에 하나까지.
        int disguises = Range(RunRules.MinDisguises, RunRules.MaxDisguises);
        var fakeAt = new Dictionary<int, string>();
        var options = new List<KeyValuePair<int, string>>();
        foreach (var d in dayIds)
        {
            if (d < RunRules.DisguiseFromDay || mim[d] < 1) continue;
            foreach (var npc in RunRules.Regulars)
                if (firstSeen.ContainsKey(npc) && firstSeen[npc] < d && !realDays[npc].Contains(d))
                    options.Add(new KeyValuePair<int, string>(d, npc));
        }
        Shuffle(options);
        foreach (var o in options)
        {
            if (fakeAt.Count >= disguises) break;
            if (fakeAt.ContainsKey(o.Key)) continue;
            fakeAt[o.Key] = o.Value;
        }
        if (fakeAt.Count < RunRules.MinDisguises) return null;

        // 3) 미성년자
        int minorNeed = System.Math.Max(0, RunRules.MinMinors - fixedMinors) + Range(0, 1);
        var minorDays = PickDays(dayIds, minorNeed);
        if (minorDays == null) return null;

        // 4) CCTV 에 비치지 않는 괴물: 그런 변형이 나올 수 있고 괴물 칸이 남는 날 중에서
        var hiddenOptions = new List<int>();
        foreach (var d in dayIds)
            if (mim[d] - (fakeAt.ContainsKey(d) ? 1 : 0) >= 1 && Hidden(d, used, new HashSet<string>()).Count > 0) hiddenOptions.Add(d);
        var hiddenDays = PickDays(hiddenOptions, System.Math.Max(0, RunRules.MinCctvHidden - fixedHidden));
        if (hiddenDays == null) return null;

        // 5) 하루씩 채운다
        foreach (var ds in poolDays)
        {
            int d = ds.day;
            if (cap[d] == 0) continue;
            var today = new HashSet<string>();
            foreach (var e in ds.customers) if (!string.IsNullOrEmpty(e.npc)) today.Add(e.npc);
            int monstersLeft = mim[d], trapsLeft = trp[d];

            string fake;
            if (fakeAt.TryGetValue(d, out fake))
            {
                var v = Variant(fake, d, used, x => RunRules.IsDisguise(x));
                if (v == null) return null;
                Take(ds, v, used, today);
                monstersLeft--;
            }

            foreach (var npc in RunRules.Regulars)
            {
                if (!realDays[npc].Contains(d)) continue;
                var v = HumanVariant(npc, d, used, ref trapsLeft);
                if (v == null) return null;
                Take(ds, v, used, today);
            }

            if (minorDays.Contains(d))
            {
                var npcs = Npcs("minor", d, used, today, x => x.minor);
                if (npcs.Count == 0) return null;
                var v = HumanVariant(PickNpc(npcs, d), d, used, ref trapsLeft);
                if (v == null) return null;
                Take(ds, v, used, today);
            }

            if (hiddenDays.Contains(d))
            {
                var list = Hidden(d, used, today);
                if (list.Count == 0) return null;
                Take(ds, PickFresh(list, d), used, today);
                monstersLeft--;
            }

            while (monstersLeft > 0 && ds.picked.Count < cap[d])
            {
                var npcs = Npcs("monster", d, used, today, x => RunRules.IsMonster(x) && !RunRules.IsDisguise(x));
                if (npcs.Count == 0) break;
                Take(ds, Variant(PickNpc(npcs, d), d, used, x => RunRules.IsMonster(x) && !RunRules.IsDisguise(x)), used, today);
                monstersLeft--;
            }

            while (trapsLeft > 0 && ds.picked.Count < cap[d])
            {
                var list = Loose(d, used, today, x => RunRules.IsTrap(x));
                if (list.Count == 0) break;
                Take(ds, PickFresh(list, d), used, today);
                trapsLeft--;
            }

            while (ds.picked.Count < cap[d])
            {
                var list = Loose(d, used, today, x => x.truth == "human" && !RunRules.IsTrap(x));
                if (list.Count == 0) return null;
                Take(ds, PickFresh(list, d), used, today);
            }
            if (ds.picked.Count > cap[d]) return null;
            Shuffle(ds.picked);
            ds.customers.AddRange(ds.picked);
        }

        // 6) 전화: 받으면 안 되는 전화를 최소치 이상 섞는다
        var phoneSlots = new List<int>();
        foreach (var ds in poolDays) for (int i = 0; i < phoneCap[ds.day]; i++) phoneSlots.Add(ds.day);
        int suspNeed = System.Math.Max(0, RunRules.MinSuspiciousCalls - fixedSusp) + Range(0, 1);
        Shuffle(phoneSlots);
        for (int i = 0; i < phoneSlots.Count; i++)
        {
            int d = phoneSlots[i];
            bool wantSusp = i < suspNeed;
            var list = new List<EventData>();
            foreach (var e in phonePool)
                if (!used.Contains(e.id) && e.suspicious == wantSusp && Eligible(e, d)) list.Add(e);
            if (list.Count == 0) return null;
            var pick = Pick(list);
            used.Add(pick.id);
            var ds = sched.Find(x => x.day == d);
            ds.pickedPhones.Add(pick);
            ds.phones.Add(pick);
        }

        // 7) 순찰: 그 날 나올 수 있는 이상현상 중 난이도 수만큼 (하루에 같은 종류는 한 번). 매장 순찰과 바깥 순찰을 따로 고른다.
        //    먼저 이상 없는 순찰을 정한다 (그 순찰은 비워 둔다).
        if (src.anomalies != null) PickEmpty(poolDays);
        foreach (var ds in poolDays)
        {
            if (src.anomalies == null) continue;
            var df = ds.data.difficulty;
            if (ds.patrol && !ds.emptyStore) PickAnomalies(ds, false, Range(df.anomalies, System.Math.Max(df.anomalies, df.anomalies_max)));
            if (ds.outside && !ds.emptyOutside) PickAnomalies(ds, true, Range(df.outside, System.Math.Max(df.outside, df.outside_max)));
        }

        // 8) 하루 순서: 손님·전화·순찰이 매번 다른 순서로 온다 (시간대는 날짜 JSON 그대로).
        //    풀 슬롯이 있는 날은 전부 섞되 첫 슬롯은 손님. 고정·골라 쓰는 날(1일차)은 첫 손님(단골)과 마지막 손님(그림자 없는 것)을 두고 가운데만 섞는다.
        foreach (var ds in sched)
        {
            if (ds.data.slots == null) continue;
            var items = new List<string>();
            int ci = 0, pi = 0, chi = 0;
            bool pooled = false;
            foreach (var s in ds.data.slots)
            {
                if (!string.IsNullOrEmpty(s.@fixed)) items.Add(s.@fixed);
                else if (s.choice != null && s.choice.Length > 0) { if (chi < ds.chosen.Count) items.Add(ds.chosen[chi++].id); }
                else if (s.pool == "customer") { pooled = true; if (ci < ds.picked.Count) items.Add(ds.picked[ci++].id); }
                else if (s.pool == "phone") { pooled = true; if (pi < ds.pickedPhones.Count) items.Add(ds.pickedPhones[pi++].id); }
                else if (s.pool == "patrol") { pooled = true; items.Add(RunRules.PatrolToken); }
                else if (s.pool == "outside") { pooled = true; items.Add(RunRules.OutsideToken); }
            }
            if (items.Count != ds.data.slots.Length) continue;   // 못 채운 슬롯이 있으면 날짜 JSON 순서로
            if (pooled)
            {
                Shuffle(items);
                int first = items.FindIndex(id => src.events.ContainsKey(id) && RunRules.IsCustomer(src.events[id]));
                if (first > 0) { var t = items[0]; items[0] = items[first]; items[first] = t; }
            }
            else if (items.Count > 3)
            {
                var middle = items.GetRange(1, items.Count - 2);
                Shuffle(middle);
                for (int i = 0; i < middle.Count; i++) items[i + 1] = middle[i];
            }
            ds.sequence = items;
        }
        return sched;
    }

    List<int> PickDays(List<int> days, int n)
    {
        if (n > days.Count) return null;
        var copy = new List<int>(days);
        Shuffle(copy);
        return copy.GetRange(0, n);
    }

    void Take(DaySchedule ds, EventData e, HashSet<string> used, HashSet<string> today)
    {
        ds.picked.Add(e);
        used.Add(e.id);
        today.Add(e.npc);
        Seen(e.npc, ds.day);
    }

    // ------------------------------------------------------------ 같은 사람이 매일 오지 않게 (12-10)

    readonly Dictionary<string, List<int>> seenDays = new Dictionary<string, List<int>>();   // 이번 시도에서 NPC 가 온 날

    void Seen(string npc, int d)
    {
        if (string.IsNullOrEmpty(npc)) return;
        List<int> l;
        if (!seenDays.TryGetValue(npc, out l)) seenDays[npc] = l = new List<int>();
        l.Add(d);
    }

    // 어제(또는 내일) 온 사람은 1/6, 이번 회차에 많이 온 사람일수록 덜 고른다
    float FreshWeight(string npc, int d)
    {
        List<int> l;
        if (string.IsNullOrEmpty(npc) || !seenDays.TryGetValue(npc, out l)) return 1f;
        bool near = l.Contains(d - 1) || l.Contains(d + 1);
        return (near ? 1f / 6f : 1f) / (1f + 0.8f * l.Count);
    }

    string PickNpc(List<string> npcs, int d)
    {
        float sum = 0f;
        foreach (var n in npcs) sum += FreshWeight(n, d);
        float x = (float)rng.NextDouble() * sum;
        foreach (var n in npcs) { x -= FreshWeight(n, d); if (x <= 0f) return n; }
        return npcs[npcs.Count - 1];
    }

    // 변형 목록에서: 먼저 NPC 를 (변형이 많은 NPC 가 더 자주 뽑히지 않게) 고르고, 그 NPC 의 변형 하나
    EventData PickFresh(List<EventData> list, int d)
    {
        var npcs = new List<string>();
        foreach (var e in list) if (!npcs.Contains(e.npc ?? "")) npcs.Add(e.npc ?? "");
        string n = PickNpc(npcs, d);
        var mine = list.FindAll(e => (e.npc ?? "") == n);
        return Pick(mine);
    }

    // 진짜 단골이 나오는 날: 몇 번 뽑아 보고 이어진 날(어제·내일, 1일차 포함)이 가장 적은 것
    List<int> PickSpread(List<int> days, int n, string npc)
    {
        if (n > days.Count) return null;
        List<int> best = null;
        int bestScore = int.MaxValue;
        List<int> had;
        seenDays.TryGetValue(npc, out had);
        for (int t = 0; t < 8; t++)
        {
            var pick = PickDays(days, n);
            var all = new List<int>(pick);
            if (had != null) all.AddRange(had);
            int score = 0;
            foreach (var a in all) if (all.Contains(a + 1)) score++;
            if (score < bestScore) { best = pick; bestScore = score; }
            if (score == 0) break;
        }
        foreach (var d in best) Seen(npc, d);
        return best;
    }

    // 함정 수가 남았으면 함정 변형을, 아니면 평범한 변형을 우선한다.
    EventData HumanVariant(string npc, int d, HashSet<string> used, ref int trapsLeft)
    {
        var trap = Variant(npc, d, used, x => x.truth == "human" && RunRules.IsTrap(x));
        var plain = Variant(npc, d, used, x => x.truth == "human" && !RunRules.IsTrap(x));
        bool wantTrap = trapsLeft > 0 && trap != null && (plain == null || rng.NextDouble() < 0.4);
        if (wantTrap) { trapsLeft--; return trap; }
        if (plain != null) return plain;
        if (trap != null) { trapsLeft--; return trap; }
        return null;
    }

    EventData Variant(string npc, int d, HashSet<string> used, System.Predicate<EventData> ok)
    {
        List<EventData> all;
        if (npc == null || !byNpc.TryGetValue(npc, out all)) return null;
        var list = new List<EventData>();
        foreach (var e in all) if (!used.Contains(e.id) && ok(e) && Eligible(e, d)) list.Add(e);
        return list.Count == 0 ? null : Pick(list);
    }

    List<string> Npcs(string kind, int d, HashSet<string> used, HashSet<string> today, System.Predicate<EventData> ok)
    {
        var list = new List<string>();
        foreach (var kv in byNpc)
        {
            if (Kind(kv.Key) != kind || today.Contains(kv.Key)) continue;
            if (Variant(kv.Key, d, used, ok) != null) list.Add(kv.Key);
        }
        list.Sort(System.StringComparer.Ordinal);
        return list;
    }

    // CCTV 에 비치지 않는 괴물 변형 (위장 단골 제외)
    List<EventData> Hidden(int d, HashSet<string> used, HashSet<string> today)
    {
        var list = new List<EventData>();
        foreach (var kv in byNpc)
        {
            if (today.Contains(kv.Key)) continue;
            foreach (var e in kv.Value)
                if (!used.Contains(e.id) && RunRules.HidesFromCctv(e) && !RunRules.IsDisguise(e) && Eligible(e, d)) list.Add(e);
        }
        return list;
    }

    // 단골·미성년자·괴물이 아닌 손님 변형 (일반·함정 NPC)
    List<EventData> Loose(int d, HashSet<string> used, HashSet<string> today, System.Predicate<EventData> ok)
    {
        var list = new List<EventData>();
        foreach (var kv in byNpc)
        {
            var k = Kind(kv.Key);
            if ((k != "normal" && k != "trap") || today.Contains(kv.Key)) continue;
            foreach (var e in kv.Value)
                if (!used.Contains(e.id) && !e.minor && ok(e) && Eligible(e, d)) list.Add(e);
        }
        return list;
    }

    bool Eligible(EventData e, int d) { return Eligible(src, e, d); }

    public static bool Eligible(Source src, EventData e, int d)
    {
        var c = e.condition;
        if (c != null)
        {
            if (c.day > d) return false;
            if (c.day_max > 0 && d > c.day_max) return false;
            if (!string.IsNullOrEmpty(c.flag)) return false; // 플래그 조건 이벤트는 무작위 배치에 넣지 않는다
        }
        return RulesKnown(src, e, d);
    }

    // 단서가 가리키는 수칙이 그 날까지 모두 공개됐는지
    public static bool RulesKnown(Source src, EventData e, int d)
    {
        if (e.clues == null) return true;
        foreach (var c in e.clues)
        {
            if (string.IsNullOrEmpty(c.rule)) continue;
            var r = FindRule(src, c.rule);
            if (r != null && !r.hidden && r.day > d) return false;
        }
        return true;
    }

    // 숨은 수칙이 아닌, 그 날까지 공개된 수칙으로 확인되는 단서가 하나 이상 있는지
    public static bool Solvable(Source src, EventData e, int d)
    {
        if (e.clues == null) return false;
        foreach (var c in e.clues)
        {
            var r = FindRule(src, c.rule);
            if (r != null && !r.hidden && r.day <= d) return true;
        }
        return false;
    }

    static RuleData FindRule(Source src, string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var r in src.rules) if (r.id == id) return r;
        return null;
    }

    // ------------------------------------------------------------ 검사

    // 이상 없는 순찰: EmptyFromDay 부터 매장 순찰 하루, 바깥 순찰 하루 (같은 날이 아니게), EmptyExtraChance 로 하나 더 (아직 빈 순찰이 없는 날).
    void PickEmpty(List<DaySchedule> days)
    {
        var store = days.FindAll(d => d.patrol && d.day >= RunRules.EmptyFromDay);
        DaySchedule s = store.Count > 0 ? store[rng.Next(store.Count)] : null;
        if (s != null) s.emptyStore = true;
        var outdoor = days.FindAll(d => d.outside && d.day >= RunRules.EmptyFromDay && d != s);
        if (outdoor.Count > 0) outdoor[rng.Next(outdoor.Count)].emptyOutside = true;
        if (rng.NextDouble() >= RunRules.EmptyExtraChance) return;
        var rest = days.FindAll(d => d.day > RunRules.EmptyFromDay && !d.emptyStore && !d.emptyOutside && (d.patrol || d.outside));
        if (rest.Count == 0) return;
        var x = rest[rng.Next(rest.Count)];
        if (x.patrol && (!x.outside || rng.NextDouble() < 0.5)) x.emptyStore = true; else x.emptyOutside = true;
    }

    // 매장(outside=false) 또는 바깥(outside=true) 이상현상을 n 개 고른다.
    void PickAnomalies(DaySchedule ds, bool outside, int n)
    {
        var ids = new List<string>();
        foreach (var a in src.anomalies.Values) if (a.day <= ds.day && RunRules.IsOutside(a) == outside) ids.Add(a.id);
        ids.Sort(System.StringComparer.Ordinal);
        Shuffle(ids);
        var kinds = new HashSet<string>();
        int picked = 0;
        bool backroom = !outside && ds.patrol && BackroomDay(src, seed, ds.day);
        foreach (var id in ids)
        {
            if (picked >= n) break;
            string kind = src.anomalies[id].kind;
            if (RunRules.AnomalyClashes(kind, kinds)) continue;   // 같은 날 헷갈리는 짝 (둘 다 바닥 발자국)
            if (backroom && kind == "storage_door_open") continue;   // 창고 정리 날은 창고 문을 연다 (12-10)
            if (kinds.Add(kind)) { ds.anomalies.Add(id); picked++; }
        }
    }

    // 배치를 날짜별 실제 손님 목록으로 펼친다.
    // 그 슬롯에 들어갈 수 있는 이벤트인가 (고정이면 그것, 골라 쓰는 슬롯이면 후보 가운데 하나)
    static bool SlotHolds(Slot s, string id)
    {
        if (!string.IsNullOrEmpty(s.@fixed)) return s.@fixed == id;
        return s.choice != null && System.Array.IndexOf(s.choice, id) >= 0;
    }

    public static List<DaySchedule> Expand(Source src, List<DayPlan> plan)
    {
        var order = new List<int>(src.days.Keys);
        order.Sort();
        var result = new List<DaySchedule>();
        foreach (var d in order)
        {
            var ds = new DaySchedule { day = d, data = src.days[d] };
            DayPlan p = null;
            foreach (var x in plan) if (x.day == d) p = x;
            if (p != null && p.anomalies != null) ds.anomalies.AddRange(p.anomalies);
            if (p != null) { ds.emptyStore = p.empty_store; ds.emptyOutside = p.empty_outside; }
            if (ds.data.slots != null)
                foreach (var s in ds.data.slots)
                {
                    if (s.pool == "patrol") ds.patrol = true;
                    if (s.pool == "outside") ds.outside = true;
                }
            if (p != null && p.sequence != null && ds.data.slots != null && p.sequence.Count == ds.data.slots.Length)
            {
                // 배치에 하루 순서가 있으면 그 순서대로
                ds.sequence.AddRange(p.sequence);
                foreach (var id in p.sequence)
                {
                    EventData e;
                    if (id == RunRules.PatrolToken || id == RunRules.OutsideToken || !src.events.TryGetValue(id, out e)) continue;
                    ds.ordered.Add(e);
                    if (RunRules.IsCustomer(e)) ds.customers.Add(e); else ds.phones.Add(e);
                }
                result.Add(ds);
                continue;
            }
            int ci = 0;
            if (ds.data.slots != null)
                foreach (var s in ds.data.slots)
                {
                    EventData e = null;
                    if (!string.IsNullOrEmpty(s.@fixed)) src.events.TryGetValue(s.@fixed, out e);
                    else if (s.choice != null && s.choice.Length > 0)   // 배치에 하루 순서가 없다: 아직 안 넣은 첫 후보
                    {
                        foreach (var id in s.choice)
                        {
                            EventData c;
                            if (src.events.TryGetValue(id, out c) && !ds.ordered.Contains(c)) { e = c; break; }
                        }
                    }
                    else if (s.pool == "customer" && p != null && ci < p.customers.Count) src.events.TryGetValue(p.customers[ci++], out e);
                    else if (s.pool == "phone" && p != null && !string.IsNullOrEmpty(p.phone)) src.events.TryGetValue(p.phone, out e);
                    if (e == null) continue;
                    ds.ordered.Add(e);
                    if (RunRules.IsCustomer(e)) ds.customers.Add(e); else ds.phones.Add(e);
                }
            result.Add(ds);
        }
        return result;
    }

    // hard: 합의한 규칙 위반. soft: 난이도 표와 다름 (최소 등장 때문에 허용)
    public static void Check(Source src, List<DaySchedule> sched, List<string> hard, List<string> soft)
    {
        var seen = new HashSet<string>();
        var firstReal = new Dictionary<string, int>();
        // 얼굴 모델은 변형끼리 나눠 쓴다: 한 회차에서 한 얼굴은 한 사람(NPC)만, 괴물의 얼굴은 한 번만 나온다
        // (본 적 있는 얼굴로 괴물을 알아보거나, 사람과 괴물이 같은 얼굴이지 않게).
        var faceOwner = new Dictionary<string, string>();
        int monsters = 0, minors = 0, susp = 0, yoon = 0, park = 0, choi = 0, fakes = 0, hidden = 0;

        foreach (var ds in sched)
        {
            int d = ds.day;
            if (ds.customers.Count != ds.data.difficulty.customers || ds.customers.Count != RunRules.CustomersPerDay)
                hard.Add(Lang.F("{0}일차 손님 {1}명 ({2}명이어야 함)", d, ds.customers.Count, RunRules.CustomersPerDay));

            var npcs = new HashSet<string>();
            int mon = 0, trap = 0;
            foreach (var e in ds.customers)
            {
                if (!seen.Add(e.id)) hard.Add(Lang.F("{0} 가 한 회차에 두 번 나옴", e.id));
                if (!string.IsNullOrEmpty(e.npc) && !npcs.Add(e.npc)) hard.Add(Lang.F("{0}일차에 {1} 가 두 번 나옴", d, e.npc));
                if (!Solvable(src, e, d)) hard.Add(Lang.F("{0} 는 {1}일차까지의 수칙으로 판별할 단서가 없음", e.id, d));
                if (e.condition != null && (e.condition.day > d || (e.condition.day_max > 0 && d > e.condition.day_max)))
                    hard.Add(Lang.F("{0} 는 {1}일차에 나올 수 없음", e.id, d));
                if (!RulesKnown(src, e, d)) hard.Add(Lang.F("{0} 가 아직 공개되지 않은 수칙을 단서로 씀 ({1}일차)", e.id, d));
                string face = e.appearance != null ? e.appearance.face : null;
                if (!string.IsNullOrEmpty(face))
                {
                    string who = string.IsNullOrEmpty(e.npc) ? e.id : e.npc, had;
                    bool monsterFace = RunRules.IsMonster(e) && !RunRules.IsDisguise(e);
                    if (faceOwner.TryGetValue(face, out had) && (had != who || monsterFace)) hard.Add(Lang.F("{0} 의 얼굴 {1} 를 이 회차에 이미 썼음", e.id, face));
                    faceOwner[face] = who;
                }

                if (RunRules.IsMonster(e)) { monsters++; mon++; }
                if (RunRules.IsTrap(e)) trap++;
                if (e.minor) minors++;
                if (RunRules.HidesFromCctv(e)) hidden++;
                if (RunRules.IsRealRegular(e))
                {
                    if (!firstReal.ContainsKey(e.npc)) firstReal[e.npc] = d;
                    if (e.npc == "yoon") yoon++;
                    if (e.npc == "park") park++;
                    if (e.npc == "choi") choi++;
                    if (e.npc == "yoon" && d > RunRules.YoonLastDay) hard.Add(Lang.F("{0} 진짜 윤 간호사가 실종 뒤({1}일차)에 나옴", e.id, d));
                }
                if (RunRules.IsDisguise(e))
                {
                    fakes++;
                    if (d < RunRules.DisguiseFromDay) hard.Add(Lang.F("{0} 위장 단골이 {1}일차에 나옴", e.id, d));
                    if (!firstReal.ContainsKey(e.npc) || firstReal[e.npc] >= d) hard.Add(Lang.F("{0} 위장 단골이 진짜보다 먼저 나옴", e.id));
                }
            }
            foreach (var e in ds.phones)
            {
                if (!seen.Add(e.id)) hard.Add(Lang.F("{0} 전화가 한 회차에 두 번 나옴", e.id));
                if (e.suspicious) susp++;
            }

            if (ds.sequence.Count > 0)
            {
                var first = ds.sequence[0];
                EventData fe;
                if (!src.events.TryGetValue(first, out fe) || !RunRules.IsCustomer(fe)) hard.Add(Lang.F("{0}일차 첫 슬롯이 손님이 아님 ({1})", d, first));
                bool pooled = false;
                foreach (var s in ds.data.slots) if (!string.IsNullOrEmpty(s.pool)) pooled = true;
                if (!pooled && (!SlotHolds(ds.data.slots[0], ds.sequence[0]) || !SlotHolds(ds.data.slots[ds.data.slots.Length - 1], ds.sequence[ds.sequence.Count - 1])))
                    hard.Add(Lang.F("{0}일차(고정) 첫 손님이나 마지막 손님이 바뀜", d));
                if (ds.patrol && !ds.sequence.Contains(RunRules.PatrolToken)) hard.Add(Lang.F("{0}일차 순서에 순찰이 없음", d));
                if (ds.outside && !ds.sequence.Contains(RunRules.OutsideToken)) hard.Add(Lang.F("{0}일차 순서에 바깥 순찰이 없음", d));
            }
            var df = ds.data.difficulty;
            if ((ds.patrol || ds.outside) && src.anomalies != null)
            {
                int store = 0, outdoor = 0;
                var kinds = new HashSet<string>();
                foreach (var id in ds.anomalies)
                {
                    AnomalyData a;
                    if (!src.anomalies.TryGetValue(id, out a)) { hard.Add(Lang.F("{0}일차 순찰: 없는 이상현상 {1}", d, id)); continue; }
                    if (a.day > d) hard.Add(Lang.F("{0} 는 {1}일차 순찰에 나올 수 없음", id, d));
                    if (!kinds.Add(a.kind)) hard.Add(Lang.F("{0}일차 순찰에 {1} 가 두 번 나옴", d, a.kind));
                    if (RunRules.IsOutside(a)) outdoor++; else store++;
                }
                // 이상 없는 순찰은 0 개여야 한다
                int aMin = ds.patrol && !ds.emptyStore ? df.anomalies : 0, aMax = ds.patrol && !ds.emptyStore ? System.Math.Max(df.anomalies, df.anomalies_max) : 0;
                if (store < aMin || store > aMax) hard.Add(Lang.F("{0}일차 순찰 이상현상 {1} ({2}~{3}이어야 함)", d, store, aMin, aMax));
                int oMin = ds.outside && !ds.emptyOutside ? df.outside : 0, oMax = ds.outside && !ds.emptyOutside ? System.Math.Max(df.outside, df.outside_max) : 0;
                if (outdoor < oMin || outdoor > oMax) hard.Add(Lang.F("{0}일차 바깥 순찰 이상현상 {1} ({2}~{3}이어야 함)", d, outdoor, oMin, oMax));
                if (ds.emptyStore && ds.emptyOutside) hard.Add(Lang.F("{0}일차 매장·바깥 순찰이 둘 다 비었음", d));
                if ((ds.emptyStore || ds.emptyOutside) && d < RunRules.EmptyFromDay) hard.Add(Lang.F("{0}일차는 이상 없는 순찰이 나올 수 없음", d));
            }
            int mMax = System.Math.Max(df.mimics, df.mimics_max), tMax = System.Math.Max(df.traps, df.traps_max);
            if (mon < df.mimics || mon > mMax) soft.Add(Lang.F("{0}일차 닮은 것 {1} (표: {2}~{3})", d, mon, df.mimics, mMax));
            if (trap < df.traps || trap > tMax) soft.Add(Lang.F("{0}일차 함정 {1} (표: {2}~{3})", d, trap, df.traps, tMax));
        }

        if (monsters < RunRules.MinMonsters) hard.Add(Lang.F("괴물 {0} < {1}", monsters, RunRules.MinMonsters));
        if (minors < RunRules.MinMinors) hard.Add(Lang.F("미성년자 {0} < {1}", minors, RunRules.MinMinors));
        if (susp < RunRules.MinSuspiciousCalls) hard.Add(Lang.F("수상한 전화 {0} < {1}", susp, RunRules.MinSuspiciousCalls));
        if (yoon < RunRules.YoonMin || yoon > RunRules.YoonMax) hard.Add(Lang.F("윤 간호사(진짜) {0} ({1}~{2} 이어야 함)", yoon, RunRules.YoonMin, RunRules.YoonMax));
        if (park < RunRules.MinPark) hard.Add(Lang.F("박 대리(진짜) {0} < {1}", park, RunRules.MinPark));
        if (choi < RunRules.MinChoi) hard.Add(Lang.F("최 기사님(진짜) {0} < {1}", choi, RunRules.MinChoi));
        if (hidden < RunRules.MinCctvHidden) hard.Add(Lang.F("CCTV 에 비치지 않는 괴물 {0} < {1}", hidden, RunRules.MinCctvHidden));
        if (fakes < RunRules.MinDisguises || fakes > RunRules.MaxDisguises) hard.Add(Lang.F("위장 단골 {0} (2~3 이어야 함)", fakes));
    }
}
