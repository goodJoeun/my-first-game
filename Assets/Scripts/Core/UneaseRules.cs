using System.Collections.Generic;

// 불쾌한 일상 (12-13, 사용자: "귀신이 직접적으로 나오지 않아도 조금씩 불쾌하고 일상에서 소름돋을만한 현상들").
// 놀람·연출처럼 이상현상이 아니다: 신고할 것도, 위험도도, 남는 것도 없다. 형체·귀신·큰 소리 없이 '그럴 리 없는 평범한 일'만 일어난다.
// 회차 씨앗과 배치로 7일치를 한 번에 정한다 (Plan): 사용자가 꼽은 다섯은 회차마다 꼭 나오고, 같은 것은 되도록 되풀이하지 않는다.
//  계산대 (Counter, 손님이 나간 뒤 조용한 틈. StoreWorld.Unease.cs)
//   point_fall    모르는 손님이 들어와 말없이 멀리 서서 매대를 손으로 가리킨다. 거기 물건이 우수수 떨어진다. 나가고 나면 전부 제자리다 (사용자 1)
//                 (2: 내 쪽을 가리킨다. 등 뒤 담배 진열장이 우르르 쏟아지고 몇 갑이 계산대 위로 튄다)
//   lights_wave   출입문 쪽부터 형광등이 한 줄씩 꺼져 내 머리 위까지 온다. 잠깐 깜깜했다가 안쪽부터 차례로 돌아온다 (사용자 3)
//                 (2: 내 바로 앞 줄에서 한참 멈췄다가 마저 꺼진다)
//   talk_beside   모르는 손님이 와서 나는 보지 않고 내 옆 빈자리를 보며 고개를 끄덕이고, 그쪽에 인사하고 나간다
//                 (2: 나가는 발소리가 두 사람이다)
//   receipt_count 포스기가 혼자 집계표를 뽑는다. 들어온 손님보다 나간 손님이 하나 적다 (2: 지금 매장 안 3명)
//  매장 순찰 (Inside. StoreWorld.UneasePatrol.cs)
//   walkin_turn   워크인에서 일하다 돌아서면 바로 앞에 손님이 서 있다. 말없이 나간다 (2: 불이 깜빡이자 없다) (사용자 2)
//   bell_prank    창고 정리 중 호출벨이 울려 나가 보면 아무도 없다. 두 번, 그리고 마지막엔 미친 듯이 누르다 내가 보는 순간 그친다 (사용자 4)
//   cooler_push   냉장고 음료 줄이 안쪽에서 누가 민 것처럼 한 칸씩 앞으로 밀린다
//   stool_sit     취식대 의자가 스르륵 빠졌다가 한참 뒤 도로 들어간다
//  바깥 순찰 (Outside)
//   out_cooler_wave  유리 너머 매장의 냉장고 문이 하나씩 차례로 열렸다가 차례로 닫힌다 (사용자 5)
//   out_chair_turn   파라솔 의자가 안 보는 사이마다 나를 향해 돌아앉아 있다
//   out_trash_breath 골목 쓰레기봉투가 숨 쉬듯 부풀었다 꺼진다. 다가가면 멈춘다
public static class UneaseRules
{
    public static readonly string[] Counter = { "point_fall:2", "lights_wave:2", "talk_beside:2", "receipt_count:2" };
    public static readonly string[] InsideFree = { "cooler_push:2", "stool_sit:2" };
    public static readonly string[] Outside = { "out_cooler_wave:3", "out_chair_turn:3", "out_trash_breath:3" };
    public const int FromDay = 2, Level2FromDay = 5;
    public const int WalkInVanishFromDay = 6;     // walkin_turn: 이날부터는 걸어 나가지 않고 불이 깜빡이며 없어진다
    public const int CounterGap = 2;              // 계산대 연출과 손님 이만큼은 떨어뜨린다
    public const float PatrolFirstSec = 14f, QuietSec = 16f;
    public const float PrankTimeBack = 30f;       // 장난 벨을 보러 나간 동안은 순찰 시간이 가지 않는다 (이만큼까지)

    // 그날 나올 것 ("kind:level"). inside 는 워크인·창고가 같은 날뿐이면 둘일 수 있다
    public class Day
    {
        public string counter = "", outside = "";
        public readonly List<string> inside = new List<string>();
        public string Inside(string kind) { foreach (var s in inside) if (Kind(s) == kind) return s; return null; }
    }

    public static string Kind(string s) { int i = s == null ? -1 : s.IndexOf(':'); return i < 0 ? s ?? "" : s.Substring(0, i); }
    public static int Level(string s) { int i = s == null ? -1 : s.IndexOf(':'), l; return i >= 0 && int.TryParse(s.Substring(i + 1), out l) ? l : 1; }

    static bool HasChore(DayPlan p, string id, out string odd)
    {
        odd = "";
        if (p == null || p.chores == null) return false;
        foreach (var c in p.chores)
        {
            var parts = RunRules.ChoreHead(c).Split(':');
            if (parts[0] != id) continue;
            odd = parts.Length > 1 ? parts[1] : "";
            return true;
        }
        return false;
    }

    // [day] (0 은 비어 있다). kindsOf(배치, 바깥?) = 그 순찰의 이상현상 종류
    public static Day[] Plan(int seed, List<DayPlan> plan, System.Func<DayPlan, bool, List<string>> kindsOf)
    {
        var days = new Day[8];
        for (int d = 0; d < days.Length; d++) days[d] = new Day();
        var rng = new System.Random(unchecked(seed * 7283 + 5519));

        // 계산대: 2일차부터 하루 하나, 늦은 날 하루는 쉰다. 안 나온 것부터, 이틀 연속 같은 것은 없다
        int rest = rng.Next(2) == 0 ? 5 : 6;
        var level = new Dictionary<string, int>();
        string yesterday = null;
        for (int d = FromDay; d <= 7; d++)
        {
            if (d == rest) { yesterday = null; continue; }
            var all = RunRules.ScareKinds(Counter, d).FindAll(k => k != yesterday);
            var fresh = all.FindAll(k => !level.ContainsKey(k));
            var pool = fresh.Count > 0 ? fresh : all;
            if (pool.Count == 0) continue;
            string pick = pool[rng.Next(pool.Count)];
            int prev;
            level.TryGetValue(pick, out prev);
            int lv = System.Math.Min(2, System.Math.Max(prev + 1, d >= Level2FromDay ? 2 : 1));
            level[pick] = lv;
            days[d].counter = pick + ":" + lv;
            yesterday = pick;
        }
        if (plan == null) return days;

        // 워크인·창고: 그 잡무가 있는 날 가운데 하나. 이상 변형·다른 위협이 없는 날을 먼저, 되도록 서로 다른 날
        int walkin = PickChoreDay(seed, plan, kindsOf, "walkin", -1, rng);
        int backroom = PickChoreDay(seed, plan, kindsOf, "backroom", walkin, rng);
        if (walkin > 0) days[walkin].inside.Add("walkin_turn:" + (walkin >= WalkInVanishFromDay ? 2 : 1));
        if (backroom > 0) days[backroom].inside.Add("bell_prank:1");
        // 나머지 날 가운데 이틀에 하나씩
        var free = new List<int>();
        for (int d = FromDay; d <= 7; d++)
        {
            var p = plan.Find(x => x.day == d);
            string o;
            if (p == null || d == walkin || d == backroom || !Has(p, false) || HasChore(p, "walkin", out o)) continue;
            free.Add(d);
        }
        foreach (var k in RunRules.ScareKinds(InsideFree, 7))
        {
            if (free.Count == 0) break;
            int i = rng.Next(free.Count);
            days[free[i]].inside.Add(k + ":" + (free[i] >= Level2FromDay ? 2 : 1));
            free.RemoveAt(i);
        }

        // 바깥: 셋을 서로 다른 날에. 냉장고 문을 먼저 (같은 유리를 쓰는 연출이 없는 날로)
        var outs = new List<int>();
        for (int d = 3; d <= 7; d++) { var p = plan.Find(x => x.day == d); if (p != null && Has(p, true)) outs.Add(d); }
        foreach (var k in RunRules.ScareKinds(Outside, 7))
        {
            int best = -1, bestScore = int.MaxValue;
            foreach (var d in outs)
            {
                var p = plan.Find(x => x.day == d);
                int score = rng.Next(10) + (Clash(k, p.setpiece_outside, kindsOf != null ? kindsOf(p, true) : null) ? 100 : 0);
                if (score < bestScore) { bestScore = score; best = d; }
            }
            if (best < 0) break;
            days[best].outside = k + ":" + (best >= Level2FromDay ? 2 : 1);
            outs.Remove(best);
        }
        return days;
    }

    static bool Has(DayPlan p, bool outside)
    {
        return p.sequence == null || p.sequence.Count == 0 || p.sequence.Contains(outside ? RunRules.OutsideToken : RunRules.PatrolToken);
    }

    static int PickChoreDay(int seed, List<DayPlan> plan, System.Func<DayPlan, bool, List<string>> kindsOf, string chore, int other, System.Random rng)
    {
        int best = -1, bestScore = int.MaxValue;
        foreach (var p in plan)
        {
            string odd;
            if (p.day < FromDay || !Has(p, false) || !HasChore(p, chore, out odd)) continue;
            string threat = RunRules.PatrolThreat(seed, p.day, kindsOf != null ? kindsOf(p, false) : null, p.chores, p.empty_store);
            int score = rng.Next(10) + (odd != "" ? 100 : 0) + (p.day == other ? 400 : 0)
                + (threat == "bell" ? (chore == "backroom" ? 200 : 40) : 0) + (threat == RunRules.StalkerKind ? 150 : 0)
                + (p.setpiece_store == "counter_me" ? 120 : 0);   // 둘 다 계산대·먼 데서 일하는 동안을 쓴다 (같은 날이면 이쪽이 먼저: UneaseHoldsSetPiece)
            if (score < bestScore) { bestScore = score; best = p.day; }
        }
        return best;
    }

    // 같은 자리·같은 화면을 쓰는 연출·이상현상
    public static bool Clash(string kind, string setPiece, ICollection<string> kinds)
    {
        switch (kind)
        {
            case "out_cooler_wave": return setPiece == "out_store_me" || setPiece == "out_glass_writing";
            case "out_trash_breath": return setPiece == "out_cctv_pole" || kinds != null && kinds.Contains("out_lying_figure");
        }
        return false;
    }
}
