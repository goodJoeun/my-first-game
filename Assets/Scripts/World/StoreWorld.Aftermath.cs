using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 오판의 결과: 잘못 판단하면 그 자리에서, 그리고 다음 날 돌아온다. 판별 단서가 아니라 결과를 보여 주는 연출이다.
//   괴물에게 계산해 줌 → 나가다 통로에서 멈춰 돌아본다 (LeaveLookingBack). 다음 날엔 손님 뒤 통로에 서 있다 (SetLurkers).
//   괴물을 벨 없이 돌려보냄 → 다음 날 유리문 밖에 와서 문을 열어 달라고 한다 (ShowDoorFigure / ResolveDoorFigure).
//   위험도 10 → 정전 뒤 형광등이 번쩍일 때 계산대 앞에 서 있다 (BadEndScene).
public partial class StoreWorld
{
    readonly List<EventData> lurkers = new List<EventData>();   // 어제 계산해 준 괴물들
    GameObject lurker, doorFigure;
    int lurkCount;
    // 손님 어깨 너머로 보이는 자리 (가운데 통로, 올 때마다 가까워진다). 오른쪽 위는 관찰 패널이 가려서 주로 왼쪽.
    static readonly Vector3[] LurkSpots = { new Vector3(-1.9f, 0, 8.9f), new Vector3(1.75f, 0, 6.4f), new Vector3(-1.7f, 0, 4.2f) };

    public void SetLurkers(List<EventData> served)
    {
        lurkers.Clear();
        if (served != null) lurkers.AddRange(served);
        lurkCount = 0;
    }

    // 손님 모델 하나를 세워 둔다: 계산대 쪽을 보고 가만히 서 있다. 하루가 끝나면 사라진다 (dayObjects).
    GameObject Stand(EventData src, Vector3 pos, bool hideFromCctv)
    {
        var go = BuildCustomer(src);
        go.name = "Aftermath_" + src.id;
        go.transform.position = pos;
        Face(go.transform, counterSpot.position);
        SetSpeed(go.transform, 0f);
        var body = go.GetComponentInChildren<ProceduralWalk>();
        if (body != null && Camera.main != null) body.lookAt = Camera.main.transform.position;
        if (hideFromCctv) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.gameObject.layer = HiddenFromCctvLayer;
        dayObjects.Add(go);
        return go;
    }

    void Remove(ref GameObject o)
    {
        if (o != null) { dayObjects.Remove(o); Destroy(o); }
        o = null;
    }

    void PauseHums(bool pause)
    {
        foreach (var h in hums)
        {
            if (h == null) continue;
            if (pause) h.Pause(); else h.UnPause();
        }
    }

    // ------------------------------------------------------------ 어제 들여보낸 것

    // 손님이 올 때마다 부른다 (BeginEvent). 손님 둘에 한 번, 손님이 계산대 앞에 선 뒤 불이 한 번 깜빡이면 통로에 서 있다.
    void BeginLurk()
    {
        Remove(ref lurker);
        if (lurkers.Count == 0 || customer == null) return;
        int n = lurkCount++;
        if (n % 2 == 1) return;
        StartCoroutine(Lurk(customer, lurkers[(n / 2) % lurkers.Count], LurkSpots[Mathf.Min(n / 2, LurkSpots.Length - 1)]));
    }

    IEnumerator Lurk(GameObject c, EventData src, Vector3 spot)
    {
        while (c != null && c == customer && !CustomerArrived) yield return null;
        yield return new WaitForSeconds(Random.Range(2.5f, 5f));
        if (c == null || c != customer || blackout || patrolling) yield break;
        SetLights(0.05f);
        yield return new WaitForSeconds(0.1f);
        if (blackout) yield break;
        if (c != null && c == customer) lurker = Stand(src, spot, true);   // CCTV 에는 비치지 않는다
        SetLights(1f);
    }

    // ------------------------------------------------------------ 어제 돌려보낸 것

    // 유리문 바로 밖에 서서 이쪽을 본다.
    public void ShowDoorFigure(EventData src)
    {
        Remove(ref doorFigure);
        if (src == null) return;
        doorFigure = Stand(src, new Vector3(Random.Range(-0.25f, 0.25f), 0, StoreLayout.FrontZ + 0.45f), false);
    }

    // opened: 문을 열어 줬다 → 불이 꺼졌다 켜지면 매장 안에 서 있고, 한 번 더 깜빡이면 없다.
    // 모른 척하면 그 자리에 남아 하루 내내 지켜본다.
    public void ResolveDoorFigure(bool opened)
    {
        var f = doorFigure;
        doorFigure = null;
        if (f != null && opened) StartCoroutine(Invited(f));
    }

    IEnumerator Invited(GameObject f)
    {
        PlayOnce(chime);
        yield return new WaitForSeconds(0.6f);
        if (blackout) yield break;
        PauseHums(true);
        SetLights(0f);
        yield return new WaitForSeconds(0.8f);
        if (blackout) yield break;
        if (f != null)
        {
            f.transform.position = new Vector3(-0.9f, 0, 4.4f);
            Face(f.transform, counterSpot.position);
        }
        SetLights(1f);
        yield return new WaitForSeconds(1.2f);
        if (blackout) yield break;
        SetLights(0f);
        yield return new WaitForSeconds(0.25f);
        if (f != null) { dayObjects.Remove(f); Destroy(f); }
        if (blackout) yield break;
        SetLights(1f);
        PauseHums(false);
    }

    // ------------------------------------------------------------ 괴물에게 계산해 줬다

    // 물건을 챙겨 나가다 가운데 통로에서 멈춘다. 매장 소리가 끊기고 불이 가라앉은 채, 천천히 돌아서 이쪽을 본다.
    IEnumerator LeaveLookingBack(float speed, bool takes)
    {
        var c = customer;
        customer = null;
        if (c == null) yield break;
        leavers.Add(c);
        yield return TakeAll(c, takes);   // 산 물건과 계산대에 내려놓은 소품 (StoreWorld.Props.cs)
        if (c == null) yield break;
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        yield return Walk(c.transform, new Vector3(Random.Range(-0.5f, 0.5f), 0, Random.Range(4.2f, 5.6f)), speed, false);
        if (c == null) yield break;

        bool dimmed = !blackout && !patrolling;
        if (dimmed) { PauseHums(true); SetLights(0.45f); }
        yield return new WaitForSeconds(0.7f);
        var eye = Camera.main != null ? Camera.main.transform.position : counterSpot.position;
        var body = c != null ? c.GetComponentInChildren<ProceduralWalk>() : null;
        if (c != null) yield return FaceSlow(c.transform, new Vector3(eye.x, 0, eye.z));
        if (body != null) body.lookAt = eye;
        yield return new WaitForSeconds(1.9f);
        if (dimmed && !blackout)
        {
            SetLights(0f);
            yield return new WaitForSeconds(0.15f);
            if (!blackout) { SetLights(1f); PauseHums(false); }
        }
        if (c == null) yield break;   // 순찰을 나가면 치워진다 (ClearLeavers)
        if (body != null) { body.lookAt = null; body.lookTarget = null; }
        yield return FaceSlow(c.transform, doorOutside.position);
        var exit = ExitRoute();
        if (c != null) yield return Walk(c.transform, doorOutside.position, speed, false, exit.Count > 0 ? exit[0] : (Vector3?)null);
        for (int i = 0; i < exit.Count && c != null; i++)
            yield return Walk(c.transform, exit[i], speed, false, i + 1 < exit.Count ? exit[i + 1] : (Vector3?)null);
        leavers.Remove(c);
        if (c != null) Destroy(c);
    }

    // ------------------------------------------------------------ 배드 엔딩

    // 정전 뒤: 형광등이 한 번 번쩍이면 계산대 바로 앞에 하나, 또 번쩍이면 그 뒤에 둘이 더 서 있다.
    IEnumerator BadEndScene()
    {
        yield return new WaitForSeconds(1.4f);
        var root = new GameObject("BadEnd");
        dayObjects.Add(root);
        var dark = new Color(0.16f, 0.17f, 0.2f);
        Figure(root.transform, new Vector3(0.05f, 0, counterSpot.position.z - 0.18f), 180f, dark, 0);
        yield return Flash(0.22f);
        yield return new WaitForSeconds(0.85f);
        Figure(root.transform, new Vector3(-1.5f, 0, 1.9f), 165f, dark, 0);
        Figure(root.transform, new Vector3(1.45f, 0, 2.3f), 195f, dark, 0);
        yield return Flash(0.12f);
    }

    IEnumerator Flash(float seconds)
    {
        SetLights(0.6f);
        yield return new WaitForSeconds(seconds);
        SetLights(0f);
    }
}
