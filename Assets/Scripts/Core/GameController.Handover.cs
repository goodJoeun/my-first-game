using UnityEngine;

// 교대·인수인계 (Data/chores/handover.json). 출근(브리핑) 화면 오른쪽에 전 타임 알바의 말과 손글씨 인수인계 메모가 놓인다.
// 1~3일차는 전 타임 알바(하은)가 직접 건네고(GameController.Senior.cs), 4일차부터는 메모만 있다. 메모 글씨가 바뀐다(hand).
// 12-11 (사용자: "알바 시작할 때 돈 세는 거 그냥 없애줘. 수칙만 확인하면 될 것 같아"): 예전엔 금고 지폐를 권종마다 세어
// 메모와 맞추고 서명해야 근무를 시작할 수 있었다(수칙 R15, 옛날 돈을 안 빼면 위험도 +1). 세기·서명·R15·위험도를 모두 뺐고,
// 읽기만 하는 메모로 남겼다. 근무 시작은 수칙 노트만 읽으면 된다.
public partial class GameController
{
    HandoverDay handoverToday;

    // StartDay 에서
    void HandoverStartDay()
    {
        handoverToday = null;
        if (repo.Handover == null || repo.Handover.days == null) return;
        foreach (var d in repo.Handover.days)
            if (d != null && d.day == state.day) { handoverToday = d; break; }
    }
}
