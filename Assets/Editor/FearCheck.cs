using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Unity -batchmode -executeMethod FearCheck.Run : 무서운 현상이 회차마다 얼마나 자주 나오는지 센다 (12-07).
// 게임과 같은 함수(RunPlanner·RunRules)로 회차 배치를 Seeds 번 만들고, 게임이 그때그때 굴리는 확률
// (순찰 놀람 수·잡무 중 놀람·계산대 놀람·호출벨 흔적)은 같은 확률로 굴려 본다.
// 플레이어가 하는 것에 따라 달라지는 것(창밖 사람·오판의 결과·다시 나오는 놓친 것)은 넣지 않는다.
// 놀람은 조건(볼 수 있는 자리 등)이 안 맞으면 게임에서 빠지기도 하니 실제보다 조금 많게 나온다.
//
// 세기 (12-07, 여섯 축 0~2점, 합 0~12. 축마다 규칙 문서·코드에 적힌 거리·때·반응으로 매긴다. Score):
//  보임   0 사물·빛·소리 변화 / 1 사람이 있다는 증거(발소리·숨·노크·자국·글씨), 사람과 똑같아 보이는 괴물
//         / 2 사람이 아닌 모습(새카만 형체·실사 얼굴·눈·손), 있을 수 없는 곳의 사람(빈 매장·CCTV에만·깜빡일 때만·나)
//  거리   0 내가 찾아가서 본다, 6m 밖 / 1 2~6m에서 일어나거나 그만큼 다가온다 / 2 2m 안·바로 등 뒤·손에 든 것
//  반응   0 가만히 있거나 한 번 일어나고 끝 / 1 스스로 옮기거나 다가온다 / 2 내 시선·위치에 반응한다
//  나     0 상관없음 / 1 내 자리·내 휴대폰·내 집 / 2 나 자신(내 얼굴·이름·모습)
//  무방비 0 보는 앞에서 / 1 등 뒤·안 보는 곳에서 / 2 잡무 중 고개를 못 돌릴 때
//  대가   0 없음 / 1 놓치거나 틀리면 위험도·급여 / 2 그 자리에서 붙잡힘, 엔딩 집계
//  소리 → 본 것처럼 순간이 여럿이면 축마다 가장 센 순간. 강 3 = 6점 이상(절반), 중 2 = 3~5점(4분의 1), 약 1 = 2점 이하.
// 되풀이 (12-07, PLAN_STEAM 2-5): 한 회차에 같은 공포 연출이 나온 최대 횟수, 이틀 연속 같은 연출·같은 놀람이 나온 회차 비율 (FEAR repeat 줄).
public static class FearCheck
{
    const int Seeds = 2000;
    static bool Before;   // 공포 연출을 빼고 센다 (넣기 전과 비교: -fearBefore)
    static bool OldPick;  // 공포 연출을 예전처럼 그날그날 고른다 (회차 배치 전과 비교: -fearOldPick, PLAN_STEAM 2-1)
    static bool OldScares; // 어제 나온 놀람도 그대로 고른다 (회차 기억 전과 비교: -fearOldScares, PLAN_STEAM 2-4)
    static bool NoUnease; // 불쾌한 일상을 빼고 센다 (넣기 전과 비교: -fearNoUnease, 12-13)
    static bool NoCounterPiece; // 계산대 연출을 빼고 센다 (넣기 전과 비교: -fearNoCounterPiece, 12-10 REVIEW_FEAR_1210 1)
    static HashSet<string> scaresYesterday = new HashSet<string>();   // 게임의 GameState.scaresYesterday

    [MenuItem("Tools/Check Fear")]
    public static void Run()
    {
        Before = CmdArgs.Has("-fearBefore");
        OldPick = CmdArgs.Has("-fearOldPick");
        OldScares = CmdArgs.Has("-fearOldScares");
        NoCounterPiece = CmdArgs.Has("-fearNoCounterPiece");
        NoUnease = CmdArgs.Has("-fearNoUnease");
        var repo = new DataRepository();
        repo.Load();
        var src = repo.PlannerSource();
        var labels = new Dictionary<string, string>();
        var tierOf = new Dictionary<string, int>();

        var sumTier = new double[8, 4];
        var zeroStrong = new int[8];
        var strongHist = new int[8, 5];
        var storeZeroStrong = new int[8]; var storeZeroAny = new int[8]; var storeDays = new int[8]; var storeStrong = new double[8];
        var outZeroStrong = new int[8]; var outZeroAny = new int[8]; var outDays = new int[8]; var outStrong = new double[8];
        var monsters = new double[8];
        var runAppear = new Dictionary<string, int>();
        var runTotal = new Dictionary<string, int>();
        var dayAppear = new Dictionary<string, int[]>();
        var runStrong = new List<int>();
        int runsWithDullDay = 0;
        var dullDaysHist = new int[8];
        // 되풀이 (2-5)
        var spMaxRun = new List<int>();
        var spMaxOf = new Dictionary<string, int>();   // 연출마다 한 회차 최대 횟수
        int spConsecRuns = 0, scareConsecRuns = 0, spSameLevelRuns = 0;
        var spLevelMaxRun = new List<int>();
        double spConsecPairs = 0, scareConsecPairs = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            var plan = RunPlanner.Build(src, seed, new List<string>());
            RunRules.PlanSetPieces(seed, plan, (dp, outdoor) => PatrolKinds(repo, dp, outdoor));   // 게임의 EnsurePlan 과 같다
            var rng = new System.Random(unchecked(seed * 7349 + 101));
            var seenRun = new HashSet<string>();
            int strongRun = 0, dull = 0;
            int yoonLast = 0;
            var spCount = new Dictionary<string, int>();
            var spLevelCount = new Dictionary<string, int>();   // 같은 연출·같은 단계
            var prevSp = new HashSet<string>();
            var prevScare = new HashSet<string>();
            scaresYesterday = new HashSet<string>();
            var cpPlan = RunRules.CounterPiecePlan(seed);
            var unease = Before || NoUnease ? null : UneaseRules.Plan(seed, plan, (dp, outdoor) => PatrolKinds(repo, dp, outdoor));
            JumpRules.Day[] jumps = null;
            var shown = new List<string>();   // 게임의 GameState.setPiecesShown: 연출 단계 (RunRules.SetPieceLevel, PLAN_STEAM 2-2)
            int spPairs = 0, scarePairs = 0;
            foreach (var p in plan)
                foreach (var id in p.customers) { var e = repo.Get(id); if (e != null && e.npc == "yoon" && e.truth == "human") yoonLast = Mathf.Max(yoonLast, p.day); }

            for (int day = 1; day <= 7; day++)
            {
                var p = plan.Find(x => x.day == day);
                var today = new List<KeyValuePair<string, string>>();   // (현상, 어디서: store / outside / counter / story)
                System.Action<string, string> add = (k, where) => today.Add(new KeyValuePair<string, string>(k, where));
                bool hasStore = p != null && p.sequence.Contains(RunRules.PatrolToken);
                bool hasOut = p != null && p.sequence.Contains(RunRules.OutsideToken);
                if (p == null && day == 1) { hasStore = hasOut = false; }

                // ---- 매장 순찰
                if (hasStore)
                {
                    var kinds = new List<string>();
                    foreach (var id in p.anomalies) { AnomalyData a; if (repo.Anomalies.TryGetValue(id, out a) && !RunRules.IsOutside(a)) { kinds.Add(a.kind); add(a.kind, "store"); Label(labels, a.kind, a.label); } }
                    int steps = 0;
                    foreach (var entry in p.chores)
                    {
                        var parts = RunRules.ChoreHead(entry).Split(':');
                        ChoreData c;
                        if (!repo.Chores.TryGetValue(parts[0], out c)) continue;
                        var ids = RunRules.ChoreStepIds(entry);
                        if (ids != null) steps += ids.Length; else foreach (var st in c.steps) if (st.from_day <= day) steps++;
                        if (parts.Length < 2 || c.odds == null) continue;
                        foreach (var o in c.odds)
                            if (o.id == parts[1])
                            {
                                string k = string.IsNullOrEmpty(o.kind) ? c.id + ":" + o.id : o.kind;
                                add(k, "store"); Label(labels, k, "잡무 · " + o.label);
                            }
                    }
                    string threat = RunRules.PatrolThreat(seed, day, kinds, p.chores, p.empty_store);
                    // 공포 연출 (RunRules.SetPiece): 겹치는 놀람은 이번 순찰에서 빠진다. CCTV 화면을 쓰는 연출이 있으면 호출벨 뒤 CCTV 도 없다
                    string sp = Before ? "" : OldPick ? RunRules.SetPiece(seed, day, false, kinds, p.chores, threat) : p.setpiece_store;
                    if (threat == RunRules.StalkerKind) { add("stalker", "store"); Label(labels, "stalker", "등 뒤의 형체"); }
                    if (threat == "bell")
                    {
                        add("bell", "store"); Label(labels, "bell", "순찰 중 호출벨");
                        if (day >= RunRules.BellTraceFromDay && rng.Next(100) < RunRules.BellTraceChance)
                        {
                            var bk = new List<string> { "ring", "breath" };
                            if (day >= RunRules.BellCctvFromDay && sp != "cctv_me") { bk.Add("cctv"); bk.Add("cctv"); }
                            string k = "bell_" + bk[rng.Next(bk.Count)];
                            add(k, "store");
                        }
                    }
                    if (sp != "") { int lv = RunRules.SetPieceLevel(sp, day, shown); shown.Add(sp + ":" + lv); add("set:" + sp + "@" + lv, "store"); }
                    var done = new List<string>();
                    if (sp == "ice_knock") done.Add("freezer");
                    if (sp == "tag_door") done.Add("storage_knock");
                    Scares(RunRules.ScareInside, day, rng, done, today, "store", "scare:");
                    // 잡무 중 놀람: 단계마다 굴리고, 놀란 바로 다음 단계는 띄운다 (ChoreScareGapSec)
                    int d = Mathf.Clamp(day, 0, RunRules.ChoreScareChance.Length - 1), cnt = 0;
                    bool gap = false;
                    for (int i = 0; i < steps; i++)
                    {
                        if (gap) { gap = false; continue; }
                        if (cnt >= RunRules.ChoreScareMax[d] || rng.Next(100) >= RunRules.ChoreScareChance[d]) continue;
                        var ck = RunRules.ScareKinds(RunRules.ScareChore, day);
                        ck.RemoveAll(done.Contains);
                        NotYesterday(ck);
                        if (ck.Count == 0) break;
                        string k = ck[rng.Next(ck.Count)];
                        done.Add(k); cnt++; gap = true;
                        add("chore:" + k, "store");
                    }
                }
                // ---- 바깥 순찰
                if (hasOut)
                {
                    var okinds = new List<string>();
                    foreach (var id in p.anomalies) { AnomalyData a; if (repo.Anomalies.TryGetValue(id, out a) && RunRules.IsOutside(a)) { okinds.Add(a.kind); add(a.kind, "outside"); Label(labels, a.kind, "바깥 · " + a.label); } }
                    string sp = Before ? "" : OldPick ? RunRules.SetPiece(seed, day, true, okinds, p.chores, "") : p.setpiece_outside;
                    if (sp != "") { int lv = RunRules.SetPieceLevel(sp, day, shown); shown.Add(sp + ":" + lv); add("set:" + sp + "@" + lv, "outside"); }
                    var odone = new List<string>();
                    if (sp == "out_store_me") odone.Add("out_store_dark");
                    if (sp == "out_glass_writing") odone.Add("out_glass");
                    if (sp == "out_bus") odone.Add("out_car");
                    if (sp == "out_cctv_pole") odone.Add("out_steps");
                    Scares(RunRules.ScareOutside, day, rng, odone, today, "outside", "scare:");
                }
                // ---- 계산대
                int cd = Mathf.Clamp(day, 0, RunRules.CounterScareChance.Length - 1);
                if (rng.Next(100) < RunRules.CounterScareChance[cd])
                {
                    var ck = RunRules.ScareKinds(RunRules.ScareCounter, day);
                    NotYesterday(ck);
                    if (ck.Count > 0) add("counter:" + ck[rng.Next(ck.Count)], "counter");
                }
                // ---- 계산대 연출 (12-10, RunRules.CounterPieces): 회차 씨앗으로 7일치를 정해 둔다. 게임에서는 줄 선 손님이 계속 있으면 빠질 수도 있다
                if (!Before && !NoCounterPiece && cpPlan[day] != "") add("cpiece:" + cpPlan[day].Replace(':', '@'), "counter");
                // ---- 불쾌한 일상 (12-13, UneaseRules): 순찰에서 하나 나오면 놀람 하나가 빠지고, 계산대에서 나오는 날은 계산대 놀람이 쉰다 (GameController.Unease.cs)
                if (unease != null)
                {
                    var u = unease[day];
                    if (u.counter != "") { today.RemoveAll(x => x.Key.StartsWith("counter:")); add("unease:" + u.counter.Replace(':', '@'), "counter"); }
                    if (hasStore) foreach (var k in u.inside) { DropOneScare(today, "store"); add("unease:" + k.Replace(':', '@'), "store"); }
                    if (hasOut && u.outside != "") { DropOneScare(today, "outside"); add("unease:" + u.outside.Replace(':', '@'), "outside"); }
                    if (jumps == null) jumps = JumpRules.Plan(seed, plan, (dp, outdoor) => PatrolKinds(repo, dp, outdoor), unease);
                    if (hasStore && jumps[day].inside != "") { DropOneScare(today, "store"); add("jump:" + jumps[day].inside.Replace(':', '@'), "store"); }
                    if (hasStore && jumps[day].extra != "") { DropOneScare(today, "store"); add("jump:" + jumps[day].extra.Replace(':', '@'), "store"); }
                    if (hasOut && jumps[day].outside != "") { DropOneScare(today, "outside"); add("jump:" + jumps[day].outside.Replace(':', '@'), "outside"); }
                }
                if (p != null)
                {
                    foreach (var id in p.customers)
                    {
                        var e = repo.Get(id);
                        if (e == null) continue;
                        if (RunRules.IsMonster(e)) monsters[day]++;
                        if (e.npc == "yoon" && e.truth == "human" && day == yoonLast) add("story:yoon_followed", "story");
                        bool fakeYoon = e.npc == "yoon" && e.truth != "human" && day > yoonLast;
                        if (fakeYoon) add("story:fake_yoon", "story");
                        // 괴물 손님 (6일차 하은·실종 뒤 가짜 윤은 아래·위에서 따로 센다. 1일차 그림자 없는 것은 골라 쓰는 슬롯이라 p.customers 에 없다)
                        else if (RunRules.IsMonster(e) && !RunRules.IsSeniorFake(e))
                            add(RunRules.IsDisguise(e) ? "cust:disguise" : "cust:mimic", "counter");
                    }
                    if (!string.IsNullOrEmpty(p.delivery)) { var e = repo.Get(p.delivery); if (RunRules.IsMonster(e)) add("story:delivery_monster", "counter"); }
                }
                // ---- 날마다 정해진 이야기
                if (day == 1) add("story:shadow", "counter");
                if (day == 4) { add("story:commute_watcher", "story"); add("story:home_follow", "story"); }
                if (day == 5) { add("story:police", "story"); add("story:home_door", "story"); }
                if (day == 6) { add("story:senior_fake", "counter"); add("story:home_follow", "story"); }
                if (day == 7) { add("story:commute_follower", "story"); add("story:manager_fake", "counter"); }

                // ---- 세기
                var t = new int[4];
                int ss = 0, sa = 0, os = 0, oa = 0;
                foreach (var kv in today)
                {
                    int tier = Tier(kv.Key, day);
                    t[tier]++;
                    string key = kv.Key;
                    tierOf[key] = Mathf.Max(tierOf.ContainsKey(key) ? tierOf[key] : 0, tier);
                    Inc(runTotal, key);
                    if (seenRun.Add(key)) Inc(runAppear, key);
                    if (!dayAppear.ContainsKey(key)) dayAppear[key] = new int[8];
                    dayAppear[key][day]++;
                    if (kv.Value == "store") { if (tier == 3) ss++; if (tier >= 2) sa++; }
                    if (kv.Value == "outside") { if (tier == 3) os++; if (tier >= 2) oa++; }
                }
                // 되풀이: 연출(set:)과 놀람(순찰·잡무·계산대·바깥, scare:·chore:·counter:)
                var todaySpLevel = today.Select(x => x.Key).Where(x => x.StartsWith("set:")).ToList();
                var todaySp = new HashSet<string>(todaySpLevel.Select(x => x.Split('@')[0]));
                foreach (var k in todaySpLevel) Inc(spLevelCount, k);
                // 놀람은 종류 이름만 (순찰·잡무 중·계산대의 '깜빡임'은 같은 것): 게임의 GameState.scaresToday 와 같다
                var todayScare = new HashSet<string>(today.Select(x => x.Key).Where(x => x.StartsWith("scare:") || x.StartsWith("chore:") || x.StartsWith("counter:")).Select(RawScare));
                foreach (var k in todaySp) { Inc(spCount, k); if (prevSp.Contains(k)) spPairs++; }
                foreach (var k in todayScare) if (prevScare.Contains(k)) scarePairs++;
                prevSp = todaySp; prevScare = todayScare;
                scaresYesterday = todayScare;
                for (int k = 1; k <= 3; k++) sumTier[day, k] += t[k];
                if (t[3] == 0) zeroStrong[day]++;
                strongHist[day, Mathf.Min(t[3], 4)]++;
                strongRun += t[3];
                if (day >= 2 && t[3] == 0) dull++;
                if (hasStore) { storeDays[day]++; storeStrong[day] += ss; if (ss == 0) storeZeroStrong[day]++; if (sa == 0) storeZeroAny[day]++; }
                if (hasOut) { outDays[day]++; outStrong[day] += os; if (os == 0) outZeroStrong[day]++; if (oa == 0) outZeroAny[day]++; }
            }
            runStrong.Add(strongRun);
            spMaxRun.Add(spCount.Count == 0 ? 0 : spCount.Values.Max());
            int lmax = spLevelCount.Count == 0 ? 0 : spLevelCount.Values.Max();
            if (lmax >= 2) spSameLevelRuns++;
            spLevelMaxRun.Add(lmax);
            foreach (var kv in spCount) spMaxOf[kv.Key] = Mathf.Max(spMaxOf.ContainsKey(kv.Key) ? spMaxOf[kv.Key] : 0, kv.Value);
            if (spPairs > 0) spConsecRuns++;
            if (scarePairs > 0) scareConsecRuns++;
            spConsecPairs += spPairs; scareConsecPairs += scarePairs;
            if (dull > 0) runsWithDullDay++;
            dullDaysHist[Mathf.Min(dull, 7)]++;
        }

        // ---- 결과
        Debug.Log("FEAR seeds=" + Seeds + (Before ? " (연출 빼고)" : "") + (OldPick ? " (연출을 그날그날 고름)" : "") + (OldScares ? " (어제 놀람도 고름)" : ""));
        for (int day = 1; day <= 7; day++)
        {
            Debug.Log(string.Format("FEAR day{0} strong={1:0.00} mid={2:0.00} weak={3:0.00} P(strong=0)={4:0.0}% hist0..4+={5} monsters={6:0.00}"
                + " | store strong={7:0.00} P(store strong=0)={8:0.0}% P(store strong+mid=0)={9:0.0}%"
                + " | outside strong={10:0.00} P(out strong=0)={11:0.0}% P(out strong+mid=0)={12:0.0}%",
                day, sumTier[day, 3] / Seeds, sumTier[day, 2] / Seeds, sumTier[day, 1] / Seeds, 100.0 * zeroStrong[day] / Seeds,
                string.Join("/", Enumerable.Range(0, 5).Select(i => (100.0 * strongHist[day, i] / Seeds).ToString("0")).ToArray()),
                monsters[day] / Seeds,
                storeDays[day] > 0 ? storeStrong[day] / storeDays[day] : 0, storeDays[day] > 0 ? 100.0 * storeZeroStrong[day] / storeDays[day] : 0, storeDays[day] > 0 ? 100.0 * storeZeroAny[day] / storeDays[day] : 0,
                outDays[day] > 0 ? outStrong[day] / outDays[day] : 0, outDays[day] > 0 ? 100.0 * outZeroStrong[day] / outDays[day] : 0, outDays[day] > 0 ? 100.0 * outZeroAny[day] / outDays[day] : 0));
        }
        runStrong.Sort();
        Debug.Log(string.Format("FEAR run strong total mean={0:0.0} min={1} p10={2} p50={3} p90={4} max={5}",
            runStrong.Average(), runStrong[0], runStrong[Seeds / 10], runStrong[Seeds / 2], runStrong[Seeds * 9 / 10], runStrong[Seeds - 1]));
        Debug.Log("FEAR runs with a day(2~7) without strong scare=" + (100.0 * runsWithDullDay / Seeds).ToString("0.0") + "% dull days hist 0..7="
            + string.Join("/", dullDaysHist.Select(x => (100.0 * x / Seeds).ToString("0.0")).ToArray()));
        spMaxRun.Sort();
        Debug.Log(string.Format("FEAR repeat setpiece max-per-run mean={0:0.00} p50={1} p90={2} max={3} runs(max>=3)={4:0.0}% | consecutive-day same setpiece runs={5:0.0}% pairs/run={6:0.00}"
            + " | consecutive-day same scare runs={7:0.0}% pairs/run={8:0.00} | per kind max: {9}",
            spMaxRun.Average(), spMaxRun[Seeds / 2], spMaxRun[Seeds * 9 / 10], spMaxRun[Seeds - 1], 100.0 * spMaxRun.Count(x => x >= 3) / Seeds,
            100.0 * spConsecRuns / Seeds, spConsecPairs / Seeds, 100.0 * scareConsecRuns / Seeds, scareConsecPairs / Seeds,
            string.Join(" ", spMaxOf.OrderBy(kv => kv.Key).Select(kv => kv.Key.Substring(4) + "=" + kv.Value).ToArray())));
        spLevelMaxRun.Sort();
        Debug.Log(string.Format("FEAR repeat setpiece same level: runs with a repeat={0:0.0}% max-per-run p90={1} max={2}",
            100.0 * spSameLevelRuns / Seeds, spLevelMaxRun[Seeds * 9 / 10], spLevelMaxRun[Seeds - 1]));
        foreach (var key in runAppear.Keys.OrderByDescending(k => Tier(k, 7)).ThenBy(k => k))
        {
            var days = dayAppear[key];
            var sb = new System.Text.StringBuilder();
            for (int day = 1; day <= 7; day++) sb.Append(days[day] == 0 ? "-" : (100.0 * days[day] / Seeds).ToString("0")).Append(day < 7 ? "/" : "");
            string nk = key.Split('@')[0];
            string lab = labels.ContainsKey(key) ? labels[key] : Names.ContainsKey(key) ? Names[key] : Names.ContainsKey(nk) ? Names[nk] + " · 단계 " + key.Substring(nk.Length + 1) : key;
            Debug.Log(string.Format("FEAR kind {0} tier={1} score7={6} \"{2}\" run={3:0.0}% perRun={4:0.00} dayPct={5}", key, tierOf[key], lab,
                100.0 * runAppear[key] / Seeds, runTotal[key] / (double)Seeds, sb, Score(key, 7)));
        }
        Debug.Log("FEAR done");
    }

    // 순찰 놀람: 그날 수(RunRules.ScareCount)만큼, 이번 순찰에 안 나온 종류에서
    static void Scares(string[] table, int day, System.Random rng, List<string> done, List<KeyValuePair<string, string>> today, string where, string prefix)
    {
        int n = RunRules.ScareCount(day, rng.NextDouble());
        string last = null;
        for (int i = 0; i < n; i++)
        {
            var kinds = RunRules.ScareKinds(table, day);
            kinds.RemoveAll(done.Contains);
            if (kinds.Count > 1 && last != null) kinds.Remove(last);
            NotYesterday(kinds);
            if (kinds.Count == 0) return;
            string k = kinds[rng.Next(kinds.Count)];
            done.Add(k); last = k;
            today.Add(new KeyValuePair<string, string>(prefix + k, where));
        }
    }

    // 어제 나온 놀람은 다른 것이 남아 있으면 뺀다 (GameController.NotYesterday 와 같다)
    static void NotYesterday(List<string> kinds)
    {
        if (OldScares || scaresYesterday.Count == 0) return;
        if (kinds.Exists(k => !scaresYesterday.Contains(k))) kinds.RemoveAll(scaresYesterday.Contains);
    }

    // 순찰 놀람(scare:) 하나를 뺀다 (GameController.UneaseDid 가 남은 놀람 때를 하나 지우는 것과 같다)
    static void DropOneScare(List<KeyValuePair<string, string>> today, string where)
    {
        int i = today.FindLastIndex(x => x.Value == where && x.Key.StartsWith("scare:"));
        if (i >= 0) today.RemoveAt(i);
    }

    static string RawScare(string key) { int i = key.IndexOf(':'); return i < 0 ? key : key.Substring(i + 1); }

    static int Tier(string key, int day)
    {
        int s = Score(key, day);
        return s >= 6 ? 3 : s >= 3 ? 2 : 1;
    }

    // 여섯 축 점수의 합 (맨 위 주석). 주석의 숫자는 보임·거리·반응·나·무방비·대가.
    static int Score(string key, int day)
    {
        switch (key)
        {
            // 매장 이상현상: 가만히 놓여 있고 내가 찾아간다 (놓치면 위험도: 대가 1)
            case "standing_figure": case "cctv_figure": return 3;            // 2·0·0·0·0·1
            case "wet_footprints": case "handprints": return 2;              // 1·0·0·0·0·1
            case "unseen_steps": return 4;                                   // 혼자 찍히는 발자국: 소리가 멀리서 부르고, 내 앞에서 멈춘다 1·1·1·0·0·1
            // 바깥 이상현상 (StoreWorld.OutsideFear: 다가가면 움직인다)
            case "out_figure": return day >= RunRules.RunnerFromDay ? 8 : 5; // 달려와 덮침 2·2·2·0·0·2 / 돌아보고 몇 걸음 2·0·2·0·0·1
            case "out_lying_figure": return day >= 6 ? 7 : 6;                // 6일차~ 1.9m에서 일어남 2·2·2·0·0·1 / 고개를 홱 2·1·2·0·0·1
            case "out_shutter_open": case "out_window_face": case "out_eyes": return 6;   // 2·1·2·0·0·1
            case "out_vend_cans": return 2;                                  // 자판기에서 한 줄로 도로를 건너오는 캔 1·0·0·0·0·1 (12-10)
            case "out_road_footprints": return 2;                            // 1·0·0·0·0·1
            // 잡무 이상 변형
            case "walkin_watcher": return 6;                                 // 2·1·2·0·0·1
            case "walkin_posters": return 6;                                 // 일하는 중 노크, 내 얼굴 1·0·0·2·2·1
            case "mop_prints": case "freezer_hands": case "recycle_shoes": return 2;   // 1·0·0·0·0·1
            case "walkin:chime": return 2;                                   // 0·0·0·0·1·1
            case "storage_figure": return 7;                                 // 창고 선반 뒤 구석, 1m 앞에서 보고 눈을 떼면 이쪽을 본다 2·2·1·0·1·1 (12-10)
            case "backroom:door": return 5;                                  // 일하는 중 등 뒤에서 문이 닫히고 불이 나감, 바깥 노크 1·2·0·0·2·0 (12-10)
            // 순찰 위협
            case "stalker": return 10;                                       // 2·2·2·0·2·2
            case "bell_cctv": return 8;                                      // 2·2·2·1·1·0
            case "bell_breath": return 4;                                    // 1·2·0·1·0·0
            case "bell": case "bell_ring": return 3;                          // 0·0·0·1·1·1 / 0·2·0·1·0·0
            // 순찰 중 놀람
            case "scare:storage_knock": return 3;                            // 1·1·0·0·1·0
            case "scare:can_fall": case "scare:ceiling": case "scare:freezer": return 3;  // 0·1·1·0·1·0
            case "scare:curtain": return 2;                                  // 0·1·1·0·0·0
            case "scare:flicker": return 1;                                  // 0·0·1·0·0·0
            case "scare:music_dip": return 0;
            // 잡무 중 놀람 (고개를 못 돌린다: 무방비 2)
            case "chore:flicker": return day >= 5 ? 6 : 3;                   // + 등 뒤 숨소리 1·2·1·0·2·0 / 0·0·1·0·2·0
            case "chore:shelf_spill": return day >= 4 ? 5 : 4;               // + 건너편 발소리 1·1·1·0·2·0 / 0·1·1·0·2·0
            case "chore:breath": return 5;                                   // 1·2·0·0·2·0
            case "chore:microwave": return 4;                                // 0·1·1·0·2·0
            // 계산대 놀람
            case "counter:ceiling": case "counter:can_fall": return 3;       // 0·1·1·0·1·0
            case "counter:storage_knock": return 2;                          // 1·0·0·0·1·0
            case "counter:freezer": return 2;                                // 0·0·1·0·1·0
            case "counter:music_dip": return 0;
            case "counter:cctv_glimpse": return 4;                           // 계산대 CCTV 화면 속에만 잠깐, 보면 없다 2·0·2·0·0·0 (12-10)
            // 계산대 연출 (12-10): 손님을 보낸 뒤 대화창을 내린 틈. 계산대 안에서는 뒤를 돌아볼 수 없다
            case "cpiece:door_steps@1": return 5;                            // 발자국이 내 앞까지, 호출벨 1·2·1·1·0·0
            case "cpiece:door_steps@2": return 6;                            // + CCTV 에만 그 자리에 사람 2·2·1·1·0·0
            case "cpiece:cctv_behind@1": return 8;                           // CCTV 속 내 바로 뒤, 보면 없다 2·2·2·1·1·0
            case "cpiece:cctv_behind@2": return 9;                           // 어깨 바로 뒤, 귓가 숨소리 2·2·2·1·2·0
            case "cpiece:desk_rise@1": return 9;                             // 긁는 소리, 긴 정적, 눈앞에서 벌떡 2·2·2·0·2·1 (12-15)
            case "cpiece:desk_rise@2": return 10;                            // + 깜깜해졌다 더 가까이
            case "cpiece:cctv_turn@1": return 6;                             // CCTV 속 등 돌린 것이 돌아서서 계산대까지 걸어온다 2·1·2·0·1·0 (12-16)
            case "cpiece:cctv_turn@2": return 7;                             // + 앞을 보면 한순간 진짜로 2·2·2·0·1·0
            case "cpiece:under_hand@1": return 6;                            // 발끝을 톡톡, 내려다보면 하얀 손 2·1·2·0·1·0
            case "cpiece:under_hand@2": return 8;                            // + 발목을 잡아당긴다 2·2·2·0·2·0
            case "cpiece:twin_queue@1": return 5;                            // 손님 뒤 줄에 똑같은 사람 2·0·2·0·1·0
            case "cpiece:twin_queue@2": return 7;                            // + 손님 어깨 바로 뒤에 붙어 있다 2·1·2·0·2·0
            case "cpiece:repeat_visit@1": return 4;                          // 같은 손님이 또 와서 똑같이 묻는다 1·0·2·0·1·0
            case "cpiece:repeat_visit@2": return 6;                          // + 세 번째엔 나가지 않는다 2·1·2·0·1·0
            case "cpiece:cctv_aisle@1": return 6;                            // CCTV 속 통로, 안 볼 때마다 다가와 3m 2·1·2·0·1·0 (12-10)
            case "cpiece:cctv_aisle@2": return 7;                            // 계산대 바로 앞, 앞을 보면 한순간 진짜로 2·2·2·0·1·0                              // 문 유리 밖의 나 → 깜빡, 계산대 바로 앞 2·2·2·2·0·0
            // 불쾌한 일상 (12-13): 형체도 큰 소리도 없이 그럴 리 없는 평범한 일. 대가는 없다
            case "unease:point_fall@1": return 4;                            // 멀리 선 손님이 가리키자 떨어진다, 보고 나면 제자리 1·1·2·0·0·0
            case "unease:point_fall@2": return 6;                            // 나를 가리킨다, 등 뒤 담배가 어깨 너머로 1·2·2·1·0·0
            case "unease:lights_wave@1": return 2;                           // 불이 한 줄씩 나에게 0·1·1·0·0·0
            case "unease:lights_wave@2": return 4;                           // 내 앞에서 멈췄다가 덮는다 0·2·2·0·0·0
            case "unease:talk_beside@1": return 4;                           // 내 옆 빈자리에 인사 1·2·0·1·0·0
            case "unease:talk_beside@2": return 5;                           // 나가는 발소리가 둘 1·2·1·1·0·0
            case "unease:receipt_count@1": case "unease:receipt_count@2": return 3;   // 손에 든 집계표 1·2·0·0·0·0
            case "unease:walkin_turn@1": case "unease:walkin_turn@2": return 8;       // 돌아서면 바로 앞 2·2·2·0·2·0
            case "unease:bell_prank@1": return 5;                            // 세 번째는 미친 듯이, 보는 순간 그친다 1·0·2·1·1·0
            case "unease:cooler_push@1": case "unease:cooler_push@2": return 2;       // 1·0·1·0·0·0
            case "unease:stool_sit@1": case "unease:stool_sit@2": return 2;           // 1·0·1·0·0·0
            case "unease:out_cooler_wave@1": return 2;                       // 유리 너머 1·0·1·0·0·0
            case "unease:out_cooler_wave@2": return 3;                       // 나와 가까운 문 하나가 다시 1·1·1·0·0·0
            case "unease:out_chair_turn@1": case "unease:out_chair_turn@2": return 3;   // 안 보는 사이 나를 향해 0·0·2·0·1·0
            case "unease:out_trash_breath@1": return 2;                      // 0·1·1·0·0·0
            case "unease:out_trash_breath@2": return 4;                      // 다가가면 숨을 참는다 1·1·2·0·0·0
            // 바깥 놀람
            // 깜짝 놀라는 일 (12-15, JumpRules)
            case "jump:creeper@1": case "jump:creeper@2": return 10;         // 눈을 뗄 때마다 가까이, 등 뒤까지 오면 얼굴 2·2·2·0·2·2
            case "jump:neck_turn@1": return 7;                               // 등 돌린 것이 목만 돌려 웃는다 2·1·2·0·1·1
            case "jump:neck_turn@2": return 9;                               // + 깜빡이면 코앞 2·2·2·0·1·2
            case "jump:rush_prints@1": return 6;                             // 발자국이 달려와 코앞에서 멈춘다 1·2·2·0·1·0
            case "jump:rush_prints@2": return 7;                             // + 내 둘레를 돌아 등 뒤 1·2·2·0·2·0
            case "jump:freeze_behind@1": case "jump:freeze_behind@2": return 10;   // 몸이 굳어 돌아보고, 앞에 얼굴 2·2·2·0·2·2
            case "jump:glass_lag@1": return 7;                               // 유리 속 내가 늦게 따라오다 웃는다 2·1·2·0·1·1
            case "jump:glass_lag@2": return 8;                               // + 유리 바로 앞에서 두드린다 2·2·2·0·1·1
            case "jump:phone_front@1": return 6;                             // 앞에서 찍힌 내 얼굴 사진 2·0·2·1·1·0
            case "jump:phone_front@2": return 7;                             // + 코앞에서 한 장 더, 숨소리 2·1·2·1·1·0
            case "jump:silent_knob@1": return 5;                             // 소리 없이 내려가는 손잡이 1·0·2·1·1·0
            case "jump:silent_knob@2": return 7;                             // + 한참 쥐고 있다가 쾅 1·2·2·1·1·0
            case "jump:cooler_burst@1": return 6;                            // 눈앞 냉장고 문이 터지듯 열린다 1·2·2·0·1·0
            case "jump:cooler_burst@2": return 7;
            case "jump:out_bag_lunge@1": return 6;                           // 봉투가 나에게 튄다 1·2·2·0·1·0
            case "jump:out_bag_lunge@2": return 7;
            case "jump:out_car_start@1": return 7;                           // 시동·전조등·경적 2·2·2·0·1·0
            case "jump:out_car_start@2": return 9;                           // + 전조등 속에 선 사람
            case "jump:out_door_bang@1": return 6;                           // 철문을 안에서 1·2·2·0·1·0
            case "jump:out_door_bang@2": return 7;
            case "scare:out_steps": return 5;                                // 1·1·2·0·1·0
            case "scare:out_can": return 4;                                  // 0·2·1·0·1·0
            case "scare:out_store_dark": return day >= 5 ? 4 : 2;            // + 유리문 안 사람 2·1·1·0·0·0 / 0·1·1·0·0·0
            case "scare:out_trash": return 3;                                // 0·1·1·0·1·0
            case "scare:out_glass": return 2;                                // 1·1·0·0·0·0
            case "scare:out_car": return 2;                                  // 0·1·1·0·0·0
            // 공포 연출 (RunRules.PlanSetPieces), "@단계" (RunRules.SetPieceLevel, PLAN_STEAM 2-2)
            case "set:counter_me@1": return 3;                               // 바코드 소리만 0·0·0·1·2·0
            case "set:counter_me@2": return 8;                               // 깜빡일 때 계산대 안의 나 2·1·1·2·2·0
            case "set:counter_me@3": return 10;                              // 깜빡일 때마다 다가와 눈앞 1m 2·2·2·2·2·0
            case "set:photo_me@1": return 6;                                 // 내 뒷모습 1·1·0·2·2·0
            case "set:photo_me@2": return 8;                                 // 뒤에 사람 2·2·0·2·2·0
            case "set:parcel_me@1": case "set:parcel_me@2": return 7;        // 1·2·0·2·2·0 (단계 2 는 손에 든 상자 안에서 긁는다)
            case "set:ice_knock@1": return 5;                                // 1·2·0·0·2·0
            case "set:ice_knock@2": return 6;                                // + 뚜껑 쿵 1·2·1·0·2·0
            case "set:out_store_me@1": return 6;                             // 2·1·1·2·0·0
            case "set:out_store_me@2": return 9;                             // 따라와 유리에 붙고 등 뒤 숨소리 2·2·2·2·1·0
            case "set:out_glass_writing@1": return 6;                        // 보는 앞에서 '아직'이 써지고 안에서 똑 1·1·2·1·1·0
            case "set:out_glass_writing@2": return 7;                        // 보는 앞에서 '들어와', 안에서 손바닥으로 쾅 쾅 1·1·2·1·2·0
            case "set:cctv_me@1": return 6;                                  // 화면 속 내가 따라 하지 않고 돌아서 렌즈를 본다 1·1·2·2·0·0
            case "set:cctv_me@2": return 7;                                  // + 화면이 튈 때마다 카메라에 더 가까이, 카메라 바로 밑 2·1·2·2·0·0
            case "set:tag_door@1": return 6;                                 // 문 밑 내 사원증, 다가가면 끌려 들어간다 1·2·2·1·0·0
            case "set:tag_door@2": return 7;                                 // + 문 안쪽에서 쿵, 문이 들썩인다 1·2·2·1·1·0
            case "set:out_bus@1": return 6;                                  // 불 꺼진 버스, 한순간 창가마다 이쪽을 보는 사람과 나 2·0·2·2·0·0
            case "set:out_bus@2": return 7;                                  // 다시 켜지면 꽉 차 모두 이쪽 창에서 본다 2·1·2·2·0·0
            case "set:out_vend@1": return 6;                                 // 길 건너 자판기 앞에 등 진 사람, 보면 깜빡 없고 발치로 캔 2·1·2·0·1·0 (12-10)
            case "set:out_vend@2": return 7;                                 // 돌아서고 길 한가운데로, 발치로 캔 2·2·2·0·1·0
            case "set:out_cctv_pole@1": return 7;                            // 따라 돌던 카메라가 등 뒤 어둠(3.6m)을 향하고, 돌아보면 한순간 사람 2·1·1·1·2·0
            case "set:out_cctv_pole@2": return 9;                            // 등 뒤 1.7m, 카메라가 도는 동안 바로 뒤 숨소리 2·2·2·1·2·0
            case "set:out_store_call@1": return 4;                           // 빈 매장 번호로 걸려 온 전화 0·0·1·2·1·0
            case "set:out_store_call@2": return 5;                           // + 그 번호로 '밖에 추워요. 들어와요.' 0·0·1·2·2·0
            case "set:shadow_me@1": return 6;                                // 일하는 동안 내 그림자 뒤로 다가와 선 그림자, 바로 뒤 숨소리 1·2·1·0·2·0
            case "set:shadow_me@2": return 8;                                // + 고개를 내 어깨 옆으로, 손을 내 그림자 어깨에 1·2·2·1·2·0
            // 손님 (계산대 1m, 판단이 엔딩 집계에 들어간다)
            case "cust:disguise": case "story:fake_yoon": case "story:senior_fake": case "story:manager_fake": return 6;   // 나를 아는 척 1·2·0·1·0·2
            case "cust:mimic": case "story:shadow": return 5;                // 1·2·0·0·0·2
            case "story:delivery_monster": return 4;                         // 1·2·0·0·0·1
            case "story:police": return 4;                                   // 1·2·0·1·0·0
            // 이야기
            case "story:commute_follower": return 5;                         // 7.5m 뒤 새카만 사람 2·0·2·0·1·0
            case "story:home_follow": return 5;                              // 1·1·2·0·1·0
            case "story:home_door": return 5;                                // 1·1·1·1·1·0
            case "story:yoon_followed": return 4;                            // 2·1·1·0·0·0
            case "story:commute_watcher": return 2;                          // 1·0·0·1·0·0
        }
        return 1;   // 그 밖의 이상현상·잡무 변형: 가만히 달라진 물건 0·0·0·0·0·1
    }

    static readonly Dictionary<string, string> Names = new Dictionary<string, string>
    {
        { "bell_ring", "호출벨 받으러 가니 벨이 한 번 더" }, { "bell_breath", "호출벨 받으러 가니 내 자리에서 숨소리" }, { "bell_cctv", "호출벨 받으러 가니 CCTV 속 내 바로 뒤에 사람" },
        { "scare:can_fall", "놀람 · 캔이 떨어져 구른다" }, { "scare:ceiling", "놀람 · 위층에서 끄는 소리" }, { "scare:storage_knock", "놀람 · 창고 문 안쪽 두드림" },
        { "scare:freezer", "놀람 · 냉동고 뚜껑 밀리는 소리" }, { "scare:curtain", "놀람 · 워크인 커튼이 젖혀진다" }, { "scare:flicker", "놀람 · 형광등 깜빡임" },
        { "scare:music_dip", "놀람 · 배경 소리 늘어짐" }, { "scare:out_can", "바깥 놀람 · 굴러오는 캔" }, { "scare:out_car", "바깥 놀람 · 지나가는 차" },
        { "scare:out_trash", "바깥 놀람 · 쓰레기 더미 바스락" }, { "scare:out_store_dark", "바깥 놀람 · 매장 불 꺼짐" }, { "scare:out_steps", "바깥 놀람 · 따라오는 발소리" },
        { "scare:out_glass", "바깥 놀람 · 빈 매장 안에서 유리 두드림" },
        { "chore:shelf_spill", "잡무 중 · 진열대 물건 쏟아짐" }, { "chore:flicker", "잡무 중 · 형광등 꺼짐(5일차~ 등 뒤 숨소리)" }, { "chore:microwave", "잡무 중 · 전자레인지 혼자 돎" },
        { "chore:breath", "잡무 중 · 바로 등 뒤 숨소리" },
        { "counter:ceiling", "계산대 놀람 · 위층 소리" }, { "counter:storage_knock", "계산대 놀람 · 창고 두드림" }, { "counter:can_fall", "계산대 놀람 · 캔 떨어짐" },
        { "counter:freezer", "계산대 놀람 · 냉동고" }, { "counter:music_dip", "계산대 놀람 · 배경 소리" }, { "counter:cctv_glimpse", "계산대 놀람 · CCTV 화면 속에만 잠깐 선 사람" },
        { "unease:point_fall", "불쾌한 일상 · 손님이 가리키면 물건이 쏟아진다 (2 내 등 뒤 담배)" }, { "unease:lights_wave", "불쾌한 일상 · 출입문부터 차례로 꺼져 오는 불" },
        { "unease:talk_beside", "불쾌한 일상 · 내 옆 빈자리에 인사하는 손님" }, { "unease:receipt_count", "불쾌한 일상 · 나간 손님이 하나 적은 집계표" },
        { "unease:walkin_turn", "불쾌한 일상 · 워크인에서 돌아서면 바로 앞에 손님" }, { "unease:bell_prank", "불쾌한 일상 · 창고 일 중 장난 호출벨" },
        { "unease:cooler_push", "불쾌한 일상 · 안쪽에서 밀려 나오는 음료" }, { "unease:stool_sit", "불쾌한 일상 · 혼자 빠졌다 들어가는 의자" },
        { "unease:out_cooler_wave", "불쾌한 일상 · 유리 너머 차례로 여닫히는 냉장고 문" }, { "unease:out_chair_turn", "불쾌한 일상 · 볼 때마다 나를 향한 파라솔 의자" },
        { "unease:out_trash_breath", "불쾌한 일상 · 숨 쉬는 쓰레기봉투" },
        { "cpiece:cctv_aisle", "계산대 연출 · CCTV 속 통로의 사람이 안 볼 때마다 다가온다" },
        { "cpiece:cctv_turn", "계산대 연출 · CCTV 속 등 돌린 것이 돌아서서 걸어온다" },
        { "cpiece:under_hand", "계산대 연출 · 계산대 밑 하얀 손" }, { "cpiece:twin_queue", "계산대 연출 · 손님 뒤 줄에 똑같은 사람" }, { "cpiece:repeat_visit", "계산대 연출 · 같은 손님이 또 와서 똑같이 묻는다" },
        { "cpiece:door_steps", "계산대 연출 · 아무도 없이 계산대 앞까지 오는 젖은 발자국" }, { "cpiece:cctv_behind", "계산대 연출 · CCTV 속 내 바로 뒤" }, { "cpiece:desk_rise", "계산대 연출 · 계산대 밑에서 벌떡 일어서는 것" },
        { "jump:creeper", "깜짝 · 눈을 뗄 때마다 다가오는 것" }, { "jump:cooler_burst", "깜짝 · 안에서 걷어차이는 냉장고 문" }, { "jump:out_bag_lunge", "깜짝 · 튀어 오는 쓰레기봉투" },
        { "jump:neck_turn", "깜짝 · 등 돌린 채 목만 돌려 웃는 것" }, { "jump:rush_prints", "깜짝 · 달려오는 맨발 자국" }, { "jump:freeze_behind", "깜짝 · 굳은 몸으로 돌아봤다 앞을 보면" },
        { "jump:glass_lag", "깜짝 · 늦게 따라오는 유리 속 나" }, { "jump:phone_front", "깜짝 · 앞에서 찍힌 내 얼굴 사진" }, { "jump:silent_knob", "깜짝 · 소리 없이 내려가는 창고 문 손잡이" },
        { "jump:out_car_start", "깜짝 · 시동 걸리는 뒷마당 차" }, { "jump:out_door_bang", "깜짝 · 안에서 치는 뒷문" },
        { "set:counter_me", "연출 · 빈 계산대 바코드 소리 (2 깜빡일 때 계산대 안의 나, 3 다가온다)" }, { "set:ice_knock", "연출 · 냉동고 안에서 두드림" },
        { "set:parcel_me", "연출 · 내 이름이 적힌 택배, 상자 안 두드림" }, { "set:out_store_me", "연출 · 불이 깜빡일 때 유리 안쪽의 나" },
        { "set:out_glass_writing", "연출 · 김 서린 유리 글씨 '들어오지 마', 보는 앞에서 한 줄 더" }, { "set:photo_me", "연출 · 모르는 번호가 보낸 내 뒷모습 사진" },
        { "set:cctv_me", "연출 · CCTV 속 내가 따라 하지 않고 렌즈를 본다" }, { "set:tag_door", "연출 · 창고 문 밑 내 사원증이 끌려 들어간다" },
        { "set:shadow_me", "연출 · 일하는 동안 내 그림자 뒤로 그림자가 하나 더 (2 어깨에 손)" },
        { "set:out_bus", "연출 · 불 꺼진 버스, 한순간 창가마다 이쪽을 보는 사람과 나" }, { "set:out_vend", "연출 · 길 건너 자판기 앞에서 버튼을 누르는 사람 (2 돌아서 다가온다)" },
        { "set:out_cctv_pole", "연출 · 골목 방범 카메라가 따라 돌다 등 뒤 어둠을 향한다, 돌아보면 한순간 사람" }, { "set:out_store_call", "연출 · 빈 매장 번호로 걸려 온 전화 (2 '밖에 추워요. 들어와요.')" },
        { "story:yoon_followed", "윤 간호사 마지막 방문 · 뒤따라가는 사람" }, { "story:fake_yoon", "실종 뒤 찾아온 가짜 윤 간호사" },
        { "story:senior_fake", "6일차 하은의 얼굴을 한 것" }, { "story:manager_fake", "7일차 밤에 온 가짜 점장" }, { "story:commute_follower", "7일차 출근길 따라오는 사람" },
        { "story:shadow", "1일차 그림자 손님" }, { "story:commute_watcher", "4일차 출근길 지켜보는 사람" }, { "story:home_follow", "퇴근길 따라오는 구두 소리" },
        { "story:home_door", "5일차 문밖에서 멈추는 발소리" }, { "story:police", "5일차 경찰 문답" }, { "story:delivery_monster", "사람이 아닌 물류 기사" },
        { "cust:mimic", "괴물 손님 (사람 모습, 단서로만 구별)" }, { "cust:disguise", "위장 단골 (나를 아는 척)" },
    };

    static List<string> PatrolKinds(DataRepository repo, DayPlan p, bool outside) { return RunRules.PatrolKinds(repo.Anomalies, p, outside); }

    static void Label(Dictionary<string, string> d, string k, string v) { if (!d.ContainsKey(k)) d[k] = v; }
    static void Inc(Dictionary<string, int> c, string k) { int v; c.TryGetValue(k, out v); c[k] = v + 1; }
}
