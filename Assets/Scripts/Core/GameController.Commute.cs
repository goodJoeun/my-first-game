using System.Collections.Generic;
using UnityEngine;

// 출근길 (PLAN_NEXT 5단계, Data/story/commute.json). 1·4·7일차는 브리핑 전에 버스 정류장에서 매장 문까지 걷는다
// (무대·걷기는 StoreWorld.Commute.cs). 1일차는 문 앞에서 점장이 수칙 노트를 건넨다.
// 이야기 장치라 급여·위험도·엔딩과 상관없다. 같은 날을 다시 하기(RetryDay)로 시작할 때는 걷지 않고, Esc 로 건너뛸 수 있다.
public partial class GameController
{
    const string ManagerFace = "manager";   // 점장 전용 모델 (Resources/Characters/manager, 신분증 사진 Faces/manager)
    // 출근길에 지나가는 사람: 이번 회차에 손님으로 나오지 않는 얼굴
    static readonly string[] StrangerFaces = { "f_28", "f_35", "f_37", "f_32", "f_26" };

    CommuteDay commuteToday;
    int commuteLine, commuteSeenDay;
    float commuteLineAt, commuteArriveAt = -1f, commuteStartAt, commuteWalkFrom;
    bool commuteGave;

    // StartDay 끝에서 부른다. 오늘이 출근길 날이면 Phase.Commute 로 시작한다.
    void TryStartCommute()
    {
        commuteToday = null;
        if (world == null || repo.Commute == null || repo.Commute.days == null || commuteSeenDay == state.day) return;
        foreach (var c in repo.Commute.days) if (c != null && c.day == state.day) commuteToday = c;
        if (commuteToday == null) return;
        commuteSeenDay = state.day;
        commuteLine = 0;
        commuteGave = false;
        commuteArriveAt = -1f;
        commuteStartAt = commuteLineAt = commuteWalkFrom = GameTime.Now;
        world.BeginCommute(commuteToday, ManagerLook(), StrangerLook(), SeniorLook());
        phase = Phase.Commute;
    }

    static EventData ManagerLook()
    {
        return new EventData { id = "commute_manager", truth = "human", appearance = new Appearance { face = ManagerFace, sex = "m", age = 52, steps = "shoes" } };
    }

    EventData StrangerLook()
    {
        var seen = new HashSet<string>();
        if (state.plan != null)
            foreach (var p in state.plan)
                if (p.customers != null)
                    foreach (var id in p.customers)
                    {
                        var c = repo.Get(id);
                        if (c != null && c.appearance != null && c.appearance.face != null) seen.Add(c.appearance.face);
                    }
        foreach (var f in StrangerFaces)
            if (!seen.Contains(f)) return new EventData { id = "commute_stranger", truth = "human", appearance = new Appearance { face = f, steps = "shoes" } };
        return null;
    }

    void UpdateCommute()
    {
        if (world == null || commuteToday == null) { EndCommute(); return; }
        if (world.Commute == StoreWorld.CommuteStage.Off) { EndCommute(); return; }
        if (world.NotebookTaken && !commuteGave && !world.ManagerGaveUp) { commuteGave = true; Ui.PaperSound(); }
        if (world.Commute == StoreWorld.CommuteStage.Arrived)
        {
            if (commuteArriveAt < 0f) { commuteArriveAt = GameTime.Now; commuteLineAt = commuteArriveAt + 0.6f; }
            if (string.IsNullOrEmpty(commuteToday.arrive) && GameTime.Now - commuteArriveAt > 0.9f) EndCommute();
        }
    }

    // 점장이 지금 하는 말 (없으면 null)
    string CommuteLineNow()
    {
        if (commuteToday == null || world == null || world.Commute != StoreWorld.CommuteStage.Meet) return null;
        var lines = commuteToday.lines;
        if (lines != null && commuteLine == 0 && lines.Length > 0 && world.ManagerCame)
            return Lang.T("(길을 건너와 앞에 선다) 신입 알바님이죠? 점장이에요. 여기서 헤매고 있었네요.");   // 오지 않아서 점장이 왔다 (StoreWorld.CommuteWander.cs)
        return lines != null && commuteLine < lines.Length ? lines[commuteLine] : null;
    }

    // Enter: 점장의 다음 말 / 문 앞의 한 줄을 넘기고 들어간다
    void CommuteEnter()
    {
        if (world == null || commuteToday == null) return;
        float now = GameTime.Now;
        var line = CommuteLineNow();
        if (line != null)
        {
            if (!Ui.TypedDone(line, now - commuteLineAt)) { commuteLineAt = -999f; return; }
            Ui.Click();
            commuteLine++;
            commuteLineAt = now;
            world.CommuteMeetLine = commuteLine;   // 첫 말에서 든 손을 내린다
            if (commuteLine == commuteToday.give) world.CommuteGiveNotebook();
            if (commuteToday.lines == null || commuteLine >= commuteToday.lines.Length) world.CommuteMeetDone();
            return;
        }
        if (world.Commute == StoreWorld.CommuteStage.Arrived && !string.IsNullOrEmpty(commuteToday.arrive))
        {
            if (now < commuteLineAt) return;
            if (!Ui.TypedDone(commuteToday.arrive, now - commuteLineAt)) { commuteLineAt = -999f; return; }
            Ui.Click();
            EndCommute();
        }
    }

    void EndCommute()
    {
        // 점장을 만나지 않고 들어왔다 (건너뛰기·끝내 달아남): 노트는 계산대에 있다
        if (phase == Phase.Commute && commuteToday != null && commuteToday.manager && !commuteGave && world != null)
            dayNote += Lang.T("\n점장이 계산대에 노트를 두고 갔다. ‘적힌 대로만 하면 돼요.’");
        if (world != null) world.EndCommute();
        commuteToday = null;
        if (phase != Phase.Commute) return;
        phase = Phase.Briefing;
        SeniorStart();   // 1일차: 유리문 너머 계산대에 있던 하은이 건너편으로 나와 인수인계를 한다 (GameController.Senior.cs)
    }
}
