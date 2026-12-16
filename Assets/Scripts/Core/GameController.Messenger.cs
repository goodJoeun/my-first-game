using System.Collections.Generic;
using UnityEngine;

// 점장 메신저 (PLAN_NEXT 4단계 잡무). 데이터: Data/chores/messenger.json, 화면: UI/GameController.PhoneScreen.cs
//  - 1~3일차: 점장이 CCTV를 보며 문자를 보낸다 (답하지 않아도 대가는 없다. 급여는 12-09 에 뺐다).
//    손님이 계산대 앞에 서 있는데 휴대폰을 오래 보면 "폰 보지 마요".
//  - 4일차: 점장이 답이 없다. 내가 보낸 문자에 "1" 이 남는다.
//  - 5일차~: 점장 번호로 이상한 문자가 온다. 문을 열어 두라거나 수칙과 다른 일을 시키는 문자를 따르면 위험도 + (수칙 R03).
// 손님 판단(계산·거절·벨)에는 끼어들지 않는다. 엔딩 조건은 그대로다 (위험도에 작게 더할 뿐).
// 12-13 (사용자: "점장에 문자 답장을 안하고 나중에 몰아서한다. 이때는 점장의 답장도 몰아서 오는 등, 어색한 진행이 된다"):
//  - 묻는 말은 한 번에 하나, 그리고 때가 있다: 휴대폰을 볼 수 있는 시간으로 ReplyLifeSec 이 지나거나 손님을 MessengerMsg.life 명 더 보내면
//    답할 칸이 없어진다 (지나간 얘기에 뒤늦게 답하지 않는다). 새로 묻는 말이 오면 앞의 것도 그때 지나간다.
//  - 답을 못 받으면 점장이 하루 한 번 다시 묻는다 (at: late). 순찰 보고를 안 보냈으면 late 대신 late_report.
//  - 내 답에 올 답장이 남아 있으면 새 문자는 그 뒤로 미룬다. 문자 사이는 MsgGapSec 넘게 띄운다.
public partial class GameController
{
    const float ScoldLookSec = 4f;            // 손님 앞에서 이만큼 휴대폰을 보고 있으면
    const float ToastSec = 5f;                // 알림이 떠 있는 시간
    const float ReadSec = 1.6f, AnswerSec = 3.2f;
    const float ReplyLifeSec = 120f, ReplyMinSec = 20f;   // 답할 수 있는 시간 (휴대폰을 꺼낼 수 있는 동안만 센다) / 손님을 많이 보내도 이만큼은 남는다
    const float MsgGapSec = 5f, MsgHoldSec = 25f;         // 문자 사이 / 아직 답할 시간이 남은 물음을 새 물음이 밀어내지 않고 기다려 주는 시간

    class ChatLine
    {
        public bool mine;
        public string text, time;
        public bool unread;       // 내 문자를 점장이 아직 안 읽음 ("1")
        public float readAt;      // 이때 읽는다 (0 이면 끝내 안 읽는다)
    }

    struct Due
    {
        public float at;
        public MessengerMsg msg;  // 데이터의 문자, 또는
        public string text;       // 내 답에 오는 답장
        public int beat;          // 예약할 때의 msgBeat
    }

    float msgAge;        // 지금 물음이 답을 기다린 시간
    int msgBeat, msgPendBeat;   // 오늘 보낸 손님·마친 순찰 수 / 지금 물음이 왔을 때의 그 수
    float msgLastAt = -99f;     // 마지막 문자가 온 때

    MessengerDay msgDay;
    readonly List<ChatLine> chat = new List<ChatLine>();
    readonly List<Due> msgDue = new List<Due>();
    readonly HashSet<string> msgFired = new HashSet<string>();
    readonly List<MessengerMsg> msgPending = new List<MessengerMsg>();   // 답(또는 보낼 말)을 기다리는 문자, 먼저 온 순
    bool phoneOpen, scolded;
    float phoneLook;
    int msgUnread;
    string toastFrom, toastText;
    bool toastAlert;   // 빨간 띠 알림 (고객센터 민원, GameController.Complaint.cs)
    float toastAt = -99f;

    // 손님을 보는 동안(계산대 앞에 오고 있을 때 포함)과 반응을 보는 동안만 휴대폰을 꺼낸다.
    // 전화가 울리거나 문밖에 무엇이 왔을 때, 순찰·부탁 중에는 꺼낼 수 없다 (알림만 뜬다).
    bool PhoneAllowed
    {
        get { return msgDay != null && (phase == Phase.Reaction || (phase == Phase.Event && current != null && RunRules.IsCustomer(current))); }
    }

    bool MessengerLive
    {
        get { return phase == Phase.Event || phase == Phase.Reaction || phase == Phase.Patrol || phase == Phase.Errand; }
    }

    // 답해야 할 것이 남았다 (알림 점)
    bool MessengerWaiting { get { return msgPending.Count > 0; } }

    // StartDay 에서
    void MessengerStartDay()
    {
        msgDay = null;
        if (repo.Messenger != null && repo.Messenger.days != null)
            foreach (var d in repo.Messenger.days)
                if (d != null && d.day == state.day) { msgDay = d; break; }
        chat.Clear();
        msgDue.Clear();
        msgFired.Clear();
        msgPending.Clear();
        phoneOpen = scolded = false;
        phoneLook = 0f;
        msgAge = 0f;
        msgBeat = msgPendBeat = 0;
        msgLastAt = -99f;
        msgUnread = 0;
        toastText = null;
        toastAt = -99f;
    }

    // 일이 일어났다: 그때 오는 문자를 예약한다
    void MessengerOn(string at)
    {
        bool back = at.EndsWith("_end") || at.EndsWith("_skip");
        if (at.StartsWith("after:") || back) msgBeat++;
        if (back) msgDue.RemoveAll(d => d.msg != null && (d.msg.at == "patrol" || d.msg.at == "outside"));   // 나가자마자 돌아왔다: "밖이에요?" 같은 말이 뒤늦게 오지 않게
        if (msgDay == null || msgDay.messages == null) return;
        foreach (var m in msgDay.messages)
        {
            if (m == null || m.at != at || string.IsNullOrEmpty(m.id) || msgFired.Contains(m.id)) continue;
            if (!string.IsNullOrEmpty(m.if_anomaly) && !AnomalyToday(m.if_anomaly)) continue;
            if (m.if_undone && (state.undone == null || state.undone.Count == 0)) continue;
            msgFired.Add(m.id);
            msgDue.Add(new Due { at = Time.time + Mathf.Max(0.5f, m.delay), msg = m, beat = msgBeat });
        }
    }

    // Choose 에서: 점장이 CCTV 로 보고 하는 말. 사람이었는지 괴물이었는지는 말하지 않는다 (비상벨은 이미 눈앞에서 드러났다)
    void MessengerOnChoice(string choice)
    {
        if (!RunRules.IsCustomer(current)) return;
        if (neglecting) MessengerOn("neglect");
        else if (choice == "alarm" && current.truth == "human") MessengerOn("alarm_human");
        else if (choice == "refuse")
        {
            int n = 0;
            foreach (var r in records) if (r.choice == "refuse" && !r.idle) n++;
            if (n == 3) MessengerOn("refuse3");
        }
    }

    bool AnomalyToday(string kind)
    {
        var p = state.PlanFor(state.day);
        if (p == null || p.anomalies == null) return false;
        foreach (var id in p.anomalies)
        {
            AnomalyData a;
            if (repo.Anomalies.TryGetValue(id, out a) && a.kind == kind) return true;
        }
        return false;
    }

    // Update 맨 앞에서 (모든 단계)
    void UpdateMessenger()
    {
        if (msgDay == null) return;
        if (phoneOpen && (!PhoneAllowed || rackOpen || cardOpen || billsOpen)) phoneOpen = false;   // 신분증·진열장·지폐를 열면 넣는다
        float now = Time.time;
        if (MessengerLive) DeliverNext(now);
        UpdatePending();
        foreach (var c in chat)
            if (c.mine && c.unread && c.readAt > 0f && now >= c.readAt) c.unread = false;

        // 손님 앞에서 휴대폰을 보고 있다: CCTV 로 보고 있던 점장이 한마디 한다 (하루 한 번)
        if (phoneOpen && phase == Phase.Event && arrived && RunRules.IsCustomer(current)) phoneLook += Time.deltaTime;
        else phoneLook = 0f;
        if (!scolded && phoneLook >= ScoldLookSec && !string.IsNullOrEmpty(msgDay.scold))
        {
            scolded = true;
            ManagerLine(msgDay.scold);
        }
    }

    // 때가 된 문자 하나를 보낸다. 내 답에 올 답장이 먼저고, 문자는 한꺼번에 오지 않는다
    void DeliverNext(float now)
    {
        if (now - msgLastAt < MsgGapSec) return;
        int pick = -1;
        bool answering = false;
        for (int i = 0; i < msgDue.Count; i++)
        {
            if (msgDue[i].msg == null) answering = true;
            if (msgDue[i].at > now) continue;
            if (pick < 0 || (msgDue[i].msg == null && msgDue[pick].msg != null) || ((msgDue[i].msg == null) == (msgDue[pick].msg == null) && msgDue[i].at < msgDue[pick].at)) pick = i;
        }
        if (pick < 0) return;
        var d = msgDue[pick];
        if (d.msg == null) { msgDue.RemoveAt(pick); ManagerLine(d.text); return; }
        if (answering) return;   // 내 답에 올 답장이 아직 남았다
        if (d.msg.life == 1 && msgBeat > d.beat) { msgDue.RemoveAt(pick); return; }   // 지금 앞에 있는 손님 얘기였다: 이미 갔다
        bool asks = d.msg.replies != null && d.msg.replies.Length > 0;
        if (asks && msgPending.Count > 0 && msgAge < MsgHoldSec && msgBeat == msgPendBeat) return;   // 앞의 물음에 답할 시간을 준다
        msgDue.RemoveAt(pick);
        Deliver(d.msg);
    }

    // 묻는 말에는 때가 있다: 지나가면 답할 칸이 없어지고, 점장이 하루 한 번 다시 묻는다
    void UpdatePending()
    {
        if (msgPending.Count == 0) return;
        if (PhoneAllowed) msgAge += Time.deltaTime;
        var m = msgPending[0];
        int life = m.life > 0 ? m.life : 2;
        if (msgAge < ReplyLifeSec && (msgBeat - msgPendBeat < life || msgAge < ReplyMinSec)) return;
        PendingPassed(m);
    }

    void PendingPassed(MessengerMsg m)
    {
        msgPending.Remove(m);
        Debug.Log("[messenger] D" + state.day + " " + m.id + " passed unanswered");
        if (m.at.StartsWith("late")) return;
        bool report = string.IsNullOrEmpty(m.text) && m.at.EndsWith("_end");
        if (string.IsNullOrEmpty(m.text) && !report) return;   // 내가 먼저 말을 걸려다 만 것
        MessengerOn(report ? "late_report" : "late");
    }

    // 지금 보낼 수 있는 말 (순찰 보고는 내가 한 일과 맞는 것만)
    List<MessengerReply> RepliesFor(MessengerMsg m)
    {
        var list = new List<MessengerReply>();
        foreach (var r in m.replies)
            if (r != null && (string.IsNullOrEmpty(r.when) || (r.when == "reported") == msgReported)) list.Add(r);
        if (list.Count == 0) list.AddRange(m.replies);
        return list;
    }
    bool msgReported;   // 방금 마친 순찰에서 하나라도 신고했다

    void Deliver(MessengerMsg m)
    {
        if (!string.IsNullOrEmpty(m.cctv) && world != null) world.MessengerCctv(m.cctv);   // 점장이 CCTV 에서 본 것이 내 모니터에도 비친다 (12-11)
        if (!string.IsNullOrEmpty(m.text)) ManagerLine(m.text);
        if (m.replies != null && m.replies.Length > 0)
        {
            if (msgPending.Count > 0)   // 앞의 물음은 지나갔다
            {
                Debug.Log("[messenger] D" + state.day + " " + msgPending[0].id + " replaced by " + m.id);
                msgPending.Clear();
            }
            msgPending.Add(m);
            msgAge = 0f;
            msgPendBeat = msgBeat;
            msgLastAt = Time.time;
            if (string.IsNullOrEmpty(m.text)) Toast(Lang.T("휴대폰"), Lang.T("점장님께 보낼 문자가 있다."), false);   // 내가 먼저 보내는 문자
        }
    }

    void ManagerLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        msgLastAt = Time.time;
        chat.Add(new ChatLine { mine = false, text = text, time = currentTime });
        if (!phoneOpen) { msgUnread++; Toast(Lang.T("점장님"), text, true); }
        else Ui.Buzz();   // 보고 있으면 알림 없이 진동만
    }

    void Toast(string from, string text, bool buzz)
    {
        toastFrom = from;
        toastText = text;
        toastAlert = false;
        toastAt = GameTime.Now;
        if (buzz) Ui.Buzz();
    }

    void TogglePhone()
    {
        if (!phoneOpen && !PhoneAllowed) return;
        phoneOpen = !phoneOpen;
        if (phoneOpen)
        {
            msgUnread = 0;
            toastAt = -99f;
            rackOpen = cardOpen = billsOpen = false;
            phoneToBottom = true;
        }
    }

    // 휴대폰에서 답(보낼 말)을 고른다
    void SendReply(MessengerMsg m, MessengerReply r)
    {
        if (m == null || r == null || !msgPending.Contains(m)) return;
        msgPending.Remove(m);
        float now = Time.time;
        chat.Add(new ChatLine { mine = true, text = r.text, time = currentTime, unread = true, readAt = msgDay.reads ? now + ReadSec : 0f });
        phoneToBottom = true;
        if (r.risk != 0) AddRisk(r.risk, Lang.F("문자에 답함: {0}", r.text));
        if (!string.IsNullOrEmpty(r.flag)) state.Add(r.flag.Replace("{day}", state.day.ToString()));
        string answer = !string.IsNullOrEmpty(r.answer) ? r.answer : m.answer;
        if (!string.IsNullOrEmpty(answer)) msgDue.Add(new Due { at = now + AnswerSec, text = answer });
    }

    // EnterSettlement 에서: 답하지 않은 문자는 그대로 지나간다
    void MessengerSettle()
    {
        phoneOpen = false;
        msgPending.Clear();
        msgDue.Clear();
    }
}
