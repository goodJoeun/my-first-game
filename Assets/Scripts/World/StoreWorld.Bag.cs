using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 봉투: 봉투를 산 손님은 계산대에서 봉투를 펴고, 물건을 하나씩 담고, 손잡이를 모아 쥐어 옆에 늘어뜨리고 나간다.
// 봉투 메시는 손잡이 꼭대기가 원점이고, 담긴 정도·입구가 벌어진 정도·손잡이를 모은 정도에 따라 그때그때 다시 만든다.
public partial class StoreWorld
{
    [System.NonSerialized] public bool BagWanted;   // 이번에 계산한 손님이 봉투를 샀다 (GameController 가 Resolve 앞에 넣는다)
    readonly HashSet<Transform> bagFor = new HashSet<Transform>();
    static AudioClip[] rustles;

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
        foreach (var g in goods) if (Mathf.Max(g.size.x, g.size.z) > 0.22f || g.h > 0.36f) return false;
        return true;
    }

    // 쥐는 손잡이의 자리 (봉투 공간). side: 손님의 오른쪽 손잡이면 +1
    // 계산대에서는 손잡이 고리에 손을 넣어 꼭대기보다 조금 아래를 잡고, 들고 갈 때는 두 손잡이의 꼭대기를 모아 쥔다.
    static Vector3 BagGrip(Bag b, float side) { return new Vector3(side * Mathf.Lerp(BagW * 0.40f, 0.012f, b.gather), Mathf.Lerp(-0.05f, 0f, b.gather), 0f); }

    // 계산대의 물건을 봉투에 담아 든다 (TakeBack 에서)
    IEnumerator BagUp(GameObject c, ProceduralWalk w, List<Goods> goods, Habit habit)
    {
        bool main = habit.left, hold = !main;            // 잘 쓰는 손으로 담고, 다른 손으로 봉투를 잡는다
        float side = hold ? -1f : 1f;
        float k = w.height / 1.7f;
        var up = Vector3.up;
        var right = Vector3.ProjectOnPlane(c.transform.right, up).normalized;
        var ahead = Vector3.ProjectOnPlane(c.transform.forward, up).normalized;   // 손님이 보는 쪽 (계산대 안쪽)

        // 물건들 옆, 봉투를 잡을 손 쪽, 계산대 앞 모서리 가까이에 세운다
        float lo = float.MaxValue, hi = float.MinValue, near = float.MaxValue, floorY = float.MaxValue;
        foreach (var g in goods)
        {
            float d = Vector3.Dot(g.t.position, right);
            lo = Mathf.Min(lo, d - g.size.x * 0.5f);
            hi = Mathf.Max(hi, d + g.size.x * 0.5f);
            near = Mathf.Min(near, Vector3.Dot(g.t.position, ahead));
            floorY = Mathf.Min(floorY, g.t.position.y);
        }
        float across = (side > 0f ? hi : lo) + side * (BagW * 0.5f + 0.04f);
        // 계산대에 반 걸음 다가서며(봉투를 잡은 팔이 쭉 뻗지 않게) 옆으로도 옮겨 서서, 봉투가 몸 가운데에서 잡는 손 쪽으로 조금만 비켜 있게 한다.
        // 봉투가 어깨 밖에 있으면 담는 손이 가슴 앞을 멀리 가로질러 아래팔이 가슴을 뚫고 지나갔다
        float me = Vector3.Dot(c.transform.position, right);
        float shift = Mathf.Clamp(across - side * (0.11f * k) - me, -0.32f, 0.32f);
        yield return Shuffle(c.transform, c.transform.position + ahead * (0.14f * k) + right * shift, 0.55f);
        if (c == null) yield break;
        me = Vector3.Dot(c.transform.position, right);
        across = me + Mathf.Clamp(across - me, -0.34f * k, 0.34f * k);
        float depth = itemsAnchor != null ? Vector3.Dot(itemsAnchor.TransformPoint(new Vector3(0f, 0f, 0.195f))   /* 모서리에서 조금 안쪽: 너무 몸 앞이면 잡은 팔꿈치가 뒤로 빠진다 (12-11) */, ahead) : near - 0.10f;
        var spot = right * across + ahead * depth;
        spot.y = floorY;
        var flat = Quaternion.LookRotation(Vector3.Cross(right, up), up);   // 너비가 손님의 좌우로, 입구가 위로
        var stand = spot + up * (BagLoop + BagH * BagSlump);

        var bag = MakeBag();
        bag.tall = BagSlump;
        bag.t.SetPositionAndRotation(stand, flat);
        var tracked = new Goods { id = "bag", name = Lang.T("봉투"), t = bag.t, size = new Vector3(BagW, BagH + BagLoop, 0.12f) };
        Track(c.transform, tracked);
        WearLook(c.transform, tracked);
        PlayAt(Rustle(1), stand - up * BagH, 0.25f);

        // 1. 봉투를 잡을 손이 가까운 손잡이를 쥔다
        w.lookAt = stand - up * BagLoop;
        var grip0 = bag.t.TransformPoint(BagGrip(bag, side));
        yield return Reach(w, hold, grip0, 0.42f / habit.tempo, 0.07f);
        if (c == null || bag.t == null) yield break;
        w.Clench(hold, 58f);

        // 2. 들었다 놓으며 흔들어 입구를 벌린다
        PlayAt(Rustle(0), stand - up * BagLoop, 0.5f);
        bag.openWant = 1f;
        for (float s = 0f; s < 0.55f; s += Time.deltaTime)
        {
            if (c == null || bag.t == null) yield break;
            float u = s / 0.55f;
            float lift = Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.35f)) * 0.07f;
            float shake = Mathf.Sin(u * Mathf.PI * 2f * 3f) * 0.013f * (1f - u);
            w.Reach(hold, grip0 + up * lift + right * shake, 0.045f);
            bag.t.SetPositionAndRotation(stand + up * lift + right * shake * 0.6f, flat * Quaternion.Euler(0f, 0f, -shake * 480f));
            yield return null;
        }
        if (c == null || bag.t == null) yield break;
        bag.t.SetPositionAndRotation(stand, flat);
        w.Reach(hold, grip0, 0.08f);

        // 3. 잘 쓰는 손으로 하나씩 집어 입구 위로 가져가 넣는다
        int put = 0;
        foreach (var g in goods)
        {
            if (c == null || bag.t == null) break;
            if (g.t == null) continue;
            w.lookAt = g.t.position;
            yield return Reach(w, main, g.t.position + up * (g.h * 0.5f), (put == 0 ? 0.40f : 0.28f) / habit.tempo, 0.07f);
            if (c == null || g.t == null || bag.t == null) break;
            Track(c.transform, g);
            WearLook(c.transform, g);
            w.Grip(main, g.t, g.h, g.r, Quaternion.identity);
            var mouth = bag.t.TransformPoint(new Vector3(0f, -BagLoop, 0f));
            w.lookAt = mouth;
            yield return Reach(w, main, mouth + up * (g.h * 0.5f + 0.05f), 0.32f / habit.tempo, 0.07f);   // 입구 위로
            if (c == null || bag.t == null) break;
            yield return Reach(w, main, mouth + up * (g.h * 0.5f - 0.07f), 0.22f / habit.tempo, 0.05f);   // 입구 안으로
            if (c == null || bag.t == null) break;
            var it = w.Release(main);
            List<Goods> l;
            if (carrying.TryGetValue(c.transform, out l)) l.Remove(g);
            if (it != null) StartCoroutine(SinkInto(it, Mathf.Min(g.h + 0.02f, BagH * BagSlump - 0.02f)));
            bag.fillWant = Mathf.Clamp01(bag.fillWant + Mathf.Max(0.14f, g.size.x * g.size.y * g.size.z / 0.0055f));
            PlayAt(Rustle(1 + put % 2), mouth, 0.4f);
            w.Reach(main, mouth + up * (g.h * 0.5f + 0.02f), 0.10f);   // 손을 빼낸다
            put++;
        }
        if (c == null || bag.t == null) yield break;
        w.SetPose(main, ProceduralWalk.Pose.Free, 0.25f);
        w.lookAt = null;

        // 4. 손잡이를 모아 쥐고 들어 올려 몸 쪽으로 당긴다. 그다음은 늘어뜨려 흔들리게 둔다.
        bag.openWant = 0.12f;
        bag.gatherWant = 1f;
        var gripStart = bag.t.TransformPoint(BagGrip(bag, side));
        var carry = Quaternion.LookRotation(Vector3.Cross(ahead, up), up);   // 너비가 몸의 앞뒤로 (넓은 면이 다리를 본다)
        var to = c.transform.position + right * (side * 0.20f * k) + ahead * (0.14f * k);
        to.y = floorY + BagLoop + BagH + 0.05f;
        PlayAt(Rustle(3), gripStart, 0.45f);
        for (float s = 0f; s < 0.5f; s += Time.deltaTime)
        {
            if (c == null || bag.t == null) yield break;
            float u = Mathf.SmoothStep(0f, 1f, s / 0.5f);
            var at = Vector3.Lerp(gripStart, to, u) + up * (Mathf.Sin(Mathf.PI * u) * 0.04f);
            bag.tall = Mathf.Lerp(BagSlump, 1f, u);   // 들어 올리는 만큼 몸통이 펴진다 (밑은 계산대에 닿은 채)
            w.Reach(hold, at, 0.06f);
            var rot = Quaternion.Slerp(flat, carry, u);
            var pivot = Vector3.Lerp(at, w.Palm(hold), u);
            bag.t.SetPositionAndRotation(pivot - rot * BagGrip(bag, side), rot);
            yield return null;
        }
        if (c == null || bag.t == null) yield break;
        bag.tall = 1f;
        w.Hang(hold, bag.t, BagLoop + BagH * 0.62f, 0.165f * k + Mathf.Lerp(0.02f, 0.07f, bag.fillWant));
        w.SetPose(hold, ProceduralWalk.Pose.Free, 0.3f);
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

    // 봉투에 넣은 물건은 바닥으로 내려가며 사라진다 (봉투가 가린다)
    IEnumerator SinkInto(Transform it, float depth)
    {
        var from = it.position;
        for (float s = 0f; s < 0.14f && it != null; s += Time.deltaTime)
        {
            float u = s / 0.14f;
            it.position = from + Vector3.down * (depth * u * u);
            yield return null;
        }
        if (it != null) Destroy(it.gameObject);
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

    // 비닐 바스락거리는 소리: 0 펼치기, 1·2 넣기, 3 들어 올리기
    static AudioClip Rustle(int kind)
    {
        if (rustles == null) rustles = new AudioClip[4];
        if (rustles[kind] == null)
        {
            float len = kind == 0 ? 0.55f : kind == 3 ? 0.42f : 0.28f;
            int bursts = kind == 0 ? 64 : kind == 3 ? 34 : 22;
            rustles[kind] = RustleClip("bag_rustle_" + kind, 41 + kind * 17, len, bursts);
        }
        return rustles[kind];
    }

    static AudioClip RustleClip(string name, int seed, float len, int bursts)
    {
        var rec = Recorded(name);
        if (rec != null) return rec;
        const int rate = 44100;
        int n = (int)(rate * len);
        var data = new float[n];
        var env = new float[n];
        var rng = new System.Random(seed);
        // 짧게 바스락: 가운데에 몰린 수십 번의 작은 꺾임
        for (int b = 0; b < bursts; b++)
        {
            int at = (int)((rng.NextDouble() + rng.NextDouble()) * 0.5 * n);
            float amp = 0.25f + 0.75f * (float)(rng.NextDouble() * rng.NextDouble());
            int dur = (int)(rate * (0.003 + 0.015 * rng.NextDouble()));
            for (int i = 0; i < dur && at + i < n; i++) env[at + i] += amp * Mathf.Exp(-4f * i / dur);
        }
        float prev = 0f, lp = 0f, peak = 1e-4f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float white = (float)rng.NextDouble() * 2f - 1f;
            float hp = white - prev;   // 높은 소리만
            prev = white;
            lp = lp * 0.35f + hp * 0.65f;
            data[i] = lp * (env[i] + 0.10f * Mathf.Sin(Mathf.PI * t));
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        for (int i = 0; i < n; i++)
            data[i] = data[i] / peak * 0.7f * Mathf.Clamp01(i / (rate * 0.008f)) * Mathf.Clamp01((n - i) / (rate * 0.03f));
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
