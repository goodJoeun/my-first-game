using System.Collections.Generic;
using UnityEngine;

// 승용차 (뒷마당에 세워 둔 차 Prop_Car, 길을 지나가는 차 Scare_Car 가 같이 쓴다).
// 12-19: 상자와 원통을 붙인 모양이라 장난감 같았다(코가 뾰족한 덩어리, 튀어나온 등, 소시지 범퍼, 몸 밖으로 나온 원통 바퀴).
// 낡은 소형 세단 한 대를 다시 지었다:
//  - 차체: 앞뒤(x)로 단면을 이은 껍데기. 옆에서 보면 보닛·트렁크가 내려가고 바퀴 자리는 둥근 아치로 파여 있다. 앞뒤 끝은 평평한 면(등·그릴 자리).
//  - 유리 칸: 높이를 따라 둥근 네모 고리를 이은 껍데기. 기둥이 유리와 같이 눕고, 기둥·지붕은 칠, 사이는 유리 (같은 면에서 재질만 다르다).
//  - 바퀴: 타이어·휠 덮개 회전체, 아치 안쪽에 들어가 있다. 등은 끝면에 붙은 얇은 판(테 + 렌즈), 그릴 살, 번호판, 범퍼, 문 틈, 옆 몰딩, 손잡이, 거울, 와이퍼.
// 앞이 +x. 뒷마당 차의 이름은 예전과 같은 Prop_Car (조준 보조 이름과 StoreWorld.Outside.CarBounds 가 쓴다),
// 전조등·미등 렌즈의 이름은 Car_Light (StoreWorld.Jump.CarLamps 가 시동 걸릴 때 빛나는 재질로 바꾼다).
public partial class StoreWorld
{
    const float CarL = 2.18f, CarW = 0.86f, CarWheelX = 1.33f, CarWheelR = 0.30f, CarArchR = 0.375f, CarWheelZ = 0.742f;
    const float CarCabR = -1.45f, CarCabF = 1.0f, CarRoofR = -0.85f, CarRoofF = 0.25f, CarBelt = 0.90f, CarRoofY = 1.40f;

    struct CarMats { public Material paint, glass, dark, plastic, rubber, tire, steel, head, tail, amber, plate; }

    void BuildParkedCar()
    {
        if (propsRoot == null || propsRoot.Find("Prop_Car") != null) return;
        var car = new GameObject("Prop_Car").transform;
        car.SetParent(propsRoot, false);
        car.position = OutsideLayout.CoveredCar;
        car.rotation = Quaternion.identity;

        var m = new CarMats
        {
            paint = BusWorn(null, new Color(0.21f, 0.25f, 0.32f), 0.5f, 0.4f, 0.5f, 0.32f, 0.45f),   // 바랜 남색, 먼지
            glass = BusLit(new Color(0.03f, 0.035f, 0.045f), 0.88f),
            dark = BusLit(new Color(0.015f, 0.015f, 0.016f), 0.05f),
            plastic = BusWorn(null, new Color(0.075f, 0.075f, 0.08f), 0.3f, 0.5f, 0.6f, 0.2f, 0.6f),
            rubber = BusLit(new Color(0.03f, 0.03f, 0.032f), 0.2f),
            tire = BusLit(new Color(0.04f, 0.04f, 0.042f), 0.18f),
            steel = BusLit(new Color(0.5f, 0.51f, 0.51f), 0.5f, 0.75f),
            head = BusLit(new Color(0.8f, 0.8f, 0.76f), 0.85f),
            tail = BusLit(new Color(0.42f, 0.045f, 0.035f), 0.8f),
            amber = BusLit(new Color(0.6f, 0.3f, 0.05f), 0.8f),
            plate = CarPlateMat(),
        };
        BusBox(car, "Car_Shadow", new Vector3(0, 0.003f, 0), new Vector3(4.1f, 0.004f, 1.6f), 0.0015f, m.dark, false);   // 차 밑 그늘 (굽지 않은 물체라 바닥에 붙여 준다)
        CarShape(car, car, Quaternion.identity, m);
        var col = car.gameObject.AddComponent<BoxCollider>();   // 순찰 때 지나가지 못하게, 조준 보조가 잡게
        col.center = new Vector3(0, 0.72f, 0);
        col.size = new Vector3(4.5f, 1.44f, 1.8f);
    }

    // ---------------------------------------------------------------- 차체 겉면

    static float CarTop(float x)
    {
        float y = x > CarCabF ? Mathf.Lerp(CarBelt, 0.79f, Mathf.Pow((x - CarCabF) / (CarL - CarCabF), 1.6f))
                : x < CarCabR ? Mathf.Lerp(CarBelt, 0.87f, Mathf.Pow((CarCabR - x) / (CarL + CarCabR), 1.5f)) : CarBelt;
        float e = Mathf.Clamp01((Mathf.Abs(x) - (CarL - 0.14f)) / 0.14f);   // 끝에서 둥글게 떨어진다
        return y - 0.10f * e * e;
    }

    static float CarBottom(float x)
    {
        float ax = Mathf.Abs(x);
        float y = 0.20f + (x > 0 ? 0.05f : 0.09f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ax - 1.75f) / 0.43f));
        float e = Mathf.Clamp01((ax - (CarL - 0.14f)) / 0.14f);
        y += 0.05f * e * e;
        float d = Mathf.Abs(ax - CarWheelX);
        if (d < CarArchR) y = Mathf.Max(y, 0.315f + Mathf.Sqrt(CarArchR * CarArchR - d * d));   // 바퀴 아치
        return y;
    }

    static float CarHalf(float x)
    {
        float t = Mathf.Abs(x) / CarL, e = Mathf.Clamp01((Mathf.Abs(x) - (CarL - 0.20f)) / 0.20f);
        return CarW * (1f - 0.06f * t * t * t * t) - 0.11f * e * e;
    }

    // 단면 위의 점: up 0(밑) ~ 1(위), side +1/-1 (옆), 0.5 가 옆구리 한가운데. 둥근 네모(지수 6)
    static Vector3 CarSkin(float x, float c, float s)
    {
        float u = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 1f / 3f), h = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 1f / 3f);
        float up = h * 0.5f + 0.5f;
        float w = CarHalf(x) * (1f - 0.035f * up * up - 0.03f * (1f - up) * (1f - up));   // 위는 살짝 안으로, 밑도 말려 들어간다
        return new Vector3(x, Mathf.Lerp(CarBottom(x), CarTop(x), up), u * w);
    }

    static Vector3 CarSide(float x, float up, float side)
    {
        float h = Mathf.Clamp(up * 2f - 1f, -1f, 1f), s = h * h * h;
        return CarSkin(x, side * Mathf.Sqrt(Mathf.Max(0f, 1f - s * s)), s);
    }

    static Vector3 CarOut(Vector3 p) { return new Vector3(p.x - Mathf.Clamp(p.x, -1.9f, 1.9f), p.y - 0.55f, p.z); }
    static Vector3 CabOut(Vector3 p) { return new Vector3(p.x - Mathf.Clamp(p.x, -0.7f, 0.1f), (p.y - 1.0f) * 0.6f, p.z); }

    // 격자 점들을 면으로: 법선은 이웃 점에서, 칸마다 재질(subOf, 음수면 비움). lift 만큼 법선 쪽으로 띄운다 (겉면 위의 틈·몰딩)
    static void CarGrid(RoundMesh.Builder b, Vector3[,] P, bool wrap, System.Func<int, int, int> subOf, System.Func<Vector3, Vector3> outRef, float lift = 0f)
    {
        int R = P.GetLength(0), C = P.GetLength(1);
        var N = new Vector3[R, C];
        for (int i = 0; i < R; i++)
            for (int j = 0; j < C; j++)
            {
                var di = P[Mathf.Min(i + 1, R - 1), j] - P[Mathf.Max(i - 1, 0), j];
                int j0 = wrap ? (j - 1 + C) % C : Mathf.Max(j - 1, 0), j1 = wrap ? (j + 1) % C : Mathf.Min(j + 1, C - 1);
                var n = Vector3.Cross(di, P[i, j1] - P[i, j0]);
                var o = outRef(P[i, j]);
                if (n.sqrMagnitude < 1e-12f) n = o;
                n.Normalize();
                N[i, j] = Vector3.Dot(n, o) < 0f ? -n : n;
            }
        var idx = new Dictionary<int, int>();
        System.Func<int, int, int, int> V = (i, j, s) =>
        {
            int key = (s * 1024 + i) * 1024 + j, id;
            if (!idx.TryGetValue(key, out id))
            {
                var p = P[i, j] + N[i, j] * lift;
                idx[key] = id = b.Add(p, N[i, j], new Vector2(p.x * 0.5f, (p.y + p.z) * 0.5f), 0f);
            }
            return id;
        };
        for (int i = 0; i + 1 < R; i++)
            for (int j = 0; j < (wrap ? C : C - 1); j++)
            {
                int s = subOf(i, j);
                if (s < 0) continue;
                int jn = (j + 1) % C;
                int a = V(i, j, s), c = V(i + 1, j, s), d = V(i + 1, jn, s), e = V(i, jn, s);
                b.Tri(s, a, c, d);
                b.Tri(s, a, d, e);
            }
    }

    // 고리 하나를 평평하게 막는다 (자기 정점: 모서리가 각지게)
    static void CarCap(RoundMesh.Builder b, int sub, IList<Vector3> ring, Vector3 nn)
    {
        var mid = Vector3.zero;
        foreach (var p in ring) mid += p;
        mid /= ring.Count;
        int c = b.Add(mid, nn, new Vector2(mid.x * 0.5f, (mid.y + mid.z) * 0.5f), 0f), first = -1, prev = -1;
        for (int k = 0; k < ring.Count; k++)
        {
            int id = b.Add(ring[k], nn, new Vector2(ring[k].x * 0.5f, (ring[k].y + ring[k].z) * 0.5f), 0f);
            if (k == 0) first = id; else b.Tri(sub, c, prev, id);
            prev = id;
        }
        b.Tri(sub, c, prev, first);
    }

    // 겉면 위의 조각 (문 틈, 몰딩): x0~x1, up0~up1 을 lift 만큼 띄워서
    static void CarDecal(RoundMesh.Builder b, int sub, float x0, float x1, int nx, float up0, float up1, int nu, float side, float lift)
    {
        var P = new Vector3[nx + 1, nu + 1];
        for (int i = 0; i <= nx; i++)
            for (int j = 0; j <= nu; j++)
                P[i, j] = CarSide(Mathf.Lerp(x0, x1, i / (float)nx), Mathf.Lerp(up0, up1, j / (float)nu), side);
        CarGrid(b, P, false, (i, j) => sub, CarOut, lift);
    }

    // 유리 칸의 고리 하나 (높이 y, 안으로 d 만큼 줄인 것). 점 46개: 오른쪽 옆(뒤→앞) 7, 모서리 4, 앞 8, 모서리 4, 왼쪽 옆 7, 모서리 4, 뒤 8, 모서리 4
    static readonly float[] CabT = { 0f, 0.05f, 0.27f, 0.475f, 0.525f, 0.76f, 0.95f, 1f };          // 옆: 기둥·유리 둘·가운데 기둥·유리 둘·기둥
    static readonly float[] CabU = { 0f, 0.05f, 0.2f, 0.35f, 0.5f, 0.65f, 0.8f, 0.95f, 1f };          // 앞·뒤: 테·유리 여섯·테
    const int CabN = 46;

    static void CabRing(float y, float d, Vector3[,] P, int row)
    {
        float h = Mathf.Min((y - CarBelt) / (CarRoofY - CarBelt), 1f);
        float xf = Mathf.LerpUnclamped(CarCabF, CarRoofF, h) - d, xr = Mathf.LerpUnclamped(CarCabR, CarRoofR, h) + d;
        float w = 0.775f - 0.135f * Mathf.Pow(Mathf.Max(h, 0f), 1.25f) - d;
        float rc = Mathf.Max(0.11f - d * 0.5f, 0.02f), k = Mathf.Max(0f, 1f - d / 0.15f);
        float bowF = 0.05f * k, bowR = 0.04f * k, bowS = 0.015f * k;
        int n = 0;
        for (int i = 0; i < 7; i++) { float t = CabT[i]; P[row, n++] = new Vector3(Mathf.Lerp(xr + rc, xf - rc, t), y, w + bowS * (1f - (2f * t - 1f) * (2f * t - 1f))); }
        for (int i = 0; i < 4; i++) { float a = (1f - i / 4f) * Mathf.PI / 2f; P[row, n++] = new Vector3(xf - rc + rc * Mathf.Cos(a), y, w - rc + rc * Mathf.Sin(a)); }
        for (int i = 0; i < 8; i++) { float z = Mathf.Lerp(w - rc, -(w - rc), CabU[i]), q = z / (w - rc); P[row, n++] = new Vector3(xf + bowF * (1f - q * q), y, z); }
        for (int i = 0; i < 4; i++) { float a = -i / 4f * Mathf.PI / 2f; P[row, n++] = new Vector3(xf - rc + rc * Mathf.Cos(a), y, -(w - rc) + rc * Mathf.Sin(a)); }
        for (int i = 0; i < 7; i++) { float t = 1f - CabT[i]; P[row, n++] = new Vector3(Mathf.Lerp(xr + rc, xf - rc, t), y, -w - bowS * (1f - (2f * t - 1f) * (2f * t - 1f))); }
        for (int i = 0; i < 4; i++) { float a = -(1f + i / 4f) * Mathf.PI / 2f; P[row, n++] = new Vector3(xr + rc + rc * Mathf.Cos(a), y, -(w - rc) + rc * Mathf.Sin(a)); }
        for (int i = 0; i < 8; i++) { float z = Mathf.Lerp(-(w - rc), w - rc, CabU[i]), q = z / (w - rc); P[row, n++] = new Vector3(xr - bowR * (1f - q * q), y, z); }
        for (int i = 0; i < 4; i++) { float a = (2f - i / 4f) * Mathf.PI / 2f; P[row, n++] = new Vector3(xr + rc + rc * Mathf.Cos(a), y, w - rc + rc * Mathf.Sin(a)); }
    }

    static bool CabGlass(int j)
    {
        if (j < 7) return j == 1 || j == 2 || j == 4 || j == 5;
        if (j >= 11 && j < 19) return j > 11 && j < 18;
        if (j >= 23 && j < 30) { int q = j - 23; return q == 1 || q == 2 || q == 4 || q == 5; }
        if (j >= 34 && j < 42) return j > 34 && j < 41;
        return false;
    }

    // ---------------------------------------------------------------- 차 한 대

    // body 아래에 차를 짓는다 (앞이 +x). 바퀴는 wheels 아래에 Car_Wheel 로 (축이 제 y: 굴릴 때 돌린다), rot 는 wheels 에서 본 body 의 방향
    void CarShape(Transform body, Transform wheels, Quaternion rot, CarMats m)
    {
        var b = new RoundMesh.Builder { groundY = 0f, dirtHeight = 0.55f };
        // 차체 껍데기
        const int NX = 124, M = 40;
        var P = new Vector3[NX + 1, M];
        for (int i = 0; i <= NX; i++)
            for (int k = 0; k < M; k++)
            {
                float th = k * Mathf.PI * 2f / M;
                P[i, k] = CarSkin(Mathf.Lerp(-CarL, CarL, i / (float)NX), Mathf.Cos(th), Mathf.Sin(th));
            }
        CarGrid(b, P, true, (i, k) => 0, CarOut);
        var end = new List<Vector3>();
        for (int k = 0; k < M; k++) end.Add(P[0, k]);
        CarCap(b, 0, end, Vector3.left);
        end.Clear();
        for (int k = 0; k < M; k++) end.Add(P[NX, k]);
        CarCap(b, 0, end, Vector3.right);
        // 밑판: 아치 너머로 건너편이 보이지 않게
        RoundMesh.Box(b, new Vector3(0, 0.43f, 0), new Vector3(3.9f, 0.50f, 1.26f), 0.02f, 2, null, f => 2, (f, p) => Vector2.zero);

        // 유리 칸
        float[] ys = { 0.80f, 0.925f, 1.03f, 1.13f, 1.23f, 1.335f, 1.385f, 1.415f, 1.432f, 1.442f, 1.446f };
        float[] ds = { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0.025f, 0.08f, 0.22f, 0.45f };
        var G = new Vector3[ys.Length, CabN];
        for (int r = 0; r < ys.Length; r++) CabRing(ys[r], ds[r], G, r);
        CarGrid(b, G, true, (i, j) => i >= 1 && i < 5 && CabGlass(j) ? 1 : 0, CabOut);
        end.Clear();
        for (int j = 0; j < CabN; j++) end.Add(G[ys.Length - 1, j]);
        CarCap(b, 0, end, Vector3.up);

        // 문 틈, 앞뒤 뚜껑 틈, 옆 몰딩
        foreach (float s in new[] { -1f, 1f })
        {
            foreach (float x in new[] { 0.86f, -0.24f }) CarDecal(b, 2, x - 0.006f, x + 0.006f, 1, 0.06f, 0.965f, 14, s, 0.0015f);
            CarDecal(b, 2, -1.03f, -1.018f, 1, 0.52f, 0.965f, 8, s, 0.0015f);                  // 뒷문 뒤 (아래는 아치)
            foreach (var seg in new[] { new[] { -2.02f, -CarWheelX - 0.41f }, new[] { -CarWheelX + 0.41f, CarWheelX - 0.41f }, new[] { CarWheelX + 0.41f, 2.02f } })
                CarDecal(b, 3, seg[0], seg[1], Mathf.Max(2, Mathf.CeilToInt((seg[1] - seg[0]) / 0.12f)), 0.42f, 0.485f, 2, s, 0.007f);
        }
        BusMesh(body, "Car_Body", b, new[] { m.paint, m.glass, m.dark, m.plastic });
        foreach (float x in new[] { 1.99f, -1.56f })   // 보닛 앞, 트렁크 뚜껑 틈 (윗면은 평평해서 곧은 띠로)
            BusBox(body, "Car_Seam", new Vector3(x, CarTop(x) - 0.001f, 0), new Vector3(0.012f, 0.006f, 1.0f), 0.001f, m.dark, false);

        // 범퍼 (검은 플라스틱이 모서리를 감싼다), 번호판
        var plates = new RoundMesh.Builder();
        foreach (float s in new[] { -1f, 1f })
            BusBox(body, "Car_Bumper", new Vector3(s * 2.115f, 0.355f, 0), new Vector3(0.27f, 0.17f, 1.76f), 0.05f, m.plastic);
        float pf = 2.253f, pr = -CarL - 0.012f;
        RoundMesh.Quad(plates, 0, new Vector3(pf, 0.30f, -0.26f), new Vector3(pf, 0.30f, 0.26f), new Vector3(pf, 0.41f, 0.26f), new Vector3(pf, 0.41f, -0.26f), Vector3.right, Vector2.zero, Vector2.one);
        RoundMesh.Quad(plates, 0, new Vector3(pr, 0.565f, 0.26f), new Vector3(pr, 0.565f, -0.26f), new Vector3(pr, 0.675f, -0.26f), new Vector3(pr, 0.675f, 0.26f), Vector3.left, Vector2.zero, Vector2.one);
        BusMesh(body, "Car_Plates", plates, new[] { m.plate }, false);
        BusBox(body, "Car_PlateBack", new Vector3(-CarL - 0.003f, 0.62f, 0), new Vector3(0.014f, 0.16f, 0.58f), 0.005f, m.plastic, false);

        // 앞: 그릴(검은 바탕에 살 셋), 전조등(테 + 렌즈), 범퍼의 방향지시등
        BusBox(body, "Car_Grille", new Vector3(CarL + 0.003f, 0.565f, 0), new Vector3(0.016f, 0.125f, 0.56f), 0.005f, m.dark, false);
        foreach (float y in new[] { 0.53f, 0.565f, 0.60f })
            BusBox(body, "Car_GrilleBar", new Vector3(CarL + 0.013f, y, 0), new Vector3(0.012f, 0.012f, 0.55f), 0.004f, m.steel, false);
        foreach (float s in new[] { -1f, 1f })
        {
            BusBox(body, "Car_Bezel", new Vector3(CarL + 0.002f, 0.565f, s * 0.455f), new Vector3(0.02f, 0.15f, 0.34f), 0.008f, m.steel, false);
            BusBox(body, "Car_Light", new Vector3(CarL + 0.011f, 0.565f, s * 0.455f), new Vector3(0.022f, 0.118f, 0.305f), 0.01f, m.head, false);
            BusBox(body, "Car_Turn", new Vector3(2.249f, 0.375f, s * 0.62f), new Vector3(0.012f, 0.045f, 0.16f), 0.005f, m.amber, false);
            // 뒤: 미등(붉은 렌즈 + 안쪽 주황), 검은 테
            BusBox(body, "Car_Bezel", new Vector3(-CarL - 0.002f, 0.62f, s * 0.465f), new Vector3(0.02f, 0.155f, 0.37f), 0.008f, m.plastic, false);
            BusBox(body, "Car_Light", new Vector3(-CarL - 0.011f, 0.62f, s * 0.50f), new Vector3(0.022f, 0.125f, 0.25f), 0.01f, m.tail, false);
            BusBox(body, "Car_Turn", new Vector3(-CarL - 0.011f, 0.62f, s * 0.33f), new Vector3(0.022f, 0.125f, 0.075f), 0.01f, m.amber, false);

            // 거울, 손잡이
            var mp = CarSide(0.93f, 0.97f, s);
            BusBox(body, "Car_Mirror", new Vector3(0.93f, mp.y + 0.075f, s * (Mathf.Abs(mp.z) + 0.075f)), new Vector3(0.07f, 0.10f, 0.17f), 0.03f, m.plastic);
            foreach (float x in new[] { 0.02f, -0.92f })
            {
                var hp = CarSide(x, 0.82f, s);
                BusBox(body, "Car_Handle", hp + new Vector3(0, 0, s * 0.006f), new Vector3(0.13f, 0.028f, 0.022f), 0.008f, m.plastic, false);
            }
        }
        // 와이퍼 둘, 안테나, 배기관
        BusRod(body, new Vector3(1.055f, 0.93f, -0.02f), new Vector3(0.925f, 0.995f, 0.54f), 0.008f, m.rubber);
        BusRod(body, new Vector3(1.055f, 0.93f, -0.60f), new Vector3(0.945f, 0.995f, -0.04f), 0.008f, m.rubber);
        BusRod(body, new Vector3(-1.62f, 0.88f, 0.62f), new Vector3(-1.78f, 1.42f, 0.62f), 0.004f, m.steel);
        BusRod(body, new Vector3(-2.28f, 0.235f, -0.45f), new Vector3(-2.02f, 0.235f, -0.45f), 0.024f, m.steel);

        // 바퀴 (메시 하나를 넷이 쓴다)
        var wm = Own(CarWheelMesh());
        foreach (float wx in new[] { -CarWheelX, CarWheelX })
            foreach (float wz in new[] { -CarWheelZ, CarWheelZ })
            {
                var at = rot * new Vector3(wx, CarWheelR, wz);
                var w = new GameObject("Car_Wheel").transform;
                w.SetParent(wheels, false);
                w.localPosition = at;
                w.localRotation = Quaternion.Euler(at.z > 0 ? 90f : -90f, 0, 0);   // 축(y)이 바깥을 본다
                var wg = new GameObject("Car_WheelMesh");
                wg.transform.SetParent(w, false);
                wg.AddComponent<MeshFilter>().sharedMesh = wm;
                wg.AddComponent<MeshRenderer>().sharedMaterials = new[] { m.tire, m.steel, m.dark };
            }
    }

    // 타이어(옆면이 둥글다) + 휠 덮개(가운데가 볼록, 둘레에 검은 구멍 여덟)
    static Mesh CarWheelMesh()
    {
        var b = new RoundMesh.Builder();
        RoundMesh.Lathe(b, 0, Vector3.zero, Quaternion.identity, RoundMesh_Prof(
            0f, -0.075f, 0.19f, -0.08f, 0.25f, -0.09f, 0.285f, -0.08f, 0.298f, -0.055f, 0.30f, -0.025f, 0.30f, 0.025f, 0.298f, 0.055f, 0.285f, 0.08f, 0.25f, 0.09f, 0.20f, 0.086f, 0.192f, 0.07f), 28);
        RoundMesh.Lathe(b, 1, Vector3.zero, Quaternion.identity, RoundMesh_Prof(
            0.192f, 0.07f, 0.18f, 0.052f, 0.168f, 0.06f, 0.16f, 0.068f, 0.085f, 0.068f, 0.07f, 0.076f, 0.03f, 0.082f, 0f, 0.083f), 28);
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI / 4f, da = 0.21f, y = 0.0688f;
            System.Func<float, float, Vector3> at = (r, an) => new Vector3(Mathf.Cos(an) * r, y, Mathf.Sin(an) * r);
            int p0 = b.Add(at(0.098f, a - da * 0.7f), Vector3.up, Vector2.zero, 0f), p1 = b.Add(at(0.15f, a - da), Vector3.up, Vector2.zero, 0f);
            int p2 = b.Add(at(0.15f, a + da), Vector3.up, Vector2.zero, 0f), p3 = b.Add(at(0.098f, a + da * 0.7f), Vector3.up, Vector2.zero, 0f);
            b.Tri(2, p0, p1, p2);
            b.Tri(2, p0, p2, p3);
        }
        return b.ToMesh("Car_Wheel");
    }

    // 번호판: 흰 바탕에 지어낸 숫자 (일곱 조각 숫자). 한 장을 모든 차가 같이 쓴다
    static Texture2D carPlateTex;

    Material CarPlateMat()
    {
        if (carPlateTex == null)
        {
            const int W = 208, H = 44;
            carPlateTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "CarPlate", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[W * H];
            var bg = new Color32(214, 214, 204, 255); var ink = new Color32(30, 30, 34, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            System.Action<int, int, int, int> rect = (x0, y0, x1, y1) =>
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(H, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(W, x1); x++) px[y * W + x] = ink;
            };
            rect(0, 0, W, 2); rect(0, H - 2, W, H); rect(0, 0, 2, H); rect(W - 2, 0, W, H);
            // 조각: 위, 오른쪽 위, 오른쪽 아래, 아래, 왼쪽 아래, 왼쪽 위, 가운데
            int[] seg = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };
            int[] digits = { 4, 7, -1, 6, -1, 2, 9, 0, 5 };
            int cx = 14;
            foreach (int d in digits)
            {
                if (d < 0) { cx += 12; continue; }
                int s = seg[d], x0 = cx, x1 = cx + 17, y0 = 8, y1 = 36, ym = 22, t = 4;
                if ((s & 1) != 0) rect(x0, y1 - t, x1, y1);
                if ((s & 2) != 0) rect(x1 - t, ym, x1, y1);
                if ((s & 4) != 0) rect(x1 - t, y0, x1, ym);
                if ((s & 8) != 0) rect(x0, y0, x1, y0 + t);
                if ((s & 16) != 0) rect(x0, y0, x0 + t, ym);
                if ((s & 32) != 0) rect(x0, ym, x0 + t, y1);
                if ((s & 64) != 0) rect(x0, ym - t / 2, x1, ym + t / 2);
                cx += 24;
            }
            carPlateTex.SetPixels32(px);
            carPlateTex.Apply(true);
        }
        var m = BusLit(Color.white, 0.3f);
        m.SetTexture("_BaseMap", carPlateTex);
        return m;
    }
}
