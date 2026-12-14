using System.Collections.Generic;
using UnityEngine;

// 잡무 (PLAN_NEXT 4단계). 데이터: Data/chores/*.json, 3D: World/StoreWorld.Chores.cs, 화면: UI/GameController.ChoreScreen.cs
// 지금의 매장 순찰을 "순찰하며 일하기"로 넓힌다 (슬롯 구조는 그대로):
//  - 날마다 회차 배치가 고른 잡무 둘(DayPlan.chores)을 순찰하며 한다. 자리를 겨누고 F 로 일한다.
//  - 다 못 하고 계산대로 돌아가도 대가는 없다 (급여는 12-09 에 뺐다).
//  - 가끔 이상 변형이 있다. 신고로 찾는 것은 순찰 이상현상과 같고(놓치면 위험도), 폐기의 유통기한은 먹을지 고를 때 본다.
// 엔딩 조건은 그대로다 (위험도에 작게 더할 뿐).
public partial class GameController
{
    class ChoreRun
    {
        public ChoreData data;
        public ChoreOdd odd;      // 오늘의 이상 변형 (없으면 null)
        public ChoreStep[] steps; // 오늘 할 단계 (단계를 고르는 잡무는 그 중 몇 개, 데이터 순서)
        public bool[] done;
        public bool AllDone { get { foreach (var d in done) if (!d) return false; return true; } }
        public string Key(int i) { return data.id + "." + steps[i].id; }
        public bool Has(string step) { foreach (var s in steps) if (s.id == step) return true; return false; }
    }

    readonly List<ChoreRun> choresToday = new List<ChoreRun>();
    ChoreRun choreRun;           // 지금 하는 일
    int choreStep = -1;
    float choreFrom, choreSec;
    // 늦게 나타나는 이상 변형들 (잡무 둘이 다 이상 변형이면 둘 다 기다린다)
    class PendingOdd { public string kind; public float at; public bool unseen; }   // unseen: 그 자리를 안 보고 있을 때만 나타난다
    readonly List<PendingOdd> oddsPending = new List<PendingOdd>();
    bool eatOpen, eatOdd;        // 폐기 삼각김밥: 먹을지 고르는 중
    // 워크인 냉장고의 차임 변형: 안에 들어가면 조금 뒤 매장 쪽 차임이 울리고, 그때부터 RunRules.WalkInChimeSec 안에 계산대로 돌아가야 한다
    bool chimeToday, chimeRung, chimeLate;
    float chimeAt, chimeDeadline;
    int dayChimeRisk;
    readonly HashSet<string> oddShown = new HashSet<string>();   // 하루에 한 번만 나타난다
    // 워크인의 전단 변형 (walkin_posters, StoreWorld.MyPosters.cs): 워크인에서 일을 시작하면 조금 뒤 출입문 유리를 두드리는 소리,
    // 그 사이 출입문 양옆 유리에 내 얼굴 전단이 안쪽을 보고 빽빽하게 붙는다. 처음 눈에 들어오면 한 줄.
    float postersKnockAt = -1f;
    bool postersKnocked, postersSeenTold;
    // 창고의 문 변형 (backroom:door, StoreWorld.Storage.cs): 창고 안에서 일을 시작하면 조금 뒤 등 뒤에서 문이 닫히고 불이 나간다. 하루 한 번.
    bool slamToday, slamDone;
    float slamAt = -1f, slamNoteAt = -1f;

    bool ChoreBusy { get { return choreRun != null; } }

    // StartDay 에서
    void ChoresStartDay()
    {
        choresToday.Clear();
        choreRun = null;
        choreStep = -1;
        oddsPending.Clear();
        eatOpen = eatOdd = false;
        chimeToday = chimeRung = chimeLate = false;
        chimeAt = chimeDeadline = 0f;
        dayChimeRisk = 0;
        oddShown.Clear();
        postersKnockAt = -1f;
        postersKnocked = postersSeenTold = false;
        slamToday = slamDone = false;
        slamAt = slamNoteAt = -1f;
        var p = state.PlanFor(state.day);
        List<string> list = p != null ? p.chores : null;
        // 예전 저장 파일: 회차 시드로 같은 방식으로 고른다
        if ((list == null || list.Count == 0) && p != null && day.slots != null && HasPatrolSlot())
            list = RunPlanner.PickChores(repo.PlannerSource(), state.rackSeed, state.day, p.anomalies);
        if (list == null) return;
        foreach (var entry in list)
        {
            var parts = RunRules.ChoreHead(entry).Split(':');
            ChoreData c;
            if (!repo.Chores.TryGetValue(parts[0], out c) || c.steps == null || c.steps.Length == 0) continue;
            // 그날 할 단계 ("|mop,tray"). 없으면(예전 저장 파일·단계를 고르지 않는 잡무) 모든 단계
            var ids = RunRules.ChoreStepIds(entry);
            var steps = new List<ChoreStep>();
            foreach (var st in c.steps) if (st != null && (ids == null || System.Array.IndexOf(ids, st.id) >= 0)) steps.Add(st);
            if (steps.Count == 0) continue;
            var run = new ChoreRun { data = c, steps = steps.ToArray(), done = new bool[steps.Count] };
            if (parts.Length > 1 && c.odds != null)
                foreach (var o in c.odds) if (o.id == parts[1]) run.odd = o;
            choresToday.Add(run);
            if (run.data.id == "walkin" && run.odd != null && run.odd.id == "chime") chimeToday = true;
            if (run.data.id == "backroom" && run.odd != null && run.odd.id == "door") slamToday = true;
        }
    }

    bool HasPatrolSlot()
    {
        foreach (var s in day.slots) if (s.pool == "patrol") return true;
        var p = state.PlanFor(state.day);
        if (p != null && p.sequence != null) foreach (var t in p.sequence) if (t == RunRules.PatrolToken) return true;
        return false;
    }

    // BeginPatrol (매장) 에서
    void ChoresBeginPatrol()
    {
        if (world == null || patrolOutside) return;
        var spots = new List<KeyValuePair<string, string>>();
        foreach (var run in choresToday)
            for (int i = 0; i < run.done.Length; i++)
                if (!run.done[i]) spots.Add(new KeyValuePair<string, string>(run.Key(i), run.steps[i].verb));
        world.BeginChores(spots);
        if (choresToday.Count > 0)
            patrolMessage = Lang.T("매장을 돌며 왼쪽 위 목록의 잡무도 하자.");
    }

    // Update 의 순찰 단계에서 (F 키, 하는 중인 일, 늦게 나타나는 이상 변형)
    void UpdateChores()
    {
        if (world == null || patrolOutside) return;
        UpdateMyPosters();
        UpdateStorageSlam();   // 일하는 중에 닫힌다 (고개를 못 돌릴 때)
        if (choreRun != null)
        {
            if (Time.time - choreFrom >= choreSec) FinishChoreStep();
            return;
        }
        for (int i = oddsPending.Count - 1; i >= 0; i--)
        {
            var o = oddsPending[i];
            if (Time.time < o.at) continue;
            // 보는 앞에서 생기지 않게: 그 자리가 화면에 보이면 조금씩 미룬다 (20초가 넘으면 그냥 생긴다)
            // 창고 구석의 사람은 끝까지 안 보는 사이에만 (구석에 서 있는 동안 눈앞에 생기지 않게)
            if (o.unseen && world.OddSpotInView(o.kind) && (Time.time < o.at + 20f || o.kind == "storage_figure")) continue;
            oddsPending.RemoveAt(i);
            ShowOdd(o.kind);
        }
        UpdateWalkInChime();
        if (!notesOpen && !eatOpen && !GazeLocked && Input.GetKeyDown(KeyCode.F)) TryChore();
    }

    // 워크인 안에서 출입문 차임 (수칙 R13: 하던 일을 두고 곧장 계산대로)
    void UpdateWalkInChime()
    {
        if (!chimeToday || chimeLate) return;
        if (!chimeRung)
        {
            if (chimeAt == 0f) { if (world.InWalkIn) chimeAt = Time.time + 4f; return; }
            if (Time.time < chimeAt) return;
            chimeRung = true;
            chimeDeadline = Time.time + RunRules.WalkInChimeSec;
            world.DoorChimeFar();
            patrolMessage = Lang.T("…매장 쪽에서 출입문 차임이 울렸다.");   // 남은 초는 순찰 창 머리에 (PatrolCallTitle)
            return;
        }
        if (Time.time >= chimeDeadline - RunRules.WalkInChimeSec + 1.5f && world.NearCounterDesk)   // 계산대까지 왔으면 받은 것이다. 순찰은 이어서 한다
        {
            chimeLate = true;
            patrolMessage = Lang.T("계산대 앞엔 아무도 없다. 바닥도 말라 있다.");
            return;
        }
        if (Time.time < chimeDeadline) return;
        chimeLate = true;
        dayChimeRisk += RunRules.WalkInChimeRisk;
        AddRisk(RunRules.WalkInChimeRisk, Lang.T("워크인에서 차임을 듣고도 늦게 돌아왔다"));
        patrolMessage = Lang.T("너무 늦었다. 아까 차임은 누구였을까.");
    }

    // 창고 안에서 등 뒤로 닫히는 문 (놀람: 판정 영역·위험도 없음). 일하는 중에도 진행한다.
    void UpdateStorageSlam()
    {
        if (slamNoteAt > 0f && Time.time >= slamNoteAt)
        {
            slamNoteAt = -1f;
            PatrolNote(Lang.T("등 뒤에서 창고 문이 닫혔다. 누가 바깥에서 두 번 두드렸다."));
        }
        if (slamAt < 0f || slamDone || Time.time < slamAt) return;
        if (!world.StorageSlamReady) { if (!world.InStorage) slamAt = -1f; return; }   // 창고를 나가면 다음에 일을 시작할 때 다시
        slamDone = true;
        slamAt = -1f;
        world.StorageSlam();
        slamNoteAt = Time.time + 4.2f;
    }

    void TryChore()
    {
        string key = world.ChoreAim;
        if (key == null) return;
        if (key == StoreWorld.StorageDoorKey) { world.OpenStorageDoor(); return; }   // 창고 문 열기 (StoreWorld.Storage.cs)
        foreach (var run in choresToday)
            for (int i = 0; i < run.done.Length; i++)
            {
                if (run.done[i] || run.Key(i) != key) continue;
                // 순서가 있는 잡무 (폐기: 빼야 등록한다, 택배: 송장을 확인해야 옮긴다)
                if (run.data.ordered && i > 0 && !run.done[i - 1])
                {
                    patrolMessage = Lang.F("먼저 해야 한다: {0}.", run.steps[i - 1].label);
                    return;
                }
                choreRun = run;
                choreStep = i;
                choreFrom = Time.time;
                choreSec = Mathf.Max(0.5f, run.steps[i].sec);
                world.ChoreWork(key, choreSec);
                // 워크인 안에서 일을 시작하면 (매장 유리가 보이지 않는다) 조금 뒤 누가 출입문 유리를 두드린다
                if (run.odd != null && run.odd.kind == "walkin_posters" && !postersKnocked && world.InWalkIn)
                {
                    postersKnocked = true;
                    postersKnockAt = Time.time + Random.Range(0.7f, 1.2f);
                }
                // 창고 안에서 일을 시작하면 조금 뒤 등 뒤에서 문이 닫힌다
                if (slamToday && !slamDone && slamAt < 0f && run.data.id == "backroom" && world.InStorage)
                    slamAt = Time.time + Random.Range(1.2f, 1.8f);
                return;
            }
    }

    // 하는 중인 일의 진행 (화면용)
    float ChoreProgress { get { return choreRun == null ? 0f : Mathf.Clamp01((Time.time - choreFrom) / choreSec); } }

    void FinishChoreStep()
    {
        var run = choreRun;
        int i = choreStep;
        choreRun = null;
        choreStep = -1;
        run.done[i] = true;
        jumpChores++;
        string key = run.Key(i);
        world.ChoreDone(key);
        patrolMessage = Lang.F("했다: {0}.{1}", run.steps[i].label, (run.AllDone ? Lang.F(" ({0} 끝)", run.data.label) : ""));
        string odd = run.odd != null ? run.odd.kind : null;
        switch (key)
        {
            case "waste.register":
                if (odd == "waste_back") ShowOdd(odd);   // 등록하고 돌아보면 이미 다시 진열돼 있다
                eatOpen = true;                           // 하나는 내가 먹는다
                eatOdd = run.odd != null && run.odd.id == "date";
                break;
            case "clean.mop":
                if (odd == "mop_prints") QueueOdd(odd, 9f, false);   // 등을 돌린 사이에
                break;
            case "walkin.beer":
            case "walkin.milk":
                // 한 칸을 채우고 나면 아직 빈 다른 칸 너머에 누가 와 있다
                if (odd == "walkin_watcher" && !oddShown.Contains(odd)) QueueOdd(odd, 2.5f, false);
                break;
            // 등을 돌린 사이에 생긴다: 그 자리를 보고 있으면 눈을 뗄 때까지 미룬다 (UpdateChores)
            case "trash.recycle":
                if (odd == "recycle_shoes") QueueOdd(odd, 6f, true);
                break;
            case "restock.ice":
                if (odd == "freezer_hands") QueueOdd(odd, 5f, true);
                break;
            case "parcel.stack":
                if (odd == "parcel_moved") QueueOdd(odd, 7f, true);
                break;
            case "backroom.count":   // 재고를 세고 눈을 뗀 사이 선반 뒤 구석에
                if (odd == "storage_figure") QueueOdd(odd, 2.5f, true);
                break;
        }
    }

    void UpdateMyPosters()
    {
        if (postersKnockAt > 0f && Time.time >= postersKnockAt)
        {
            postersKnockAt = -1f;
            world.MyPostersKnock();
            PatrolNote(Lang.T("매장 앞쪽에서 누가 출입문 유리를 두드렸었다."));
            QueueOdd("walkin_posters", StoreWorld.MyPostersSlapAfter, true);   // 두드림이 그치고 종이를 붙이는 소리가 날 때 (안 보는 사이)
        }
        if (!postersSeenTold && patrolActive.ContainsKey("walkin_posters") && world.MyPostersInSight())
        {
            postersSeenTold = true;
            PatrolNote(Lang.T("출입문 유리에 실종 전단이 빽빽하다. 전부 내 얼굴이다."));
        }
    }

    void QueueOdd(string kind, float delay, bool unseen)
    {
        oddsPending.RemoveAll(o => o.kind == kind);
        oddsPending.Add(new PendingOdd { kind = kind, at = Time.time + delay, unseen = unseen });
    }

    // 잡무의 이상 변형을 켠다: 순찰 이상현상과 같이 신고로 찾고, 놓치면 위험도
    void ShowOdd(string kind)
    {
        if (string.IsNullOrEmpty(kind) || world == null || !world.Patrolling || oddShown.Contains(kind)) return;
        oddShown.Add(kind);
        foreach (var run in choresToday)
            if (run.odd != null && run.odd.kind == kind && !patrolActive.ContainsKey(kind))
            {
                patrolActive[kind] = new AnomalyData { id = "chore_" + kind, kind = kind, day = state.day, label = run.odd.label, text = run.odd.text };
                world.ActivateOdd(kind);
            }
    }

    // 폐기 삼각김밥: 먹는다 / 버린다
    void EatWaste(bool eat)
    {
        if (!eatOpen) return;
        eatOpen = false;
        if (!eat) { patrolMessage = Lang.T("폐기 삼각김밥을 바구니에 도로 넣었다."); return; }
        if (eatOdd)
        {
            AddRisk(RunRules.WasteOddRisk, Lang.T("유통기한이 10년 전인 삼각김밥을 먹었다"));
            patrolMessage = Lang.T("한 입 베어 물었다. 유통기한이 10년 전이다.");
        }
        else patrolMessage = Lang.T("폐기 삼각김밥으로 저녁을 때웠다.");
    }

    // 폐기 삼각김밥 포장지의 유통기한. 근무는 10월 마지막 주 (5·6일차가 핼러윈 무렵)
    string WasteLabel()
    {
        int d = 25 + state.day;
        return Lang.F("{0}. 10. {1}.  23:00 까지", (eatOdd ? IdCards.Year - 10 : IdCards.Year), d);
    }

    // EndPatrol 에서
    void ChoresEndPatrol()
    {
        if (patrolOutside) return;
        choreRun = null;
        oddsPending.Clear();
        if (chimeRung && !chimeLate) chimeLate = true;   // 제때 돌아왔다 (더 울리지 않는다)
        if (eatOpen) eatOpen = false;   // 고르지 않고 돌아가면 버린 것
    }
}
