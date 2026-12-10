using System.Collections.Generic;
using UnityEngine;

// 교대·인수인계 (그리기). 데이터는 Core/GameController.Handover.cs.
// 출근(브리핑) 화면 오른쪽: 전 타임 알바의 말과 손글씨 인수인계 메모 (12-11: 금고 세기·서명은 뺐다).
public partial class GameController
{
    // 1~3일차 출근: 하은이 계산대 건너편(손님 자리)에 서서 말한다. 말 칸은 손님 대화창과 같은 아래쪽에 둔다.
    // 수칙 노트·메모·라디오·금고는 하은이 나간 뒤에 보인다 (GameController.Senior.cs).
    void DrawSeniorTalk(float W, float H)
    {
        var lines = handoverToday.lines;
        float now = GameTime.Now;
        if (now >= seniorLineAt && seniorLine < lines.Length)
            CommuteSpeech(W, Lang.T("하은 · 전 타임 알바"), lines[seniorLine], now - seniorLineAt, seniorLine + 1 < lines.Length ? Lang.T("다음") : Lang.T("인수인계 받기"));
        float hx = Ui.Hint(40, HintY, Lang.T("마우스를 화면 끝으로"), Lang.T("둘러보기"));
        Ui.Hint(hx, HintY, "Esc", Lang.T("건너뛰기"));
    }

    // 오른쪽 판: 전 타임 알바의 말(없는 날은 한 줄)과 손글씨 인수인계 메모. 읽기만 한다 (12-11: 금고 세기·서명을 뺐다).
    void DrawHandover(float W, float H, float top)
    {
        var d = handoverToday;
        if (d == null) return;
        const float pad = 18f, lw = 300f;
        float pw = lw + pad * 2f, x = W - 40f - pw;
        float y0 = top + 2f;
        float lx = x + pad;

        // ---- 높이부터 잰다 (판을 먼저 그려야 하므로)
        var speechSt = Ui.St(15);
        var actSt = Ui.St(13);
        var parts = SpeechParts(d);   // (지문, 말) 차례로
        float speechH = 0f;
        foreach (var sp in parts) speechH += Ui.Height(sp.Value, sp.Key ? actSt : speechSt, lw) + (sp.Key ? 2f : 6f);
        if (parts.Count > 0) speechH += (d.senior ? 18f : 0f) + 8f;
        string[] memo = (d.memo ?? "").Split('\n');
        bool other = d.hand == "other";
        float memoH = 16f + 20f + 6f;
        for (int i = 0; i < memo.Length; i++) memoH += Ui.Height(memo[i], MemoStyle(other), lw - 32f) + 4f;
        memoH += 8f + 22f + 14f;
        float bodyY = y0 + 14f + 26f;
        var r = new Rect(x, y0, pw, Mathf.Min(bodyY - y0 + speechH + memoH + 16f, H - 112f - y0));

        Ui.Panel(r);
        Ui.Label(new Rect(lx, y0 + 14f, 300, 22), Lang.T("인수인계"), Ui.St(15, true, TextAnchor.MiddleLeft, false, false), Ui.Accent);

        // ---- 전 타임 알바의 말 (없으면 한 줄) + 메모
        float ly = bodyY;
        if (parts.Count > 0)
        {
            if (d.senior)
            {
                Ui.Label(new Rect(lx, ly, lw, 18), Lang.T("하은 · 전 타임 알바"), Ui.St(13, true, TextAnchor.UpperLeft, false, false), Ui.Accent);
                ly += 18f;
            }
            foreach (var sp in parts)
            {
                var st = sp.Key ? actSt : speechSt;
                float h = Ui.Height(sp.Value, st, lw);
                Ui.Label(new Rect(lx, ly, lw, h), sp.Value, st, sp.Key || !d.senior ? Ui.Dim : Ui.Text);
                ly += h + (sp.Key ? 2f : 6f);
            }
            ly += 8f;
        }
        DrawHandoverMemo(new Rect(lx, ly, lw, memoH - 6f), d, memo, other);
    }

    // 선배의 말을 지문 "(…)" 과 말로 나눈다 (true = 지문). 없는 날은 그날의 한 줄.
    static List<KeyValuePair<bool, string>> SpeechParts(HandoverDay d)
    {
        var list = new List<KeyValuePair<bool, string>>();
        if (!d.senior)
        {
            if (!string.IsNullOrEmpty(d.absent)) list.Add(new KeyValuePair<bool, string>(false, d.absent));
            return list;
        }
        if (d.lines == null) return list;
        foreach (var raw in d.lines)
        {
            string line = (raw ?? "").Trim();
            if (line.StartsWith("(") && line.IndexOf(')') > 0)
            {
                int k = line.IndexOf(')');
                list.Add(new KeyValuePair<bool, string>(true, line.Substring(0, k + 1)));
                line = line.Substring(k + 1).Trim();
            }
            if (line.Length > 0) list.Add(new KeyValuePair<bool, string>(false, "“" + line + "”"));
        }
        return list;
    }

    // 손글씨 메모: 평소(하은) 글씨는 남색 명조, 바뀐 글씨는 검붉은 고딕이 줄마다 기운다. 한 줄에 한 문장 (12-11: 첫 줄의 '시재 25만 원' 머리글을 빼서 모두 같은 크기)
    static GUIStyle MemoStyle(bool other)
    {
        return Ui.St(16, other, TextAnchor.UpperLeft, !other);
    }

    void DrawHandoverMemo(Rect r, HandoverDay d, string[] memo, bool other)
    {
        var ink = other ? new Color(0.36f, 0.07f, 0.05f) : new Color(0.12f, 0.17f, 0.38f);
        Ui.Rotated(r.center, other ? 0.8f : -1.2f, () =>
        {
            Ui.Shadow(r, 12f, new Color(0f, 0f, 0f, 0.5f), 5f);
            Ui.Box(r, new Color(0.97f, 0.95f, 0.88f), 2f);
            Ui.Grain(r, new Color(0.5f, 0.45f, 0.3f, 0.12f));
            for (float gy = r.y + 44f; gy < r.yMax - 10f; gy += 22f) Ui.HLine(r.x + 12, gy, r.width - 24, new Color(0.35f, 0.5f, 0.75f, 0.16f));
            Ui.Box(new Rect(r.x + 26f, r.y, 1.5f, r.height), new Color(0.85f, 0.3f, 0.3f, 0.25f));   // 왼쪽 여백 줄
            Ui.Label(new Rect(r.x + 34, r.y + 14, 200, 20), Lang.T("인수인계"), Ui.St(12, true, TextAnchor.UpperLeft, false, false), Ui.A(Ui.InkSoft, 0.7f));
            float y = r.y + 16f + 20f + 6f;
            for (int i = 0; i < memo.Length; i++)
            {
                var st = MemoStyle(other);
                float h = Ui.Height(memo[i], st, r.width - 32f);
                var lr = new Rect(r.x + 34f, y, r.width - 40f, h);
                var c = ink;
                if (d.wet && i == memo.Length - 1) c = Ui.A(c, 0.55f);
                string text = memo[i];
                if (other) Ui.Rotated(new Vector2(lr.x, lr.center.y), (i % 2 == 0 ? 1.6f : -1.3f), () => Ui.Label(lr, text, st, c));
                else Ui.Label(lr, text, st, c);
                y += h + 4f;
            }
            Ui.Label(new Rect(r.x, r.yMax - 34f, r.width - 16f, 22), d.sign ?? "", Ui.St(15, other, TextAnchor.MiddleRight, !other, false), ink);
            if (d.wet)   // 끝이 젖어 번졌다: 옅게 번진 얼룩과 마른 가장자리
            {
                var blot = new Color(0.45f, 0.42f, 0.30f, 0.10f);
                var rim = new Color(0.42f, 0.36f, 0.22f, 0.22f);
                var c1 = new Vector2(r.x + r.width * 0.60f, r.yMax - 40f);
                var c2 = new Vector2(r.x + r.width * 0.80f, r.yMax - 26f);
                Ui.Circle(c1, 38f, blot); Ui.Circle(c1, 38f, rim, 1.2f);
                Ui.Circle(c2, 24f, blot); Ui.Circle(c2, 24f, rim, 1f);
                Ui.Box(new Rect(r.x, r.yMax - 10f, r.width, 10f), new Color(0.45f, 0.42f, 0.30f, 0.12f), 2f);
            }
        });
    }
}
