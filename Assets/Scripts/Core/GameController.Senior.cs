using UnityEngine;

// 전 타임 알바 하은 (PLAN_NEXT 5단계 '전 타임 알바', RunRules.SeniorEvent).
// 1~3일차(handover.json 의 senior)는 출근하면 하은이 계산대 건너편에 서서 인수인계 말을 하고 나간다.
// 말이 끝나면(Enter, Esc 는 건너뛰기) 문으로 걸어 나가고, 그때부터 평소의 출근 화면(수칙 노트·시재 점검)이 보인다.
// 4일차부터는 나오지 않고 메모만 남는다. 6일차에는 하은의 얼굴을 한 것이 손님으로 온다(D6_F1_haeun, 판별은 위장 단골과 같다).
// 모습은 6일차 이벤트의 appearance 를 그대로 쓴다: 진짜와 가짜가 똑같아 보여야 한다(RULES 7절).
// 급여·위험도·엔딩과는 상관없다 (인수인계 말은 단서가 아니다. 6일차 거짓말을 가리는 기억일 뿐이다).
public partial class GameController
{
    bool seniorTalk;
    int seniorLine;
    float seniorLineAt;

    bool SeniorTalking { get { return seniorTalk && phase == Phase.Briefing; } }

    // 하은의 모습 (사람). 6일차 가짜와 같은 얼굴·신발·나이.
    EventData SeniorLook()
    {
        var src = repo.Get(RunRules.SeniorEvent);
        var ap = src != null ? src.appearance : null;
        return new EventData
        {
            id = "Senior_haeun",
            label = "하은",
            truth = "human",
            appearance = new Appearance
            {
                face = ap != null && !string.IsNullOrEmpty(ap.face) ? ap.face : "haeun",
                steps = ap != null ? ap.steps : "plain",
                sex = "f",
                age = ap != null && ap.age > 0 ? ap.age : 23,
                marks = ap != null ? ap.marks : null,
            },
        };
    }

    // 출근 화면이 처음 보일 때 (출근길이 없는 날은 StartDay, 있는 날은 출근길이 끝날 때)
    void SeniorStart()
    {
        seniorTalk = false;
        var d = handoverToday;
        if (d == null || !d.senior || d.lines == null || d.lines.Length == 0 || world == null) return;
        seniorTalk = true;
        seniorLine = 0;
        seniorLineAt = Time.unscaledTime + 0.6f;   // 한숨 돌린 뒤 말을 건다
        world.ShowSenior(SeniorLook());
        var cam = Camera.main != null ? Camera.main.GetComponent<CounterCamera>() : null;
        if (cam != null) cam.LookAt(0f, 0f);
    }

    void SeniorEnter()
    {
        if (!SeniorTalking) return;
        var lines = handoverToday.lines;
        if (Time.unscaledTime < seniorLineAt) return;
        if (!SpeechTyped(lines[seniorLine], true, Time.unscaledTime - seniorLineAt)) { seniorLineAt = -999f; return; }   // 다 나오기 전엔 한 번에 보인다
        Ui.Click();
        if (seniorLine + 1 < lines.Length) { seniorLine++; seniorLineAt = Time.unscaledTime; return; }
        SeniorFinish();
    }

    // 말이 끝났다: 하은이 나가고 출근 화면이 보인다. 근무를 시작하면(봇 포함) 말이 남아 있어도 끝낸다.
    void SeniorFinish()
    {
        if (!seniorTalk) return;
        seniorTalk = false;
        if (world != null) world.SeniorLeaves();
    }
}
