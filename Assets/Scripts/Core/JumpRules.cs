using System.Collections.Generic;

// 깜짝 놀라는 일 (12-15, 사용자: "집중해서 게임하다가 놀랄 수 있는 이상현상이나 요소를 추가해달라 … 순찰 중 봉투가 갑자기 움직인다거나,
// 뒷마당 차에 시동이 걸린다거나 … 실내 잡무 중에는 슬렌더맨처럼 시선을 돌리면 점점 가까워지는 귀신").
// 놀람·연출처럼 이상현상이 아니다: 신고할 것도, 위험도도 없다. 다른 것과 다른 점은 예고가 없고 크고 가깝다는 것.
// 내가 그 앞까지 갔을 때(바깥·냉장고) 또는 등을 돌리고 일할 때(다가오는 것) 일어난다. 같은 자리여도 안 나오는 날이 있어야 놀란다.
//  바깥 (Outside, 3일차~. 순찰 다섯 번 가운데 하루는 쉰다)
//   out_bag_lunge  쓰레기 더미 앞을 지나는데 봉투 하나가 내 쪽으로 확 튄다 (2: 조용해진 뒤 발치까지 한 번 더)
//   out_car_start  뒷마당에 세워 둔 차에 시동이 걸리며 전조등과 경적이 나를 덮친다. 뚝 꺼진다 (2: 깜깜한 뒤 전조등이 한 번 더, 차와 나 사이에 누가 서 있다)
//   out_door_bang  뒷문 앞을 지나는데 안에서 철문을 부술 듯이 친다 (2: 조용해진 뒤 문이 스르르 열렸다가 쾅 닫힌다)
//  매장 (Inside, 2일차~)
//   creeper        (12-19 뺐다: CreeperDays = 0) 잡무를 하나 마치고 고개를 들면 먼 통로에 팔이 긴 것이 서 있다. 보는 동안엔 가만히, 눈을 떼면(일하는 동안도) 가까워진다.
//                  한참 마주 보면 물러갔다가 다시 온다. 신고서를 쓰느라 눈을 떼도 가까워진다. 등 뒤까지 오면 얼굴을 들이댄다 (순찰 시간을 잃는다)
//   cooler_burst   냉장고 앞에 서면 문이 안에서 걷어찬 듯 열리며 캔이 쏟아져 나온다 (2: 매장 불까지 한순간 나간다)
//  매장 덧 (InsideExtra, 12-16 사용자 6가지 가운데 셋 + 비슷한 것 셋. 2일차~ 하루 하나, 위의 매장 것과 따로. StoreWorld.JumpMore.cs·JumpMore2.cs)
//   neck_turn      통로 끝에 등을 돌린 새카만 것이 서 있다. 보고 있으면 몸은 그대로인 채 목만 우두둑 180도 돌아가 나를 보고 씨익 웃는다
//                  (2: 불이 깜빡이면 그 모습 그대로 바로 앞에 와 있다)
//   rush_prints    발소리가 우다다 나며 맨발 자국이 엄청 빠르게 찍히며 나에게 달려와 코앞에서 멈춘다 (2: 멈췄다가 내 둘레를 한 바퀴 돌아 등 뒤에서 멈춘다)
//   freeze_behind  등 뒤에서 숨소리. 돌아보려는데 몸이 안 움직인다. 겨우 돌아보면 아무도 없다. 숨을 돌리고 앞을 보면 바로 앞에 있다
//                  (2: 앞으로 돌아서는 것도 천천히밖에 안 돼, 그것이 화면 안으로 들어온다)
//   glass_lag      냉장고 유리에 비친 내가 반 박자 늦게 따라오다 혼자 내 등 뒤를 보고, 돌아봤다 다시 보면 나를 보고 웃는다 (2: 유리 바로 앞까지 와서 두드린다)
//   phone_front    휴대폰에 모르는 번호의 사진: 지금 내 얼굴, 바로 앞에서 찍었다 (2: 한 장 더, 코에 닿을 만큼 가까이서. 코앞에서 숨소리)
//   silent_knob    매장 소리가 잦아들고, 창고 문 손잡이가 소리 없이 끝까지 내려갔다가 놓인다 (2: 한 번 더, 한참 그대로 있다가 쾅)
public static class JumpRules
{
    public static readonly string[] Inside = { "creeper:2", "cooler_burst:2" };
    public static readonly string[] Outside = { "out_bag_lunge:3", "out_car_start:3", "out_door_bang:3" };
    public static readonly string[] InsideExtra = { "neck_turn:3", "rush_prints:2", "freeze_behind:3", "glass_lag:3", "phone_front:2", "silent_knob:2" };
    public const float ExtraFirstSec = 30f;        // 덧 놀람은 순찰 시작 뒤 이만큼 지나서부터
    public static bool IsExtra(string s) { string k = UneaseRules.Kind(s); foreach (var e in InsideExtra) if (UneaseRules.Kind(e) == k) return true; return false; }
    public const int Level2FromDay = 5;
    // 한 회차에 다가오는 것이 나오는 날 (넣을 수 있는 날이 모자라면 적다).
    // 0: 뺐다 (12-19 사용자: 붙잡을 때 얼굴·손 그림이 "너무 이미지를 갖다 붙인 느낌"). 코드는 jumpForce·봇으로만 부른다.
    public const int CreeperDays = 0;
    public const float CreeperLoseSec = 20f;       // 붙잡히면 흘러가 버리는 순찰 시간
    public const float PatrolFirstSec = 12f;

    public class Day { public string inside = "", outside = "", extra = ""; }

    // 그날 잡무의 단계 수 (워크인·창고 안 일은 빼고: 거기서는 다가올 통로가 없다)
    static int OpenSteps(DayPlan p)
    {
        int n = 0;
        if (p.chores == null) return 0;
        foreach (var c in p.chores)
        {
            string id = RunRules.ChoreHead(c).Split(':')[0];
            if (id == "walkin" || id == "backroom") continue;
            var ids = RunRules.ChoreStepIds(c);
            n += ids != null ? ids.Length : 3;
        }
        return n;
    }

    // [day]. 회차 씨앗과 배치로 7일치를 한 번에 (저장 파일에는 적지 않는다: 다시 정해도 같다)
    public static Day[] Plan(int seed, List<DayPlan> plan, System.Func<DayPlan, bool, List<string>> kindsOf, UneaseRules.Day[] unease)
    {
        var days = new Day[8];
        for (int d = 0; d < days.Length; d++) days[d] = new Day();
        if (plan == null) return days;
        var rng = new System.Random(unchecked(seed * 9151 + 2203));

        // 매장: 다가오는 것을 먼저 알맞은 날에, 나머지 날 가운데 둘에 냉장고
        var scored = new List<KeyValuePair<int, int>>();
        for (int d = 2; d <= 7; d++)
        {
            var p = plan.Find(x => x.day == d);
            if (p == null || !Has(p, RunRules.PatrolToken)) continue;
            if (OpenSteps(p) < 2 || !CreeperFits(seed, p, kindsOf, unease)) continue;
            scored.Add(new KeyValuePair<int, int>(rng.Next(100) + (p.setpiece_store == "shadow_me" || p.setpiece_store == "counter_me" ? 60 : 0), d));
        }
        if (scored.Count > 2 && scored[0].Value == 2 && rng.Next(100) < 45) scored.RemoveAt(0);   // 2일차는 넣을 수 있는 날이 거의 늘이라 회차마다 같아진다
        scored.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value));
        for (int i = 0; i < scored.Count && i < CreeperDays; i++) days[scored[i].Value].inside = "creeper:" + Level(scored[i].Value);
        var rest = new List<int>();
        for (int d = 2; d <= 7; d++)
        {
            var p = plan.Find(x => x.day == d);
            if (p == null || days[d].inside != "" || !Has(p, RunRules.PatrolToken)) continue;
            var ks = kindsOf != null ? kindsOf(p, false) : null;
            if (ks != null && ks.Contains("fridge_open")) continue;
            if (unease != null && unease[d].Inside("cooler_push") != null) continue;   // 같은 유리문
            rest.Add(d);
        }
        for (int i = 0; i < 2 && rest.Count > 0; i++)
        {
            int j = rng.Next(rest.Count);
            days[rest[j]].inside = "cooler_burst:" + Level(rest[j]);
            rest.RemoveAt(j);
        }

        // 바깥: 안 나온 것부터, 이틀 연속 같은 것은 없다. 하루는 쉰다
        var outs = new List<int>();
        for (int d = 3; d <= 7; d++) { var p = plan.Find(x => x.day == d); if (p != null && Has(p, RunRules.OutsideToken)) outs.Add(d); }
        if (outs.Count >= 5) outs.RemoveAt(1 + rng.Next(outs.Count - 1));
        var used = new Dictionary<string, int>();
        string last = null;
        foreach (int d in outs)
        {
            var p = plan.Find(x => x.day == d);
            string best = null;
            int bestScore = int.MaxValue;
            foreach (var k in RunRules.ScareKinds(Outside, d))
            {
                if (Clash(k, p.setpiece_outside, kindsOf != null ? kindsOf(p, true) : null, unease != null ? unease[d].outside : "")) continue;
                int u;
                used.TryGetValue(k, out u);
                int score = u * 100 + (k == last ? 1000 : 0) + rng.Next(50);
                if (score < bestScore) { bestScore = score; best = k; }
            }
            last = best;
            if (best == null) continue;
            used[best] = (used.ContainsKey(best) ? used[best] : 0) + 1;
            days[d].outside = best + ":" + System.Math.Max(Level(d), System.Math.Min(2, used[best]));
        }

        // 매장 덧: 매장 순찰이 있는 날마다 하나. 안 나온 것부터, 어제 것은 피하고, 다시 나오면 한 단계 위 (늦은 날은 처음이어도 2).
        // 다른 놀이에 쓰는 rng 와 따로 (위의 배치를 바꾸지 않게)
        var xr = new System.Random(unchecked(seed * 6007 + 911));
        var xlv = new Dictionary<string, int>();
        string xlast = null;
        for (int d = 2; d <= 7; d++)
        {
            var p = plan.Find(x => x.day == d);
            if (p == null || !Has(p, RunRules.PatrolToken)) { xlast = null; continue; }
            var all = RunRules.ScareKinds(InsideExtra, d).FindAll(k => k != xlast && !ExtraClash(k, days[d].inside, kindsOf != null ? kindsOf(p, false) : null));
            if (all.Count == 0) { xlast = null; continue; }
            var fresh = all.FindAll(k => !xlv.ContainsKey(k));
            var pool = fresh.Count > 0 ? fresh : all;
            string pick = pool[xr.Next(pool.Count)];
            int prev;
            xlv.TryGetValue(pick, out prev);
            int lv = System.Math.Min(2, System.Math.Max(prev + 1, Level(d)));
            xlv[pick] = lv;
            days[d].extra = pick + ":" + lv;
            xlast = pick;
        }
        return days;
    }

    static int Level(int day) { return day >= Level2FromDay ? 2 : 1; }

    static bool Has(DayPlan p, string token) { return p.sequence == null || p.sequence.Count == 0 || p.sequence.Contains(token); }

    // 다가오는 것: 사람이 서 있는 이상현상·등 뒤의 형체·호출벨과 같은 순찰에는 없다 (무엇이 무엇인지 헷갈리고, 벨을 받으러 뛰어야 한다)
    static readonly string[] Standing = { "standing_figure", "cctv_figure", "storage_figure", "walkin_watcher", "unseen_steps" };
    public static bool CreeperFits(int seed, DayPlan p, System.Func<DayPlan, bool, List<string>> kindsOf, UneaseRules.Day[] unease)
    {
        var ks = kindsOf != null ? kindsOf(p, false) : null;
        if (ks != null) foreach (var k in Standing) if (ks.Contains(k)) return false;
        if (p.chores != null)
            foreach (var c in p.chores)
            {
                string h = RunRules.ChoreHead(c);
                if (h.StartsWith("walkin:") || h.StartsWith("backroom:")) return false;
            }
        if (unease != null && unease[p.day].Inside("bell_prank") != null) return false;
        return RunRules.PatrolThreat(seed, p.day, ks, p.chores, p.empty_store) == "";
    }

    // 매장 덧이 그날의 다른 것과 헷갈리지 않게: 목이 도는 것은 다가오는 것·서 있는 사람과, 발자국은 바닥 발자국 이상현상과 같은 날에 없다
    public static bool ExtraClash(string kind, string inside, ICollection<string> kinds)
    {
        string main = UneaseRules.Kind(inside);
        if (kind == "neck_turn") return main == "creeper" || kinds != null && (kinds.Contains("standing_figure") || kinds.Contains("walkin_watcher"));
        if (kind == "rush_prints") return kinds != null && (kinds.Contains("wet_footprints") || kinds.Contains("unseen_steps") || kinds.Contains("mop_prints"));
        if (kind == "freeze_behind") return main == "creeper";
        if (kind == "silent_knob") return kinds != null && (kinds.Contains("storage_door_open") || kinds.Contains("storage_knock"));
        if (kind == "glass_lag") return kinds != null && (kinds.Contains("fridge_open") || kinds.Contains("cooler_wave"));
        return false;
    }

    // 같은 자리를 쓰는 이상현상·연출·불쾌한 일상
    public static bool Clash(string kind, string setPiece, ICollection<string> kinds, string uneaseOutside)
    {
        if (kind != "out_bag_lunge") return false;
        return kinds != null && kinds.Contains("out_lying_figure") || UneaseRules.Kind(uneaseOutside) == "out_trash_breath" || setPiece == "out_cctv_pole";
    }
}
