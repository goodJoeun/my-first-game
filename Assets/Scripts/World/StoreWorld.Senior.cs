using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 전 타임 알바 하은 (GameController.Senior.cs). 1~3일차 출근하면 계산대 건너편 손님 자리에 서서 인수인계 말을 하고,
// 말이 끝나면 손님처럼 문으로 걸어 나간다(발소리·젖은 발자국도 사람 손님과 같다).
// 1일차 출근길에는 유리문 너머 계산대 안(내 자리)에 서 있다 (StoreWorld.Commute.cs, CommuteDay.senior).
// 모습은 6일차에 오는 가짜와 같은 모델(Characters/haeun)이다.
public partial class StoreWorld
{
    GameObject senior;

    public bool SeniorHere { get { return senior != null; } }

    public void ShowSenior(EventData look)
    {
        HideSenior();
        if (look == null) return;
        senior = BuildCustomer(look);
        senior.name = "Senior_Haeun";
        senior.transform.SetPositionAndRotation(StoreLayout.CounterSpot, Quaternion.LookRotation(Vector3.back));   // 계산대 너머 나를 본다
        paces[senior.transform] = PaceOf(look);
        walkerSteps[senior.transform] = StepRole(look);
        foreach (var r in senior.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
        var w = senior.GetComponentInChildren<ProceduralWalk>();
        var cam = Camera.main;
        if (w != null && cam != null) w.lookAt = cam.transform.position;
    }

    // 말이 끝났다: 돌아서서 문으로 나간다. 다음 손님이 와도 걸어 나가던 사람처럼 지나간다(leavers).
    public void SeniorLeaves()
    {
        if (senior == null) return;
        var c = senior;
        senior = null;
        StartCoroutine(SeniorWalkOut(c));
    }

    IEnumerator SeniorWalkOut(GameObject c)
    {
        leavers.Add(c);
        var w = c.GetComponentInChildren<ProceduralWalk>();
        if (w != null) w.lookAt = null;
        yield return new WaitForSeconds(0.35f);
        if (c == null) yield break;
        var prints = StartCoroutine(LeaveFootprints(c.transform, false));
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        float speed = Pace(c.transform);
        var exit = ExitRoute();
        yield return Walk(c.transform, doorOutside.position, speed, false, exit.Count > 0 ? exit[0] : (Vector3?)null);
        if (prints != null) StopCoroutine(prints);
        for (int i = 0; i < exit.Count; i++)
        {
            if (c == null) yield break;
            yield return Walk(c.transform, exit[i], speed, false, i + 1 < exit.Count ? exit[i + 1] : (Vector3?)null);
        }
        leavers.Remove(c);
        if (c != null) { modelWalkers.Remove(c.transform); Destroy(c); }
    }

    void HideSenior()
    {
        if (senior == null) return;
        modelWalkers.Remove(senior.transform);
        Destroy(senior);
        senior = null;
    }

    // 1일차 출근길: 유리문 너머 계산대 안에 하은이 서 있다 (문 쪽을 본다)
    void PlaceSeniorBehindCounter(EventData look)
    {
        if (look == null) return;
        var root = BuildCustomer(look);
        root.name = "Commute_Senior";
        var at = clerk != null ? new Vector3(clerk.position.x + 0.35f, 0, clerk.position.z) : new Vector3(0.35f, 0, -0.9f);
        root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 8f, 0));
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
        commuteObjects.Add(root);
        commuteRoutines.Add(StartCoroutine(SeniorWatchesDoor(root.transform)));
    }

    // 계산대 안에서 휴대폰을 보다가, 문 가까이 오면 고개를 든다
    IEnumerator SeniorWatchesDoor(Transform t)
    {
        while (t != null)
        {
            var w = t.GetComponentInChildren<ProceduralWalk>();
            var cam = Camera.main;
            if (w != null && cam != null)
            {
                bool near = (Flat(cam.transform.position) - Flat(t.position)).magnitude < 13f;
                w.lookAt = near ? cam.transform.position : t.position + t.forward * 0.5f + Vector3.up * 1.05f;   // 손에 든 휴대폰 쪽
            }
            yield return null;
        }
    }
}
