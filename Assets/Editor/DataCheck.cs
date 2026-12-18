using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Unity -batchmode -executeMethod DataCheck.Run  : JSON 데이터가 스키마대로 읽히는지 확인한다.
// 이어서 7일 회차 배치를 여러 번 만들어 합의한 규칙(Docs/RULES.md)을 지키는지,
// 어떤 배치에서도 8개 엔딩에 모두 닿을 수 있는지 시뮬레이션한다 (12-07 로맨스를 뺐다).
public static class DataCheck
{
    const int Seeds = 2000;

    [MenuItem("Tools/Check Data")]
    public static void Run()
    {
        var repo = new DataRepository();
        repo.Load();
        Debug.Log("DATACHECK events=" + repo.Events.Count + " days=" + repo.Days.Count + " rules=" + repo.Rules.Count
                  + " npcs=" + repo.Npcs.Count + " endings=" + repo.Endings.Count);

        foreach (var day in repo.Days.Values)
        {
            int customers = 0;
            foreach (var s in day.slots)
            {
                var id = s.@fixed;
                if (string.IsNullOrEmpty(id) && s.choice != null && s.choice.Length > 0) id = s.choice[0];   // 골라 쓰는 슬롯 (후보는 모두 손님이거나 모두 전화)
                if (string.IsNullOrEmpty(id)) { if (s.pool == "customer") customers++; continue; }
                var e = repo.Get(id);
                if (e != null && (e.truth == "human" || e.truth == "mimic")) customers++;
            }
            Debug.Log("DATACHECK day" + day.day + " customers=" + customers + " (expected " + day.difficulty.customers + ")");
        }

        foreach (var e in repo.Events.Values)
        {
            int clues = e.clues != null ? e.clues.Length : 0;
            int choices = e.choices != null ? e.choices.Length : 0;
            Debug.Log("DATACHECK " + e.id + " type=" + e.type + " truth=" + e.truth + " choices=" + choices + " clues=" + clues
                      + (e.outcomes != null && e.outcomes.sell != null ? " sell.correct=" + e.outcomes.sell.correct : ""));
        }

        int problems = CheckContent(repo) + CheckRuns(repo, Seeds);
        RiskCheck.Run(repo);   // 보통 플레이어의 위험도 분포 (PLAN_STEAM 1-3): 검사가 아니라 숫자만 남긴다 (RISK 줄)
        Debug.Log("DATACHECK done problems=" + problems);
        if (Application.isBatchMode) EditorApplication.Exit(problems > 0 ? 1 : 0);   // 문제가 있으면 1 로 끝난다 (12-11)
    }

    [MenuItem("Tools/Check Runs")]
    public static void Runs()
    {
        var repo = new DataRepository();
        repo.Load();
        int problems = CheckContent(repo) + CheckRuns(repo, Seeds);
        Debug.Log("DATACHECK runs done problems=" + problems);
    }

    // ------------------------------------------------------------ 점장 메신저 (Data/chores/messenger.json)
    // 1~3일차(reads)는 진짜 점장: 수칙과 다른 일을 시키지 않는다(risk 없음).
    // 4일차부터(읽지 않음)는 답하지 않아도 되고, 따르면 위험도가 오르는 문자는 정산 점장 문자로 결과가 보여야 한다.
    static int CheckMessenger(DataRepository repo)
    {
        int bad = 0, count = 0, obey = 0;
        var m = repo.Messenger;
        if (m == null || m.days == null) return Fail("Data/chores/messenger.json 이 없거나 읽히지 않음");
        var kinds = new Dictionary<string, int>();
        foreach (var a in repo.Anomalies.Values) if (!kinds.ContainsKey(a.kind) || kinds[a.kind] > a.day) kinds[a.kind] = a.day;
        var settleFlags = new HashSet<string>();
        foreach (var e in repo.Events.Values)
            foreach (var list in new[] { e.manager_texts, e.regular_texts, e.narration_texts })
                if (list != null) foreach (var v in list)
                {
                    if (!string.IsNullOrEmpty(v.flag)) settleFlags.Add(v.flag);
                    // 12-19: 단골 근황 변형의 served 는 있는 NPC 여야 한다 (GameController.VariantOk)
                    if (!string.IsNullOrEmpty(v.served) && !repo.Npcs.ContainsKey(v.served)) bad += Fail(e.id + ": served '" + v.served + "' 인 NPC 가 없음");
                }
        var seenDays = new HashSet<int>();
        var ids = new HashSet<string>();
        var valid = new[] { "start", "patrol", "outside", "patrol_end", "outside_end", "queue", "delivery", "police",
                            "patrol_skip", "outside_skip", "neglect", "alarm_human", "refuse3", "late", "late_report" };   // 12-13: 시키는 대로 하지 않을 때
        foreach (var d in m.days)
        {
            if (d == null) continue;
            if (!seenDays.Add(d.day)) bad += Fail("메신저: " + d.day + "일차가 두 번");
            if (!repo.Days.ContainsKey(d.day)) bad += Fail("메신저: 없는 날 " + d.day);
            if (d.reads && string.IsNullOrEmpty(d.scold)) bad += Fail("메신저 " + d.day + "일차: 진짜 점장인데 '폰 보지 마요' 문자가 없음");
            if (d.messages == null) continue;
            foreach (var msg in d.messages)
            {
                count++;
                string at = "메신저 " + (msg.id ?? "?");
                if (string.IsNullOrEmpty(msg.id) || !ids.Add(msg.id)) bad += Fail(at + ": id 가 없거나 겹침");
                int n;
                bool okAt = System.Array.IndexOf(valid, msg.at) >= 0
                            || (msg.at != null && msg.at.StartsWith("after:") && int.TryParse(msg.at.Substring(6), out n) && n >= 1 && n <= 7);
                if (!okAt) bad += Fail(at + ": 모르는 때 '" + msg.at + "'");
                if (msg.at == "police" && d.day != RunRules.PoliceDay) bad += Fail(at + ": 경찰은 " + RunRules.PoliceDay + "일차에만 온다");
                if (d.day == 1 && msg.at != null && (msg.at.StartsWith("patrol") || msg.at.StartsWith("outside") || msg.at == "queue"))
                    bad += Fail(at + ": 1일차에는 순찰·대기 줄이 없음");
                if (msg.at == "delivery" && d.day < RunRules.DeliveryFromDay) bad += Fail(at + ": 물류 입고는 " + RunRules.DeliveryFromDay + "일차부터");
                bool mine = string.IsNullOrEmpty(msg.text);
                bool hasReplies = msg.replies != null && msg.replies.Length > 0;
                if (mine && !hasReplies) bad += Fail(at + ": 글도 보낼 말도 없음");
                if (!string.IsNullOrEmpty(msg.cctv) && (msg.cctv != "behind" || mine || (msg.at != null && (msg.at.StartsWith("patrol") || msg.at.StartsWith("outside")))))
                    bad += Fail(at + ": cctv 는 'behind' 하나, 점장 글이 있고 계산대에 있을 때만 (지금 '" + msg.cctv + "', at " + msg.at + ")");
                if (!string.IsNullOrEmpty(msg.if_anomaly))
                {
                    int from;
                    if (!kinds.TryGetValue(msg.if_anomaly, out from)) bad += Fail(at + ": 없는 이상현상 '" + msg.if_anomaly + "'");
                    else if (from > d.day) bad += Fail(at + ": 이상현상 '" + msg.if_anomaly + "' 은 " + from + "일차부터");
                }
                if (msg.if_undone && d.day < 3) bad += Fail(at + ": 남긴 잡무는 " + 3 + "일차부터 (순찰이 2일차부터)");
                if (!hasReplies) continue;
                foreach (var r in msg.replies)
                {
                    if (r == null || string.IsNullOrEmpty(r.text)) { bad += Fail(at + ": 빈 답"); continue; }
                    if (!string.IsNullOrEmpty(r.when) && r.when != "reported" && r.when != "clean") bad += Fail(at + ": 모르는 when '" + r.when + "'");
                    if (r.risk < 0) bad += Fail(at + ": 답에 위험도 −");
                    if (r.risk > 0)
                    {
                        obey++;
                        if (d.reads) bad += Fail(at + ": 진짜 점장(1~3일차)이 수칙과 다른 일을 시킴 (risk)");
                        if (mine) bad += Fail(at + ": 내가 먼저 보내는 문자에 위험도");
                        if (string.IsNullOrEmpty(r.flag)) bad += Fail(at + ": 따르는 답인데 플래그가 없음");
                        else if (!settleFlags.Contains(r.flag.Replace("{day}", d.day.ToString()))) bad += Fail(at + ": 플래그 " + r.flag + " 를 정산 점장 문자가 쓰지 않음");
                        bool other = false;
                        foreach (var o in msg.replies) if (o != null && o.risk == 0) other = true;
                        if (!other) bad += Fail(at + ": 따르지 않는 답이 없음");
                    }
                }
            }
        }
        foreach (var day in repo.Days.Keys) if (!seenDays.Contains(day)) bad += Fail("메신저: " + day + "일차가 없음");
        Debug.Log("DATACHECK messenger days=" + seenDays.Count + " messages=" + count + " obey=" + obey);
        return bad;
    }

    // ------------------------------------------------------------ 콘텐츠 규칙

    static int CheckContent(DataRepository repo)
    {
        int bad = 0;
        // 수칙 노트는 요약(title·act·points)으로 그린다
        foreach (var rule in repo.Rules)
        {
            if (rule.hidden) continue;
            if (string.IsNullOrEmpty(rule.title) || rule.points == null || rule.points.Length == 0) bad += Fail(rule.id + ": 수칙 요약(title·points)이 없음");
            if (System.Array.IndexOf(new[] { "alarm", "refuse", "nosale", "ignore", "patrol", "note" }, rule.act) < 0) bad += Fail(rule.id + ": 모르는 수칙 종류 '" + rule.act + "'");
            // 노트의 쪽 (PLAN_STEAM 5-2): 순찰 기준은 '업무', 비상벨·판매 금지·무시는 '수칙'
            if (rule.kind != "rule" && rule.kind != "duty") bad += Fail(rule.id + ": 노트의 쪽(kind)이 rule·duty 가 아님 '" + rule.kind + "'");
            else if (rule.act == "patrol" && rule.kind != "duty") bad += Fail(rule.id + ": 순찰 기준인데 '업무' 쪽(kind duty)이 아님");
            else if ((rule.act == "alarm" || rule.act == "nosale" || rule.act == "ignore") && rule.kind != "rule") bad += Fail(rule.id + ": 판별 수칙인데 '수칙' 쪽(kind rule)이 아님");
        }
        // 날마다 노트 두 쪽에 보이는 수와 새로 열리는 수 (PLAN_STEAM 5-2·5-3)
        string seen = "", fresh = "";
        for (int d = 1; d <= 7; d++)
        {
            int rs = 0, ds = 0, rn = 0, dn = 0;
            foreach (var rule in repo.Rules)
            {
                if (rule.hidden || rule.day > d) continue;
                if (rule.kind == "duty") { ds++; if (rule.day == d) dn++; } else { rs++; if (rule.day == d) rn++; }
            }
            seen += (d > 1 ? " · " : "") + rs + "/" + ds;
            fresh += (d > 1 ? " · " : "") + (rn + dn);
        }
        Debug.Log("DATACHECK notes 수칙/업무 " + seen + "  새로 열림 " + fresh);
        bad += CheckRuleLines(repo);
        var src = repo.PlannerSource();
        var variants = new Dictionary<string, List<EventData>>();
        foreach (var e in repo.Events.Values)
        {
            if (string.IsNullOrEmpty(e.npc) || !RunRules.IsCustomer(e)) continue;
            List<EventData> l;
            if (!variants.TryGetValue(e.npc, out l)) variants[e.npc] = l = new List<EventData>();
            l.Add(e);

            int from = e.condition != null && e.condition.day > 0 ? e.condition.day : 1;
            if (!RunPlanner.Solvable(src, e, from)) bad += Fail(e.id + ": " + from + "일차까지 공개된 수칙으로 확인되는 단서가 없음");
            if (!RunPlanner.RulesKnown(src, e, from)) bad += Fail(e.id + ": " + from + "일차에 아직 공개되지 않은 수칙을 단서로 씀");
            if (e.minor && !RunRules.HasRestricted(e)) bad += Fail(e.id + ": 미성년자인데 술·담배가 없음");
            if (RunRules.IsDisguise(e) && (e.dialogue == null || string.IsNullOrEmpty(e.dialogue.ask_last)))
                bad += Fail(e.id + ": 위장 단골에 '지난번' 오답(ask_last)이 없음");
            // 거꾸로 찍히는 발자국은 위장 단골의 단서(R05)다. 위장 단골은 모두, 그 밖의 손님은 하나도 없어야 한다.
            bool reversed = e.appearance != null && e.appearance.fx != null && System.Array.IndexOf(e.appearance.fx, "reversed_footprints") >= 0;
            if (reversed != RunRules.PosesAsKnown(e)) bad += Fail(e.id + (reversed ? ": 위장 단골(하은)이 아닌데 발자국이 거꾸로 찍힘" : ": 위장 단골(하은)인데 발자국이 거꾸로 찍히지 않음 (fx reversed_footprints)"));
            if (reversed && System.Array.IndexOf(e.appearance.fx, "no_footprints") >= 0) bad += Fail(e.id + ": 거꾸로 찍힐 발자국이 없음 (no_footprints)");
            if (RunRules.IsRealRegular(e) && e.dialogue != null && !string.IsNullOrEmpty(e.dialogue.ask_last))
                bad += Fail(e.id + ": 진짜 단골은 ask_last 를 비워 실제 지난 구매로 대답해야 함");
            if (e.npc == "yoon" && (e.kindness == null || string.IsNullOrEmpty(e.kindness.label)))
                bad += Fail(e.id + ": 윤 간호사 변형에 친절 행동이 없음");
        }

        // 담배 진열장: 손님이 '상표 중에 ○○ 갑'이라고 찾으므로 같은 상표 안에서 갑 색이 겹치면 안 된다.
        if (repo.Cigarettes.Count < 10) bad += Fail("담배 상표가 " + repo.Cigarettes.Count + "개뿐 (진열장이 너무 비었다)");
        var famColors = new HashSet<string>();
        foreach (var c in repo.Cigarettes)
            if (!famColors.Add(c.family + "/" + c.color)) bad += Fail("담배 " + c.family + " 에 " + c.color + " 갑이 둘 이상");
        Debug.Log("DATACHECK cigarettes=" + repo.Cigarettes.Count);

        // 순찰 이상현상: 연출이 있는 종류여야 하고(매장은 AnomalyKinds, 바깥은 OutsideKinds),
        // 순찰 날마다 필요한 수만큼 서로 다른 종류가 있어야 한다.
        foreach (var a in repo.Anomalies.Values)
        {
            var kindsFor = RunRules.IsOutside(a) ? RunRules.OutsideKinds : RunRules.AnomalyKinds;
            if (System.Array.IndexOf(kindsFor, a.kind) < 0) bad += Fail(a.id + ": 연출이 없는 " + (RunRules.IsOutside(a) ? "바깥 " : "") + "이상현상 종류 '" + a.kind + "'");
        }
        // 바깥 순찰 첫날 (PLAN_STEAM 5-3): R11 공개일·바깥 이상현상의 day·'outside' 칸이 모두 RunRules.OutsideFromDay 부터
        foreach (var r in repo.Rules) if (r.id == "R11" && r.day != RunRules.OutsideFromDay) bad += Fail("R11(바깥 순찰) 공개일 " + r.day + " 이 RunRules.OutsideFromDay " + RunRules.OutsideFromDay + " 와 다름");
        foreach (var a in repo.Anomalies.Values) if (RunRules.IsOutside(a) && a.day < RunRules.OutsideFromDay) bad += Fail(a.id + ": 바깥 이상현상이 바깥 순찰 첫날(" + RunRules.OutsideFromDay + "일차)보다 이른 " + a.day + "일차");
        int firstOut = 99;
        foreach (var day in repo.Days.Values) foreach (var s in day.slots) if (s.pool == "outside") firstOut = System.Math.Min(firstOut, day.day);
        if (firstOut != RunRules.OutsideFromDay) bad += Fail("바깥 순찰 칸이 처음 있는 날 " + firstOut + " 이 RunRules.OutsideFromDay " + RunRules.OutsideFromDay + " 와 다름");
        foreach (var day in repo.Days.Values)
        {
            foreach (bool outdoor in new[] { false, true })
            {
                bool slot = false;
                foreach (var s in day.slots) if (s.pool == (outdoor ? "outside" : "patrol")) slot = true;
                if (!slot) continue;
                var kinds = new HashSet<string>();
                foreach (var a in repo.Anomalies.Values) if (a.day <= day.day && RunRules.IsOutside(a) == outdoor) kinds.Add(a.kind);
                int min = outdoor ? day.difficulty.outside : day.difficulty.anomalies;
                int need = System.Math.Max(min, outdoor ? day.difficulty.outside_max : day.difficulty.anomalies_max);
                if (min < 1) bad += Fail(day.day + "일차 " + (outdoor ? "바깥 순찰" : "순찰") + " 슬롯이 있는데 이상현상 수가 0");
                if (kinds.Count < need) bad += Fail(day.day + "일차 " + (outdoor ? "바깥 순찰" : "순찰") + ": 이상현상 종류 " + kinds.Count + " < " + need);
                Debug.Log("DATACHECK day" + day.day + (outdoor ? " outside" : " patrol") + " anomalies=" + min + "~" + need + " (pool " + kinds.Count + ")");
            }
        }

        // 지폐: 계산대 '지폐 확인' 화면에 펼쳐지는 돈이 수칙 R04 와 맞아야 한다.
        // R04 단서가 있는 괴물은 걸리는 돈(같은 일련번호·옛날 돈)을, 나머지 손님은 멀쩡한 돈을 내야 한다.
        int billEvents = 0;
        foreach (var e in repo.Events.Values)
        {
            if (!RunRules.IsCustomer(e)) continue;
            var bills = Banknotes.For(e);
            if (bills != null) billEvents++;
            bool r04 = false;
            if (e.clues != null) foreach (var c in e.clues) if (c.target == "payment" && c.rule == "R04") r04 = true;
            bool breaks = Banknotes.Breaks(bills);
            if (r04 && bills == null) bad += Fail(e.id + ": R04 지폐 단서가 있는데 결제 문구에서 지폐를 만들 수 없음 (" + e.payment + ")");
            else if (r04 && RunRules.IsMonster(e) && !breaks) bad += Fail(e.id + ": R04 괴물인데 낸 지폐가 멀쩡함");
            else if (breaks && !(r04 && RunRules.IsMonster(e))) bad += Fail(e.id + ": R04 에 걸리는 지폐를 내는데 R04 괴물이 아님");
        }
        Debug.Log("DATACHECK banknotes events=" + billEvents);

        // 포스기: 손님이 사는 물건마다 가격이 있어야 하고, 포스기 단서(pos)는 R04B 단서가 있는 괴물만 쓴다.
        int posEvents = 0;
        foreach (var e in repo.Events.Values)
        {
            if (e.items != null)
                foreach (var it in e.items)
                    if (repo.PriceOf(it.id, it.name) == null) bad += Fail(e.id + ": 포스기 가격표(Data/goods)에 없는 물건 " + it.id + " " + it.name);
            if (string.IsNullOrEmpty(e.pos)) continue;
            posEvents++;
            bool r04b = false;
            if (e.clues != null) foreach (var c in e.clues) if (c.target == "pos" && c.rule == "R04B") r04b = true;
            if (System.Array.IndexOf(new[] { "zero_price", "double_scan", "clock_off" }, e.pos) < 0) bad += Fail(e.id + ": 모르는 포스기 단서 '" + e.pos + "'");
            if (!r04b || !RunRules.IsMonster(e)) bad += Fail(e.id + ": 포스기 단서는 R04B 단서가 있는 괴물만 쓴다");
            if (e.items == null || e.items.Length == 0) bad += Fail(e.id + ": 포스기 단서가 있는데 찍을 물건이 없음");
        }
        Debug.Log("DATACHECK pos events=" + posEvents + " prices=" + repo.Prices.Count);

        // 말 걸기: NPC 마다 세 질문의 기본 대답이 하나씩 있어야 한다. 화내는 대답은 사람만 한다.
        // 위장 단골은 진짜의 고정 사실(어디서·언제)과 어긋나는 대답이 적어도 하나 있어야 하고, 진짜와 똑같은 대답은 안 된다.
        // 진짜 단골의 변형은 고정 사실(where·time)을 덮어쓰지 않는다 (진짜는 늘 같은 말을 한다).
        string[] askKeys = { "where", "rain", "time" };
        int askLines = 0;
        foreach (var n in repo.Npcs.Values)
        {
            foreach (var k in askKeys)
            {
                int found = 0;
                if (n.ask != null) foreach (var l in n.ask) if (l != null && l.q == k && !string.IsNullOrEmpty(l.a)) found++;
                if (found != 1) bad += Fail("NPC " + n.id + ": 말 걸기 '" + k + "' 기본 대답이 " + found + "개 (하나여야 함)");
            }
            if (n.ask == null) continue;
            foreach (var l in n.ask)
            {
                askLines++;
                if (System.Array.IndexOf(askKeys, l.q) < 0) bad += Fail("NPC " + n.id + ": 모르는 말 걸기 질문 '" + l.q + "'");
            }
        }
        int askEvents = 0;
        foreach (var e in repo.Events.Values)
        {
            if (!RunRules.IsCustomer(e)) continue;
            var eask = e.dialogue != null ? e.dialogue.ask : null;
            if (eask != null && eask.Length > 0)
            {
                askEvents++;
                foreach (var l in eask)
                {
                    askLines++;
                    if (System.Array.IndexOf(askKeys, l.q) < 0) bad += Fail(e.id + ": 모르는 말 걸기 질문 '" + l.q + "'");
                    if (string.IsNullOrEmpty(l.a)) bad += Fail(e.id + ": 말 걸기 '" + l.q + "' 대답이 비어 있음");
                    if (RunRules.IsRealRegular(e) && l.q != "rain") bad += Fail(e.id + ": 진짜 단골 변형이 고정 사실 대답('" + l.q + "')을 덮어씀");
                }
            }
            if (!RunRules.IsDisguise(e)) continue;
            var real = repo.Npc(e.npc);
            int off = 0;
            if (eask != null)
                foreach (var l in eask)
                {
                    AskLine def = null;
                    if (real != null && real.ask != null) foreach (var d in real.ask) if (d.q == l.q) def = d;
                    if (def != null && def.a == l.a) bad += Fail(e.id + ": 위장 단골의 '" + l.q + "' 대답이 진짜와 똑같음");
                    else if (l.q != "rain") off++;
                }
            if (off < 1) bad += Fail(e.id + ": 위장 단골에 진짜의 고정 사실(어디서·언제)과 어긋나는 말 걸기 대답이 없음");
        }
        Debug.Log("DATACHECK talk lines=" + askLines + " events=" + askEvents);

        // 손님의 부탁: 종류·대사가 갖춰져야 하고, 괴물의 부탁은 수칙 R06B 가 나온 날부터만.
        // 교통카드 충전은 현금 손님(사람)만, 창고 물건은 포스기 가격표에 있어야 한다.
        string[] reqKinds = { "microwave", "storage", "key", "charger", "transit" };
        RuleData reqRule = null;
        foreach (var rule in repo.Rules) if (rule.id == GameController.RequestRule) reqRule = rule;
        if (reqRule == null) bad += Fail("부탁 수칙 " + GameController.RequestRule + " 이 없음");
        int reqHuman = 0, reqMonster = 0;
        foreach (var e in repo.Events.Values)
        {
            var r = e.request;
            if (r == null || string.IsNullOrEmpty(r.kind)) continue;
            if (!RunRules.IsCustomer(e)) { bad += Fail(e.id + ": 손님이 아닌데 부탁이 있음"); continue; }
            if (RunRules.IsMonster(e)) reqMonster++; else reqHuman++;
            if (System.Array.IndexOf(reqKinds, r.kind) < 0) bad += Fail(e.id + ": 모르는 부탁 '" + r.kind + "'");
            if (string.IsNullOrEmpty(r.line) || string.IsNullOrEmpty(r.done) || string.IsNullOrEmpty(r.refused))
                bad += Fail(e.id + ": 부탁 대사(line·done·refused)가 비어 있음");
            int from = e.condition != null && e.condition.day > 0 ? e.condition.day : 1;
            if (RunRules.IsMonster(e) && reqRule != null && from < reqRule.day)
                bad += Fail(e.id + ": 괴물의 부탁은 " + reqRule.id + " 가 나온 " + reqRule.day + "일차부터 (" + from + "일차)");
            if (r.kind == "transit")
            {
                bool cash = !string.IsNullOrEmpty(e.payment) && (e.payment.StartsWith("cash") || e.payment.StartsWith("현금"));
                if (r.amount <= 0 || string.IsNullOrEmpty(r.wrong)) bad += Fail(e.id + ": 교통카드 충전에 금액·틀렸을 때 대사가 없음");
                if (!cash || RunRules.IsMonster(e)) bad += Fail(e.id + ": 교통카드 충전은 현금 내는 사람 손님만");
            }
            if (r.kind == "storage" && (r.item == null || string.IsNullOrEmpty(r.item.id) || repo.PriceOf(r.item.id, r.item.name) == null))
                bad += Fail(e.id + ": 창고에서 꺼낼 물건이 없거나 가격표에 없음");
        }
        // 부탁만으로 괴물을 가려낼 수 없게: 날마다 그날까지 나올 수 있는 부탁 손님은 사람이 괴물보다 많거나 같다
        for (int d = 1; d <= 7; d++)
        {
            int h = 0, m = 0;
            foreach (var e in repo.Events.Values)
            {
                if (e.request == null || string.IsNullOrEmpty(e.request.kind) || !RunRules.IsCustomer(e)) continue;
                int from = e.condition != null && e.condition.day > 0 ? e.condition.day : 1;
                if (from > d) continue;
                if (RunRules.IsMonster(e)) m++; else h++;
            }
            if (m > h) bad += Fail(d + "일차까지 부탁하는 괴물(" + m + ")이 사람(" + h + ")보다 많음");
        }
        Debug.Log("DATACHECK requests human=" + reqHuman + " monster=" + reqMonster);
        bad += CheckMessenger(repo);
        bad += CheckChoreData(repo);
        bad += CheckDeliveryData(repo);
        bad += CheckHandoverData(repo);
        bad += CheckStayData(repo);
        bad += CheckCommuteData(repo);
        bad += CheckSeniorData(repo);
        bad += CheckPoliceData(repo);
        bad += CheckHomeData(repo);

        // 신분증: 카드 내용이 판별 규칙과 맞아야 한다.
        var regularCards = new Dictionary<string, string>();
        foreach (var e in repo.Events.Values)
        {
            if (!RunRules.IsCustomer(e) || string.IsNullOrEmpty(e.npc)) continue;
            var card = IdCards.For(e);
            bool idClue = false;
            if (e.clues != null) foreach (var c in e.clues) if (c.kind == "id" && c.rule == "R02") idClue = true;
            if (card == null)
            {
                if (idClue) bad += Fail(e.id + ": 신분증 단서가 있는데 신분증을 보여 주지 않음");
                // R00B(2일차~): 신분증을 안 보이면 술·담배를 팔지 않는다 → 그런 성인 손님이 '계산'이 정답이면 안 된다
                int from = e.condition != null && e.condition.day > 0 ? e.condition.day : 1;
                if (from >= 2 && e.truth == "human" && !e.minor && RunRules.HasRestricted(e))
                    bad += Fail(e.id + ": 신분증 없이 술·담배를 사는 성인 (R00B 와 어긋남)");
                continue;
            }
            int born = IdCards.BirthYear(card.birth);
            bool valid = IdCards.ValidDate(card.birth);
            bool samePhoto = SameMarks(card.marks, e.appearance != null ? e.appearance.marks : null);
            if (RunRules.IsMonster(e))
            {
                if (idClue && valid && samePhoto) bad += Fail(e.id + ": 신분증 단서가 있는데 카드에 이상한 점이 없음");
            }
            else if (e.minor)
            {
                if (born <= IdCards.AdultBornBy) bad += Fail(e.id + ": 미성년자인데 신분증 생년이 성인 (" + card.birth + ")");
            }
            else
            {
                if (!valid) bad += Fail(e.id + ": 사람인데 신분증 생년월일이 없는 날짜 (" + card.birth + ")");
                if (born == 0) bad += Fail(e.id + ": 신분증 생년을 읽을 수 없음");
                if (born > IdCards.AdultBornBy) bad += Fail(e.id + ": 미성년자가 아닌데 신분증 생년이 미성년 (" + card.birth + ")");
                if (!samePhoto) bad += Fail(e.id + ": 사람인데 신분증 사진의 점·흉터가 얼굴과 다름");
            }
            if (RunRules.IsRegular(e.npc))
            {
                string sig = card.name + "|" + card.birth + "|" + card.address + "|" + string.Join(",", card.marks ?? new string[0]);
                string first;
                if (!regularCards.TryGetValue(e.npc, out first)) regularCards[e.npc] = sig;
                else if (first != sig) bad += Fail(e.id + ": 단골 " + e.npc + " 의 신분증이 다른 변형과 다름 (위장도 같아야 함)");
            }
        }

        foreach (var n in repo.Npcs.Values)
        {
            List<EventData> l;
            int count = variants.TryGetValue(n.id, out l) ? l.Count : 0;
            int real = 0;
            if (l != null) foreach (var e in l) if (e.truth == "human" || n.kind == "monster") real++;
            if (real < 3) bad += Fail("NPC " + n.id + ": 대사 변형 " + real + "개 (3개 이상이어야 함)");
            Debug.Log("DATACHECK npc " + n.id + " kind=" + n.kind + " variants=" + count);
        }

        // 위장 단골의 오답이 진짜 단골이 산 적 있는 물건과 겹치면 안 된다.
        foreach (var npc in RunRules.Regulars)
        {
            List<EventData> l;
            if (!variants.TryGetValue(npc, out l)) continue;
            foreach (var fake in l)
            {
                if (!RunRules.IsDisguise(fake)) continue;
                foreach (var real in l)
                {
                    if (!RunRules.IsRealRegular(real) || real.items == null) continue;
                    foreach (var it in real.items)
                        if (fake.dialogue.ask_last.Contains(it.name))
                            bad += Fail(fake.id + ": 오답 '" + it.name + "' 을 진짜 " + npc + " 도 산 적 있음 (" + real.id + ")");
                }
            }
        }
        return bad;
    }

    // ------------------------------------------------------------ 회차 시뮬레이션

    static int CheckRuns(DataRepository repo, int seeds)
    {
        var src = repo.PlannerSource();
        int hardRuns = 0, softRuns = 0, bad = 0, riskOver = 0;
        var unreachable = new Dictionary<string, int>();
        var counts = new Dictionary<string, int>();
        foreach (var id in RunRules.EndingOrder) unreachable[id] = 0;
        var choreSeen = new Dictionary<string, int>();   // 잡무·이상 변형이 회차에 나온 수
        var reportPatrols = new int[10];                 // 신고할 거리가 n 개인 순찰 수 (CountPlanReports)
        int choreBad = 0, finaleBad = 0;

        for (int seed = 0; seed < seeds; seed++)
        {
            var notes = new List<string>();
            var plan = RunPlanner.Build(src, seed, notes);
            var sched = RunPlanner.Expand(src, plan);
            var hard = new List<string>();
            var soft = new List<string>();
            RunPlanner.Check(src, sched, hard, soft);
            if (hard.Count > 0)
            {
                hardRuns++;
                if (hardRuns <= 5) bad += Fail("seed " + seed + ": " + string.Join(" / ", hard.ToArray()));
            }
            if (soft.Count > 0)
            {
                softRuns++;
                if (softRuns <= 3) Debug.LogWarning("DATACHECK seed " + seed + " 난이도 조정: " + string.Join(" / ", soft.ToArray()));
            }
            Tally(counts, sched);
            finaleBad += AddFinale(repo, sched, choreSeen, seed, finaleBad);   // 7일차 마지막 손님(점장)도 엔딩 전략이 둔다
            choreBad += CheckPlanChores(repo, plan, choreSeen, seed, choreBad);
            choreBad += CheckPlanDelivery(repo, plan, choreSeen, seed, choreBad);
            choreBad += CheckPlanYoon(repo, plan, choreSeen, seed, choreBad);   // 실종 전후의 윤 간호사 (GameController.Police.cs)
            CountPlanReports(repo, plan, reportPatrols);   // 신고 5번 제한 (12-09)
            System.Func<DayPlan, bool, List<string>> kindsOf = (dp, outdoor) => RunRules.PatrolKinds(repo.Anomalies, dp, outdoor);
            RunRules.PlanSetPieces(seed, plan, kindsOf);   // 게임의 EnsurePlan 과 같다 (PLAN_STEAM 2-1)
            choreBad += CheckSetPieceOrder(plan, seed, kindsOf, choreBad);
            choreBad += CheckUnease(repo, plan, seed, kindsOf, choreSeen, choreBad);   // 불쾌한 일상 (12-13)
            choreBad += CheckJumps(plan, seed, kindsOf, choreSeen, choreBad);   // 깜짝 놀라는 일 (12-15)
            choreBad += CheckPlanThreats(repo, plan, choreSeen, seed, choreBad);

            foreach (var target in RunRules.EndingOrder)
            {
                bool over;
                var st = Play(sched, target, out over);
                string got = over ? "risk10" : RunRules.Judge(st);
                if (got != target)
                {
                    unreachable[target]++;
                    if (unreachable[target] <= 3) bad += Fail("seed " + seed + ": " + target + " 전략 → " + got);
                }
            }

            bool overAll;
            Play(sched, "sell_all", out overAll);
            if (overAll) riskOver++;
        }

        var sb = new System.Text.StringBuilder();
        foreach (var kv in unreachable) sb.Append(kv.Key).Append('=').Append(seeds - kv.Value).Append('/').Append(seeds).Append(' ');
        Debug.Log("DATACHECK runs seeds=" + seeds + " hard_violations=" + hardRuns + " difficulty_adjusted=" + softRuns);
        Debug.Log("DATACHECK endings reachable: " + sb);
        Debug.Log("DATACHECK risk10 game over when serving everyone: " + riskOver + "/" + seeds);
        var cs = new System.Text.StringBuilder();
        foreach (var kv in counts) cs.Append(kv.Key).Append('=').Append((kv.Value / (float)seeds).ToString("0.00")).Append(' ');
        Debug.Log("DATACHECK average per run: " + cs);
        var ch = new System.Text.StringBuilder();
        foreach (var kv in choreSeen) ch.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
        Debug.Log("DATACHECK chores in runs: " + ch);
        var rp = new System.Text.StringBuilder();
        for (int n = 0; n < reportPatrols.Length; n++) if (reportPatrols[n] > 0) rp.Append(n).Append('=').Append(reportPatrols[n]).Append(' ');
        Debug.Log("DATACHECK reports per patrol (planned anomalies + chore oddities, not counting what you confront, max " + RunRules.PatrolReportMax + "): " + rp);
        // 잡무마다, 이상 변형마다 회차에 나오기는 해야 한다
        foreach (var c in repo.Chores.Values)
        {
            if (!choreSeen.ContainsKey(c.id)) choreBad += Fail("잡무 " + c.id + " 가 어느 회차에도 안 나옴");
            if (c.odds != null) foreach (var o in c.odds) if (!choreSeen.ContainsKey(c.id + ":" + o.id)) choreBad += Fail("잡무 " + c.id + " 의 이상 변형 " + o.id + " 가 어느 회차에도 안 나옴");
            foreach (var st in c.steps) if (!choreSeen.ContainsKey(c.id + "." + st.id)) choreBad += Fail("잡무 단계 " + c.id + "." + st.id + " 가 어느 회차에도 안 나옴");
        }
        foreach (var e in repo.Events.Values)
            if (RunRules.IsDelivery(e) && !choreSeen.ContainsKey(e.id)) choreBad += Fail("물류 입고 " + e.id + " 가 어느 회차에도 안 나옴");
        int tb = choreSeen.ContainsKey("threat:bell") ? choreSeen["threat:bell"] : 0;
        int ts = choreSeen.ContainsKey("threat:stalker") ? choreSeen["threat:stalker"] : 0;
        int tn = choreSeen.ContainsKey("threat:none") ? choreSeen["threat:none"] : 0;
        foreach (var kv in choreSeen) if (kv.Key.StartsWith("finale:")) Debug.Log("DATACHECK finale " + kv.Key.Substring(7) + " in " + kv.Value + "/" + seeds + " runs (엔딩 시뮬레이션에 넣음)");
        bool anyFinale = false;
        foreach (var k in choreSeen.Keys) if (k.StartsWith("finale:")) anyFinale = true;
        if (!anyFinale) choreBad += Fail("엔딩 시뮬레이션에 7일차 마지막 손님이 없음");
        Debug.Log("DATACHECK threats patrol_days=" + (tb + ts + tn) + " bell=" + tb + " stalker=" + ts + " none=" + tn);
        if (tb == 0) choreBad += Fail("순찰 위협 호출벨이 어느 회차에도 안 나옴");
        if (ts == 0) choreBad += Fail("순찰 위협 등 뒤의 형체가 어느 회차에도 안 나옴");
        int es = choreSeen.ContainsKey("empty:store") ? choreSeen["empty:store"] : 0;
        int eo = choreSeen.ContainsKey("empty:outside") ? choreSeen["empty:outside"] : 0;
        Debug.Log("DATACHECK empty patrols store=" + es + " outside=" + eo + " in " + seeds + " runs");
        if (es == 0 || eo == 0) choreBad += Fail("이상 없는 순찰(매장·바깥)이 어느 회차에도 안 나옴");
        var sps = new System.Text.StringBuilder();
        foreach (var kv in choreSeen) if (kv.Key.StartsWith("setpiece:")) sps.Append(kv.Key.Substring(9)).Append('=').Append(kv.Value).Append(' ');
        Debug.Log("DATACHECK set pieces (patrols): " + sps);
        foreach (var k in RunRules.ScareKinds(RunRules.SetPieceStore, 7)) if (!choreSeen.ContainsKey("setpiece:" + k)) choreBad += Fail("공포 연출 " + k + " 가 어느 회차에도 안 나옴");
        foreach (var k in RunRules.ScareKinds(RunRules.SetPieceOutside, 7)) if (!choreSeen.ContainsKey("setpiece:" + k)) choreBad += Fail("공포 연출 " + k + " 가 어느 회차에도 안 나옴");
        var ues = new System.Text.StringBuilder();
        foreach (var kv in choreSeen) if (kv.Key.StartsWith("unease:")) ues.Append(kv.Key.Substring(7)).Append('=').Append((kv.Value / (float)seeds).ToString("0.00")).Append(' ');
        Debug.Log("DATACHECK unease (per run): " + ues);
        foreach (var t in new[] { UneaseRules.Counter, UneaseRules.InsideFree, UneaseRules.Outside })
            foreach (var k in RunRules.ScareKinds(t, 7))
                for (int lv = 1; lv <= 2; lv++)
                    if (!choreSeen.ContainsKey("unease:" + k + ":" + lv)) choreBad += Fail("불쾌한 일상 " + k + " 단계 " + lv + " 가 어느 회차에도 안 나옴");
        for (int lv = 1; lv <= RunRules.SetPieceMaxLevel("out_glass_writing"); lv++)   // 윗줄만 있는 장부터 보는 앞에서 써지는 아랫줄 글자 수만큼
            for (int k = 0; k <= StoreWorld.GlassWritingLive(lv).Length; k++)
                if (Resources.Load<Texture2D>(StoreWorld.GlassWritingArt(lv, k)) == null) choreBad += Fail("김 서린 유리 글씨 그림 " + StoreWorld.GlassWritingArt(lv, k) + " 이 없음");
        // 창고 문 밑 내 사원증 (tag_door), 불 꺼진 버스 창 (out_bus): Tools/story/setpiece_art.py
        foreach (var art in new[] { "Anomaly/name_tag", "Vehicles/bus_pane_person_0", "Vehicles/bus_pane_person_1", "Vehicles/bus_pane_person_2", "Vehicles/bus_pane_me" })
            if (Resources.Load<Texture2D>(art) == null) choreBad += Fail("공포 연출 그림 " + art + " 이 없음");
        choreBad += CheckCounterPieces(seeds);
        choreBad += CheckSounds();
        return bad + hardRuns + choreBad + finaleBad;
    }

    // 녹음본 (PLAN_STEAM 3-1): Resources/Sounds 의 파일 이름이 게임이 찾는 이름인지(오타면 합성음이 그대로 난다),
    // 합성음 가운데 몇 개가 녹음본으로 바뀌었는지 차례별로 센다.
    static int CheckSounds()
    {
        int bad = 0;
        var names = new HashSet<string>();
        foreach (var f in System.IO.Directory.GetFiles("Assets/Resources/Sounds"))
        {
            string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
            if (ext != ".wav" && ext != ".ogg" && ext != ".mp3") continue;
            string n = System.IO.Path.GetFileNameWithoutExtension(f);
            names.Add(n);
            if (!SynthClips.KnownSoundName(n)) bad += Fail("녹음본 " + n + ext + " 을 게임이 찾지 않음 (이름이 SynthClips.SynthSoundTiers 에 없음)");
        }
        var sb = new System.Text.StringBuilder();
        for (int t = 0; t < SynthClips.SynthSoundTiers.Length; t++)
        {
            var tier = SynthClips.SynthSoundTiers[t];
            int have = 0;
            foreach (var n in tier) if (names.Contains(n)) have++;
            sb.Append(t + 1).Append("차 ").Append(have).Append('/').Append(tier.Length).Append("  ");
        }
        Debug.Log("DATACHECK sounds recorded: " + sb);
        return bad;
    }

    // 7일차 마지막 손님 (day.finale, 회차 배치 밖): 게임처럼 그날 슬롯이 모두 끝난 뒤에 온다.
    // 게임은 rackSeed 로 후보 중 하나를 고르므로 회차 시드로 같은 식으로 고른다. 점장은 언제나 가짜(미믹)여야 한다.
    static int AddFinale(DataRepository repo, List<RunPlanner.DaySchedule> sched, Dictionary<string, int> seen, int seed, int already)
    {
        int bad = 0;
        foreach (var ds in sched)
        {
            var fin = ds.data != null ? ds.data.finale : null;
            if (fin == null || fin.Length == 0) continue;
            var e = repo.Get(fin[(seed & 0x7fffffff) % fin.Length]);
            if (e == null) { if (already + bad < 3) bad += Fail(ds.day + "일차 마지막 손님 " + fin[0] + " 이 없음"); continue; }
            if (!RunRules.IsMonster(e) && already + bad < 3) bad += Fail(e.id + ": 밤에 오는 점장은 언제나 가짜여야 함");
            ds.ordered.Add(e);
            seen["finale:" + e.id] = (seen.ContainsKey("finale:" + e.id) ? seen["finale:" + e.id] : 0) + 1;
        }
        return bad;
    }

    // 회차 7일치 공포 연출 (RunRules.PlanSetPieces, 12-07 PLAN_STEAM 2-1): 다시 정해도 같은지, 다른 후보가 있는데 어제 것을 또 고르지 않았는지,
    // 아직 안 나온 후보가 있는데 나온 것을 또 고르지 않았는지 (어제 것은 빼고 센다)
    // 계산대 연출 (12-10, RunRules.CounterPiecePlan): 다시 정해도 같은지, 1일차는 젖은 발자국 단계 1, 쉬는 날(2일차)엔 없고 다른 날엔 하나,
    // 그날 나올 수 있는 것인지, 어제 것을 또 고르지 않았는지, 마지막 날에 유리 밖의 나가 없는지, 다시 나오면 한 단계 위(5일차부터는 모두 단계 2)인지,
    // 셋 다 단계 1·2가 어느 회차엔가 나오는지
    static int CheckCounterPieces(int seeds)
    {
        int bad = 0;
        var seen = new Dictionary<string, int>();
        for (int seed = 0; seed < seeds; seed++)
        {
            var plan = RunRules.CounterPiecePlan(seed);
            if (string.Join(",", plan) != string.Join(",", RunRules.CounterPiecePlan(seed)) && bad < 5) bad += Fail("seed " + seed + ": 계산대 연출 배치가 다시 정할 때마다 다름");
            var level = new Dictionary<string, int>();
            string yesterday = null;
            for (int d = 1; d <= 7; d++)
            {
                string e = plan[d] ?? "";
                if (d == RunRules.CounterPieceRestDay) { if (e != "" && bad < 5) bad += Fail("seed " + seed + ": 쉬는 날에 계산대 연출 " + e); yesterday = null; continue; }
                if (e == "") { if (bad < 5) bad += Fail("seed " + seed + " " + d + "일차: 계산대 연출이 없음"); yesterday = null; continue; }
                var parts = e.Split(':');
                string k = parts[0];
                int lv = int.Parse(parts[1]);
                Inc(seen, e);
                if (d == 1 && e != "door_steps:1" && bad < 5) bad += Fail("seed " + seed + ": 1일차 계산대 연출이 젖은 발자국 단계 1이 아님 (" + e + ")");
                if (!RunRules.ScareKinds(RunRules.CounterPieces, d).Contains(k) && bad < 5) bad += Fail("seed " + seed + " " + d + "일차: 계산대 연출 " + k + " 는 이 날 나올 수 없음");
                if (k == yesterday && bad < 5) bad += Fail("seed " + seed + " " + d + "일차: 어제 나온 계산대 연출 " + k + " 가 또 나옴");
                int prev; level.TryGetValue(k, out prev);
                if (lv != RunRules.CounterPieceLevel(prev, d) && bad < 5) bad += Fail("seed " + seed + " " + d + "일차: 계산대 연출 " + e + " 의 단계가 앞서 나온 것의 하나 위(늦은 날은 2 이상)가 아님");
                if (d >= RunRules.SetPieceLevel2FromDay && lv < 2 && bad < 5) bad += Fail("seed " + seed + " " + d + "일차: 계산대 연출 " + e + " 가 늦은 날인데 단계 1");
                level[k] = lv;
                yesterday = k;
            }
        }
        var sb = new System.Text.StringBuilder();
        foreach (var kv in seen) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
        Debug.Log("DATACHECK counter pieces: " + sb);
        foreach (var k in RunRules.ScareKinds(RunRules.CounterPieces, 7))
            for (int lv = 1; lv <= RunRules.CounterPieceMaxLevel; lv++)
                if (!seen.ContainsKey(k + ":" + lv)) bad += Fail("계산대 연출 " + k + " 단계 " + lv + " 가 어느 회차에도 안 나옴");
        return bad;
    }

    // 불쾌한 일상 (UneaseRules, 12-13): 다시 정해도 같은지, 사용자가 꼽은 다섯(가리키면 떨어짐·등 뒤 손님·차례로 꺼지는 불·장난 호출벨·냉장고 문)이
    // 회차마다 꼭 나오는지, 계산대 것은 쉬는 날 하루만 빼고 날마다 하나이고 이틀 연속 같지 않은지, 그 자리에 넣을 손님 칸이 있는지,
    // 워크인·창고 것은 그 잡무가 있는 날인지, 바깥 것은 바깥 순찰이 있는 날이고 같은 자리를 쓰는 것과 겹치지 않는지
    static readonly string[] UneaseEveryRun = { "point_fall", "lights_wave", "walkin_turn", "bell_prank", "out_cooler_wave" };
    static int CheckUnease(DataRepository repo, List<DayPlan> plan, int seed, System.Func<DayPlan, bool, List<string>> kindsOf, Dictionary<string, int> seen, int already)
    {
        int bad = 0;
        var days = UneaseRules.Plan(seed, plan, kindsOf);
        var again = UneaseRules.Plan(seed, plan, kindsOf);
        var run = new HashSet<string>();
        int rests = 0;
        string yesterday = "";
        System.Action<string> fail = m => { if (already + bad < 8) bad += Fail("seed " + seed + ": 불쾌한 일상 " + m); };
        for (int d = 1; d <= 7; d++)
        {
            var u = days[d];
            if (u.counter != again[d].counter || u.outside != again[d].outside || string.Join(",", u.inside.ToArray()) != string.Join(",", again[d].inside.ToArray())) fail(d + "일차 배치가 다시 정할 때마다 다름");
            var all = new List<string>(u.inside);
            if (u.counter != "") all.Add(u.counter);
            if (u.outside != "") all.Add(u.outside);
            foreach (var e in all) { Inc(seen, "unease:" + e); run.Add(UneaseRules.Kind(e)); if (d >= UneaseRules.Level2FromDay && UneaseRules.Level(e) < 2 && UneaseRules.Kind(e) != "walkin_turn" && UneaseRules.Kind(e) != "bell_prank") fail(d + "일차 " + e + " 가 늦은 날인데 단계 1"); }
            if (d < UneaseRules.FromDay) { if (all.Count > 0) fail(d + "일차에 " + all[0]); continue; }
            var p = plan.Find(x => x.day == d);
            string ck = UneaseRules.Kind(u.counter);
            if (ck == "") rests++;
            else
            {
                if (ck == yesterday) fail(d + "일차 계산대 " + ck + " 가 어제 것과 같음");
                if (!UneaseCounterFits(repo, p, d)) fail(d + "일차에 " + ck + " 를 넣을 손님 칸이 없음");
            }
            yesterday = ck;
            bool store = p != null && p.sequence.Contains(RunRules.PatrolToken), outside = p != null && p.sequence.Contains(RunRules.OutsideToken);
            if (u.inside.Count > 0 && !store) fail(d + "일차에 매장 순찰이 없는데 " + u.inside[0]);
            if (u.outside != "" && !outside) fail(d + "일차에 바깥 순찰이 없는데 " + u.outside);
            if (u.Inside("walkin_turn") != null && !p.chores.Exists(c => RunRules.ChoreHead(c).Split(':')[0] == "walkin")) fail(d + "일차에 워크인 일이 없는데 walkin_turn");
            if (u.Inside("bell_prank") != null && !p.chores.Exists(c => RunRules.ChoreHead(c).Split(':')[0] == "backroom")) fail(d + "일차에 창고 일이 없는데 bell_prank");
            if (u.outside != "" && UneaseRules.Clash(UneaseRules.Kind(u.outside), p.setpiece_outside, kindsOf(p, true))) Inc(seen, "unease:clash " + UneaseRules.Kind(u.outside));   // 게임은 이때 뺀다
            if (UneaseRules.Kind(u.outside) == "out_cooler_wave" && UneaseRules.Clash("out_cooler_wave", p.setpiece_outside, null)) fail(d + "일차 out_cooler_wave 가 " + p.setpiece_outside + " 와 같은 유리");
        }
        if (rests != 1) fail("계산대 쉬는 날이 " + rests + "일");
        foreach (var k in UneaseEveryRun) if (!run.Contains(k)) fail(k + " 가 이 회차에 안 나옴");
        return bad;
    }

    // 깜짝 놀라는 일 (JumpRules, 12-15): 다시 정해도 같은지, 바깥 셋이 회차마다 거의 다 나오고 이틀 연속 같지 않은지, 쉬는 날이 있는지,
    // 다가오는 것은 위협·서 있는 사람과 겹치지 않는 날인지
    static int CheckJumps(List<DayPlan> plan, int seed, System.Func<DayPlan, bool, List<string>> kindsOf, Dictionary<string, int> seen, int already)
    {
        int bad = 0;
        var unease = UneaseRules.Plan(seed, plan, kindsOf);
        var days = JumpRules.Plan(seed, plan, kindsOf, unease);
        var again = JumpRules.Plan(seed, plan, kindsOf, unease);
        System.Action<string> fail = m => { if (already + bad < 8) bad += Fail("seed " + seed + ": 깜짝 놀라는 일 " + m); };
        var kinds = new HashSet<string>();
        string last = "";
        int creepers = 0, outs = 0;
        for (int d = 1; d <= 7; d++)
        {
            var j = days[d];
            if (j.inside != again[d].inside || j.outside != again[d].outside) fail(d + "일차 배치가 다시 정할 때마다 다름");
            foreach (var e in new[] { j.inside, j.outside }) if (e != "") { Inc(seen, "jump:" + e); kinds.Add(UneaseRules.Kind(e)); }
            var p = plan.Find(x => x.day == d);
            if (j.inside != "" && (p == null || !p.sequence.Contains(RunRules.PatrolToken))) fail(d + "일차에 매장 순찰이 없는데 " + j.inside);
            if (j.outside != "" && (p == null || !p.sequence.Contains(RunRules.OutsideToken))) fail(d + "일차에 바깥 순찰이 없는데 " + j.outside);
            if (UneaseRules.Kind(j.inside) == "creeper") { creepers++; if (!JumpRules.CreeperFits(seed, p, kindsOf, unease)) fail(d + "일차 creeper 가 다른 위협과 겹침"); }
            string ok = UneaseRules.Kind(j.outside);
            if (ok != "") { outs++; if (ok == last) fail(d + "일차 " + ok + " 가 어제 것과 같음"); }
            last = ok;
        }
        Inc(seen, "jump:creeper days " + creepers);
        Inc(seen, "jump:outside days " + outs);
        Inc(seen, "jump:kinds " + kinds.Count);
        return bad;
    }

    // 계산대 연출(GameController.CounterPieceAfterSlot)이 어느 칸에 있어도, 순찰·전화가 아닌 칸이 UneaseRules.CounterGap 만큼 떨어져 하나는 있어야 한다
    static bool UneaseCounterFits(DataRepository repo, DayPlan p, int d)
    {
        DayData day;
        if (p == null || !repo.Days.TryGetValue(d, out day)) return false;
        var ok = new List<int>();
        for (int i = 1; i < day.slots.Length; i++)
        {
            string token = i < p.sequence.Count ? p.sequence[i] : day.slots[i].pool;
            if (token != RunRules.PatrolToken && token != RunRules.OutsideToken && day.slots[i].pool != "phone") ok.Add(i);
        }
        foreach (int a in ok) if (!ok.Exists(b => Mathf.Abs(a - b) >= UneaseRules.CounterGap)) return false;
        return ok.Count > 0;
    }

    static int CheckSetPieceOrder(List<DayPlan> plan, int seed, System.Func<DayPlan, bool, List<string>> kindsOf, int already)
    {
        int bad = 0;
        var before = plan.ConvertAll(p => p.setpiece_store + "/" + p.setpiece_outside);
        RunRules.PlanSetPieces(seed, plan, kindsOf);
        if (string.Join(",", before.ToArray()) != string.Join(",", plan.ConvertAll(p => p.setpiece_store + "/" + p.setpiece_outside).ToArray()) && already + bad < 5) bad += Fail("seed " + seed + ": 공포 연출 배치가 다시 정할 때마다 다름");
        var used = new Dictionary<string, int>();
        var yesterday = new HashSet<string>();
        for (int day = 1; day <= 7; day++)
        {
            var p = plan.Find(x => x.day == day);
            var today = new HashSet<string>();
            if (p != null)
                foreach (bool outdoor in new[] { false, true })
                {
                    string sp = outdoor ? p.setpiece_outside : p.setpiece_store;
                    if (string.IsNullOrEmpty(sp)) continue;
                    var ks = kindsOf(p, outdoor);
                    string th = outdoor ? "" : RunRules.PatrolThreat(seed, day, ks, p.chores, p.empty_store);
                    var cands = RunRules.SetPiecePlanCandidates(seed, day, outdoor, ks, p.chores, th);   // 중간 세기를 빼는 것까지 배치와 같게
                    if (!cands.Contains(sp) && already + bad < 5) bad += Fail("seed " + seed + " " + day + "일차: 공포 연출 " + sp + " 가 그 순찰의 후보가 아님");
                    if (yesterday.Contains(sp) && cands.Exists(k => !yesterday.Contains(k)) && already + bad < 5) bad += Fail("seed " + seed + " " + day + "일차: 다른 후보가 있는데 어제 나온 " + sp + " 가 또 나옴");
                    int u; used.TryGetValue(sp, out u);
                    if (u > 0 && !yesterday.Contains(sp) && cands.Exists(k => !yesterday.Contains(k) && !used.ContainsKey(k)) && already + bad < 5) bad += Fail("seed " + seed + " " + day + "일차: 안 나온 후보가 있는데 " + sp + " 가 또 나옴");
                    used[sp] = u + 1;
                    today.Add(sp);
                }
            yesterday = today;
        }
        return bad;
    }

    // 순찰 위협 (RunRules.PatrolThreat): 매장 순찰이 있는 날만, 호출벨은 BellFromDay·형체는 StalkerFromDay 부터,
    // 사람이 서 있는 이상현상·워크인 '들여다보는 사람'과 형체가, 워크인 차임과 호출벨이 같은 날 나오지 않는다.
    // 게임은 저장 파일의 rackSeed 로 고르지만 같은 함수라서 회차 시드로 확인한다.
    static int CheckPlanThreats(DataRepository repo, List<DayPlan> plan, Dictionary<string, int> seen, int seed, int already)
    {
        int bad = 0;
        foreach (var p in plan)
        {
            if (!p.sequence.Contains(RunRules.PatrolToken)) continue;
            var kinds = new List<string>();
            foreach (var id in p.anomalies) { AnomalyData a; if (repo.Anomalies.TryGetValue(id, out a)) kinds.Add(a.kind); }
            string t = RunRules.PatrolThreat(seed, p.day, kinds, p.chores, p.empty_store);
            string key = "threat:" + (t == "" ? "none" : t);
            seen[key] = (seen.ContainsKey(key) ? seen[key] : 0) + 1;
            if (t != RunRules.PatrolThreat(seed, p.day, kinds, p.chores, p.empty_store) && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 순찰 위협이 부를 때마다 다름");
            // 공포 연출 (12-07): 회차를 시작할 때 7일치를 정한 것(RunRules.PlanSetPieces, PLAN_STEAM 2-1). 그날 나올 수 있는 것만,
            // 잡무에 매인 것은 그 잡무가 있을 때만, 강한 순간이 배치되지 않은 순찰엔 SetPieceFromDay 부터 반드시 하나
            foreach (bool outdoor in new[] { false, true })
            {
                if (outdoor && !p.sequence.Contains(RunRules.OutsideToken)) continue;
                var ks = RunRules.PatrolKinds(repo.Anomalies, p, outdoor);
                string th = outdoor ? "" : t;
                string sp = outdoor ? p.setpiece_outside : p.setpiece_store;
                Inc(seen, "setpiece:" + (sp == "" ? (outdoor ? "out_none" : "none") : sp));
                if (!p.setpiece_planned) bad += Fail("seed " + seed + " " + p.day + "일차: 공포 연출이 회차 배치에 없음");
                bool due = RunRules.SetPieceCandidates(seed, p.day, outdoor, ks, p.chores, th).Count > 0;
                if ((sp != "") != due && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 공포 연출이 " + (due ? "나와야 하는데 없음" : "나오지 않을 순찰인데 있음"));
                if (sp != "")
                {
                    if (!RunRules.ScareKinds(outdoor ? RunRules.SetPieceOutside : RunRules.SetPieceStore, p.day).Contains(sp)) bad += Fail("seed " + seed + " " + p.day + "일차: 공포 연출 " + sp + " 는 이 날·이 순찰에 나올 수 없음");
                    if (RunRules.SetPieceClash(sp, ks)) bad += Fail("seed " + seed + " " + p.day + "일차: 공포 연출 " + sp + " 가 그 순찰의 이상현상과 부딪침 (" + string.Join(",", ks.ToArray()) + ")");
                    if (sp == "parcel_me" && !p.chores.Exists(c => RunRules.ChoreHead(c).Split(':')[0] == "parcel")) bad += Fail("seed " + seed + " " + p.day + "일차: 택배 잡무가 없는데 parcel_me");
                    if (RunRules.SetPieceChoreClash(sp, p.chores)) bad += Fail("seed " + seed + " " + p.day + "일차: 공포 연출 " + sp + " 가 그날 잡무와 부딪침 (창고 정리 날의 문 밑 사원증)");
                    if (sp == "ice_knock" && !p.chores.Exists(c => RunRules.ChoreHead(c) == "restock" || (RunRules.ChoreHead(c).StartsWith("restock:") && RunRules.ChoreHead(c) != "restock:hands")))
                        bad += Fail("seed " + seed + " " + p.day + "일차: 냉동고 잡무가 없는데 ice_knock");
                    if (sp == "ice_knock" && !p.chores.Exists(c => RunRules.ChoreStepIds(c) != null && System.Array.IndexOf(RunRules.ChoreStepIds(c), "ice") >= 0 && RunRules.ChoreHead(c).StartsWith("restock")))
                        bad += Fail("seed " + seed + " " + p.day + "일차: 얼음 채우기 단계가 없는데 ice_knock");
                }
                else if (p.day >= RunRules.SetPieceFromDay && !RunRules.StrongPlanned(p.day, outdoor, ks, p.chores, th))
                    bad += Fail("seed " + seed + " " + p.day + "일차: 강한 순간이 없는 " + (outdoor ? "바깥" : "매장") + " 순찰인데 공포 연출이 없음");
            }
            // 이상 없는 순찰 (12-06): 그 순찰엔 이상현상도, 잡무 이상 변형도, 등 뒤의 형체도 없다
            int inStore = 0, outside = 0;
            foreach (var id in p.anomalies) { AnomalyData a; if (repo.Anomalies.TryGetValue(id, out a)) { if (RunRules.IsOutside(a)) outside++; else inStore++; } }
            if (p.empty_store)
            {
                seen["empty:store"] = (seen.ContainsKey("empty:store") ? seen["empty:store"] : 0) + 1;
                if (inStore > 0 || t == RunRules.StalkerKind || p.chores.Exists(c => RunRules.ChoreHead(c).Contains(":"))) bad += Fail("seed " + seed + " " + p.day + "일차: 이상 없는 매장 순찰에 이상현상·이상 변형·형체가 있음");
            }
            if (p.empty_outside)
            {
                seen["empty:outside"] = (seen.ContainsKey("empty:outside") ? seen["empty:outside"] : 0) + 1;
                if (outside > 0) bad += Fail("seed " + seed + " " + p.day + "일차: 이상 없는 바깥 순찰에 이상현상이 있음");
            }
            if ((p.empty_store || p.empty_outside) && p.day < RunRules.EmptyFromDay) bad += Fail("seed " + seed + " " + p.day + "일차: 이상 없는 순찰은 " + RunRules.EmptyFromDay + "일차부터");
            if (p.empty_store && p.empty_outside) bad += Fail("seed " + seed + " " + p.day + "일차: 두 순찰이 모두 이상 없음");
            if (t == "bell")
            {
                if (p.day < RunRules.BellFromDay) bad += Fail("seed " + seed + " " + p.day + "일차: 호출벨은 " + RunRules.BellFromDay + "일차부터");
                if (p.chores.Exists(c => RunRules.ChoreHead(c) == "walkin:chime")) bad += Fail("seed " + seed + " " + p.day + "일차: 호출벨과 워크인 차임이 같은 날");
            }
            else if (t == RunRules.StalkerKind)
            {
                if (p.day < RunRules.StalkerFromDay) bad += Fail("seed " + seed + " " + p.day + "일차: 등 뒤의 형체는 " + RunRules.StalkerFromDay + "일차부터");
                if (kinds.Contains("standing_figure") || p.chores.Exists(c => RunRules.ChoreHead(c) == "walkin:watcher" || RunRules.ChoreHead(c) == "backroom:figure")) bad += Fail("seed " + seed + " " + p.day + "일차: 등 뒤의 형체와 서 있는 사람이 같은 날");
            }
            else if (t != "") bad += Fail("seed " + seed + ": 모르는 순찰 위협 " + t);
        }
        return bad;
    }

    // 회차 배치의 잡무: 순찰이 있는 날마다 RunRules.ChoresPerDay 개(고를 수 있는 만큼), 나올 날이 된 것만, 같은 날 겹치지 않게,
    // 이상 변형은 그날 나올 수 있는 것만, 헷갈리는 순찰 이상현상과 같은 날 안 나온다
    static int CheckPlanChores(DataRepository repo, List<DayPlan> plan, Dictionary<string, int> seen, int seed, int already)
    {
        int bad = 0;
        foreach (var p in plan)
        {
            if (p.chores == null) continue;
            var kinds = new HashSet<string>();
            foreach (var id in p.anomalies) { AnomalyData a; if (repo.Anomalies.TryGetValue(id, out a)) kinds.Add(a.kind); }
            foreach (var pair in RunRules.AnomalyClash)
                if (kinds.Contains(pair[0]) && kinds.Contains(pair[1])) bad += Fail("seed " + seed + " " + p.day + "일차: 이상현상 " + pair[0] + " 와 " + pair[1] + " 가 같은 날");
            bool patrol = p.sequence.Contains(RunRules.PatrolToken);
            int avail = 0;
            foreach (var c in repo.Chores.Values) if (c.from_day <= p.day && c.where == "patrol") avail++;
            int want = patrol ? System.Math.Min(RunRules.ChoresPerDay, avail) : 0;
            if (p.chores.Count != want && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 잡무 " + p.chores.Count + "개 (기대 " + want + ")");
            var ids = new HashSet<string>();
            foreach (var entry in p.chores)
            {
                var parts = RunRules.ChoreHead(entry).Split(':');
                ChoreData c;
                if (!repo.Chores.TryGetValue(parts[0], out c)) { bad += Fail("seed " + seed + ": 없는 잡무 " + entry); continue; }
                if (!ids.Add(c.id)) bad += Fail("seed " + seed + " " + p.day + "일차: 잡무 " + c.id + " 가 두 번");
                if (c.from_day > p.day) bad += Fail("seed " + seed + " " + p.day + "일차: 잡무 " + c.id + " 는 " + c.from_day + "일차부터");
                seen[c.id] = (seen.ContainsKey(c.id) ? seen[c.id] : 0) + 1;
                // 그날 할 단계: 단계를 고르는 잡무는 pick 개(고를 수 있는 만큼), 나올 날이 된 것만, 겹치지 않게
                var stepIds = RunRules.ChoreStepIds(entry);
                int open = 0;
                foreach (var st in c.steps) if (st.from_day <= p.day) open++;
                int wantSteps = c.pick > 0 ? System.Math.Min(c.pick, open) : open;
                var todaySteps = new List<string>();
                if (stepIds == null) { foreach (var st in c.steps) if (st.from_day <= p.day) todaySteps.Add(st.id); }
                else todaySteps.AddRange(stepIds);
                if (todaySteps.Count != wantSteps && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: " + entry + " 단계 " + todaySteps.Count + "개 (기대 " + wantSteps + ")");
                if (new HashSet<string>(todaySteps).Count != todaySteps.Count) bad += Fail("seed " + seed + " " + p.day + "일차: " + entry + " 단계가 겹침");
                foreach (var sid in todaySteps)
                {
                    ChoreStep st = null;
                    foreach (var x in c.steps) if (x.id == sid) st = x;
                    if (st == null) { bad += Fail("seed " + seed + ": 없는 단계 " + entry); continue; }
                    if (st.from_day > p.day) bad += Fail("seed " + seed + " " + p.day + "일차: 단계 " + c.id + "." + sid + " 는 " + st.from_day + "일차부터");
                    string sk = c.id + "." + sid;
                    seen[sk] = (seen.ContainsKey(sk) ? seen[sk] : 0) + 1;
                }
                if (parts.Length < 2) continue;
                ChoreOdd odd = null;
                if (c.odds != null) foreach (var o in c.odds) if (o.id == parts[1]) odd = o;
                if (odd == null) { bad += Fail("seed " + seed + ": 없는 이상 변형 " + entry); continue; }
                if (odd.from_day > p.day) bad += Fail("seed " + seed + " " + p.day + "일차: 이상 변형 " + entry + " 는 " + odd.from_day + "일차부터");
                foreach (var pair in RunRules.ChoreOddClash) if (pair[0] == odd.kind && kinds.Contains(pair[1])) bad += Fail("seed " + seed + " " + p.day + "일차: " + odd.kind + " 와 " + pair[1] + " 가 같은 날");
                if (odd.needs != null) foreach (var need in odd.needs) if (!todaySteps.Contains(need)) bad += Fail("seed " + seed + " " + p.day + "일차: " + entry + " 인데 단계 " + need + " 가 없음");
                string head = RunRules.ChoreHead(entry);
                seen[head] = (seen.ContainsKey(head) ? seen[head] : 0) + 1;
            }
            // 날마다 다른 잡무: 어제와 같은 잡무 둘을 그대로 하는 날 수 (고를 것이 있으면 0 이어야 한다)
            var prev = plan.Find(q => q.day == p.day - 1);
            if (p.day > 2 && prev != null && prev.chores != null && prev.chores.Count > 0 && p.chores.Count > 0)
            {
                var y = new HashSet<string>();
                foreach (var e in prev.chores) y.Add(RunRules.ChoreHead(e).Split(':')[0]);
                int same = 0;
                foreach (var e in p.chores) if (y.Contains(RunRules.ChoreHead(e).Split(':')[0])) same++;
                int availNew = 0;
                foreach (var c in repo.Chores.Values) if (c.from_day <= p.day && c.where == "patrol" && !y.Contains(c.id)) availNew++;
                if (availNew >= want && same > 0 && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 어제 한 잡무를 또 함 (" + string.Join(",", p.chores.ToArray()) + ")");
                if (same > 0) seen["repeat"] = (seen.ContainsKey("repeat") ? seen["repeat"] : 0) + 1;
            }
            // 창고 정리 날은 창고 문을 연다: 이상현상 '열린 창고 문'이 같은 날 나오면 안 된다 (12-10)
            if (p.chores.Exists(e => RunRules.ChoreHead(e).Split(':')[0] == "backroom") && kinds.Contains("storage_door_open"))
                bad += Fail("seed " + seed + " " + p.day + "일차: 창고 정리와 '열린 창고 문'이 같은 날");
        }
        // 회차에 한 번은 꼭 맡는 잡무 (RunRules.ChoreOnceIds: 워크인 냉장고·창고 정리, 12-10)
        foreach (var once in RunRules.ChoreOnceIds)
        {
            ChoreData oc;
            if (!repo.Chores.TryGetValue(once, out oc)) { bad += Fail("회차에 한 번은 꼭 맡는 잡무 " + once + " 의 데이터가 없음"); continue; }
            bool can = plan.Exists(q => q.day >= oc.from_day && q.sequence.Contains(RunRules.PatrolToken));
            int n = 0;
            foreach (var q in plan) if (q.chores != null && q.chores.Exists(e => RunRules.ChoreHead(e).Split(':')[0] == once)) n++;
            if (can && n == 0) bad += Fail("seed " + seed + ": 잡무 " + once + " 가 회차에 한 번도 안 나옴");
            Inc(seen, "once:" + once + "=" + n);
        }
        return bad;
    }

    // 순찰 하나에 신고할 거리 (배치된 이상현상 + 잡무 이상 변형). 맞서는 것(VanishOnReport)과 어제 놓쳐 다시 나오는 것은 세지 않는다.
    // 신고는 한 순찰에 RunRules.PatrolReportMax 번까지라 이보다 많으면 다 찾을 수 없다.
    static void CountPlanReports(DataRepository repo, List<DayPlan> plan, int[] tally)
    {
        foreach (var p in plan)
        {
            if (p.anomalies == null) continue;
            int store = 0, outside = 0;
            foreach (var id in p.anomalies)
            {
                AnomalyData a;
                if (!repo.Anomalies.TryGetValue(id, out a) || RunRules.VanishOnReport(a.kind)) continue;
                if (RunRules.IsOutside(a)) outside++; else store++;
            }
            if (p.chores != null)
                foreach (var entry in p.chores)
                {
                    var parts = RunRules.ChoreHead(entry).Split(':');
                    ChoreData c;
                    if (parts.Length < 2 || !repo.Chores.TryGetValue(parts[0], out c) || c.odds == null) continue;
                    foreach (var o in c.odds)
                        if (o.id == parts[1] && System.Array.IndexOf(RunRules.ChoreOddKinds, o.kind) >= 0 && !RunRules.VanishOnReport(o.kind)) store++;
                }
            if (p.sequence == null) continue;
            if (p.sequence.Contains(RunRules.PatrolToken)) tally[System.Math.Min(store, tally.Length - 1)]++;
            if (p.sequence.Contains(RunRules.OutsideToken)) tally[System.Math.Min(outside, tally.Length - 1)]++;
        }
    }

    // 회차 배치의 물류 입고: 3일차부터 날마다 하나, 그 날 나올 수 있는 것, 첫날은 평범한 입고. 손님 배치에는 섞이지 않는다.
    static int CheckPlanDelivery(DataRepository repo, List<DayPlan> plan, Dictionary<string, int> seen, int seed, int already)
    {
        int bad = 0;
        foreach (var p in plan)
        {
            bool want = p.day >= RunRules.DeliveryFromDay;
            if (string.IsNullOrEmpty(p.delivery))
            {
                if (want && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 물류 입고가 없음");
                continue;
            }
            var e = repo.Get(p.delivery);
            if (!want || e == null || !RunRules.IsDelivery(e)) { if (already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 잘못된 물류 입고 " + p.delivery); continue; }
            int from = e.condition != null ? e.condition.day : 0;
            if (from > p.day) bad += Fail("seed " + seed + " " + p.day + "일차: " + e.id + " 는 " + from + "일차부터");
            if (p.day == RunRules.DeliveryFromDay && (RunRules.IsMonster(e) || e.delivery.extra > 0)) bad += Fail("seed " + seed + ": 첫 입고(" + p.day + "일차)가 평범하지 않음 " + e.id);
            if (p.customers.Contains(e.id) || p.sequence.Contains(e.id)) bad += Fail("seed " + seed + " " + p.day + "일차: 입고 " + e.id + " 가 손님 자리에 섞임");
            string kind = RunRules.IsMonster(e) ? "delivery:monster" : e.delivery.extra > 0 ? "delivery:extra" : "delivery:normal";
            seen[kind] = (seen.ContainsKey(kind) ? seen[kind] : 0) + 1;
            seen[e.id] = (seen.ContainsKey(e.id) ? seen[e.id] : 0) + 1;
        }
        return bad;
    }

    // 물류 입고 이벤트 (type "delivery", 수칙 R14): 송장·상자 수, 정답, 단서
    //   평범한 입고(사람, extra 0): 서명(sell) 정답 / 송장에 없는 상자(사람, extra>0): 돌려보내기(refuse) 정답 / 사람이 아닌 기사: 비상벨 정답
    // 머무는 손님 (EventData.stay): 종류, 사람, 판매가 정답, 컵라면·소주를 산다. 종류마다 하나 이상.
    static int CheckStayData(DataRepository repo)
    {
        int bad = 0, ramen = 0, parasol = 0;
        foreach (var e in repo.Events.Values)
        {
            if (string.IsNullOrEmpty(e.stay)) continue;
            string at = "머무는 손님 " + e.id;
            if (System.Array.IndexOf(RunRules.StayKinds, e.stay) < 0) { bad += Fail(at + ": stay '" + e.stay + "' 는 ramen/parasol"); continue; }
            if (e.truth != "human") bad += Fail(at + ": 사람만 머문다");
            var o = e.outcomes != null ? e.outcomes.sell : null;
            if (o == null || !o.correct) bad += Fail(at + ": 판매가 정답이 아님 (판매해야 머문다)");
            string need = e.stay == "ramen" ? "cupramen" : "soju";
            bool has = false;
            if (e.items != null) foreach (var it in e.items) if (it != null && it.id == need) has = true;
            if (!has) bad += Fail(at + ": " + need + " 를 사지 않음");
            if (e.stay == "ramen") ramen++; else parasol++;
        }
        if (ramen == 0 || parasol == 0) bad += Fail("머무는 손님: 컵라면 " + ramen + ", 파라솔 " + parasol + " (종류마다 하나 이상)");
        Debug.Log("DATACHECK stay ramen=" + ramen + " parasol=" + parasol);
        return bad;
    }

    // 퇴근길·집 (Data/story/home.json, PLAN_NEXT 5단계): 마지막 날(엔딩)을 뺀 날마다 하나. 보여 주기만 한다(위험도·엔딩 없음).
    static int CheckHomeData(DataRepository repo)
    {
        int bad = 0;
        var h = repo.Home;
        if (h == null || h.days == null) return Fail("퇴근길: Data/story/home.json 이 없음");
        int last = 0;
        foreach (var k in repo.Days.Keys) last = Mathf.Max(last, k);
        var seen = new HashSet<int>();
        foreach (var d in h.days)
        {
            if (d == null) continue;
            string at = "퇴근길 " + d.day + "일차";
            if (!seen.Add(d.day)) bad += Fail(at + ": 두 번 있음");
            if (d.day < 1 || d.day >= last) bad += Fail(at + ": 1~" + (last - 1) + "일차만 (마지막 날은 엔딩)");
            if (string.IsNullOrEmpty(d.time) || (d.place != "road" && d.place != "room")) bad += Fail(at + ": time·place(road/room)");
            if (d.lines == null || d.lines.Length == 0) bad += Fail(at + ": 속말이 없음");
            if (d.mom == null || d.mom.Length == 0) bad += Fail(at + ": 엄마 문자가 없음");
            if (d.missed < 0) bad += Fail(at + ": 부재중 전화 수가 음수");
            if (!string.IsNullOrEmpty(d.steps) && d.steps != "follow" && d.steps != "door") bad += Fail(at + ": 모르는 발소리 '" + d.steps + "'");
        }
        for (int dd = 1; dd < last; dd++) if (!seen.Contains(dd)) bad += Fail("퇴근길: " + dd + "일차 장면이 없음");
        Debug.Log("DATACHECK home days=" + seen.Count);
        return bad;
    }

    // 전 타임 알바 하은 (PLAN_NEXT 5단계). 1~3일차 교대 때 직접 인수인계를 하고(handover.json senior), 4일차부터 안 나온다.
    // 6일차 고정 슬롯에 하은의 얼굴을 한 것(type senior, 언제나 괴물)이 온다. 판별은 위장 단골과 같다(R05).
    // 하은은 처음부터 끝까지 반말이다: 존댓말이 섞이면 말투 수칙(R06)의 단서가 되어 버린다.
    // 윤 간호사 실종과 5일차 경찰 (12-07, GameController.Police.cs): 경찰은 이야기뿐이라 손님 집계에 들지 않는다.
    static int CheckPoliceData(DataRepository repo)
    {
        int bad = 0;
        var e = repo.Get(RunRules.PoliceEvent);
        if (e == null) return Fail("경찰: 이벤트 " + RunRules.PoliceEvent + " 이 없음");
        string at = "경찰 " + e.id;
        if (!RunRules.IsPolice(e) || e.truth != "human") bad += Fail(at + ": type police · truth human 이어야 함 (진짜 경찰, 3D 로 들어온다)");
        if (!string.IsNullOrEmpty(e.npc)) bad += Fail(at + ": npc 를 두지 않는다 (단골 집계·회차 배치에 들어가면 안 됨)");
        if (!e.no_id) bad += Fail(at + ": 신분증을 보이지 않는다 (no_id)");
        if (e.condition == null || e.condition.day != RunRules.PoliceDay || e.condition.day_max != RunRules.PoliceDay) bad += Fail(at + ": " + RunRules.PoliceDay + "일차에만 나와야 함");
        if (e.choices == null || e.choices.Length != 1 || e.choices[0] != "see_off") bad += Fail(at + ": 판단은 see_off 하나 (문답은 GameController.Police.cs)");
        var o = e.outcomes != null ? e.outcomes.Get("see_off") : null;
        if (o == null || !o.correct || o.risk != 0 || (o.flags != null && o.flags.Length > 0)) bad += Fail(at + ": see_off 는 정답·위험도 0·플래그 없음 (이야기뿐)");
        if (e.items != null && e.items.Length > 0) bad += Fail(at + ": 사는 물건이 없어야 함");
        if (e.appearance == null || e.appearance.face != "police") bad += Fail(at + ": 얼굴이 경찰 모델(police)이 아님");
        if (Resources.Load<TextAsset>("Characters/police") == null) Debug.LogWarning("DATACHECK 경찰 모델(Characters/police)이 아직 없음: 기본 도형으로 들어온다");
        int lastDay = RunRules.YoonLastDay, policeDay = RunRules.PoliceDay;
        if (lastDay >= policeDay) bad += Fail("경찰: 윤 간호사의 마지막 날(" + lastDay + ")이 경찰이 오는 날보다 늦음");
        // 진짜는 1~YoonLastDay 일차 중 서로 다른 날 YoonMin 번 이상 온다 → 마지막 날은 YoonMin 일차부터 (전단 그림 3·4)
        for (int d = RunRules.YoonMin; d <= lastDay; d++)
            if (Resources.Load<Texture2D>("Posters/missing_yoon_" + d) == null) bad += Fail("경찰: 실종 전단 Posters/missing_yoon_" + d + " 이 없음");
        DayData d5;
        if (!repo.Days.TryGetValue(RunRules.PoliceDay, out d5) || d5.slots == null) bad += Fail("경찰: " + RunRules.PoliceDay + "일차가 없음");
        else
        {
            bool slot = false;
            foreach (var sl in d5.slots) if (string.CompareOrdinal(sl.time ?? "", RunRules.PoliceAfter) >= 0) slot = true;
            if (!slot) bad += Fail("경찰: " + RunRules.PoliceDay + "일차에 " + RunRules.PoliceAfter + " 이후 슬롯이 없음");
        }
        // 진짜 윤 간호사 변형은 실종 전에만, 실종 뒤에 '윤 간호사'로 오는 것은 위장뿐
        int fakesAfter = 0;
        foreach (var y in repo.Events.Values)
        {
            if (y == null || y.npc != "yoon") continue;
            int from = y.condition != null && y.condition.day > 0 ? y.condition.day : 1;
            if (y.truth == "human" && from > RunRules.YoonLastDay) bad += Fail(y.id + ": 진짜 윤 간호사가 실종 뒤(" + from + "일차)에 나옴");
            if (RunRules.IsDisguise(y) && (y.condition == null || y.condition.day_max == 0 || y.condition.day_max >= RunRules.PoliceDay)) fakesAfter++;
        }
        if (fakesAfter == 0) bad += Fail("경찰: 실종 뒤에 올 위장 윤 간호사 변형이 없음");
        Debug.Log("DATACHECK police event=" + e.id + " day=" + RunRules.PoliceDay + " after=" + RunRules.PoliceAfter + " yoon_last_day<=" + RunRules.YoonLastDay + " fake_variants_after=" + fakesAfter);
        return bad;
    }

    // 회차마다: 진짜 윤 간호사는 1~YoonLastDay 일차에만, 마지막 날은 어디인지, 실종 뒤에 가짜가 오는지 센다
    static int CheckPlanYoon(DataRepository repo, List<DayPlan> plan, Dictionary<string, int> seen, int seed, int already)
    {
        int bad = 0, last = 0;
        var fakeDays = new List<int>();
        foreach (var p in plan)
        {
            if (p == null || p.customers == null) continue;
            foreach (var id in p.customers)
            {
                var e = repo.Get(id);
                if (e == null || e.npc != "yoon") continue;
                if (e.truth == "human")
                {
                    if (p.day > RunRules.YoonLastDay && already + bad < 5) bad += Fail("seed " + seed + " " + p.day + "일차: 실종된 윤 간호사(진짜)가 나옴 " + id);
                    last = Mathf.Max(last, p.day);
                }
                else fakeDays.Add(p.day);
            }
        }
        Inc(seen, "yoon:last" + last);
        bool after = false;
        foreach (var d in fakeDays)
            if (d > last)
            {
                after = true;
                Inc(seen, "yoon:fake_d" + d);
            }
        if (after) Inc(seen, "yoon:fake_after_missing");
        return bad;
    }

    static int CheckSeniorData(DataRepository repo)
    {
        int bad = 0;
        var e = repo.Get(RunRules.SeniorEvent);
        if (e == null) return Fail("하은: 이벤트 " + RunRules.SeniorEvent + " 이 없음");
        string at = "하은 " + e.id;
        if (!RunRules.IsSeniorFake(e) || e.truth != "mimic") bad += Fail(at + ": type senior · truth mimic 이어야 함 (언제나 가짜)");
        if (!string.IsNullOrEmpty(e.npc)) bad += Fail(at + ": npc 를 두지 않는다 (단골 집계에 들어가면 안 됨)");
        if (e.condition == null || e.condition.day != RunRules.SeniorDay || e.condition.day_max != RunRules.SeniorDay) bad += Fail(at + ": " + RunRules.SeniorDay + "일차에만 나와야 함");
        if (e.appearance == null || e.appearance.face != "haeun") bad += Fail(at + ": 얼굴이 하은 모델(haeun)이 아님");
        if (Resources.Load<TextAsset>("Characters/haeun") == null || Resources.Load<Texture2D>("Faces/haeun") == null) bad += Fail("하은: 모델·신분증 사진(haeun)이 없음");
        var o = e.outcomes;
        if (o == null || o.refuse == null || !o.refuse.correct || (o.sell != null && o.sell.correct) || (o.alarm != null && o.alarm.correct))
            bad += Fail(at + ": 위장 단골처럼 조용히 거절만 정답이어야 함 (R05)");
        bool r05 = false;
        if (e.clues != null) foreach (var c in e.clues) if (c.rule == "R05") r05 = true;
        if (!r05) bad += Fail(at + ": R05 단서가 없음");
        if (e.dialogue == null || string.IsNullOrEmpty(e.dialogue.enter) || string.IsNullOrEmpty(e.dialogue.pay)) bad += Fail(at + ": 거짓말은 첫마디·계산 중 대사에 있어야 함");
        foreach (var k in new[] { "where", "rain", "time" })
        {
            bool has = false;
            if (e.dialogue != null && e.dialogue.ask != null) foreach (var l in e.dialogue.ask) if (l != null && l.q == k && !string.IsNullOrEmpty(l.a)) has = true;
            if (!has) bad += Fail(at + ": 말 걸기 '" + k + "' 대답이 없음 (NPC 기본 대답이 없다)");
        }
        // 6일차 고정 슬롯 하나
        DayData d6;
        int slots = 0;
        if (repo.Days.TryGetValue(RunRules.SeniorDay, out d6) && d6.slots != null)
            foreach (var sl in d6.slots) if (sl.@fixed == e.id) slots++;
        if (slots != 1) bad += Fail(at + ": " + RunRules.SeniorDay + "일차 고정 슬롯이 " + slots + "개 (하나여야 함)");
        foreach (var kv in repo.Days)
            if (kv.Key != RunRules.SeniorDay && kv.Value.slots != null)
                foreach (var sl in kv.Value.slots) if (sl.@fixed == e.id) bad += Fail(at + ": " + kv.Key + "일차에도 고정됨");
        // 교대: 1~SeniorLastShift 일차만 하은이 직접
        var polite = new System.Text.RegularExpressions.Regex(@"(요|죠|니다|니까)[.?!…~]*$");
        var said = new List<string>();
        if (repo.Handover != null && repo.Handover.days != null)
            foreach (var h in repo.Handover.days)
            {
                if (h == null) continue;
                if (h.senior != (h.day <= RunRules.SeniorLastShift)) bad += Fail("하은: 교대 " + h.day + "일차 senior=" + h.senior + " (1~" + RunRules.SeniorLastShift + "일차만 직접 나온다)");
                if (h.senior && h.lines != null) said.AddRange(h.lines);
            }
        var dl = e.dialogue;
        if (dl != null)
        {
            said.AddRange(new[] { dl.enter, dl.pay, dl.ask_id, dl.stare_3s, dl.idle_10s, dl.on_sell });
            if (dl.ask != null) foreach (var l in dl.ask) if (l != null) said.Add(l.a);
        }
        foreach (var line in said)
        {
            string say = System.Text.RegularExpressions.Regex.Replace(line ?? "", @"\([^)]*\)", " ");
            foreach (var sent in System.Text.RegularExpressions.Regex.Split(say, @"(?<=[.?!])\s+"))
            {
                string t = sent.Trim();
                if (t.Length > 0 && polite.IsMatch(t)) bad += Fail("하은: 늘 반말이다 (존댓말은 R06 단서) — \"" + t + "\"");
            }
        }
        Debug.Log("DATACHECK senior event=" + e.id + " day=" + RunRules.SeniorDay + " lines=" + said.Count);
        return bad;
    }

    // 출근길 (Data/story/commute.json, PLAN_NEXT 5단계): RunRules.CommuteDays(1·4·7일차)에 하루 하나.
    // 전단은 날마다 늘고 불 켜진 창은 줄어든다. 점장은 1일차 하루만 나오고 늘 존댓말이다(7일차 가짜의 말투 단서 R06 과 견준다).
    // 7일차 마지막 손님은 언제나 가짜이고 같은 점장 모델을 쓴다. 전단·점장 모델·신분증 사진이 있어야 한다.
    static int CheckCommuteData(DataRepository repo)
    {
        int bad = 0, managerDay = 0;
        var c = repo.Commute;
        if (c == null || c.days == null) return Fail("출근길: Data/story/commute.json 이 없음");
        var days = new List<CommuteDay>();
        foreach (var d in c.days) if (d != null) days.Add(d);
        days.Sort((x, y) => x.day.CompareTo(y.day));
        var want = new List<int>(RunRules.CommuteDays);
        var got = days.ConvertAll(d => d.day);
        if (string.Join(",", want) != string.Join(",", got)) bad += Fail("출근길: 날이 " + string.Join(",", got) + " (RunRules.CommuteDays " + string.Join(",", want) + " 이어야 함)");
        int prevPosters = -1, prevLit = int.MaxValue;
        var polite = new System.Text.RegularExpressions.Regex(@"(요|죠|니다|니까)[.?!…~]*$");
        foreach (var d in days)
        {
            string at = "출근길 " + d.day + "일차";
            if (string.IsNullOrEmpty(d.time) || string.IsNullOrEmpty(d.caption)) bad += Fail(at + ": time·caption 이 비어 있음");
            if (d.posters < 0 || d.posters > OutsideLayout.PosterSpots.Length) bad += Fail(at + ": 전단 " + d.posters + "장 (자리 " + OutsideLayout.PosterSpots.Length + ")");
            if (d.posters < prevPosters) bad += Fail(at + ": 전단이 앞날보다 적음");
            prevPosters = d.posters;
            int lit = d.lit != null ? d.lit.Length : 0;
            if (lit > prevLit) bad += Fail(at + ": 불 켜진 창이 앞날보다 많음");
            prevLit = lit;
            if (d.lit != null) foreach (var w in d.lit) if (w < 0 || w >= OutsideLayout.Windows.Length) bad += Fail(at + ": 창 번호 " + w + " 없음");
            if (d.posterSenior && d.day <= RunRules.SeniorDay) bad += Fail(at + ": 하은의 전단은 손님으로 온 " + RunRules.SeniorDay + "일차 뒤에만");
            if (d.senior && d.day > RunRules.SeniorLastShift) bad += Fail(at + ": 하은은 " + RunRules.SeniorLastShift + "일차까지만 계산대에 있다");
            if (!d.manager) continue;
            managerDay = managerDay == 0 ? d.day : -1;
            if (d.lines == null || d.lines.Length < 2) { bad += Fail(at + ": 점장이 할 말이 없음"); continue; }
            if (d.give < 1 || d.give >= d.lines.Length) bad += Fail(at + ": give " + d.give + " 는 1~" + (d.lines.Length - 1));
            foreach (var line in d.lines)
            {
                string say = System.Text.RegularExpressions.Regex.Replace(line ?? "", @"\([^)]*\)", " ");
                foreach (var sent in System.Text.RegularExpressions.Regex.Split(say, @"(?<=[.?!])\s+"))
                {
                    string t = sent.Trim();
                    if (t.Length > 0 && !polite.IsMatch(t)) bad += Fail(at + ": 점장은 늘 존댓말 — \"" + t + "\"");
                }
            }
        }
        if (managerDay != 1) bad += Fail("출근길: 점장은 1일차 하루만 나온다 (지금 " + managerDay + ")");
        for (int i = 0; i < RunRules.MissingPosters; i++)
            if (Resources.Load<Texture2D>("Posters/missing_" + i) == null) bad += Fail("출근길: 전단 그림 Posters/missing_" + i + " 이 없음");
        if (Resources.Load<Texture2D>("Posters/missing_senior") == null) bad += Fail("출근길: 하은의 전단 그림이 없음");
        if (Resources.Load<TextAsset>("Characters/manager") == null || Resources.Load<Texture2D>("Faces/manager") == null) bad += Fail("출근길: 점장 모델·신분증 사진(manager)이 없음");
        // 7일차 마지막 손님: 언제나 가짜, 점장 모델
        DayData d7;
        if (repo.Days.TryGetValue(7, out d7) && d7.finale != null)
            foreach (var id in d7.finale)
            {
                var e = repo.Get(id);
                if (e == null) { bad += Fail("마지막 손님 " + id + " 이 없음"); continue; }
                if (e.truth == "human") bad += Fail("마지막 손님 " + id + ": 7일차 밤의 점장은 언제나 가짜");
                if (e.appearance == null || e.appearance.face != "manager") bad += Fail("마지막 손님 " + id + ": 얼굴이 점장 모델(manager)이 아님");
            }
        else bad += Fail("마지막 손님: day7 finale 가 없음");
        Debug.Log("DATACHECK commute days=" + string.Join(",", got) + " posters=" + string.Join(",", days.ConvertAll(d => d.posters.ToString())) + " manager_day=" + managerDay);
        return bad;
    }

    // 교대·인수인계 (Data/chores/handover.json): 1~7일차 하루 하나. 선배가 있는 날은 말, 없는 날은 한 줄, 메모 글씨·서명.
    // 12-11: 금고 시재 세기(수칙 R15)를 뺐다 — R15 가 다시 생기거나 메모에 시재 줄이 남아 있으면 안 된다.
    static int CheckHandoverData(DataRepository repo)
    {
        int bad = 0;
        var h = repo.Handover;
        if (h == null || h.days == null) return Fail("교대: Data/chores/handover.json 이 없음");
        foreach (var r in repo.Rules) if (r.id == "R15") bad += Fail("교대: 수칙 R15(교대·시재)는 12-11 에 뺐다");
        var seen = new HashSet<int>();
        foreach (var d in h.days)
        {
            if (d == null) { bad += Fail("교대: 빈 날"); continue; }
            string at = "교대 " + d.day + "일차";
            if (d.day < 1 || d.day > 7 || !seen.Add(d.day)) bad += Fail(at + ": 날이 1~7 밖이거나 겹침");
            if (string.IsNullOrEmpty(d.memo)) bad += Fail(at + ": 메모가 없음");
            else if (d.memo.Contains("시재") || d.memo.Contains("×")) bad += Fail(at + ": 메모에 시재 줄이 남아 있음");
            if (d.senior ? (d.lines == null || d.lines.Length == 0) : string.IsNullOrEmpty(d.absent)) bad += Fail(at + ": 선배의 말(lines) 또는 없을 때 글(absent)이 없음");
            if (d.lines != null) foreach (var l in d.lines) if (l.Contains("시재") || l.Contains("권종")) bad += Fail(at + ": 선배가 아직 시재 세기를 말함");
            if (d.hand != "senior" && d.hand != "other") bad += Fail(at + ": hand 는 senior/other");
            if (string.IsNullOrEmpty(d.sign)) bad += Fail(at + ": 서명이 없음");
        }
        for (int day = 1; day <= 7; day++) if (!seen.Contains(day)) bad += Fail("교대: " + day + "일차가 없음");
        Debug.Log("DATACHECK handover days=" + seen.Count);
        return bad;
    }

    static int CheckDeliveryData(DataRepository repo)
    {
        int bad = 0, normal = 0, extra = 0, monster = 0;
        RuleData r14 = null;
        foreach (var r in repo.Rules) if (r.id == "R14") r14 = r;
        var src = repo.PlannerSource();
        foreach (var e in repo.Events.Values)
        {
            if (!RunRules.IsDelivery(e)) continue;
            string at = "입고 " + e.id;
            var d = e.delivery;
            if (d == null || d.lines == null || d.lines.Length == 0) { bad += Fail(at + ": 송장(delivery.lines)이 없음"); continue; }
            foreach (var l in d.lines) if (l == null || string.IsNullOrEmpty(l.name) || l.boxes <= 0) bad += Fail(at + ": 송장 줄에 품목·상자 수가 빠짐");
            int n = d.Listed + d.extra;
            if (d.extra < 0 || n < 1 || n > RunRules.DeliveryMaxBoxes) bad += Fail(at + ": 상자 " + n + "개 (1~" + RunRules.DeliveryMaxBoxes + ")");
            if (!RunRules.IsCustomer(e)) bad += Fail(at + ": truth 가 human/mimic 이 아님 (기사는 3D 로 들어온다)");
            if (e.npc != "driver" || repo.Npc("driver") == null) bad += Fail(at + ": NPC driver 가 아님");
            int from = e.condition != null ? e.condition.day : 0;
            if (from < RunRules.DeliveryFromDay) bad += Fail(at + ": " + RunRules.DeliveryFromDay + "일차 전에 나옴");
            if (!e.no_id || (e.items != null && e.items.Length > 0) || !string.IsNullOrEmpty(e.payment) || (e.request != null && !string.IsNullOrEmpty(e.request.kind)))
                bad += Fail(at + ": 기사는 물건·결제·신분증·부탁이 없다");
            if (e.choices == null || e.choices.Length != 3 || System.Array.IndexOf(e.choices, "sell") < 0 || System.Array.IndexOf(e.choices, "refuse") < 0 || System.Array.IndexOf(e.choices, "alarm") < 0)
                bad += Fail(at + ": 선택지는 sell·refuse·alarm");
            string want = RunRules.IsMonster(e) ? "alarm" : d.extra > 0 ? "refuse" : "sell";
            int correct = 0;
            foreach (var c in new[] { "sell", "refuse", "alarm" })
            {
                var o = e.outcomes != null ? e.outcomes.Get(c) : null;
                if (o == null) { bad += Fail(at + ": " + c + " 결과가 없음"); continue; }
                if (o.correct) correct++;
                if (o.correct != (c == want)) bad += Fail(at + ": 정답은 " + want + " 하나여야 함 (" + c + ")");
                if (!o.correct && c == "sell" && o.risk <= 0) bad += Fail(at + ": 틀린 서명에 위험도 + 가 없음");   // 급여는 12-09 에 뺐다
            }
            if (correct != 1) bad += Fail(at + ": 정답이 " + correct + "개");
            if (RunRules.IsMonster(e) && d.extra > 0) bad += Fail(at + ": 사람이 아닌 기사에 송장에 없는 상자까지 겹침");
            bool boxClue = false;
            if (e.clues != null) foreach (var c in e.clues) if (c.target == "delivery_boxes" && c.rule == "R14") boxClue = true;
            if (!boxClue) bad += Fail(at + ": 상자 수 단서(delivery_boxes, R14)가 없음");
            if (!RunPlanner.Solvable(src, e, from)) bad += Fail(at + ": " + from + "일차까지 공개된 수칙으로 확인되는 단서가 없음");
            if (RunRules.IsMonster(e)) monster++; else if (d.extra > 0) extra++; else normal++;
        }
        if (normal + extra + monster > 0)
        {
            if (r14 == null || r14.act != "refuse") bad += Fail("물류 입고가 있는데 수칙 R14(물류 입고)가 없음");
            else if (r14.day > RunRules.DeliveryFromDay) bad += Fail("R14 가 첫 입고(" + RunRules.DeliveryFromDay + "일차)보다 늦게 공개됨");
            // 날마다 고를 수 있는 평범한 입고가 있어야 하고, 4일차부터는 세 가지가 다 있어야 한다
            for (int day = RunRules.DeliveryFromDay; day <= 7; day++)
            {
                int dn = 0, de = 0, dm = 0;
                foreach (var e in repo.Events.Values)
                {
                    if (!RunRules.IsDelivery(e) || e.delivery == null) continue;
                    if (!Condition.InDays(e.condition, day)) continue;
                    if (RunRules.IsMonster(e)) dm++; else if (e.delivery.extra > 0) de++; else dn++;
                }
                if (dn == 0) bad += Fail(day + "일차에 고를 평범한 입고가 없음");
                if (day > RunRules.DeliveryFromDay && (de == 0 || dm == 0)) bad += Fail(day + "일차에 송장에 없는 상자·사람이 아닌 기사 입고가 없음");
            }
        }
        Debug.Log("DATACHECK deliveries normal=" + normal + " extra=" + extra + " monster=" + monster);
        return bad;
    }

    // 잡무 단계의 매장 자리 (StoreWorld.ChoreSpotAt 에 case 가 있는지: 없으면 Vector3.zero)
    static bool ChoreSpotKnown(string key)
    {
        var go = new GameObject("DataCheck_World");
        try
        {
            var w = go.AddComponent<StoreWorld>();
            return w.ChoreSpotAt(key) != Vector3.zero;
        }
        finally { Object.DestroyImmediate(go); }
    }

    // 잡무 데이터 (Data/chores/*.json): 자리·동작, 이상 변형의 종류와 날, 잡무 수칙 R12
    static int CheckChoreData(DataRepository repo)
    {
        int bad = 0;
        RuleData r12 = null;
        foreach (var r in repo.Rules) if (r.id == "R12") r12 = r;
        int first = 99;
        foreach (var c in repo.Chores.Values)
        {
            string at = "잡무 " + c.id;
            if (string.IsNullOrEmpty(c.label)) bad += Fail(at + ": 이름이 없음");
            if (c.where != "patrol") bad += Fail(at + ": 모르는 때 '" + c.where + "'");
            if (c.from_day < 2) bad += Fail(at + ": 순찰은 2일차부터");
            first = System.Math.Min(first, c.from_day);
            foreach (var st in c.steps)
                if (st == null || string.IsNullOrEmpty(st.id) || string.IsNullOrEmpty(st.label) || string.IsNullOrEmpty(st.verb) || st.sec <= 0f)
                    bad += Fail(at + ": 단계에 id·label·verb·sec 가 빠짐");
            if (c.pick < 0 || c.pick > c.steps.Length) bad += Fail(at + ": pick " + c.pick + " 이 단계 수 밖");
            if (c.pick > 0 && c.ordered) bad += Fail(at + ": 순서가 있는 잡무는 단계를 고르지 않는다");
            foreach (var st in c.steps) if (st != null && st.from_day > 7) bad += Fail(at + ": 단계 " + st.id + " 가 7일차 뒤");
            // 3D 자리가 있는지 (StoreWorld.ChoreSpotAt)
            foreach (var st in c.steps)
                if (st != null && !ChoreSpotKnown(c.id + "." + st.id)) bad += Fail(at + ": 단계 " + st.id + " 의 매장 자리가 없음 (StoreWorld.ChoreSpotAt)");
            if (c.odds == null) continue;
            foreach (var o in c.odds)
            {
                if (string.IsNullOrEmpty(o.id) || string.IsNullOrEmpty(o.label) || string.IsNullOrEmpty(o.text)) bad += Fail(at + ": 이상 변형에 id·label·text 가 빠짐");
                if (o.from_day < c.from_day) bad += Fail(at + ": 이상 변형 " + o.id + " 이 잡무보다 먼저 나옴");
                if (!string.IsNullOrEmpty(o.kind) && System.Array.IndexOf(RunRules.ChoreOddKinds, o.kind) < 0) bad += Fail(at + ": 연출이 없는 이상 변형 " + o.kind);
                // 워크인의 내 얼굴 전단 (StoreWorld.MyPosters.cs): 그날 새벽 날짜가 찍힌 전단이 나올 수 있는 날마다 있어야 한다
                if (o.kind == "walkin_posters")
                    for (int d = Mathf.Max(o.from_day, c.from_day); d <= 7; d++)
                        if (Resources.Load<Texture2D>("Posters/missing_me_" + Mathf.Clamp(d, 4, 7)) == null) bad += Fail(at + ": " + d + "일차 내 얼굴 전단 Posters/missing_me_" + d + " 이 없음");
                if (o.needs != null)
                    foreach (var need in o.needs)
                    {
                        bool has = false;
                        foreach (var st in c.steps) if (st != null && st.id == need) has = true;
                        if (!has) bad += Fail(at + ": 이상 변형 " + o.id + " 이 없는 단계 " + need + " 를 필요로 함");
                    }
                if (c.pick > 0 && (o.needs == null || o.needs.Length == 0) && !string.IsNullOrEmpty(o.kind)) bad += Fail(at + ": 단계를 고르는 잡무의 이상 변형 " + o.id + " 에 needs 가 없음");
                // 신고로 찾지 않는 변형은 GameController.Chores 가 id 로 처리한다
                if (string.IsNullOrEmpty(o.kind) && System.Array.IndexOf(new[] { "waste:date", "walkin:chime", "backroom:door" }, c.id + ":" + o.id) < 0) bad += Fail(at + ": 처리하는 코드가 없는 이상 변형 " + o.id);
            }
            // 워크인 냉장고는 수칙 R13 이 평소 모습을 적는다
            if (c.id == "walkin")
            {
                RuleData r13 = null;
                foreach (var r in repo.Rules) if (r.id == "R13") r13 = r;
                if (r13 == null || r13.act != "patrol") bad += Fail("워크인 냉장고 잡무가 있는데 순찰 수칙 R13 이 없음");
                else if (r13.day > c.from_day) bad += Fail("R13 이 워크인 냉장고(" + c.from_day + "일차)보다 늦게 공개됨");
            }
            // 창고 정리: 구석의 사람(신고)은 수칙 R13 이 평소 모습(구석은 비어 있다)을 적는다. 잡무 자체는 R12 로 충분하다
            if (c.id == "backroom" && c.odds != null)
            {
                RuleData r13 = null;
                foreach (var r in repo.Rules) if (r.id == "R13") r13 = r;
                foreach (var o in c.odds)
                    if (!string.IsNullOrEmpty(o.kind) && (r13 == null || r13.day > o.from_day)) bad += Fail("창고 이상 변형 " + o.id + "(" + o.from_day + "일차)보다 R13 이 늦게 공개됨");
            }
        }
        if (repo.Chores.Count > 0 && (r12 == null || r12.act != "patrol")) bad += Fail("잡무가 있는데 순찰 수칙 R12(잡무)가 없음");
        else if (r12 != null && r12.day > first) bad += Fail("R12 가 첫 잡무(" + first + "일차)보다 늦게 공개됨");
        Debug.Log("DATACHECK chores=" + repo.Chores.Count + " odds=" + RunRules.ChoreOddKinds.Length);
        return bad;
    }

    static void Tally(Dictionary<string, int> c, List<RunPlanner.DaySchedule> sched)
    {
        foreach (var ds in sched)
        {
            foreach (var e in ds.customers)
            {
                Inc(c, "customers");
                if (RunRules.IsMonster(e)) Inc(c, "monsters");
                if (RunRules.IsDisguise(e)) Inc(c, "disguises");
                if (RunRules.HidesFromCctv(e)) Inc(c, "cctv_hidden");
                if (RunRules.IsTrap(e)) Inc(c, "traps");
                if (e.minor) Inc(c, "minors");
                if (RunRules.IsRealRegular(e)) Inc(c, e.npc);
            }
            foreach (var e in ds.phones) if (e.suspicious) Inc(c, "suspicious_calls");
        }
    }

    static void Inc(Dictionary<string, int> c, string k) { int v; c.TryGetValue(k, out v); c[k] = v + 1; }

    // 목표 엔딩을 노리는 단순한 전략으로 회차를 끝까지 둔다. 위험도 10 에 닿으면 over.
    static GameState Play(List<RunPlanner.DaySchedule> sched, string target, out bool over)
    {
        var s = new GameState();
        int risk = 0, minorsSold = 0, monstersSold = 0, humansRefused = 0, callsAnswered = 0;
        bool regularMissed = false, parkMissed = false;
        over = false;

        foreach (var ds in sched)
        {
            s.day = ds.day;
            foreach (var e in ds.ordered)
            {
                string choice = Correct(e);
                bool customer = RunRules.IsCustomer(e);
                bool plainHuman = customer && e.truth == "human" && !e.minor && !RunRules.IsRegular(e.npc);

                switch (target)
                {
                    case "suspension": if (e.minor && RunRules.HasRestricted(e) && minorsSold < RunRules.SuspensionSales) { choice = "sell"; minorsSold++; } break;
                    case "takeover": if (RunRules.IsMonster(e) && monstersSold < RunRules.TakeoverServed) { choice = "sell"; monstersSold++; } break;
                    case "fired": if (plainHuman && humansRefused < RunRules.FiredMisjudged) { choice = "refuse"; humansRefused++; } break;
                    case "receiver": if (e.suspicious && callsAnswered < RunRules.ReceiverCalls) { choice = "answer"; callsAnswered++; } break;
                    case "regulars": if (plainHuman && !regularMissed) { choice = "refuse"; regularMissed = true; } break;
                    case "happy": if (RunRules.IsRealRegular(e) && e.npc == "park" && !parkMissed) { choice = "refuse"; parkMissed = true; } break;
                    case "ordinary": // 괴물 하나를 들이고 단골 하나를 놓친다 → 7·8번 조건도 못 채운다
                        if (RunRules.IsMonster(e) && !RunRules.IsDisguise(e) && monstersSold < 1) { choice = "sell"; monstersSold++; }
                        else if (RunRules.IsRealRegular(e) && e.npc == "park" && !parkMissed) { choice = "refuse"; parkMissed = true; }
                        break;
                    case "sell_all": if (customer) choice = "sell"; break;
                }

                var o = e.outcomes != null ? e.outcomes.Get(choice) : null;
                if (o == null) continue;
                risk = Mathf.Clamp(risk + RunRules.ChoiceRisk(e, choice, o), 0, 10);
                RunTracker.Apply(s, e, choice, o);
                if (risk >= 10) { over = true; return s; }
            }
        }
        return s;
    }

    static string Correct(EventData e)
    {
        if (e.choices == null || e.outcomes == null) return null;
        foreach (var c in e.choices)
        {
            var o = e.outcomes.Get(c);
            if (o != null && o.correct) return c;
        }
        foreach (var c in e.choices) if (c == "ignore") return c;
        return e.choices[0];
    }

    static bool SameMarks(string[] a, string[] b)
    {
        var x = new List<string>(a ?? new string[0]);
        var y = new List<string>(b ?? new string[0]);
        x.Sort(System.StringComparer.Ordinal);
        y.Sort(System.StringComparer.Ordinal);
        return string.Join(",", x.ToArray()) == string.Join(",", y.ToArray());
    }

    // 수칙 줄마다 나오는 날 (RuleData.pointDays·cueDays, PLAN_RELEASE 3-3): 줄이 가리키는 일이 처음 생길 수 있는 날에는 그 줄이 노트에 있어야 한다.
    // 날마다 노트에 새로 보이는 글자 수(띄어쓰기·태그 빼고, 새 수칙은 제목과 문장, 전부터 있던 수칙의 새 줄은 짧은 항목)도 남긴다
    static int CheckRuleLines(DataRepository repo)
    {
        int bad = 0;
        var byId = new Dictionary<string, RuleData>();
        foreach (var rule in repo.Rules)
        {
            byId[rule.id] = rule;
            if (rule.hidden) continue;
            for (int c = 0; c < 2; c++)
            {
                var src = c == 1 ? rule.cues : rule.points; var days = c == 1 ? rule.cueDays : rule.pointDays;
                string name = rule.id + (c == 1 ? " cueDays" : " pointDays");
                if (days == null || days.Length == 0) continue;
                if (src == null || days.Length != src.Length) { bad += Fail(name + ": 줄 수(" + (src == null ? 0 : src.Length) + ")와 날 수(" + days.Length + ")가 다름"); continue; }
                bool first = false;
                foreach (int d in days)
                {
                    if (d != 0 && (d < rule.day || d > 7)) bad += Fail(name + ": 날 " + d + " 이 수칙의 날(" + rule.day + ")~7 밖");
                    if (d == 0 || d == rule.day) first = true;
                }
                if (!first) bad += Fail(name + ": 수칙이 열리는 " + rule.day + "일차에 보이는 줄이 하나도 없음");
            }
            if ((rule.pointDays != null && rule.pointDays.Length > 0) != (rule.cueDays != null && rule.cueDays.Length > 0) && rule.cues != null && rule.cues.Length > 0)
                bad += Fail(rule.id + ": pointDays 와 cueDays 는 같이 있어야 함 (간단히 보기와 자세히 보기가 같은 날 같은 것을 보여야 한다)");
        }

        // 가리키는 일 → (수칙, 그 줄에 든 낱말). 그 일이 처음 생기는 날: 이상현상의 day, 잡무 변형의 from_day, RunRules 의 날
        var need = new List<KeyValuePair<string, int>>();   // "R10|낱말|무엇" → 날
        System.Action<string, string, string, int> add = (rule, word, what, day) => need.Add(new KeyValuePair<string, int>(rule + "|" + word + "|" + what, day));
        var word = new Dictionary<string, string>
        {
            { "light_off", "R10|형광등" }, { "fridge_open", "R10|냉장고" }, { "counter_object", "R10|계산대" }, { "standing_figure", "R10|사람" },
            { "products_reversed", "R10|상품" }, { "wet_footprints", "R10|바닥" }, { "phone_off_hook", "R10|수화기" }, { "clock_backward", "R10|벽시계" },
            { "cctv_figure", "R10|CCTV" }, { "handprints", "R10|유리" }, { "empty_shelf", "R10|빈 칸" }, { "ceiling_stain", "R10|천장" },
            { "storage_door_open", "R10|창고 문" }, { "unseen_steps", "R10|바닥" },
            { "out_figure", "R11|사람" }, { "out_payphone_ring", "R11|공중전화" }, { "out_red_streetlight", "R11|가로등" }, { "out_manhole_open", "R11|맨홀" },
            { "out_road_footprints", "R11|발자국" }, { "out_shutter_open", "R11|셔터" }, { "out_lying_figure", "R11|쓰레기 더미" }, { "out_window_face", "R11|창문" },
            { "out_eyes", "R11|빛나는 것" }, { "out_vend_cans", "R11|자판기" },
            { "mop_prints", "R12|젖은 발자국" }, { "waste_back", "R12|다시 진열" }, { "recycle_shoes", "R12|신발" }, { "freezer_hands", "R12|손자국" },
            { "parcel_moved", "R12|상자" }, { "storage_figure", "R13|구석" }, { "walkin_watcher", "R13|칸 너머" },
            { "waste/date", "R12|어젯밤" }, { "walkin/chime", "R13|차임" },
        };
        foreach (var a in repo.Anomalies.Values)
        {
            string w;
            if (word.TryGetValue(a.kind, out w)) add(w.Split('|')[0], w.Split('|')[1], a.id + " " + a.kind, a.day);
            else bad += Fail(a.id + ": 이상현상 '" + a.kind + "' 을 가리키는 점검표 줄이 정해져 있지 않음 (DataCheck.CheckRuleLines 의 표)");
        }
        foreach (var c in repo.Chores.Values)
            if (c.odds != null) foreach (var o in c.odds)
            {
                string w;
                if (!word.TryGetValue(!string.IsNullOrEmpty(o.kind) ? o.kind : c.id + "/" + o.id, out w)) continue;   // 점검표에 줄이 없는 변형도 있다 (등 뒤에서 닫힌 창고 문, 유리의 전단)
                add(w.Split('|')[0], w.Split('|')[1], c.id + "/" + o.id, Mathf.Max(o.from_day, c.from_day));
            }
        add("R10", "아무", "이상 없는 순찰", RunRules.EmptyFromDay);
        add("R10", "기록만", "기록만 남는 신고", RunRules.BlindReportFromDay);
        add("R10", "호출벨", "순찰 중 호출벨", RunRules.BellFromDay);
        add("R10", "발소리", "등 뒤 발소리", RunRules.StalkerFromDay);
        add("R11", "다가오는", "달려오는 사람", RunRules.RunnerFromDay);
        foreach (var n in need)
        {
            var k = n.Key.Split('|');
            RuleData rule;
            if (!byId.TryGetValue(k[0], out rule)) { bad += Fail(k[0] + ": 수칙이 없음 (" + k[2] + ")"); continue; }
            for (int c = 0; c < 2; c++)
            {
                var src = c == 1 ? rule.cues : rule.points;
                if (src == null || src.Length == 0) continue;
                int at = 99;
                for (int i = 0; i < src.Length; i++) if (src[i].Contains(k[1])) at = Mathf.Min(at, rule.LineDay(c == 1, i));
                if (at == 99) bad += Fail(k[0] + (c == 1 ? " cues" : " points") + ": '" + k[1] + "' 이 든 줄이 없음 (" + k[2] + ")");
                else if (at > n.Value) bad += Fail(k[0] + (c == 1 ? " cues" : " points") + ": '" + k[1] + "' 줄이 " + at + "일차에 나오는데 " + k[2] + " 은 " + n.Value + "일차부터 생김");
            }
        }

        string load = "";
        var tag = new System.Text.RegularExpressions.Regex("<[^>]+>|\\s");
        for (int d = 1; d <= 7; d++)
        {
            int chars = 0, lines = 0;
            foreach (var rule in repo.Rules)
            {
                if (rule.hidden || rule.day > d) continue;
                bool whole = rule.day == d, cue = !whole && rule.cues != null && rule.cues.Length > 0;
                var src = cue ? rule.cues : rule.points;
                if (whole) chars += tag.Replace(rule.title ?? "", "").Length;
                for (int i = 0; src != null && i < src.Length; i++)
                    if (rule.LineDay(cue, i) == d) { chars += tag.Replace(src[i], "").Length; lines++; }
            }
            load += (d > 1 ? " · " : "") + chars + "자/" + lines + "줄";
        }
        Debug.Log("DATACHECK note load 날마다 새로 읽는 글 " + load);
        return bad;
    }

    static int Fail(string msg)
    {
        Debug.LogError("DATACHECK FAIL " + msg);
        return 1;
    }
}
