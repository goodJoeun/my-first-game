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
// 세기 (판단 기준):
//  강 3: 무언가가 나를 향해 움직이거나 덮치는 것, 나를 겨눈 것, 사람·얼굴이 갑자기 보이는 것
//  중 2: 사람의 흔적·형체가 가만히 있는 것, 사람 짓 같은 소리·움직임 (두드림·커튼·깜빡임)
//  약 1: 가만히 달라진 물건, 주변 소리
public static class FearCheck
{
    const int Seeds = 2000;
    static bool Before;   // 공포 연출을 빼고 센다 (넣기 전과 비교: -fearBefore)

    [MenuItem("Tools/Check Fear")]
    public static void Run()
    {
        Before = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fearBefore") >= 0;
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

        for (int seed = 0; seed < Seeds; seed++)
        {
            var plan = RunPlanner.Build(src, seed, new List<string>());
            var rng = new System.Random(unchecked(seed * 7349 + 101));
            var seenRun = new HashSet<string>();
            int strongRun = 0, dull = 0;
            int yoonLast = 0;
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
                    if (threat == RunRules.StalkerKind) { add("stalker", "store"); Label(labels, "stalker", "등 뒤의 형체"); }
                    if (threat == "bell")
                    {
                        add("bell", "store"); Label(labels, "bell", "순찰 중 호출벨");
                        if (day >= RunRules.BellTraceFromDay && rng.Next(100) < RunRules.BellTraceChance)
                        {
                            var bk = new List<string> { "ring", "breath" };
                            if (day >= RunRules.BellCctvFromDay) { bk.Add("cctv"); bk.Add("cctv"); }
                            string k = "bell_" + bk[rng.Next(bk.Count)];
                            add(k, "store");
                        }
                    }
                    // 공포 연출 (RunRules.SetPiece): 겹치는 놀람은 이번 순찰에서 빠진다
                    string sp = Before ? "" : RunRules.SetPiece(seed, day, false, kinds, p.chores, threat);
                    if (sp != "") add("set:" + sp, "store");
                    var done = new List<string>();
                    if (sp == "ice_knock") done.Add("freezer");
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
                    string sp = Before ? "" : RunRules.SetPiece(seed, day, true, okinds, p.chores, "");
                    if (sp != "") add("set:" + sp, "outside");
                    var odone = new List<string>();
                    if (sp == "out_store_me") odone.Add("out_store_dark");
                    if (sp == "out_glass_writing") odone.Add("out_glass");
                    Scares(RunRules.ScareOutside, day, rng, odone, today, "outside", "scare:");
                }
                // ---- 계산대
                int cd = Mathf.Clamp(day, 0, RunRules.CounterScareChance.Length - 1);
                if (rng.Next(100) < RunRules.CounterScareChance[cd])
                {
                    var ck = RunRules.ScareKinds(RunRules.ScareCounter, day);
                    if (ck.Count > 0) add("counter:" + ck[rng.Next(ck.Count)], "counter");
                }
                if (p != null)
                {
                    foreach (var id in p.customers)
                    {
                        var e = repo.Get(id);
                        if (e == null) continue;
                        if (RunRules.IsMonster(e)) monsters[day]++;
                        if (e.npc == "yoon" && e.truth == "human" && day == yoonLast) add("story:yoon_followed", "story");
                        if (e.npc == "yoon" && e.truth != "human" && day > yoonLast) add("story:fake_yoon", "story");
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
                for (int k = 1; k <= 3; k++) sumTier[day, k] += t[k];
                if (t[3] == 0) zeroStrong[day]++;
                strongHist[day, Mathf.Min(t[3], 4)]++;
                strongRun += t[3];
                if (day >= 2 && t[3] == 0) dull++;
                if (hasStore) { storeDays[day]++; storeStrong[day] += ss; if (ss == 0) storeZeroStrong[day]++; if (sa == 0) storeZeroAny[day]++; }
                if (hasOut) { outDays[day]++; outStrong[day] += os; if (os == 0) outZeroStrong[day]++; if (oa == 0) outZeroAny[day]++; }
            }
            runStrong.Add(strongRun);
            if (dull > 0) runsWithDullDay++;
            dullDaysHist[Mathf.Min(dull, 7)]++;
        }

        // ---- 결과
        Debug.Log("FEAR seeds=" + Seeds + (Before ? " (연출 빼고)" : ""));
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
        foreach (var key in runAppear.Keys.OrderByDescending(k => Tier(k, 7)).ThenBy(k => k))
        {
            var days = dayAppear[key];
            var sb = new System.Text.StringBuilder();
            for (int day = 1; day <= 7; day++) sb.Append(days[day] == 0 ? "-" : (100.0 * days[day] / Seeds).ToString("0")).Append(day < 7 ? "/" : "");
            string lab = labels.ContainsKey(key) ? labels[key] : Names.ContainsKey(key) ? Names[key] : key;
            Debug.Log(string.Format("FEAR kind {0} tier={1} \"{2}\" run={3:0.0}% perRun={4:0.00} dayPct={5}", key, tierOf[key], lab,
                100.0 * runAppear[key] / Seeds, runTotal[key] / (double)Seeds, sb));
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
            if (kinds.Count == 0) return;
            string k = kinds[rng.Next(kinds.Count)];
            done.Add(k); last = k;
            today.Add(new KeyValuePair<string, string>(prefix + k, where));
        }
    }

    static int Tier(string key, int day)
    {
        switch (key)
        {
            // 매장 이상현상
            case "standing_figure": case "cctv_figure": case "handprints": case "wet_footprints": return 2;
            // 바깥 이상현상 (StoreWorld.OutsideFear: 다가가면 움직인다)
            case "out_figure": return day >= RunRules.RunnerFromDay ? 3 : 2;
            case "out_shutter_open": case "out_lying_figure": case "out_window_face": case "out_eyes": return 3;
            case "out_road_footprints": return 2;
            // 잡무 이상 변형
            case "walkin_watcher": case "walkin_posters": return 3;
            case "mop_prints": case "freezer_hands": case "recycle_shoes": case "walkin:chime": return 2;
            // 순찰 위협
            case "stalker": case "bell_cctv": return 3;
            case "bell": case "bell_ring": case "bell_breath": return 2;
            // 놀람
            case "scare:storage_knock": case "scare:curtain": case "scare:flicker": case "scare:out_store_dark": case "scare:out_glass": return 2;
            case "scare:out_steps": return 3;
            case "chore:breath": return 3;
            case "chore:shelf_spill": return day >= 4 ? 3 : 2;
            case "chore:flicker": return day >= 5 ? 3 : 2;
            case "chore:microwave": return 2;
            case "counter:storage_knock": return 2;
            // 공포 연출 (RunRules.SetPiece)
            case "set:counter_me": return day >= RunRules.CounterMeSeenFromDay ? 3 : 2;
            case "set:ice_knock": return day >= 4 ? 3 : 2;
            case "set:parcel_me": case "set:out_store_me": case "set:out_glass_writing": case "set:photo_me": return 3;
            // 이야기
            case "story:yoon_followed": case "story:fake_yoon": case "story:senior_fake": case "story:manager_fake": case "story:commute_follower": return 3;
            case "story:shadow": case "story:commute_watcher": case "story:home_follow": case "story:home_door": case "story:police": case "story:delivery_monster": return 2;
        }
        if (key.StartsWith("story:") || key.StartsWith("new:")) return 2;
        return 1;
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
        { "counter:freezer", "계산대 놀람 · 냉동고" }, { "counter:music_dip", "계산대 놀람 · 배경 소리" },
        { "set:counter_me", "연출 · 빈 계산대 바코드 소리 (4일차~ 깜빡일 때 계산대 안의 나)" }, { "set:ice_knock", "연출 · 냉동고 안에서 두드림" },
        { "set:parcel_me", "연출 · 내 이름이 적힌 택배, 상자 안 두드림" }, { "set:out_store_me", "연출 · 불이 깜빡일 때 유리 안쪽의 나" },
        { "set:out_glass_writing", "연출 · 김 서린 유리 글씨 '들어오지 마'" }, { "set:photo_me", "연출 · 모르는 번호가 보낸 내 뒷모습 사진" },
        { "story:yoon_followed", "윤 간호사 마지막 방문 · 뒤따라가는 사람" }, { "story:fake_yoon", "실종 뒤 찾아온 가짜 윤 간호사" },
        { "story:senior_fake", "6일차 하은의 얼굴을 한 것" }, { "story:manager_fake", "7일차 밤에 온 가짜 점장" }, { "story:commute_follower", "7일차 출근길 따라오는 사람" },
        { "story:shadow", "1일차 그림자 손님" }, { "story:commute_watcher", "4일차 출근길 지켜보는 사람" }, { "story:home_follow", "퇴근길 따라오는 구두 소리" },
        { "story:home_door", "5일차 문밖에서 멈추는 발소리" }, { "story:police", "5일차 경찰 문답" }, { "story:delivery_monster", "사람이 아닌 물류 기사" },
    };

    static void Label(Dictionary<string, string> d, string k, string v) { if (!d.ContainsKey(k)) d[k] = v; }
    static void Inc(Dictionary<string, int> c, string k) { int v; c.TryGetValue(k, out v); c[k] = v + 1; }
}
