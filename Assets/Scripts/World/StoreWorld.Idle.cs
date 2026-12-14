using System.Collections;
using UnityEngine;
using static SynthClips;

// 그냥 둔 손님이 재촉한다 (GameController.Idle.cs). 사람과 괴물이 똑같이 한다: 판별 단서가 아니다.
public partial class StoreWorld
{
    public const int WaitCough = 0, WaitTap = 1, WaitClock = 2, WaitDoor = 3;

    public void CustomerWaits(int kind)
    {
        if (customer == null) return;
        var c = customer;
        var head = c.transform.position + Vector3.up * 1.5f;
        if (kind == WaitCough) { Mix.At(Cough(), head, 0.5f); StartCoroutine(Stomp(c.transform)); }
        else if (kind == WaitTap) StartCoroutine(TapCounter(c));
        else StartCoroutine(GlanceAt(c, kind == WaitClock ? new Vector3(0f, 2.6f, StoreLayout.FrontZ) : StoreLayout.DoorOutside + Vector3.up * 1.4f));
    }

    // 손끝으로 계산대를 두드린다
    IEnumerator TapCounter(GameObject c)
    {
        var at = c.transform.position + c.transform.forward * 0.42f + Vector3.up * 1.0f;
        for (int i = 0; i < 4 && c != null && c == customer; i++)
        {
            PlayAt(BoxTick(), at, 0.5f);
            yield return new WaitForSeconds(i == 1 ? 0.42f : 0.2f);
        }
    }

    // 잠깐 다른 곳을 보고 다시 나를 본다
    IEnumerator GlanceAt(GameObject c, Vector3 at)
    {
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (body == null) yield break;
        body.lookAt = at;
        yield return new WaitForSeconds(1.6f);
        if (c == null || c != customer) yield break;   // 그사이 판단을 받고 나간다
        body.lookAt = null;   // 다시 나를 본다 (lookTarget 이 내 눈을 따라온다)
        var eye = Camera.main;
        if (body.lookTarget == null && eye != null) body.lookTarget = eye.transform;
    }

    // 유리문 밖의 것이 다시 두드린다
    public void DoorFigureKnocks(int times)
    {
        if (doorFigure != null) StartCoroutine(KnockAgain(times));
    }

    // 순찰 중 한자리에 가만히 서 있다: 먼 데서 무언가 떨어진다 (보러 오라고)
    public bool LureThud()
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null) return false;
        var eye = cam.transform.position;
        Vector3[] spots = outsideMode
            ? new[] { StoreLayout.DoorOutside + new Vector3(7.5f, 0.2f, 0.6f), StoreLayout.DoorOutside + new Vector3(-7.5f, 0.2f, 0.6f), StoreLayout.DoorOutside + new Vector3(2.5f, 0.2f, 7f) }
            : new[] { new Vector3(StoreLayout.LeftAisleX, 0.3f, 7.6f), new Vector3(StoreLayout.RightAisleX, 0.3f, 7.8f), new Vector3(StoreLayout.LeftAisleX, 0.3f, 2.2f), new Vector3(StoreLayout.RightAisleX, 0.3f, 2.4f) };
        var far = spots[0];
        foreach (var s in spots) if (Flat(eye, s) > Flat(eye, far)) far = s;
        ScareSound(far, GoodsThud(), 0.9f, 3f, 30f);
        Gaze(far, 0.9f);
        LastScareNote = "lure @" + far.ToString("F1");
        return true;
    }

    // 그래도 서 있으면 발소리가 등 뒤로 다가와 바로 뒤에서 멎고, 숨소리가 한 번 난다. 보이는 것은 없다
    public bool StepsBehindMe()
    {
        var cam = Camera.main;
        if (cam == null || storeRoot == null) return false;
        var eye = cam.transform.position;
        // 등 뒤에서 되도록 곧장, 벽 너머가 아닌 쪽으로 6m 떨어진 곳에서 온다
        var back = -cam.transform.forward;
        back.y = 0f;
        back.Normalize();
        var from = Vector3.zero;
        float best = -1f;
        for (int i = 0; i < 9; i++)
        {
            float turn = (i + 1) / 2 * 20f * (i % 2 == 0 ? 1f : -1f);
            var dir = Quaternion.Euler(0f, turn, 0f) * back;
            float d = 6.5f;
            while (d > 1.5f && !Walkable(eye + dir * d)) d -= 0.5f;
            if (d - Mathf.Abs(turn) * 0.01f > best) { best = d - Mathf.Abs(turn) * 0.01f; from = dir * d; }
        }
        if (best < 2f) return false;
        Run(StepsCome(eye, from));
        LastScareNote = "steps_behind from " + from.magnitude.ToString("F1") + "m";
        return true;
    }

    bool Walkable(Vector3 p)
    {

        if (outsideMode || commuteStage != CommuteStage.Off) return OutsideLayout.Walkable(p);
        return Mathf.Abs(p.x) < StoreLayout.HalfWidth - 0.3f && p.z > StoreLayout.BackZ + 0.3f && p.z < StoreLayout.FrontZ - 0.3f;
    }

    IEnumerator StepsCome(Vector3 eye, Vector3 from)
    {
        float dist = from.magnitude;
        var dir = from / dist;
        for (float d = dist; d > 0.75f; d -= 0.62f)
        {
            ScareSound(new Vector3(eye.x, 0.05f, eye.z) + dir * d, Step("slippers", 11), Mathf.Lerp(0.85f, 0.4f, d / dist), 1.2f, 16f).pitch = Random.Range(0.94f, 1.04f);
            yield return new WaitForSeconds(Mathf.Lerp(0.5f, 0.72f, d / dist));
        }
        yield return new WaitForSeconds(0.9f);
        ScareSound(eye + dir * 0.4f, BreathClip(), 0.5f, 0.35f, 5f).spatialBlend = 0.85f;
        yield return new WaitForSeconds(0.5f);
        Gaze(eye + dir * 2.5f - Vector3.up * 0.15f, 1.2f);   // 돌아본다: 아무도 없다
        yield return new WaitForSeconds(1.7f);
    }

    IEnumerator KnockAgain(int times)
    {
        for (int i = 0; i < times && doorFigure != null; i++)
        {
            ScareSound(doorFigure.transform.position + new Vector3(0f, 1.35f, -0.35f), GlassKnockClip(), 0.8f, 2.5f, 30f).pitch = 1f - 0.05f * i;
            yield return new WaitForSeconds(GlassKnockClip().length + 0.12f);
        }
    }
}
