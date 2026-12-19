using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 물류 입고 (PLAN_NEXT 4단계 잡무, 수칙 R14), 3D 쪽. 규칙은 Core/GameController.Delivery.cs.
//  - 기사는 손수레(상자를 실은 채 뒤로 눕혀서)를 밀고 들어와 계산대 왼쪽 앞에 세우고, 계산대 앞에 서서 상자를 하나씩 계산대에 올린다.
//  - 계산대 위 상자는 3칸 2단. 대화창 뒤라서 Q(계산대 보기)로 고개를 숙여 하나씩 눌러 센다 (센 상자에는 펜으로 체크).
//  - 송장에 없는 상자(delivery.extra)는 운송장이 없고 테이프가 검다. 안에서 가끔 두드린다.
//  - 서명하면 상자는 다음 손님이 오기 전에 계산대 뒤 바닥으로 옮겨져 그날 밤 내내 있다. 송장에 없는 상자를 받았다면
//    거기서 계속 두드리다가, 순찰을 나가면 뜯겨 비어 있다.
//  - 돌려보내면 상자를 도로 수레에 싣고 나간다. 사람이 아닌 기사에게 비상벨을 누르면 불이 꺼진 사이 수레·상자째 사라진다.
// 손수레와 상자는 기사보다 나중에 만들어서 그림자·CCTV 에 늘 비친다 (no_shadow·no_cctv 는 기사 몸에만).
public partial class StoreWorld
{
    enum BoxAt { Truck, Counter, Pile }

    class DeliveryBox
    {
        public Transform t;
        public bool extra, counted, opened;
        public BoxAt at;
    }

    const float BoxW = 0.26f, BoxH = 0.17f, BoxD = 0.22f;
    const float TruckTilt = -38f;                    // 밀고 다닐 때 손잡이가 기사 쪽으로 눕는다
    // 기사 앞 (바퀴 축). 눕힌 손잡이가 허리 높이(약 1m), 몸 앞 35cm 에 와서 팔꿈치를 조금 굽힌 채 쥔다.
    static readonly Vector3 TruckHold = new Vector3(0, 0.1f, 1.05f);
    static readonly Vector3 TruckGrip = new Vector3(0.15f, 1.12f, 0.02f);   // 수레 공간: 오른손이 쥐는 손잡이 자리 (왼손은 x 를 뒤집는다)
    static readonly Vector3 TruckPark = new Vector3(-0.78f, 0, 2.62f); // 기사가 수레를 세우는 자리 (수레는 계산대 왼쪽 앞에 선다). 12-14: 왼쪽 안쪽 곤돌라 끝 행사 매대(x -1.08 까지, z 2.7~) 에서 비켰다
    static readonly Vector3 TruckParkLook = new Vector3(-0.29f, 0, -0.96f);
    // 모니터 받침 발(x -0.58~-0.40, z -0.02~0.17) 앞과 카드 단말기(x 0.19~) 사이. 12-11: 왼쪽 칸(-0.60)이 받침 기둥을 꿰뚫어 오른쪽으로 당겼다
    // (사용자: "택배 박스 계산대에 놓을 때 CCTV 랑 겹쳐진다"). 오른쪽 칸 끝(0.17)은 카드 단말기(0.185~) 앞에서 멈춘다.
    // 2단은 오른쪽 칸부터 쌓는다 (CounterSlot): 왼쪽 칸 2단은 계산대 시점에서 모니터 아랫단 뒤로 숨어 겹쳐 보였다 (12-11 봇 deliv, 상자 4·5개).
    // 상자가 6개일 때만 왼쪽 2단을 쓴다.
    static readonly float[] CounterBoxX = { -0.50f, -0.235f, 0.03f };
    const float CounterBoxZ = 0.38f, CounterTopY = 0.96f;
    // 서명한 상자: 계산대 뒤 바닥, 점원 오른쪽에 계산대 안쪽 면(z -0.2)에 붙여 쌓는다 (x 0.82~1.37, z -0.25~-0.52).
    // 12-11: 예전 자리(x -1.30, z -0.62, 의자 앞)는 의자와 계산대 사이에 28cm 씩만 남겨, 상자가 있는 날(3일차~)에는
    // 사람(지름 50cm)이 계산대 왼쪽 끝으로 나가지 못했다 = 창고에 못 갔다 (봇 -tourphys, 순간 이동하는 봇은 몰랐다).
    // 왼쪽에서 계산대 면에 붙여도 의자와 60cm 라 빠듯했다. 오른쪽은 담배 진열장까지 1m 넘게 비고, 나가는 길(왼쪽)이 아니다.
    static readonly Vector3 PileAt = new Vector3(0.95f, 0, -0.38f);

    Transform truck, truckDeck;      // truck: 바퀴 축이 원점인 수레. truckDeck: 상자를 쌓는 자리
    Vector3 truckFacing = Vector3.back;
    Transform truckHauler;           // 지금 수레를 밀거나 끌고 걷는 기사 (마주 오는 사람이 조금 더 비킨다, Bulky)
    GameObject truckDriver;          // 세워 둔 수레를 가지러 가는 기사 (나가는 길). 수레를 잡으면 비운다
    readonly List<DeliveryBox> deliveryBoxes = new List<DeliveryBox>();
    bool boxesReady, deliverySigned;
    float nextKnock;
    Material boxMaterial;

    // 계산대 위 상자를 다 올렸다 (셀 수 있다)
    public bool BoxesReady { get { return boxesReady; } }

    public int BoxesChecked
    {
        get
        {
            int n = 0;
            foreach (var b in deliveryBoxes) if (b.at == BoxAt.Counter && b.counted) n++;
            return n;
        }
    }

    // ------------------------------------------------------------ 만들기

    // BeginEvent 에서: 기사 앞에 상자를 실은 손수레를 붙인다
    void AttachHandTruck(EventData e, GameObject driver)
    {
        ClearDelivery(true);
        if (boxMaterial == null) boxMaterial = itemMaterial != null ? itemMaterial : customerMaterial;
        deliverySigned = false;
        boxesReady = false;

        var root = new GameObject("HandTruck").transform;
        root.SetParent(driver.transform, false);
        root.localPosition = TruckHold;
        root.localRotation = Quaternion.Euler(TruckTilt, 0, 0);
        truck = root;
        GripTruck(driver, true);
        var steel = new Color(0.30f, 0.32f, 0.35f);
        var red = new Color(0.62f, 0.13f, 0.10f);
        var rubber = new Color(0.08f, 0.08f, 0.09f);
        // 바퀴 축이 원점: 바닥은 y -0.1, 짐을 싣는 쪽이 +z
        for (int s = -1; s <= 1; s += 2)
        {
            Part(PrimitiveType.Cube, root, new Vector3(s * 0.17f, 0.52f, 0.05f), new Vector3(0.03f, 1.22f, 0.03f), customerMaterial, red);        // 기둥
            var wheel = Part(PrimitiveType.Cylinder, root, new Vector3(s * 0.235f, 0, 0), new Vector3(0.2f, 0.025f, 0.2f), customerMaterial, rubber);
            wheel.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            Part(PrimitiveType.Cube, root, new Vector3(s * 0.17f, 0.02f, 0.03f), new Vector3(0.03f, 0.2f, 0.06f), customerMaterial, steel);      // 바퀴 다리
        }
        Part(PrimitiveType.Cube, root, new Vector3(0, 0, 0), new Vector3(0.46f, 0.02f, 0.02f), customerMaterial, steel);                     // 축
        foreach (float y in new[] { 0.32f, 0.72f }) Part(PrimitiveType.Cube, root, new Vector3(0, y, 0.05f), new Vector3(0.34f, 0.025f, 0.025f), customerMaterial, red);
        Part(PrimitiveType.Cube, root, new Vector3(0, 1.12f, 0.02f), new Vector3(0.42f, 0.035f, 0.035f), customerMaterial, rubber);         // 손잡이
        Part(PrimitiveType.Cube, root, new Vector3(0, -0.085f, 0.17f), new Vector3(0.40f, 0.015f, 0.23f), customerMaterial, steel);         // 발판
        truckDeck = new GameObject("HandTruck_Deck").transform;
        truckDeck.SetParent(root, false);
        truckDeck.localPosition = new Vector3(0, -0.077f, 0.17f);

        var d = e.delivery;
        int listed = d != null ? d.Listed : 0, extra = d != null ? Mathf.Max(0, d.extra) : 0;
        int n = Mathf.Min(RunRules.DeliveryMaxBoxes, listed + extra);
        int extraAt = extra > 0 ? Random.Range(1, n) : -1;   // 맨 아래(가장 늦게 내리는 것)는 아니게: 계산대 위 2단에도 섞인다
        var rng = new System.Random(e.id.GetHashCode() ^ n);
        for (int i = 0; i < n; i++)
        {
            var b = new DeliveryBox { extra = i == extraAt, at = BoxAt.Truck };
            b.t = BuildBox(b.extra, rng).transform;
            b.t.SetParent(truckDeck, false);
            b.t.localPosition = DeckSlot(i);
            b.t.localRotation = Quaternion.Euler(0, (float)(rng.NextDouble() - 0.5) * 6f, 0);
            deliveryBoxes.Add(b);
        }
    }

    // ------------------------------------------------------------ 수레를 민 채 돌기 (12-16)
    // 수레는 기사 앞 1m 남짓(TruckHold)에 붙어 있어, 선 자리에서 돌면 수레가 반지름 1m 넘는 반원을 쓸고 지나간다.
    // 예전에는 늘 짧은 쪽으로 돌아, 계산대 앞에서 문 쪽으로 돌아설 때 왼쪽 가운데 곤돌라 끝 행사 매대와 진열대를 뚫었다
    // (사용자: "수레 끌고 오는 택배 아저씨가 수레 끌 때, 매대를 통과"). 두 쪽을 8° 마다 미리 쓸어 보고 덜 걸리는 쪽으로 돈다.

    // 지금 t 가 밀고 있는 수레 (없으면 null)
    Transform HauledTruck(Transform t)
    {
        if (t == null || truckHauler != t) return null;
        return t.Find("HandTruck");
    }

    IEnumerator FaceHauling(Transform t, Transform tr, Vector3 target)
    {
        var dir = target - t.position;
        dir.y = 0;
        if (dir.sqrMagnitude < 0.0001f) yield break;
        float delta = Mathf.DeltaAngle(t.eulerAngles.y, Quaternion.LookRotation(dir).eulerAngles.y);
        if (Mathf.Abs(delta) > 20f)
        {
            var box = TruckLocalBox(tr);
            float other = delta - Mathf.Sign(delta) * 360f;
            if (SweepHits(t, tr, box, other) < SweepHits(t, tr, box, delta)) delta = other;
        }
        // FaceSlow 처럼 발을 떼며 돌되, 짐 실은 수레를 돌리므로 조금 느리게. 정한 쪽으로만 돈다 (RotateTowards 는 짧은 쪽으로 간다)
        float done = 0f, turned = 0f;
        for (float left = 4f; left > 0f && t != null; left -= Time.deltaTime)
        {
            float rest = Mathf.Abs(delta - done);
            if (rest < 1f) break;
            turned += Time.deltaTime;
            SetSpeed(t, rest > 28f ? 0.42f : 0f);
            float rate = Mathf.Min(230f, 60f + turned * 900f) * Mathf.Clamp(rest / 32f, 0.2f, 1f);
            float step = Mathf.Min(rest, rate * Time.deltaTime) * Mathf.Sign(delta);
            t.rotation = Quaternion.Euler(0, step, 0) * t.rotation;
            done += step;
            yield return null;
        }
        if (t != null) { SetSpeed(t, 0f); walkPace.Remove(t); walkVel.Remove(t); }
    }

    // 수레(실은 상자 포함)를 감싸는 상자, 수레 공간. 3cm 줄여 스치는 것은 세지 않는다
    static Bounds TruckLocalBox(Transform tr)
    {
        var b = new Bounds();
        bool any = false;
        foreach (var mf in tr.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            for (int k = 0; k < 8; k++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                var p = tr.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        b.Expand(-0.06f);
        return b;
    }

    static readonly Collider[] sweepHits = new Collider[24];

    // 기사가 turn 도 돌았을 때 수레가 매장·거리 물체에 닿는 표본 수 (8° 마다)
    int SweepHits(Transform driver, Transform tr, Bounds box, float turn)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(turn) / 8f)), hits = 0;
        var pivot = driver.position;
        var center = tr.TransformPoint(box.center);
        var half = Vector3.Scale(box.extents, tr.lossyScale);
        for (int i = 1; i <= n; i++)
        {
            var rel = Quaternion.Euler(0, turn * i / n, 0);
            int k = Physics.OverlapBoxNonAlloc(pivot + rel * (center - pivot), half, sweepHits, rel * tr.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int j = 0; j < k; j++)
            {
                var h = sweepHits[j];
                if (h == null || h.transform.IsChildOf(driver) || h.name == "Door_Blocker") continue;
                if (h.bounds.max.y < 0.08f) continue;   // 바닥·문턱·깔개는 바퀴가 그 위로 지나간다
                hits++;
                break;
            }
        }
        return hits;
    }

    // 두 손으로 수레 손잡이를 쥔다 (grip false: 놓는다)
    void GripTruck(GameObject driver, bool grip)
    {
        truckHauler = grip && driver != null ? driver.transform : null;
        var w = driver != null ? driver.GetComponentInChildren<ProceduralWalk>() : null;
        if (w == null || !w.HasHands) return;
        for (int s = 0; s < 2; s++)
        {
            bool left = s == 0;
            if (grip && truck != null) w.HoldBar(left, truck, new Vector3(left ? -TruckGrip.x : TruckGrip.x, TruckGrip.y, TruckGrip.z));
            else w.ReleaseBar(left);
        }
    }

    static Vector3 DeckSlot(int i) { return new Vector3(0, BoxH * (i + 0.5f), 0); }

    // 골판지 상자 하나: 몸통, 윗면 테이프, 옆면 운송장 (송장에 없는 상자는 운송장이 없고 테이프가 검다)
    GameObject BuildBox(bool extra, System.Random rng)
    {
        var go = new GameObject(extra ? "DeliveryBox_Extra" : "DeliveryBox");
        float shade = 0.9f + (float)rng.NextDouble() * 0.15f;
        var cardboard = new Color(0.66f, 0.49f, 0.31f) * shade;
        cardboard.a = 1f;
        Part(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(BoxW, BoxH, BoxD), boxMaterial, cardboard);
        var tape = extra ? new Color(0.09f, 0.09f, 0.10f) : new Color(0.80f, 0.68f, 0.45f);
        Part(PrimitiveType.Cube, go.transform, new Vector3(0, BoxH / 2f + 0.001f, 0), new Vector3(0.05f, 0.003f, BoxD + 0.004f), boxMaterial, tape);
        Part(PrimitiveType.Cube, go.transform, new Vector3(0, 0, BoxD / 2f + 0.001f), new Vector3(0.05f, BoxH * 0.6f, 0.003f), boxMaterial, tape);
        Part(PrimitiveType.Cube, go.transform, new Vector3(0, 0, -BoxD / 2f - 0.001f), new Vector3(0.05f, BoxH * 0.6f, 0.003f), boxMaterial, tape);
        if (!extra)
        {
            // 운송장: 계산대 쪽(-z)과 반대쪽 옆면에
            foreach (int s in new[] { -1, 1 })
            {
                Part(PrimitiveType.Cube, go.transform, new Vector3(0.07f, -0.01f, s * (BoxD / 2f + 0.002f)), new Vector3(0.085f, 0.07f, 0.002f), boxMaterial, new Color(0.93f, 0.93f, 0.90f));
                Part(PrimitiveType.Cube, go.transform, new Vector3(0.07f, 0.008f, s * (BoxD / 2f + 0.0032f)), new Vector3(0.06f, 0.012f, 0.001f), boxMaterial, new Color(0.15f, 0.15f, 0.16f));
            }
        }
        return go;
    }

    // ------------------------------------------------------------ 들어오기 (StoreWorld.Enter 에서)

    // 계산대로 오기 전 수레를 세울 자리까지
    List<RouteStep> DeliveryRoute()
    {
        var route = new List<RouteStep>();
        route.Add(new RouteStep { point = new Vector3(Random.Range(-0.75f, -0.45f), 0, Random.Range(3.9f, 4.5f)) });
        var p = TruckPark + new Vector3(Random.Range(-0.05f, 0.05f), 0, Random.Range(-0.05f, 0.05f));
        route.Add(new RouteStep { point = p, pause = 0.05f, look = p + TruckParkLook });
        return route;
    }

    // 수레를 바로 세워 두고 손을 뗀다
    IEnumerator ParkTruck(GameObject c)
    {
        if (truck == null || truck.parent != c.transform) yield break;
        truckFacing = c.transform.forward;
        truck.SetParent(storeRoot != null ? storeRoot : null, true);
        var from = truck.rotation;
        var to = Quaternion.LookRotation(truckFacing);
        var p0 = truck.position;
        var p1 = new Vector3(p0.x, 0.1f, p0.z);
        for (float t = 0; t < 1f && truck != null; t += Time.deltaTime / 0.35f)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            truck.rotation = Quaternion.Slerp(from, to, k);
            truck.position = Vector3.Lerp(p0, p1, k);
            yield return null;
        }
        if (truck == null) yield break;
        truck.rotation = to;
        truck.position = p1;
        GripTruck(c, false);   // 세워 놓고 손을 뗀다
        PlayAt(BoxThud(), truck.position, 0.35f);
        yield return new WaitForSeconds(0.15f);
    }

    // 계산대 앞에 서서 맨 위 상자부터 하나씩 계산대에 올린다 (아래 단부터 채운다)
    IEnumerator UnloadBoxes(GameObject c)
    {
        int n = deliveryBoxes.Count;
        for (int k = 0; k < n; k++)
        {
            if (Gone(c)) yield break;
            var b = deliveryBoxes[n - 1 - k];
            if (b.t == null) continue;
            var slot = CounterSlot(k);
            var rot = Quaternion.Euler(0, Random.Range(-4f, 4f), 0);
            if (storeRoot != null) { slot = storeRoot.InverseTransformPoint(slot); rot = Quaternion.Inverse(storeRoot.rotation) * rot; }
            yield return MoveBox(b.t, storeRoot, slot, rot, 0.42f, 0.32f);
            b.at = BoxAt.Counter;
            PlayAt(BoxThud(), b.t.position, 0.5f);
            yield return new WaitForSeconds(0.1f);
        }
        // 계산대 위 순서를 다시 매긴다 (누를 때 0 번부터 왼쪽 아래)
        deliveryBoxes.Reverse();
        boxesReady = true;
        nextKnock = Time.time + Random.Range(2.5f, 5f);
    }

    Vector3 CounterSlot(int k)
    {
        int col = k % CounterBoxX.Length, layer = k / CounterBoxX.Length;
        if (layer > 0) col = CounterBoxX.Length - 1 - col;   // 위층은 오른쪽(모니터에서 먼 쪽)부터
        return new Vector3(CounterBoxX[col] + Random.Range(-0.012f, 0.012f), CounterTopY + BoxH * (layer + 0.5f) + 0.001f, CounterBoxZ + Random.Range(-0.015f, 0.015f));
    }

    // 상자를 들어 옮기는 모습: 위로 들렸다 내려앉는다. parent 의 좌표로 준 곳에 놓는다 (parent 가 움직여도 따라간다)
    IEnumerator MoveBox(Transform b, Transform parent, Vector3 local, Quaternion localRot, float dur, float lift)
    {
        if (b == null) yield break;
        var p0 = b.position;
        var r0 = b.rotation;
        for (float t = 0; t < 1f && b != null; t += Time.deltaTime / dur)
        {
            var target = parent != null ? parent.TransformPoint(local) : local;
            var targetRot = parent != null ? parent.rotation * localRot : localRot;
            float k = Mathf.SmoothStep(0, 1, t);
            b.position = Vector3.Lerp(p0, target, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * lift;
            b.rotation = Quaternion.Slerp(r0, targetRot, k);
            yield return null;
        }
        if (b == null) yield break;
        b.SetParent(parent, false);
        b.localPosition = local;
        b.localRotation = localRot;
    }

    // ------------------------------------------------------------ 세기

    // 화면 좌표(GUI)에 있는 계산대 위 상자 가운데 아직 세지 않은 것 (가까운 것 먼저). 없으면 -1.
    public int PickBox(Vector2 guiPx, out Rect guiRect)
    {
        guiRect = new Rect();
        var cam = Camera.main;
        if (cam == null || !boxesReady) return -1;
        int best = -1;
        float bestD = float.MaxValue;
        for (int i = 0; i < deliveryBoxes.Count; i++)
        {
            var b = deliveryBoxes[i];
            if (b.t == null || b.at != BoxAt.Counter || b.counted) continue;
            Rect r;
            if (!ScreenRect(cam, b.t, out r) || !r.Contains(guiPx)) continue;
            float d = Vector3.Distance(cam.transform.position, b.t.position);
            if (d < bestD) { bestD = d; best = i; guiRect = r; }
        }
        return best;
    }

    // 센 상자에 펜으로 체크한다. 새로 셌으면 true.
    public bool CheckBox(int i)
    {
        if (!boxesReady || i < 0 || i >= deliveryBoxes.Count) return false;
        var b = deliveryBoxes[i];
        if (b.t == null || b.at != BoxAt.Counter || b.counted) return false;
        b.counted = true;
        var ink = new Color(0.05f, 0.08f, 0.22f);
        var mark = new GameObject("DeliveryBox_Check").transform;
        mark.SetParent(b.t, false);
        mark.localPosition = new Vector3(-0.05f, BoxH / 2f + 0.0035f, -0.04f);
        mark.localRotation = Quaternion.Euler(0, Random.Range(-15f, 15f), 0);
        // ✓: 점원 쪽(-z)에서 보아 짧게 내려 긋고 길게 올려 긋는다
        var a = Part(PrimitiveType.Cube, mark, new Vector3(-0.0125f, 0, 0.0025f), new Vector3(0.023f, 0.002f, 0.005f), boxMaterial, ink);
        a.transform.localRotation = Quaternion.Euler(0, 45f, 0);
        var c = Part(PrimitiveType.Cube, mark, new Vector3(0.0125f, 0, 0.0125f), new Vector3(0.052f, 0.002f, 0.005f), boxMaterial, ink);
        c.transform.localRotation = Quaternion.Euler(0, -45f, 0);
        PlayAt(BoxTick(), b.t.position, 0.5f);
        return true;
    }

    // ------------------------------------------------------------ 판단 뒤 (Resolve 에서)

    void ResolveDelivery(EventData e, string choice)
    {
        var c = customer;
        bool mimic = e.truth == "mimic";
        var body = c.GetComponentInChildren<ProceduralWalk>();
        if (body != null) { body.lookAt = null; body.lookTarget = null; }
        if (choice == "alarm")
        {
            PlayOnce(alarm);
            if (mimic) { StartCoroutine(DeliveryVanish()); return; }
        }
        deliverySigned = choice == "sell";
        float pace = Pace(c.transform);
        float speed = choice == "alarm" ? Mathf.Max(3.0f, pace * 1.8f) : mimic ? pace * 0.85f : pace;
        StartCoroutine(DeliveryLeave(c, !deliverySigned, speed, mimic && deliverySigned, mimic, choice == "alarm"));
    }

    // 수레 뒤로 가서 (돌려보내면 상자를 도로 싣고) 수레를 눕혀 밀고 나간다
    IEnumerator DeliveryLeave(GameObject c, bool takeBoxes, float speed, bool lookBack, bool mimic, bool hurry)
    {
        customer = null;
        if (c == null) yield break;
        leavers.Add(c);
        truckDriver = c;   // 수레를 잡을 때까지 다음 손님이 와도 수레와 실을 상자를 치우지 않는다 (StowDelivery)
        var prints = mimic ? null : StartCoroutine(LeaveFootprints(c.transform, false));
        if (truck != null && truck.parent != c.transform)
        {
            var behind = new Vector3(truck.position.x, 0, truck.position.z) - truckFacing * TruckHold.z;
            yield return FaceSlow(c.transform, behind);
            if (c == null) yield break;
            yield return Walk(c.transform, behind, hurry ? speed : speed * 0.8f, false);
            if (c == null) yield break;
            yield return FaceSlow(c.transform, behind + truckFacing);
            if (c == null) yield break;
            if (takeBoxes)
            {
                // 계산대 위 상자를 도로 싣는다 (위 단부터). 송장에 없는 상자는 기사가 맨 먼저 집는다.
                var order = new List<DeliveryBox>();
                foreach (var b in deliveryBoxes) if (b.at == BoxAt.Counter && b.extra) order.Add(b);
                for (int i = deliveryBoxes.Count - 1; i >= 0; i--) if (deliveryBoxes[i].at == BoxAt.Counter && !deliveryBoxes[i].extra) order.Add(deliveryBoxes[i]);
                for (int j = 0; j < order.Count && truckDeck != null; j++)
                {
                    if (c == null) yield break;
                    yield return MoveBox(order[j].t, truckDeck, DeckSlot(j), Quaternion.identity, hurry ? 0.18f : 0.34f, hurry ? 0.12f : 0.25f);
                    order[j].at = BoxAt.Truck;
                    if (order[j].t != null) PlayAt(BoxThud(), order[j].t.position, 0.35f);
                }
            }
            // 수레를 눕혀 잡는다
            if (truck != null && c != null)
            {
                truck.SetParent(c.transform, true);
                GripTruck(c, true);
                var lp = truck.localPosition;
                var lr = truck.localRotation;
                var tr = Quaternion.Euler(TruckTilt, 0, 0);
                for (float t = 0; t < 1f && truck != null; t += Time.deltaTime / 0.3f)
                {
                    float k = Mathf.SmoothStep(0, 1, t);
                    truck.localPosition = Vector3.Lerp(lp, TruckHold, k);
                    truck.localRotation = Quaternion.Slerp(lr, tr, k);
                    yield return null;
                }
                if (truck != null) { truck.localPosition = TruckHold; truck.localRotation = tr; }
            }
            truck = null;
            truckDeck = null;
        }
        truckDriver = null;
        if (c == null) yield break;
        if (lookBack)
        {
            // 서명을 받은 것은 나가기 전에 한참 이쪽을 본다
            bool dimmed = !blackout && !patrolling;
            if (dimmed) { PauseHums(true); SetLights(0.5f); }
            var eye = Camera.main != null ? Camera.main.transform.position : counterSpot.position;
            var body = c.GetComponentInChildren<ProceduralWalk>();
            if (body != null) body.lookAt = eye;
            yield return new WaitForSeconds(1.8f);
            if (body != null) { body.lookAt = null; body.lookTarget = null; }
            if (dimmed && !blackout) { SetLights(1f); PauseHums(false); }
            if (c == null) yield break;
        }
        yield return FaceSlow(c.transform, doorOutside.position);
        yield return WalkOut(c, speed, prints);
    }

    // 사람이 아닌 기사에게 비상벨: 깜빡이다 불이 꺼진 사이 기사·수레·상자째 없다
    IEnumerator DeliveryVanish()
    {
        for (int i = 0; i < 2; i++)
        {
            SetLights(0.1f);
            yield return new WaitForSeconds(0.08f);
            SetLights(1f);
            yield return new WaitForSeconds(Random.Range(0.1f, 0.2f));
        }
        SetLights(0f);
        yield return new WaitForSeconds(0.5f);
        ClearCustomer();
        ClearDelivery(true);
        ClearFootprints();
        yield return new WaitForSeconds(0.25f);
        SetLights(1f);
    }

    // ------------------------------------------------------------ 서명한 상자

    // 다음 손님(또는 순찰) 전에: 서명한 상자는 계산대 뒤 바닥으로 옮겨 둔다. 서명하지 않은 것과 세워 둔 수레는 치운다.
    // 기사가 수레를 가지러 가는 중이면 수레(와 도로 실을 상자)는 그대로 둔다: 기사가 끌고 나간다
    // (예전에는 서명하고 바로 다음 손님을 부르면 수레만 사라지고 기사는 빈손으로 나갔다, 12-13 사용자).
    void StowDelivery()
    {
        bool fetching = truck != null && truckDriver != null && leavers.Contains(truckDriver);
        if (truck != null && !fetching && (customer == null || truck.parent != customer.transform) && !IsLeaverChild(truck)) { Destroy(truck.gameObject); truck = null; truckDeck = null; }
        boxesReady = false;
        int k = 0;
        for (int i = deliveryBoxes.Count - 1; i >= 0; i--)
        {
            var b = deliveryBoxes[i];
            if (b.t == null) { deliveryBoxes.RemoveAt(i); continue; }
            if (b.at == BoxAt.Pile) continue;
            if (b.at == BoxAt.Counter && deliverySigned)
            {
                b.at = BoxAt.Pile;
                continue;
            }
            if (fetching) continue;   // 기사가 도로 싣는 중
            if (!IsLeaverChild(b.t)) Destroy(b.t.gameObject);
            deliveryBoxes.RemoveAt(i);
        }
        // 계산대 뒤 바닥: 두 줄로 쌓는다
        foreach (var b in deliveryBoxes)
        {
            if (b.at != BoxAt.Pile || b.t.parent == pileRoot) continue;
            if (pileRoot == null)
            {
                pileRoot = new GameObject("DeliveryPile").transform;
                pileRoot.SetParent(storeRoot, false);
                pileRoot.position = PileAt;
                pileRoot.rotation = Quaternion.Euler(0, 3f, 0);   // 계산대 면과 거의 나란히 (많이 돌리면 오른쪽 칸이 통로로 나온다)
                dayObjects.Add(pileRoot.gameObject);
            }
            int col = k % 2, layer = k / 2;
            b.t.SetParent(pileRoot, false);
            b.t.localPosition = new Vector3(col * 0.29f, BoxH * (layer + 0.5f), Random.Range(-0.02f, 0.02f));
            b.t.localRotation = Quaternion.Euler(0, Random.Range(-6f, 6f) + (col == 1 ? 90f : 0f), 0);
            if (b.t.GetComponent<BoxCollider>() == null) b.t.gameObject.AddComponent<BoxCollider>().size = new Vector3(BoxW, BoxH, BoxD);   // 순찰 때 지나가지 못하게
            k++;
        }
        nextKnock = Time.time + Random.Range(14f, 30f);
    }

    Transform pileRoot;

    bool IsLeaverChild(Transform t)
    {
        foreach (var l in leavers) if (l != null && t.IsChildOf(l.transform)) return true;
        return false;
    }

    // all: 계산대 뒤에 쌓아 둔 것까지 (하루가 끝날 때)
    void ClearDelivery(bool all)
    {
        if (truck != null && !IsLeaverChild(truck)) Destroy(truck.gameObject);
        truck = truckDeck = null;
        truckDriver = null;
        for (int i = deliveryBoxes.Count - 1; i >= 0; i--)
        {
            var b = deliveryBoxes[i];
            if (!all && b.at == BoxAt.Pile) continue;
            if (b.t != null && !IsLeaverChild(b.t)) Destroy(b.t.gameObject);
            deliveryBoxes.RemoveAt(i);
        }
        if (all)
        {
            if (pileRoot != null) { dayObjects.Remove(pileRoot.gameObject); Destroy(pileRoot.gameObject); }
            pileRoot = null;
        }
        boxesReady = false;
    }

    // 순찰을 나가면: 받아 둔 '송장에 없는 상자'가 뜯겨 비어 있다 (두드리던 것은 나갔다)
    void OpenSignedExtra()
    {
        foreach (var b in deliveryBoxes)
        {
            if (b.at != BoxAt.Pile || !b.extra || b.opened || b.t == null) continue;
            b.opened = true;
            // 윗면(테이프)을 걷고 날개 네 장을 벌린다. 안은 어둡다.
            foreach (Transform part in b.t)
                if (part.localPosition.y > BoxH / 2f - 0.002f) part.gameObject.SetActive(false);
            var inside = new Color(0.10f, 0.08f, 0.06f);
            Part(PrimitiveType.Cube, b.t, new Vector3(0, BoxH / 2f - 0.004f, 0), new Vector3(BoxW - 0.012f, 0.004f, BoxD - 0.012f), boxMaterial, inside);
            var flap = new Color(0.62f, 0.46f, 0.29f);
            for (int s = -1; s <= 1; s += 2)
            {
                var f = Part(PrimitiveType.Cube, b.t, new Vector3(0, BoxH / 2f + 0.04f, s * (BoxD / 2f + 0.035f)), new Vector3(BoxW, 0.004f, 0.11f), boxMaterial, flap);
                f.transform.localRotation = Quaternion.Euler(s * 35f, 0, 0);
                var g = Part(PrimitiveType.Cube, b.t, new Vector3(s * (BoxW / 2f + 0.04f), BoxH / 2f + 0.035f, 0), new Vector3(0.1f, 0.004f, BoxD), boxMaterial, flap);
                g.transform.localRotation = Quaternion.Euler(0, 0, -s * 40f);
            }
        }
    }

    // ------------------------------------------------------------ 두드리는 소리 (Update 에서)

    void UpdateDelivery()
    {
        if (blackout || deliveryBoxes.Count == 0 || Time.time < nextKnock) return;
        DeliveryBox knocker = null;
        foreach (var b in deliveryBoxes) if (b.extra && !b.opened && b.t != null && (b.at == BoxAt.Counter && boxesReady || b.at == BoxAt.Pile)) knocker = b;
        if (knocker == null) { nextKnock = Time.time + 2f; return; }
        bool pile = knocker.at == BoxAt.Pile;
        if (pile && patrolling) { nextKnock = Time.time + 5f; return; }
        PlayAt(BoxKnock(), knocker.t.position, pile ? 0.55f : 0.75f);
        StartCoroutine(Jiggle(knocker.t));
        nextKnock = Time.time + (pile ? Random.Range(16f, 34f) : Random.Range(5f, 9f));
    }

    IEnumerator Jiggle(Transform b)
    {
        if (b == null) yield break;
        var r0 = b.localRotation;
        // box_knock 녹음(12-19)의 세 번 두드림 0.05·0.43·0.76초에 맞춰 흔든다
        float[] gap = { 0.05f, 0.38f, 0.33f };
        for (int i = 0; i < 3 && b != null; i++)
        {
            yield return new WaitForSeconds(gap[i]);
            if (b == null) yield break;
            b.localRotation = r0 * Quaternion.Euler(Random.Range(-2.5f, 2.5f), Random.Range(-3f, 3f), Random.Range(-2.5f, 2.5f));
        }
        yield return new WaitForSeconds(0.15f);
        if (b != null) b.localRotation = r0;
    }

    void PlayAt(AudioClip clip, Vector3 at, float volume)
    {
        if (clip != null) Mix.At(clip, at, volume);
    }

}
