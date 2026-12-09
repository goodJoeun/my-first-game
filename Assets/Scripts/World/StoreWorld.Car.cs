using UnityEngine;

// 뒷마당에 세워 둔 차 (PLAN_POLISH 4-4). 예전에는 덮개 씌운 차 모델(Poly Haven)이라 상자처럼 보였다.
// 출근길 버스(StoreWorld.Bus.cs)처럼 모서리가 둥근 상자(RoundMesh)로 짓는다: 낡은 소형 세단, 먼지 앉은 칠.
// 앞이 +x. 이름은 예전과 같은 Prop_Car (Props 아래): 조준 보조 이름과 이상현상 자리(StoreWorld.Outside.CarBounds)가 쓴다.
// 장면에 예전 차가 남아 있으면(장면을 다시 만들기 전) 짓지 않는다.
public partial class StoreWorld
{
    void BuildParkedCar()
    {
        if (propsRoot == null || propsRoot.Find("Prop_Car") != null) return;
        var car = new GameObject("Prop_Car").transform;
        car.SetParent(propsRoot, false);
        car.position = OutsideLayout.CoveredCar;
        car.rotation = Quaternion.identity;

        var paint = BusWorn(null, new Color(0.23f, 0.27f, 0.33f), 0.45f, 0.45f, 0.5f, 0.75f, 0.45f);   // 바랜 남색, 먼지
        var glass = BusLit(new Color(0.035f, 0.04f, 0.05f), 0.9f);
        var plastic = BusLit(new Color(0.06f, 0.06f, 0.065f), 0.25f);
        var rubber = BusLit(new Color(0.03f, 0.03f, 0.032f), 0.2f);
        var steel = BusLit(new Color(0.55f, 0.56f, 0.56f), 0.5f, 0.8f);
        var lamp = BusLit(new Color(0.82f, 0.82f, 0.78f), 0.85f);
        var tail = BusLit(new Color(0.45f, 0.05f, 0.04f), 0.8f);
        var plate = BusLit(new Color(0.86f, 0.86f, 0.82f), 0.3f);
        var under = BusLit(new Color(0.015f, 0.015f, 0.016f), 0.05f);

        BusBox(car, "Car_Shadow", new Vector3(0, 0.003f, 0), new Vector3(4.1f, 0.004f, 1.6f), 0.0015f, under, false);   // 차 밑 그늘 (굽지 않은 물체라 바닥에 붙여 준다)
        // 차체와 지붕: 상자 둘을 붙인 모양이라 장난감 같았다 → 앞뒤로 단면을 이어 만든 한 덩어리 (12-09)
        // 차체: 코가 둥글게 좁아지고 보닛·트렁크가 살짝 내려간다. 유리 온실: 위로 갈수록 좁고 앞뒤 유리가 눕는다. 지붕은 그 위 칠한 판.
        Loft(car, "Car_Body", paint, -2.16f, 2.16f, 30, 4.2f,
            x => 0.86f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(x) / 2.16f, 5f)), 0.42f),
            x => 0.24f + 0.10f * Mathf.Pow(Mathf.Abs(x) / 2.16f, 6f),
            x => (x > 0.95f ? Mathf.Lerp(0.93f, 0.80f, Mathf.Pow((x - 0.95f) / 1.21f, 1.7f)) : x < -1.5f ? Mathf.Lerp(0.94f, 0.86f, Mathf.Pow((-1.5f - x) / 0.66f, 1.6f)) : 0.94f), 1f);
        System.Func<float, float> roofY = x => 0.90f + 0.52f * Mathf.SmoothStep(0f, 1f, Mathf.Min((x + 1.62f) / 0.72f, (1.22f - x) / 1.0f));
        Loft(car, "Car_Window", glass, -1.62f, 1.22f, 24, 3.2f, x => 0.80f, x => 0.88f, roofY, 0.80f);
        Loft(car, "Car_Roof", paint, -0.98f, 0.30f, 10, 3.2f, x => 0.652f, x => roofY(x) - 0.045f, x => roofY(x) + 0.012f, 0.97f);
        foreach (float s in new[] { -1f, 1f })
        {
            Slab(car, "Car_Pillar", new Vector3(0.74f, 1.16f, s * 0.725f), new Vector3(0.05f, 0.90f, 0.05f), -58f, paint).transform.localRotation = Quaternion.Euler(-s * 11f, 0, 61f);    // 앞 기둥
            Slab(car, "Car_Pillar", new Vector3(-1.27f, 1.16f, s * 0.725f), new Vector3(0.08f, 0.70f, 0.05f), 50f, paint).transform.localRotation = Quaternion.Euler(-s * 11f, 0, -53f);     // 뒤 기둥
            Slab(car, "Car_Pillar", new Vector3(-0.3f, 1.16f, s * 0.752f), new Vector3(0.07f, 0.50f, 0.03f), 0f, paint).transform.localRotation = Quaternion.Euler(-s * 13f, 0, 0);           // 가운데 기둥
            BusBox(car, "Car_Seam", new Vector3(-0.3f, 0.66f, s * 0.862f), new Vector3(0.012f, 0.5f, 0.006f), 0.002f, under, false);    // 문 틈
            BusBox(car, "Car_Seam", new Vector3(0.62f, 0.66f, s * 0.862f), new Vector3(0.012f, 0.5f, 0.006f), 0.002f, under, false);
            BusBox(car, "Car_Seam", new Vector3(-1.15f, 0.70f, s * 0.862f), new Vector3(0.012f, 0.42f, 0.006f), 0.002f, under, false);
        }
        foreach (float s in new[] { -1f, 1f })
        {
            BusBox(car, "Car_Mirror", new Vector3(0.70f, 0.99f, s * 0.90f), new Vector3(0.10f, 0.09f, 0.15f), 0.04f, paint);
            BusBox(car, "Car_Handle", new Vector3(0.15f, 0.84f, s * 0.87f), new Vector3(0.14f, 0.025f, 0.02f), 0.01f, plastic);
            BusBox(car, "Car_Handle", new Vector3(-0.75f, 0.84f, s * 0.87f), new Vector3(0.14f, 0.025f, 0.02f), 0.01f, plastic);
            BusBox(car, "Car_Light", new Vector3(2.07f, 0.70f, s * 0.56f), new Vector3(0.10f, 0.10f, 0.34f), 0.04f, lamp, false);
            BusBox(car, "Car_Light", new Vector3(-2.09f, 0.74f, s * 0.56f), new Vector3(0.10f, 0.12f, 0.32f), 0.04f, tail, false);
            BusBox(car, "Car_Bumper", new Vector3(s * 2.08f, 0.44f, 0), new Vector3(0.20f, 0.20f, 1.58f), 0.09f, plastic);
            BusBox(car, "Car_Plate", new Vector3(s * 2.185f, 0.46f, 0), new Vector3(0.02f, 0.11f, 0.48f), 0.005f, plate, false);
            BusBox(car, "Car_Sill", new Vector3(-0.1f, 0.37f, s * 0.84f), new Vector3(2.2f, 0.06f, 0.06f), 0.025f, plastic);
            foreach (float x in new[] { -1.38f, 1.38f })
            {
                var tyre = Part(PrimitiveType.Cylinder, car, new Vector3(x, 0.31f, s * 0.80f), new Vector3(0.62f, 0.085f, 0.62f), rubber, Color.white);
                tyre.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                tyre.name = "Car_Tyre";
                var hub = Part(PrimitiveType.Cylinder, car, new Vector3(x, 0.31f, s * 0.81f), new Vector3(0.36f, 0.09f, 0.36f), steel, Color.white);
                hub.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                hub.name = "Car_Hub";
                var arch = Part(PrimitiveType.Cylinder, car, new Vector3(x, 0.33f, s * 0.846f), new Vector3(0.78f, 0.012f, 0.78f), under, Color.white);
                arch.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                arch.name = "Car_Arch";   // 바퀴 위 그늘
            }
        }
        BusBox(car, "Car_Grille", new Vector3(2.135f, 0.68f, 0), new Vector3(0.04f, 0.09f, 0.62f), 0.02f, plastic);
        var col = car.gameObject.AddComponent<BoxCollider>();   // 순찰 때 지나가지 못하게, 조준 보조가 잡게
        col.center = new Vector3(0, 0.72f, 0);
        col.size = new Vector3(4.5f, 1.44f, 1.8f);
    }

    // 앞뒤(x)로 단면을 이어 만든 덩어리. 단면은 둥근 네모(지수 pow): 반폭 half(x), 아래 y0(x), 위 y1(x). top 은 위쪽 폭의 비율(1 보다 작으면 위가 좁다).
    void Loft(Transform car, string name, Material m, float x0, float x1, int nx, float pow, System.Func<float, float> half, System.Func<float, float> y0, System.Func<float, float> y1, float top)
    {
        const int M = 28;
        var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
        for (int i = 0; i <= nx; i++)
        {
            float x = Mathf.Lerp(x0, x1, i / (float)nx), w = Mathf.Max(half(x), 0.02f), a = y0(x), b = Mathf.Max(y1(x), a + 0.02f);
            for (int k = 0; k < M; k++)
            {
                float th = k * Mathf.PI * 2f / M, c = Mathf.Cos(th), sn = Mathf.Sin(th);
                float u = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / pow), h = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2f / pow);   // -1..1
                float up = h * 0.5f + 0.5f;
                v.Add(new Vector3(x, Mathf.Lerp(a, b, up), u * w * Mathf.Lerp(1f, top, up * up)));
            }
        }
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < M; k++)
            {
                int p = i * M + k, q = i * M + (k + 1) % M, r = p + M, u2 = q + M;
                t.Add(p); t.Add(r); t.Add(q); t.Add(q); t.Add(r); t.Add(u2);
            }
        foreach (int end in new[] { 0, nx })   // 양 끝 막기
        {
            Vector3 mid = Vector3.zero; for (int k = 0; k < M; k++) mid += v[end * M + k]; mid /= M;
            int ci = v.Count; v.Add(mid);
            for (int k = 0; k < M; k++) { int p = end * M + k, q = end * M + (k + 1) % M; if (end == 0) { t.Add(ci); t.Add(p); t.Add(q); } else { t.Add(ci); t.Add(q); t.Add(p); } }
        }
        var mesh = new Mesh { name = name }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject(name); go.transform.SetParent(car, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = m;
    }

    // 기울인 둥근 판 하나 (z 축으로 angle 도)
    GameObject Slab(Transform car, string name, Vector3 at, Vector3 size, float angle, Material m)
    {
        var go = BusBox(car, name, Vector3.zero, size, 0.02f, m);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0, 0, angle);
        return go;
    }
}
