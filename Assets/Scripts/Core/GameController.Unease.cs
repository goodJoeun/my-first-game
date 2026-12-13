using System.Collections.Generic;
using UnityEngine;

// 불쾌한 일상 (UneaseRules, 3D 쪽 World/StoreWorld.Unease.cs · StoreWorld.UneasePatrol.cs). 12-13
// 무엇이 어느 날 나오는지는 회차 씨앗과 배치로 하루를 시작할 때 정한다 (저장 파일은 그대로). 여기서는 언제 할지만.
//  계산대: 계산대 연출(GameController.CounterPiece.cs)과 같은 차례로 줄을 선다. 하루에 둘이면 손님 CounterGap 만큼 떨어뜨리고, 그날 계산대 놀람은 쉰다.
//  순찰: 잡무·연출 사이 조용할 때. 하나가 나오면 그만큼 놀람 하나를 뺀다 (전체 양은 그대로, 12-06 평가: 늦은 날은 이미 많다).
// 신고할 것도 위험도도 없다. 호출벨 장난도 진짜 호출벨과 달리 늦어도 아무 일이 없고, 보러 나간 동안은 순찰 시간이 가지 않는다.
public partial class GameController
{
    UneaseRules.Day uneaseToday = new UneaseRules.Day();
    readonly List<string> uneaseLeft = new List<string>();   // 이번 순찰에 아직 안 한 것 ("kind:level")
    readonly HashSet<string> uneaseFaces = new HashSet<string>();   // 이미 왔던 모르는 손님 (회차 동안 다른 얼굴로)
    string uneaseForce;          // 봇·검사용: 순찰 중 이것을 곧바로 ("kind:level", 리플렉션으로 넣는다)
    float uneaseTryAt, uneaseCueAt;
    int uneaseCues;

    // 계산대에 줄 선 연출: 지금 것(counterPiece) 다음에 할 것
    string uneaseCounter = "";
    int uneaseCounterAfter = 99;

    // StartDay 에서 (CounterPieceStartDay 다음)
    void UneaseStartDay()
    {
        var days = UneaseRules.Plan(state.rackSeed, state.plan, PatrolKinds);
        uneaseToday = state.day > 0 && state.day < days.Length ? days[state.day] : new UneaseRules.Day();
        if (state.day <= 1) uneaseFaces.Clear();
        uneaseLeft.Clear();
        uneaseCounter = uneaseToday.counter;
        uneaseCounterAfter = uneaseCounter == "" ? 99 : UneaseCounterSlot();
        if (uneaseCounterAfter >= 99) uneaseCounter = "";
        if (uneaseCounter != "") counterScareToday = false;   // 계산대는 하루 둘까지
        if (world != null) world.UneaseVisitor = PickUneaseVisitor();
        Debug.Log("[unease] D" + state.day + " counter=" + uneaseCounter + " after " + uneaseCounterAfter + " (other after " + counterPieceAfter + ") inside="
                  + string.Join(",", uneaseToday.inside.ToArray()) + " outside=" + uneaseToday.outside);
    }

    // 손님을 보낸 칸 가운데 하나: 다른 계산대 연출과 가장 멀리, 첫 손님은 빼고
    int UneaseCounterSlot()
    {
        if (day == null || day.slots == null) return 99;
        int best = 99, bestScore = -1;
        for (int i = 1; i < day.slots.Length; i++)
        {
            if (PatrolSlot(i) || day.slots[i].pool == "phone") continue;
            int gap = counterPiece == "" ? 4 : Mathf.Abs(i - counterPieceAfter);
            if (gap < UneaseRules.CounterGap) continue;
            int score = Mathf.Min(gap, 4) * 10 + (i == day.slots.Length - 1 ? 0 : 6) + Random.Range(0, 8);
            if (score > bestScore) { bestScore = score; best = i; }
        }
        return best;
    }

    // CounterPieceBegin 맨 앞에서: 이 칸에 할 차례인 것을 싣는다. 기본 연출과 불쾌한 일상이 서로 자리를 바꾼다
    void UneaseCounterTurn()
    {
        if (uneaseCounter == "" || counterPieceStage == 1 || counterPieceStage == 2) return;
        bool mainDone = counterPiece == "" || counterPieceStage == 3;
        bool due = slotIndex >= uneaseCounterAfter, mainDue = !mainDone && slotIndex >= counterPieceAfter;
        if (!due || mainDue) return;
        string was = mainDone ? "" : counterPiece + ":" + counterPieceLevel;
        int wasAfter = counterPieceAfter;
        counterPiece = "";
        ParseCounterPiece(uneaseCounter);
        counterPieceAfter = uneaseCounterAfter;
        counterPieceStage = 0;
        uneaseCounter = was;   // 아직 안 한 기본 연출은 뒤로 (차례가 지나면 같은 길로 돌아온다)
        uneaseCounterAfter = was == "" ? 99 : Mathf.Max(wasAfter, slotIndex + UneaseRules.CounterGap);
    }

    // 계산대 연출을 시작하기 직전에: 모르는 손님과 집계표의 수
    void UneaseCounterPrepare()
    {
        if (world == null) return;
        if (world.UneaseVisitor == null) world.UneaseVisitor = PickUneaseVisitor();
        world.UneaseCameIn = reactionCount + (uneaseFaces.Count > 0 && state.day > 1 ? 1 : 0);
        world.UneaseWentOut = world.UneaseCameIn - 1;
    }

    // 이 회차에 손님으로 오지 않는 얼굴 (모습만 쓴다: 이름·물건·이상한 점은 없다)
    EventData PickUneaseVisitor()
    {
        var used = new HashSet<string> { "f_02", "f_05", "f_09", "f_42", "manager", "haeun", "police", "clerk" };   // 단골 셋·기사·아는 사람
        if (state.plan != null)
            foreach (var p in state.plan)
                foreach (var id in p.customers)
                {
                    EventData c;
                    if (repo.Events.TryGetValue(id, out c) && c.appearance != null && c.appearance.face != null) used.Add(c.appearance.face);
                }
        var pool = new List<EventData>();
        foreach (var e in repo.Events.Values)
        {
            var a = e.appearance;
            if (a == null || string.IsNullOrEmpty(a.face) || a.age < 24 || a.age > 68 || used.Contains(a.face) || !string.IsNullOrEmpty(a.dress)) continue;
            if (pool.Exists(x => x.appearance.face == a.face)) continue;
            pool.Add(e);
        }
        if (pool.Count == 0) return null;
        pool.Sort((a, b) => string.CompareOrdinal(a.appearance.face, b.appearance.face));
        var fresh = pool.FindAll(x => !uneaseFaces.Contains(x.appearance.face));
        if (fresh.Count > 0) pool = fresh;
        var src = pool[Random.Range(0, pool.Count)].appearance;
        uneaseFaces.Add(src.face);
        return new EventData
        {
            id = "unease_" + src.face,
            type = "unease",
            truth = "none",
            appearance = new Appearance { face = src.face, sex = src.sex, age = src.age, steps = src.steps == "heels" ? "plain" : src.steps, glasses = src.glasses }
        };
    }

    // ------------------------------------------------------------ 순찰

    // BeginPatrol 에서 (SetPieceBeginPatrol 다음)
    void UneaseBeginPatrol()
    {
        uneaseLeft.Clear();
        uneaseTryAt = UneaseRules.PatrolFirstSec;
        uneaseCueAt = 40f;
        uneaseCues = 0;
        prankStage = 0;
        prankBack = 0f;
        prankSince = Time.time;
        if (world != null) world.TakeUneaseNote();
        if (!patrolOutside)
        {
            foreach (var s in uneaseToday.inside) uneaseLeft.Add(s);
            if (uneaseToday.Inside("bell_prank") != null) bellAt = 0f;   // 장난 벨과 진짜 호출벨은 같은 순찰에 울리지 않는다
        }
        else if (uneaseToday.outside != "" && !UneaseRules.Clash(UneaseRules.Kind(uneaseToday.outside), setPiece, patrolActive.Keys)) uneaseLeft.Add(uneaseToday.outside);
        if (uneaseLeft.Count > 0) Debug.Log("[unease] D" + state.day + (patrolOutside ? " outside " : " store ") + string.Join(",", uneaseLeft.ToArray()));
        // 파라솔 의자는 순찰 내내 지켜본다 (안 보는 사이마다 돌아앉는다)
        for (int i = uneaseLeft.Count - 1; i >= 0; i--)
            if (UneaseRules.Kind(uneaseLeft[i]) == "out_chair_turn" && world != null && world.UneasePatrol("out_chair_turn", UneaseRules.Level(uneaseLeft[i]))) uneaseLeft.RemoveAt(i);
    }

    // Update 의 순찰 단계에서 (UpdateSetPiece 다음)
    void UpdateUnease()
    {
        if (phase != Phase.Patrol || world == null || Caught) return;
        var note = world.TakeUneaseNote();
        if (note != null) PatrolNote(note);
        bool forced = false;
        if (!string.IsNullOrEmpty(uneaseForce))
        {
            uneaseLeft.RemoveAll(s => UneaseRules.Kind(s) == UneaseRules.Kind(uneaseForce));
            uneaseLeft.Insert(0, uneaseForce);
            uneaseForce = null;
            uneaseTryAt = 0f;
            forced = true;
        }
        UpdatePrank();
        if (uneaseLeft.Count == 0 || (patrolElapsed < uneaseTryAt && !forced)) return;
        uneaseTryAt = patrolElapsed + 0.4f;
        if (prankStage == 1 || prankStage == 3 || prankStage == 5 || (setPiece != "" && setPieceStage == 1)) return;
        for (int i = 0; i < uneaseLeft.Count; i++)
        {
            string kind = UneaseRules.Kind(uneaseLeft[i]);
            if (kind == "bell_prank") continue;   // UpdatePrank 이 따로
            if (kind == "walkin_turn" ? !WalkInTurnTime() : !SetPieceCalm || ChoreBusy || patrolElapsed < scareQuietUntil - 8f) continue;
            if (!world.UneasePatrol(kind, UneaseRules.Level(uneaseLeft[i])))
            {
                // 바깥에서 매장을 안 보고 있으면 안에서 냉장고 문 소리가 한 번 (두 번까지)
                if (kind == "out_cooler_wave" && patrolElapsed > uneaseCueAt && uneaseCues < 2 && world.UneaseCoolerCue()) { uneaseCues++; uneaseCueAt = patrolElapsed + 28f; }
                continue;
            }
            Debug.Log("[unease] D" + state.day + " " + uneaseLeft[i] + " t=" + patrolElapsed.ToString("F0") + " " + world.LastScareNote);
            uneaseLeft.RemoveAt(i);
            UneaseDid();
            return;
        }
    }

    // 창고·워크인에 들어와 있고 거기서 할 것이 남았거나 장난 벨이 이어지는 중: 공포 연출은 그 뒤에 시작한다.
    // (12-13 봇: 7일차의 '계산대 안의 나'가 창고 일 중에 먼저 시작해 장난 벨이 한 번도 안 울렸다)
    bool UneaseHoldsSetPiece
    {
        get
        {
            if (prankStage >= 1 && prankStage <= 5) return true;
            if (world.InStorage) return uneaseLeft.Exists(s => UneaseRules.Kind(s) == "bell_prank");
            return world.InWalkIn && uneaseLeft.Exists(s => UneaseRules.Kind(s) == "walkin_turn");
        }
    }

    // 하나 나왔다: 한동안 조용히, 그리고 놀람 하나를 뺀다
    void UneaseDid()
    {
        scareLastAt = patrolElapsed;
        scareQuietUntil = Mathf.Max(scareQuietUntil, patrolElapsed + UneaseRules.QuietSec);
        if (scareTimes.Count > 0) scareTimes.RemoveAt(0);
    }

    // 워크인에서 칸을 채우는 일이 끝나 갈 때 (선반을 보고 있다: 돌아서면 바로 앞이다). 첫 일은 빼고, 온도 적기는 그것이 마지막일 때만
    // (온도계는 문 옆이라 나가는 길을 내가 막는다: 그때는 걸어 나가지 않고 불이 깜빡이며 없어진다)
    bool WalkInTurnTime()
    {
        if (ScareBlocked || choreRun == null || choreRun.data.id != "walkin" || ChoreProgress < 0.45f) return false;
        int did = 0;
        foreach (var d in choreRun.done) if (d) did++;
        return did >= choreRun.steps.Length - 1 || (did >= 1 && choreRun.steps[choreStep].id != "temp");
    }

    // ------------------------------------------------------------ 호출벨 장난 (bell_prank)
    // 창고에서 일하는 동안: 한 번 → 나가 보면 아무도 없다 → 돌아오면 두 번 → 또 없다 → 돌아오면 미친 듯이, 내가 보는 순간 뚝.
    // 나가지 않고 버텨도 때가 되면 이어진다. 마지막도 나가지 않으면 혼자 한참 울리다 그친다.

    int prankStage;        // 0 아직, 1 한 번 울렸다(나가 본다), 2 돌아가는 중, 3 두 번 울렸다, 4 돌아가는 중, 5 미친 듯이, 6 끝
    float prankSince, prankBack, prankInside;
    bool PrankCalling { get { return prankStage == 1 || prankStage == 3 || prankStage == 5; } }

    void UpdatePrank()
    {
        int at = uneaseLeft.FindIndex(s => UneaseRules.Kind(s) == "bell_prank");
        if (at < 0 && prankStage == 0) return;
        if (prankStage == 6) return;
        float since = Time.time - prankSince;
        prankInside = world.InStorage ? prankInside + Time.deltaTime : 0f;
        // 나가서 보고 오는 동안 순찰 시간은 멈춘다 (PrankTimeBack 까지)
        if (prankStage >= 1 && !world.InStorage && !notesOpen && prankBack < UneaseRules.PrankTimeBack)
        {
            prankBack += Time.deltaTime;
            patrolElapsed -= Time.deltaTime;
        }
        if (PrankCalling) scareQuietUntil = Mathf.Max(scareQuietUntil, patrolElapsed + 4f);
        switch (prankStage)
        {
            case 0:
                if (!SetPieceCalm || prankInside < 3.5f || (setPiece != "" && setPieceStage == 1)) return;
                uneaseLeft.RemoveAt(at);
                UneaseDid();
                PrankRing(1, 1);
                break;
            case 1:
            case 3:
                if (world.BellSpotInSight && since > 1f)
                {
                    patrolMessage = prankStage == 1 ? Lang.T("계산대 앞엔 아무도 없다.") : Lang.T("이번에도 아무도 없다. 누가 장난치나.");
                    PrankTo(prankStage + 1);
                }
                else if (since > 24f) PrankTo(prankStage + 1);   // 나가 보지 않았다
                break;
            case 2:
            case 4:
                // 창고로 돌아와 하던 일을 다시 하려는 참에 (안 돌아가면 계산대가 안 보이는 곳에서)
                bool back = prankInside > 2.6f || (since > 20f && !world.BellSpotInSight && !ScareBlocked);
                if (!back || (world.ScareShowing && since < 45f)) return;   // 다른 놀람이 도는 중이면 그것이 끝난 뒤에
                if (prankStage == 2) PrankRing(3, 2);
                else
                {
                    PrankTo(5);
                    world.PrankBellFrenzy(14f);
                    patrolMessage = Lang.T("호출벨이 또 울린다.");
                    Debug.Log("[unease] D" + state.day + " bell_prank frenzy t=" + patrolElapsed.ToString("F0"));
                }
                break;
            case 5:
                if (world.BellSpotInSight && since > 1.2f)
                {
                    world.StopPrankBell(0.06f);
                    PatrolNote(Lang.T("내가 보는 순간 벨이 뚝 그쳤다. 계산대 앞엔 아무도 없다."));
                    PrankTo(6);
                }
                else if (!world.PrankBellOn)
                {
                    PatrolNote(Lang.T("벨은 한참을 울리다 그쳤다. 기다리는 사람은 없었다."));
                    PrankTo(6);
                }
                break;
        }
    }

    void PrankTo(int stage)
    {
        prankStage = stage;
        prankSince = Time.time;
        prankInside = 0f;
        scareLastAt = patrolElapsed;
    }

    void PrankRing(int stage, int times)
    {
        PrankTo(stage);
        world.CounterBell(times);
        patrolMessage = times == 1 ? Lang.T("계산대에서 호출벨이 울렸다.") : Lang.T("호출벨이 또 울렸다. 이번엔 두 번.");
        Debug.Log("[unease] D" + state.day + " bell_prank ring " + times + " t=" + patrolElapsed.ToString("F0"));
    }
}
