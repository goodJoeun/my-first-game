using System.Collections.Generic;
using UnityEngine;

// 점장 메신저 (PLAN_NEXT 4단계 잡무). 데이터: Data/chores/messenger.json, 화면: UI/GameController.PhoneScreen.cs
//  - 1~3일차: 점장이 CCTV를 보며 문자를 보낸다. 답해야 하는 문자(need)에 정산까지 답하지 않으면 급여 −.
//    손님이 계산대 앞에 서 있는데 휴대폰을 오래 보면 "폰 보지 마요" (급여 −).
//  - 4일차: 점장이 답이 없다. 내가 보낸 문자에 "1" 이 남는다.
//  - 5일차~: 점장 번호로 이상한 문자가 온다. 문을 열어 두라거나 수칙과 다른 일을 시키는 문자를 따르면 위험도 + (수칙 R03).
// 손님 판단(계산·거절·벨)에는 끼어들지 않는다. 엔딩 조건은 그대로다 (급여·위험도에 작게 더할 뿐).
public partial class GameController
{
    public const int MessengerIgnorePay = -1000;
    const float ScoldLookSec = 4f;            // 손님 앞에서 이만큼 휴대폰을 보고 있으면
    const float ToastSec = 5f;                // 알림이 떠 있는 시간
    const float ReadSec = 1.6f, AnswerSec = 3.2f;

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
    }

    MessengerDay msgDay;
    readonly List<ChatLine> chat = new List<ChatLine>();
    readonly List<Due> msgDue = new List<Due>();
    readonly HashSet<string> msgFired = new HashSet<string>();
    readonly List<MessengerMsg> msgPending = new List<MessengerMsg>();   // 답(또는 보낼 말)을 기다리는 문자, 먼저 온 순
    bool phoneOpen, scolded;
    float phoneLook;
    int msgUnread;
    int dayMsgIgnored, dayMsgPay, dayPhonePay;
    string toastFrom, toastText;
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
        msgUnread = 0;
        dayMsgIgnored = dayMsgPay = dayPhonePay = 0;
        toastText = null;
        toastAt = -99f;
    }

    // 일이 일어났다: 그때 오는 문자를 예약한다
    void MessengerOn(string at)
    {
        if (msgDay == null || msgDay.messages == null) return;
        foreach (var m in msgDay.messages)
        {
            if (m == null || m.at != at || string.IsNullOrEmpty(m.id) || msgFired.Contains(m.id)) continue;
            if (!string.IsNullOrEmpty(m.if_anomaly) && !AnomalyToday(m.if_anomaly)) continue;
            msgFired.Add(m.id);
            msgDue.Add(new Due { at = Time.time + Mathf.Max(0.5f, m.delay), msg = m });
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
        if (MessengerLive)
            for (int i = 0; i < msgDue.Count; i++)
            {
                if (msgDue[i].at > now) continue;
                var d = msgDue[i];
                msgDue.RemoveAt(i--);
                if (d.msg != null) Deliver(d.msg);
                else ManagerLine(d.text);
            }
        foreach (var c in chat)
            if (c.mine && c.unread && c.readAt > 0f && now >= c.readAt) c.unread = false;

        // 손님 앞에서 휴대폰을 보고 있다: CCTV 로 보고 있던 점장이 한마디 한다 (하루 한 번)
        if (phoneOpen && phase == Phase.Event && arrived && RunRules.IsCustomer(current)) phoneLook += Time.deltaTime;
        else phoneLook = 0f;
        if (!scolded && phoneLook >= ScoldLookSec && !string.IsNullOrEmpty(msgDay.scold))
        {
            scolded = true;
            ManagerLine(msgDay.scold);
            dayPhonePay += msgDay.scold_pay;
            dayPay += msgDay.scold_pay;
        }
    }

    void Deliver(MessengerMsg m)
    {
        if (!string.IsNullOrEmpty(m.text)) ManagerLine(m.text);
        if (m.replies != null && m.replies.Length > 0)
        {
            msgPending.Add(m);
            if (string.IsNullOrEmpty(m.text)) Toast(Lang.T("휴대폰"), Lang.T("점장님께 보낼 문자가 있다."), false);   // 내가 먼저 보내는 문자
        }
    }

    void ManagerLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        chat.Add(new ChatLine { mine = false, text = text, time = currentTime });
        if (!phoneOpen) { msgUnread++; Toast(Lang.T("점장님"), text, true); }
        else Ui.Buzz();   // 보고 있으면 알림 없이 진동만
    }

    void Toast(string from, string text, bool buzz)
    {
        toastFrom = from;
        toastText = text;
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
        if (r.pay != 0) { dayMsgPay += r.pay; dayPay += r.pay; }
        if (r.risk != 0) state.risk = Mathf.Clamp(state.risk + r.risk, 0, RiskLimit);
        if (!string.IsNullOrEmpty(r.flag)) state.Add(r.flag.Replace("{day}", state.day.ToString()));
        string answer = !string.IsNullOrEmpty(r.answer) ? r.answer : m.answer;
        if (!string.IsNullOrEmpty(answer)) msgDue.Add(new Due { at = now + AnswerSec, text = answer });
    }

    // EnterSettlement 에서: 답하지 않은 문자
    void MessengerSettle()
    {
        phoneOpen = false;
        foreach (var m in msgPending)
            if (m.need)
            {
                dayMsgIgnored++;
                dayMsgPay += MessengerIgnorePay;
                dayPay += MessengerIgnorePay;
            }
        msgPending.Clear();
        msgDue.Clear();
    }
}
