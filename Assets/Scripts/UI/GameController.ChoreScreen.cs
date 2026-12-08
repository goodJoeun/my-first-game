using System.Collections.Generic;
using UnityEngine;

// 잡무 화면 (순찰 중). 흐름은 Core/GameController.Chores.cs.
//  - 왼쪽 위: 오늘 할 일 목록 (잡무마다 단계와 체크)
//  - 조준점 밑: 겨눈 잡무 자리의 "F 동작"
//  - 하는 동안: 위쪽 가운데 진행 막대 (부탁의 진행 칸과 같은 모양)
//  - 폐기 등록 뒤: 폐기 삼각김밥 포장지와 먹는다/버린다
public partial class GameController
{
    // 순찰을 시작하고 ChoreListFullSec 동안과 커서를 꺼냈을 때(Alt)만 전체 목록, 나머지는 잡무마다 한 줄 (12-06: 화면을 덜 가린다)
    const float ChoreListFullSec = 8f;

    void DrawChoreList()
    {
        if (patrolOutside || choresToday.Count == 0) return;
        if (!PatrolCursor && GameTime.Now - patrolStartedAt >= ChoreListFullSec) { DrawChoreListCompact(); return; }
        var head = Ui.St(14, true, TextAnchor.MiddleLeft, false, false);
        var line = Ui.St(14, false, TextAnchor.MiddleLeft, false, false);
        int rows = 0;
        foreach (var run in choresToday) rows += 1 + run.done.Length;
        var r = new Rect(40, 86, 330, 44 + rows * 22 + (choresToday.Count - 1) * 6);
        Ui.Panel(r);
        Ui.Label(new Rect(r.x + 18, r.y + 12, 200, 18), Lang.T("오늘 할 일"), Ui.St(13, true, TextAnchor.MiddleLeft, false, false), Ui.Accent);
        Ui.Label(new Rect(r.xMax - 118, r.y + 12, 100, 18), Lang.T("F  일하기"), Ui.St(12, false, TextAnchor.MiddleRight, false, false), Ui.Mute);
        float y = r.y + 38;
        foreach (var run in choresToday)
        {
            bool all = run.AllDone;
            Ui.Label(new Rect(r.x + 18, y, 280, 20), run.data.label, head, all ? Ui.Calm : Ui.Text);
            y += 22;
            for (int i = 0; i < run.done.Length; i++)
            {
                bool d = run.done[i];
                var box = new Rect(r.x + 24, y + 5, 11, 11);
                if (d) Ui.Box(box, Ui.Calm, 2f);
                else Ui.Outline(box, new Color(1f, 1f, 1f, 0.45f), 1f, 2f);
                Ui.Label(new Rect(r.x + 44, y, 280, 20), run.steps[i].label, line, d ? Ui.Mute : Ui.Dim);
                y += 22;
            }
            y += 6;
        }
    }

    // 잡무마다 한 줄: 이름, 한 단계 수, 다음에 할 일
    void DrawChoreListCompact()
    {
        var line = Ui.St(13, false, TextAnchor.MiddleLeft, false, false);
        var texts = new List<string>();
        var left = new List<bool>();
        float w = 0f;
        foreach (var run in choresToday)
        {
            int done = 0, next = -1;
            for (int i = 0; i < run.done.Length; i++) { if (run.done[i]) done++; else if (next < 0) next = i; }
            string t = run.data.label + "  " + done + "/" + run.done.Length + (next >= 0 ? "  · " + run.steps[next].label : "");
            texts.Add(t);
            left.Add(next >= 0);
            w = Mathf.Max(w, Ui.Width(t, line));
        }
        var r = new Rect(40, 86, Mathf.Min(w + 30f, 520f), 12 + texts.Count * 22);
        Ui.Box(r, new Color(0f, 0f, 0f, 0.32f), 8f);
        float y = r.y + 6;
        for (int i = 0; i < texts.Count; i++)
        {
            Ui.Label(new Rect(r.x + 14, y, r.width - 20, 22), texts[i], line, left[i] ? Ui.A(Ui.Dim, 0.85f) : Ui.A(Ui.Calm, 0.6f));
            y += 22;
        }
    }

    // 조준점 밑: 겨눈 잡무 자리
    void DrawChoreAim(float W, float H)
    {
        if (world == null || patrolOutside || ChoreBusy || eatOpen) return;
        string verb = world.ChoreAimVerb;
        if (verb == null) return;
        var st = Ui.St(15, true, TextAnchor.MiddleLeft, false, false);
        float w = Ui.Width(verb, st) + 62;
        var r = new Rect(W / 2 - w / 2, H / 2 + 54, w, 30);
        Ui.Box(r, new Color(0f, 0f, 0f, 0.62f), 15f);
        Ui.Outline(r, Ui.A(Ui.Calm, 0.6f), 1f, 15f);
        Ui.Key(r.x + 10, r.y + 4, "F");
        Ui.Label(new Rect(r.x + 40, r.y, w - 44, r.height), verb, st, Ui.Calm);
    }

    void DrawChoreWork(float W)
    {
        if (choreRun == null) return;
        var step = choreRun.steps[choreStep];
        ErrandPanel(W, choreRun.data.label, string.IsNullOrEmpty(step.busy) ? step.label : step.busy, ChoreProgress);
    }

    // 폐기 삼각김밥: 포장지 라벨을 보고 먹을지 정한다
    void DrawEatWaste(float W, float H)
    {
        if (!eatOpen) return;
        var r = new Rect(W / 2 - 230, 150, 460, 250);
        Ui.Panel(r, 10f);
        Ui.Label(new Rect(r.x + 24, r.y + 18, 400, 20), Lang.T("폐기 삼각김밥"), Ui.St(14, true, TextAnchor.MiddleLeft, false, false), Ui.Accent);
        Ui.Label(new Rect(r.x + 24, r.y + 42, 412, 40), Lang.T("등록을 마쳤다. 하나는 먹어도 된다고 배웠다."), Ui.St(16, false, TextAnchor.UpperLeft, false, true), Ui.Text);
        // 포장지 라벨
        var lab = new Rect(r.x + 24, r.y + 84, 412, 80);
        Ui.Box(lab, new Color(0.97f, 0.96f, 0.92f), 6f);
        Ui.Box(new Rect(lab.x, lab.y, 8, lab.height), new Color(0.85f, 0.2f, 0.16f), new Vector4(6f, 0f, 0f, 6f));
        Ui.Label(new Rect(lab.x + 22, lab.y + 10, 300, 22), Lang.T("참치마요 삼각김밥  1,500원"), Ui.St(16, true, TextAnchor.MiddleLeft, false, false), Ui.Ink);
        Ui.Label(new Rect(lab.x + 22, lab.y + 42, 120, 22), Lang.T("유통기한"), Ui.St(14, false, TextAnchor.MiddleLeft, false, false), Ui.InkSoft);
        Ui.Label(new Rect(lab.x + 110, lab.y + 40, 290, 26), WasteLabel(), Ui.St(18, true, TextAnchor.MiddleLeft, false, false), Ui.Ink);
        float bw = (r.width - 48 - 12) / 2f;
        if (Ui.Button(new Rect(r.x + 24, r.yMax - 66, bw, 46), Lang.T("먹는다"), Ui.Look.Primary)) EatWaste(true);
        if (Ui.Button(new Rect(r.x + 24 + bw + 12, r.yMax - 66, bw, 46), Lang.T("버린다"), Ui.Look.Secondary)) EatWaste(false);
    }
}
