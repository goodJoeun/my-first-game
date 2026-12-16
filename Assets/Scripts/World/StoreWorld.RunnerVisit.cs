using System.Collections;
using UnityEngine;
using static SynthClips;

// 달려오던 것이 손님으로 온다 (12-16 사용자: "야외 순찰하다가 달려오는 장면이 있는데, 그 다음 손님이 그 괴물이었다는 컨셉으로 …
// 계산대에서 '아까는 많이 놀랐죠. 순찰은 매일 하는건가요?' 이런식으로 물어본다던지").
// 바깥 순찰에서 '서 있는 사람'(out_figure)이 나에게 달려온 날(RunnerRan), 계산대로 돌아온 뒤 손님 하나를 보내고 조용한 틈에 (계산대 연출 runner_visit).
// 놀람·연출처럼 이상현상이 아니다: 물건도 사지 않고 판단할 것도 없다. 알아볼 단서는 넷 —
//  바깥의 그것과 같은 몸(모델, Figure 의 face), 같은 무거운 발소리(labor), 같은 숨(몰아쉰다), 같은 꺾인 고개.
//  1: 두 마디 묻고, 한참 나를 보다가 걸어 나간다.  2: 한 마디 더. 문을 나서자마자 어둠 속으로 그 걸음으로 달려간다.
public partial class StoreWorld
{
    public bool RunnerRan;                                   // 오늘 바깥에서 달려온 것이 있었다 (GameController 가 TakeRunnerRan 으로 가져간다)
    public bool TakeRunnerRan() { bool r = RunnerRan; RunnerRan = false; return r; }

    // 계산대 연출 중 손님의 말 (GameController.Screens 가 대화창에 띄운다). null 이면 대화창 없이
    [System.NonSerialized] public string CounterPieceSay;

    // 바깥에 세울 그 사람의 얼굴 (오늘의 모르는 손님 모습). 없으면 아무 얼굴
    string RunnerFace()
    {
        var e = UneaseVisitor;
        return e != null && e.appearance != null && ModelFor(e) != null ? e.appearance.face : null;
    }

    IEnumerator RunnerVisit(int level)
    {
        for (float w = 0f; w < 9f && LeaverInside(0.8f); w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(1.2f);
        var cam = Camera.main;
        var c = SpawnVisitor(new Vector3(-7.9f, 0f, 12f), true);
        if (c == null || cam == null) { CounterPieceAbort(); yield break; }
        walkerSteps[c.transform] = "labor";   // 바깥에서 달려오던 그 발소리
        var body = c.GetComponentInChildren<ProceduralWalk>();
        float roll = 14f;   // 걸어올 땐 조금, 계산대 앞에선 바깥에서 멈칫하던 그 각도로 (StoreWorld.OutsideFear stage 3 의 32°)
        System.Action pant = () => { if (body != null) { body.breath = 2.4f; body.headRoll = Mathf.MoveTowards(body.headRoll, roll, Time.deltaTime * 20f); } };
        pant();
        yield return VisitorEnters(c);
        if (c == null) { CounterPieceAbort(); yield break; }
        float pace = Pace(c.transform);
        yield return Walk(c.transform, new Vector3(-0.72f, 0f, 4.4f), pace, false, counterSpot.position);
        if (c == null) { CounterPieceAbort(); yield break; }
        pant();
        yield return Walk(c.transform, counterSpot.position, pace, false);
        if (c == null) { CounterPieceAbort(); yield break; }
        yield return FaceSlow(c.transform, counterSpot.position + counterSpot.forward);
        if (c == null) { CounterPieceAbort(); yield break; }
        if (body != null) { body.lookAt = null; body.lookTarget = cam.transform; }
        roll = 30f;
        LastScareNote = "counter_runner_visit@" + level;
        var breath = ScareSound(c.transform.position + Vector3.up * 1.5f, BreathClip(), 0.55f, 0.6f, 6f);
        breath.pitch = 0.85f;
        breath.transform.SetParent(c.transform, true);

        string[] lines = level >= 2
            ? new[] { Lang.T("(숨을 몰아쉰다) 아까는 많이 놀랐죠."), Lang.T("순찰은 매일 하는 건가요?"), Lang.T("내일도 그 길로 와요?") }
            : new[] { Lang.T("(숨을 몰아쉰다) 아까는 많이 놀랐죠."), Lang.T("순찰은 매일 하는 건가요?") };
        for (int i = 0; i < lines.Length && c != null; i++)
        {
            CounterPieceSay = lines[i];
            LastScareNote = "counter_runner_say" + i + "@" + level;
            for (float t = 0f; t < 1.2f + lines[i].Length * 0.09f && c != null; t += Time.deltaTime) { pant(); yield return null; }
        }
        CounterPieceSay = null;
        // 대답을 기다리듯 한참 나를 본다. 숨은 그대로다
        for (float t = 0f; t < 2.4f && c != null; t += Time.deltaTime) { pant(); yield return null; }
        if (c == null) { CounterPieceAbort(); yield break; }
        if (body != null) body.lookTarget = null;
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c != null)
        {
            if (level >= 2) StartCoroutine(RunOff(c, pace));   // 문을 나서자마자 달려간다 (바깥에서 나에게 달려오던 걸음)
            else StartCoroutine(WalkOut(c, pace));
        }
        for (float w = 0f; w < 12f && c != null && c.transform.position.z < StoreLayout.FrontZ + 1.2f; w += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(level >= 2 ? 2.4f : 1.4f);
        CounterPieceFinish(level >= 2
            ? Lang.T("…문을 나서자마자 어둠 속으로 달려갔다. 바깥에서 달려오던 그 걸음이었다.")
            : Lang.T("…아까 바깥에서 달려오던 것과 똑같이 숨을 몰아쉬고, 고개가 꺾여 있었다."));
    }

    // 문까지 걷고, 나가서는 왼쪽 어둠으로 달린다
    IEnumerator RunOff(GameObject c, float pace)
    {
        if (c == null) yield break;
        yield return Walk(c.transform, doorOutside.position, pace, false);
        if (c == null) yield break;
        PlayOnce(chime);
        var t = c.transform;
        var to = new Vector3(-9.5f, 0f, t.position.z + 1.2f);
        Face(t, to);
        yield return Walk(t, to, RunRules.RunnerSpeed, false);
        DropVisitor(c);
    }
}
