using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using static SynthClips;

// 윤 간호사 실종 (GameController.Police.cs). 12-07
//  - FollowLeaving: 진짜 윤 간호사가 마지막으로 다녀간 밤. 그녀가 나가 인도를 따라 가면, 조금 뒤 어두운 사람이 반대쪽 유리 끝에서 나와
//    유리 앞을 지나 그녀가 간 쪽으로 걷는다 (어둡게 칠한 손님 모델, Figure. 길 건너편은 계산대에서 깜깜해서 안 보인다).
//  - 경찰은 둘러보지 않고 곧장 계산대로 온다 (Enter 의 경로). PoliceLook: 문답 중에 창고 문을 한참 본다.
//  - ResolvePolice: 나가서 출입문 오른쪽 유리 앞에 서서 실종 전단을 붙이고, 어깨의 무전기가 지직거린 뒤 길을 따라 간다.
//  - ShowYoonPoster: 그 전단. 유리 바깥면에 인쇄면, 안쪽에서는 종이 너머로 비친 뒤집힌 얼굴이 어둡게 보인다 (StoreFront 의 포스터와 같다).
//    6·7일차에는 하루 시작부터 붙어 있고, 7일차 출근길 전단에도 그녀가 있다 (PlacePosters).
public partial class StoreWorld
{
    public string YoonPoster;   // "missing_yoon_3"·"missing_yoon_4" (마지막으로 온 날). GameController 가 날마다 정한다. 실종 전이면 null
    static readonly Vector3 YoonPosterAt = new Vector3(1.2f, 1.45f, StoreLayout.FrontZ);   // 출입문 오른쪽 틀(x 0.75) 옆. 파라솔 탁자·행사 포스터를 피한다
    const float YoonPosterW = 0.3f, YoonPosterH = 0.42f;
    static readonly Vector3 PolicePostSpot = new Vector3(1.2f, 0, StoreLayout.FrontZ + 0.58f);   // 전단을 붙이며 서는 자리 (유리 바깥)
    static readonly Vector3 PoliceRound = new Vector3(1.15f, 0, StoreLayout.FrontZ + 1.65f);    // 열린 유리문(x 0.73, 문 앞 0.82m 까지) 끝을 돌아가는 자리. 곧장 가면 문짝을 뚫고 지나갔다 (12-13 봇)

    public void PoliceLook(bool on)
    {
        if (customer == null) return;
        var body = customer.GetComponentInChildren<ProceduralWalk>();
        var cam = Camera.main;
        if (body != null) body.lookAt = on ? StoreLayout.StorageDoor + Vector3.up * 0.45f : cam != null ? cam.transform.position : (Vector3?)null;   // 다 보면 다시 나를 본다
    }

    // 경찰은 둘러보지 않는다: 가운데 통로 왼쪽으로 살짝 비켜 곧장 계산대로 (똑바로 오면 진열대 끝에 걸린다, EntryRoute)
    static System.Collections.Generic.List<RouteStep> PoliceRoute()
    {
        var route = new System.Collections.Generic.List<RouteStep>();
        route.Add(new RouteStep { point = new Vector3(-0.72f, 0, Random.Range(4.0f, 4.6f)) });   // 12-14: 왼쪽 안쪽 곤돌라 면(x -1.1) 앞
        return route;
    }

    void ResolvePolice()
    {
        var c = customer;
        customer = null;
        if (c == null) return;
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (body != null) body.lookAt = null;
        leavers.Add(c);
        StartCoroutine(PoliceLeave(c));
    }

    IEnumerator PoliceLeave(GameObject c)
    {
        float speed = Pace(c.transform);
        var prints = StartCoroutine(LeaveFootprints(c.transform, false));
        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        yield return Walk(c.transform, doorOutside.position, speed, false, PoliceRound);
        if (prints != null) StopCoroutine(prints);
        if (c == null) yield break;
        yield return Walk(c.transform, PoliceRound, speed * 0.9f, false, PolicePostSpot);
        if (c == null) yield break;
        yield return Walk(c.transform, PolicePostSpot, speed * 0.8f, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, PolicePostSpot + Vector3.back * 2f);   // 유리를 보고 선다
        yield return new WaitForSeconds(1.1f);
        ShowYoonPoster();
        yield return new WaitForSeconds(0.6f);
        if (c == null) yield break;
        // 어깨의 무전기가 지직거린다 (여자 목소리는 글로만: GameController.PoliceReaction)
        var radio = ScareSound(c.transform.position + Vector3.up * 1.45f, StaticClip(), 0.6f, 1f, 14f, false, false);   // 무전기: 놀람이 아니라 바탕을 죽이지 않는다
        radio.transform.SetParent(c.transform, true);
        yield return new WaitForSeconds(1.8f);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, PoliceRound);
        if (c == null) yield break;
        yield return Walk(c.transform, PoliceRound, speed, false);   // 문짝을 다 벗어난 다음 길로
        if (c == null) yield break;
        yield return WalkOut(c, speed, null, false);
    }

    // 출입문 옆 유리의 실종 전단 (dayObjects: 날이 바뀌면 지우고, 6·7일차는 GameController 가 다시 붙인다)
    public void ShowYoonPoster()
    {
        if (string.IsNullOrEmpty(YoonPoster) || storeRoot == null) return;
        foreach (var o in dayObjects) if (o != null && o.name.StartsWith("Glass_Poster_Yoon")) return;   // 이미 붙어 있다
        var front = PosterMaterial(YoonPoster);
        if (front == null) return;
        // 안에서 보면 흰 뒷면이다: 거울상 글씨가 아니라 앞면이 옅게 비치는 종이와 네 귀의 테이프 (PLAN_REVIEW O7, Tools/story/review_art.py)
        var back = new Material(front);
        var paper = Resources.Load<Texture2D>("Posters/flyer_back");
        if (paper != null) { if (back.HasProperty("_BaseMap")) back.SetTexture("_BaseMap", paper); back.mainTexture = paper; }
        if (back.HasProperty("_BaseColor")) back.SetColor("_BaseColor", paper != null ? new Color(0.80f, 0.80f, 0.78f) : new Color(0.5f, 0.49f, 0.46f));
        var at = YoonPosterAt;
        dayObjects.Add(PosterQuad("Glass_Poster_Yoon", new Vector3(at.x, at.y, at.z + 0.072f), Quaternion.Euler(0, 180f, 2.5f), new Vector3(YoonPosterW, YoonPosterH, 1f), front));
        dayObjects.Add(PosterQuad("Glass_Poster_YoonBack", new Vector3(at.x, at.y, at.z + 0.028f), Quaternion.Euler(0, 0, -2.5f), new Vector3(-YoonPosterW, YoonPosterH, 1f), back));
    }

    GameObject PosterQuad(string name, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
    {
        var q = FlatQuad(name, storeRoot, m);
        q.transform.SetPositionAndRotation(pos, rot);
        q.transform.localScale = scale;
        return q;
    }

    // 진짜 윤 간호사의 마지막 방문: Resolve 전에 부른다 (계산대 앞 손님이 그녀다)
    public void FollowLeaving()
    {
        if (customer == null || storeRoot == null) return;
        StartCoroutine(Follow(customer.transform));
    }

    IEnumerator Follow(Transform her)
    {
        // 그녀가 문을 나서 어느 쪽으로 가는지 보일 때까지 기다린다 (1~4일차 손님은 길을 건너지 않고 앞 인도로 간다: ApproachRoute)
        // 유리 가까이(파라솔 탁자 바로 바깥): 매장 불빛이 닿는 곳이라 계산대에서 보인다. 그 너머 인도·길은 깜깜하다.
        float dir = 0f, waited = 0f, lane = 12.15f;
        while (waited < 30f && her != null)
        {
            waited += Time.deltaTime;
            var p = her.position;
            if (p.z > StoreLayout.FrontZ + 1.4f && Mathf.Abs(p.x) > 1.4f) { dir = Mathf.Sign(p.x); break; }
            yield return null;
        }
        if (dir == 0f) yield break;
        yield return new WaitForSeconds(Random.Range(1.2f, 2.0f));
        // 반대쪽 유리 끝 너머(계산대에서 안 보이는 곳)에서 나와, 유리 앞 인도를 지나 그녀가 간 쪽으로 걷는다.
        // 그녀보다 조금 빠르다. 그녀가 사라진 곳을 지나 길 끝에서 사라진다.
        var fig = Figure(transform, new Vector3(-dir * 9.2f, 0, lane), dir > 0 ? 90f : -90f, new Color(0.46f, 0.46f, 0.49f), 0);   // 얼굴을 알아볼 수 없게 어둡게, 하지만 검은 유리에 묻히지 않게 (0.3 은 계산대에서 거의 안 보였다)
        leavers.Add(fig.gameObject);   // 순찰을 나가거나 날이 바뀌면 지운다 (ClearLeavers)
        var walk = fig.GetComponentInChildren<ProceduralWalk>();
        if (walk != null) walk.FootDown += left => { if (fig != null) PlayFoot("plain", walk.StrikePoint(left), 0.3f); };
        float speed = 1.2f, end = dir * 12f;
        while (fig != null && (dir > 0 ? fig.position.x < end : fig.position.x > end))
        {
            float dt = Time.deltaTime;
            speed = Mathf.MoveTowards(speed, 1.5f, dt * 0.6f);
            fig.position += new Vector3(dir * speed * dt, 0, 0);
            if (walk != null)
            {
                walk.speed = speed;
                walk.lookAt = her != null ? her.position + Vector3.up * 1.5f : fig.position + new Vector3(dir * 4f, 1.5f, 0);
                walk.Step(dt, Time.time);
            }
            yield return null;
        }
        if (fig != null) { leavers.Remove(fig.gameObject); Destroy(fig.gameObject); }
    }
}
