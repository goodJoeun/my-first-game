using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 출근길 시내버스 (1·4·7일차, StoreWorld.Commute.BusLeaves). 상자 몇 개였던 것을 실제 한국 시내버스처럼 다시 지었다:
//  - 몸통은 모서리가 둥근 껍데기(RoundMesh.Box) 위아래 두 조각. 아래 치마는 바퀴 자리만큼 끊기고, 아치 둘레 판이 둥근 바퀴 아치를 만든다.
//  - 그림은 Tools/vehicles/bus_textures.py 가 그린다 (Resources/Vehicles/bus_*): 초록 몸통·연두 띠·검은 창 띠·흰 지붕 테,
//    승차·하차 표시, 저상버스·CCTV 스티커, 노선 번호, 길 먼지·빗물 자국·긁힘. 실제 회사·지자체 로고는 없다(번호·행선지·번호판은 지어낸 것).
//  - 재질은 매장 사물과 같은 NightWorn(모서리 닳음·때·손때)을 쓴다 (장면에 있는 재질을 본떠 만든다).
//  - 오른쪽(+z, 정류장 쪽)에 앞문·가운데 문(유리 너머 불 켜진 안), 창은 칸마다 따로 붙은 유리(위 1/3 은 미닫이 창),
//    앞에는 주황 LED 행선지 판·큰 앞유리·와이퍼·토끼귀 거울·전조등·노란 영업용 번호판, 뒤에는 LED 노선 번호·세로 뒷등·엔진 그릴,
//    지붕에는 에어컨. 바퀴는 고무 타이어와 은색 휠(뒤는 복륜처럼 깊다), 너트.
// 치수는 bus_textures.py 와 같아야 한다 (그림이 몸통에 맞게 입혀진다).
public partial class StoreWorld
{
    const float BusL = 10.9f, BusW = 2.49f, BusX0 = -5.45f, BusX1 = 5.45f, BusY0 = 0.30f, BusY1 = 3.05f, BusSkirtTop = 1.12f;
    const float BusR = 0.17f, BusArchR = 0.60f, BusArchY = 0.50f, BusArchHalf = 0.66f, BusWheelR = 0.5f;
    static readonly float[] BusAxles = { -2.95f, 2.55f };
    const float BusBand0 = 1.56f, BusBand1 = 2.60f;   // 유리판 높이 (그림의 검은 창 띠 1.50~2.66 안)

    static Material busWornTemplate;
    static readonly Dictionary<string, Texture2D> busTex = new Dictionary<string, Texture2D>();

    static Texture2D BusTex(string name)
    {
        Texture2D t;
        if (!busTex.TryGetValue(name, out t)) busTex[name] = t = Resources.Load<Texture2D>("Vehicles/" + name);
        return t;
    }

    // 버스 좌표 → 그림 좌표 (bus_textures.py 와 같은 규칙: 바깥에서 보아 글자가 바로 읽히게)
    static Vector2 BusUv(int face, Vector3 p)
    {
        float v = (p.y - BusY0) / (BusY1 - BusY0);
        switch (face)
        {
            case 4: return new Vector2((BusX1 - p.x) / BusL, v);              // 오른쪽 (+z): 그림 왼쪽이 뒤
            case 5: return new Vector2((p.x - BusX0) / BusL, v);              // 왼쪽 (-z): 그림 왼쪽이 앞
            case 1: return new Vector2((BusW / 2f - p.z) / BusW, v);          // 앞 (-x)
            case 0: return new Vector2((p.z + BusW / 2f) / BusW, v);          // 뒤 (+x)
            default: return new Vector2((p.x - BusX0) / BusL, (p.z + BusW / 2f) / BusW);
        }
    }

    // 면 → 재질 번호: 0 오른쪽, 1 왼쪽, 2 앞, 3 뒤, 4 지붕, 5 바닥(어두운 밑면)
    static int BusFace(int f) { return f == 4 ? 0 : f == 5 ? 1 : f == 1 ? 2 : f == 0 ? 3 : f == 2 ? 4 : 5; }

    // 매장 사물과 같은 사용감 재질 (장면의 Night/Worn 재질을 본뜬다. 없으면 URP Lit)
    Material BusWorn(Texture tex, Color tint, float smooth, float wear, float dirt, float dust, float scratch)
    {
        if (busWornTemplate == null && storeRoot != null)
            foreach (var r in storeRoot.GetComponentsInChildren<Renderer>(true))
            {
                var sm = r.sharedMaterial;
                if (sm != null && sm.shader != null && sm.shader.name == "Night/Worn") { busWornTemplate = sm; break; }
            }
        Material m;
        if (busWornTemplate != null)
        {
            m = new Material(busWornTemplate);
            m.SetColor("_UnderColor", new Color(0.52f, 0.53f, 0.5f));   // 칠 밑의 회색 바탕
            m.SetFloat("_Wear", wear); m.SetFloat("_Dirt", dirt); m.SetFloat("_Dust", dust); m.SetFloat("_Scratch", scratch);
            m.SetFloat("_Smudge", 0.3f); m.SetFloat("_Fade", 0.25f); m.SetFloat("_Bow", 0.45f); m.SetFloat("_Tile", 0.9f);
            m.SetFloat("_Metallic", 0f); m.SetFloat("_UnderSmooth", 0.3f);
            m.SetColor("_EmissionColor", Color.black);
        }
        else m = new Material(LitBase());
        Own(m);
        m.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
        m.SetColor("_BaseColor", tint);
        m.color = tint;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }

    Material BusLit(Color c, float smooth, float metal = 0f)
    {
        var m = Own(new Material(LitBase()));
        m.color = c;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        return m;
    }

    // 그림이 빛나는 판 (LED, 불 켜진 문 안, 앞유리 안)
    Material BusGlowTex(Texture tex, Color emit, float smooth)
    {
        var m = Own(Glow(Color.white, 1f));
        m.SetColor("_BaseColor", new Color(0.35f, 0.35f, 0.35f));
        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
        m.SetColor("_EmissionColor", emit);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    GameObject BusMesh(Transform bus, string name, RoundMesh.Builder b, Material[] mats, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(bus, false);
        var mesh = Own(b.ToMesh(name));
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        var use = new Material[mesh.subMeshCount];
        for (int i = 0; i < use.Length; i++) use[i] = mats[Mathf.Min(i, mats.Length - 1)];
        r.sharedMaterials = use;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    // 막대 하나 (a → b)
    void BusRod(Transform parent, Vector3 a, Vector3 b, float radius, Material m)
    {
        var go = Part(PrimitiveType.Cylinder, parent, (a + b) / 2f, new Vector3(radius * 2f, Vector3.Distance(a, b) / 2f, radius * 2f), m, Color.white);
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
    }

    // 둥근 상자 하나를 따로 (작은 부품)
    GameObject BusBox(Transform bus, string name, Vector3 center, Vector3 size, float r, Material m, bool shadows = true)
    {
        var b = new RoundMesh.Builder();
        RoundMesh.Box(b, center, size, r, 3, null, f => 0, (f, p) => BusUv(f, p));
        return BusMesh(bus, name, b, new[] { m }, shadows);
    }

    // 초록 지선 버스 (앞이 -x: 건너편 차로를 따라 왼쪽으로 간다)
    Transform BuildBus()
    {
        var bus = new GameObject("Commute_Bus").transform;
        bus.SetParent(transform, false);
        making = bus.gameObject.AddComponent<OwnedAssets>();   // 버스를 지우면 그 재질·메시도 지운다 (출근길마다, 어두운 버스 연출마다 새로 만든다)
        bus.position = new Vector3(OutsideLayout.CommuteStart.x - 2.0f, OutsideLayout.RoadY, OutsideLayout.BusLaneZ + 0.55f);   // 막 내린 버스가 눈앞에 서 있다가 떠나며 길 건너 매장이 드러난다

        var paintR = BusWorn(BusTex("bus_side_r"), Color.white, 0.5f, 0.35f, 0.5f, 0.2f, 0.4f);
        var paintL = BusWorn(BusTex("bus_side_l"), Color.white, 0.5f, 0.35f, 0.5f, 0.2f, 0.4f);
        var paintF = BusWorn(BusTex("bus_front"), Color.white, 0.5f, 0.4f, 0.45f, 0.2f, 0.45f);
        var paintB = BusWorn(BusTex("bus_rear"), Color.white, 0.45f, 0.4f, 0.6f, 0.3f, 0.45f);
        var roof = BusWorn(null, new Color(0.78f, 0.8f, 0.77f), 0.3f, 0.3f, 0.3f, 0.85f, 0.3f);
        var under = BusLit(new Color(0.035f, 0.035f, 0.035f), 0.15f);
        var rubber = BusLit(new Color(0.03f, 0.03f, 0.032f), 0.25f);
        var plastic = BusWorn(null, new Color(0.15f, 0.155f, 0.16f), 0.3f, 0.5f, 0.7f, 0.2f, 0.6f);
        var steel = BusLit(new Color(0.62f, 0.63f, 0.62f), 0.55f, 0.85f);
        var tire = BusLit(new Color(0.045f, 0.045f, 0.048f), 0.18f);
        var body = new[] { paintR, paintL, paintF, paintB, roof, under };

        // ---- 몸통: 위 껍데기 (밑면은 평평하게 치마와 맞닿는다)
        var shell = new RoundMesh.Builder { groundY = BusY0, dirtHeight = 1.0f };
        float mid = (BusSkirtTop + BusY1) / 2f;
        RoundMesh.Box(shell, new Vector3(0, mid, 0), new Vector3(BusL, BusY1 - BusSkirtTop, BusW), BusR, 4,
                      new[] { false, false, false, true, false, false }, BusFace, BusUv, 0.3f);
        // 아래 치마: 바퀴 자리만큼 끊긴 세 조각 (윗면은 평평하게 껍데기와 맞닿는다)
        float[] cuts = { BusX0, BusAxles[0] - BusArchHalf, BusAxles[0] + BusArchHalf, BusAxles[1] - BusArchHalf, BusAxles[1] + BusArchHalf, BusX1 };
        for (int s = 0; s < 3; s++)
        {
            float a = cuts[s * 2], b = cuts[s * 2 + 1];
            RoundMesh.Box(shell, new Vector3((a + b) / 2f, (BusY0 + BusSkirtTop) / 2f, 0), new Vector3(b - a, BusSkirtTop - BusY0, BusW), BusR, 4,
                          new[] { false, false, true, false, false, false }, BusFace, BusUv, 0.2f);
        }
        // 바퀴 아치: 몸통 옆면과 같은 그림으로 둥근 아치를 둘러 채우고(치마의 둥근 끝을 덮는다), 안쪽은 검은 흙받이
        foreach (float ax in BusAxles)
            foreach (float side in new[] { 1f, -1f })
                BusArch(shell, ax, side);
        BusMesh(bus, "Bus_Body", shell, body);

        // ---- 바퀴 (안쪽 벽은 검게 막아 버스 밑으로 건너편이 훤히 보이지 않게)
        foreach (float ax in BusAxles)
            foreach (float side in new[] { 1f, -1f })
            {
                Part(PrimitiveType.Cube, bus, new Vector3(ax, 0.72f, side * (BusW / 2f - 0.385f)), new Vector3(1.3f, 0.8f, 0.02f), under, Color.white);
                BusWheel(bus, new Vector3(ax, BusWheelR, side * (BusW / 2f - 0.21f)), side, ax > 0f, tire, steel);
            }

        // ---- 창: 칸마다 유리 (불 켜진 안), 오른쪽은 문 둘
        var glass = BusWindowMaterial(1f);
        var panes = new RoundMesh.Builder();
        float zr = BusW / 2f + 0.004f;
        float[][] right = { new[] { -4.06f, -2.62f }, new[] { -2.54f, -1.10f }, new[] { -1.02f, 0.30f }, new[] { 1.74f, 3.06f }, new[] { 3.14f, 4.46f }, new[] { 4.54f, 5.15f } };
        float[][] left = { new[] { -5.20f, -4.20f }, new[] { -4.12f, -2.68f }, new[] { -2.60f, -1.16f }, new[] { -1.08f, 0.36f }, new[] { 0.44f, 1.88f }, new[] { 1.96f, 3.40f }, new[] { 3.48f, 4.70f }, new[] { 4.78f, 5.15f } };
        foreach (var p in right)
            RoundMesh.Quad(panes, 0, new Vector3(p[1], BusBand0, zr), new Vector3(p[0], BusBand0, zr), new Vector3(p[0], BusBand1, zr), new Vector3(p[1], BusBand1, zr), Vector3.forward, Vector2.zero, Vector2.one);
        foreach (var p in left)
            RoundMesh.Quad(panes, 0, new Vector3(p[0], BusBand0, -zr), new Vector3(p[1], BusBand0, -zr), new Vector3(p[1], BusBand1, -zr), new Vector3(p[0], BusBand1, -zr), Vector3.back, Vector2.zero, Vector2.one);
        // 뒷유리
        float xb = BusX1 + 0.005f;
        RoundMesh.Quad(panes, 0, new Vector3(xb, 2.07f, -0.84f), new Vector3(xb, 2.07f, 0.84f), new Vector3(xb, 2.70f, 0.84f), new Vector3(xb, 2.70f, -0.84f), Vector3.right, Vector2.zero, new Vector2(1.6f, 1f));
        BusMesh(bus, "Bus_Windows", panes, new[] { glass }, false);

        // 문: 앞문, 가운데 문 (유리 두 짝, 안이 불 켜져 있다) + 검은 고무 테
        var doorMat = BusGlowTex(BusTex("bus_door"), new Color(1f, 0.92f, 0.75f) * 0.55f, 0.85f);
        var doors = new RoundMesh.Builder();
        var trim = new RoundMesh.Builder();
        foreach (var d in new[] { new[] { -5.22f, -4.18f }, new[] { 0.42f, 1.62f } })
        {
            float zd = BusW / 2f + 0.006f;
            RoundMesh.Quad(doors, 0, new Vector3(d[1], 0.36f, zd), new Vector3(d[0], 0.36f, zd), new Vector3(d[0], 2.66f, zd), new Vector3(d[1], 2.66f, zd), Vector3.forward, Vector2.zero, Vector2.one);
            foreach (float x in d) RoundMesh.Box(trim, new Vector3(x, 1.51f, BusW / 2f + 0.01f), new Vector3(0.05f, 2.32f, 0.03f), 0.012f, 2, null, f => 0, (f, p) => Vector2.zero);
            RoundMesh.Box(trim, new Vector3((d[0] + d[1]) / 2f, 2.68f, BusW / 2f + 0.01f), new Vector3(d[1] - d[0] + 0.05f, 0.05f, 0.03f), 0.012f, 2, null, f => 0, (f, p) => Vector2.zero);
        }
        BusMesh(bus, "Bus_Doors", doors, new[] { doorMat }, false);

        // ---- 앞: 앞유리, LED 행선지 판, 와이퍼, 전조등, 범퍼, 번호판, 토끼귀 거울
        float xf = BusX0 - 0.006f;
        var front = new RoundMesh.Builder();
        RoundMesh.Quad(front, 0, new Vector3(xf, 1.02f, 1.07f), new Vector3(xf, 1.02f, -1.07f), new Vector3(xf, 2.72f, -1.07f), new Vector3(xf, 2.72f, 1.07f), Vector3.left, Vector2.zero, Vector2.one);
        BusMesh(bus, "Bus_Windshield", front, new[] { BusGlowTex(BusTex("bus_windshield"), new Color(1f, 0.93f, 0.78f) * 0.45f, 0.93f) }, false);
        var ledF = new RoundMesh.Builder();
        RoundMesh.Quad(ledF, 0, new Vector3(xf - 0.002f, 2.78f, 0.98f), new Vector3(xf - 0.002f, 2.78f, -0.98f), new Vector3(xf - 0.002f, 2.99f, -0.98f), new Vector3(xf - 0.002f, 2.99f, 0.98f), Vector3.left, Vector2.zero, Vector2.one);
        BusMesh(bus, "Bus_LedFront", ledF, new[] { BusGlowTex(BusTex("bus_led_front"), new Color(1f, 0.75f, 0.35f) * 2.4f, 0.6f) }, false);
        var ledS = new RoundMesh.Builder();   // 앞문 뒤 첫 창 위쪽의 옆 LED
        float zs = BusW / 2f + 0.008f;
        RoundMesh.Quad(ledS, 0, new Vector3(-2.75f, 2.30f, zs), new Vector3(-3.98f, 2.30f, zs), new Vector3(-3.98f, 2.54f, zs), new Vector3(-2.75f, 2.54f, zs), Vector3.forward, Vector2.zero, Vector2.one);
        BusMesh(bus, "Bus_LedSide", ledS, new[] { BusGlowTex(BusTex("bus_led_side"), new Color(1f, 0.75f, 0.35f) * 2.2f, 0.6f) }, false);
        var ledB = new RoundMesh.Builder();
        RoundMesh.Quad(ledB, 0, new Vector3(xb + 0.002f, 2.78f, -0.52f), new Vector3(xb + 0.002f, 2.78f, 0.52f), new Vector3(xb + 0.002f, 2.97f, 0.52f), new Vector3(xb + 0.002f, 2.97f, -0.52f), Vector3.right, Vector2.zero, Vector2.one);
        BusMesh(bus, "Bus_LedRear", ledB, new[] { BusGlowTex(BusTex("bus_led_rear"), new Color(1f, 0.75f, 0.35f) * 2.2f, 0.6f) }, false);
        // 와이퍼: 앞유리 아래에서 비스듬히 누워 있다
        foreach (float s in new[] { -1f, 1f })
        {
            var arm = BusBox(bus, "Bus_Wiper", Vector3.zero, new Vector3(0.025f, 0.03f, 0.95f), 0.01f, rubber, false);
            arm.transform.localPosition = new Vector3(BusX0 - 0.03f, 1.28f, s * 0.42f);
            arm.transform.localRotation = Quaternion.Euler(s * 28f, 0, 0);
        }
        var lamp = Own(Glow(new Color(1f, 0.97f, 0.86f), 3.2f));
        var amber = Own(Glow(new Color(1f, 0.55f, 0.08f), 1.4f));
        var red = Own(Glow(new Color(1f, 0.07f, 0.04f), 3.2f));
        var redDim = Own(Glow(new Color(0.75f, 0.05f, 0.03f), 0.9f));
        foreach (float s in new[] { -1f, 1f })
        {
            BusBox(bus, "Bus_Headlight", new Vector3(BusX0 - 0.012f, 0.79f, s * 0.62f), new Vector3(0.04f, 0.2f, 0.52f), 0.06f, lamp, false);
            BusBox(bus, "Bus_Turn", new Vector3(BusX0 - 0.012f, 0.79f, s * 0.99f), new Vector3(0.035f, 0.2f, 0.12f), 0.04f, amber, false);
            // 뒷등: 위에서부터 미등·방향지시등·제동등
            BusBox(bus, "Bus_Tail", new Vector3(BusX1 + 0.012f, 1.42f, s * 0.96f), new Vector3(0.04f, 0.26f, 0.22f), 0.05f, red, false);
            BusBox(bus, "Bus_TailTurn", new Vector3(BusX1 + 0.012f, 1.12f, s * 0.96f), new Vector3(0.04f, 0.24f, 0.22f), 0.05f, amber, false);
            BusBox(bus, "Bus_TailBrake", new Vector3(BusX1 + 0.012f, 0.83f, s * 0.96f), new Vector3(0.04f, 0.24f, 0.22f), 0.05f, redDim, false);
        }
        // 범퍼 (앞·뒤, 검은 플라스틱, 긁히고 때가 꼈다)
        BusBox(bus, "Bus_Bumper", new Vector3(BusX0 - 0.03f, 0.46f, 0), new Vector3(0.16f, 0.32f, BusW - 0.02f), 0.06f, plastic);
        BusBox(bus, "Bus_Bumper", new Vector3(BusX1 + 0.03f, 0.46f, 0), new Vector3(0.16f, 0.32f, BusW - 0.02f), 0.06f, plastic);
        var plateMat = BusLit(Color.white, 0.35f);
        plateMat.SetTexture("_BaseMap", BusTex("bus_plate"));
        var plates = new RoundMesh.Builder();
        float pf = BusX0 - 0.115f, pb = BusX1 + 0.115f;
        RoundMesh.Quad(plates, 0, new Vector3(pf, 0.41f, 0.26f), new Vector3(pf, 0.41f, -0.26f), new Vector3(pf, 0.52f, -0.26f), new Vector3(pf, 0.52f, 0.26f), Vector3.left, Vector2.zero, Vector2.one);
        RoundMesh.Quad(plates, 0, new Vector3(pb, 0.41f, -0.26f), new Vector3(pb, 0.41f, 0.26f), new Vector3(pb, 0.52f, 0.26f), new Vector3(pb, 0.52f, -0.26f), Vector3.right, Vector2.zero, Vector2.one);
        BusMesh(bus, "Bus_Plates", plates, new[] { plateMat }, false);
        // 토끼귀 거울: 지붕 앞 모서리에서 앞으로 휘어 나와 앞유리 모서리 앞에 매달린다
        var black = BusLit(new Color(0.04f, 0.04f, 0.045f), 0.35f);
        foreach (float s in new[] { -1f, 1f })
        {
            var a = new Vector3(BusX0 + 0.12f, 2.97f, s * 1.08f);
            var b = new Vector3(BusX0 - 0.30f, 2.93f, s * 1.30f);
            var c = new Vector3(BusX0 - 0.40f, 2.60f, s * 1.36f);
            BusRod(bus, a, b, 0.022f, black);
            BusRod(bus, b, c, 0.02f, black);
            var mirror = BusBox(bus, "Bus_Mirror", Vector3.zero, new Vector3(0.07f, 0.42f, 0.27f), 0.04f, black);
            mirror.transform.localPosition = new Vector3(BusX0 - 0.42f, 2.36f, s * 1.38f);
            mirror.transform.localRotation = Quaternion.Euler(0, s * -14f, 0);
        }
        BusMesh(bus, "Bus_Trim", trim, new[] { rubber });

        // ---- 지붕: 에어컨, 환기 뚜껑
        var acMat = BusWorn(null, new Color(0.72f, 0.74f, 0.72f), 0.3f, 0.4f, 0.35f, 0.9f, 0.4f);
        BusBox(bus, "Bus_RoofAC", new Vector3(-1.3f, BusY1 + 0.11f, 0), new Vector3(3.6f, 0.24f, 1.9f), 0.09f, acMat);
        BusBox(bus, "Bus_RoofHatch", new Vector3(2.6f, BusY1 + 0.04f, 0), new Vector3(0.8f, 0.09f, 0.7f), 0.03f, acMat);

        var inside = new GameObject("Bus_Inside").AddComponent<Light>();
        inside.transform.SetParent(bus, false);
        inside.transform.localPosition = new Vector3(0, 2.2f, 0);
        inside.type = LightType.Point;
        inside.range = 6f;
        inside.intensity = 1.6f;
        inside.color = new Color(1f, 0.92f, 0.75f);
        inside.shadows = LightShadows.None;
        var head = new GameObject("Bus_Headlight").AddComponent<Light>();
        head.transform.SetParent(bus, false);
        head.transform.localPosition = new Vector3(-5.6f, 1.0f, 0);
        head.transform.localRotation = Quaternion.Euler(8f, -90f, 0);
        head.type = LightType.Spot;
        head.spotAngle = 70f;
        head.range = 22f;
        head.intensity = 5f;
        head.shadows = LightShadows.None;
        // 문 위 발판 등: 문 둘레와 인도를 누렇게 비춘다 (밤에 몸통 옆면이 어둠에 묻히지 않게)
        foreach (float x in new[] { -4.7f, 1.02f })
        {
            var step = new GameObject("Bus_DoorLight").AddComponent<Light>();
            step.transform.SetParent(bus, false);
            step.transform.localPosition = new Vector3(x, 2.75f, BusW / 2f + 0.35f);
            step.transform.localRotation = Quaternion.Euler(62f, 0, 0);
            step.type = LightType.Spot;
            step.spotAngle = 120f;
            step.innerSpotAngle = 50f;
            step.range = 4.5f;
            step.intensity = 2.2f;
            step.color = new Color(1f, 0.88f, 0.66f);
            step.shadows = LightShadows.None;
        }
        var tail = new GameObject("Bus_TailGlow").AddComponent<Light>();   // 떠날 때 길바닥이 붉게 물든다
        tail.transform.SetParent(bus, false);
        tail.transform.localPosition = new Vector3(BusX1 + 0.6f, 0.9f, 0);
        tail.type = LightType.Point;
        tail.range = 4.5f;
        tail.intensity = 0.9f;
        tail.color = new Color(1f, 0.1f, 0.06f);
        tail.shadows = LightShadows.None;
        making = null;
        return bus;
    }

    // 실행 중에 만든 재질·메시를 지금 짓는 물체(making)와 함께 지운다. 짓는 중이 아니면 그대로 돌려준다
    OwnedAssets making;
    T Own<T>(T o) where T : UnityEngine.Object { return making != null ? making.Add(o) : o; }

    // 바퀴 아치 하나 (한쪽 옆): 아치 둘레 판(몸통 그림) + 안쪽으로 접혀 들어간 검은 흙받이 테
    void BusArch(RoundMesh.Builder b, float xc, float side)
    {
        float z = side * (BusW / 2f + 0.0015f), zIn = side * (BusW / 2f - 0.38f);
        float outer = BusArchHalf + BusR;   // 치마의 둥근 끝까지 덮는다
        var nn = side > 0 ? Vector3.forward : Vector3.back;
        int face = side > 0 ? 4 : 5;
        var inner = new List<Vector3>();
        var rim = new List<Vector3>();
        var lipNormals = new List<Vector3>();
        // 오른쪽 아래 → 위로 → 아치 → 왼쪽 아래
        const int Arc = 24;
        inner.Add(new Vector3(xc + BusArchR, BusY0 + 0.06f, z)); rim.Add(new Vector3(xc + outer, BusY0 + 0.06f, z)); lipNormals.Add(Vector3.left);
        for (int k = 0; k <= Arc; k++)
        {
            float th = Mathf.PI * k / Arc;
            var dir = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0);
            var p = new Vector3(xc, BusArchY, z) + dir * BusArchR;
            inner.Add(p);
            // 같은 방향으로 바깥 사각형에 닿는 점
            float tx = Mathf.Abs(dir.x) > 1e-4f ? outer / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = dir.y > 1e-4f ? (BusSkirtTop - BusArchY) / dir.y : float.MaxValue;
            float t = Mathf.Min(tx, ty);
            rim.Add(new Vector3(xc + dir.x * t, BusArchY + dir.y * t, z));
            lipNormals.Add(-dir);
        }
        inner.Add(new Vector3(xc - BusArchR, BusY0 + 0.06f, z)); rim.Add(new Vector3(xc - outer, BusY0 + 0.06f, z)); lipNormals.Add(Vector3.right);
        // 바깥 사각형의 위 모서리 두 점이 빠지지 않게: 아치 꼭대기 양옆에서 rim 이 모서리를 지나도록 위 아래 점을 끼운다
        RoundMesh.Strip(b, BusFace(face), inner, rim, nn, p => BusUv(face, p));
        // 모서리 채우기: 사각형 위 두 귀퉁이
        foreach (float sx in new[] { 1f, -1f })
        {
            var c0 = new Vector3(xc + sx * outer, BusSkirtTop, z);
            var dirC = new Vector3(sx * outer, BusSkirtTop - BusArchY, 0).normalized;
            var onArc = new Vector3(xc, BusArchY, z) + dirC * BusArchR;
            var a1 = new Vector3(xc + sx * outer, BusArchY + (BusSkirtTop - BusArchY) * 0.5f, z);
            var a2 = new Vector3(xc + sx * outer * 0.5f, BusSkirtTop, z);
            int i0 = b.Add(c0, nn, BusUv(face, c0), 0f), i1 = b.Add(a1, nn, BusUv(face, a1), 0f), i2 = b.Add(a2, nn, BusUv(face, a2), 0f), i3 = b.Add(onArc, nn, BusUv(face, onArc), 0f);
            b.Tri(BusFace(face), i0, i1, i3);
            b.Tri(BusFace(face), i0, i3, i2);
        }
        // 흙받이 테 (아치 안쪽 면, 검다)
        for (int i = 0; i + 1 < inner.Count; i++)
        {
            var p0 = inner[i]; var p1 = inner[i + 1];
            var q0 = new Vector3(p0.x, p0.y, zIn); var q1 = new Vector3(p1.x, p1.y, zIn);
            int a = b.Add(p0, lipNormals[i], Vector2.zero, 0.6f), c = b.Add(p1, lipNormals[i + 1], Vector2.zero, 0.6f);
            int d = b.Add(q1, lipNormals[i + 1], Vector2.zero, 0f), e = b.Add(q0, lipNormals[i], Vector2.zero, 0f);
            b.Tri(5, a, c, d);
            b.Tri(5, a, d, e);
        }
    }

    // 바퀴: 고무 타이어(옆면이 둥글다) + 은색 휠 + 너트. 뒤는 복륜처럼 휠이 깊게 들어가 있다.
    void BusWheel(Transform bus, Vector3 at, float side, bool rear, Material tire, Material steel)
    {
        var wheel = new GameObject("Bus_Wheel").transform;
        wheel.SetParent(bus, false);
        wheel.localPosition = at;
        wheel.localRotation = Quaternion.Euler(side > 0 ? 90f : -90f, 0, 0);   // 축(y)이 바깥(±z)을 본다
        var b = new RoundMesh.Builder();
        RoundMesh.Lathe(b, 0, Vector3.zero, Quaternion.identity, RoundMesh_Prof(
            0.30f, -0.135f, 0.40f, -0.142f, 0.465f, -0.13f, 0.492f, -0.10f, 0.50f, -0.05f, 0.50f, 0.05f, 0.492f, 0.10f, 0.465f, 0.13f, 0.40f, 0.142f, 0.335f, 0.138f, 0.325f, 0.12f), 36);
        float dish = rear ? 0.05f : 0.105f;
        RoundMesh.Lathe(b, 1, Vector3.zero, Quaternion.identity, RoundMesh_Prof(
            0.325f, 0.12f, 0.31f, 0.10f, 0.27f, dish + 0.01f, 0.13f, dish, 0.095f, dish + 0.02f, 0.07f, dish + 0.06f, 0.04f, dish + 0.075f, 0.0f, dish + 0.078f), 36);
        // 휠의 손구멍 여덟 (검은 타원 자리): 밋밋한 접시 같았다 (12-19)
        for (int k = 0; k < 8; k++)
        {
            float a0 = (k + 0.5f) * Mathf.PI / 4f, da = 0.2f;
            System.Func<float, float, Vector3> hole = (rr, an) => new Vector3(Mathf.Cos(an) * rr, dish + 0.01f * (rr - 0.13f) / 0.14f + 0.002f, Mathf.Sin(an) * rr);
            int p0 = b.Add(hole(0.185f, a0 - da * 0.8f), Vector3.up, Vector2.zero, 0f), p1 = b.Add(hole(0.25f, a0 - da), Vector3.up, Vector2.zero, 0f);
            int p2 = b.Add(hole(0.25f, a0 + da), Vector3.up, Vector2.zero, 0f), p3 = b.Add(hole(0.185f, a0 + da * 0.8f), Vector3.up, Vector2.zero, 0f);
            b.Tri(2, p0, p1, p2);
            b.Tri(2, p0, p2, p3);
        }
        var go = new GameObject("Bus_WheelMesh");
        go.transform.SetParent(wheel, false);
        go.AddComponent<MeshFilter>().sharedMesh = Own(b.ToMesh("Bus_Wheel"));
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = new[] { tire, steel, BusLit(new Color(0.02f, 0.02f, 0.022f), 0.1f) };
        // 너트 열 개 (휠과 같이 돈다)
        var nut = BusLit(new Color(0.5f, 0.5f, 0.48f), 0.5f, 0.8f);
        for (int k = 0; k < 10; k++)
        {
            float a = k * Mathf.PI * 2f / 10f;
            var n = Part(PrimitiveType.Cylinder, wheel, new Vector3(Mathf.Cos(a) * 0.115f, dish + 0.02f, Mathf.Sin(a) * 0.115f), new Vector3(0.028f, 0.014f, 0.028f), nut, Color.white);
            n.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    static Vector2[] RoundMesh_Prof(params float[] f)
    {
        var o = new Vector2[f.Length / 2];
        for (int i = 0; i < o.Length; i++) o[i] = new Vector2(f[i * 2], f[i * 2 + 1]);
        return o;
    }
}
