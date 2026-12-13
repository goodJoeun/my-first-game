using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 머무는 손님 (PLAN_NEXT 4단계, EventData.stay). 팔고 나면 바로 나가지 않고 매장 안팎에 남는다. 판단이 끝난 뒤라 단서가 아니다.
//  - ramen: 온수기에서 물을 붓고 그 앞에 서서 컵라면을 먹는다 (계산대에서 오른쪽으로 고개를 돌리면 보인다, 후루룩 소리).
//    다음 손님 RunRules.StayRamenCustomers 명이 끝나면 국물통에 버리고 나간다.
//  - parasol: 문밖 파라솔 탁자에 매장을 보고 앉아 술을 마신다 (앞 유리 너머로 보인다, 가끔 매장 안을 빤히 본다).
//    다음 손님 RunRules.StayParasolCustomers 명이 끝나면 비틀거리며 인도로 간다.
// 순찰을 나가거나 아침이 되면 먼저 사라진다 (ClearLeavers): 순찰의 '평소 모습'과 헷갈리지 않게.
public partial class StoreWorld
{
    class Stayer
    {
        public GameObject body;
        public string kind;
        public int left;          // 앞으로 끝나야 할 손님 수
        public float since;
        public bool settled, leaving;
        public Transform prop;    // 컵라면·소주병
    }

    readonly List<Stayer> stayers = new List<Stayer>();
    // 다음 괴물 손님 앞에 남은 사람 손님 수 (GameController 가 Resolve 바로 앞에 정한다). 머무는 손님은 그 전에 떠난다:
    // 12-12 (사용자: "괴물 손님이 온 경우, 다른 정상 손님이 들어와 있는데 공포스러운 장면이 나온다").
    public int HumansBeforeMonster = 99;
    const float StayMaxSec = 170f;    // 다음 손님이 늦어도 이만큼 지나면 간다

    // 봇·검사용
    public int StayersPresent { get { int n = 0; foreach (var s in stayers) if (s.body != null) n++; return n; } }
    public string StayerState(int i)
    {
        if (i < 0 || i >= stayers.Count || stayers[i].body == null) return null;
        var s = stayers[i];
        return s.kind + (s.leaving ? " leaving" : s.settled ? " settled" : " going") + " left=" + s.left + " at=" + s.body.transform.position.ToString("F2");
    }
    public Transform StayerBody(string kind)
    {
        foreach (var s in stayers) if (s.body != null && s.kind == kind) return s.body.transform;
        return null;
    }

    static string StayKind(EventData e)
    {
        return e != null && e.truth == "human" && System.Array.IndexOf(RunRules.StayKinds, e.stay) >= 0 ? e.stay : null;
    }

    // Resolve 에서: 판매한 사람 손님이 머문다. 못 머물면(파라솔 탁자가 없는 옛 장면 등) false.
    bool TryStay(EventData e, bool takes, Coroutine prints)
    {
        string kind = StayKind(e);
        if (kind == null || customer == null || !takes) return false;
        if (kind == "parasol" && FindParasol() == null) return false;
        if (HumansBeforeMonster <= 0) return false;   // 바로 다음이 괴물 손님이면 머물지 않고 나간다
        if (prints != null) StopCoroutine(prints);   // 머무는 손님의 발자국은 다음 손님 발자국 단서와 섞이지 않게 찍지 않는다
        var s = new Stayer
        {
            body = customer,
            kind = kind,
            left = Mathf.Min(kind == "ramen" ? RunRules.StayRamenCustomers : RunRules.StayParasolCustomers, HumansBeforeMonster),
            since = Time.time,
        };
        customer = null;
        stayers.Add(s);
        StartCoroutine(kind == "ramen" ? StayRamen(s) : StayParasol(s));
        return true;
    }

    // 다음 손님 판단이 끝날 때마다 (Resolve 맨 앞)
    void TickStayers()
    {
        foreach (var s in stayers) if (s.settled && s.left > 0) s.left--;
    }

    void ClearStayers()
    {
        foreach (var s in stayers)
        {
            if (s.prop != null) Destroy(s.prop.gameObject);
            if (s.body != null) Destroy(s.body);
        }
        stayers.Clear();
        TidyParasol();
    }

    // 파라솔 의자: 앉을 때 빼고, 일어날 때 빼 둔 채로 간다. 순찰을 나가거나 다음 사람이 앉기 전에 제자리로 (TidyParasol)
    Transform seatChair;
    Vector3 seatChairHome;
    readonly List<GameObject> parasolLeft = new List<GameObject>();   // 탁자에 두고 간 것

    void TidyParasol()
    {
        if (seatChair != null) seatChair.position = seatChairHome;
        seatChair = null;
        foreach (var o in parasolLeft) if (o != null) Destroy(o);
        parasolLeft.Clear();
    }

    Transform FindSeatChair()
    {
        Transform best = null;
        float near = 0.4f;
        foreach (var t in storeRoot.GetComponentsInChildren<Transform>())
        {
            if (t.name != "Prop_ParasolChair") continue;
            float d = Flat(t.position, OutsideLayout.ParasolSeat);
            if (d < near) { near = d; best = t; }
        }
        return best;
    }

    // 의자를 옮긴다 (z 만). hand 가 있으면 등받이를 쥐고 끈다
    IEnumerator SlideChair(float toZ, float dur, ProceduralWalk w = null, bool left = false, float side = -1f)
    {
        if (seatChair == null) yield break;
        var p0 = seatChair.position;
        for (float s = 0f; s < dur && seatChair != null; s += Time.deltaTime)
        {
            seatChair.position = new Vector3(p0.x, p0.y, Mathf.Lerp(p0.z, toZ, Mathf.SmoothStep(0f, 1f, s / dur)));
            if (w != null) w.Reach(left, ChairGrip(side), 0.05f);
            yield return null;
        }
        if (seatChair != null) seatChair.position = new Vector3(p0.x, p0.y, toZ);
    }

    Vector3 ChairGrip(float side = -1f) { return new Vector3(seatChairHome.x + 0.19f * side, 0.80f, seatChair.position.z + 0.25f); }   // 등받이 위 모서리 (side -1 이면 문 쪽)

    // 들고 온 것을 탁자에 내려놓는다. 소주병이 있으면 그것을 돌려준다 (마실 병)
    IEnumerator GoodsToTable(GameObject c, ProceduralWalk w, Vector3 table)
    {
        tableBottle = null;
        int n = 0;
        foreach (bool left in new[] { false, true })
        {
            var g = Find(c.transform, w.ItemIn(left));
            if (g == null) continue;
            var spot = table + new Vector3(-0.24f + 0.15f * n, 0.727f, 0.14f + 0.07f * n);
            n++;
            w.lookAt = spot;
            yield return Reach(w, left, spot + Vector3.up * (g.h * 0.5f + 0.06f), 0.5f, 0.12f);
            if (c == null) yield break;
            yield return Reach(w, left, spot + Vector3.up * g.h * 0.5f, 0.25f, 0.06f);
            if (c == null) yield break;
            w.Release(left);
            List<Goods> l;
            if (carrying.TryGetValue(c.transform, out l)) l.Remove(g);
            if (g.t == null) continue;
            g.t.SetParent(transform, true);
            g.t.SetPositionAndRotation(spot, Quaternion.Euler(0, 170f, 0));
            parasolLeft.Add(g.t.gameObject);
            PlayAt(Clink(), spot, 0.2f);
            if (g.id == "soju" && tableBottle == null) tableBottle = g.t;
            w.SetPose(left, ProceduralWalk.Pose.Free, 0.3f);
        }
    }
    Transform tableBottle;

    Transform FindParasol()
    {
        if (storeRoot == null) return null;
        var o = storeRoot.Find("Outside/Parasol");
        return o;
    }

    bool StayOver(Stayer s) { return s.left <= 0 || Time.time - s.since > StayMaxSec; }

    // ------------------------------------------------------------ 컵라면

    IEnumerator StayRamen(Stayer s)
    {
        var c = s.body;
        yield return TakeAll(c, true);   // 산 물건과 계산대에 내려놓은 소품 (StoreWorld.Props.cs)
        if (c == null) yield break;
        var w = c.GetComponentInChildren<ProceduralWalk>();
        var hw = StoreLayout.HotwaterStation;
        var tapStand = new Vector3(hw.x + 0.58f, 0, hw.z + 0.80f);
        var eatStand = new Vector3(hw.x - 0.30f, 0, hw.z + 0.80f);
        var tray = new Vector3(hw.x + 0.58f, 0.945f, hw.z + 0.15f);
        var cupAt = new Vector3(hw.x - 0.30f, 0.90f, hw.z + 0.20f);
        float speed = Pace(c.transform) * 0.85f;

        yield return FaceSlow(c.transform, tapStand);
        if (c == null) yield break;
        yield return Walk(c.transform, tapStand, speed, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, tapStand + Vector3.back);
        if (c == null) yield break;

        // 산 것은 봉투에 넣은 셈 치고, 컵라면 하나를 뜯어 온수기 받침에 놓고 물을 붓는다
        EmptyHands(c);
        var cup = MakeCup(tray);
        s.prop = cup;
        if (w != null)
        {
            w.lookAt = tray;
            yield return Reach(w, false, tray + new Vector3(0, 0.22f, 0.04f), 0.5f, 0.1f);   // 온수 버튼
            PlayAt(Pour(), tray, 0.55f);
            for (float t = 0; t < 2.6f && c != null; t += Time.deltaTime) { if (w != null) w.Reach(false, tray + new Vector3(0, 0.22f, 0.04f), 0.12f); yield return null; }
            if (c == null) yield break;
            yield return Reach(w, false, cup.position + Vector3.up * 0.05f, 0.45f, 0.08f);
            if (c == null) yield break;
            w.Grip(false, cup, 0.10f, 0.05f, Quaternion.identity);
            w.SetPose(false, ProceduralWalk.Pose.Front, 0.2f);
        }
        yield return Walk(c.transform, eatStand, speed * 0.6f, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, eatStand + Vector3.back);
        if (c == null) yield break;
        if (w != null)
        {
            yield return Reach(w, false, cupAt + Vector3.up * 0.05f, 0.5f, 0.1f);
            w.Release(false);
            w.SetPose(false, ProceduralWalk.Pose.Free, 0.25f);
        }
        if (cup != null) { cup.SetParent(transform, true); cup.SetPositionAndRotation(cupAt, Quaternion.Euler(0, Random.Range(0f, 360f), 0)); }
        s.settled = true;

        // 먹는다: 컵으로 손을 뻗었다가 입으로. 가끔 계산대 쪽을 본다.
        float next = Time.time + 1.5f;
        while (c != null && !StayOver(s))
        {
            if (w != null && Time.time >= next)
            {
                var mouth = c.transform.position + Vector3.up * (w.height * 0.88f) + c.transform.forward * 0.16f;
                w.lookAt = cupAt;
                yield return Reach(w, true, cupAt + new Vector3(0, 0.13f, 0), 0.55f, 0.12f);
                if (c == null) break;
                for (float t = 0; t < 0.9f && c != null; t += Time.deltaTime) { if (w != null) w.Reach(true, mouth, 0.16f); yield return null; }
                if (c == null) break;
                PlayAt(Slurp(), mouth, 0.5f);
                for (float t = 0; t < 0.6f && c != null; t += Time.deltaTime) { if (w != null) w.Reach(true, mouth, 0.16f); yield return null; }
                if (c == null || w == null) break;
                w.SetPose(true, ProceduralWalk.Pose.Free, 0.3f);
                bool glance = Random.value < 0.22f;
                w.lookAt = glance ? new Vector3(0, 1.55f, -0.9f) : cupAt;   // 계산대(플레이어) 쪽을 힐끔
                next = Time.time + Random.Range(2.2f, 4.2f) + (glance ? 1.2f : 0f);
            }
            yield return null;
        }
        if (c == null) yield break;

        // 국물통에 버리고 나간다
        s.leaving = true;
        var bin = new Vector3(hw.x - 1.12f, 0, hw.z + 0.66f);
        if (w != null && cup != null)
        {
            w.lookAt = cupAt;
            yield return Reach(w, false, cupAt + Vector3.up * 0.05f, 0.5f, 0.1f);
            if (c == null) yield break;
            if (cup != null) w.Grip(false, cup, 0.10f, 0.05f, Quaternion.identity);
            w.SetPose(false, ProceduralWalk.Pose.Front, 0.2f);
        }
        yield return FaceSlow(c.transform, bin);
        if (c == null) yield break;
        yield return Walk(c.transform, bin, speed * 0.8f, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, bin + Vector3.back);
        if (w != null && c != null)
        {
            var hole = new Vector3(hw.x - 1.12f, 0.80f, hw.z - 0.05f);
            yield return Reach(w, false, hole, 0.6f, 0.1f);
            if (w != null) { w.Release(false); w.SetPose(false, ProceduralWalk.Pose.Free, 0.25f); w.lookAt = null; }
        }
        if (cup != null) { PlayAt(Clink(), cup.position, 0.25f); Destroy(cup.gameObject); }
        s.prop = null;
        yield return StayExit(s, new[] { new Vector3(1.3f, 0, 2.2f) }, speed);
    }

    // 컵라면 (뚜껑을 반쯤 젖힌 흰 컵, 빨간 띠)
    Transform MakeCup(Vector3 at)
    {
        var root = new GameObject("Stay_Cup").transform;
        root.SetParent(transform, false);
        root.position = at;
        var mat = itemMaterial != null ? itemMaterial : customerMaterial;
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.05f, 0), new Vector3(0.095f, 0.05f, 0.095f), mat, new Color(0.93f, 0.92f, 0.88f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.07f, 0), new Vector3(0.098f, 0.012f, 0.098f), mat, new Color(0.78f, 0.12f, 0.10f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.099f, 0), new Vector3(0.088f, 0.002f, 0.088f), mat, new Color(0.62f, 0.38f, 0.16f));   // 국물
        var lid = Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.105f, 0.045f), new Vector3(0.095f, 0.002f, 0.095f), mat, new Color(0.88f, 0.86f, 0.80f));
        lid.transform.localRotation = Quaternion.Euler(-62f, 0, 0);
        lid.transform.localPosition = new Vector3(0, 0.13f, 0.06f);
        Part(PrimitiveType.Cube, root, new Vector3(0.012f, 0.13f, -0.01f), new Vector3(0.006f, 0.17f, 0.006f), mat, new Color(0.82f, 0.70f, 0.50f));   // 나무젓가락
        Part(PrimitiveType.Cube, root, new Vector3(0.024f, 0.13f, -0.005f), new Vector3(0.006f, 0.17f, 0.006f), mat, new Color(0.82f, 0.70f, 0.50f));
        return root;
    }

    // ------------------------------------------------------------ 파라솔 탁자의 취객

    IEnumerator StayParasol(Stayer s)
    {
        var c = s.body;
        yield return TakeAll(c, true);   // 산 물건과 계산대에 내려놓은 소품 (StoreWorld.Props.cs)
        if (c == null) yield break;
        var w = c.GetComponentInChildren<ProceduralWalk>();
        var seat = OutsideLayout.ParasolSeat;
        var table = OutsideLayout.ParasolTable;
        TidyParasol();
        seatChair = FindSeatChair();
        seatChairHome = seatChair != null ? seatChair.position : seat + Vector3.forward * 0.05f;
        // 탁자 옆에 서서 짐을 내려놓고, 의자를 뒤로 빼고, 탁자와 의자 사이로 들어가 앉는다 (곧장 걸어가면 의자를 뚫고 지나갔다, 12-13 봇)
        var beside = seat + new Vector3(-0.67f, 0, 0.20f);
        var pullAt = seat + new Vector3(-0.70f, 0, 0.50f);
        var infront = seat + new Vector3(0, 0, 0.10f);
        const float ChairOut = 0.55f, SitGap = 0.15f;   // 의자를 빼는 거리 · 앉은 사람의 뿌리와 의자 가운데 사이 (등이 등받이를 뚫지 않게)
        float speed = Pace(c.transform) * 0.8f;

        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        yield return Walk(c.transform, doorOutside.position, speed, false, beside);
        if (c == null) yield break;
        yield return Walk(c.transform, beside, speed, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, table);
        if (c == null) yield break;
        if (w != null) yield return GoodsToTable(c, w, table);
        if (c == null) yield break;
        EmptyHands(c);
        if (seatChair != null)
        {
            yield return Walk(c.transform, pullAt, speed * 0.5f, false);
            if (c == null) yield break;
            yield return FaceSlow(c.transform, new Vector3(seat.x, 0, pullAt.z));
            if (c == null) yield break;
            if (w != null) { w.lookAt = ChairGrip(); yield return Reach(w, false, ChairGrip(), 0.5f, 0.1f); }
            if (c == null) yield break;
            yield return SlideChair(seatChairHome.z + ChairOut, 0.9f, w, false);
            if (c == null) yield break;
            if (w != null) { w.SetPose(false, ProceduralWalk.Pose.Free, 0.3f); w.lookAt = null; }
            yield return Walk(c.transform, beside, speed * 0.5f, false, infront);
            if (c == null) yield break;
        }
        yield return Walk(c.transform, infront, speed * 0.5f, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, infront + Vector3.back);   // 매장을 보고
        if (c == null) yield break;

        // 앉으면서 의자를 당겨 온다
        var bottleAt = table + new Vector3(0.14f, 0.725f, 0.12f);
        Transform bottle = tableBottle;
        if (bottle != null) { parasolLeft.Remove(bottle.gameObject); bottleAt = bottle.position; }
        else bottle = MakeBottle(bottleAt);
        s.prop = bottle;
        yield return SlideChair(infront.z + SitGap + 0.06f, 0.45f);
        if (c == null) yield break;
        if (w != null) { w.crouch = 0.78f; w.lookAt = bottleAt; w.stoop += 6f; }
        yield return new WaitForSeconds(0.6f);
        for (float t = 0f, dur = 0.5f; t < dur && c != null; t += Time.deltaTime)
        {
            float z = Mathf.Lerp(infront.z, seat.z, Mathf.SmoothStep(0f, 1f, t / dur));
            c.transform.position = new Vector3(c.transform.position.x, c.transform.position.y, z);
            if (seatChair != null) seatChair.position = new Vector3(seatChairHome.x, seatChairHome.y, z + SitGap + 0.06f * (1f - t / dur));
            yield return null;
        }
        if (c == null) yield break;
        s.settled = true;

        // 마신다: 병을 들어 입으로, 도로 내려놓는다. 가끔 고개를 들어 매장 안(계산대)을 한참 본다.
        float next = Time.time + 2.5f;
        while (c != null && !StayOver(s))
        {
            if (w != null && bottle != null && Time.time >= next)
            {
                if (Random.value < 0.35f)
                {
                    w.lookAt = new Vector3(0, 1.55f, -0.9f);   // 유리 너머 계산대
                    yield return new WaitForSeconds(Random.Range(2.5f, 4.5f));
                    if (c == null) break;
                }
                else
                {
                    w.lookAt = bottleAt;
                    yield return Reach(w, true, bottleAt + Vector3.up * 0.12f, 0.6f, 0.12f);
                    if (c == null || bottle == null) break;
                    w.Grip(true, bottle, 0.24f, 0.035f, Quaternion.identity);
                    var mouth = c.transform.position + Vector3.up * (w.height * 0.62f) + c.transform.forward * 0.2f;
                    for (float t = 0; t < 1.3f && c != null; t += Time.deltaTime) { if (w != null) w.Reach(true, mouth, 0.2f); yield return null; }
                    if (c == null) break;
                    yield return Reach(w, true, bottleAt + Vector3.up * 0.12f, 0.6f, 0.12f);
                    if (c == null || w == null) break;
                    w.Release(true);
                    if (bottle != null)
                    {
                        bottle.SetParent(transform, true);
                        bottle.SetPositionAndRotation(bottleAt, Quaternion.identity);
                        PlayAt(Clink(), bottleAt, 0.3f);
                    }
                    w.SetPose(true, ProceduralWalk.Pose.Free, 0.3f);
                    w.lookAt = table + Vector3.up * 0.6f;   // 고개를 떨군다
                }
                next = Time.time + Random.Range(4f, 7.5f);
            }
            yield return null;
        }
        if (c == null) yield break;

        // 일어나 비틀거리며 인도를 따라 간다 (병은 들고)
        s.leaving = true;
        if (w != null)
        {
            w.crouch = 0f;
            w.stoop = Mathf.Max(0f, w.stoop - 6f);
            w.lookAt = null;
            StartCoroutine(SlideChair(seatChairHome.z + ChairOut, 0.7f));   // 일어서며 오금으로 의자를 민다
            if (bottle != null)
            {
                yield return Reach(w, true, bottleAt + Vector3.up * 0.12f, 0.6f, 0.12f);
                if (bottle != null && w != null && c != null) { w.Grip(true, bottle, 0.24f, 0.035f, Quaternion.identity); bottle.SetParent(c.transform, true); }   // 몸의 자식이면 StayExit 이 지우지 않는다
                // 팔을 거둔다: 그대로 두면 손이 탁자 위 병 자리에 묶여 걷는 내내 팔이 옆으로 뻗어 있었다 (12-13 봇)
                if (w != null) w.SetPose(true, ProceduralWalk.Pose.Front, 0.25f);
            }
        }
        yield return new WaitForSeconds(0.9f);
        if (c == null) yield break;
        // 다른 의자가 없는 오른쪽으로 빠져나가 의자를 도로 밀어 넣고 (빼 둔 채로 가면 인도를 지나는 손님이 의자를 뚫고 걸었다)
        if (seatChair != null)
        {
            var aside = seat + new Vector3(0.78f, 0, 0.12f);
            var pushAt = seat + new Vector3(0.74f, 0, 0.55f);
            yield return Walk(c.transform, aside, speed * 0.6f, false, pushAt);
            if (c == null) yield break;
            yield return Walk(c.transform, pushAt, speed * 0.6f, false);
            if (c == null) yield break;
            yield return FaceSlow(c.transform, new Vector3(seat.x, 0, pushAt.z));
            if (c == null) yield break;
            if (w != null) { w.lookAt = ChairGrip(1f); yield return Reach(w, false, ChairGrip(1f), 0.5f, 0.1f); }
            if (c == null) yield break;
            yield return SlideChair(seatChairHome.z, 0.8f, w, false, 1f);
            if (c == null) yield break;
            if (w != null) { w.SetPose(false, ProceduralWalk.Pose.Free, 0.3f); w.lookAt = null; }
        }
        if (w != null) w.SetPose(true, ProceduralWalk.Pose.Free, 0.4f);   // 병은 늘어뜨리고
        // 인도를 따라 간다. 끝은 골목 어귀의 상자(x 9.6~) 앞까지 (ApproachRoute 의 Pile)
        yield return StayExit(s, new[] { new Vector3(6.5f, 0, 12.5f), new Vector3(Random.Range(8.7f, 9.1f), 0, 12.6f) }, speed * 0.85f, true);
    }

    // 소주병 (초록 유리)
    Transform MakeBottle(Vector3 at)
    {
        var root = new GameObject("Stay_Bottle").transform;
        root.SetParent(transform, false);
        root.position = at;
        var mat = itemMaterial != null ? itemMaterial : customerMaterial;
        var green = new Color(0.20f, 0.55f, 0.30f);
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.08f, 0), new Vector3(0.062f, 0.08f, 0.062f), mat, green);
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.185f, 0), new Vector3(0.026f, 0.03f, 0.026f), mat, green);
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.218f, 0), new Vector3(0.028f, 0.006f, 0.028f), mat, new Color(0.15f, 0.40f, 0.22f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.08f, 0), new Vector3(0.064f, 0.035f, 0.064f), mat, new Color(0.88f, 0.88f, 0.84f));   // 상표
        return root;
    }

    // ------------------------------------------------------------ 나가기

    // 손에 든 것을 모두 놓고 지운다 (산 것은 봉투에 넣었다)
    void EmptyHands(GameObject c)
    {
        var w = c != null ? c.GetComponentInChildren<ProceduralWalk>() : null;
        List<Goods> l;
        if (c != null && carrying.TryGetValue(c.transform, out l))
        {
            foreach (var g in l) if (g.t != null) Destroy(g.t.gameObject);
            carrying.Remove(c.transform);
        }
        if (w == null) return;
        w.Release(true); w.Release(false); w.ReleaseBoth(); w.ReleaseExtra(true); w.ReleaseExtra(false);
        w.ReleaseHang(true); w.ReleaseHang(false); w.Clench(true, 0f); w.Clench(false, 0f);
        while (w.Cradled > 0) w.Uncradle(0);
        w.SetPose(true, ProceduralWalk.Pose.Free, 0.2f);
        w.SetPose(false, ProceduralWalk.Pose.Free, 0.2f);
    }

    // 머문 자리에서 길을 따라 나간다. outside 면 이미 문밖이다 (문을 지나지 않는다).
    IEnumerator StayExit(Stayer s, Vector3[] via, float speed, bool outside = false)
    {
        var c = s.body;
        stayers.Remove(s);
        if (c == null) yield break;
        leavers.Add(c);
        if (s.prop != null && s.prop.parent != c.transform) Destroy(s.prop.gameObject);
        var path = new List<Vector3>(via);
        if (!outside)
        {
            path.Add(doorOutside.position);
            path.AddRange(ExitRoute());
        }
        yield return FaceSlow(c.transform, path[0]);
        for (int i = 0; i < path.Count; i++)
        {
            if (c == null) yield break;
            yield return Walk(c.transform, path[i], speed, false, i + 1 < path.Count ? path[i + 1] : (Vector3?)null);
        }
        leavers.Remove(c);
        if (c != null) Destroy(c);
    }
}
