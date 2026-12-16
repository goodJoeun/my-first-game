using System.Collections.Generic;
using UnityEngine;

// 사람을 잘못 내보낸 대가가 그 밤 안에 온다 (12-16 평가).
// 급여를 뺀 뒤로 사람을 돌려보내거나 사람에게 벨을 눌러도 그 밤에는 아무 일이 없었다(7일차 엔딩에서만 셌다).
// 그래서 "애매하면 거절·벨"이 가장 안전했다. 이제는
//  - 위험도가 오른다 (RunRules.HumanRefuseRisk / HumanAlarmRisk, RunRules.ChoiceRisk),
//  - 다음 손님을 보는 동안 휴대폰에 본사 고객센터의 민원 알림이 온다 (그 손님이 사람이었다는 것이 거기서 드러난다).
// 점장 메신저(문자 데이터)와는 따로 간다: 점장이 답이 없는 4일차~에도 민원은 온다.
// 알림 제목에 회차 누적 건수를 붙이고, 해고 바로 앞(RunRules.FiredMisjudged − 1)에는 본사 경고가 한 번 더 온다:
// 해고 엔딩이 7일차 끝에 갑자기 나오지 않게 (12-16 재평가).
public partial class GameController
{
    const float ComplaintMinSec = 9f, ComplaintMaxSec = 16f;   // 내보낸 뒤 알림까지 (반응을 다 읽고 다음 손님이 오는 무렵)

    struct Complaint { public float at; public string title, text; }
    readonly List<Complaint> complaints = new List<Complaint>();
    int complaintsToday;

    static readonly string[] RefuseComplaints =
    {
        Lang.K("{0} 방문 고객: 계산대에서 이유 없이 판매를 거절당했어요."),
        Lang.K("{0} 방문 고객: 직원이 물건을 안 찍어 주고 나가라고 했어요."),
        Lang.K("{0} 방문 고객: 아무 잘못도 안 했는데 쫓겨났습니다."),
    };
    static readonly string[] AlarmComplaints =
    {
        Lang.K("{0} 방문 고객: 직원이 저를 보고 비상벨을 눌렀어요. 너무 무서웠어요."),
        Lang.K("{0} 방문 고객: 계산하다 갑자기 벨이 울려서 뛰쳐나왔습니다."),
    };
    static readonly string[] NeglectComplaints =
    {
        Lang.K("{0} 방문 고객: 한참 기다렸는데 직원이 쳐다보기만 했어요."),
    };

    void ComplaintStartDay() { complaints.Clear(); complaintsToday = 0; }

    // Choose 에서 (위험도를 더한 뒤)
    void ComplaintOnChoice(string choice, Outcome o)
    {
        if (!RunRules.MisjudgedHuman(current, choice, o)) return;
        var pool = neglecting ? NeglectComplaints : choice == "alarm" ? AlarmComplaints : RefuseComplaints;
        int h = (state.rackSeed ^ (state.day * 131) ^ complaintsToday * 7919) & 0x7fffffff;
        complaintsToday++;
        int total = state.misjudged_human_count + 1;   // RunTracker.Apply 가 이 뒤에 센다
        float at = Time.time + Random.Range(ComplaintMinSec, ComplaintMaxSec);
        complaints.Add(new Complaint
        {
            at = at,
            title = Lang.F("고객센터 민원 · 누적 {0}건", total),
            text = Lang.F(pool[h % pool.Length], currentTime),
        });
        if (total == RunRules.FiredMisjudged - 1)
            complaints.Add(new Complaint
            {
                at = at + 1f,
                title = Lang.T("본사 운영팀"),
                text = Lang.T("야간 근무자 앞 민원이 계속 쌓이고 있습니다. 한 건 더 접수되면 계약을 다시 검토합니다."),
            });
    }

    // Update 에서 (UpdateMessenger 뒤): 때가 된 민원을 알림으로. 다른 알림이 떠 있으면 끝날 때까지 기다린다.
    void UpdateComplaints()
    {
        if (complaints.Count == 0 || !PhoneHud) return;
        if (GameTime.Now - toastAt < ToastSec + 0.8f) return;
        var c = complaints[0];
        if (Time.time < c.at) return;
        complaints.RemoveAt(0);
        Toast(c.title, c.text, true);
        toastAlert = true;
        Debug.Log("[complaint] D" + state.day + " " + c.text);
    }

    // 정산 CCTV 리플레이의 한 줄 뒤에 붙는 말
    string ComplaintNote(Record r)
    {
        if (!RunRules.MisjudgedHuman(r.ev, r.choice, r.outcome)) return "";
        return Lang.F("  (사람이었다 · 민원 접수 · 위험도 +{0})", r.choice == "alarm" ? RunRules.HumanAlarmRisk : RunRules.HumanRefuseRisk);
    }
}
