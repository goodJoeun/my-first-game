using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static SynthClips;

// 봉투: 내가(점원) 계산대 가운데 빈자리에 봉투를 펴고, 찍은 물건을 하나씩 담고, 손잡이를 모아 들어 손님에게 건넨다.
// 손님은 손잡이를 받아 옆에 늘어뜨리고 나간다. 12-12 까지는 손님이 혼자 담았고 봉투가 벨·카드 단말기·남은 물건과 겹쳤다
// (사용자: "봉투에 내가 담아주는 거로 하자. 봉투도 다른 물체랑 안 겹치게"). 내 손은 StoreWorld.CounterHands.cs.
// 봉투 메시는 손잡이 꼭대기가 원점이고, 담긴 정도·입구가 벌어진 정도·손잡이를 모은 정도에 따라 그때그때 다시 만든다.
public partial class StoreWorld
{
    [System.NonSerialized] public bool BagWanted;   // 이번에 계산한 손님이 봉투를 샀다 (GameController 가 Resolve 앞에 넣는다)
    readonly HashSet<Transform> bagFor = new HashSet<Transform>();

    const float BagW = 0.27f, BagH = 0.30f, BagLoop = 0.11f;   // 너비, 몸통 높이, 손잡이 높이
    // 계산대에 세운 봉투는 비닐이 주저앉아 낮다 (몸통 높이의 비율). 다 편 높이로 세우면 손잡이가 어깨 높이라 잡은 팔이 치켜 들렸다 (12-11)
    const float BagSlump = 0.50f;

    class Bag
    {
        public Transform t;
        public Mesh mesh;
        public float fill, open, gather;                 // 지금 모양: 담긴 정도, 입구, 손잡이를 한데 모은 정도
        public float tall = 1f;                          // 몸통이 펴진 정도 (들면 무게로 다 펴진다)
        public float fillWant, openWant, gatherWant;
        public int seed;
        public Vector4 shaped = -Vector4.one;            // 마지막으로 만든 모양
    }

    // 봉투에 들어가는 물건들인가 (큰 상자·긴 병이 있으면 그냥 들고 간다)
    static bool FitsBag(List<Goods> goods)
    {
        if (goods.Count == 0) return false;
        foreach (var g in goods) { var z = g.Standing; if (Mathf.Max(z.x, z.z) > 0.22f || z.y > 0.31f) return false; }
        return true;
    }

    // 쥐는 손잡이의 자리 (봉투 공간). side: 손님의 오른쪽 손잡이면 +1
    // 계산대에서는 손잡이 고리에 손을 넣어 꼭대기보다 조금 아래를 잡고, 들고 갈 때는 두 손잡이의 꼭대기를 모아 쥔다.
    static Vector3 BagGrip(Bag b, float side) { return new Vector3(side * Mathf.Lerp(BagW * 0.40f, 0.012f, b.gather), Mathf.Lerp(-0.05f, 0f, b.gather), 0f); }

    // 담는 동안 계산대 위에 있는 것들 (봉투·아직 안 담은 물건). 다음 손님이 와도 지우지 않지만 날이 바뀌면 지운다 (ResetDay)
    readonly List<GameObject> packing = new List<GameObject>();

    // 담아서 건네는 중: 그동안 대화창을 내리고 손님의 인사는 봉투를 받을 때 나온다 (GameController.Screens.cs 의 DrawReaction)
    bool packingNow;
    float packSince = -99f;
    public bool Packing { get { return (packingNow || bagFor.Count > 0) && Time.time - packSince < 9f; } }

    // 손님이 먼저 사라졌거나(순찰·다음 날) 봉투가 지워졌으면 그만둔다
    bool PackStopped(GameObject c, Bag bag)
    {
        if (bag.t != null && c != null && !patrolInput) return false;
        packingNow = false;
        CounterHandsOff();
        ClearPacking();
        return true;
    }

    void ClearPacking()
    {
        foreach (var o in packing) if (o != null) Destroy(o);
        packing.Clear();
    }

    // 봉투를 펼 자리 (계산대 바닥의 가운데): 내 앞 가운데, 벨(왼쪽)과 카드 단말기·동전 받침(오른쪽) 사이.
    // 위에 놓인 것(손님 물건·담배·소품까지)과 겹치지 않는 첫 자리를 고른다
    static readonly float[] BagXs = { -0.12f, -0.16f, -0.08f, -0.20f, -0.04f, 0.01f }, BagZs = { 0.04f, 0f, 0.08f, -0.05f, 0.12f, -0.10f };

    Vector3 BagSpot(List<Goods> goods, float floorY, float tall)
    {
        var block = new List<Bounds>(CounterFixed());
        foreach (var g in goods) foreach (var r in g.t.GetComponentsInChildren<Renderer>()) block.Add(r.bounds);
        foreach (var kv in props) if (kv.Value.down && kv.Value.t != null) foreach (var r in kv.Value.t.GetComponentsInChildren<Renderer>()) block.Add(r.bounds);
        foreach (float z in BagZs)
            foreach (float x in BagXs)
            {
                var b = new Bounds(new Vector3(x, floorY + 0.006f + (BagLoop + tall * BagH) * 0.5f, z), new Vector3(BagW + 0.02f, BagLoop + tall * BagH, 0.18f));
                bool free = true;
                foreach (var o in block) if (b.Intersects(o)) { free = false; break; }
                if (free) return new Vector3(x, floorY, z);
            }
        return new Vector3(BagXs[0], floorY, BagZs[0]);
    }

    // 계산한 물건을 내가 봉투에 담아 손님에게 건넨다 (TakeBack 에서). 모두 3~4초
    IEnumerator ClerkPack(GameObject c, ProceduralWalk w, List<Goods> goods, Habit habit)
    {
        bool hold = !habit.left;                         // 손님이 봉투를 받을 손 (잘 쓰지 않는 손)
        float side = hold ? -1f : 1f, k = w.height / 1.7f;
        var up = Vector3.up;
        var right = Vector3.ProjectOnPlane(c.transform.right, up).normalized;
        var ahead = Vector3.ProjectOnPlane(c.transform.forward, up).normalized;   // 손님이 보는 쪽 (계산대 안쪽)
        float floorY = itemsAnchor.position.y + 0.006f, tallest = 0f;
        foreach (var g in goods) { packing.Add(g.t.gameObject); tallest = Mathf.Max(tallest, g.Standing.y); }
        float tall = Mathf.Clamp((tallest + 0.03f) / BagH, BagSlump, 1f);                       // 병처럼 긴 것이 있으면 봉투를 그만큼 세운다
        var stand = BagSpot(goods, floorY, tall) + up * (BagLoop + BagH * tall);
        var flat = Quaternion.identity;                                                         // 너비가 좌우로, 입구가 위로

        packingNow = true;
        var bag = MakeBag();
        bag.tall = tall;
        packing.Add(bag.t.gameObject);
        var bagSkin = bag.t.GetComponentInChildren<Renderer>();
        int bagLayer = bagSkin.gameObject.layer;
        bagSkin.gameObject.layer = HiddenFromCctvLayer;                                         // CCTV 속 내 손이 닿기 전에는 빈 공중에 떠 보인다
        CounterHandsOn(stand.x * 0.6f, stand);                                                         // 내 두 손 (순찰 중이거나 모델이 없으면 물건만 움직인다)
        ProceduralWalk me;
        if (w != null) w.lookAt = stand;
        var under = new Vector3(stand.x, floorY + 0.02f, -0.50f);                               // 계산대 밑에서 꺼낸다
        var crest = new Vector3(stand.x, Mathf.Max(stand.y, floorY + 0.28f) + 0.16f, -0.32f);
        bag.t.SetPositionAndRotation(under, flat);
        PlayAt(Rustle(1), stand - up * BagH * tall, 0.3f);

        // 1. 두 손으로 손잡이를 쥐고 꺼내 빈자리에 세운다. 그동안 손님은 반 걸음 다가선다
        StartCoroutine(Shuffle(c.transform, c.transform.position + ahead * (0.14f * k), 0.55f));
        for (float s = 0f; s < 0.40f; s += Time.deltaTime)
        {
            if (PackStopped(c, bag)) yield break;
            if (s > 0.2f) bagSkin.gameObject.layer = bagLayer;
            float u = Mathf.SmoothStep(0f, 1f, s / 0.40f);
            bag.t.position = under * ((1f - u) * (1f - u)) + crest * (2f * u * (1f - u)) + stand * (u * u);
            if ((me = MyHands) != null) foreach (bool l in new[] { false, true }) { me.Reach(l, bag.t.TransformPoint(BagGrip(bag, l ? -1f : 1f)), 0.03f); me.Clench(l, 55f); }
            yield return null;
        }
        if (PackStopped(c, bag)) yield break;
        bagSkin.gameObject.layer = bagLayer;
        bag.t.position = stand;

        // 2. 양옆으로 탁 벌려 입구를 연다
        PlayAt(Rustle(0), stand - up * BagLoop, 0.5f);
        bag.openWant = 1f;
        for (float s = 0f; s < 0.22f; s += Time.deltaTime)
        {
            if (PackStopped(c, bag)) yield break;
            float u = s / 0.22f, lift = Mathf.Sin(Mathf.PI * u) * 0.03f;
            bag.t.position = stand + up * lift;
            if ((me = MyHands) != null) foreach (bool l in new[] { false, true }) me.Reach(l, bag.t.TransformPoint(BagGrip(bag, l ? -1f : 1f)) + Vector3.right * ((l ? -1f : 1f) * 0.02f * u), 0.04f);
            yield return null;
        }
        if (PackStopped(c, bag)) yield break;
        bag.t.position = stand;

        // 3. 왼손은 손잡이를 잡고 있고, 오른손으로 하나씩 받아 입구로 넣는다. 속에서는 나란히, 자리가 없으면 그 위에
        var mouth = stand - up * BagLoop;
        var inside = new List<Transform>();
        float used = 0f, layer = 0f, layerTop = 0f;
        goods.Sort((p, q) => (q.Standing.x * q.Standing.y * q.Standing.z).CompareTo(p.Standing.x * p.Standing.y * p.Standing.z));   // 큰 것부터 밑에
        float quick = 1f / (1f + 0.12f * Mathf.Max(0, goods.Count - 3));
        foreach (var g in goods)
        {
            if (PackStopped(c, bag)) yield break;
            if (g.t == null) continue;
            LayFlat(g, false, 0.12f);
            var z = g.Standing;
            float grab = z.x * 0.5f - 0.008f;                                                   // 오른손이 물건의 오른쪽 옆을 잡는다
            if (used > 0f && used + z.x * InBag > BagW * 0.80f) { layer = layerTop; used = 0f; }
            float ix = stand.x - BagW * 0.40f + used + z.x * InBag * 0.5f;
            if (used <= 0f && z.x * InBag > BagW * 0.55f) ix = stand.x;                          // 넓은 것은 가운데
            used += z.x * InBag + 0.004f;
            layerTop = Mathf.Max(layerTop, layer + z.y * InBag);
            Vector3 from = g.t.position, meet = mouth + new Vector3(0.16f + z.x * 0.25f, 0.10f, -0.02f);
            float room = Mathf.Max(0f, BagW * 0.35f - z.x * 0.5f);                                // 두 손잡이 사이로만 (손잡이와 왼손에 안 닿게). 속에서 제자리로 벌어진다
            var over = new Vector3(Mathf.Clamp(ix, stand.x - room, stand.x + room), mouth.y + 0.035f, mouth.z);
            var turn0 = g.t.rotation;
            var face = Quaternion.Euler(0f, 180f, 0f);                                          // 앞면이 나를 본다
            foreach (var r in g.t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            for (int leg = 0; leg < 2; leg++)
            {
                // 첫 다리: 손님 쪽에서 내 손으로. 둘째: 입구 위로
                Vector3 a = leg == 0 ? from : meet, e = leg == 0 ? meet : over;
                float dur = (leg == 0 ? 0.20f : 0.15f) * quick, hop = leg == 0 ? 0.05f : 0.03f;
                for (float s = 0f; s < dur; s += Time.deltaTime)
                {
                    if (bag.t == null || g.t == null || c == null) break;
                    float u = Mathf.SmoothStep(0f, 1f, s / dur);
                    g.t.position = Vector3.Lerp(a, e, u) + up * Mathf.Sin(u * Mathf.PI) * hop;
                    if (leg == 0) g.t.rotation = Quaternion.Slerp(turn0, face, u);
                    if ((me = MyHands) != null)
                    {
                        var palm = (leg == 0 ? Vector3.Lerp(meet, g.t.position, u * u) : g.t.position) + new Vector3(grab, z.y * 0.55f, 0f);
                        me.Reach(false, palm, 0.035f);
                        me.Clench(false, 26f);
                    }
                    yield return null;
                }
            }
            if (bag.t == null || g.t == null) continue;
            bag.fillWant = Mathf.Clamp01(Mathf.Max(0.30f, bag.fillWant) + Mathf.Max(0.10f, z.x * z.y * z.z / 0.0055f));
            PlayAt(Rustle(1 + inside.Count % 2), mouth, 0.4f);
            // 넣는다: 손은 입구까지만 따라가고 물건은 바닥(또는 먼저 넣은 것 위)으로 내려앉는다
            var down = new Vector3(ix, floorY + 0.006f + layer, stand.z);
            Vector3 at0 = g.t.position;
            var item = g.t;
            StartCoroutine(DropIn(item, at0, down, 0.15f * quick, down.y + z.y * InBag > mouth.y - 0.005f));
            for (float s = 0f; s < 0.09f * quick; s += Time.deltaTime)
            {
                if ((me = MyHands) != null) { me.Reach(false, at0 + new Vector3(grab, z.y * 0.55f - 0.06f * s / 0.09f, 0f), 0.04f); me.Clench(false, 8f); }
                yield return null;
            }
            inside.Add(item);
        }
        if (PackStopped(c, bag)) yield break;

        // 4. 손잡이를 모아 쥐고 들어 손님 쪽으로 내민다. 벨과 단말기 사이로 지나가니 밑은 계산대에서 조금만 띄우고,
        //    계산대를 벗어날 때까지는 왼손이 받쳐 몸통이 덜 펴져 있다 (다 편 높이로 건네면 손님이 팔을 어깨까지 들었다)
        bag.openWant = 0.05f;
        bag.gatherWant = 1f;
        PlayAt(Rustle(3), stand, 0.45f);
        float held = Mathf.Max(tall, 0.72f), high = floorY + 0.035f + BagLoop + BagH * held;
        var give = new Vector3(stand.x, high, 0.25f);
        CounterHandsStep(0.17f, c.transform.position + up * (1.52f * k));
        bool closed = false;
        for (float s = 0f; s < 0.62f; s += Time.deltaTime)
        {
            if (PackStopped(c, bag)) yield break;
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.42f, s)), push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.62f, s));
            bag.tall = Mathf.Lerp(tall, held, lift);
            bag.t.position = new Vector3(stand.x, Mathf.Lerp(stand.y, high, lift), Mathf.Lerp(stand.z, give.z, push));
            if (!closed && s > 0.14f) { closed = true; foreach (var it in inside) if (it != null) Destroy(it.gameObject); }   // 입구가 닫혀 속이 안 보인다
            if ((me = MyHands) != null)
            {
                me.Reach(false, bag.t.TransformPoint(BagGrip(bag, 1f)), 0.035f); me.Clench(false, 60f);
                if (lift < 0.3f) me.Reach(true, bag.t.TransformPoint(BagGrip(bag, -1f)), 0.035f);
                else me.Reach(true, bag.t.position - up * (BagLoop + BagH * bag.tall * 0.75f) + new Vector3(-BagW * 0.46f, 0f, -0.04f), 0.06f);   // 왼손은 옆을 받친다
            }
            if (c != null && w != null && s > 0.22f) { w.lookAt = bag.t.position; w.Reach(hold, give + right * (side * 0.012f), 0.09f); }
            yield return null;
        }
        if (w == null || PackStopped(c, bag)) yield break;
        packingNow = false;

        // 5. 손님이 손잡이를 받아 든다: 먼저 계산대 위로 높이 지나와 몸 옆으로 내린다. 그다음은 늘어뜨려 흔들리게 둔다
        var tracked = new Goods { id = "bag", name = Lang.T("봉투"), t = bag.t, size = new Vector3(BagW, BagH + BagLoop, 0.12f) };
        packing.Remove(bag.t.gameObject);
        Track(c.transform, tracked);
        WearLook(c.transform, tracked);
        w.Clench(hold, 58f);
        PlayAt(Rustle(2), give, 0.35f);
        CounterHandsOff();
        var gripStart = bag.t.TransformPoint(BagGrip(bag, side));
        var carry = Quaternion.LookRotation(Vector3.Cross(ahead, up), up);   // 너비가 몸의 앞뒤로 (넓은 면이 다리를 본다)
        var to = c.transform.position + right * (side * 0.29f * k) + ahead * (0.02f * k);
        to.y = high - 0.02f;
        // 봉투가 계산대 손님 쪽 모서리(z 0.54)를 다 지날 때까지는 내리지 않는다
        for (float s = 0f; s < 0.5f || (s < 0.75f && Flat(w.Palm(hold), to) > 0.06f); s += Time.deltaTime)
        {
            if (c == null || bag.t == null) yield break;
            float u = Mathf.SmoothStep(0f, 1f, s / 0.5f);
            bag.tall = Mathf.Lerp(held, 1f, Mathf.InverseLerp(0.75f, 1f, u));   // 계산대를 벗어난 뒤에 무게로 펴진다
            // 곧장 당기면 봉투가 배와 팔을 쓸고 지나간다: 먼저 옆으로 비켜난 다음 몸 쪽으로 온다 (12-13)
            var way = to - gripStart;
            float away = Vector3.Dot(way, ahead), bend = Mathf.Lerp(u, 1f - Mathf.Cos(Mathf.PI * 0.5f * u), 0.7f) - u;
            var at = Vector3.Lerp(gripStart, to, u) + ahead * (away * bend) + right * (side * 0.13f * Mathf.Sin(Mathf.PI * u)) + up * (Mathf.Sin(Mathf.PI * u) * 0.05f - 0.24f * k * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, u)));   // 모서리를 지나면 몸 옆으로 내린다
            w.Reach(hold, at, 0.06f);
            var rot = Quaternion.Slerp(flat, carry, Mathf.InverseLerp(0.25f, 1f, u));
            var pivot = Vector3.Lerp(at, w.Palm(hold), u);
            pivot.y = Mathf.Max(pivot.y, at.y - 0.02f);                       // 팔이 덜 닿아도 봉투 밑이 계산대 위 물건에 닿지 않게
            bag.t.SetPositionAndRotation(pivot - rot * BagGrip(bag, side), rot);
            yield return null;
        }
        if (c == null || bag.t == null) yield break;
        bag.tall = 1f;
        w.Hang(hold, bag.t, BagLoop + BagH * 0.62f, 0.165f * k + Mathf.Lerp(0.02f, 0.07f, bag.fillWant));
        w.SetPose(hold, ProceduralWalk.Pose.Free, 0.3f);
        w.lookAt = null;
        // 다가섰던 만큼 물러나고, 봉투를 든 쪽으로 먼저 돌아선다: 반대로 돌면 봉투가 계산대 앞면을 쓸고 지나간다
        yield return Shuffle(c.transform, c.transform.position - ahead * (0.14f * k), 0.35f);
        if (c == null) yield break;
        yield return FaceSlow(c.transform, c.transform.position + right * side + ahead * 0.15f);
    }

    const float InBag = 0.82f;   // 봉투 속에서는 조금 줄여 둔다 (비닐 밖으로 비어져 나오지 않게)

    // 입구에서 바닥(또는 먼저 넣은 것 위)으로 떨어진다. 입구 위로 튀어나올 것은 바닥에 닿으면 치운다
    IEnumerator DropIn(Transform it, Vector3 from, Vector3 to, float dur, bool hide)
    {
        for (float s = 0f; s < dur && it != null; s += Time.deltaTime)
        {
            float u = s / dur;
            it.position = Vector3.Lerp(from, to, u * u);
            it.localScale = Vector3.one * Mathf.Lerp(1f, InBag, u);
            yield return null;
        }
        if (it == null) yield break;
        it.position = to;
        it.localScale = Vector3.one * InBag;
        if (hide) Destroy(it.gameObject);
    }

    // 보는 쪽은 그대로 두고 잔걸음으로 옮겨 선다 (계산대 앞에서 반 걸음 옆·앞으로)
    IEnumerator Shuffle(Transform t, Vector3 to, float dur)
    {
        var from = t.position;
        to.y = from.y;
        if ((to - from).sqrMagnitude < 0.0004f) yield break;
        for (float s = 0f; s < dur && t != null; s += Time.deltaTime)
        {
            SetSpeed(t, 0.45f);
            t.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, s / dur));
            yield return null;
        }
        if (t == null) yield break;
        t.position = to;
        SetSpeed(t, 0f);
    }

    Bag MakeBag()
    {
        var go = new GameObject("Bag");
        var b = new Bag { t = go.transform, seed = Random.Range(0, 1000) };
        b.mesh = new Mesh { name = "Bag", hideFlags = HideFlags.DontSave };
        b.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = itemMaterial;
        var block = new MaterialPropertyBlock();
        var color = new Color(0.72f, 0.72f, 0.70f);   // 형광등 바로 밑이라 0.93 이면 하얗게 날아가 주름이 안 보였다
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        block.SetFloat("_Smoothness", 0.55f);
        r.SetPropertyBlock(block);
        Shape(b);
        StartCoroutine(BagLive(b));
        return b;
    }

    // 모양이 바라는 쪽으로 부드럽게 바뀐다. 봉투가 사라지면 메시도 지운다.
    IEnumerator BagLive(Bag b)
    {
        while (b.t != null)
        {
            float f = 1f - Mathf.Exp(-Time.deltaTime * 9f);
            b.fill = Mathf.Lerp(b.fill, b.fillWant, f);
            b.open = Mathf.Lerp(b.open, b.openWant, f);
            b.gather = Mathf.Lerp(b.gather, b.gatherWant, f);
            Shape(b);
            yield return null;
        }
        if (b.mesh != null) Destroy(b.mesh);
    }

    static void Shape(Bag b)
    {
        var now = new Vector4(b.fill, b.open, b.gather, b.tall);
        if ((now - b.shaped).sqrMagnitude < 1e-6f) return;
        b.shaped = now;
        BagMesh(b.mesh, b.fill, b.open, b.gather, b.seed, b.tall);
    }

    static readonly List<Vector3> bagV = new List<Vector3>();
    static readonly List<int> bagT = new List<int>();

    // 비닐봉투: 바닥은 얇은 접합선, 물건이 든 만큼 아래가 불룩하고 위는 입구로 모인다. 손잡이 둘은 양옆에서 고리로 올라간다.
    static void BagMesh(Mesh m, float fill, float open, float gather, int seed, float tall = 1f)
    {
        const int NU = 28, NV = 12, NS = 10;
        bagV.Clear();
        bagT.Clear();
        float high = BagH * tall, sag = Mathf.InverseLerp(1f, BagSlump, tall);
        float bottom = -BagLoop - high;
        float belly = Mathf.Lerp(0.014f, 0.068f, fill) * (1f + 0.25f * sag);   // 주저앉으면 아래가 퍼진다   // 물건이 든 아래의 두께 (반)
        float mouth = Mathf.Lerp(0.006f, 0.080f, open);   // 입구의 두께 (반)
        float rise = Mathf.Lerp(0.25f, 0.85f, fill);      // 물건이 찬 높이
        float ph = seed * 0.37f, aTop = 0f, bTop = 0f;
        for (int j = 0; j <= NV; j++)
        {
            float v = j / (float)NV;
            float toMouth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rise - 0.15f, 1f, v));
            float b = Mathf.Lerp(belly, mouth, toMouth) * Mathf.Lerp(0.45f, 1f, Mathf.Sqrt(Mathf.Clamp01(v / 0.12f)));
            float a = BagW * 0.5f * Mathf.Lerp(0.88f, 1f, Mathf.Sqrt(Mathf.Clamp01(v / 0.10f)))
                * (1f - 0.10f * fill * (1f - toMouth))                                                    // 불룩하면 옆이 조금 들어간다
                * Mathf.Lerp(1f, 0.62f, gather * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, v)));   // 손잡이를 모으면 위가 오므라든다
            float crease = (0.0045f - 0.002f * fill) + 0.004f * gather * v;
            if (j == NV) { aTop = a; bTop = b; }
            for (int i = 0; i < NU; i++)
            {
                float th = i * Mathf.PI * 2f / NU, c = Mathf.Cos(th), s = Mathf.Sin(th);
                float x = a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.75f);
                float z = b * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.75f);
                float n = Mathf.Sin(th * 5f + v * 7f + ph) * 0.5f + Mathf.Sin(th * 11f - v * 13f + ph * 2f) * 0.3f + Mathf.Sin(th * 3f + v * 19f + ph * 3f) * 0.2f;
                x += c * n * crease;
                z += s * n * crease;
                bagV.Add(new Vector3(x, bottom + v * (high - 0.018f * s * s), z));   // 입구는 손잡이 사이가 파였다
            }
        }
        for (int j = 0; j < NV; j++)
            for (int i = 0; i < NU; i++)
            {
                int q = j * NU + i, q2 = j * NU + (i + 1) % NU;
                bagT.Add(q); bagT.Add(q + NU); bagT.Add(q2);
                bagT.Add(q2); bagT.Add(q + NU); bagT.Add(q2 + NU);
            }
        int center = bagV.Count;
        bagV.Add(new Vector3(0f, bottom, 0f));
        for (int i = 0; i < NU; i++) { bagT.Add(center); bagT.Add(i); bagT.Add((i + 1) % NU); }

        // 손잡이: 앞판에서 올라가 꼭대기를 넘어 뒤판으로 내려가는 띠
        float bx = aTop * 0.80f, bz = bTop * 0.74f;
        for (int side = -1; side <= 1; side += 2)
        {
            var front = new Vector3(side * bx, -BagLoop - 0.004f, bz);
            var back = new Vector3(side * bx, -BagLoop - 0.004f, -bz);
            var peak = Vector3.Lerp(new Vector3(side * BagW * 0.40f, 0f, 0f), new Vector3(side * 0.012f, 0f, 0f), gather);
            var midBase = (front + back) * 0.5f;
            var ctrl = 2f * peak - midBase;
            var across = Vector3.Cross(front - back, peak - midBase);
            across = across.sqrMagnitude > 1e-8f ? across.normalized : Vector3.right;
            int start = bagV.Count;
            for (int s = 0; s <= NS; s++)
            {
                float u = s / (float)NS, half = Mathf.Lerp(0.048f, 0.026f, 1f - Mathf.Abs(2f * u - 1f)) * 0.5f;
                var p = (1f - u) * (1f - u) * front + 2f * u * (1f - u) * ctrl + u * u * back;
                bagV.Add(p - across * half);
                bagV.Add(p + across * half);
            }
            for (int s = 0; s < NS; s++)
            {
                int q = start + s * 2;
                bagT.Add(q); bagT.Add(q + 1); bagT.Add(q + 2);
                bagT.Add(q + 1); bagT.Add(q + 3); bagT.Add(q + 2);
            }
        }

        // 얇은 비닐이라 안쪽도 보인다: 뒤집은 면을 하나 더
        int nv = bagV.Count, nt = bagT.Count;
        for (int i = 0; i < nv; i++) bagV.Add(bagV[i]);
        for (int i = 0; i < nt; i += 3) { bagT.Add(bagT[i] + nv); bagT.Add(bagT[i + 2] + nv); bagT.Add(bagT[i + 1] + nv); }
        m.Clear();
        m.SetVertices(bagV);
        m.SetTriangles(bagT, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
    }

}
