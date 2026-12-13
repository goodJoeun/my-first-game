using System.Collections.Generic;
using UnityEngine;

// 출근길 화면 (GameController.Commute.cs). 3D 길이 주인공이라 글은 아래쪽 한 칸과 왼쪽 위 날짜·시각만 둔다.
// 수칙 노트·휴대폰 버튼과 급여·위험도는 아직 없다(출근 전).
public partial class GameController
{
    const float CommuteCaptionSec = 9f;

    void DrawCommute(float W, float H)
    {
        if (commuteToday == null || world == null) return;
        float now = GameTime.Now, since = now - commuteStartAt;
        var stage = world.Commute;

        // 왼쪽 위: 날짜와 시각
        Ui.FadeDown(new Rect(0, 0, W, 120), new Color(0f, 0f, 0f, 0.6f));
        var cap = Ui.St(13, true, TextAnchor.UpperLeft, false, false);
        Ui.LabelShadow(new Rect(30, 16, 200, 18), Lang.F("{0}일차 · 출근길", day.day), cap, Ui.Accent);
        Ui.LabelShadow(new Rect(28, 29, 160, 40), commuteToday.time, Ui.St(32, true, TextAnchor.UpperLeft, false, false), Ui.Text);

        var line = CommuteLineNow();
        if (line != null) CommuteSpeech(W, Lang.T("점장"), line, now - commuteLineAt, Lang.T("다음"));
        else if (stage == StoreWorld.CommuteStage.Arrived && !string.IsNullOrEmpty(commuteToday.arrive) && now >= commuteLineAt)
            CommuteSpeech(W, null, commuteToday.arrive, now - commuteLineAt, Lang.T("매장으로 들어가기"));
        else if (stage == StoreWorld.CommuteStage.Walk && world.CommuteIntroOn)
        {
            // 정류장 벽의 실종 전단 앞 (12-12): 내리자마자 그 한 줄. 고개가 돌아가기 시작하면 흐려진다
            float end = world.CommuteIntroSec;
            float a = Mathf.Clamp01((end + 0.4f - since) / 0.8f) * Mathf.Clamp01((since - 1.0f) / 0.5f);
            if (a > 0f && !string.IsNullOrEmpty(commuteToday.intro))
            {
                GUI.color = new Color(1f, 1f, 1f, a);
                CommuteSpeech(W, null, commuteToday.intro, since - 1.0f, null);
                GUI.color = Color.white;
            }
            commuteWalkFrom = now;
        }
        else if (stage == StoreWorld.CommuteStage.Walk && world.CommuteCall != null && now - world.CommuteCallAt < 6f)
        {
            // 매장으로 오지 않고 배회한다: 점장이 부르는 말·혼잣말 (StoreWorld.CommuteWander.cs)
            float c = now - world.CommuteCallAt;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(c / 0.3f) * Mathf.Clamp01((6f - c) / 0.8f));
            CommuteSpeech(W, world.CommuteCallManager ? Lang.T("점장") : null, world.CommuteCall, c, null);
            GUI.color = Color.white;
        }
        else if (stage == StoreWorld.CommuteStage.Walk && now - commuteWalkFrom + (commuteToday.board > 0 ? 0.9f : 0f) < CommuteCaptionSec && !string.IsNullOrEmpty(commuteToday.caption))
        {
            float w = now - commuteWalkFrom + (commuteToday.board > 0 ? 0.9f : 0f);   // 전단을 본 날은 고개가 다 돌자 곧바로
            float a = Mathf.Clamp01((CommuteCaptionSec - w) / 1.2f) * Mathf.Clamp01((w - 1.2f) / 0.5f);
            if (a > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, a);
                CommuteSpeech(W, null, commuteToday.caption, w - 1.2f, null);
                GUI.color = Color.white;
            }
        }

        if (stage == StoreWorld.CommuteStage.Walk && !world.CommuteIntroOn)
        {
            float hx = 40;
            hx = Ui.Hint(hx, HintY, new[] { "W", "A", "S", "D" }, Lang.T("걷기"));
            hx = Ui.Hint(hx, HintY, "Shift", Lang.T("빨리 걷기"));
            hx = Ui.Hint(hx, HintY, Lang.T("마우스"), Lang.T("둘러보기"));
            Ui.Hint(hx, HintY, "Esc", Lang.T("건너뛰기"));
        }

        // 버스에서 내리는 순간: 검은 화면에서 밝아진다
        if (since < 1.4f) Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, since / 1.4f)));
        // 문 앞에서 말이 없는 날은 그대로 어두워지며 들어간다
        if (stage == StoreWorld.CommuteStage.Arrived && string.IsNullOrEmpty(commuteToday.arrive) && commuteArriveAt > 0f)
            Ui.Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, Mathf.Clamp01((now - commuteArriveAt) / 0.9f)));
    }

    // 아래쪽 말 칸: 이름(없으면 속말), 지문은 흐리게 따로, 말은 따옴표로
    void CommuteSpeech(float W, string who, string text, float since, string next)
    {
        var parts = SplitSpeech(text, who != null);
        var stDir = Ui.St(14, false, TextAnchor.UpperLeft);
        var stSay = Ui.St(19, false, TextAnchor.UpperLeft);
        float tw = Mathf.Min(820f, W - 124f), th = 0f;
        foreach (var p in parts) th += Ui.Height(p.Value, p.Key ? stDir : stSay, tw) + 6f;
        float top = who != null ? 40f : 18f;
        var panel = new Rect((W - tw) / 2f - 22f, 604f - th - top - 20f, tw + 44f, th + top + 20f);
        Ui.Panel(panel);
        if (who != null) Ui.Label(new Rect(panel.x + 22, panel.y + 14, 300, 18), who, Ui.St(14, true, TextAnchor.UpperLeft, false, false), Ui.Accent);

        // 글자가 차례로 나온다: 전체 글자 수로 세어 각 조각에 나눠 준다
        int total = 0;
        foreach (var p in parts) total += p.Value.Length;
        int shown = Ui.Typed(new string('·', total), since).Length;
        float y = panel.y + top;
        foreach (var p in parts)
        {
            var st = p.Key ? stDir : stSay;
            string s = shown >= p.Value.Length ? p.Value : p.Value.Substring(0, Mathf.Max(0, shown));
            shown -= p.Value.Length;
            float h = Ui.Height(p.Value, st, tw);
            Ui.Label(new Rect(panel.x + 22, y, tw, h + 2), s, st, p.Key ? Ui.Dim : who != null ? Ui.Text : Ui.A(Ui.Text, 0.9f));
            y += h + 6f;
        }
        if (next != null && Ui.TypedDone(new string('·', total), since)) Ui.Hint(panel.xMax - 200f, panel.yMax + 10f, Lang.T("Enter · 클릭"), next);
    }

    // CommuteSpeech 의 글자가 다 나왔는가
    static bool SpeechTyped(string text, bool quote, float since)
    {
        int total = 0;
        foreach (var p in SplitSpeech(text, quote)) total += p.Value.Length;
        return Ui.TypedDone(new string('·', total), since);
    }

    // "(지문) 말 (지문) 말" 을 차례로 나눈다 (true = 지문). quote 면 말에 따옴표를 씌운다.
    static List<KeyValuePair<bool, string>> SplitSpeech(string raw, bool quote)
    {
        var list = new List<KeyValuePair<bool, string>>();
        string s = (raw ?? "").Trim();
        while (s.Length > 0)
        {
            int open = s.IndexOf('(');
            int close = open >= 0 ? s.IndexOf(')', open) : -1;
            string say = (open >= 0 && close > open ? s.Substring(0, open) : s).Trim();
            if (say.Length > 0) list.Add(new KeyValuePair<bool, string>(false, quote ? "“" + say + "”" : say));
            if (open < 0 || close <= open) break;
            list.Add(new KeyValuePair<bool, string>(true, s.Substring(open, close - open + 1)));
            s = s.Substring(close + 1).Trim();
        }
        return list;
    }
}
