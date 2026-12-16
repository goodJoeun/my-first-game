using UnityEngine;

// 휴대폰 (점장 메신저) 화면. 흐름은 Core/GameController.Messenger.cs.
//  - 위쪽 수칙 노트 버튼 왼쪽에 휴대폰 버튼 (P). 문자가 오면 그 자리에 알림이 잠깐 펼쳐진다.
//  - 열면 왼쪽 포스기 자리에 채팅이 뜬다 (포스기·신분증·지폐처럼 그 자리 하나를 나눠 쓴다).
//    계산대 앞 바닥과 CCTV 모니터는 가리지 않는다.
public partial class GameController
{
    const float PhoneW = 330f;
    Rect phoneRect;
    Vector2 phoneScroll;
    bool phoneToBottom;
    int phoneLines = -1;

    static readonly Color PhoneBezel = new Color(0.055f, 0.058f, 0.068f, 0.98f);
    static readonly Color PhoneScreen = new Color(0.085f, 0.09f, 0.105f, 0.98f);
    static readonly Color BubbleThem = new Color(0.19f, 0.2f, 0.235f, 1f);
    static readonly Color BubbleMine = new Color(0.95f, 0.78f, 0.38f, 1f);

    bool PhoneHud
    {
        get { return msgDay != null && (phase == Phase.Event || phase == Phase.Reaction || phase == Phase.Patrol || phase == Phase.Errand); }
    }

    // 위쪽: 휴대폰 버튼, 또는 막 온 문자의 알림
    void DrawPhoneButton(float W)
    {
        if (!PhoneHud) return;
        var btn = new Rect(W - 214 - 10 - 124, 16, 124, 42);
        float since = GameTime.Now - toastAt;
        if (toastText != null && since < ToastSec)
        {
            float bw = Mathf.Min(470f, btn.xMax - 624f);
            var r = new Rect(btn.xMax - bw, 14, bw, 48);
            float a = Ui.Appear(since, 0.25f) * Mathf.Clamp01((ToastSec - since) / 0.4f);
            var keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, keep.a * a);
            r.y -= (1f - Ui.Appear(since, 0.25f)) * 10f;
            Ui.Panel(r, 8f);
            var tint = toastAlert ? Ui.Danger : Ui.Accent;
            Ui.Box(new Rect(r.x, r.y, 4, r.height), tint, new Vector4(8f, 0f, 0f, 8f));
            var from = Ui.St(13, true, TextAnchor.MiddleLeft, false, false);
            Ui.Label(new Rect(r.x + 16, r.y + 5, 200, 18), toastFrom, from, tint);
            Ui.Label(new Rect(r.x + 16 + Ui.Width(toastFrom, from) + 8, r.y + 5, 120, 18), currentTime, Ui.St(12, false, TextAnchor.MiddleLeft, false, false), Ui.Mute);
            var st = Ui.St(15, false, TextAnchor.MiddleLeft, false, false);
            Ui.Label(new Rect(r.x + 16, r.y + 23, r.width - 70, 22), Fit(toastText, st, r.width - 70), st, Ui.Text);
            if (PhoneAllowed) Ui.Label(new Rect(r.xMax - 46, r.y + 23, 36, 22), "P", Ui.St(13, true, TextAnchor.MiddleCenter, false, false), Ui.Dim);
            GUI.color = keep;
            if (PhoneAllowed && Ui.Interactive && GUI.Button(Ui.P(r), GUIContent.none, GUIStyle.none)) { Ui.Click(); TogglePhone(); }
            return;
        }
        GUI.enabled = PhoneAllowed;
        if (Ui.Button(btn, Lang.T("휴대폰"), phoneOpen ? Ui.Look.Primary : Ui.Look.Secondary, "P")) TogglePhone();
        GUI.enabled = true;
        if (msgUnread > 0)
        {
            var c = new Vector2(btn.xMax - 3, btn.y + 3);
            Ui.Circle(c, 10f, Ui.Danger);
            Ui.Label(new Rect(c.x - 10, c.y - 10, 20, 20), msgUnread.ToString(), Ui.St(12, true, TextAnchor.MiddleCenter, false, false), Color.white);
        }
        else if (MessengerWaiting) Ui.Circle(new Vector2(btn.xMax - 4, btn.y + 4), 5f, Ui.A(Ui.Accent, 0.55f + 0.45f * Ui.Pulse(3f)));
    }

    // 왼쪽 포스기 자리: 채팅
    void DrawPhone()
    {
        var r = new Rect(40, 86, PhoneW, DialogY - 26 - 86);
        phoneRect = r;
        Ui.Shadow(r, 20f, new Color(0f, 0f, 0f, 0.6f), 8f);
        Ui.Box(r, PhoneBezel, 24f);
        Ui.Outline(r, new Color(1f, 1f, 1f, 0.1f), 1f, 24f);
        var s = new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16);
        Ui.Box(s, PhoneScreen, 18f);

        // 머리: 상대
        Ui.Circle(new Vector2(s.x + 26, s.y + 25), 13f, new Color(0.26f, 0.28f, 0.32f));
        Ui.Label(new Rect(s.x + 13, s.y + 12, 26, 26), Lang.T("점"), Ui.St(13, true, TextAnchor.MiddleCenter, false, false), Ui.Dim);
        Ui.Label(new Rect(s.x + 48, s.y + 8, 200, 20), Lang.T("점장님"), Ui.St(16, true, TextAnchor.MiddleLeft, false, false), Ui.Text);
        Ui.Label(new Rect(s.x + 48, s.y + 27, 200, 16), "010-****-2741", Ui.St(11, false, TextAnchor.MiddleLeft, false, false), Ui.Mute);
        Ui.Label(new Rect(s.xMax - 90, s.y + 14, 78, 20), Lang.T("Esc 닫기"), Ui.St(12, false, TextAnchor.MiddleRight, false, false), Ui.Mute);
        Ui.HLine(s.x + 10, s.y + 49, s.width - 20, new Color(1f, 1f, 1f, 0.07f));

        // 아래: 답(보낼 말)
        var pend = msgPending.Count > 0 ? msgPending[0] : null;
        var cs = Ui.St(14, false, TextAnchor.MiddleLeft, false, true);
        float cw = s.width - 20, footer = 34f;
        if (pend != null)
        {
            footer = 26f;
            foreach (var rp in RepliesFor(pend)) footer += Ui.Height(rp.text, cs, cw - 26) + 16 + 6;
        }
        var foot = new Rect(s.x + 10, s.yMax - footer - 6, cw, footer);
        if (pend == null)
            Ui.Label(new Rect(foot.x, foot.y + 4, cw, 24), Lang.T("답할 문자가 없다."), Ui.St(13, false, TextAnchor.MiddleCenter, false, false), Ui.Mute);
        else
        {
            Ui.Label(new Rect(foot.x + 2, foot.y, cw, 18), string.IsNullOrEmpty(pend.text) ? Lang.T("보낼 문자") : Lang.T("답장"), Ui.St(12, true, TextAnchor.MiddleLeft, false, false), Ui.Accent);
            float y = foot.y + 22;
            foreach (var rp in RepliesFor(pend))
            {
                float h = Ui.Height(rp.text, cs, cw - 26) + 16;
                if (Chip(new Rect(foot.x, y, cw, h), rp.text, cs)) { SendReply(pend, rp); return; }
                y += h + 6;
            }
        }

        // 가운데: 말풍선
        var view = new Rect(s.x + 8, s.y + 54, s.width - 12, foot.y - 6 - (s.y + 54));
        float tw = view.width - 16f;
        var bs = Ui.St(14, false, TextAnchor.UpperLeft, false, true);
        float maxText = tw * 0.74f - 20f;
        var heights = new float[chat.Count];
        var widths = new float[chat.Count];
        float total = 26f;
        for (int i = 0; i < chat.Count; i++)
        {
            widths[i] = Mathf.Min(Ui.Width(chat[i].text, bs) + 2f, maxText);
            heights[i] = Ui.Height(chat[i].text, bs, widths[i]);
            total += heights[i] + 16 + 8;
        }
        if (chat.Count != phoneLines) { phoneLines = chat.Count; phoneToBottom = true; }
        if (phoneToBottom) { phoneScroll.y = Ui.ScrollBottom(view, total); phoneToBottom = false; }
        phoneScroll = Ui.BeginScroll(view, phoneScroll, new Rect(0, 0, tw, total));
        Ui.Label(new Rect(0, 2, tw, 16), Lang.F("{0}일차", state.day), Ui.St(11, false, TextAnchor.MiddleCenter, false, false), Ui.Mute);
        float by = 26f;
        for (int i = 0; i < chat.Count; i++)
        {
            var c = chat[i];
            float bw = widths[i] + 20f, bh = heights[i] + 16f;
            float bx = c.mine ? tw - bw : 0f;
            var b = new Rect(bx, by, bw, bh);
            Ui.Box(b, c.mine ? BubbleMine : BubbleThem, 12f);
            Ui.Label(new Rect(b.x + 10, b.y + 8, widths[i], heights[i]), c.text, bs, c.mine ? Ui.Ink : Ui.Text);
            // 시각, 내 문자에는 읽지 않음 표시 "1"
            float sx = c.mine ? b.x - 40 : b.xMax + 5;
            var tsAlign = Ui.St(10, false, c.mine ? TextAnchor.LowerRight : TextAnchor.LowerLeft, false, false);
            Ui.Label(new Rect(sx, b.yMax - 15, 36, 14), c.time, tsAlign, Ui.Mute);
            if (c.mine && c.unread)
                Ui.Label(new Rect(sx, b.yMax - 29, 36, 14), "1", Ui.St(11, true, TextAnchor.LowerRight, false, false), Ui.Accent);
            by += bh + 8f;
        }
        if (chat.Count == 0) Ui.Label(new Rect(0, 40, tw, 20), Lang.T("새 문자가 없다."), Ui.St(13, false, TextAnchor.MiddleCenter, false, false), Ui.Mute);
        Ui.EndScroll();
    }

    // 답장 칸: 둥근 말풍선 버튼 (글이 길면 줄을 바꾼다)
    static bool Chip(Rect r, string text, GUIStyle st)
    {
        bool over = Ui.Over(r);
        Ui.Box(r, over ? new Color(0.27f, 0.28f, 0.32f, 1f) : new Color(0.16f, 0.17f, 0.2f, 1f), 12f);
        Ui.Outline(r, Ui.A(Ui.Accent, over ? 0.75f : 0.32f), 1f, 12f);
        Ui.Label(new Rect(r.x + 13, r.y, r.width - 26, r.height), text, st, Ui.Text);
        if (!Ui.Interactive) return false;
        bool hit = GUI.Button(Ui.P(r), GUIContent.none, GUIStyle.none);
        if (hit) Ui.Click();
        return hit;
    }

    // 한 줄에 들어가게 자른다
    static string Fit(string text, GUIStyle st, float w)
    {
        if (string.IsNullOrEmpty(text) || Ui.Width(text, st) <= w) return text;
        int n = text.Length;
        while (n > 1 && Ui.Width(text.Substring(0, n) + "…", st) > w) n--;
        return text.Substring(0, n) + "…";
    }
}
