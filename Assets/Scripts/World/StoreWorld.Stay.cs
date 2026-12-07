using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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
    const float StayMaxSec = 170f;    // 다음 손님이 늦어도 이만큼 지나면 간다
    static AudioClip slurpClip, pourClip, clinkClip;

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
        if (prints != null) StopCoroutine(prints);   // 머무는 손님의 발자국은 다음 손님 발자국 단서와 섞이지 않게 찍지 않는다
        var s = new Stayer
        {
            body = customer,
            kind = kind,
            left = kind == "ramen" ? RunRules.StayRamenCustomers : RunRules.StayParasolCustomers,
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
    }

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
            PlayAt(pourClip ?? (pourClip = Pour()), tray, 0.55f);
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
                PlayAt(slurpClip ?? (slurpClip = Slurp()), mouth, 0.5f);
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
        if (cup != null) { PlayAt(clinkClip ?? (clinkClip = Clink()), cup.position, 0.25f); Destroy(cup.gameObject); }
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
        var beside = seat + new Vector3(-0.62f, 0, 0.18f);
        float speed = Pace(c.transform) * 0.8f;

        yield return FaceSlow(c.transform, doorOutside.position);
        if (c == null) yield break;
        yield return Walk(c.transform, doorOutside.position, speed, false, beside);
        if (c == null) yield break;
        yield return Walk(c.transform, beside, speed, false, seat);
        if (c == null) yield break;
        yield return Walk(c.transform, seat, speed * 0.5f, false);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, seat + Vector3.back);   // 매장을 보고
        if (c == null) yield break;

        EmptyHands(c);
        var bottleAt = table + new Vector3(0.14f, 0.725f, 0.12f);
        var bottle = MakeBottle(bottleAt);
        s.prop = bottle;
        if (w != null) { w.crouch = 0.78f; w.lookAt = bottleAt; w.stoop += 6f; }
        yield return new WaitForSeconds(0.8f);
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
                        PlayAt(clinkClip ?? (clinkClip = Clink()), bottleAt, 0.3f);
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
            if (bottle != null) { yield return Reach(w, true, bottleAt + Vector3.up * 0.12f, 0.6f, 0.12f); if (bottle != null && w != null) w.Grip(true, bottle, 0.24f, 0.035f, Quaternion.identity); }
        }
        yield return new WaitForSeconds(0.9f);
        if (c == null) yield break;
        yield return StayExit(s, new[] { beside + new Vector3(0, 0, 0.5f), new Vector3(6.5f, 0, 12.5f), new Vector3(Random.Range(9.5f, 10.5f), 0, 12.6f) }, speed * 0.85f, true);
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

    // ------------------------------------------------------------ 소리 (합성)

    // 후루룩: 높아지며 짧게 두세 번 빨아들이는 잡음
    static AudioClip Slurp()
    {
        var rec = Recorded("stay_slurp");
        if (rec != null) return rec;
        const int rate = 44100;
        var data = new float[(int)(rate * 0.9f)];
        var rng = new System.Random(11);
        float lp = 0f, bp = 0f;
        for (int k = 0; k < 3; k++)
        {
            int start = (int)(rate * (0.05f + k * 0.26f));
            float len = 0.2f - k * 0.03f;
            for (int i = 0; start + i < data.Length && i < rate * len; i++)
            {
                float t = i / (float)rate, u = t / len;
                float n = (float)(rng.NextDouble() * 2 - 1);
                float cut = Mathf.Lerp(0.08f, 0.35f, u);
                lp += (n - lp) * cut;
                bp += (lp - bp) * 0.25f;
                float env = Mathf.Sin(Mathf.PI * u) * (1f - k * 0.2f);
                data[start + i] += (lp - bp) * env * 1.4f + Mathf.Sin(2 * Mathf.PI * (300f + 500f * u) * t) * env * 0.04f;
            }
        }
        var clip = AudioClip.Create("stay_slurp", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 온수기 물 붓는 소리: 졸졸 흐르는 잡음, 컵이 차며 음이 올라간다
    static AudioClip Pour()
    {
        var rec = Recorded("stay_pour");
        if (rec != null) return rec;
        const int rate = 44100;
        float len = 2.6f;
        var data = new float[(int)(rate * len)];
        var rng = new System.Random(7);
        float lp = 0f, ph = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, u = t / len;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.35f;
            ph += 2 * Mathf.PI * (520f + 900f * u + 40f * Mathf.Sin(t * 37f)) / rate;
            float env = Mathf.Clamp01(t * 12f) * Mathf.Clamp01((len - t) * 6f);
            data[i] = (lp * 0.35f + Mathf.Sin(ph) * 0.05f * (0.5f + 0.5f * Mathf.PerlinNoise(t * 30f, 0.3f))) * env;
        }
        var clip = AudioClip.Create("stay_pour", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // 병·컵을 내려놓는 소리
    static AudioClip Clink()
    {
        var rec = Recorded("stay_clink");
        if (rec != null) return rec;
        const int rate = 44100;
        var data = new float[(int)(rate * 0.25f)];
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            data[i] = (Mathf.Sin(2 * Mathf.PI * 2300f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 3700f * t) * 0.3f) * Mathf.Exp(-t * 32f) * 0.35f;
        }
        var clip = AudioClip.Create("stay_clink", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
