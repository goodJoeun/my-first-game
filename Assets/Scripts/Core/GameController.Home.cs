using UnityEngine;

// 퇴근길·집 (PLAN_NEXT 5단계, Data/story/home.json). 정산이 끝나면 1~6일차에 짧은 장면이 하나 나온다(7일차는 엔딩).
// 왼쪽에 속말, 오른쪽에 휴대폰: 엄마 문자와 부재중 전화 (은행 알림은 급여와 함께 12-09 에 뺐다).
// 어떤 날은 걷는 동안 뒤에서 발소리가 따라오거나(follow) 문밖에서 발소리가 멈춘다(door).
// Enter 로 넘기고 Esc 로 건너뛴다. 끝나면 'N일차 근무 종료' 화면. 위험도·엔딩과는 상관없다(보여 주기만).
public partial class GameController
{
    HomeDay homeToday;
    int homeDayNo;
    float homeAt;

    // 속말 한 줄마다 HomeLineSec, 그다음 휴대폰 알림이 HomeItemSec 마다 하나씩 (부재중 → 엄마 문자 → 내 답)
    const float HomeLead = 0.5f, HomeLineSec = 2.4f, HomeItemSec = 0.9f;

    void TryStartHome(int finishedDay)
    {
        homeToday = null;
        if (repo.Home == null || repo.Home.days == null) return;
        foreach (var d in repo.Home.days)
            if (d != null && d.day == finishedDay) { homeToday = d; break; }
        if (homeToday == null) return;
        homeDayNo = finishedDay;
        homeAt = GameTime.Now;
        phase = Phase.Home;
        if (world != null) world.HomeSteps(homeToday.steps);
    }

    int HomeLines { get { return homeToday.lines != null ? homeToday.lines.Length : 0; } }

    // 휴대폰 알림 수: (부재중), 엄마 문자, (내 답)
    int HomePhoneItems
    {
        get
        {
            var d = homeToday;
            int n = (d.missed > 0 ? 1 : 0) + (d.mom != null ? d.mom.Length : 0);
            if (!string.IsNullOrEmpty(d.reply)) n++;
            return n;
        }
    }

    float HomeSince { get { return GameTime.Now - homeAt; } }
    float HomeLineAt(int i) { return HomeLead + i * HomeLineSec; }
    float HomeItemAt(int j) { return HomeLead + HomeLines * HomeLineSec + j * HomeItemSec; }
    float HomeTotal { get { return HomeItemAt(HomePhoneItems - 1) + 0.6f; } }

    void HomeEnter()
    {
        if (phase != Phase.Home) return;
        if (HomeSince < HomeTotal) { homeAt = GameTime.Now - HomeTotal - 30f; return; }   // 아직 뜨는 중이면 한 번에
        Ui.Click();
        EndHome();
    }

    void EndHome()
    {
        if (phase != Phase.Home) return;
        homeToday = null;
        if (world != null) world.HomeSteps(null);
        phase = Phase.DayEnd;
    }
}
